// Lanternwake - SnapjawSummoning
// Old Snapjaw only rises for four offerings: the key items (Old Anchor, Great Pearl, Ship's Wheel, Old Tooth), each
// found at a Shallows point of interest and carried by hand. Hold E on a coral pillar to place one (any key, any
// pillar); it floats glowing above the pillar, slowly turning. With all four in, the sand rumbles and he rises 3 s later. Lose (he
// digs back in) and the keys stay: hold E on a pillar ("Wake") to call him again. Beaten = done for good.
// A key that isn't on a pillar, lying anywhere or carried by anyone (dropped somewhere unsaved, left on an island at
// quit) comes back at its home spot within ~10 s. The host runs it (rules: SummonState) and saves it as story flags;
// everyone sees the keys on the pillars through one SyncVar.
// Lanternwake → Combat → Set Up Snapjaw Summoning makes this scene object, the key items and their home spots.
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class SnapjawSummoning : NetworkBehaviour
{
    [Tooltip("Old Snapjaw (his Coral Pillars are the four pillars, in his order).")]
    [SerializeField] private SnapjawBoss boss;
    [Tooltip("The four key items, in order: Old Anchor, Great Pearl, Ship's Wheel, Old Tooth.")]
    [SerializeField] private ItemData[] keys = new ItemData[SummonState.Pillars];
    [Tooltip("Where each key lies until it's found (and comes back to if lost): a spot at its point of interest.")]
    [SerializeField] private Transform[] keyHomes = new Transform[SummonState.Pillars];
    [Tooltip("Seconds of rumbling between the 4th key (or Wake) and him rising.")]
    [SerializeField] private float summonDelay = 3f;
    [Tooltip("How close (m) to a pillar a player must be to place a key or wake him.")]
    [SerializeField] private float useDistance = 4f;

    public static SnapjawSummoning Instance { get; private set; }

    // 3 bits per pillar: 0 = empty, 1..4 = key 0..3. Every PC draws the keys from it.
    private readonly SyncVar<int> layout = new SyncVar<int>();
    // A summon is on its way, or the fight is on: no Wake prompt.
    private readonly SyncVar<bool> busy = new SyncVar<bool>();

    // Host
    private SummonState state;
    private bool started;
    private float summonAt = -1f, nextKeyCheck;
    // Every PC
    private readonly GameObject[] shown = new GameObject[SummonState.Pillars];
    private readonly Vector3[] shownAt = new Vector3[SummonState.Pillars];
    private float rumbleUntil, nextRumblePuff;

    private void Awake() => layout.OnChange += (_, _, _) => ShowKeys();

    public override void OnStartNetwork()
    {
        base.OnStartNetwork();
        Instance = this;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        ShowKeys();   // a late joiner: the keys already in
    }

    public override void OnStopNetwork()
    {
        base.OnStopNetwork();
        if (Instance == this) Instance = null;
        started = false;
        summonAt = -1f;
    }

    // ============ Anyone: what the pillars know ============
    public SnapjawBoss Boss => boss;

    public int PillarIndex(CoralPillar pillar)
    {
        if (boss == null || pillar == null) return -1;
        IReadOnlyList<CoralPillar> all = boss.Pillars;
        for (int i = 0; i < all.Count && i < SummonState.Pillars; i++) if (all[i] == pillar) return i;
        return -1;
    }

    /// <summary>Which key sits on a pillar (-1 = none), from the synced layout.</summary>
    public int KeyOn(int pillar) => pillar < 0 || pillar >= SummonState.Pillars ? -1 : ((layout.Value >> (pillar * 3)) & 7) - 1;

    public bool AllIn
    {
        get { for (int p = 0; p < SummonState.Pillars; p++) if (KeyOn(p) < 0) return false; return true; }
    }

    public int KeyIndex(ItemData item)
    {
        if (item == null) return -1;
        for (int i = 0; i < keys.Length; i++) if (keys[i] == item) return i;
        return -1;
    }

    /// <summary>Your PC: holding E on a pillar now would place a key there.</summary>
    public bool CanPlace(int pillar, PlayerInteractor who) =>
        pillar >= 0 && KeyOn(pillar) < 0 && boss != null && boss.Now != SnapjawBoss.State.Beaten &&
        who != null && who.Inventory != null && who.Inventory.CarryingHeavy && KeyIndex(who.Inventory.HeldItem) >= 0;

    /// <summary>Your PC: holding E on a pillar now would wake him (all four in, he's asleep, nothing on its way).</summary>
    public bool CanWake(int pillar) =>
        pillar >= 0 && KeyOn(pillar) >= 0 && AllIn && !busy.Value && boss != null && boss.Now == SnapjawBoss.State.Asleep;

    // ============ Host ============
    private void Update()
    {
        AnimateKeys();
        Rumble();
        if (!IsServerInitialized) return;
        if (!started)
        {
            if (!WorldSave.IsLoaded && WorldSave.Instance != null) return;   // wait for the save
            started = true;
            WorldSave save = WorldSave.Instance;
            state = SummonState.FromFlags(f => save != null && save.HasFlag(f));
            if (save != null && save.StoryStage >= 1 && !state.Defeated) state.OnDefeated();   // beaten before summoning existed
            layout.Value = Pack();
            nextKeyCheck = Time.time + 8f;   // let hotbars and boat items come back from the save first
            return;
        }

        if (summonAt >= 0f && Time.time >= summonAt)
        {
            summonAt = -1f;
            if (boss == null || !boss.Summon()) state.OnFightLost();   // he couldn't rise: let them try again
        }
        else if (state.Active && summonAt < 0f && boss != null)
        {
            if (boss.Now == SnapjawBoss.State.Beaten)
            {
                state.OnDefeated();
                if (WorldSave.Instance != null) { WorldSave.Instance.SetFlag(SummonState.DefeatedFlag); WorldSave.Instance.SaveNow(); }
            }
            else if (boss.Now == SnapjawBoss.State.Asleep) state.OnFightLost();   // dug back in, healed: the keys stay
        }
        busy.Value = state.Active || summonAt >= 0f;
        KeepKeysFindable();
    }

    private int Pack()
    {
        int v = 0;
        for (int p = 0; p < SummonState.Pillars; p++) v |= (state.KeyOnPillar(p) + 1) << (p * 3);
        return v;
    }

    private bool InReach(NetworkObject player, int pillar)
    {
        if (player == null || boss == null || pillar < 0 || pillar >= boss.Pillars.Count) return false;
        Vector3 d = player.transform.position - boss.Pillars[pillar].transform.position;
        d.y = 0f;
        return d.magnitude <= useDistance + boss.Pillars[pillar].Radius;
    }

    [ServerRpc(RequireOwnership = false)]
    public void PlaceServerRpc(int pillar, NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;
        if (!started || state.Defeated || !InReach(player, pillar) || state.KeyOnPillar(pillar) >= 0) return;
        if (!player.TryGetComponent(out PlayerInventory inventory) || !inventory.CarryingHeavy) return;
        int key = KeyIndex(inventory.HeldItem);
        if (key < 0 || state.IsKeyPlaced(key) || !inventory.TakeCarried(keys[key])) return;
        state.Place(pillar, key);
        layout.Value = Pack();
        if (WorldSave.Instance != null) { WorldSave.Instance.SetFlag(SummonState.PlacedFlag(pillar, key)); WorldSave.Instance.SaveNow(); }
        PlacedObserversRpc(pillar);
        Debug.Log($"[Summoning] {keys[key].displayName} on pillar {pillar + 1} ({state.Filled}/4).", this);
        if (state.AllPlaced) BeginSummon();
    }

    [ServerRpc(RequireOwnership = false)]
    public void WakeServerRpc(int pillar, NetworkConnection caller = null)
    {
        if (!started || !InReach(caller?.FirstObject, pillar)) return;
        BeginSummon();
    }

    private void BeginSummon()
    {
        if (boss == null || boss.Now != SnapjawBoss.State.Asleep || summonAt >= 0f || !state.TryBeginFight()) return;
        summonAt = Time.time + summonDelay;
        busy.Value = true;
        RumbleObserversRpc();
        if (Bearing.Instance != null) Bearing.Instance.Say("summon_ready");
        Debug.Log("[Summoning] All four offerings in: Old Snapjaw rises!", this);
    }

    // Lost keys come home: not on a pillar, not lying anywhere, nobody carrying it → a new one at its home spot.
    private void KeepKeysFindable()
    {
        if (state.Defeated || Time.time < nextKeyCheck) return;
        nextKeyCheck = Time.time + 10f;
        WorldItem[] lying = null;
        for (int k = 0; k < keys.Length; k++)
        {
            if (keys[k] == null || state.IsKeyPlaced(k)) continue;
            lying ??= FindObjectsByType<WorldItem>(FindObjectsSortMode.None);
            bool found = false;
            foreach (WorldItem w in lying) if (w != null && w.Data == keys[k] && !w.Taken) { found = true; break; }
            if (!found)
                foreach (PlayerIdentity p in PlayerIdentity.OnServer)
                    if (p != null && p.TryGetComponent(out PlayerInventory inv) && inv.CarryingHeavy && inv.HeldItem == keys[k]) { found = true; break; }
            if (!found) SpawnKey(k);
        }
    }

    private void SpawnKey(int k)
    {
        if (keys[k].worldPrefab == null) return;
        Transform home = k < keyHomes.Length ? keyHomes[k] : null;
        if (home == null) { Debug.LogWarning($"[Summoning] {keys[k].displayName} has no home spot (run Set Up Snapjaw Summoning).", this); return; }
        GameObject go = WorldItem.FromPool(keys[k].worldPrefab, home.position + Vector3.up * 0.4f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        ServerManager.Spawn(go);
        if (go.TryGetComponent(out WorldItem w)) w.SetWashedUp();   // it glints, so it's easy to spot
        Debug.Log($"[Summoning] {keys[k].displayName} is waiting at {home.parent?.name ?? home.name}.", this);
    }

    // ============ Every PC: the looks ============
    // Each placed key floats above its pillar with a warm glow (it stays up there even if he smashes the pillar).
    private void ShowKeys()
    {
        if (boss == null) return;
        for (int p = 0; p < SummonState.Pillars && p < boss.Pillars.Count; p++)
        {
            int key = KeyOn(p);
            if (key < 0 || key >= keys.Length || keys[key] == null)
            {
                if (shown[p] != null) { Destroy(shown[p]); shown[p] = null; }
                continue;
            }
            if (shown[p] != null) continue;
            CoralPillar pillar = boss.Pillars[p];
            var root = new GameObject("Offering " + keys[key].displayName);
            root.transform.SetParent(pillar.transform, true);
            shownAt[p] = new Vector3(pillar.transform.position.x, PillarTop(pillar) + 0.45f, pillar.transform.position.z);
            root.transform.position = shownAt[p];
            if (keys[key].heldModel != null) Instantiate(keys[key].heldModel, root.transform, false);
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = Vector3.up * 0.3f;
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.62f, 0.15f);
            glow.range = 4f;
            glow.intensity = 2f;
            glow.shadows = LightShadows.None;
            shown[p] = root;
        }
    }

    // The top of the pillar's look (measured while it stands; 3 m if it has no parts to measure).
    private static float PillarTop(CoralPillar pillar)
    {
        float top = float.MinValue;
        foreach (Renderer r in pillar.GetComponentsInChildren<Renderer>())
            if (r.GetComponentInParent<SnapjawSummoning>() == null && !r.name.StartsWith("Offering")) top = Mathf.Max(top, r.bounds.max.y);
        return top > float.MinValue ? top : pillar.transform.position.y + 3f;
    }

    // A slow bob and turn, each key a little out of step with the others.
    private void AnimateKeys()
    {
        for (int p = 0; p < shown.Length; p++)
        {
            if (shown[p] == null) continue;
            shown[p].transform.position = shownAt[p] + Vector3.up * (Mathf.Sin(Time.time * 1.6f + p * 1.7f) * 0.12f);
            shown[p].transform.rotation = Quaternion.Euler(0f, Time.time * 35f + p * 90f, 0f);
        }
    }

    // Between the 4th key (or Wake) and him rising: the sand stirs, more and more, round the arena.
    private void Rumble()
    {
        if (boss == null || Time.time >= rumbleUntil || Time.time < nextRumblePuff) return;
        float left = (rumbleUntil - Time.time) / Mathf.Max(0.1f, summonDelay);   // 1 → 0
        nextRumblePuff = Time.time + Mathf.Lerp(0.15f, 0.5f, left);
        Vector3 at = boss.ArenaCentre + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0f, 5f);
        FogWisps.Puff(at + Vector3.up * 0.3f, Mathf.RoundToInt(Mathf.Lerp(10f, 4f, left)));
    }

    [ObserversRpc]
    private void PlacedObserversRpc(int pillar)
    {
        if (boss == null || pillar < 0 || pillar >= boss.Pillars.Count) return;
        Vector3 at = boss.Pillars[pillar].transform.position + Vector3.up * 1f;
        LanternFlare.Play(at, new Color(1f, 0.62f, 0.15f), 2.5f);
    }

    [ObserversRpc]
    private void RumbleObserversRpc()
    {
        if (boss == null) return;
        rumbleUntil = Time.time + summonDelay;
        FogWisps.Puff(boss.ArenaCentre + Vector3.up * 0.5f, 16);
        foreach (CoralPillar p in boss.Pillars)
            if (p != null) FogWisps.Puff(p.transform.position + Vector3.up * 0.5f, 6);
    }
}
