// Lanternwake - CreatureBrain
// What the eel and the crab share: the host moves them (their NetworkTransform shows it to everyone), they freeze
// while stunned, and a hooked one fights the reel by pulling away. Each kind adds its own behaviour (EelBrain,
// CrabBrain). The looks (wiggle, scuttle) run on every PC from how fast the creature is moving.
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

    protected virtual void Start()
    {
        homePoint = transform.position;
        lastPosition = transform.position;
    }

    /// <summary>Host: the spawn area it belongs to (it stays near it).</summary>
    public void SetHome(CreatureSpawner spawner) => home = spawner;

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt > 0f)
        {
            Speed = Mathf.Lerp(Speed, Vector3.Distance(transform.position, lastPosition) / dt, 1f - Mathf.Exp(-dt * 8f));
            lastPosition = transform.position;
        }
        Animate(dt);
        if (!creature.IsServerInitialized || !creature.IsAlive) return;
        if (creature.IsStunned) { Sway(); return; }                         // frozen, swaying, while stunned
        swayFrom = transform.rotation;
        if (creature.IsHooked) { FightReel(dt); return; }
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
}
