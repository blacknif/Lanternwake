// Lanternwake - EelBrain
// The eel, in open water just under the surface. With crew aboard (or near) a boat that's out at sea, it circles
// the boat and every so often charges the hull: one bump = one leak. It bites swimmers who come close. Otherwise it
// wanders its spawn area. Never leaves the water. Hooked: it thrashes and pulls against the reel.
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

    [Header("Look (placeholder)")]
    [Tooltip("Body pieces, head first; they sway side to side like a swimming eel. Found by name (Segment*) if empty.")]
    [SerializeField] private Transform[] segments;

    private float angle, radius, nextCharge, nextBite, nextWander;
    private bool charging;
    private BoatDeck huntingBoat;
    private static readonly Dictionary<BoatDeck, List<EelBrain>> hunting = new Dictionary<BoatDeck, List<EelBrain>>();
    private Vector3 wanderTarget;
    private Vector3[] segmentRest;

    protected override void Start()
    {
        base.Start();
        angle = Random.Range(0f, 360f);
        radius = Random.Range(circleRadius.x, circleRadius.y);
        nextCharge = Time.time + Random.Range(chargeEvery.x, chargeEvery.y);
        wanderTarget = transform.position;
        if (segments == null || segments.Length == 0)
        {
            var found = new System.Collections.Generic.List<Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>()) if (t.name.StartsWith("Segment")) found.Add(t);
            segments = found.ToArray();
        }
        segmentRest = new Vector3[segments.Length];
        for (int i = 0; i < segments.Length; i++) segmentRest[i] = segments[i].localPosition;
    }

    protected override void Think(float dt)
    {
        // 1. A swimmer close by: bite them.
        Transform swimmer = NearestPlayer(transform.position, biteRange * 2f, out PlayerHealth swimmerHealth, InWater);
        if (swimmer != null)
        {
            Swim(swimmer.position, chargeSpeed * 0.7f, dt);
            if (Time.time >= nextBite && Vector3.Distance(transform.position, swimmer.position + Vector3.up * 0.5f) < 1.6f)
            {
                nextBite = Time.time + biteCooldown;
                swimmerHealth.Damage(biteDamage);
            }
            return;
        }

        // 2. A crewed boat out at sea nearby: circle it and charge the hull now and then.
        BoatDeck boat = TargetBoat();
        if (boat != null && !Claim(boat)) boat = null;   // enough eels on that boat already
        if (boat == null) Release();
        if (boat != null)
        {
            Vector3 centre = boat.transform.position;
            if (charging)
            {
                Vector3 hull = NearestHullPoint(boat, transform.position);
                Swim(hull, chargeSpeed, dt);
                if (Vector3.Distance(Flat(transform.position), Flat(hull)) < 1.6f)
                {
                    BoatLeaks leaks = boat.GetComponentInParent<BoatLeaks>();
                    if (leaks == null) leaks = boat.GetComponentInChildren<BoatLeaks>();
                    if (leaks != null) leaks.CreatureBump(hull);
                    charging = false;
                    nextCharge = Time.time + Random.Range(chargeEvery.x, chargeEvery.y);
                    radius = Random.Range(circleRadius.x, circleRadius.y);
                }
                return;
            }
            angle += swimSpeed / Mathf.Max(1f, radius) * Mathf.Rad2Deg * dt;   // round at swim speed
            Vector3 onCircle = centre + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            Swim(onCircle, swimSpeed * 1.3f, dt);
            if (Time.time >= nextCharge) charging = true;
            return;
        }
        charging = false;

        // 3. Nothing to do: wander its area.
        if (Time.time >= nextWander || Vector3.Distance(Flat(transform.position), Flat(wanderTarget)) < 2f)
        {
            nextWander = Time.time + Random.Range(6f, 12f);
            if (home == null || !home.TryFindSpot(out wanderTarget)) wanderTarget = homePoint + Random.insideUnitSphere * 20f;
        }
        Swim(wanderTarget, swimSpeed * 0.5f, dt);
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

    // Swims toward a point, always just under the waves (never out of the water).
    private void Swim(Vector3 target, float speed, float dt)
    {
        Vector3 to = Flat(target) - Flat(transform.position);
        Vector3 step = to.magnitude > speed * dt ? to.normalized * speed * dt : to;
        Vector3 next = transform.position + step;
        next.y = SeaAt(next) - depth;
        MoveTo(next, to, dt, 4f);
    }

    protected override void FightReel(float dt)
    {
        base.FightReel(dt);
        // Thrashing on the line: a quick twist from side to side.
        transform.rotation *= Quaternion.Euler(0f, Mathf.Sin(Time.time * 14f) * 120f * dt, 0f);
    }

    // The body sways in a wave travelling from head to tail, faster when it swims faster.
    protected override void Animate(float dt)
    {
        if (segments == null || segmentRest == null) return;
        float pace = 2f + Speed * 1.5f;
        for (int i = 0; i < segments.Length; i++)
        {
            if (segments[i] == null) continue;
            float sway = Mathf.Sin(Time.time * pace - i * 0.9f) * 0.12f * (i + 1) / segments.Length;
            segments[i].localPosition = segmentRest[i] + Vector3.right * sway;
        }
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
