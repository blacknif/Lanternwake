// Lanternwake - CreatureBrain
// What the eel and the crab share: the host moves them (their NetworkTransform shows it to everyone), they freeze
// while stunned, and a hooked one fights the reel by pulling away. Each kind adds its own behaviour (EelBrain,
// CrabBrain). The looks (wiggle, scuttle) run on every PC from how fast the creature is moving.
// Getting round things: Steer looks ahead for rocks, driftwood and buildings and picks a clear way past, and
// NoProgress notices when it's stopped getting anywhere, so a brain can give up and go somewhere else.
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Creature))]
public abstract class CreatureBrain : MonoBehaviour
{
    [Tooltip("How hard a hooked one pulls away from the reel (m/s). Below the harpoon's Reel Speed, so reeling wins.")]
    [SerializeField] protected float fightSpeed = 2.5f;

    protected Creature creature;
    protected CreatureSpawner home;
    protected Vector3 homePoint;
    private Vector3 lastPosition;

    /// <summary>Every PC: how fast it's moving (m/s), for the wiggle / scuttle.</summary>
    protected float Speed { get; private set; }

    protected virtual void Awake() => creature = GetComponent<Creature>();

    // Every time it's switched on: when first made, and when reused from the pool somewhere new (Start only runs once).
    protected virtual void OnEnable()
    {
        homePoint = transform.position;
        lastPosition = transform.position;
        Speed = 0f;
        swayFrom = transform.rotation;
        turnSide = 1f;
        turnSideUntil = 0f;
        progressBest = float.MaxValue;
        progressSince = 0f;
        playerNear = true;
        nextNearCheck = 0f;
    }

    // Host: with no player within this far nobody can see it or meet it, so it stops thinking (the raycasts round
    // rocks, the hunting) and waits where it is until someone comes (Jovan, 21 Dec). Eels notice a boat at 60 m.
    private const float SleepRange = 150f;
    private bool playerNear = true;
    private float nextNearCheck;

    private bool PlayerNear()
    {
        if (Time.time < nextNearCheck) return playerNear;
        nextNearCheck = Time.time + 0.5f + Random.value * 0.2f;   // spread out, so they don't all check on one frame
        playerNear = false;
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
            if (p != null && (p.transform.position - transform.position).sqrMagnitude < SleepRange * SleepRange) { playerNear = true; break; }
        return playerNear;
    }

    /// <summary>Host: the spawn area it belongs to (it stays near it).</summary>
    public void SetHome(CreatureSpawner spawner) => home = spawner;

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt > 0f)
        {
            if ((transform.position - lastPosition).sqrMagnitude > 25f) lastPosition = transform.position;   // jumped, not swum
            Speed = Mathf.Lerp(Speed, Vector3.Distance(transform.position, lastPosition) / dt, 1f - Mathf.Exp(-dt * 8f));
            lastPosition = transform.position;
        }
        Animate(dt);
        if (!creature.IsServerInitialized || !creature.IsAlive) return;
        if (creature.IsStunned) { Sway(); return; }                         // frozen, swaying, while stunned
        swayFrom = transform.rotation;
        if (creature.IsHooked) { FightReel(dt); return; }
        if (!PlayerNear()) return;
        Think(dt);
    }

    private Quaternion swayFrom = Quaternion.identity;

    // Dazed: rocks gently round where it was facing.
    private void Sway() =>
        transform.rotation = swayFrom * Quaternion.Euler(Mathf.Sin(Time.time * 1.7f) * 4f, Mathf.Sin(Time.time * 1.1f) * 12f, Mathf.Sin(Time.time * 2.3f) * 5f);

    /// <summary>Host: what it does this frame when free (not stunned, not hooked).</summary>
    protected abstract void Think(float dt);

    /// <summary>Every PC: move the placeholder's parts (wiggle, legs).</summary>
    protected virtual void Animate(float dt) { }

    // Pulls away from the nearest player (who's most likely the one reeling).
    protected virtual void FightReel(float dt)
    {
        Transform player = NearestPlayer(transform.position, 40f, out _);
        if (player == null) return;
        Vector3 away = transform.position - player.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) return;
        MoveTo(transform.position + away.normalized * fightSpeed * dt, away, dt);
    }

    /// <summary>Host: step there, turning to face `facing` (flattened).</summary>
    protected void MoveTo(Vector3 next, Vector3 facing, float dt, float turnSpeed = 6f)
    {
        transform.position = next;
        facing.y = 0f;
        if (facing.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(facing), 1f - Mathf.Exp(-dt * turnSpeed));
    }

    /// <summary>The nearest player within range (null if none).</summary>
    protected static Transform NearestPlayer(Vector3 from, float range, out PlayerHealth health, System.Func<Transform, bool> allowed = null)
    {
        Transform best = null;
        health = null;
        float bestSq = range * range;
        foreach (PlayerIdentity p in PlayerIdentity.OnServer)
        {
            if (p == null) continue;
            Transform t = p.transform;
            float sq = (t.position - from).sqrMagnitude;
            if (sq >= bestSq) continue;
            if (!p.TryGetComponent(out PlayerHealth h) || h.IsDowned) continue;
            if (allowed != null && !allowed(t)) continue;
            bestSq = sq;
            best = t;
            health = h;
        }
        return best;
    }

    /// <summary>A player with their feet under the water (swimming), not on the boat.</summary>
    protected static bool InWater(Transform player)
    {
        Ocean ocean = Ocean.Instance;
        if (ocean == null) return false;
        Vector3 p = player.position;
        return ocean.GetHeight(p) > p.y + 0.3f && player.GetComponentInParent<BoatDeck>() == null;
    }

    protected static float SeaAt(Vector3 p) => Ocean.Instance != null ? Ocean.Instance.GetHeight(p) : 0f;

    // ============ Getting round things (host) ============
    private static readonly RaycastHit[] feelerHits = new RaycastHit[16];
    private static readonly float[] FanAngles = { 25f, 50f, 75f, 100f, 130f };
    private float turnSide = 1f, turnSideUntil;
    private Vector3 progressGoal;
    private float progressBest = float.MaxValue, progressSince;

    /// <summary>Host: which way (flat, unit length) to head for `wanted` without running into anything solid,
    /// looking `range` ahead with a ball of `radius` held `centreHeight` above its feet. Surfaces flatter than
    /// `floorNormal` (the up part of their normal) count as ground to walk on, not obstacles; pass 2 for none
    /// (in water, a rising seabed is in the way). Zero means boxed in: every way is blocked.</summary>
    protected Vector3 Steer(Vector3 wanted, float range, float radius, float centreHeight, float floorNormal)
    {
        wanted.y = 0f;
        if (wanted.sqrMagnitude < 1e-6f) return Vector3.zero;
        wanted.Normalize();
        Vector3 origin = transform.position + Vector3.up * centreHeight;
#if UNITY_EDITOR
        feelers.Clear();
#endif
        if (Clear(origin, wanted, range, radius, floorNormal)) return wanted;
        // Blocked straight ahead: fan out, trying the side it turned to last time first, so it keeps going round
        // the same way instead of wobbling in front of the rock.
        if (Time.time > turnSideUntil && Random.value < 0.5f) turnSide = -turnSide;
        foreach (float angle in FanAngles)
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? turnSide : -turnSide;
                Vector3 dir = Quaternion.Euler(0f, side * angle, 0f) * wanted;
                if (!Clear(origin, dir, range, radius, floorNormal)) continue;
                turnSide = side;
                turnSideUntil = Time.time + 1f;
                return dir;
            }
        return Vector3.zero;
    }

    private bool Clear(Vector3 origin, Vector3 dir, float range, float radius, float floorNormal)
    {
        int n = Physics.SphereCastNonAlloc(origin, radius, dir, feelerHits, range, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore);
        bool clear = true;
        for (int i = 0; i < n && clear; i++)
        {
            RaycastHit h = feelerHits[i];
            if (h.distance <= 0f) continue;                       // already touching at the start: let it out
            if (h.rigidbody != null) continue;                    // things that move: the boat, crates, creatures
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.normal.y > floorNormal) continue;               // ground it can walk on
            clear = false;
        }
#if UNITY_EDITOR
        feelers.Add((origin, dir * range, clear));
#endif
        return clear;
    }

    /// <summary>Host: call every frame it heads for `goal`. True (once) when it has gone `seconds` without getting
    /// 0.3 m closer: it's stuck, time to give up on that goal. A goal that jumps more than 2 m starts the count again.</summary>
    protected bool NoProgress(Vector3 goal, float seconds)
    {
        Vector3 d = goal - transform.position;
        d.y = 0f;
        float distance = d.magnitude;
        Vector3 moved = goal - progressGoal;
        moved.y = 0f;
        if (moved.sqrMagnitude > 4f || distance < progressBest - 0.3f)
        {
            if (moved.sqrMagnitude > 4f) progressGoal = goal;
            progressBest = distance;
            progressSince = Time.time;
            return false;
        }
        if (Time.time - progressSince < seconds) return false;
        progressBest = distance;
        progressSince = Time.time;
        return true;
    }

#if UNITY_EDITOR
    private readonly List<(Vector3 from, Vector3 ray, bool clear)> feelers = new List<(Vector3, Vector3, bool)>();

    // Scene view, creature selected, playing (host): green feelers are clear, red ones hit something.
    private void OnDrawGizmosSelected()
    {
        foreach (var f in feelers)
        {
            Gizmos.color = f.clear ? Color.green : Color.red;
            Gizmos.DrawLine(f.from, f.from + f.ray);
            Gizmos.DrawWireSphere(f.from + f.ray, 0.1f);
        }
    }
#endif
}
