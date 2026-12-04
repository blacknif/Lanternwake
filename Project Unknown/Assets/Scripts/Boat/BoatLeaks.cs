// Lanternwake - BoatLeaks
// Leaks and water in the boat (week 6). Ram something hard (faster than Bump Speed straight into it) and the hull
// springs a leak at the HullLeak spot nearest the bump: at most 3 at once, at least 3 s apart. Each open leak lets water
// in (one leak fills the boat in 2.5 min, three in under one); the water shows on the deck, rising to knee height, the
// boat sits lower and gets slower (down to 40 % of its speed when full). Fix every leak and the water drains away in
// about 20 s. If it fills up, the screen fades and boat and crew wash up at the home harbour's dock, holes fixed,
// nothing lost.
// The host decides all of it (bumps happen in the host's physics); everyone sees the same leaks (a bit mask) and water
// level. Lives on the Boat (it needs the boat's Rigidbody to feel bumps). Lanternwake → Boat → Add Leaks sets it up.
// Test during Play: right-click this component → Host: Make A Leak / Fix All Leaks / Fill The Boat (test).
using System.Collections;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class BoatLeaks : NetworkBehaviour
{
    [Tooltip("Places the hull can leak (HullLeak). Found under the boat if empty.")]
    [SerializeField] private HullLeak[] spots;
    [Tooltip("The water in the boat: a flat shape just under the deck that rises as it fills.")]
    [SerializeField] private Transform water;

    [Header("Leaking")]
    [Tooltip("Hitting something faster than this, straight into it (m/s), springs a leak. Docking gently never does.")]
    [SerializeField, Min(0.5f)] private float bumpSpeed = 2.5f;
    [SerializeField, Range(1, 8)] private int maxLeaks = 3;
    [Tooltip("At least this long between two new leaks (s), so one crash doesn't make three.")]
    [SerializeField, Min(0f)] private float leakCooldown = 3f;

    [Header("Water")]
    [Tooltip("With ONE leak, the boat is full after this long (s). Two leaks fill it twice as fast, and so on.")]
    [SerializeField, Min(5f)] private float fillSecondsOneLeak = 150f;
    [Tooltip("With every leak fixed, a full boat is dry again after this long (s).")]
    [SerializeField, Min(1f)] private float drainSeconds = 20f;
    [Tooltip("How high the water stands above its start when the boat is full (m): about knee height.")]
    [SerializeField, Min(0.05f)] private float fullDepth = 0.4f;
    [Tooltip("Full of water, the boat keeps only this share of its speed.")]
    [SerializeField, Range(0.1f, 1f)] private float speedWhenFull = 0.4f;
    [Tooltip("Full of water, the boat weighs this much more (0.35 = sits 35 % deeper).")]
    [SerializeField, Range(0f, 1f)] private float extraWeightWhenFull = 0.35f;

    [Header("Repairs")]
    [Tooltip("Host check: how close you must be to a leak to fix it (m). A bit more than your reach, for lag.")]
    [SerializeField, Min(1f)] private float repairDistance = 3.5f;

    private readonly SyncVar<int> openLeaks = new SyncVar<int>();   // bit i = spot i is leaking
    private readonly SyncVar<float> level = new SyncVar<float>(new SyncTypeSettings(0.25f));   // 0 dry .. 1 full

    private Rigidbody body;
    private BoatEngine engine;
    private BoatBuoyancy buoyancy;
    private int shownLeaks;
    private float shownLevel, lastLeakTime = -100f, waterRestY, dryUntil;
    private bool washing;

    /// <summary>How full the boat is (0 dry .. 1 full), as this PC shows it.</summary>
    public float Level => shownLevel;
    /// <summary>How many holes are leaking right now (Bearing notices new ones).</summary>
    public int LeakCount { get { int n = 0, bits = openLeaks.Value; while (bits != 0) { n += bits & 1; bits >>= 1; } return n; } }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        engine = GetComponent<BoatEngine>();
        buoyancy = GetComponent<BoatBuoyancy>();
        if (spots == null || spots.Length == 0) spots = GetComponentsInChildren<HullLeak>(true);
        // The same hierarchy on every PC, so spot number i is the same place everywhere (that's what the host sends).
        for (int i = 0; i < spots.Length; i++) spots[i].Bind(this, i);
        if (water != null) { waterRestY = water.localPosition.y; water.gameObject.SetActive(false); }
    }

    private static int Count(int mask)
    {
        int n = 0;
        for (; mask != 0; mask &= mask - 1) n++;
        return n;
    }

    // ============ Host ============
    private void FixedUpdate()
    {
        if (!IsServerInitialized || washing) return;
        int open = Count(openLeaks.Value);
        float dt = Time.fixedDeltaTime;
        float fill = fillSecondsOneLeak * BoatUpgrades.HullFillScale;   // a better hull lets water in slower
        float next = open > 0 ? level.Value + open * dt / fill : level.Value - dt / drainSeconds;
        next = Mathf.Clamp01(next);
        if (!Mathf.Approximately(next, level.Value)) level.Value = next;

        // Heavier and slower the fuller it is (the host runs the boat's physics).
        if (engine != null) engine.SpeedScale = Mathf.Lerp(1f, speedWhenFull, level.Value);
        if (buoyancy != null) buoyancy.ExtraWeight = extraWeightWhenFull * level.Value;

        if (level.Value >= 1f) StartCoroutine(WashUp());
    }

    // Bumps: only the host's boat is real physics, so only the host feels them.
    private void OnCollisionEnter(Collision collision)
    {
        if (!IsServerInitialized || washing || collision.contactCount == 0) return;
        if (GameLayers.Item >= 0 && collision.gameObject.layer == GameLayers.Item) return;   // loot bumping about
        if (collision.rigidbody != null && collision.rigidbody.mass < body.mass * 0.5f) return;   // anything light
        ContactPoint contact = collision.GetContact(0);
        float impact = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));   // straight into it, not a scrape
        if (impact < bumpSpeed + BoatUpgrades.HullBumpBonus) return;   // a better hull shrugs off harder bumps
        MakeLeak(contact.point);
    }

    // A new leak at the free spot nearest this point (world), if there's room and it's been long enough.
    private void MakeLeak(Vector3 near)
    {
        if (Time.time - lastLeakTime < leakCooldown || Count(openLeaks.Value) >= Mathf.Max(1, maxLeaks - BoatUpgrades.HullFewerLeaks)) return;
        Vector3 local = transform.InverseTransformPoint(near);
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < spots.Length && i < 31; i++)
        {
            if ((openLeaks.Value & (1 << i)) != 0 || spots[i] == null) continue;
            Vector3 d = transform.InverseTransformPoint(spots[i].transform.position) - local;
            float distance = d.x * d.x + d.z * d.z;   // along the hull, whatever the height
            if (distance < bestDistance) { bestDistance = distance; best = i; }
        }
        if (best < 0) return;
        lastLeakTime = Time.time;
        openLeaks.Value |= 1 << best;
        LeakObserversRpc(best);
    }

    /// <summary>Host: a creature rammed the hull here (the eel). Makes a leak like a hard bump, same cooldown and limit.</summary>
    public void CreatureBump(Vector3 point)
    {
        if (IsServerInitialized && !washing) MakeLeak(point);
    }

    /// <summary>Your own PC (HullLeak): ask the host to fix leak i with what you're holding.</summary>
    public void RequestRepair(int spot) => RepairServerRpc(spot);

    [ServerRpc(RequireOwnership = false)]
    private void RepairServerRpc(int spot, NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;
        if (player == null || spot < 0 || spot >= spots.Length || (openLeaks.Value & (1 << spot)) == 0) return;
        if (Vector3.Distance(player.transform.position, spots[spot].transform.position) > repairDistance) return;   // too far
        PlayerInventory inventory = player.GetComponent<PlayerInventory>();
        ItemData held = inventory != null ? inventory.HeldItem : null;
        if (held == null || held.repair == RepairUse.None || inventory.IsPutAway) return;
        if (held.repair == RepairUse.Patch && !inventory.UseUpHeld()) return;   // a patch is used up; the hammer is kept
        openLeaks.Value &= ~(1 << spot);
        FixedObserversRpc(openLeaks.Value == 0);
    }

    // Full: fade out, wash up at the home dock with the holes fixed and the water gone, fade back in.
    private IEnumerator WashUp()
    {
        washing = true;
        WashUpObserversRpc(true);
        yield return new WaitForSeconds(1.2f);   // the screen is dark by now

        Dock home = HomeDock();
        if (home != null && home.MooringPoint != null)
        {
            Transform point = home.MooringPoint;
            Vector3 at = new Vector3(point.position.x, transform.position.y, point.position.z);
            Quaternion facing = Quaternion.Euler(0f, point.eulerAngles.y, 0f);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = at;
            body.rotation = facing;
            transform.SetPositionAndRotation(at, facing);   // crew aboard (its children) come along
            Physics.SyncTransforms();
        }
        openLeaks.Value = 0;
        level.Value = 0f;
        if (engine != null) engine.SpeedScale = 1f;
        if (buoyancy != null) buoyancy.ExtraWeight = 0f;
        BringCrewObserversRpc();   // anyone swimming or ashore comes aboard too

        yield return new WaitForSeconds(1f);
        WashUpObserversRpc(false);
        washing = false;
    }

    // The home harbour's dock (on the island whose radar target is the Harbour), else any dock.
    private static Dock HomeDock()
    {
        Dock any = null;
        foreach (Dock dock in Dock.All)
        {
            if (dock == null) continue;
            if (any == null) any = dock;
            RadarTarget island = dock.GetComponentInParent<RadarTarget>();
            if (island != null && island.Type == RadarTarget.Kind.Harbour) return dock;
        }
        return any;
    }

    // ============ Test menus (right-click this component during Play, on the host) ============
    [ContextMenu("Host: Make A Leak (test)")]
    private void TestLeak()
    {
        if (!IsServerInitialized) { Debug.LogWarning("[BoatLeaks] Only the host can make leaks: press Play and host first."); return; }
        lastLeakTime = -100f;   // the test ignores the cooldown
        Vector3 somewhere = transform.TransformPoint(new Vector3(Random.Range(-3f, 3f), 0.8f, Random.Range(-4f, 3.5f)));
        MakeLeak(somewhere);
    }

    [ContextMenu("Host: Fix All Leaks (test)")]
    private void TestFixAll()
    {
        if (!IsServerInitialized) return;
        openLeaks.Value = 0;
        FixedObserversRpc(true);
    }

    [ContextMenu("Host: Fill The Boat (test)")]
    private void TestFill()
    {
        if (!IsServerInitialized || washing) return;
        if (openLeaks.Value == 0) TestLeak();   // it only keeps filling with a leak open
        level.Value = 0.98f;                    // the last 2 % fills in a few seconds
    }

    // ============ What everyone sees ============
    // No words for any of these (Chu, 24 Nov): the crack, the spray and the rising water say it; the spray stopping says
    // it's fixed; waking at the harbour says you washed ashore.
    [ObserversRpc]
    private void LeakObserversRpc(int spot)
    {
        if (spot >= 0 && spot < spots.Length) spots[spot].SetOpen(true, loud: true);
    }

    [ObserversRpc]
    private void FixedObserversRpc(bool allFixed) { }

    [ObserversRpc]
    private void WashUpObserversRpc(bool start) => GameHud.SetFade(start);

    [ObserversRpc]
    private void BringCrewObserversRpc()
    {
        shownLevel = 0f;                 // the boat is dry: no water left to see drain
        dryUntil = Time.time + 1f;
        PlayerInteractor me = PlayerInteractor.Local;
        if (me != null && me.Movement != null) me.Movement.ReturnToDeck();
    }

    // Every PC: show the leaks (late joiners get the mask on joining) and ease the water to its level.
    private void Update()
    {
        if (openLeaks.Value != shownLeaks)
        {
            for (int i = 0; i < spots.Length && i < 31; i++)
            {
                bool now = (openLeaks.Value & (1 << i)) != 0, before = (shownLeaks & (1 << i)) != 0;
                if (now != before && spots[i] != null && spots[i].IsOpen != now) spots[i].SetOpen(now, loud: false);
            }
            shownLeaks = openLeaks.Value;
        }

        // The level arrives a few times a second: glide to it, never jump. Just after washing ashore it's 0 whatever the
        // last number said (that may still be on its way), so no water drains away in front of you as the screen clears.
        float wanted = Time.time < dryUntil ? 0f : level.Value;
        shownLevel = Mathf.MoveTowards(shownLevel, wanted, Time.deltaTime * 0.5f);
        if (water == null) return;
        bool wet = shownLevel > 0.003f;
        if (water.gameObject.activeSelf != wet) water.gameObject.SetActive(wet);
        if (!wet) return;
        float slosh = Mathf.Sin(Time.time * 1.3f) * 0.008f * Mathf.Clamp01(shownLevel * 4f);   // never quite still
        Vector3 p = water.localPosition;
        water.localPosition = new Vector3(p.x, waterRestY + shownLevel * fullDepth + slosh, p.z);
    }
}
