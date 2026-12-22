// Lanternwake - EelBrain
// The eel, in open water just under the surface. With crew aboard (or near) a boat that's out at sea, it circles
// the boat and every so often coils up and charges the hull: one bump = one leak. It bites swimmers who come close
// (a wind-up, then the snap). Otherwise it wanders its spawn area. Never leaves the water. Hooked: it thrashes and
// pulls against the reel. It swims round rocks, shallows and islets (never the boat: that it means to hit), and
// gives up on a spot or a swimmer it can't get to. What it's doing goes to Creature (SetMode / Act) so EelAnimator
// shows it on every PC.
using System.Collections.Generic;
using UnityEngine;

public class EelBrain : CreatureBrain
{
    [Header("Swimming")]
    [SerializeField] private float swimSpeed = 4f;
    [SerializeField] private float chargeSpeed = 9f;
    [Tooltip("How deep it swims (m under the waves).")]
    [SerializeField] private float depth = 0.4f;

    [Header("The boat")]
    [Tooltip("Goes after a boat with a player aboard or this close to it (m).")]
    [SerializeField] private float crewRange = 30f;
    [Tooltip("Notices a boat this close (m), and gives up past this far from its spawn area.")]
    [SerializeField] private float boatRange = 60f;
    [Tooltip("Circles the boat this far out (m).")]
    [SerializeField] private Vector2 circleRadius = new Vector2(8f, 12f);
    [Tooltip("Seconds between charges at the hull.")]
    [SerializeField] private Vector2 chargeEvery = new Vector2(10f, 20f);
    [Tooltip("At most this many eels circle and charge one boat at once; the rest keep to their wandering.")]
    [SerializeField, Min(1)] private int maxPerBoat = 4;

    [Header("Swimmers")]
    [SerializeField] private float biteRange = 5f;
    [Tooltip("Share of a heart one bite takes.")]
    [SerializeField, Range(0f, 1f)] private float biteDamage = 0.25f;
    [SerializeField] private float biteCooldown = 2f;
    [Tooltip("The snap still lands this close (m) after the wind-up (the swimmer may have backed off a little).")]
    [SerializeField] private float biteReach = 2.4f;

    [Header("Charging")]
    [Tooltip("Seconds it coils up, slowing and turning to the hull, before it charges (a warning to the crew).")]
    [SerializeField] private float coilSeconds = 0.7f;

    private float angle, radius, nextCharge, nextBite, nextWander;
    private float biteLandsAt = -1f, coilEnds = -1f;
    private bool charging;
    private EelAnimator looks;
    private BoatDeck huntingBoat;
    private static readonly Dictionary<BoatDeck, List<EelBrain>> hunting = new Dictionary<BoatDeck, List<EelBrain>>();
    private Vector3 wanderTarget;

    [Header("Getting round things")]
    [Tooltip("How far ahead it looks for rocks, shallows and islets (m).")]
    [SerializeField] private float lookAhead = 2.5f;
    [Tooltip("Half its thickness, for squeezing past things (m).")]
    [SerializeField] private float bodyRadius = 0.3f;
    [Tooltip("Seconds without getting any closer before it gives up (a new spot, or leaves that swimmer alone).")]
    [SerializeField] private float stuckSeconds = 3f;
    [Tooltip("Seconds it leaves a swimmer alone after giving up on reaching them.")]
    [SerializeField] private float giveUpSeconds = 4f;

    private Transform ignoring;
    private float ignoreUntil;

    protected override void OnEnable()
    {
        base.OnEnable();
        // A fresh plan each time it's switched on (it may be one reused from the pool).
        charging = false;
        biteLandsAt = coilEnds = -1f;
        nextBite = nextWander = 0f;
        huntingBoat = null;
        ignoring = null;
        ignoreUntil = 0f;
        angle = Random.Range(0f, 360f);
        radius = Random.Range(circleRadius.x, circleRadius.y);
        nextCharge = Time.time + Random.Range(chargeEvery.x, chargeEvery.y);
        wanderTarget = transform.position;
        looks = GetComponent<EelAnimator>();
    }

    private void SetMode(EelMove move) => creature.SetMode((byte)move);

    protected override void Think(float dt)
    {
        // 1. A swimmer close by: bite them (pull back with the mouth wide for the wind-up, then the snap lands).
        Transform swimmer = NearestPlayer(transform.position, biteRange * 2f, out PlayerHealth swimmerHealth,
            t => InWater(t) && !(t == ignoring && Time.time < ignoreUntil));
        if (swimmer != null)
        {
            SetMode(EelMove.Hunt);
            float distance = Vector3.Distance(transform.position, swimmer.position + Vector3.up * 0.5f);
            if (biteLandsAt >= 0f)
            {
                Swim(swimmer.position, chargeSpeed * 0.15f, dt);   // hangs back, facing them
                if (Time.time < biteLandsAt) return;
                biteLandsAt = -1f;
                nextBite = Time.time + biteCooldown;
                if (distance < biteReach) swimmerHealth.Damage(biteDamage, this);
                return;
            }
            if (!Swim(swimmer.position, chargeSpeed * 0.7f, dt))
            {
                ignoring = swimmer;                          // can't get to them (round rocks, in the shallows)
                ignoreUntil = Time.time + giveUpSeconds;
                return;
            }
            if (Time.time >= nextBite && distance < 1.6f)
            {
                biteLandsAt = Time.time + (looks != null ? looks.BiteWindup : 0.35f);
                creature.Act((byte)EelMove.Bite);
            }
            return;
        }
        biteLandsAt = -1f;

        // 2. A crewed boat out at sea nearby: circle it and charge the hull now and then.
        BoatDeck boat = TargetBoat();
        if (boat != null && !Claim(boat)) boat = null;   // enough eels on that boat already
        if (boat == null) Release();
        if (boat != null)
        {
            Vector3 centre = boat.transform.position;
            if (coilEnds >= 0f)
            {
                // Coiling: nearly stops and turns to the hull, then goes.
                SetMode(EelMove.Coil);
                Swim(NearestHullPoint(boat, transform.position), swimSpeed * 0.15f, dt);
                if (Time.time >= coilEnds) { coilEnds = -1f; charging = true; }
                return;
            }
            if (charging)
            {
                SetMode(EelMove.Charge);
                Vector3 hull = NearestHullPoint(boat, transform.position);
                Swim(hull, chargeSpeed, dt);
                if (Vector3.Distance(Flat(transform.position), Flat(hull)) < 1.6f)
                {
                    BoatLeaks leaks = boat.GetComponentInParent<BoatLeaks>();
                    if (leaks == null) leaks = boat.GetComponentInChildren<BoatLeaks>();
                    if (leaks != null) leaks.CreatureBump(hull);
                    creature.Act((byte)EelMove.Ram);
                    charging = false;
                    nextCharge = Time.time + Random.Range(chargeEvery.x, chargeEvery.y);
                    radius = Random.Range(circleRadius.x, circleRadius.y);
                }
                return;
            }
            angle += swimSpeed / Mathf.Max(1f, radius) * Mathf.Rad2Deg * dt;   // round at swim speed
            Vector3 onCircle = centre + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            Swim(onCircle, swimSpeed * 1.3f, dt);
            SetMode(EelMove.Hunt);
            if (Time.time >= nextCharge) coilEnds = Time.time + coilSeconds;
            return;
        }
        charging = false;
        coilEnds = -1f;
        SetMode(EelMove.Cruise);

        // 3. Nothing to do: wander its area.
        if (Time.time >= nextWander || Vector3.Distance(Flat(transform.position), Flat(wanderTarget)) < 2f)
        {
            nextWander = Time.time + Random.Range(6f, 12f);
            if (home == null || !home.TryFindSpot(out wanderTarget)) wanderTarget = homePoint + Random.insideUnitSphere * 20f;
        }
        if (!Swim(wanderTarget, swimSpeed * 0.5f, dt)) nextWander = 0f;   // can't get there: pick another spot
    }

    // A boat worth going after: someone aboard or near it, out at sea (not moored), not too far from home.
    private BoatDeck TargetBoat()
    {
        BoatDeck boat = BoatDeck.Nearest(transform.position);
        if (boat == null) return null;
        Vector3 b = boat.transform.position;
        if (Vector3.Distance(Flat(b), Flat(transform.position)) > boatRange) return null;
        if (home != null && Vector3.Distance(Flat(b), Flat(home.transform.position)) > Mathf.Max(home.Size.x, home.Size.z) * 0.5f + boatRange) return null;
        BoatMooring mooring = boat.GetComponentInParent<BoatMooring>();
        if (mooring != null && mooring.MooredAt != null) return null;
        return NearestPlayer(b, crewRange, out _) != null ? boat : null;
    }

    // A place in the boat's hunting party (at most Max Per Boat eels).
    private bool Claim(BoatDeck boat)
    {
        if (huntingBoat == boat) return true;
        Release();
        if (!hunting.TryGetValue(boat, out List<EelBrain> party)) hunting[boat] = party = new List<EelBrain>();
        party.RemoveAll(e => e == null || !e.isActiveAndEnabled);
        if (party.Count >= maxPerBoat) return false;
        party.Add(this);
        huntingBoat = boat;
        return true;
    }

    private void Release()
    {
        if (huntingBoat != null && hunting.TryGetValue(huntingBoat, out List<EelBrain> party)) party.Remove(this);
        huntingBoat = null;
        charging = false;
        coilEnds = -1f;
    }

    private void OnDisable() => Release();

    private static Vector3 NearestHullPoint(BoatDeck boat, Vector3 from)
    {
        Vector3 best = boat.transform.position;
        float bestSq = float.MaxValue;
        foreach (Collider c in boat.HullColliders)
        {
            if (c == null) continue;
            Vector3 p = c.ClosestPoint(from);
            float sq = (p - from).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = p; }
        }
        return best;
    }

    // Swims toward a point, always just under the waves (never out of the water), round anything solid in the way
    // (in water a rising seabed counts too). False once it has been stuck (no closer) for Stuck Seconds.
    private bool Swim(Vector3 target, float speed, float dt)
    {
        Vector3 to = Flat(target) - Flat(transform.position);
        if (to.sqrMagnitude < 1e-4f) return true;
        bool stuck = NoProgress(target, stuckSeconds);
        Vector3 dir = Steer(to, lookAhead, bodyRadius, 0f, 2f);
        if (dir == Vector3.zero) { MoveTo(transform.position, to, dt, 4f); return !stuck; }   // boxed in: turn, wait
        Vector3 next = transform.position + dir * Mathf.Min(speed * dt, to.magnitude);
        next.y = SeaAt(next) - depth;
        MoveTo(next, dir, dt, 4f);   // faces the way it's actually going, so it curves round
        return !stuck;
    }

    protected override void FightReel(float dt)
    {
        SetMode(EelMove.Hooked);
        biteLandsAt = -1f;
        base.FightReel(dt);
        // Thrashing on the line: a quick twist from side to side.
        transform.rotation *= Quaternion.Euler(0f, Mathf.Sin(Time.time * 14f) * 120f * dt, 0f);
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
