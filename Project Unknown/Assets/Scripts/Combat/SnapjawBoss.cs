// Lanternwake - SnapjawBoss
// Old Snapjaw, the Shallows' boss: a huge old crab asleep in the sand of his arena on Coral Steps. A player walking in
// wakes him (later: a summoning, with the unlocks). His shell is too hard to hurt: only a lantern flare (or crashing
// into a coral pillar, step 3c) lifts it open for a few seconds, and then harpoon and hammer hits count. 3 hits win a
// round; he cracks a little more and gets angrier; after round 3 he's beaten: the Snapjaw Shell trophy, the Ember Heart
// (the key to the Shallows lighthouse) and Sea Glass for the crew. Everyone gone or downed: he digs back in, healed.
// Beaten is saved (story stage 1). The host runs him; everyone sees him through his SyncVars and NetworkTransform.
// Step 3a: states, shell, rounds, drops. His attacks (snap, charge, slam, crabs, burrow) come in step 3b.
using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class SnapjawBoss : NetworkBehaviour, IDamageable
{
    public enum State : byte { Asleep, Waking, Fighting, Open, RoundBreak, Resetting, Beaten }

    [Header("Arena")]
    [Tooltip("His arena: a circle this wide (m radius) round where he sleeps. Walking in wakes him; he never leaves it.")]
    [SerializeField] private float arenaRadius = 12.5f;
    [Tooltip("Seconds with nobody (alive) left in the arena before he digs back in, healed.")]
    [SerializeField] private float resetAfter = 5f;

    [Header("The fight")]
    [Tooltip("Hits needed in each round (3 rounds).")]
    [SerializeField, Min(1)] private int hitsPerRound = 3;
    [Tooltip("How long his shell stays open after a flare or a pillar crash, per round (s).")]
    [SerializeField] private float[] openSeconds = { 5f, 5f, 4f };
    [Tooltip("How fast he walks after his target, per round (m/s).")]
    [SerializeField] private float[] walkSpeed = { 2.5f, 3.2f, 4f };
    [SerializeField] private float wakeSeconds = 3f;
    [SerializeField] private float roundBreakSeconds = 2f;
    [Tooltip("He stops this close to his target (m) (his snap reaches about 3 m).")]
    [SerializeField] private float keepDistance = 2.5f;

    [Header("Reward")]
    [Tooltip("The trophy (heavy, graded like other parts). Lanternwake → Combat → Create Snapjaw Items.")]
    [SerializeField] private ItemData trophy;
    [Tooltip("The Ember Heart: the key that relights the Shallows lighthouse (heavy).")]
    [SerializeField] private ItemData emberHeart;
    [SerializeField] private int seaGlassReward = 100;

    [Header("Look (placeholder; found by name if empty)")]
    [Tooltip("Everything that rises out of the sand when he wakes (\"Body\").")]
    [SerializeField] private Transform body;
    [Tooltip("The shell, which lifts open (\"Shell\"; its pivot is at the back).")]
    [SerializeField] private Transform shell;
    [Tooltip("Crack lines on the shell, one more shown after each round (\"Crack*\").")]
    [SerializeField] private GameObject[] cracks;

    private static readonly List<SnapjawBoss> all = new List<SnapjawBoss>();
    /// <summary>The boss(es) in the game: the lantern flare can stun them, and crab spawners keep out of their arena.</summary>
    public static IReadOnlyList<SnapjawBoss> All => all;

    private readonly SyncVar<byte> state = new SyncVar<byte>();
    private readonly SyncVar<byte> round = new SyncVar<byte>(1);
    private readonly SyncVar<byte> hits = new SyncVar<byte>();

    private Vector3 home;
    private Quaternion homeRotation;
    private float stateEnds, nobodySince = -1f;
    private bool checkedSave;
    private NetworkObject lastAttacker;
    private Transform target;
    private Renderer[] looks;
    private Collider[] colliders;
    private MaterialPropertyBlock block;
    private float shownRise, shownLift, flashUntil;
    private Vector3 bodyRest;
    private Quaternion shellRest;

    public State Now => (State)state.Value;
    public int Round => round.Value;
    public float ArenaRadius => arenaRadius;
    public Vector3 ArenaCentre => home;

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
        if (body == null) body = transform.Find("Body");
        if (shell == null && body != null) shell = body.Find("Shell");
        if (cracks == null || cracks.Length == 0)
        {
            var found = new List<GameObject>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Crack")) found.Add(t.gameObject);
            cracks = found.ToArray();
        }
        if (body != null) bodyRest = body.localPosition;
        if (shell != null) shellRest = shell.localRotation;
        looks = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>();
        block = new MaterialPropertyBlock();
        GetComponent<Rigidbody>().isKinematic = true;
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    public override void OnStartServer()
    {
        base.OnStartServer();
        home = transform.position;
        homeRotation = transform.rotation;
    }

    private void Update()
    {
        if (IsServerInitialized) Think();
        if (IsClientInitialized || IsServerInitialized) Show(Time.deltaTime);
    }

    // ============ Host ============
    private void Think()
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
                if (anyone) { Set(State.Waking, wakeSeconds); Debug.Log("[Snapjaw] Old Snapjaw wakes!", this); }
                return;
            case State.Waking:
                if (Time.time >= stateEnds) Set(State.Fighting);
                return;
            case State.Beaten:
            case State.Resetting:
                if (s == State.Resetting && Time.time >= stateEnds) Heal();
                return;
        }

        // Fighting, Open, RoundBreak: nobody left → dig back in.
        if (!anyone)
        {
            if (nobodySince < 0f) nobodySince = Time.time;
            if (Time.time - nobodySince > resetAfter) { Set(State.Resetting, 2f); Debug.Log("[Snapjaw] Nobody left: he digs back in.", this); }
            return;
        }
        nobodySince = -1f;

        if (s == State.Open && Time.time >= stateEnds) Set(State.Fighting);
        if (s == State.RoundBreak && Time.time >= stateEnds)
        {
            round.Value = (byte)Mathf.Min(3, round.Value + 1);
            hits.Value = 0;
            Set(State.Fighting);
        }
        if (Now != State.Fighting) return;

        // Step 3a: he walks after his target and keeps facing them (the attacks come in step 3b).
        target = PickTarget(nearest);
        if (target != null) WalkToward(target.position, Time.deltaTime);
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
        if (d.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-dt * 3f));
        float gap = d.magnitude - keepDistance;
        if (gap <= 0f) return;
        Vector3 next = transform.position + d.normalized * Mathf.Min(gap, Speed() * dt);
        if (!InArena(next)) return;   // he never leaves his arena
        next.y = GroundY(next);
        transform.position = next;
    }

    private float Speed() => walkSpeed[Mathf.Clamp(round.Value - 1, 0, walkSpeed.Length - 1)];

    /// <summary>Host: a lantern flare (or a pillar crash) lifts his shell open.</summary>
    public void Stun(float seconds)
    {
        if (!IsServerInitialized || Now != State.Fighting) return;
        float open = openSeconds[Mathf.Clamp(round.Value - 1, 0, openSeconds.Length - 1)];
        Set(State.Open, open);
        Debug.Log($"[Snapjaw] Shell open for {open:0.#} s (round {round.Value}, {hits.Value}/{hitsPerRound} hits).", this);
    }

    public void TakeHit(HitInfo hit)
    {
        if (!IsServerInitialized) return;
        State s = Now;
        if (s == State.Fighting || s == State.Waking || s == State.Asleep)
        {
            ClangObserversRpc(hit.point);   // bounces off the shell
            if (hit.attacker != null) lastAttacker = hit.attacker;
            return;
        }
        if (s != State.Open) return;
        if (hit.attacker != null) lastAttacker = hit.attacker;
        hits.Value++;
        FlashObserversRpc();
        if (hits.Value < hitsPerRound) return;

        if (round.Value < 3)
        {
            Set(State.RoundBreak, roundBreakSeconds);
            Debug.Log($"[Snapjaw] Round {round.Value} won!", this);
        }
        else Beat(hit.kind);
    }

    private void Beat(KillType finalBlow)
    {
        Set(State.Beaten);
        // His shell only opens when stunned, so a harpoon finish is always the clean one.
        int grade = finalBlow == KillType.Harpoon ? 4 : finalBlow == KillType.Melee ? 2 : 1;
        Debug.Log($"[Snapjaw] Old Snapjaw is beaten! ({finalBlow}, trophy {ItemData.Stars(grade)} stars)", this);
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
        GameObject go = Instantiate(item.worldPrefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        ServerManager.Spawn(go);
        if (go.TryGetComponent(out WorldItem w))
        {
            w.Launch(Vector3.up * 2f + transform.right * side);
            if (item.graded) w.SetGrade(grade);
        }
    }

    // Dug back in: full health, round 1, back where he sleeps.
    private void Heal()
    {
        round.Value = 1;
        hits.Value = 0;
        lastAttacker = null;
        nobodySince = -1f;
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
            if (p == null || !Alive(p.transform) || !InArena(p.transform.position)) continue;
            float d = (p.transform.position - transform.position).sqrMagnitude;
            if (d < best) { best = d; nearest = p.transform; }
        }
        return nearest != null;
    }

    private bool InArena(Vector3 p) => Flat(p - home).sqrMagnitude < arenaRadius * arenaRadius;

    private static bool Alive(Transform player) => player.TryGetComponent(out PlayerHealth h) && !h.IsDowned;

    // The sand under him (his own collider and players don't count).
    private float GroundY(Vector3 p)
    {
        float best = float.MaxValue, y = p.y;
        foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 8f, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= best || h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<Creature>() != null) continue;
            best = h.distance;
            y = h.point.y;
        }
        return y;
    }

    // ============ Everyone: how he looks ============
    [ObserversRpc(RunLocally = true)]
    private void FlashObserversRpc() => flashUntil = Time.time + 0.15f;

    // A hit on the closed shell: a bright spark and a little burst (placeholder for a proper clang VFX + sound).
    [ObserversRpc(RunLocally = true)]
    private void ClangObserversRpc(Vector3 at) => LanternFlare.Play(at, new Color(1f, 0.95f, 0.85f), 1.5f);

    private void Show(float dt)
    {
        State s = Now;
        bool hidden = s == State.Beaten;
        foreach (Renderer r in looks) if (r != null) r.enabled = !hidden;
        foreach (Collider c in colliders) if (c != null) c.enabled = !hidden;
        if (hidden) return;

        // Rises out of the sand when awake; sinks back when asleep or digging in.
        float rise = s == State.Asleep || s == State.Resetting ? 0f : 1f;
        shownRise = Mathf.MoveTowards(shownRise, rise, dt / (s == State.Waking ? wakeSeconds : 1.5f));
        if (body != null) body.localPosition = bodyRest + Vector3.down * (1.1f * (1f - shownRise));

        // The shell lifts open while he's stunned; he sways, dazed. Staggers back at a round break.
        float lift = s == State.Open ? 1f : 0f;
        shownLift = Mathf.MoveTowards(shownLift, lift, dt * 4f);
        if (shell != null) shell.localRotation = shellRest * Quaternion.Euler(-35f * shownLift, 0f, 0f);
        if (body != null)
        {
            Quaternion sway = s == State.Open ? Quaternion.Euler(0f, Mathf.Sin(Time.time * 1.4f) * 6f, Mathf.Sin(Time.time * 2.1f) * 3f)
                            : s == State.RoundBreak ? Quaternion.Euler(-12f, 0f, Mathf.Sin(Time.time * 9f) * 4f)
                            : Quaternion.identity;
            body.localRotation = Quaternion.Slerp(body.localRotation, sway, 1f - Mathf.Exp(-dt * 6f));
        }

        // One more crack after each round won.
        int shown = round.Value - 1 + (s == State.RoundBreak ? 1 : 0);
        for (int i = 0; i < cracks.Length; i++) if (cracks[i] != null) cracks[i].SetActive(i < shown);

        // Amber glow while open (shoot now!), a white flash on each hit that counts.
        float flash = Mathf.Clamp01((flashUntil - Time.time) / 0.15f);
        float open = s == State.Open ? 0.5f + 0.25f * Mathf.Sin(Time.time * 5f) : 0f;
        Color glow = Color.white * (flash * 2f) + new Color(1f, 0.62f, 0.15f) * open * shownLift;
        foreach (Renderer r in looks)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", glow);
            r.SetPropertyBlock(block);
            if (glow.maxColorComponent > 0f) r.sharedMaterial.EnableKeyword("_EMISSION");
        }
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
    [ContextMenu("Host: Wake (test)")]
    private void WakeForTesting() { if (IsServerInitialized && Now == State.Asleep) Set(State.Waking, wakeSeconds); }

    [ContextMenu("Host: Open Shell 5 s (test)")]
    private void OpenForTesting() { if (IsServerInitialized) { if (Now == State.Asleep) Set(State.Fighting); Stun(5f); } }

    [ContextMenu("Host: Win Round (test)")]
    private void WinRoundForTesting()
    {
        if (!IsServerInitialized || Now == State.Beaten) return;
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
}
