// Lanternwake - CrabBrain
// The crab, on beaches (and the dock, never the boat). It wanders near home; a player on land within Notice Range
// gets chased, nipped (a share of a heart), then it backs off for a moment and comes again. It loses interest past
// Give Up Range. It walks only where there's ground above the sea, so it can't follow you into the water or aboard.
using UnityEngine;

public class CrabBrain : CreatureBrain
{
    [SerializeField] private float wanderSpeed = 1.2f;
    [SerializeField] private float chaseSpeed = 3f;
    [Tooltip("Wanders this far from where it spawned (m).")]
    [SerializeField] private float wanderRadius = 8f;
    [SerializeField] private float noticeRange = 6f;
    [SerializeField] private float giveUpRange = 15f;
    [Tooltip("Share of a heart one nip takes.")]
    [SerializeField, Range(0f, 1f)] private float nipDamage = 0.25f;
    [Tooltip("After a nip it backs off for this long (s).")]
    [SerializeField] private float backOffSeconds = 2f;

    [Header("Look (placeholder)")]
    [Tooltip("Legs (found by name Leg* if empty): they tick up and down while it walks.")]
    [SerializeField] private Transform[] legs;
    [Tooltip("Claws (found by name Claw* if empty): they snap when it nips.")]
    [SerializeField] private Transform[] claws;

    private Vector3 wanderTarget;
    private float nextWander, backOffUntil, lastNip = -10f;
    private Transform chasing;
    private Vector3[] legRest;
    private Quaternion[] clawRest;

    protected override void Start()
    {
        base.Start();
        wanderTarget = transform.position;
        legs = Find(legs, "Leg");
        claws = Find(claws, "Claw");
        legRest = new Vector3[legs.Length];
        for (int i = 0; i < legs.Length; i++) legRest[i] = legs[i].localPosition;
        clawRest = new Quaternion[claws.Length];
        for (int i = 0; i < claws.Length; i++) clawRest[i] = claws[i].localRotation;
    }

    private Transform[] Find(Transform[] given, string prefix)
    {
        if (given != null && given.Length > 0) return given;
        var found = new System.Collections.Generic.List<Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>()) if (t.name.StartsWith(prefix)) found.Add(t);
        return found.ToArray();
    }

    protected override void Think(float dt)
    {
        // Who to chase: keep the one we have until they're out of reach; else the nearest player on land.
        if (chasing != null && (Vector3.Distance(chasing.position, transform.position) > giveUpRange || !OnLand(chasing))) chasing = null;
        if (chasing == null) chasing = NearestPlayer(transform.position, noticeRange, out _, OnLand);

        if (chasing != null)
        {
            Vector3 to = chasing.position - transform.position;
            if (Time.time < backOffUntil) { Walk(transform.position - to, wanderSpeed * 1.5f, dt, faceTarget: chasing.position); return; }
            Walk(chasing.position, chaseSpeed, dt, faceTarget: chasing.position);
            if (to.magnitude < 1.2f && chasing.TryGetComponent(out PlayerHealth health))
            {
                health.Damage(nipDamage);
                lastNip = Time.time;
                backOffUntil = Time.time + backOffSeconds;
                NipObservers();
            }
            return;
        }

        if (Time.time >= nextWander || Vector3.Distance(transform.position, wanderTarget) < 0.5f)
        {
            nextWander = Time.time + Random.Range(3f, 6f);
            Vector2 r = Random.insideUnitCircle * wanderRadius;
            wanderTarget = homePoint + new Vector3(r.x, 0f, r.y);
        }
        Walk(wanderTarget, wanderSpeed, dt, faceTarget: wanderTarget);
    }

    // Sideways is how crabs walk: it faces the target but moves along the ground, only where there's ground.
    private void Walk(Vector3 target, float speed, float dt, Vector3 faceTarget)
    {
        Vector3 to = target - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.0004f) return;
        Vector3 next = transform.position + Vector3.ClampMagnitude(to.normalized * speed * dt, to.magnitude);
        if (!GroundAt(next, out Vector3 ground)) { nextWander = 0f; return; }   // edge of the beach / the water: turn round
        Vector3 face = faceTarget - transform.position;
        MoveTo(ground, Quaternion.Euler(0f, 90f, 0f) * face, dt, 5f);   // side-on to where it's going
    }

    // Ground under this point that a crab can stand on: above the sea, not the boat.
    private static bool GroundAt(Vector3 p, out Vector3 ground)
    {
        ground = p;
        RaycastHit hit = default;
        float best = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 4f, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= best || h.collider.GetComponentInParent<Creature>() != null) continue;   // itself, other crabs
            best = h.distance;
            hit = h;
        }
        if (best == float.MaxValue) return false;
        if (hit.collider.GetComponentInParent<BoatDeck>() != null) return false;   // never aboard
        if (hit.point.y < SeaAt(hit.point) - 0.1f) return false;               // never into the sea
        ground = hit.point;
        return true;
    }

    // On the ground (beach or dock), not swimming and not aboard.
    private static bool OnLand(Transform player) =>
        !InWater(player) && player.GetComponentInParent<BoatDeck>() == null && GroundAt(player.position, out _);

    protected override void FightReel(float dt)
    {
        base.FightReel(dt);
        if (GroundAt(transform.position, out Vector3 ground) && ground.y > transform.position.y - 1f)
            transform.position = new Vector3(transform.position.x, ground.y, transform.position.z);   // keeps its feet on the sand
    }

    private void NipObservers() => lastNip = Time.time;   // the claws snap on the host; guests see the nip as the player's hurt flash

    // Legs tick while it walks; claws snap shut for a moment after a nip.
    protected override void Animate(float dt)
    {
        float walk = Mathf.Clamp01(Speed / 2f);
        for (int i = 0; i < legs.Length; i++)
            if (legs[i] != null)
                legs[i].localPosition = legRest[i] + Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * 14f + i * 1.7f)) * 0.05f * walk);
        float snap = Mathf.Clamp01(1f - (Time.time - lastNip) / 0.3f);
        for (int i = 0; i < claws.Length; i++)
            if (claws[i] != null) claws[i].localRotation = clawRest[i] * Quaternion.Euler(0f, (i % 2 == 0 ? -1f : 1f) * 35f * snap, 0f);
    }
}
