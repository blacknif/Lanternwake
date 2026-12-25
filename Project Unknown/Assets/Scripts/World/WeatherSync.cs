// Lanternwake - WeatherSync
// One sky for the whole crew, and the Fog the story starts with. The host decides the time of day and each area's
// weather; every PC shows the same on its own COZY: Stylized Weather 3. Time runs on FishNet's shared clock (nothing is
// sent while it simply runs on); each area's weather is one number, sent only when it changes. COZY's own random
// forecast is switched off on every PC, or each player would get different weather.
// Areas ("regions" below) are COZY Biomes: trigger boxes whose weather fades in as your camera gets close. COZY works
// that out on each PC from where its own camera is, so where you are is never sent — only what each area's sky does.
//   • The region with no biome is the open sea outside every area: the Fog.
//   • Every other region is a biome (the Shallows, Driftwood Harbour...). Until its lighthouse is relit it picks from
//     its Unlit list; once relit, from its Relit list (empty = keeps its Unlit list, e.g. Driftwood Harbour, never dark).
// Lanternwake → World → Set Up Weather And Fog builds the biomes around the islands and fills this list.
using System;
using System.Collections.Generic;
using DistantLands.Cozy;
using DistantLands.Cozy.Data;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

[DefaultExecutionOrder(-500)]   // set the time before COZY places the sun this frame
public class WeatherSync : NetworkBehaviour
{
    [Serializable]
    public class WeatherChoice
    {
        public WeatherProfile profile;
        [Tooltip("How often the host picks it. 0 = never by itself (only as a list's first entry, or for tests).")]
        [Min(0f)] public float weight = 1f;
        [Tooltip("How long it lasts once picked (real minutes).")]
        [Min(0.5f)] public float minMinutes = 4f, maxMinutes = 8f;
    }

    [Serializable]
    public class WeatherRegion
    {
        [Tooltip("The name story code uses, e.g. SetRegionRelit(\"Shallows\", true).")]
        public string name = "Region";
        [Tooltip("This area's COZY Biome (a trigger box + COZY Weather module). Empty = the open sea outside every area.")]
        public CozyBiome biome;
        [Tooltip("Until its lighthouse is relit. The first entry is what a new game starts with.")]
        public List<WeatherChoice> unlit = new List<WeatherChoice>();
        [Tooltip("Once its lighthouse is relit. The first entry is what clears in at that moment. Empty = always Unlit.")]
        public List<WeatherChoice> relit = new List<WeatherChoice>();

        public List<WeatherChoice> Choices(bool isRelit) => isRelit && relit.Count > 0 ? relit : unlit;
    }

    [Header("Time of day")]
    [Tooltip("Real minutes for one whole day and night.")]
    [SerializeField, Min(1f)] private float dayMinutes = 24f;
    [Tooltip("✔ = a new game starts at the time COZY shows in the editor (its Time module), so the game opens looking " +
             "exactly like the Scene view. ✘ = it starts at Start Hour.")]
    [SerializeField] private bool startAtSceneTime = true;
    [Tooltip("The hour a new game starts at (0–24), when Start At Scene Time is off.")]
    [SerializeField, Range(0f, 24f)] private float startHour = 8f;

    [Header("Weather per area")]
    [Tooltip("First the open sea (no biome), then each area. Made by Lanternwake → World → Set Up Weather And Fog.")]
    [SerializeField] private List<WeatherRegion> regions = new List<WeatherRegion>();
    [Tooltip("Seconds one weather takes to fade into the next.")]
    [SerializeField, Min(0f)] private float transitionSeconds = 30f;
    // (A new name, so the scenes pick up the new default: it was relightSeconds = 45, 2.5× slower, Jovan 7 Dec.)
    [Tooltip("Seconds an area's sky takes to clear when its lighthouse is relit.")]
    [SerializeField, Min(0f)] private float relightClearSeconds = 18f;

    private readonly SyncVar<double> dayAtZero = new SyncVar<double>();   // the day (in days) when the shared clock read 0
    // Per region, one number: (entry of its current list) × 2 + (1 if its lighthouse is relit). Kept together so a guest
    // can never see a new entry with the old relit state for a frame (they'd point into different lists).
    private readonly SyncList<int> weatherOf = new SyncList<int>();

    private int[] shownWeather;      // every PC: what this PC's COZY was last told, per region (-1 = nothing yet)
    private bool[] shownRelit;
    private CozyWeatherModule[] biomeWeather;
    private double[] nextWeatherAt;  // host: shared clock seconds
    private bool warnedNoRegions;

    public static WeatherSync Instance { get; private set; }
    /// <summary>0–1 through the day (0.5 = noon), the same on every PC.</summary>
    public float TimeOfDay => (float)Frac(dayAtZero.Value + Clock() / DaySeconds);

    /// <summary>Any PC: is the area your camera is in relit? (A relit area's lanterns push the Fog back twice as far.)</summary>
    public bool RelitHere { get { if (weatherOf.Count == 0) return false; int i = RegionAtCamera(); return i >= 0 && i < weatherOf.Count && Relit(i); } }

    /// <summary>The box an area covers (its biome's collider), e.g. to show it on the map. False if it has none.</summary>
    public bool AreaBounds(string region, out Bounds bounds)
    {
        bounds = default;
        int i = IndexOf(region);
        if (i < 0 || regions[i].biome == null || !regions[i].biome.TryGetComponent(out Collider c)) return false;
        bounds = c.bounds;
        return true;
    }

    /// <summary>Is there a weather area with this name?</summary>
    public bool HasRegion(string region) => IndexOf(region) >= 0;

    /// <summary>Has this area's lighthouse been relit? (false for an unknown name)</summary>
    public bool IsRelit(string region) { int i = IndexOf(region); return i >= 0 && Relit(i); }

    /// <summary>The weather this area is showing (or fading into) right now, or null.</summary>
    public WeatherProfile CurrentWeather(string region)
    {
        int i = IndexOf(region);
        if (i < 0 || i >= weatherOf.Count) return null;
        List<WeatherChoice> list = regions[i].Choices(Relit(i));
        int choice = Choice(i);
        return Valid(list, choice) ? list[choice].profile : null;
    }

    private double DaySeconds => Math.Max(60.0, dayMinutes * 60.0);

    private void Awake()
    {
        Instance = this;
        int n = regions.Count;
        shownWeather = new int[n];
        shownRelit = new bool[n];
        biomeWeather = new CozyWeatherModule[n];
        nextWeatherAt = new double[n];
        for (int i = 0; i < n; i++)
        {
            shownWeather[i] = -1;
            if (regions[i].biome != null) biomeWeather[i] = regions[i].biome.GetComponent<CozyWeatherModule>();
        }
        WarnAboutStrayAreas();
    }

    // A weather area (COZY biome) that isn't in the Regions list runs COZY's own random weather, which nobody here
    // controls: a copied "Weather Areas" kept the Shallows foggy after its lighthouse was relit (4 Dec). Say so.
    private void WarnAboutStrayAreas()
    {
        foreach (CozyBiome b in FindObjectsByType<CozyBiome>(FindObjectsInactive.Exclude))
        {
            if (regions.Exists(r => r.biome == b)) continue;
            Debug.LogWarning($"[WeatherSync] Weather area '{b.name}' (under '{(b.transform.parent != null ? b.transform.parent.name : "scene root")}') " +
                             "isn't in WeatherSync's Regions, so its weather is random and never clears. Delete it, or add it to Regions.", b);
        }
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    public override void OnStartServer()
    {
        base.OnStartServer();
        CozyWeather cozy = CozyWeather.instance;
        double start = startAtSceneTime && cozy != null && cozy.timeModule != null && cozy.timeModule.currentTime != null
            ? (float)cozy.timeModule.currentTime    // what the editor showed (the scene's COZY time)
            : startHour / 24.0;
        dayAtZero.Value = start - Clock() / DaySeconds;

        // New game: every lighthouse dark, each area on its first weather. (Week 7's world save will restore the
        // relit lighthouses here instead.)
        weatherOf.Clear();
        for (int i = 0; i < regions.Count; i++)
        {
            int first = FirstValid(regions[i].Choices(false));
            weatherOf.Add(Pack(first, false));
            nextWeatherAt[i] = Clock() + Duration(regions[i].Choices(false), first);
        }
    }

    private void Update()
    {
        if (!IsServerInitialized && !IsClientInitialized) return;   // no game running: COZY does its own thing
        CozyWeather cozy = CozyWeather.instance;
        if (cozy == null) return;

        if (cozy.timeModule != null) cozy.timeModule.currentTime = TimeOfDay;

        if (regions.Count == 0)
        {
            if (!warnedNoRegions) Debug.LogWarning("[WeatherSync] No weather areas yet — run Lanternwake → World → Set Up Weather And Fog.", this);
            warnedNoRegions = true;
            return;
        }

        if (IsServerInitialized)
            for (int i = 0; i < regions.Count && i < weatherOf.Count; i++)
                if (Clock() >= nextWeatherAt[i]) PickNextWeather(i);
        ShowWeather(cozy);
    }

    // ============ Host ============
    private void PickNextWeather(int region)
    {
        List<WeatherChoice> list = regions[region].Choices(Relit(region));
        int current = Choice(region);
        float total = 0f;
        for (int i = 0; i < list.Count; i++) if (i != current && Valid(list, i)) total += list[i].weight;
        int next = Valid(list, current) ? current : FirstValid(list);
        if (total > 0f)
        {
            float roll = UnityEngine.Random.value * total;
            for (int i = 0; i < list.Count; i++)
            {
                if (i == current || !Valid(list, i) || list[i].weight <= 0f) continue;
                roll -= list[i].weight;
                next = i;
                if (roll <= 0f) break;
            }
        }
        if (next != current) weatherOf[region] = Pack(next, Relit(region));
        nextWeatherAt[region] = Clock() + Duration(list, next);
    }

    /// <summary>Host: a lighthouse was relit (or, for tests, put out again). The area's sky clears over Relight
    /// Seconds and from then on picks from its Relit list. Ignored on guests.</summary>
    public void SetRegionRelit(string region, bool isRelit)
    {
        if (!IsServerInitialized) return;
        int i = IndexOf(region);
        if (i < 0) { Debug.LogWarning($"[WeatherSync] No weather area called '{region}'.", this); return; }
        if (Relit(i) == isRelit) return;
        List<WeatherChoice> list = regions[i].Choices(isRelit);
        int first = FirstValid(list);
        weatherOf[i] = Pack(first, isRelit);
        nextWeatherAt[i] = Clock() + Duration(list, first);
        Debug.Log($"[WeatherSync] {regions[i].name} {(isRelit ? "relit" : "dark again")} → {Name(list, first)}", this);
    }

    /// <summary>Host: switch an area to this weather now (story moments). It must be in that area's current list.</summary>
    public void SetWeather(string region, WeatherProfile profile)
    {
        if (!IsServerInitialized) return;
        int i = IndexOf(region);
        if (i < 0) { Debug.LogWarning($"[WeatherSync] No weather area called '{region}'.", this); return; }
        List<WeatherChoice> list = regions[i].Choices(Relit(i));
        int index = list.FindIndex(w => w.profile == profile);
        if (index < 0) { Debug.LogWarning($"[WeatherSync] '{(profile != null ? profile.name : "null")}' isn't in {regions[i].name}'s list.", this); return; }
        weatherOf[i] = Pack(index, Relit(i));
        nextWeatherAt[i] = Clock() + Duration(list, index);
    }

    // ============ Host: the world save ============
    /// <summary>Days since the voyage began; the fraction is the time of day. Same on every PC.</summary>
    public double Day => dayAtZero.Value + Clock() / DaySeconds;

    /// <summary>The hour (0..24), the same on every PC.</summary>
    public float Hour => TimeOfDay * 24f;
    /// <summary>How dark it is: 0 by day, 1 at night (NightMath: dusk 18–20, dawn 5–6).</summary>
    public float Night => NightMath.Factor(Hour);

    /// <summary>Host: each area's lighthouse and current weather, for the world save.</summary>
    public List<RegionWeatherSave> SaveWeather()
    {
        var list = new List<RegionWeatherSave>();
        for (int i = 0; i < regions.Count && i < weatherOf.Count; i++)
            list.Add(new RegionWeatherSave { name = regions[i].name, relit = Relit(i), choice = Choice(i) });
        return list;
    }

    /// <summary>Host: carry on the clock and the weather from a loaded world save. Areas missing from the save (or
    /// whose saved weather no longer exists) keep their new-game weather.</summary>
    public void LoadSave(double day, List<RegionWeatherSave> weather)
    {
        if (!IsServerInitialized) return;
        if (day > 0.0) dayAtZero.Value = day - Clock() / DaySeconds;
        if (weather == null) return;
        foreach (RegionWeatherSave saved in weather)
        {
            int i = IndexOf(saved.name);
            if (i < 0 || i >= weatherOf.Count) continue;
            List<WeatherChoice> list = regions[i].Choices(saved.relit);
            int choice = Valid(list, saved.choice) ? saved.choice : FirstValid(list);
            weatherOf[i] = Pack(choice, saved.relit);
            nextWeatherAt[i] = Clock() + Duration(list, choice);
        }
    }

    // Right-click the component during Play on the host.
    [ContextMenu("Host: Skip To 22:00 (test)")] private void NightForTesting() => SkipToHourForTesting(22f);
    [ContextMenu("Host: Skip To 18:00 Dusk (test)")] private void DuskForTesting() => SkipToHourForTesting(18f);
    [ContextMenu("Host: Skip To Noon (test)")] private void NoonForTesting() => SkipToHourForTesting(12f);

    // Forward only (a new dawn on the way counts, so spawners and loot refill as they would).
    private void SkipToHourForTesting(float hour)
    {
        if (!IsServerInitialized) { Debug.Log("[WeatherSync] Only the host, during Play."); return; }
        double now = Day, target = Math.Floor(now) + hour / 24.0;
        if (target <= now) target += 1.0;
        dayAtZero.Value += target - now;
        Debug.Log($"[WeatherSync] Skipped to {hour:00}:00.", this);
    }

    [ContextMenu("Host: Relight or Darken the Shallows (test)")]
    private void ToggleShallowsForTesting()
    {
        if (!IsServerInitialized) { Debug.Log("[WeatherSync] Only the host, during Play."); return; }
        SetRegionRelit("Shallows", !IsRelit("Shallows"));
    }

    [ContextMenu("Host: Next Weather Where I Am (test)")]
    private void NextWeatherForTesting()
    {
        if (!IsServerInitialized || weatherOf.Count == 0) { Debug.Log("[WeatherSync] Only the host, during Play."); return; }
        int region = RegionAtCamera();
        List<WeatherChoice> list = regions[region].Choices(Relit(region));
        if (list.Count == 0) return;
        int next = Choice(region);
        for (int step = 0; step < list.Count; step++)   // the next entry that has a profile
        {
            next = (next + 1) % list.Count;
            if (Valid(list, next)) break;
        }
        weatherOf[region] = Pack(next, Relit(region));
        nextWeatherAt[region] = Clock() + Duration(list, next);
        Debug.Log($"[WeatherSync] {regions[region].name} → {Name(list, next)}", this);
    }

    // ============ Every PC: switch off effects of weathers that left the mix ============
    // COZY only turns a weather's effect off when it's told "weight 0", and it stops telling a weather anything the
    // moment that weather drops out of the mix (sailing from the open sea into the harbour, respawning on the dock).
    // Its sound, rain, lightning or dark post-processing would then stay stuck at their last strength, so any effect
    // that was playing last frame and isn't now gets its "0" here (after COZY's own Update).
    private readonly HashSet<FXProfile> fxPlaying = new HashSet<FXProfile>();
    private readonly HashSet<FXProfile> fxNow = new HashSet<FXProfile>();

    private void LateUpdate()
    {
        CozyWeather cozy = CozyWeather.instance;
        if (cozy == null || cozy.weatherModule == null || cozy.weatherModule.currentWeatherProfiles == null) return;
        fxNow.Clear();
        foreach (WeatherRelation w in cozy.weatherModule.currentWeatherProfiles)
            if (w != null && w.profile != null && w.weight > 0f && w.profile.FX != null)
                foreach (FXProfile fx in w.profile.FX)
                    if (fx != null) fxNow.Add(fx);
        foreach (FXProfile fx in fxPlaying)
            if (!fxNow.Contains(fx)) fx.PlayEffect(0f);
        fxPlaying.Clear();
        fxPlaying.UnionWith(fxNow);
    }

    // Any PC during Play: what the fog is doing where your camera is right now, so tuning is measured, not guessed.
    // "Hidden" distances use COZY's fog maths: fog depth = profile multiplier × thickness × √distance, reaching
    // Fog Colour 4 (mostly hidden) at Fog Start 3 and Fog Colour 5 (fully hidden) at Fog Start 4.
    // Any PC during Play: which sounds are playing, how loud, and whether any keeps restarting (a sound started again
    // every frame is heard as a buzz). Watches for 2 seconds, then writes one line per sound to the Console.
    [ContextMenu("Check Sounds (test, 2 s)")]
    private void CheckSoundsForTesting()
    {
        if (!Application.isPlaying) { Debug.Log("[WeatherSync] Press Play first, then run Check Sounds while you hear it."); return; }
        StartCoroutine(CheckSounds());
    }

    private System.Collections.IEnumerator CheckSounds()
    {
        var seen = new Dictionary<AudioSource, (float maxVolume, float lastTime, int restarts, int frames)>();
        float start = Time.unscaledTime, end = start + 2f;
        int totalFrames = 0;
        while (Time.unscaledTime < end)
        {
            totalFrames++;
            foreach (AudioSource a in FindObjectsByType<AudioSource>())
            {
                if (!a.isPlaying) continue;
                seen.TryGetValue(a, out var s);
                bool restarted = s.frames > 0 && a.time + 0.01f < s.lastTime;   // the clip jumped back to its start
                seen[a] = (Mathf.Max(s.maxVolume, a.volume), a.time, s.restarts + (restarted ? 1 : 0), s.frames + 1);
            }
            yield return null;
        }
        var text = new System.Text.StringBuilder($"[WeatherSync] Sounds playing over 2 s ({seen.Count}), at {totalFrames / Mathf.Max(0.01f, Time.unscaledTime - start):0} FPS:");
        foreach (var kv in seen)
        {
            AudioSource a = kv.Key;
            if (a == null) continue;
            string clip = a.clip != null ? a.clip.name : "(one-shots)";
            text.Append($"\n  {a.gameObject.name} — clip {clip}, volume up to {kv.Value.maxVolume:0.00}, playing {kv.Value.frames} frames, " +
                        $"restarted {kv.Value.restarts}×{(kv.Value.restarts > 5 ? "  ← keeps restarting (buzz?)" : "")}");
        }
        Debug.Log(text.ToString(), this);
    }

    [ContextMenu("Show Fog Readout (test)")]
    private void FogReadoutForTesting()
    {
        CozyWeather cozy = CozyWeather.instance;
        if (!Application.isPlaying || cozy == null) { Debug.Log("[WeatherSync] Press Play first."); return; }
        var text = new System.Text.StringBuilder("[WeatherSync] Fog readout");
        Camera cam = cozy.cozyCamera;
        text.Append(cam != null ? $"\nCOZY follows camera '{cam.name}' at {cam.transform.position:F0}" : "\nCOZY follows NO camera");
        for (int i = 0; i < regions.Count; i++)
        {
            CozyBiome b = regions[i].biome;
            string strength = b == null ? "whatever the areas leave" : $"{b.weight * 100f:0}%";
            text.Append($"\n  {regions[i].name}: {Name(regions[i].Choices(Relit(i)), Choice(i))}{(Relit(i) ? " (relit)" : "")}, strength here {strength}");
        }
        float depth = cozy.fogDensityMultiplier * cozy.fogDensity;
        if (depth > 0.001f)
        {
            float mostly = Mathf.Pow(cozy.fogStart3 / depth, 2f), fully = Mathf.Pow(cozy.fogStart4 / depth, 2f);
            text.Append($"\nFog thickness {cozy.fogDensity:0.00} (× profile {cozy.fogDensityMultiplier:0.00}): " +
                        $"{cozy.fogColor4.a * 100f:0}% hidden at ~{mostly:0} m, fully hidden at ~{fully:0} m");
        }
        else text.Append("\nNo fog right now (thickness 0).");
        text.Append($"\nSunlight ×{cozy.sunFilter.grayscale:0.00}, colour {cozy.filterSaturation:+0.00;-0.00;0} saturation, " +
                    $"{cozy.filterValue:+0.00;-0.00;0} brightness, fog style {cozy.fogStyle}");
        Debug.Log(text.ToString(), this);
    }

    /// <summary>Any PC: how much your camera is in each area, by name (0–1 each, adding up to 1): COZY's biome blend,
    /// the higher-priority area first (Driftwood Harbour inside the Shallows), the open sea gets what's left.</summary>
    public void AreaMix(Dictionary<string, float> into)
    {
        into.Clear();
        areaOrder.Clear();
        for (int i = 0; i < regions.Count; i++) if (regions[i].biome != null) areaOrder.Add(i);
        areaOrder.Sort((a, b) => regions[b].biome.priority.CompareTo(regions[a].biome.priority));
        float left = 1f;
        foreach (int i in areaOrder)
        {
            float w = Mathf.Clamp01(regions[i].biome.targetWeight) * left;
            into[regions[i].name] = (into.TryGetValue(regions[i].name, out float had) ? had : 0f) + w;
            left -= w;
        }
        int sea = regions.FindIndex(r => r.biome == null);
        if (sea >= 0) into[regions[sea].name] = (into.TryGetValue(regions[sea].name, out float s) ? s : 0f) + left;
    }

    private readonly List<int> areaOrder = new List<int>();

    // The area this PC's camera is mostly in: of the biomes it's at least half inside, the highest priority (Driftwood
    // Harbour sits inside the Shallows and wins there); none → the open sea.
    private int RegionAtCamera()
    {
        int best = -1;
        for (int i = 0; i < regions.Count; i++)
        {
            CozyBiome b = regions[i].biome;
            if (b == null || b.targetWeight < 0.5f) continue;
            if (best < 0 || b.priority > regions[best].biome.priority) best = i;
        }
        if (best >= 0) return best;
        int sea = regions.FindIndex(r => r.biome == null);
        return sea >= 0 ? sea : 0;
    }

    private static double Duration(List<WeatherChoice> list, int index)
    {
        if (!Valid(list, index)) return 600.0;
        WeatherChoice w = list[index];
        return UnityEngine.Random.Range(w.minMinutes, Mathf.Max(w.minMinutes, w.maxMinutes)) * 60.0;
    }

    // ============ Every PC ============
    // Hand each area's weather to its COZY ecosystem (the weather sphere's own one for the open sea, the biome's for an
    // area); COZY fades between them and blends the areas by distance. Someone who has just joined gets everything
    // straight away instead of watching it fade in.
    private void ShowWeather(CozyWeather cozy)
    {
        for (int i = 0; i < regions.Count && i < weatherOf.Count; i++)
        {
            CozyEcosystem ecosystem = regions[i].biome == null
                ? (cozy.weatherModule != null ? cozy.weatherModule.ecosystem : null)
                : (biomeWeather[i] != null ? biomeWeather[i].ecosystem : null);
            if (ecosystem == null || ecosystem.weatherSphere == null) continue;   // COZY still starting up
            if (ecosystem.weatherSelectionMode != CozyEcosystem.EcosystemStyle.automatic)
                ecosystem.weatherSelectionMode = CozyEcosystem.EcosystemStyle.automatic;   // no more random forecast

            bool isRelit = Relit(i);
            int want = Choice(i);
            if (want == shownWeather[i] && isRelit == shownRelit[i]) continue;
            List<WeatherChoice> list = regions[i].Choices(isRelit);
            if (!Valid(list, want)) continue;
            float fade = shownWeather[i] < 0 ? 0f : isRelit != shownRelit[i] ? relightClearSeconds : transitionSeconds;
            Prepare(list[want].profile, cozy);
            ecosystem.SetWeather(list[want].profile, fade);
            shownWeather[i] = want;
            shownRelit[i] = isRelit;
        }
    }

    // COZY only sets up the effects (thunder, rain, sounds, post-processing) of weathers in its own random forecast
    // list, when it starts. Ours aren't in it — we choose the weather — so the first time one of their effects played,
    // it had no weather sphere yet and threw (LW Distant Thunder, 18 Nov). Set each one up before it's first shown.
    private readonly HashSet<FXProfile> preparedFx = new HashSet<FXProfile>();

    private void Prepare(WeatherProfile profile, CozyWeather cozy)
    {
        if (profile == null || profile.FX == null) return;
        foreach (FXProfile effect in profile.FX)
            if (effect != null && preparedFx.Add(effect)) effect.InitializeEffect(cozy);
    }

    // FishNet's shared clock in seconds: this PC's estimate of the host's tick, plus how far into the next tick we are.
    private double Clock()
    {
        if (TimeManager == null) return Time.timeAsDouble;
        return TimeManager.TicksToTime(TimeManager.Tick) + TimeManager.GetTickElapsedAsDouble();
    }

    private static int Pack(int choice, bool isRelit) => choice * 2 + (isRelit ? 1 : 0);
    private int Choice(int region) => region >= 0 && region < weatherOf.Count ? (int)Math.Floor(weatherOf[region] / 2.0) : -1;
    private bool Relit(int region) => region >= 0 && region < weatherOf.Count && (weatherOf[region] & 1) != 0;
    private int IndexOf(string region) => regions.FindIndex(r => string.Equals(r.name, region, StringComparison.OrdinalIgnoreCase));
    private static bool Valid(List<WeatherChoice> list, int index) => index >= 0 && index < list.Count && list[index].profile != null;
    private static int FirstValid(List<WeatherChoice> list) { for (int i = 0; i < list.Count; i++) if (Valid(list, i)) return i; return -1; }
    private static string Name(List<WeatherChoice> list, int index) => Valid(list, index) ? list[index].profile.name : "none";
    private static double Frac(double x) => x - Math.Floor(x);
}
