// Lanternwake - CrabAnimator
// The crab's looks, on every PC: legs that really step (three down, three up, like a real crab; feet stay planted on
// the sand while the body moves over them), claws and pincers, and a clear look for every mood from calm to angry,
// each with its own hook below (UnityEvents) so effects and sounds can be dropped in without code:
//   Wander   low and easy, slow steps, claws tucked      Peck     (idle) picks at the sand, lifts it to its mouth
//   Alert    spots you: rears up tall, claws snap up     Chase    stands high, claws wide and open, clacks them
//   Nip      rears back mouth-wide, lunges, slams shut   Back Off scuttles back, claws up to guard
//   Hurt     knocked away from the hit                   Hooked   legs scrabble, claws flail
//   Stunned  flips onto its back, legs wiggling          Dying    flips over, legs curl up, it fades
// The host decides the moods (CrabBrain → Creature's SetMode / Act, its stun and its death); this only reads them,
// so every PC shows the same. Pecks and clacks are little extras each PC times on its own.
// Drives the model made by ArtSource/Tools/build_crab.py (Body, LegL0..LegR2 + _Lower + _Foot, ClawL/R + _Pincer +
// _Tip, Mouth). Everything is placed relative to the crab, so the parts' own import axes don't matter.
// Put it on the Crab root next to CrabBrain.
using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>What a crab is doing. The first five are moods (Creature.Mode), the nips are one-off moves
/// (Creature.Act), the rest come from being hit, stunned or killed, or are its own idle extras.</summary>
public enum CrabMove : byte { Wander, Alert, Chase, BackOff, Hooked, NipLeft, NipRight, Hurt, Stunned, Dying, Peck, Clack }

[RequireComponent(typeof(Creature))]
public class CrabAnimator : MonoBehaviour
{
    [Header("Walking")]
    [Tooltip("Seconds one step takes: calm, angry (quicker the faster it goes).")]
    [SerializeField] private Vector2 stepSeconds = new Vector2(0.26f, 0.13f);
    [Tooltip("How high a foot lifts (m): calm, angry.")]
    [SerializeField] private Vector2 stepLift = new Vector2(0.05f, 0.1f);
    [Tooltip("A foot steps when it's this far from where it belongs (m).")]
    [SerializeField] private float stepAfter = 0.09f;

    [Header("Moods")]
    [Tooltip("How much taller it stands (m): Alert, Chase, Back Off.")]
    [SerializeField] private Vector3 rise = new Vector3(0.09f, 0.06f, 0.03f);
    [Tooltip("How quickly calm moods blend (lower = smoother).")]
    [SerializeField] private float calmEase = 4f;
    [Tooltip("...and how quickly angry ones kick in (higher = snappier).")]
    [SerializeField] private float attackEase = 14f;
    [Tooltip("Seconds between idle pecks at the sand (fewest, most).")]
    [SerializeField] private Vector2 peckEvery = new Vector2(2.5f, 5f);
    [Tooltip("Seconds between claw clacks while chasing (fewest, most).")]
    [SerializeField] private Vector2 clackEvery = new Vector2(1.2f, 2.4f);

    [Header("Nip (big on purpose)")]
    [Tooltip("Seconds from the nip starting to the snap (CrabBrain lands the nip then).")]
    [SerializeField] private float nipWindup = 0.3f;
    [Tooltip("How wide the pincer opens for a nip (degrees).")]
    [SerializeField] private float nipOpen = 60f;
    [Tooltip("How far the body lunges in the snap (m).")]
    [SerializeField] private float lunge = 0.2f;

    [Header("Effects & sound hooks (every PC)")]
    [Tooltip("A foot lands (LastFoot says which): sand puffs, ticks.")]
    public UnityEvent onStep = new UnityEvent();
    [Tooltip("An idle peck: the pincer pinches the sand.")]
    public UnityEvent onPeck = new UnityEvent();
    [Tooltip("It spots someone and rears up.")]
    public UnityEvent onNotice = new UnityEvent();
    [Tooltip("Each claw clack while it chases.")]
    public UnityEvent onClack = new UnityEvent();
    [Tooltip("A nip starts: rearing back, pincer wide.")]
    public UnityEvent onNipOpen = new UnityEvent();
    [Tooltip("The pincer slams shut (the moment the nip lands).")]
    public UnityEvent onNipSnap = new UnityEvent();
    public UnityEvent onBackOff = new UnityEvent();
    public UnityEvent onHurt = new UnityEvent();
    public UnityEvent onHooked = new UnityEvent();
    [Tooltip("Flips onto its back.")]
    public UnityEvent onStunned = new UnityEvent();
    [Tooltip("Flips back onto its feet.")]
    public UnityEvent onStunEnd = new UnityEvent();
    public UnityEvent onDying = new UnityEvent();

    /// <summary>Every PC: a move started (for code that wants them all in one place).</summary>
    public event Action<CrabMove> MoveStarted;
    /// <summary>Every PC: a foot landed.</summary>
    public event Action<Transform> Stepped;
    /// <summary>What it's showing right now (a one-off move while it plays, otherwise its mood).</summary>
    public CrabMove Current { get; private set; }
    public float NipWindup => nipWindup;
    /// <summary>The foot that landed last (for step effects).</summary>
    public Transform LastFoot { get; private set; }
    /// <summary>Where to put mouth effects (bubbles, a munch).</summary>
    public Transform Mouth => mouth != null ? mouth : transform;
    /// <summary>Where the last nip's pincer is (for a snap spark).</summary>
    public Transform NipTip => claws != null && claws.Length > nipClaw ? claws[nipClaw].tip : Mouth;

    private const float SnapTime = 0.09f, NipRecover = 0.45f, HurtTime = 0.5f, FlipTime = 0.4f, PeckTime = 1.1f,
        ClackTime = 0.32f, CurlTime = 0.6f;

    private class Leg
    {
        public Transform upper, lower, foot;
        public int group;
        public float a, b;                    // hip→knee, knee→foot (m)
        public Vector3 hipRel, footRel;       // from the body's middle, in the crab's own space at rest
        public Vector3 home;                  // where the foot belongs, in the crab's own space
        public Quaternion offUpper, offLower; // rest rotation, against the leg's own frame
        public Vector3 footW, fromW;          // where the foot is (world); where a step started
        public bool stepping;
        public float t;
    }

    private class Claw
    {
        public Transform arm, pincer, tip;
        public Vector3 shoulderRel, flat, outward;   // crab space; flat = its direction seen from above
        public float restPitch;
        public Quaternion offArm, pincerRest;
        public Vector3 pincerAxis;                    // opens the lower finger downward, in the pincer's space
        public float raise, spread, open;             // eased, degrees
    }

    private Creature creature;
    private Transform body, mouth;
    private Leg[] legs;
    private Claw[] claws;
    private Vector3 bodyRestPos, bodyRestScale;
    private Quaternion bodyRestRot;
    private float halfHeight;

    private Vector3 lastPosition, velocity;
    private float speed, stance, pitchUp, roll, anger, flip, flipSide = 1f, curl, stillFor;
    private byte lastMode = 255;
    private float alertT = -1f, nipT = -1f, hurtT = -1f, peckT = -1f, clackT = -1f, dyingT = -1f;
    private int nipClaw, peckClaw, clacks;
    private bool snapped, pecked, resting;
    private Vector3 hurtFrom;
    private float nextPeck, nextClack;

    private void Awake()
    {
        creature = GetComponent<Creature>();
        creature.Acted += OnActed;
        creature.Hurt += OnHurt;
        creature.StunChanged += OnStunChanged;
        creature.Dying += OnDying;
    }

    private void OnDestroy()
    {
        if (creature == null) return;
        creature.Acted -= OnActed;
        creature.Hurt -= OnHurt;
        creature.StunChanged -= OnStunChanged;
        creature.Dying -= OnDying;
    }

    private void Start()
    {
        body = FindPart(transform, "Body", "LegL0");
        if (body == null) body = transform.Find("LegL0") != null ? transform : FindPart(transform, null, "LegL0");   // renamed on import
        if (body == null) { enabled = false; Debug.LogWarning($"[CrabAnimator] {name}: no Body with legs found.", this); return; }
        mouth = FindPart(body, "Mouth", null);

        Quaternion inv = Quaternion.Inverse(transform.rotation);
        bodyRestPos = transform.InverseTransformPoint(body.position);
        bodyRestRot = inv * body.rotation;
        bodyRestScale = body.localScale;
        Renderer look = body.GetComponent<Renderer>();
        halfHeight = look != null ? look.bounds.extents.y : 0.18f;

        // Legs: three per side; L0, R1, L2 step together, then R0, L1, R2 (a crab's tripod walk).
        legs = new Leg[6];
        string[] sides = { "L", "R" };
        for (int s = 0; s < 2; s++)
            for (int i = 0; i < 3; i++)
            {
                string n = $"Leg{sides[s]}{i}";
                var leg = new Leg
                {
                    upper = FindPart(body, n, null),
                    lower = FindPart(body, n + "_Lower", null),
                    foot = FindPart(body, n + "_Foot", null),
                    group = (i + s) % 2,
                };
                if (leg.upper == null || leg.lower == null || leg.foot == null)
                {
                    enabled = false; Debug.LogWarning($"[CrabAnimator] {name}: {n} (with _Lower and _Foot) not found.", this); return;
                }
                Vector3 hip = leg.upper.position, knee = leg.lower.position, foot = leg.foot.position;
                leg.a = Vector3.Distance(hip, knee);
                leg.b = Vector3.Distance(knee, foot);
                Vector3 u = (knee - hip) / leg.a, l = (foot - knee) / leg.b, normal = Vector3.Cross(u, l).normalized;
                leg.offUpper = Quaternion.Inverse(Quaternion.LookRotation(u, normal)) * leg.upper.rotation;
                leg.offLower = Quaternion.Inverse(Quaternion.LookRotation(l, normal)) * leg.lower.rotation;
                leg.hipRel = inv * (hip - body.position);
                leg.footRel = inv * (foot - body.position);
                leg.home = transform.InverseTransformPoint(foot);
                leg.footW = foot;
                legs[s * 3 + i] = leg;
            }

        claws = new Claw[2];
        for (int s = 0; s < 2; s++)
        {
            string n = $"Claw{sides[s]}";
            var c = new Claw { arm = FindPart(body, n, null), pincer = FindPart(body, n + "_Pincer", null), tip = FindPart(body, n + "_Tip", null) };
            if (c.arm == null || c.pincer == null || c.tip == null)
            {
                enabled = false; Debug.LogWarning($"[CrabAnimator] {name}: {n} (with _Pincer and _Tip) not found.", this); return;
            }
            Vector3 dirW = (c.tip.position - c.arm.position).normalized;
            Vector3 dir = inv * dirW;
            c.shoulderRel = inv * (c.arm.position - body.position);
            c.flat = new Vector3(dir.x, 0f, dir.z).normalized;
            c.restPitch = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 side = new Vector3(Mathf.Sign(c.shoulderRel.x), 0f, 0f);
            c.outward = (side - c.flat * Vector3.Dot(side, c.flat)).normalized;
            c.offArm = Quaternion.Inverse(Quaternion.LookRotation(dir, UpAcross(dir))) * (inv * c.arm.rotation);
            c.pincerRest = c.pincer.localRotation;
            Vector3 axis = Vector3.Cross(dirW, transform.up).normalized;
            if ((Quaternion.AngleAxis(10f, axis) * dirW).y > dirW.y) axis = -axis;   // +open = the finger drops
            c.pincerAxis = Quaternion.Inverse(c.pincer.rotation) * axis;
            claws[s] = c;
        }
        lastPosition = transform.position;
        ScheduleIdle();
    }

    // A part by name under root (optionally: the one that has a child called mustHave).
    private static Transform FindPart(Transform root, string partName, string mustHave)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if ((partName == null || t.name == partName) && (mustHave == null || t.Find(mustHave) != null)) return t;
        return null;
    }

    private static Vector3 UpAcross(Vector3 dir) => (Vector3.up - dir * Vector3.Dot(Vector3.up, dir)).normalized;

    private void ScheduleIdle()
    {
        nextPeck = Time.time + UnityEngine.Random.Range(peckEvery.x, peckEvery.y);
        nextClack = Time.time + UnityEngine.Random.Range(clackEvery.x, clackEvery.y);
    }

    // ============ The moves arriving (every PC) ============
    private void OnActed(byte move)
    {
        if (move != (byte)CrabMove.NipLeft && move != (byte)CrabMove.NipRight) return;
        nipClaw = move == (byte)CrabMove.NipLeft ? 0 : 1;
        nipT = 0f; snapped = false; peckT = -1f; clackT = -1f;
        Started((CrabMove)move);
        onNipOpen.Invoke();
    }

    private void OnHurt(Vector3 direction)
    {
        hurtT = 0f;
        Vector3 d = Quaternion.Inverse(transform.rotation) * direction;
        d.y = 0f;
        hurtFrom = d.sqrMagnitude > 0.001f ? d.normalized : -Vector3.forward;
        Started(CrabMove.Hurt);
        onHurt.Invoke();
    }

    private void OnStunChanged(bool stunned)
    {
        if (stunned) { flipSide = UnityEngine.Random.value < 0.5f ? -1f : 1f; Started(CrabMove.Stunned); onStunned.Invoke(); }
        else onStunEnd.Invoke();
    }

    private void OnDying()
    {
        dyingT = 0f;
        Started(CrabMove.Dying);
        onDying.Invoke();
    }

    private void Started(CrabMove move) => MoveStarted?.Invoke(move);

    // ============ Every frame, after the brain has moved it ============
    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || legs == null) return;
        // Far from this PC's camera (lost in the fog): legs rest, it isn't worth the work (Jovan, 21 Dec). Back in
        // range, or reused from the pool somewhere else: the feet start again under the body, not where they were.
        if (!Creature.NearView(transform.position)) { lastPosition = transform.position; resting = true; return; }
        if (resting || (transform.position - lastPosition).sqrMagnitude > 25f)
        {
            resting = false;
            lastPosition = transform.position;
            foreach (Leg leg in legs) { leg.stepping = false; leg.footW = Ground(transform.TransformPoint(leg.home)); }
        }
        Vector3 moved = (transform.position - lastPosition) / dt;
        lastPosition = transform.position;
        velocity = Vector3.Lerp(velocity, moved, 1f - Mathf.Exp(-dt * 10f));
        speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
        stillFor = speed < 0.12f ? stillFor + dt : 0f;

        if (creature.IsAlive && dyingT >= 0f) { dyingT = -1f; curl = 0f; }   // came back (the test dummy, or reused from the pool)
        byte mode = creature.Mode;
        if (mode != lastMode)
        {
            if (lastMode != 255)
            {
                if (mode == (byte)CrabMove.Alert) { alertT = 0f; onNotice.Invoke(); }
                else if (mode == (byte)CrabMove.BackOff) onBackOff.Invoke();
                else if (mode == (byte)CrabMove.Hooked) onHooked.Invoke();
                Started((CrabMove)mode);
            }
            lastMode = mode;
        }
        bool dying = dyingT >= 0f, stunned = creature.IsStunned;
        CrabMove mood = (CrabMove)mode;

        // What this mood looks like: stance (m), nose up (deg), claws (raise, spread out, pincers open; deg), anger.
        float tStance = 0f, tPitch = 0f, tRoll = 0f, tRaise = 0f, tSpread = 0f, tOpen = 0f, tAnger = 0f;
        bool attack = false;
        if (dying || stunned)
        {
            tRaise = -10f + Mathf.Sin(Time.time * 5f) * 15f; tOpen = 10f; attack = dying;
        }
        else switch (mood)
        {
            case CrabMove.Alert:   tStance = rise.x; tPitch = 10f; tRaise = 45f; tSpread = 30f; tOpen = 40f; tAnger = 0.6f; attack = true; break;
            case CrabMove.Chase:   tStance = rise.y; tPitch = 6f; tRaise = 35f; tSpread = 25f; tOpen = 22f + 10f * Mathf.Sin(Time.time * 6f); tAnger = 1f; attack = true; break;
            case CrabMove.BackOff: tStance = rise.z; tPitch = -4f; tRaise = 25f; tSpread = -15f; tOpen = 10f; tAnger = 0.8f; break;
            case CrabMove.Hooked:  tRoll = Mathf.Sin(Time.time * 9f) * 8f; tRaise = 30f; tSpread = 15f; tOpen = 30f; tAnger = 1f; attack = true; break;
        }
        float k = 1f - Mathf.Exp(-dt * (attack ? attackEase : calmEase));
        stance = Mathf.Lerp(stance, tStance, k);
        pitchUp = Mathf.Lerp(pitchUp, tPitch, k);
        roll = Mathf.Lerp(roll, tRoll, k);
        anger = Mathf.Lerp(anger, tAnger, k);

        // On its back (stunned or dying), or back on its feet: a hop and a half-turn round its length.
        float flipGoal = dying || stunned ? 1f : 0f;
        flip = Mathf.MoveTowards(flip, flipGoal, dt / FlipTime);
        float flipEase = Mathf.SmoothStep(0f, 1f, flip);
        float hop = Mathf.Sin(Mathf.PI * flip) * 0.18f * (flip > 0f && flip < 1f ? 1f : 0f);
        if (dying) { dyingT += dt; curl = Mathf.SmoothStep(0f, 1f, dyingT / CurlTime); } else curl = Mathf.MoveTowards(curl, 0f, dt);

        // ---- Claws: the mood, plus whatever one-off move is playing ----
        for (int i = 0; i < 2; i++)
        {
            float r = tRaise, s = tSpread, o = tOpen;
            if (mood == CrabMove.Hooked && !dying && !stunned)
            {
                r += Mathf.Sin(Time.time * 7f + i * 2f) * 20f; s += Mathf.Sin(Time.time * 5f + i) * 20f; o += Mathf.Sin(Time.time * 11f + i) * 20f;
            }
            claws[i].raise = Mathf.Lerp(claws[i].raise, r, k);
            claws[i].spread = Mathf.Lerp(claws[i].spread, s, k);
            claws[i].open = Mathf.Lerp(claws[i].open, o, k);
        }
        float lean = 0f, bodyDip = 0f;
        if (alertT >= 0f)
        {
            alertT += dt;
            hop += Mathf.Sin(Mathf.PI * Mathf.Clamp01(alertT / 0.25f)) * 0.06f;   // a startled little jump
            if (alertT > 0.25f) alertT = -1f;
        }
        Vector3 shove = Vector3.zero;
        if (hurtT >= 0f)
        {
            hurtT += dt;
            float e = Mathf.Exp(-hurtT * 8f);
            shove = hurtFrom * 0.08f * e;
            for (int i = 0; i < 2; i++) claws[i].raise = Mathf.Max(claws[i].raise, tRaise + 25f * e);   // flinch up
            if (hurtT > HurtTime) hurtT = -1f;
        }
        float hurtTilt = hurtT >= 0f ? -Vector3.Dot(hurtFrom, Vector3.right) * 18f * Mathf.Exp(-hurtT * 8f) : 0f;
        float pitchNow = pitchUp;
        PlayNip(dt, ref lean, ref bodyDip, ref pitchNow);
        PlayPeck(dt, mood, dying || stunned, ref bodyDip);
        PlayClack(dt, mood, dying || stunned);
        Current = nipT >= 0f ? (nipClaw == 0 ? CrabMove.NipLeft : CrabMove.NipRight) : hurtT >= 0f ? CrabMove.Hurt
            : dying ? CrabMove.Dying : stunned ? CrabMove.Stunned : peckT >= 0f ? CrabMove.Peck : clackT >= 0f ? CrabMove.Clack : mood;

        // ---- Body ----
        int inAir = 0;
        foreach (Leg leg in legs) if (leg.stepping) inAir++;
        float bob = -0.012f * inAir / 3f;
        Vector3 pos = bodyRestPos + Vector3.up * (stance + bob + bodyDip) + Vector3.forward * lean + shove;
        pos.y = Mathf.Lerp(pos.y, halfHeight + 0.01f, flipEase) + hop;
        Quaternion delta = Quaternion.AngleAxis(flipSide * 180f * flipEase, Vector3.forward)
                         * Quaternion.AngleAxis(roll + hurtTilt, Vector3.forward)
                         * Quaternion.AngleAxis(-pitchNow, Vector3.right);
        float shrink = bodyRestScale.x > 0f ? body.localScale.x / bodyRestScale.x : 1f;   // Creature shrinks it as it dies
        body.position = transform.TransformPoint(pos);
        body.rotation = transform.rotation * delta * bodyRestRot;

        // ---- Claws ----
        foreach (Claw c in claws)
        {
            float spread = c.spread * Mathf.Deg2Rad;
            Vector3 flat = (c.flat * Mathf.Cos(spread) + c.outward * Mathf.Sin(spread)).normalized;
            float pitch = Mathf.Clamp(c.restPitch + c.raise, -60f, 80f) * Mathf.Deg2Rad;
            Vector3 dir = flat * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
            c.arm.position = transform.TransformPoint(pos + delta * (c.shoulderRel * shrink));
            c.arm.rotation = transform.rotation * delta * Quaternion.LookRotation(dir, UpAcross(dir)) * c.offArm;
            c.pincer.localRotation = c.pincerRest * Quaternion.AngleAxis(c.open, c.pincerAxis);
        }

        // ---- Legs: feet step on the sand, or wave in the air when it's on its back ----
        Step(dt, flipEase > 0.5f);
        Vector3 upW = transform.rotation * (delta * Vector3.up);
        for (int i = 0; i < legs.Length; i++)
        {
            Leg leg = legs[i];
            Vector3 hip = transform.TransformPoint(pos + delta * (leg.hipRel * shrink));
            Vector3 foot = leg.footW;
            if (flipEase > 0f)
            {
                float w = 1f - curl;
                Vector3 air = leg.footRel + new Vector3(0f, Mathf.Sin(Time.time * 14f + i * 1.3f) * 0.05f, Mathf.Cos(Time.time * 11f + i) * 0.04f) * w;
                Vector3 belly = leg.hipRel * 0.6f + Vector3.down * halfHeight * 0.9f;
                air = Vector3.Lerp(air, belly, curl * 0.8f);
                foot = Vector3.Lerp(foot, transform.TransformPoint(pos + delta * (air * shrink)), flipEase);
            }
            Vector3 outward = transform.rotation * (delta * new Vector3(leg.hipRel.x, 0f, leg.hipRel.z).normalized);
            Reach(leg, hip, foot, (upW + outward * 0.25f).normalized, shrink);
        }
    }

    // Feet: each stays planted where it landed; when the body has moved on so a foot is too far from where it
    // belongs, its whole group of three steps together (never both groups at once), aiming a little ahead.
    private void Step(float dt, bool onBack)
    {
        float duration = Mathf.Lerp(stepSeconds.x, stepSeconds.y, anger) / (1f + speed * 0.15f);
        float lift = Mathf.Lerp(stepLift.x, stepLift.y, anger);
        Vector3 up = transform.up;
        Vector3 lead = velocity * duration * 0.6f;
        bool[] busy = new bool[2];
        foreach (Leg leg in legs) if (leg.stepping) busy[leg.group] = true;

        if (onBack)
        {
            foreach (Leg leg in legs) { leg.stepping = false; leg.footW = Ground(transform.TransformPoint(leg.home)); }
            return;
        }
        if (!busy[0] && !busy[1])
        {
            // Settle small strays once it's stood still a moment, so it doesn't stand with a foot left behind.
            float need = speed > 0.08f || stillFor < 0.3f ? stepAfter : 0.025f;
            int group = -1;
            float worst = need;
            foreach (Leg leg in legs)
            {
                float stray = Flat(leg.footW - transform.TransformPoint(leg.home)).magnitude;
                if (stray > worst) { worst = stray; group = leg.group; }
            }
            if (group >= 0)
                foreach (Leg leg in legs)
                    if (leg.group == group) { leg.stepping = true; leg.t = 0f; leg.fromW = leg.footW; }
        }
        foreach (Leg leg in legs)
        {
            Vector3 home = transform.TransformPoint(leg.home);
            if (Flat(leg.footW - home).magnitude > stepAfter * 4f) { leg.footW = home; leg.stepping = false; continue; }   // a jump (the net)
            if (!leg.stepping) continue;
            leg.t += dt / duration;
            Vector3 target = Ground(home + lead);
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(leg.t));
            leg.footW = Vector3.Lerp(leg.fromW, target, u) + up * (lift * Mathf.Sin(Mathf.PI * Mathf.Clamp01(leg.t)));
            if (leg.t >= 1f)
            {
                leg.footW = target;
                leg.stepping = false;
                LastFoot = leg.foot;
                onStep.Invoke();
                Stepped?.Invoke(leg.foot);
            }
        }
    }

    private Vector3 Flat(Vector3 v) => v - transform.up * Vector3.Dot(v, transform.up);

    // Onto the sand the crab stands on (its own ground level).
    private Vector3 Ground(Vector3 p) => p - transform.up * Vector3.Dot(p - transform.position, transform.up);

    // Two-bone reach: the knee bends up (and a little out) so the foot lands where it's meant to.
    private static void Reach(Leg leg, Vector3 hip, Vector3 foot, Vector3 upHint, float shrink)
    {
        float a = leg.a * shrink, b = leg.b * shrink;
        Vector3 toFoot = foot - hip;
        float d = Mathf.Clamp(toFoot.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
        Vector3 along = toFoot.sqrMagnitude > 1e-8f ? toFoot.normalized : -upHint;
        foot = hip + along * d;
        float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        Vector3 bendUp = upHint - along * Vector3.Dot(upHint, along);
        bendUp = bendUp.sqrMagnitude > 1e-6f ? bendUp.normalized : Vector3.up;
        Vector3 knee = hip + a * (along * cos + bendUp * Mathf.Sqrt(1f - cos * cos));
        Vector3 u = (knee - hip) / a, l = (foot - knee) / b;
        Vector3 normal = Vector3.Cross(u, l);
        if (normal.sqrMagnitude < 1e-8f) return;
        normal.Normalize();
        leg.upper.SetPositionAndRotation(hip, Quaternion.LookRotation(u, normal) * leg.offUpper);
        leg.lower.SetPositionAndRotation(knee, Quaternion.LookRotation(l, normal) * leg.offLower);
    }

    // Nip: rear back, that claw high and wide open → lunge, the pincer slams shut (the snap) → settle back.
    private void PlayNip(float dt, ref float lean, ref float bodyDip, ref float pitchUp)
    {
        if (nipT < 0f) return;
        nipT += dt;
        float w = nipWindup, t = nipT;
        Claw c = claws[nipClaw], other = claws[1 - nipClaw];
        if (t < w)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / w);
            lean -= 0.08f * u;
            pitchUp += 12f * u;
            c.raise = Mathf.Lerp(c.raise, 70f, u); c.spread = Mathf.Lerp(c.spread, 25f, u); c.open = Mathf.Lerp(c.open, nipOpen, u);
            other.raise = Mathf.Max(other.raise, 20f * u);
        }
        else if (t < w + SnapTime)
        {
            float u = (t - w) / SnapTime, e = 1f - (1f - u) * (1f - u);
            lean += Mathf.Lerp(-0.08f, lunge, e);
            pitchUp += Mathf.Lerp(12f, -8f, e);
            bodyDip -= 0.03f * e;
            c.raise = Mathf.Lerp(70f, -10f, e); c.spread = Mathf.Lerp(25f, -15f, e); c.open = Mathf.Lerp(nipOpen, -14f, e * e);
        }
        else
        {
            if (!snapped) { snapped = true; onNipSnap.Invoke(); }
            float u = Mathf.Clamp01((t - w - SnapTime) / NipRecover), back = 1f - Mathf.SmoothStep(0f, 1f, u);
            lean += lunge * back + Mathf.Sin(u * 28f) * 0.02f * (1f - u);   // a shake as it grips
            pitchUp -= 8f * back;
            bodyDip -= 0.03f * back;
            c.open = Mathf.Lerp(-14f, c.open, u);
            if (u >= 1f) nipT = -1f;
        }
    }

    // Idle: one claw dips to the sand, pinches, lifts the bit to its mouth, and goes back.
    private void PlayPeck(float dt, CrabMove mood, bool down, ref float bodyDip)
    {
        if (peckT < 0f)
        {
            if (mood != CrabMove.Wander || down || nipT >= 0f || stillFor < 0.6f || Time.time < nextPeck) return;
            peckT = 0f; pecked = false; peckClaw = UnityEngine.Random.value < 0.5f ? 0 : 1;
            Started(CrabMove.Peck);
        }
        if (mood != CrabMove.Wander || down) { peckT = -1f; ScheduleIdle(); return; }
        peckT += dt;
        Claw c = claws[peckClaw];
        float t = peckT;
        float raise, spread, open;
        if (t < 0.35f) { float u = Mathf.SmoothStep(0f, 1f, t / 0.35f); raise = -35f * u; spread = -15f * u; open = 30f * u; bodyDip -= 0.02f * u; }
        else if (t < 0.45f) { float u = (t - 0.35f) / 0.1f; raise = -35f; spread = -15f; open = Mathf.Lerp(30f, -12f, u); bodyDip -= 0.02f; }
        else if (t < 0.8f)
        {
            if (!pecked) { pecked = true; onPeck.Invoke(); }
            float u = Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.35f);
            raise = Mathf.Lerp(-35f, 15f, u); spread = Mathf.Lerp(-15f, -35f, u); open = -12f; bodyDip -= 0.02f * (1f - u);
        }
        else
        {
            float u = Mathf.SmoothStep(0f, 1f, (t - 0.8f) / (PeckTime - 0.8f));
            raise = Mathf.Lerp(15f, 0f, u); spread = Mathf.Lerp(-35f, 0f, u); open = Mathf.Lerp(-12f, 0f, u);
        }
        c.raise = raise; c.spread = spread; c.open = open;
        if (peckT >= PeckTime) { peckT = -1f; ScheduleIdle(); }
    }

    // Chasing: every so often both pincers open wide and clack shut twice.
    private void PlayClack(float dt, CrabMove mood, bool down)
    {
        if (clackT < 0f)
        {
            if (mood != CrabMove.Chase || down || nipT >= 0f || Time.time < nextClack) return;
            clackT = 0f; clacks = 0;
            Started(CrabMove.Clack);
        }
        clackT += dt;
        float t = clackT, open;
        if (t < 0.08f) open = Mathf.Lerp(20f, 45f, t / 0.08f);
        else if (t < 0.12f) { open = -12f; if (clacks == 0) { clacks = 1; onClack.Invoke(); } }
        else if (t < 0.2f) open = 40f;
        else if (t < 0.24f) { open = -12f; if (clacks == 1) { clacks = 2; onClack.Invoke(); } }
        else open = Mathf.Lerp(-12f, 22f, (t - 0.24f) / (ClackTime - 0.24f));
        foreach (Claw c in claws) c.open = open;
        if (clackT >= ClackTime) { clackT = -1f; ScheduleIdle(); }
    }
}
