// Lanternwake - BearingEvents
// When Bearing speaks up by itself (host only; Bearing adds this to itself). It watches the game a few times a second:
//   once per voyage (kept in the save): its greeting, the first time the boat leaves a dock, the first slam and
//   burrow tips, picking up the Ember Heart;
//   whenever it happens (with a rest between): entering the Fog, a new leak, a crewmate downed, Old Snapjaw waking,
//   cracking, crashing into coral and being beaten, a lighthouse relit.
// Nothing is said about how things already were when the save loaded. If Bearing is mid-line, one line waits (an
// important one replaces a waiting one); a line that waited over 10 s is dropped.
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Bearing))]
public class BearingEvents : MonoBehaviour
{
    private Bearing bearing;
    private bool started;
    private bool wasDusk;   // it was getting dark last check (the dusk warning plays once each evening)
    private float startedAt, nextCheck, nextFog, nextLeak, nextDowned, nextPillar;
    private readonly HashSet<string> saidThisSession = new HashSet<string>();
    private readonly HashSet<PlayerHealth> downed = new HashSet<PlayerHealth>();

    // What things were like last check
    private BoatMooring mooring;
    private BoatLeaks leaks;
    private FogLayer fog;
    private bool wasMoored, wasFoggy, wasCrashOpen;
    private int lastLeaks, lastRound, lastShards;
    private float routeLineAt = -1f;
    private SnapjawBoss.State lastBoss;
    private Lighthouse.Stage lastLamp;

    private void Awake() => bearing = GetComponent<Bearing>();

    private void Update()
    {
        if (!bearing.IsServerInitialized) { started = false; return; }
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.25f;
        if (!started)
        {
            if (WorldSave.Instance != null && !WorldSave.IsLoaded) return;
            started = true;
            startedAt = Time.time;
            Snapshot();
            return;
        }
        Watch();
    }

    // How things are as the voyage starts (so loading a save doesn't set off lines).
    private void Snapshot()
    {
        mooring = FindAnyObjectByType<BoatMooring>();
        leaks = FindAnyObjectByType<BoatLeaks>();
        fog = FindAnyObjectByType<FogLayer>();
        wasMoored = mooring != null && mooring.MooredAt != null;
        wasFoggy = fog != null && fog.Amount > 0.55f;
        lastLeaks = leaks != null ? leaks.LeakCount : 0;
        SnapjawBoss boss = Boss();
        lastBoss = boss != null ? boss.Now : SnapjawBoss.State.Asleep;
        lastRound = boss != null ? boss.Round : 1;
        Lighthouse lamp = FindAnyObjectByType<Lighthouse>();
        lastLamp = lamp != null ? lamp.Now : Lighthouse.Stage.Dark;
        lastShards = LensStand.Instance != null ? LensStand.Instance.Placed : 0;
        wasDusk = WeatherSync.Instance != null && WeatherSync.Instance.Night > 0f;
    }

    private void Watch()
    {
        if (Time.time - startedAt > 4f && Once("greet")) Raise("greet", true);

        // Dusk: a warning that the eels come out.
        bool dusk = WeatherSync.Instance != null && WeatherSync.Instance.Night > 0f;
        if (dusk && !wasDusk) Raise("dusk", false);
        wasDusk = dusk;

        // The first time the boat leaves a dock.
        if (mooring != null)
        {
            bool moored = mooring.MooredAt != null;
            if (wasMoored && !moored && Once("first_sail")) Raise("first_sail", false);
            wasMoored = moored;
        }

        // Into the Fog (at most every 10 minutes).
        if (fog != null)
        {
            bool foggy = fog.Amount > 0.55f;
            if (foggy && !wasFoggy && Time.time >= nextFog) { Raise("fog", false); nextFog = Time.time + 600f; }
            wasFoggy = foggy;
        }

        // A new hole in the boat.
        if (leaks != null)
        {
            int n = leaks.LeakCount;
            if (n > lastLeaks && Time.time >= nextLeak) { Raise("leak", true); nextLeak = Time.time + 45f; }
            lastLeaks = n;
        }

        // A crewmate goes down.
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
        {
            if (p == null || !p.TryGetComponent(out PlayerHealth h)) continue;
            if (!h.IsDowned) { downed.Remove(h); continue; }
            if (!downed.Add(h)) continue;
            if (Time.time >= nextDowned) { Raise("downed", true); nextDowned = Time.time + 30f; }
        }

        WatchSnapjaw();

        // Someone picks up the Ember Heart.
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
            if (p != null && p.TryGetComponent(out PlayerInventory inv) && inv.CarryingHeavy && inv.HeldItem != null &&
                inv.HeldItem.Id == "EmberHeart" && Once("heart_pickup")) Raise("heart_pickup", false);

        // The lighthouse wakes.
        Lighthouse lamp = FindAnyObjectByType<Lighthouse>();
        if (lamp != null)
        {
            if (lamp.Now == Lighthouse.Stage.Lit && lastLamp != Lighthouse.Stage.Lit)
            {
                Raise("relit", true);
                routeLineAt = Time.time + 1f;   // then: it can see the way now (Route Plotting)
            }
            lastLamp = lamp.Now;
        }
        if (routeLineAt > 0f && Time.time >= routeLineAt && !bearing.IsTalking) { Raise("route_unlocked", true); routeLineAt = -1f; }

        // A Lens Shard placed on the stand at home.
        if (LensStand.Instance != null)
        {
            if (LensStand.Instance.Placed > lastShards) Raise("shard_placed", true);
            lastShards = LensStand.Instance.Placed;
        }
    }

    private void WatchSnapjaw()
    {
        SnapjawBoss boss = Boss();
        if (boss == null) return;
        SnapjawBoss.State now = boss.Now;
        if (now != lastBoss)
        {
            if (now == SnapjawBoss.State.Waking && SnapjawSummoning.Instance == null) Raise("snapjaw_wake", true);   // summoned: "summon_ready" said it
            else if (now == SnapjawBoss.State.RoundBreak) Raise("snapjaw_crack", false);
            else if (now == SnapjawBoss.State.Beaten) Raise("snapjaw_beaten", true);
        }
        if (boss.Round != lastRound)
        {
            if (boss.Round == 2 && Once("slam_tip")) Raise("snapjaw_slam_tip", true);
            if (boss.Round == 3 && Once("burrow_tip")) Raise("snapjaw_burrow_tip", true);
        }
        bool crashOpen = now == SnapjawBoss.State.Open && boss.OpenedByCrash;
        if (crashOpen && !wasCrashOpen && Time.time >= nextPillar) { Raise("snapjaw_pillar", false); nextPillar = Time.time + 30f; }
        wasCrashOpen = crashOpen;
        lastBoss = now;
        lastRound = boss.Round;
    }

    private static SnapjawBoss Boss() => SnapjawBoss.All.Count > 0 ? SnapjawBoss.All[0] : null;

    // True the first time in this voyage (the save remembers it); false after that.
    private bool Once(string key)
    {
        string flag = "bearing:" + key;
        if (WorldSave.Instance == null) return saidThisSession.Add(flag);
        if (WorldSave.Instance.HasFlag(flag)) return false;
        WorldSave.Instance.SetFlag(flag);
        return true;
    }

    private void Raise(string group, bool important)
    {
        string id = BearingLines.Pick(group);
        if (id == null) return;
        bearing.Say(id, important);   // Bearing queues it if he's mid-line
    }
}
