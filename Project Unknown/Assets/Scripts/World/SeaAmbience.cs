// Lanternwake - SeaAmbience
// The sound of the world around you, built from COZY's own ambience sounds:
//  - A wind bed that never stops: COZY's Meadow Wind near land, its Arctic Wind out at sea (open water is louder),
//    both a little stronger when COZY's wind picks up.
//  - COZY's land sounds (birds, owls, crickets, pond, forest) only near an island: COZY plays its ambience everywhere,
//    which put forest birds in the middle of the ocean. They fade out between 50 m and 170 m from land.
//  - COZY's own wind ambiences play at half volume (the bed already carries the wind); its "futuristic radio" (the
//    Wisps ambience) is silenced, it doesn't belong at sea.
//  - Waves (downloaded, by name through Sfx): waves_shore near land, waves_open at sea. Silent until the files exist.
//  - Underwater the weather side drops to 40 % (SoundMix muffles it on top).
// Volumes go through SoundMix (Settings → AUDIO → Weather). Needs no scene setup: it starts itself.
// Land is found from Unity Terrains; Region 2+ islands are Blender meshes and will need adding here then.
using DistantLands.Cozy;
using DistantLands.Cozy.Data;
using UnityEngine;

public class SeaAmbience : MonoBehaviour
{
    private const float LandNear = 50f, LandFar = 170f;   // birds full / gone (metres from land)
    private const float SampleEvery = 0.5f;
    private static readonly float[] Radii = { 0f, 30f, 60f, 100f, 140f, 180f };
    // Overall loudness: our wind + waves, and COZY's own ambience sounds (Jovan, 7 Dec: "ambience too loud").
    private const float BedLoudness = 0.6f, CozyLoudness = 0.8f;   // Jovan, 7 Dec: "weather louder just a bit"

    private AudioSource shoreWind, seaWind, shoreWaves, openWaves;
    private float land;          // 1 = on or right by an island, 0 = open sea (smoothed)
    private float landTarget, nextSample;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (FindAnyObjectByType<SeaAmbience>() != null) return;
        var go = new GameObject("SeaAmbience") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        go.AddComponent<SeaAmbience>();
    }

    private void Start()
    {
        // COZY's sound profiles live in its Resources folder, so their clips can be loaded without any Inspector setup.
        shoreWind = Bed("Profiles/FX/Audio FX/Meadow Wind SFX");
        seaWind = Bed("Profiles/FX/Audio FX/Arctic Wind SFX");
        shoreWaves = Sfx.Loop("waves_shore", transform, 0f, SoundChannel.Ambience);
        openWaves = Sfx.Loop("waves_open", transform, 0f, SoundChannel.Ambience);
    }

    private AudioSource Bed(string profile)
    {
        AudioFX fx = Resources.Load<AudioFX>(profile);
        if (fx == null || fx.clip == null) { Debug.LogWarning($"[SeaAmbience] COZY sound not found: {profile}"); return null; }
        var holder = new GameObject(fx.name);   // one object each, so each has its own ChannelVolume
        holder.transform.SetParent(transform, false);
        var source = holder.AddComponent<AudioSource>();
        source.clip = fx.clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;   // all around you
        source.volume = 0f;
        source.time = Random.Range(0f, fx.clip.length);   // the two loops never line up the same way
        SoundMix.Route(source, SoundChannel.Ambience);
        return source;
    }

    private void Update()
    {
        CozyWeather weather = CozyWeather.instance;
        Camera cam = Camera.main;
        bool active = weather != null && cam != null;

        if (active && Time.unscaledTime >= nextSample)
        {
            nextSample = Time.unscaledTime + SampleEvery;
            landTarget = Mathf.InverseLerp(LandFar, LandNear, NearestLand(cam.transform.position));
        }
        land = Mathf.MoveTowards(land, landTarget, Time.unscaledDeltaTime * 0.25f);   // ~4 s to cross over

        bool under = UnderwaterView.CameraUnderwater;
        float wind = weather != null && weather.windModule != null ? Mathf.Clamp01(weather.windModule.windAmount) : 0.5f;
        float strength = (0.7f + 0.6f * wind) * (under ? 0.4f : 1f) * BedLoudness;   // + SoundMix's muffle underwater
        SetBed(shoreWind, active ? 0.20f * land * strength : 0f);
        SetBed(seaWind, active ? (0.12f + 0.30f * (1f - land)) * strength : 0f);
        float waves = (under ? 0.4f : 1f) * BedLoudness;
        SetBed(shoreWaves, active ? 0.45f * land * waves : 0f);
        SetBed(openWaves, active ? (0.15f + 0.25f * (1f - land)) * waves : 0f);

        if (weather != null && weather.audioFXParent != null) ShapeCozySounds(weather.audioFXParent, under);
    }

    private static void SetBed(AudioSource source, float target)
    {
        if (source == null) return;
        // Ease towards the target; the ChannelVolume beside it applies the Weather slider on top.
        ChannelVolume cv = source.GetComponent<ChannelVolume>();
        float now = cv != null ? cv.BaseVolume : source.volume;
        source.volume = Mathf.MoveTowards(now, target, Time.unscaledDeltaTime * 0.2f);
        if (source.volume > 0.001f) { if (!source.isPlaying) source.Play(); }
        else if (source.isPlaying) source.Pause();
    }

    // COZY makes one AudioSource per sound, named after its sound profile ("Birds SFX", "Owl SFX"...).
    private void ShapeCozySounds(Transform parent, bool under)
    {
        foreach (Transform child in parent)
        {
            ChannelVolume cv = child.GetComponent<ChannelVolume>();
            if (cv == null) continue;   // SoundMix routes it within a second
            string n = child.name.ToLowerInvariant();
            float extra =
                n.Contains("radio") ? 0f :
                n.Contains("bird") || n.Contains("owl") || n.Contains("cricket") || n.Contains("pond") || n.Contains("forest") ? land :
                n.Contains("wind") ? 0.5f : 1f;
            if (under) extra *= 0.4f;
            extra *= CozyLoudness;
            cv.Extra = extra;
        }
    }

    // Metres to the nearest land, roughly: terrain heights above the sea in 8 directions at a few distances.
    private static float NearestLand(Vector3 at)
    {
        Terrain[] terrains = Terrain.activeTerrains;
        if ((terrains == null || terrains.Length == 0) && MeshIsland.All.Count == 0) return float.MaxValue;
        float sea = Ocean.Instance != null ? Ocean.Instance.SeaLevel : 0f;
        foreach (float r in Radii)
        {
            int directions = r == 0f ? 1 : 8;
            for (int i = 0; i < directions; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector3 p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (IsLand(terrains, p, sea)) return r;
            }
        }
        return float.MaxValue;
    }

    private static bool IsLand(Terrain[] terrains, Vector3 p, float sea)
    {
        foreach (MeshIsland isle in MeshIsland.All) if (isle.TryHeight(p.x, p.z, out float ground) && ground > sea + 0.5f) return true;
        foreach (Terrain t in terrains)
        {
            if (t == null || t.terrainData == null) continue;
            Vector3 tp = t.transform.position, ts = t.terrainData.size;
            if (p.x < tp.x || p.z < tp.z || p.x > tp.x + ts.x || p.z > tp.z + ts.z) continue;
            if (tp.y + t.SampleHeight(p) > sea + 0.5f) return true;
        }
        return false;
    }
}
