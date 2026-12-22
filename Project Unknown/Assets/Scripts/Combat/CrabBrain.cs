// Lanternwake - CrabBrain
// The crab, on beaches (and the dock, never the boat). It wanders near home; a player on land within Notice Range
// is spotted (it rears up for a moment, a warning), then chased and nipped (a wind-up, then the snap: a share of a
// heart), then it backs off for a moment and comes again. It loses interest past Give Up Range. It walks only where
// there's ground above the sea, so it can't follow you into the water or aboard. It walks round rocks, driftwood and
// buildings (steps over anything lower than Step Up), and gives up on a spot or a player it can't get to.
// What it's doing goes to Creature (SetMode / Act) so CrabAnimator shows it on every PC.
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
    [Tooltip("Seconds it freezes, reared up, when it first spots someone (a warning).")]
    [SerializeField] private float noticeSeconds = 0.5f;
    [Tooltip("The snap still lands this close (m) after the wind-up (they may have stepped back a little).")]
    [SerializeField] private float nipReach = 1.6f;

    [Header("Getting round things")]
    [Tooltip("How far ahead it looks for rocks, driftwood and the like (m).")]
    [SerializeField] private float lookAhead = 1.2f;
    [Tooltip("Half its width, for squeezing past things (m).")]
    [SerializeField] private float bodyRadius = 0.35f;
    [Tooltip("It steps over anything lower than this (m); taller things it walks round.")]
    [SerializeField] private float stepUp = 0.2f;
    [Tooltip("Seconds without getting any closer before it gives up (picks a new spot, or leaves that player alone).")]
    [SerializeField] private float stuckSeconds = 2f;
    [Tooltip("Seconds it leaves a player alone after giving up on reaching them.")]
    [SerializeField] private float giveUpSeconds = 4f;

    private Vector3 wanderTarget;
    private float nextWander, backOffUntil, noticeEnds = -1f, nipLandsAt = -1f, ignoreUntil;
    private Transform chasing, ignoring;
    private CrabAnimator looks;

    protected override void OnEnable()
    {
        base.OnEnable();
        // A fresh plan each time it's switched on (it may be one reused from the pool).
        chasing = ignoring = null;
        nextWander = backOffUntil = ignoreUntil = 0f;
        noticeEnds = nipLandsAt = -1f;
        wanderTarget = transform.position;
        looks = GetComponent<CrabAnimator>();
    }

    private void SetMode(CrabMove move) => creature.SetMode((byte)move);

    // Turns on the spot to face a point (claws towards it).
    private void Face(Vector3 point, float dt) => MoveTo(transform.position, point - transform.position, dt, 12f);

    protected override void Think(float dt)
    {
        // Who to chase: keep the one we have until they're out of reach; else the nearest player on land.
        Transform had = chasing;
        if (chasing != null && (Vector3.Distance(chasing.position, transform.position) > giveUpRange || !Chaseable(chasing))) chasing = null;
        if (chasing == null) chasing = NearestPlayer(transform.position, noticeRange, out _, Chaseable);
        if (chasing == null) noticeEnds = nipLandsAt = -1f;
        else if (had == null) noticeEnds = Time.time + noticeSeconds;   // just spotted them

        if (chasing != null)
        {
            Vector3 to = chasing.position - transform.position;
            // 1. Spotted: freezes, reared up, facing them.
            if (Time.time < noticeEnds) { SetMode(CrabMove.Alert); Face(chasing.position, dt); return; }
            // 2. Winding up a nip: turns to face them; the nip lands at the snap if they're still close.
            if (nipLandsAt >= 0f)
            {
                Face(chasing.position, dt);
                if (Time.time < nipLandsAt) return;
                nipLandsAt = -1f;
                backOffUntil = Time.time + backOffSeconds;
                if (to.magnitude < nipReach && chasing.TryGetComponent(out PlayerHealth health)) health.Damage(nipDamage, this);
                return;
            }
            // 3. Backing off after a nip.
            if (Time.time < backOffUntil)
            {
                SetMode(CrabMove.BackOff);
                Walk(transform.position - to, wanderSpeed * 1.5f, dt, faceTarget: chasing.position);
                return;
            }
            // 4. Chasing; close enough: start a nip with the claw on their side.
            SetMode(CrabMove.Chase);
            if (!Walk(chasing.position, chaseSpeed, dt, faceTarget: chasing.position))
            {
                // Can't get to them (they're on a rock, or round something it can't find a way past): leave them be.
                ignoring = chasing;
                ignoreUntil = Time.time + giveUpSeconds;
                chasing = null;
                return;
            }
            if (to.magnitude < 1.2f)
            {
                nipLandsAt = Time.time + (looks != null ? looks.NipWindup : 0.3f);
                creature.Act((byte)(Vector3.Dot(to, transform.right) < 0f ? CrabMove.NipLeft : CrabMove.NipRight));
            }
            return;
        }
        SetMode(CrabMove.Wander);

        if (Time.time >= nextWander || Vector3.Distance(transform.position, wanderTarget) < 0.5f)
        {
            nextWander = Time.time + Random.Range(3f, 6f);
            Vector2 r = Random.insideUnitCircle * wanderRadius;
            wanderTarget = homePoint + new Vector3(r.x, 0f, r.y);
        }
        if (!Walk(wanderTarget, wanderSpeed, dt, faceTarget: wanderTarget)) nextWander = 0f;   // can't get there: pick another spot
    }

    private bool Chaseable(Transform player) => OnLand(player) && !(player == ignoring && Time.time < ignoreUntil);

    // Sideways is how crabs walk: it faces the target but moves along the ground, only where there's ground, round
    // anything in the way. False once it has been stuck (no closer) for Stuck Seconds.
    private bool Walk(Vector3 target, float speed, float dt, Vector3 faceTarget)
    {
        Vector3 to = target - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.0004f) return true;
        if (NoProgress(target, stuckSeconds)) return false;
        // The feeler ball rides Step Up above the sand, so anything lower passes under it (it steps over).
        Vector3 dir = Steer(to, lookAhead, bodyRadius, stepUp + bodyRadius, 0.7f);
        if (dir == Vector3.zero) return true;                                    // boxed in: wait (gives up if it lasts)
        Vector3 next = transform.position + dir * Mathf.Min(speed * dt, to.magnitude);
        if (!GroundAt(next, out Vector3 ground)) { nextWander = 0f; return true; }   // edge of the beach / the water: turn round
        if (ground.y > transform.position.y + stepUp) return true;              // a ledge too tall to step up
        Vector3 face = faceTarget - transform.position;
        MoveTo(ground, Quaternion.Euler(0f, 90f, 0f) * face, dt, 5f);   // side-on to where it's going
        return true;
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
        SetMode(CrabMove.Hooked);
        nipLandsAt = noticeEnds = -1f;
        base.FightReel(dt);
        if (GroundAt(transform.position, out Vector3 ground) && ground.y > transform.position.y - 1f)
            transform.position = new Vector3(transform.position.x, ground.y, transform.position.z);   // keeps its feet on the sand
    }
}
