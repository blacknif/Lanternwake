// Lanternwake - SnapjawBoss
// Old Snapjaw, the Shallows' boss: a huge old crab asleep in the sand of his arena on Coral Steps. Walking in does
// nothing: he only rises when the crew summons him (four key items on the coral pillars, SnapjawSummoning). His shell is too hard to hurt: only a lantern flare (or crashing
// into a coral pillar, step 3c) lifts it open for a few seconds, and then harpoon and hammer hits do damage (each weapon's
// Damage). Enough damage wins a round (more for a bigger crew, counted as he rises); he cracks a little more and
// gets angrier; after round 3 he's beaten: the Snapjaw Shell trophy, the Ember Heart (the key to the Shallows lighthouse) and Sea Glass for the crew. Everyone gone or downed: he digs back in, healed.
// Beaten is saved (story stage 1). The host runs him; everyone sees him through his SyncVars and NetworkTransform.
// Step 3b, his attacks, each with the same clear warning every time (and long rests early on):
//   Snap (rounds 1-3)   his big claw rears back 0.6 s, then snaps in front of him (half a heart).
//   Charge (1-3)        claws up and a scrape for 1 s (he stops turning halfway), then he runs 15 m straight (half a heart).
//   Slam (2-3)          he rises 0.8 s over an amber ring, then slams: everyone on the ground inside (quarter heart).
//                       Jumping over it is safe.
//   Call Crabs (2)      at the start of round 2 he clacks his claws and two crabs dig out beside him.
//   Burrow (3)          he digs in; a sand ripple follows his target 1.5 s, stops 0.5 s (an amber ring), and he bursts
//                       out (half a heart). At most every 12 s.
// Never the same attack 3 times in a row. A harpoon in his big claw pins it for 3 s: no snapping (once per 10 s).
// Step 3c: four coral pillars in the arena. A charge into one breaks it and knocks his shell open (like a flare); a
// final blow while it's open from a crash is worth ★★★ with any weapon. They stand again when he digs back in.
using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using Random = UnityEngine.Random;

[RequireComponent(typeof(Rigidbody))]
public class SnapjawBoss : NetworkBehaviour, IDamageable
{
    public enum State : byte { Asleep, Waking, Fighting, Open, RoundBreak, Resetting, Beaten, Attacking }
    public enum Attack : byte { None, Snap, Charge, Slam, CallCrabs, Burrow }

    // Each attack's phases (s), the same on every PC so the looks follow along. -1 = until it's done (the charge run).
    //   Snap: rear back, snap, recover · Charge: wind up, run, skid · Slam: rise, shockwave, recover
    //   Call Crabs: clack, recover · Burrow: dig in, follow, stop (warning), burst, recover
    private static readonly float[][] Phases =
    {
        new float[0],
        new[] { 0.6f, 0.25f, 0.6f },
        new[] { 1f, -1f, 0.8f },
        new[] { 0.8f, 0.25f, 0.7f },
        new[] { 1.2f, 0.6f },
        new[] { 0.8f, 1.5f, 0.5f, 0.3f, 0.9f },
    };

    [Header("Arena")]
    [Tooltip("His arena: a circle this wide (m radius) round where he sleeps. Walking in wakes him; he never leaves it.")]
    [SerializeField] private float arenaRadius = 12.5f;
    [Tooltip("Seconds with nobody (alive) left in the arena before he digs back in, healed.")]
    [SerializeField] private float resetAfter = 5f;

    [Header("The fight")]
    [Tooltip("Damage needed to win each round, by crew size: 1, 2, 3, 4 or more players (about +40 % per extra player; balance pass " +
             "8 Dec). The crew is counted as he rises (players in or near the arena) and stays fixed for the fight. A harpoon does 2, the hammer 1.")]
    [SerializeField] private float[] healthPerRound = { 14f, 20f, 25f, 31f };
    [Tooltip("Extra rest between his attacks when one player fights him alone (s).")]
    [SerializeField, Min(0f)] private float soloRestBonus = 0.5f;
    [Tooltip("How long his shell stays open after a flare or a pillar crash, per round (s).")]
    [SerializeField] private float[] openSeconds = { 4f, 3.5f, 3f };
    [Tooltip("How fast he walks after his target, per round (m/s).")]
    [SerializeField] private float[] walkSpeed = { 3f, 3.8f, 4.6f };
    [SerializeField] private float wakeSeconds = 3f;
    [SerializeField] private float roundBreakSeconds = 2f;
    [Tooltip("He stops this close to his target (m) (his snap reaches about 3 m).")]
    [SerializeField] private float keepDistance = 2.5f;

    [Header("Attacks")]
    [Tooltip("Rest between attacks, per round (s).")]
    [SerializeField] private float[] attackGap = { 3f, 2.3f, 1.7f };
    [Tooltip("How fast he charges, per round (m/s).")]
    [SerializeField] private float[] chargeSpeed = { 9f, 11f, 13f };
    [Tooltip("How far one charge runs (m).")]
    [SerializeField] private float chargeDistance = 15f;
    [Tooltip("How far his snap reaches, from his middle (m). His claw tips are about 2.6 m out.")]
    [SerializeField] private float snapReach = 4.5f;
    [Tooltip("The snap hits this many degrees either side of straight ahead (90° in all).")]
    [SerializeField] private float snapHalfAngle = 45f;
    [Tooltip("The slam's ring (m radius).")]
    [SerializeField] private float slamRadius = 6f;
    [Tooltip("Burrow: how fast the ripple follows its target under the sand (m/s; you sprint at 5.5).")]
    [SerializeField] private float burrowSpeed = 6f;
    [Tooltip("Burrow: the burst's ring (m radius).")]
    [SerializeField] private float burstRadius = 2.5f;
    [Tooltip("Burrow: at most once every this many seconds.")]
    [SerializeField] private float burrowEvery = 12f;

    [Header("Damage (share of a heart)")]
    [SerializeField, Range(0f, 1f)] private float snapDamage = 0.5f;
    [SerializeField, Range(0f, 1f)] private float chargeDamage = 0.5f;
    [SerializeField, Range(0f, 1f)] private float slamDamage = 0.25f;
    [SerializeField, Range(0f, 1f)] private float burstDamage = 0.5f;

    [Header("Pinning his big claw (a harpoon in it)")]
    [SerializeField] private float pinSeconds = 3f;
    [Tooltip("Once pinned, it can't be pinned again for this long (s, from when it was pinned).")]
    [SerializeField] private float pinCooldown = 10f;

    [Header("Coral pillars")]
    [Tooltip("The pillars in his arena (Lanternwake → Combat → Add Coral Pillars Round Old Snapjaw). Same order on every PC.")]
    [SerializeField] private CoralPillar[] pillars = new CoralPillar[0];
    [Tooltip("His body, for bumping into pillars (m radius from his middle).")]
    [SerializeField] private float bodyRadius = 1.9f;

    [Header("Call Crabs (start of round 2)")]
    [Tooltip("The crab he calls: Assets/Prefabs/Creatures/Crab.")]
    [SerializeField] private NetworkObject crabPrefab;
    [SerializeField, Min(0)] private int crabsToCall = 3;

    [Header("Reward")]
    [Tooltip("The trophy (heavy, graded like other parts). Lanternwake → Combat → Create Snapjaw Items.")]
    [SerializeField] private ItemData trophy;
    [Tooltip("The Ember Heart: the key that relights the Shallows lighthouse (heavy).")]
    [SerializeField] private ItemData emberHeart;
    [SerializeField] private int seaGlassReward = 150;

    [Header("Look (found by name anywhere under him if empty; SnapjawAnimator does legs, pincers and face)")]
    [Tooltip("Everything that rises out of the sand when he wakes (\"Body\", the one with the Shell).")]
    [SerializeField] private Transform body;
    [Tooltip("The shell, which lifts open (\"Shell\"; its pivot is at the back).")]
    [SerializeField] private Transform shell;
    [Tooltip("Crack lines on the shell, one more shown after each round (\"Crack*\").")]
    [SerializeField] private GameObject[] cracks;
    [Tooltip("The big claw (\"ClawBig\"): it snaps, and a harpoon in it pins it.")]
    [SerializeField] private Transform clawBig;
    [Tooltip("The small claw (\"ClawSmall\").")]
    [SerializeField] private Transform clawSmall;

    private static readonly List<SnapjawBoss> all = new List<SnapjawBoss>();
    /// <summary>The boss(es) in the game: the lantern flare can stun them, and crab spawners keep out of their arena.</summary>
    public static IReadOnlyList<SnapjawBoss> All => all;

    private static readonly Color Amber = new Color(1f, 0.62f, 0.15f);
    private static readonly Color Sand = new Color(0.85f, 0.75f, 0.55f);

    private readonly SyncVar<byte> state = new SyncVar<byte>();
    private readonly SyncVar<byte> round = new SyncVar<byte>(1);
    private readonly SyncVar<byte> attack = new SyncVar<byte>();
    private readonly SyncVar<byte> phase = new SyncVar<byte>();
    private readonly SyncVar<byte> phaseCount = new SyncVar<byte>();   // ticks on every new phase (so the looks restart it)
    private readonly SyncVar<bool> bigPinned = new SyncVar<bool>();
    private readonly SyncVar<byte> brokenPillars = new SyncVar<byte>();   // one bit per pillar

    // Host
    private float damageThisRound;
    private int crew = 1;   // players counted as he rose (fixed for the fight)
    private Vector3 home;
    private Quaternion homeRotation;
    private float stateEnds, nobodySince = -1f;
    private bool checkedSave;
    private NetworkObject lastAttacker;
    private Transform target, attackTarget;
    private Attack lastAttack, lastAttack2;
    private float nextAttackAt, nextBurrowAt, phaseStartedAt, phaseEnds, chargeRun, pinnedUntil, pinReadyAt;
    private Vector3 chargeDirection;
    private bool crabsCalled, openedByCrash;
    private readonly HashSet<PlayerHealth> hitThisAttack = new HashSet<PlayerHealth>();
    private readonly HashSet<PlayerHealth> jumpedTheSlam = new HashSet<PlayerHealth>();
    private readonly List<NetworkObject> calledCrabs = new List<NetworkObject>();
    private static readonly Attack[] options = new Attack[4];
    private static readonly float[] weights = new float[4];

    // Every PC: the looks
    private Renderer[] looks;
    private Collider[] colliders;
    private MaterialPropertyBlock block;
    private float shownSink = DeepSink, shownLift, flashUntil, phaseShownAt, nextPuff;
    private float wakePuffAt;          // every PC: the next sand puff while he rises
    private State lastShown;           // every PC: to spot the moment he's fully up
    private const float DeepSink = 4f; // asleep: all of him under the sand (hidden until summoned)
    private byte shownPhaseCount, shownBroken;
    private Vector3 bodyRest;
    private Quaternion bodyRestRot, shellRest, bigRest, smallRest;
    // Each moving part's parent, turned against his own axes at rest: so a turn "in his space" (x right, y up,
    // z forward) is right whatever axes the model file gave the part.
    private Quaternion bodyIn, shellIn, bigIn, smallIn;
    private WarningRing dangerRing, sandRing;

    public State Now => (State)state.Value;
    /// <summary>Every PC: the phase of the attack he's showing (0 = wind-up), and how long it has been showing.</summary>
    public int Phase => phase.Value;
    public float PhaseAge => Time.time - phaseShownAt;
    public bool BigClawPinned => bigPinned.Value;
    /// <summary>Every PC: how deep in the sand he's shown (0 = standing; 2.4 when dug in) and how open the shell is (0..1).</summary>
    public float Sunk => shownSink;
    public float ShellOpen => shownLift;
    /// <summary>Every PC: out of sight (asleep, beaten, or underground).</summary>
    public bool Hidden { get; private set; } = true;
    public Transform BodyPart => body;
    public Transform BigClaw => clawBig;
    public Transform SmallClaw => clawSmall;
    /// <summary>Every PC: a hit landed while his shell was open (the white flash).</summary>
    public event Action Flashed;
    /// <summary>Every PC: a new phase of an attack began on screen.</summary>
    public event Action<Attack, int> PhaseBegan;
    public Attack Doing => Now == State.Attacking ? (Attack)attack.Value : Attack.None;
    public int Round => round.Value;
    /// <summary>Host: his shell is open because he crashed into a pillar (not a flare).</summary>
    public bool OpenedByCrash => openedByCrash;
    public float ArenaRadius => arenaRadius;
    public Vector3 ArenaCentre => home;
    /// <summary>His four coral pillars, in order (the summoning's pillar numbers).</summary>
    public IReadOnlyList<CoralPillar> Pillars => pillars;

    /// <summary>Host (SnapjawSummoning): rise and fight. False if he can't now (not asleep, beaten, or the save isn't read yet).</summary>
    public bool Summon()
    {
        if (!IsServerInitialized || !checkedSave || Now != State.Asleep) return false;
        Set(State.Waking, wakeSeconds);
        Debug.Log("[Snapjaw] Old Snapjaw is summoned!", this);
        return true;
    }

    /// <summary>Is this point inside any boss's arena? (Crab spawners keep out.)</summary>
    public static bool InsideAnyArena(Vector3 p)
    {
        foreach (SnapjawBoss b in all)
            if (b != null && Flat(p - b.home).sqrMagnitude < b.arenaRadius * b.arenaRadius) return true;
        return false;
    }

    private void Awake()
    {
        home = transform.position;
        homeRotation = transform.rotation;
        if (body == null) body = FindPart(transform, "Body", "Shell");   // the model may sit one level down
        if (shell == null && body != null) shell = FindPart(body, "Shell", null);
        if (clawBig == null && body != null) clawBig = FindPart(body, "ClawBig", null);
        if (clawSmall == null && body != null) clawSmall = FindPart(body, "ClawSmall", null);
        if (cracks == null || cracks.Length == 0)
        {
            var found = new List<GameObject>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Crack")) found.Add(t.gameObject);
            cracks = found.ToArray();
        }
        if (body != null) { bodyRest = body.localPosition; bodyRestRot = body.localRotation; bodyIn = InMySpace(body); }
        if (shell != null) { shellRest = shell.localRotation; shellIn = InMySpace(shell); }
        if (clawBig != null) { bigRest = clawBig.localRotation; bigIn = InMySpace(clawBig); }
        if (clawSmall != null) { smallRest = clawSmall.localRotation; smallIn = InMySpace(clawSmall); }
        looks = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>();
        block = new MaterialPropertyBlock();
        GetComponent<Rigidbody>().isKinematic = true;
    }

    // A part by name under root (optionally: the one that has a child called mustHave).
    private static Transform FindPart(Transform root, string partName, string mustHave)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == partName && (mustHave == null || t.Find(mustHave) != null)) return t;
        return null;
    }

    private Quaternion InMySpace(Transform part) =>
        part.parent != null ? Quaternion.Inverse(transform.rotation) * part.parent.rotation : Quaternion.identity;

    // A part's local rotation: its rest pose, turned by `turn` in his own axes (x right, y up, z forward).
    private static Quaternion Turned(Quaternion parentIn, Quaternion rest, Quaternion turn) =>
        Quaternion.Inverse(parentIn) * turn * parentIn * rest;

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    private void OnDestroy()
    {
        if (dangerRing != null) Destroy(dangerRing.gameObject);
        if (sandRing != null) Destroy(sandRing.gameObject);
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        home = transform.position;
        homeRotation = transform.rotation;
    }

    private void Update()
    {
        if (IsServerInitialized) Think(Time.deltaTime);
        if (IsClientInitialized || IsServerInitialized) Show(Time.deltaTime);
    }

    // ============ Host ============
    private void Think(float dt)
    {
        // Already beaten in this save: he's gone.
        if (!checkedSave)
        {
            if (!WorldSave.IsLoaded && WorldSave.Instance != null) return;
            checkedSave = true;
            if (WorldSave.Instance != null && WorldSave.Instance.StoryStage >= 1) { Set(State.Beaten); return; }
        }

        State s = Now;
        bool anyone = PlayerInArena(out Transform nearest);
        switch (s)
        {
            case State.Asleep:
                return;   // only a summoning wakes him (Summon)
            case State.Waking:
                if (Time.time >= stateEnds) { CountCrew(); BackToFight(); }
                return;
            case State.Beaten:
            case State.Resetting:
                if (s == State.Resetting && Time.time >= stateEnds) Heal();
                return;
        }

        // Fighting, Open, RoundBreak, Attacking: nobody left → dig back in.
        if (!anyone)
        {
            if (nobodySince < 0f) nobodySince = Time.time;
            if (Time.time - nobodySince > resetAfter)
            {
                ClearAttack();
                Set(State.Resetting, 2f);
                Debug.Log("[Snapjaw] Nobody left: he digs back in.", this);
                return;
            }
        }
        else nobodySince = -1f;

        if (bigPinned.Value && Time.time >= pinnedUntil) bigPinned.Value = false;

        // An attack, once started, plays out (even if everyone runs off).
        if (s == State.Attacking) { RunAttack(nearest, dt); return; }
        if (!anyone) return;

        if (s == State.Open && Time.time >= stateEnds) BackToFight();
        if (s == State.RoundBreak && Time.time >= stateEnds)
        {
            round.Value = (byte)Mathf.Min(3, round.Value + 1);
            damageThisRound = 0f;
            BackToFight();
            if (round.Value == 2 && !crabsCalled) { StartAttack(Attack.CallCrabs, nearest); return; }
        }
        if (Now != State.Fighting) return;

        target = PickTarget(nearest);
        if (target == null) return;
        if (Time.time >= nextAttackAt)
        {
            Attack next = ChooseAttack(target, out bool backOff);
            if (next != Attack.None) { StartAttack(next, target); return; }
            // Too close to charge and he can't snap (pinned, or he just snapped twice): he backs off to charge.
            if (backOff)
            {
                if (!BackAway(target.position, dt)) StartAttack(Attack.Charge, target);   // backed against the edge
                return;
            }
        }
        WalkToward(target.position, dt);
    }

    // Whoever hit him last (if still close), else the nearest player in the arena.
    private Transform PickTarget(Transform nearest)
    {
        if (lastAttacker != null && Alive(lastAttacker.transform) &&
            Vector3.Distance(lastAttacker.transform.position, transform.position) < 15f && InArena(lastAttacker.transform.position))
            return lastAttacker.transform;
        return nearest;
    }

    private void WalkToward(Vector3 to, float dt)
    {
        Vector3 d = Flat(to - transform.position);
        Face(to, dt, 3f);
        float gap = d.magnitude - keepDistance;
        if (gap <= 0f) return;
        Vector3 next = transform.position + d.normalized * Mathf.Min(gap, Speed() * dt);
        if (!InArena(next)) return;   // he never leaves his arena
        next = AroundPillars(next);
        next.y = GroundY(next);
        transform.position = next;
    }

    // Backs away from his target, still facing them. False = he can't (the edge of his arena is behind him).
    private bool BackAway(Vector3 from, float dt)
    {
        Face(from, dt, 3f);
        Vector3 away = Flat(transform.position - from);
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        Vector3 next = transform.position + away.normalized * Speed() * dt;
        if (!InArena(next, 2f)) return false;
        next = AroundPillars(next);
        next.y = GroundY(next);
        transform.position = next;
        return true;
    }

    private void Face(Vector3 point, float dt, float rate)
    {
        Vector3 d = Flat(point - transform.position);
        if (d.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-dt * rate));
    }

    private float Speed() => PerRound(walkSpeed);
    private float Gap() => PerRound(attackGap) + (crew == 1 ? soloRestBonus : 0f);
    private float RoundHealth() => healthPerRound.Length == 0 ? 6f : healthPerRound[Mathf.Clamp(crew - 1, 0, healthPerRound.Length - 1)];

    // Everyone up and in or near the arena as he rises (the summoners stand by the pillars, near its edge).
    private void CountCrew()
    {
        crew = 0;
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
            if (p != null && Alive(p.transform) && InArena(p.transform.position, -8f)) crew++;
        crew = Mathf.Max(1, crew);
        Debug.Log($"[Snapjaw] Crew of {crew}: {RoundHealth():0.#} damage per round.", this);
    }
    private float PerRound(float[] values) => values[Mathf.Clamp(round.Value - 1, 0, values.Length - 1)];

    private void BackToFight()
    {
        Set(State.Fighting);
        nextAttackAt = Time.time + Gap();
    }

    // ---- Picking an attack: what fits how far away his target is, this round, never the same one 3 times running.
    private Attack ChooseAttack(Transform t, out bool backOff)
    {
        float d = Flat(t.position - transform.position).magnitude;
        int r = round.Value, n = 0;
        float total = 0f;
        void Consider(Attack a, bool fits, float weight)
        {
            if (!fits || (lastAttack == a && lastAttack2 == a)) return;
            options[n] = a;
            weights[n] = weight;
            total += weight;
            n++;
        }
        Consider(Attack.Snap, d <= snapReach - 0.3f && !bigPinned.Value, 3f);
        Consider(Attack.Slam, r >= 2 && d <= slamRadius - 1f, 2f);
        Consider(Attack.Charge, d >= 5f && d <= chargeDistance + 2f, 3f);
        Consider(Attack.Burrow, r >= 3 && Time.time >= nextBurrowAt && d >= 3f, 2.5f);
        backOff = n == 0 && d < 5f;
        if (n == 0) return Attack.None;
        float pick = Random.value * total;
        for (int i = 0; i < n; i++)
        {
            pick -= weights[i];
            if (pick <= 0f) return options[i];
        }
        return options[n - 1];
    }

    private void StartAttack(Attack a, Transform at)
    {
        attackTarget = at;
        lastAttack2 = lastAttack;
        lastAttack = a;
        hitThisAttack.Clear();
        jumpedTheSlam.Clear();
        if (a == Attack.Burrow) nextBurrowAt = Time.time + burrowEvery;
        if (a == Attack.CallCrabs) crabsCalled = true;
        Set(State.Attacking);
        attack.Value = (byte)a;
        SetPhase(0);
        Debug.Log($"[Snapjaw] {a}! (round {round.Value})", this);
    }

    private void SetPhase(int p)
    {
        phase.Value = (byte)p;
        phaseCount.Value++;
        phaseStartedAt = Time.time;
        float length = Phases[attack.Value][p];
        phaseEnds = length < 0f ? float.MaxValue : Time.time + length;
    }

    private void ClearAttack()
    {
        attack.Value = (byte)Attack.None;
        phase.Value = 0;
        attackTarget = null;
    }

    private void EndAttack()
    {
        ClearAttack();
        BackToFight();
    }

    private void RunAttack(Transform nearest, float dt)
    {
        if (attackTarget == null || (attackTarget.TryGetComponent(out PlayerHealth downedCheck) && downedCheck.IsDowned)) attackTarget = nearest;
        int p = phase.Value;
        float since = Time.time - phaseStartedAt;
        bool done = Time.time >= phaseEnds;

        switch ((Attack)attack.Value)
        {
            case Attack.Snap:
                if (p == 0)
                {
                    if (bigPinned.Value) { EndAttack(); return; }                       // harpooned mid-rear: no snap
                    if (since < 0.2f && attackTarget != null) Face(attackTarget.position, dt, 10f);   // then it's set
                    if (done) { SnapHits(); SetPhase(1); }
                }
                else if (done) { if (p == 1) SetPhase(2); else EndAttack(); }
                break;

            case Attack.Charge:
                if (p == 0)
                {
                    if (since < 0.5f && attackTarget != null) Face(attackTarget.position, dt, 8f);   // the scrape: locked
                    if (done)
                    {
                        chargeDirection = Flat(transform.forward).normalized;
                        chargeRun = 0f;
                        SetPhase(1);
                    }
                }
                else if (p == 1)
                {
                    float step = PerRound(chargeSpeed) * dt;
                    Vector3 next = transform.position + chargeDirection * step;
                    if (HitsPillar(next, out int pillar)) { CrashInto(pillar); break; }   // crash: shell knocked open
                    if (chargeRun >= chargeDistance || !InArena(next, 1.5f)) { SetPhase(2); break; }
                    next.y = GroundY(next);
                    transform.position = next;
                    chargeRun += step;
                    ChargeHits();
                }
                else if (done) EndAttack();
                break;

            case Attack.Slam:
                // Anyone off the ground round the moment he lands jumps it (a little slack either side, for lag).
                if ((p == 0 && phaseEnds - Time.time < 0.15f) || p == 1) NoteJumpers();
                if (done)
                {
                    if (p == 0) SetPhase(1);
                    else if (p == 1) { SlamHits(); SetPhase(2); }
                    else EndAttack();
                }
                break;

            case Attack.CallCrabs:
                if (done) { if (p == 0) { CallCrabs(); SetPhase(1); } else EndAttack(); }
                break;

            case Attack.Burrow:
                if (p == 1 && attackTarget != null)   // the ripple follows them
                {
                    Vector3 d = Flat(attackTarget.position - transform.position);
                    Vector3 next = transform.position + Vector3.ClampMagnitude(d, burrowSpeed * dt);
                    if (InArena(next, 1f)) { next = AroundPillars(next); next.y = GroundY(next); transform.position = next; }
                }
                if (p == 3 && attackTarget != null) Face(attackTarget.position, dt, 6f);
                if (done)
                {
                    if (p == 2) BurstHits();
                    if (p < 4) SetPhase(p + 1);
                    else EndAttack();
                }
                break;

            default:
                EndAttack();
                break;
        }
    }

    // ---- What each attack hits (everyone who's up, each at most once per attack)
    private void SnapHits()
    {
        Vector3 ahead = Flat(transform.forward);
        HurtPlayers(snapDamage, p =>
        {
            Vector3 to = Flat(p.position - transform.position);
            if (to.magnitude > snapReach || Mathf.Abs(p.position.y - transform.position.y) > 3f) return false;
            return to.magnitude < 1.5f || Vector3.Angle(ahead, to) <= snapHalfAngle;
        }, p => Flat(p.position - transform.position).normalized * 5f + Vector3.up * 3f);
    }

    private void ChargeHits()
    {
        Vector3 front = transform.position + chargeDirection * 1.2f;
        HurtPlayers(chargeDamage, p =>
            Flat(p.position - front).magnitude < 2.3f && Mathf.Abs(p.position.y - transform.position.y) < 2.5f,
            p =>
            {
                Vector3 side = Vector3.Project(Flat(p.position - transform.position), Vector3.Cross(Vector3.up, chargeDirection));
                return chargeDirection * 7f + side.normalized * 3f + Vector3.up * 4f;   // thrown ahead and off to the side
            });
    }

    private void SlamHits()
    {
        HurtPlayers(slamDamage, p =>
            !jumpedTheSlam.Contains(p.GetComponent<PlayerHealth>()) && Flat(p.position - transform.position).magnitude <= slamRadius &&
            Mathf.Abs(p.position.y - transform.position.y) < 2.5f,
            p => Flat(p.position - transform.position).normalized * 4f + Vector3.up * 2.5f);
    }

    private void BurstHits()
    {
        HurtPlayers(burstDamage, p =>
            Flat(p.position - transform.position).magnitude <= burstRadius && Mathf.Abs(p.position.y - transform.position.y) < 3f,
            p => Flat(p.position - transform.position).normalized * 4f + Vector3.up * 6f);
    }

    private void HurtPlayers(float damage, System.Func<Transform, bool> inside, System.Func<Transform, Vector3> push)
    {
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
        {
            if (p == null || !p.TryGetComponent(out PlayerHealth h) || h.IsDowned || hitThisAttack.Contains(h)) continue;
            if (!inside(p.transform)) continue;
            hitThisAttack.Add(h);
            h.Hurt(damage, push(p.transform), this);
            Debug.Log($"[Snapjaw] {(Attack)attack.Value} hit {p.name} ({damage:0.##} heart).", this);
        }
    }

    private void NoteJumpers()
    {
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
            if (p != null && p.TryGetComponent(out PlayerHealth h) && OffTheGround(p.transform)) jumpedTheSlam.Add(h);
    }

    // Feet more than 0.3 m over the ground under them (mid-jump).
    private bool OffTheGround(Transform player)
    {
        Vector3 feet = player.position;
        foreach (RaycastHit h in Physics.RaycastAll(feet + Vector3.up * 0.2f, Vector3.down, 3f, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<Creature>() != null) continue;
            if (h.distance - 0.2f < 0.3f) return false;
        }
        return true;
    }

    // ---- Coral pillars
    private bool Standing(int i) => i < 8 && pillars[i] != null && (brokenPillars.Value & (1 << i)) == 0;

    // His body would touch a standing pillar here.
    private bool HitsPillar(Vector3 at, out int index)
    {
        for (index = 0; index < pillars.Length; index++)
            if (Standing(index) && Flat(at - pillars[index].transform.position).magnitude < bodyRadius + pillars[index].Radius) return true;
        index = -1;
        return false;
    }

    // Walking: he slides round standing pillars instead of through them.
    private Vector3 AroundPillars(Vector3 next)
    {
        for (int i = 0; i < pillars.Length; i++)
        {
            if (!Standing(i)) continue;
            Vector3 c = pillars[i].transform.position;
            Vector3 off = Flat(next - c);
            float min = bodyRadius + pillars[i].Radius;
            if (off.sqrMagnitude >= min * min) continue;
            if (off.sqrMagnitude < 0.0001f) off = Flat(transform.position - c);
            Vector3 pushed = c + off.normalized * min;
            next = new Vector3(pushed.x, next.y, pushed.z);
        }
        return next;
    }

    // Charged into a pillar: it breaks, he reels and his shell is knocked open.
    private void CrashInto(int pillar)
    {
        brokenPillars.Value = (byte)(brokenPillars.Value | (1 << pillar));
        ClearAttack();
        openedByCrash = true;
        float open = PerRound(openSeconds);
        Set(State.Open, open);
        Debug.Log($"[Snapjaw] Crashed into {pillars[pillar].name}! It breaks; shell open for {open:0.#} s.", this);
    }

    // Two crabs dig out of the sand beside him. They're ordinary crabs (they drop parts); when he digs back in,
    // the ones still about go with him.
    private void CallCrabs()
    {
        if (crabPrefab == null) { Debug.LogWarning("[Snapjaw] No Crab Prefab on Snapjaw Boss: he can't call crabs.", this); return; }
        for (int i = 0; i < crabsToCall; i++)
        {
            float side = (i % 2 == 0 ? 1f : -1f) * (3.2f + i / 2 * 1.5f);
            Vector3 at = transform.position + transform.right * side + transform.forward * 0.5f;
            if (!InArena(at, 0.5f)) at = transform.position - transform.forward * (3f + i);
            at.y = GroundY(at);
            NetworkObject crab = Instantiate(crabPrefab, at, Quaternion.LookRotation(transform.right * side));
            ServerManager.Spawn(crab);
            calledCrabs.Add(crab);
            PuffObserversRpc(at, 5);
        }
    }

    /// <summary>Host: a lantern flare (or a pillar crash) lifts his shell open. It also stops an attack he's winding up.</summary>
    public void Stun(float seconds)
    {
        if (!IsServerInitialized) return;
        State s = Now;
        Attack a = Doing;
        bool windingUp = s == State.Attacking && phase.Value == 0 && a != Attack.Burrow;
        if (s != State.Fighting && !windingUp) return;
        if (windingUp) Debug.Log($"[Snapjaw] Flared out of his {a}.", this);
        ClearAttack();
        openedByCrash = false;
        float open = PerRound(openSeconds);
        Set(State.Open, open);
        Debug.Log($"[Snapjaw] Shell open for {open:0.#} s (round {round.Value}, {damageThisRound:0.#}/{RoundHealth():0.#} damage).", this);
    }

    public HitResult TakeHit(HitInfo hit)
    {
        if (!IsServerInitialized) return HitResult.None;
        State s = Now;
        if (s == State.Fighting || s == State.Waking || s == State.Asleep || s == State.Attacking)
        {
            ClangObserversRpc(hit.point);   // bounces off the shell
            if (hit.attacker != null) lastAttacker = hit.attacker;
            if (hit.kind == KillType.Harpoon && (s == State.Fighting || s == State.Attacking) && InBigClaw(hit.point)) Pin();
            return HitResult.None;
        }
        if (s != State.Open) return HitResult.None;
        if (hit.attacker != null) lastAttacker = hit.attacker;
        damageThisRound += hit.damage;
        FlashObserversRpc();
        if (damageThisRound < RoundHealth()) return HitResult.Hit;

        if (round.Value < 3)
        {
            Set(State.RoundBreak, roundBreakSeconds);
            Debug.Log($"[Snapjaw] Round {round.Value} won!", this);
        }
        else Beat(hit.kind);
        return HitResult.Kill;   // a round won (or beaten): the big hit marker
    }

    private bool InBigClaw(Vector3 point)
    {
        if (clawBig == null) return false;
        foreach (Renderer r in clawBig.GetComponentsInChildren<Renderer>())
        {
            Bounds b = r.bounds;
            b.Expand(0.5f);   // a near miss on the claw's edge still counts
            if (b.Contains(point)) return true;
        }
        return false;
    }

    private void Pin()
    {
        if (Time.time < pinReadyAt) { Debug.Log("[Snapjaw] Big claw hit, but it's too soon to pin it again.", this); return; }
        bigPinned.Value = true;
        pinnedUntil = Time.time + pinSeconds;
        pinReadyAt = Time.time + pinCooldown;
        Debug.Log($"[Snapjaw] Big claw pinned for {pinSeconds:0.#} s: no snapping.", this);
    }

    private void Beat(KillType finalBlow)
    {
        ClearAttack();
        Set(State.Beaten);
        // His shell only opens when stunned, so a harpoon finish is always the clean one.
        // A crash into a pillar counts as clean as a flare + harpoon, whatever lands the last hit.
        int grade = finalBlow == KillType.Harpoon || openedByCrash ? 4 : finalBlow == KillType.Blade ? 3
                  : finalBlow == KillType.Melee || finalBlow == KillType.Gun ? 2 : 1;
        Debug.Log($"[Snapjaw] Old Snapjaw is beaten! ({finalBlow}{(openedByCrash ? ", after a pillar crash" : "")}, trophy {ItemData.Stars(grade)} stars)", this);
        Drop(trophy, grade, -1.5f);
        Drop(emberHeart, 0, 1.5f);
        if (CrewPurse.Instance != null) CrewPurse.Instance.Add(seaGlassReward);
        if (WorldSave.Instance != null)
        {
            WorldSave.Instance.StoryStage = Mathf.Max(WorldSave.Instance.StoryStage, 1);
            WorldSave.Instance.SaveNow();
        }
    }

    private void Drop(ItemData item, int grade, float side)
    {
        if (item == null || item.worldPrefab == null) return;
        Vector3 at = transform.position + transform.right * side + Vector3.up * 1.5f;
        GameObject go = WorldItem.FromPool(item.worldPrefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        ServerManager.Spawn(go);
        if (go.TryGetComponent(out WorldItem w))
        {
            w.Launch(Vector3.up * 2f + transform.right * side);
            if (item.graded) w.SetGrade(grade);
        }
    }

    // Dug back in: full health, round 1, back where he sleeps. The crabs he called go too.
    private void Heal()
    {
        ClearAttack();
        round.Value = 1;
        damageThisRound = 0f;
        bigPinned.Value = false;
        lastAttacker = null;
        lastAttack = lastAttack2 = Attack.None;
        crabsCalled = false;
        nobodySince = -1f;
        pinReadyAt = nextBurrowAt = 0f;
        openedByCrash = false;
        brokenPillars.Value = 0;   // the pillars stand again
        foreach (NetworkObject crab in calledCrabs)
            if (crab != null && crab.IsSpawned) ServerManager.Despawn(crab);
        calledCrabs.Clear();
        transform.SetPositionAndRotation(home, homeRotation);
        Set(State.Asleep);
    }

    private void Set(State s, float seconds = 0f)
    {
        state.Value = (byte)s;
        stateEnds = Time.time + seconds;
    }

    private bool PlayerInArena(out Transform nearest)
    {
        nearest = null;
        float best = float.MaxValue;
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
        {
            if (p == null || !Alive(p.transform) || (!testFromAnywhere && !InArena(p.transform.position))) continue;
            float d = (p.transform.position - transform.position).sqrMagnitude;
            if (d < best) { best = d; nearest = p.transform; }
        }
        return nearest != null;
    }

    // Inside the arena, at least `margin` m from its edge.
    private bool InArena(Vector3 p, float margin = 0f)
    {
        float r = Mathf.Max(0f, arenaRadius - margin);
        return Flat(p - home).sqrMagnitude < r * r;
    }

    private static bool Alive(Transform player) => player.TryGetComponent(out PlayerHealth h) && !h.IsDowned;

    // The sand under him (his own collider and players don't count).
    private float GroundY(Vector3 p)
    {
        float best = float.MaxValue, y = p.y;
        foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 8f, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= best || h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<Creature>() != null ||
                h.collider.GetComponentInParent<CoralPillar>() != null) continue;
            best = h.distance;
            y = h.point.y;
        }
        return y;
    }

    // ============ Everyone: how he looks ============
    [ObserversRpc(RunLocally = true)]
    private void FlashObserversRpc()
    {
        flashUntil = Time.time + 0.15f;
        Flashed?.Invoke();
    }

    // A hit on the closed shell: a bright spark and a little burst (placeholder for a proper clang VFX + sound).
    [ObserversRpc(RunLocally = true)]
    private void ClangObserversRpc(Vector3 at) => LanternFlare.Play(at, new Color(1f, 0.95f, 0.85f), 1.5f);

    // Sand thrown up (placeholder: pale wisps; a sand VFX later).
    [ObserversRpc(RunLocally = true)]
    private void PuffObserversRpc(Vector3 at, int count) => FogWisps.Puff(at + Vector3.up * 0.2f, count);

    // Summoned: sand bursts round him as he shakes his way up, and a big burst when he's fully out. Placeholder VFX
    // (fog puffs + a flare) until real sand effects.
    private void ShowRising(State s)
    {
        Vector3 at = body != null ? body.position : transform.position;
        at.y = transform.position.y;
        if (s == State.Waking && Time.time >= wakePuffAt)
        {
            wakePuffAt = Time.time + 0.25f;
            Vector3 ring = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1.5f, 3.5f);
            FogWisps.Puff(at + ring + Vector3.up * 0.3f, 8);
        }
        if (s != lastShown && (s == State.Waking || s == State.RoundBreak))
            Sfx.Play("snapjaw_roar", at + Vector3.up * 1.5f, 1f, 90f, 0.04f);   // waking up, and each round he loses
        if (lastShown == State.Waking && s != State.Waking)
        {
            FogWisps.Puff(at + Vector3.up * 1f, 28);
            LanternFlare.Play(at + Vector3.up * 1.5f, new Color(1f, 0.85f, 0.6f), 7f);
        }
        lastShown = s;
    }

    private void Show(float dt)
    {
        State s = Now;
        Attack a = Doing;
        int p = phase.Value;
        if (phaseCount.Value != shownPhaseCount)
        {
            shownPhaseCount = phaseCount.Value;
            phaseShownAt = Time.time;
            PhaseStarted(a, p);
        }
        float since = Time.time - phaseShownAt;
        bool underground = a == Attack.Burrow && (p == 1 || p == 2);
        bool hidden = s == State.Beaten || s == State.Asleep || underground;   // asleep = buried out of sight
        Hidden = hidden;
        foreach (Renderer r in looks) if (r != null) r.enabled = !hidden;
        foreach (Collider c in colliders) if (c != null) c.enabled = !hidden;
        ShowRings(a, p, since);
        ShowPillars();
        if (underground) shownSink = 2.4f;
        if (s == State.Asleep) shownSink = DeepSink;   // so a summon starts from deep down
        ShowRising(s);
        if (hidden) return;

        // Sinks into the sand asleep (shell showing) or digging in (all of him); rises when he wakes or bursts out.
        float sinkTo = s == State.Asleep || s == State.Resetting ? DeepSink : a == Attack.Burrow && p == 0 ? 2.4f : 0f;
        float sinkRate = s == State.Waking ? DeepSink / wakeSeconds : s == State.Resetting ? DeepSink / 2f
                       : a == Attack.Burrow ? (p == 0 ? 2.4f / 0.8f : 2.4f / 0.2f) : 1.1f / 1.5f;
        shownSink = Mathf.MoveTowards(shownSink, sinkTo, dt * sinkRate);
        // The slam: up over his ring, then down hard.
        float hop = a != Attack.Slam ? 0f : p == 0 ? Mathf.SmoothStep(0f, 1.2f, since / Phases[3][0]) : p == 1 ? Mathf.Max(0f, 1.2f - since / 0.08f * 1.2f) : 0f;
        if (body != null)
        {
            Vector3 up = body.parent != null ? body.parent.InverseTransformVector(transform.up) : Vector3.up;   // his up, in the parent's axes
            body.localPosition = bodyRest + up * (hop - shownSink);
        }

        // The shell lifts open while he's stunned.
        float lift = s == State.Open ? 1f : 0f;
        shownLift = Mathf.MoveTowards(shownLift, lift, dt * 4f);
        if (shell != null) shell.localRotation = Turned(shellIn, shellRest, Quaternion.Euler(-35f * shownLift, 0f, 0f));

        // Dazed sway when open, staggering back at a round break, head down for a charge.
        if (body != null)
        {
            Quaternion lean = s == State.Waking ? Quaternion.Euler(Mathf.Sin(Time.time * 23f) * 3f, 0f, Mathf.Sin(Time.time * 31f) * 3f)   // shaking free of the sand
                            : s == State.Open ? Quaternion.Euler(0f, Mathf.Sin(Time.time * 1.4f) * 6f, Mathf.Sin(Time.time * 2.1f) * 3f)
                            : s == State.RoundBreak ? Quaternion.Euler(-12f, 0f, Mathf.Sin(Time.time * 9f) * 4f)
                            : a == Attack.Charge && p == 0 ? Quaternion.Euler(8f, 0f, Mathf.Sin(Time.time * 30f) * 1.5f)
                            : a == Attack.Charge && p == 1 ? Quaternion.Euler(6f, 0f, 0f)
                            : a == Attack.CallCrabs && p == 0 ? Quaternion.Euler(-6f + Mathf.Sin(Time.time * 12f) * 2f, 0f, 0f)
                            : Quaternion.identity;
            body.localRotation = Quaternion.Slerp(body.localRotation, Turned(bodyIn, bodyRestRot, lean), 1f - Mathf.Exp(-dt * 6f));
        }
        ShowClaws(a, p, since, dt);
        ShowSandThrown(a, p, since);

        // One more crack after each round won.
        int shown = round.Value - 1 + (s == State.RoundBreak ? 1 : 0);
        for (int i = 0; i < cracks.Length; i++) if (cracks[i] != null) cracks[i].SetActive(i < shown);

        // Amber glow while open (shoot now!), a white flash on each hit that counts.
        float flash = Mathf.Clamp01((flashUntil - Time.time) / 0.15f);
        float open = s == State.Open ? 0.5f + 0.25f * Mathf.Sin(Time.time * 5f) : 0f;
        Color glow = Color.white * (flash * 2f) + Amber * open * shownLift;
        foreach (Renderer r in looks)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", glow);
            r.SetPropertyBlock(block);
            if (glow.maxColorComponent > 0f) r.sharedMaterial.EnableKeyword("_EMISSION");
        }
    }

    // Every PC: pillars broken or standing, as the host says (with a burst for one that just broke).
    private void ShowPillars()
    {
        byte now = brokenPillars.Value;
        if (now == shownBroken) return;
        for (int i = 0; i < pillars.Length && i < 8; i++)
        {
            if (pillars[i] == null) continue;
            bool broken = (now & (1 << i)) != 0, was = (shownBroken & (1 << i)) != 0;
            if (broken != was) pillars[i].SetBroken(broken, broken);
        }
        shownBroken = now;
    }

    // The claws tell you what's coming: the big one rears back for a snap; both go up for a charge (and point ahead
    // as he runs); both up and clacking to call crabs. Pinned by a harpoon, the big one hangs down, tugging.
    private void ShowClaws(Attack a, int p, float since, float dt)
    {
        Vector3 big = Vector3.zero, small = Vector3.zero;
        float rate = 12f;
        if (bigPinned.Value)
            big = new Vector3(20f + Mathf.Sin(Time.time * 25f) * 4f, Mathf.Sin(Time.time * 17f) * 5f, 0f);
        else if (a == Attack.Snap)
        {
            if (p == 0) big = new Vector3(-55f * Mathf.SmoothStep(0f, 1f, since / Phases[1][0]), -15f, 0f);
            else if (p == 1) { big = new Vector3(25f, 10f, 0f); rate = 40f; }
        }
        if (a == Attack.Charge)
        {
            if (p == 0) { small = new Vector3(-45f, 0f, 0f); if (!bigPinned.Value) big = small; }
            else if (p == 1) { small = new Vector3(-15f, 0f, 0f); if (!bigPinned.Value) big = small; }
        }
        else if (a == Attack.CallCrabs && p == 0)
        {
            float clack = Mathf.Sin(Time.time * 18f) * 10f;
            small = new Vector3(-70f, -clack, 0f);
            if (!bigPinned.Value) big = new Vector3(-70f, clack, 0f);
        }
        if (clawBig != null) clawBig.localRotation = Quaternion.Slerp(clawBig.localRotation, Turned(bigIn, bigRest, Quaternion.Euler(big)), 1f - Mathf.Exp(-dt * rate));
        if (clawSmall != null) clawSmall.localRotation = Quaternion.Slerp(clawSmall.localRotation, Turned(smallIn, smallRest, Quaternion.Euler(small)), 1f - Mathf.Exp(-dt * 12f));
    }

    // A one-off puff as each phase starts.
    private void PhaseStarted(Attack a, int p)
    {
        PhaseBegan?.Invoke(a, p);
        if (a == Attack.Snap && p == 1) Sfx.Play("snapjaw_snap", clawBig != null ? clawBig.position : transform.position, 1f, 40f, 0.06f);
        Vector3 at = transform.position;
        if (a == Attack.Slam && p == 1)
            for (int i = 0; i < 10; i++)
            {
                float angle = i / 10f * Mathf.PI * 2f;
                FogWisps.Puff(at + new Vector3(Mathf.Cos(angle), 0.2f, Mathf.Sin(angle)) * Random.Range(2.5f, slamRadius), 1);
            }
        else if (a == Attack.Burrow && (p == 0 || p == 3)) FogWisps.Puff(at + Vector3.up * 0.3f, p == 0 ? 5 : 9);
        else if (a == Attack.Charge && p == 2) FogWisps.Puff(at + transform.forward * 2f + Vector3.up * 0.2f, 4);
        else if (a == Attack.Snap && p == 1 && clawBig != null) FogWisps.Puff(clawBig.position + transform.forward * 1.2f, 2);
    }

    // Sand kicked up while he scrapes for a charge and as he runs.
    private void ShowSandThrown(Attack a, int p, float since)
    {
        bool scraping = a == Attack.Charge && ((p == 0 && since > Phases[2][0] * 0.5f) || p == 1);
        if (!scraping || Time.time < nextPuff) return;
        nextPuff = Time.time + (p == 0 ? 0.12f : 0.06f);
        Vector3 feet = transform.position + Vector3.up * 0.2f + transform.right * Random.Range(-1.4f, 1.4f);
        FogWisps.Puff(feet + transform.forward * (p == 0 ? 0.8f : -1.5f), 1);
    }

    // The rings on the ground: amber = where it's going to hit; sand = a ripple (him, under the sand) or a shockwave.
    private void ShowRings(Attack a, int p, float since)
    {
        bool slamWarn = a == Attack.Slam && p == 0;
        bool shockwave = a == Attack.Slam && p == 1;
        bool ripple = a == Attack.Burrow && (p == 1 || p == 2);
        bool burstWarn = a == Attack.Burrow && p == 2;
        if (!slamWarn && !shockwave && !ripple)
        {
            if (dangerRing != null) dangerRing.Hide();
            if (sandRing != null) sandRing.Hide();
            return;
        }
        if (dangerRing == null) dangerRing = WarningRing.Make("Snapjaw Warning Ring", transform);
        if (sandRing == null) sandRing = WarningRing.Make("Snapjaw Sand Ring", transform);
        Vector3 at = transform.position;
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 14f);

        if (slamWarn)
            dangerRing.Show(at, slamRadius, Amber * (3f * Mathf.Clamp01(since / 0.2f) * pulse), 0.14f);
        else if (burstWarn)
            dangerRing.Show(at, burstRadius * Mathf.SmoothStep(0.4f, 1f, since / 0.2f), Amber * (3f * pulse), 0.12f);
        else dangerRing.Hide();

        if (shockwave)
            sandRing.Show(at, slamRadius * Mathf.Clamp01(since / Phases[3][1]), Sand * 1.2f, 0.25f);
        else if (ripple)
            sandRing.Show(at, 1.1f + Mathf.Sin(Time.time * 9f) * 0.15f, Sand * 0.9f, 0.3f);
        else sandRing.Hide();
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.55f, 0.2f, 0.6f);
        Vector3 c = Application.isPlaying ? home : transform.position;
        for (int i = 0; i < 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f, b = (i + 1) / 48f * Mathf.PI * 2f;
            Gizmos.DrawLine(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * arenaRadius, c + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * arenaRadius);
        }
    }

    // ============ Test tools (right-click the component's header during Play, as the host) ============
    private bool testFromAnywhere;   // never saved: it's off again next Play

    [ContextMenu("Host: Test From Anywhere (on/off)")]
    private void TestFromAnywhere()
    {
        testFromAnywhere = !testFromAnywhere;
        Debug.Log(testFromAnywhere
            ? "[Snapjaw] Test: players anywhere count as in his arena (the test options work from far away)."
            : "[Snapjaw] Test: back to normal (only players in his arena count).", this);
    }

    [ContextMenu("Host: Wake (test)")]
    private void WakeForTesting() { if (IsServerInitialized && Now == State.Asleep) Set(State.Waking, wakeSeconds); }

    [ContextMenu("Host: Open Shell 5 s (test)")]
    private void OpenForTesting()
    {
        if (!IsServerInitialized) return;
        if (Now == State.Asleep || Now == State.Attacking) { ClearAttack(); Set(State.Fighting); }
        Stun(5f);
    }

    [ContextMenu("Host: Win Round (test)")]
    private void WinRoundForTesting()
    {
        if (!IsServerInitialized || Now == State.Beaten) return;
        ClearAttack();
        if (round.Value < 3) Set(State.RoundBreak, roundBreakSeconds);
        else Beat(KillType.Harpoon);
    }

    [ContextMenu("Host: Beat Him (test)")]
    private void BeatForTesting() { if (IsServerInitialized && Now != State.Beaten) Beat(KillType.Harpoon); }

    [ContextMenu("Host: Reset (test)")]
    private void ResetForTesting() { if (IsServerInitialized && Now != State.Beaten) Heal(); }

    [ContextMenu("Host: Bring Him Back (test, undoes Beaten)")]
    private void UnbeatForTesting()
    {
        if (!IsServerInitialized) return;
        if (WorldSave.Instance != null) WorldSave.Instance.StoryStage = 0;
        Heal();
    }

    [ContextMenu("Host: Attack Now: Snap (test)")] private void SnapForTesting() => ForceAttack(Attack.Snap);
    [ContextMenu("Host: Attack Now: Charge (test)")] private void ChargeForTesting() => ForceAttack(Attack.Charge);
    [ContextMenu("Host: Attack Now: Slam (test)")] private void SlamForTesting() => ForceAttack(Attack.Slam);
    [ContextMenu("Host: Attack Now: Call Crabs (test)")] private void CrabsForTesting() => ForceAttack(Attack.CallCrabs);
    [ContextMenu("Host: Attack Now: Burrow (test)")] private void BurrowForTesting() => ForceAttack(Attack.Burrow);

    [ContextMenu("Host: Charge At Nearest Pillar (test)")]
    private void ChargePillarForTesting()
    {
        if (!IsServerInitialized || Now != State.Fighting) { Debug.Log("[Snapjaw] He has to be awake and fighting.", this); return; }
        CoralPillar best = null;
        for (int i = 0; i < pillars.Length; i++)
            if (Standing(i) && (best == null || Flat(pillars[i].transform.position - transform.position).sqrMagnitude <
                                                Flat(best.transform.position - transform.position).sqrMagnitude)) best = pillars[i];
        if (best == null) { Debug.Log("[Snapjaw] No standing pillars.", this); return; }
        StartAttack(Attack.Charge, best.transform);
    }

    // Any round's attack, at whoever's nearest in the arena (he must be awake and fighting).
    private void ForceAttack(Attack a)
    {
        if (!IsServerInitialized || Now != State.Fighting) { Debug.Log("[Snapjaw] He has to be awake and fighting (not open, not mid-attack).", this); return; }
        if (!PlayerInArena(out Transform nearest)) return;
        StartAttack(a, nearest);
    }
}
