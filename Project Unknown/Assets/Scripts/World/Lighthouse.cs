// Lanternwake - Lighthouse
// A region's dark lighthouse (first: the Shallows, on top of Coral Steps). Carry the Ember Heart (Old Snapjaw's) to
// the lamp cradle at its foot and press E to set it in; then the crew holds E together to wake it (6 s alone, faster
// with more hands; let go and it slowly cools). Relit: the lamp blazes and its beam turns, the area's sky clears over
// 18 s and picks from its Relit weathers (WeatherSync), the whole area fills in on the map table, its places go on the
// chart, fewer creatures live there (CreatureSpawner), and lanterns hold the Fog back twice as far there (FogLayer).
// Relit is forever: the save keeps it (story stage 2), and a placed heart is kept too ("<region> heart placed").
// Relit also pays the crew (Sea Glass Reward) and a Lens Shard rises from the cradle: the crew carries it home to the
// Lens Stand in Driftwood Harbour. A shard that went missing (left on the island when the game closed) comes back
// to the cradle.
// The host decides; everyone sees it through two SyncVars. Lanternwake → World → Add Shallows Lighthouse At Scene View
// builds a placeholder tower with one.
// Every region has its own: only the first (the Shallows) moves the story stage on, the others remember "<region> relit".
// Lanternfall's stands inside the great lens (Lanternwake → World → Mistwood → 3. Add Lanternfall Light).
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class Lighthouse : NetworkBehaviour, IInteractable, ISharedHold
{
    public enum Stage : byte { Dark, HeartIn, Lit }

    [Tooltip("The WeatherSync region this lighthouse belongs to.")]
    [SerializeField] private string region = "Shallows";
    [Tooltip("What wakes it: the Ember Heart (Lanternwake → Combat → Create Snapjaw Items).")]
    [SerializeField] private ItemData emberHeart;
    [Tooltip("Seconds of holding E to wake it, alone.")]
    [SerializeField, Min(0.5f)] private float kindleSeconds = 6f;
    [Tooltip("Each extra crewmate holding adds this much speed (0.5: two of you take 4 s, four take 2.4 s).")]
    [SerializeField, Min(0f)] private float extraHand = 0.5f;
    [Tooltip("Nobody holding: the kindling cools back this much a second (share of the bar).")]
    [SerializeField, Min(0f)] private float coolPerSecond = 0.2f;
    [Tooltip("Host check: how close a player must be to place the heart or hold E (m). A bit more than the reach, for lag.")]
    [SerializeField, Min(1f)] private float useDistance = 4f;
    [Tooltip("Places that go on the crew's chart when it's relit.")]
    [SerializeField] private string[] chartPlaces = { "Coral Steps" };
    [Tooltip("Sea Glass the crew gets when it's relit (placeholder: cheap for now).")]
    [SerializeField, Min(0)] private int seaGlassReward = 400;
    [Tooltip("What it gives when relit (Lanternwake → World → Create Lens Shard Item).")]
    [SerializeField] private ItemData lensShard;
    [Tooltip("Which shard this is on the Lens Stand (the Shallows = 1).")]
    [SerializeField, Range(1, 3)] private int lensOrder = 1;
    [Tooltip("The story stage this one belongs to (the Shallows = 2). 0 = it doesn't touch the story stage, only its own save flag.")]
    [SerializeField, Min(0)] private int storyStage = 2;
    [Tooltip("Where the Lens Shard appears. Empty = above the heart.")]
    [SerializeField] private Transform shardSpot;
    [Tooltip("The map fills in the region's weather box; with no box, this many metres round the lighthouse (X, Z).")]
    [SerializeField] private Vector2 revealSize = new Vector2(900f, 900f);

    [Header("Look (placeholder; found by name if empty)")]
    [Tooltip("The Ember Heart sitting in the cradle (\"Heart\"), shown once it's placed.")]
    [SerializeField] private GameObject heart;
    [Tooltip("The lamp at the top (\"Lamp\"): glows once relit; its Light lights the hill.")]
    [SerializeField] private Transform lamp;
    [Tooltip("The turning beam (\"Beam\"): soft light cones, plus spotlights that sweep the sea.")]
    [SerializeField] private Transform beam;
    [Tooltip("The lens in the lamp room (\"Lens\" under the lamp): turns with the beam.")]
    [SerializeField] private Transform lens;
    [SerializeField] private float beamDegreesPerSecond = 24f;

    [Header("Light once relit (all can be tuned during Play)")]
    [Tooltip("How bright the soft beam cones are (replaces the beam material's Intensity).")]
    [SerializeField, Range(0f, 4f)] private float beamGlow = 1.4f;
    [Tooltip("Brightness of each beam's spotlight (URP lights fade with distance squared, so it's big).")]
    [SerializeField, Min(0f)] private float beamLightPower = 6000f;
    [Tooltip("How far the beam spotlights reach (m).")]
    [SerializeField, Min(10f)] private float beamRange = 300f;
    [Tooltip("How brightly the lens glows.")]
    [SerializeField, Min(0f)] private float lensGlow = 8f;
    [Tooltip("The lamp's own round light, which lights the hill round the tower: brightness.")]
    [SerializeField, Min(0f)] private float lampLightPower = 15f;
    [Tooltip("...and how far it reaches (m).")]
    [SerializeField, Min(5f)] private float lampRange = 80f;

    private static readonly Color Amber = new Color(1f, 0.62f, 0.15f);

    private readonly SyncVar<byte> stage = new SyncVar<byte>();
    private readonly SyncVar<float> progress = new SyncVar<float>(0f, new SyncTypeSettings(0.05f));

    // Host
    private bool checkedSave;
    private float nextShardCheck;
    private readonly List<PlayerInteractor> holders = new List<PlayerInteractor>();
    // Every PC
    private Renderer[] heartLooks, lampLooks, beamLooks;
    private Light heartLight, lampLight;
    private Light[] beamLights;
    private MaterialPropertyBlock block;
    private float shownLit;

    public Stage Now => (Stage)stage.Value;
    public string Region => region;
    private string HeartFlag => $"{region} heart placed";
    private string RelitFlag => $"{region} relit";

    /// <summary>This region's lighthouse in the open scene, or null.</summary>
    public static Lighthouse Of(string region)
    {
        foreach (Lighthouse l in FindObjectsByType<Lighthouse>())
            if (l.region == region) return l;
        return null;
    }

    private void Awake()
    {
        if (heart == null) heart = transform.Find("Cradle/Heart")?.gameObject ?? transform.Find("Heart")?.gameObject;
        if (lamp == null) lamp = transform.Find("Lamp");
        if (beam == null && lamp != null) beam = lamp.Find("Beam");
        if (lens == null && lamp != null) lens = lamp.Find("Lens");
        heartLooks = heart != null ? heart.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        heartLight = heart != null ? heart.GetComponentInChildren<Light>(true) : null;
        beamLooks = beam != null ? beam.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        beamLights = beam != null ? beam.GetComponentsInChildren<Light>(true) : new Light[0];
        // The lamp's own glow light is the one that isn't a beam's spotlight.
        if (lamp != null)
            foreach (Light l in lamp.GetComponentsInChildren<Light>(true))
                if (beam == null || !l.transform.IsChildOf(beam)) { lampLight = l; break; }
        var lampList = new List<Renderer>();
        if (lamp != null)
            foreach (Renderer r in lamp.GetComponentsInChildren<Renderer>(true))
                if (beam == null || !r.transform.IsChildOf(beam)) lampList.Add(r);
        lampLooks = lampList.ToArray();
        block = new MaterialPropertyBlock();
    }

    private void Update()
    {
        if (IsServerInitialized) Think(Time.deltaTime);
        if (IsClientInitialized || IsServerInitialized) Show(Time.deltaTime);
    }

    // ============ Host ============
    private void Think(float dt)
    {
        if (!checkedSave)
        {
            if (!WorldSave.IsLoaded && WorldSave.Instance != null) return;
            checkedSave = true;
            WorldSave save = WorldSave.Instance;
            bool relit = (WeatherSync.Instance != null && WeatherSync.Instance.IsRelit(region)) ||
                         (save != null && (save.HasFlag(RelitFlag) || (storyStage > 0 && save.StoryStage >= storyStage)));
            if (relit) { stage.Value = (byte)Stage.Lit; progress.Value = 1f; }
            else if (WorldSave.Instance != null && WorldSave.Instance.HasFlag(HeartFlag)) stage.Value = (byte)Stage.HeartIn;
            nextShardCheck = Time.time + 8f;   // let hotbars and boat items come back from the save first
            return;
        }
        if (Now == Stage.Lit) { KeepShardFindable(); return; }
        if (Now != Stage.HeartIn) return;

        holders.RemoveAll(h => h == null || !CanReach(h.transform) ||
                               (h.TryGetComponent(out PlayerHealth health) && health.IsDowned));
        int n = holders.Count;
        if (n > 0) progress.Value = Mathf.Min(1f, progress.Value + dt / kindleSeconds * (1f + extraHand * (n - 1)));
        else if (progress.Value > 0f) progress.Value = Mathf.Max(0f, progress.Value - dt * coolPerSecond);
        if (progress.Value >= 1f) Relight();
    }

    private bool CanReach(Transform player) => Vector3.Distance(player.position, ClosestPoint(player.position)) <= useDistance;

    // Distance is measured to the lighthouse's nearest collider (the cradle sits out from the tower's middle).
    private Vector3 ClosestPoint(Vector3 from)
    {
        Vector3 best = transform.position;
        float bestSq = float.MaxValue;
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (!c.enabled) continue;
            Vector3 p = c.ClosestPoint(from);
            float sq = (p - from).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = p; }
        }
        return best;
    }

    [ServerRpc(RequireOwnership = false)]
    private void PlaceServerRpc(NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;
        if (emberHeart == null || player == null || Now != Stage.Dark || !CanReach(player.transform)) return;
        if (!player.TryGetComponent(out PlayerInventory inventory) || !inventory.TakeCarried(emberHeart)) return;
        stage.Value = (byte)Stage.HeartIn;
        progress.Value = 0f;
        if (WorldSave.Instance != null) { WorldSave.Instance.SetFlag(HeartFlag); WorldSave.Instance.SaveNow(); }
        Debug.Log($"[Lighthouse] The {emberHeart.displayName} is in the {region} lamp. Hold E together to wake it.", this);
    }

    [ServerRpc(RequireOwnership = false)]
    private void HoldServerRpc(bool holding, NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;
        if (player == null || !player.TryGetComponent(out PlayerInteractor who)) return;
        if (!holding) { holders.Remove(who); return; }
        if (Now == Stage.HeartIn && CanReach(player.transform) && !holders.Contains(who)) holders.Add(who);
    }

    private void Relight()
    {
        stage.Value = (byte)Stage.Lit;
        progress.Value = 1f;
        holders.Clear();
        if (WeatherSync.Instance != null)
        {
            if (WeatherSync.Instance.HasRegion(region)) WeatherSync.Instance.SetRegionRelit(region, true);
            Bounds area;
            bool hasArea = WeatherSync.Instance.AreaBounds(region, out area);
            if (CrewMap.Instance != null)
                CrewMap.Instance.RevealArea(hasArea ? area.center : transform.position,
                                            hasArea ? new Vector2(area.size.x, area.size.z) : revealSize);
        }
        else if (CrewMap.Instance != null) CrewMap.Instance.RevealArea(transform.position, revealSize);
        if (CrewChart.Instance != null) foreach (string place in chartPlaces) CrewChart.Instance.Reveal(place);
        if (CrewPurse.Instance != null && seaGlassReward > 0) CrewPurse.Instance.Add(seaGlassReward);
        SpawnShard();
        if (WorldSave.Instance != null)
        {
            WorldSave.Instance.SetFlag(RelitFlag);
            if (storyStage > 0) WorldSave.Instance.StoryStage = Mathf.Max(WorldSave.Instance.StoryStage, storyStage);
            WorldSave.Instance.SaveNow();
        }
        RelitObserversRpc();
        Debug.Log($"[Lighthouse] The {region} lighthouse is relit!", this);
    }

    // The Lens Shard rises out of the cradle (where the heart was) and drops beside it.
    private void SpawnShard()
    {
        if (lensShard == null || lensShard.worldPrefab == null) { Debug.LogWarning("[Lighthouse] No Lens Shard item set (Create Lens Shard Item).", this); return; }
        Vector3 from = shardSpot != null ? shardSpot.position : heart != null ? heart.transform.position + Vector3.up * 0.4f : transform.position + transform.forward * 3f + Vector3.up * 1.5f;
        GameObject go = WorldItem.FromPool(lensShard.worldPrefab, from, Quaternion.identity);
        ServerManager.Spawn(go);
        if (go.TryGetComponent(out WorldItem w)) w.Launch(Vector3.up * 2.5f + transform.forward * 1.2f);
        Debug.Log($"[Lighthouse] A Lens Shard rises from the {region} lamp.", this);
    }

    // Lit, and its shard isn't on the Lens Stand yet: if no one has it and it's nowhere in the world (it was left on the
    // island when the game closed: only boat items are saved), a new one appears at the cradle.
    private void KeepShardFindable()
    {
        if (lensShard == null || Time.time < nextShardCheck) return;
        nextShardCheck = Time.time + 10f;
        if (LensStand.Instance == null || LensStand.Instance.Placed >= lensOrder) return;
        foreach (WorldItem w in FindObjectsByType<WorldItem>())
            if (w != null && w.Data == lensShard && !w.Taken) return;
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
            if (p != null && p.TryGetComponent(out PlayerInventory inv) && inv.CarryingHeavy && inv.HeldItem == lensShard) return;
        SpawnShard();
    }

    // ============ Your own PC: the E prompt ============
    public bool SharedHoldNow => Now == Stage.HeartIn;
    public float SharedProgress => progress.Value;

    public bool CanInteract(PlayerInteractor who) =>
        Now == Stage.HeartIn || (Now == Stage.Dark && Carrying(who));

    public string GetPrompt(PlayerInteractor who) =>
        Now == Stage.HeartIn ? "Light the lamp" : Now == Stage.Dark && Carrying(who) ? $"Place the {emberHeart.displayName}" : null;

    public void Interact(PlayerInteractor who)
    {
        if (Now == Stage.Dark) PlaceServerRpc();
    }

    public void SetHolding(PlayerInteractor who, bool holding) => HoldServerRpc(holding);

    private bool Carrying(PlayerInteractor who) =>
        emberHeart != null && who != null && who.Inventory != null && who.Inventory.CarryingHeavy && who.Inventory.HeldItem == emberHeart;

    // ============ Everyone: how it looks ============
    [ObserversRpc(RunLocally = true)]
    private void RelitObserversRpc()
    {
        if (lamp != null) LanternFlare.Play(lamp.position, Amber, 30f);
        if (heart != null) LanternFlare.Play(heart.transform.position, Amber, 6f);
    }

    private void Show(float dt)
    {
        Stage s = Now;
        float p = progress.Value;
        if (heart != null && heart.activeSelf != (s != Stage.Dark)) heart.SetActive(s != Stage.Dark);

        // The heart glows brighter as the crew wakes it, flickering like an ember; steady once lit.
        float ember = s == Stage.Lit ? 3f : s == Stage.HeartIn ? 0.6f + 2.4f * p + Mathf.Sin(Time.time * 11f) * 0.15f * (1f - p) : 0f;
        Glow(heartLooks, Amber * ember);
        if (heartLight != null) { heartLight.enabled = ember > 0f; heartLight.intensity = 1f + ember; }

        // The lamp blazes up once relit (eased in over 2 s) and its beam turns.
        shownLit = Mathf.MoveTowards(shownLit, s == Stage.Lit ? 1f : 0f, dt / 2f);
        Glow(lampLooks, Amber * (lensGlow * shownLit));
        if (lampLight != null)
        {
            lampLight.enabled = shownLit > 0f;
            lampLight.intensity = lampLightPower * shownLit;
            lampLight.range = lampRange;
        }
        // Beam and lens turn about the tower's own up (not the parts' axes, which depend on how the model was
        // exported), speeding up and fading in with the lamp.
        Quaternion turn = Quaternion.AngleAxis(beamDegreesPerSecond * shownLit * dt, transform.up);
        if (beam != null)
        {
            bool on = shownLit > 0.01f;
            if (beam.gameObject.activeSelf != on) beam.gameObject.SetActive(on);
            beam.rotation = turn * beam.rotation;
            foreach (Renderer r in beamLooks)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetFloat("_Fade", shownLit);
                block.SetFloat("_Intensity", beamGlow);
                r.SetPropertyBlock(block);
            }
            foreach (Light l in beamLights)
                if (l != null) { l.enabled = on; l.intensity = beamLightPower * shownLit; l.range = beamRange; }
        }
        if (lens != null) lens.rotation = turn * lens.rotation;
    }

    private void Glow(Renderer[] renderers, Color colour)
    {
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", colour);
            r.SetPropertyBlock(block);
            // (Materials meant to glow come with Emission already on: the setup menus do it. Switching it on here
            // would light up shared materials too: the lens frame shares the railing's metal.)
        }
    }

    // ============ Test tools (right-click the component's header during Play, as the host) ============
    [ContextMenu("Host: Place Heart (test)")]
    private void PlaceForTesting()
    {
        if (!IsServerInitialized || Now != Stage.Dark) return;
        stage.Value = (byte)Stage.HeartIn;
        progress.Value = 0f;
    }

    [ContextMenu("Host: Relight Now (test)")]
    private void RelightForTesting() { if (IsServerInitialized && Now != Stage.Lit) Relight(); }

    [ContextMenu("Host: Put It Out (test, undoes relit)")]
    private void PutOutForTesting()
    {
        if (!IsServerInitialized) return;
        stage.Value = (byte)Stage.Dark;
        progress.Value = 0f;
        holders.Clear();
        if (WeatherSync.Instance != null && WeatherSync.Instance.HasRegion(region)) WeatherSync.Instance.SetRegionRelit(region, false);
        if (WorldSave.Instance != null)
        {
            if (storyStage > 0) WorldSave.Instance.StoryStage = Mathf.Min(WorldSave.Instance.StoryStage, storyStage - 1);
            WorldSave.Instance.ClearFlag(RelitFlag);
            WorldSave.Instance.ClearFlag(HeartFlag);
        }
        Debug.Log($"[Lighthouse] {region} lighthouse put out (test). The map and chart keep what they showed.", this);
    }
}
