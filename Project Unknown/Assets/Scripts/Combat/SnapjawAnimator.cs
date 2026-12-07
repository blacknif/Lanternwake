// Lanternwake - SnapjawAnimator
// Old Snapjaw's looks on every PC, on top of what SnapjawBoss already moves (his body, shell and claw arms, timed to
// the fight): eight legs that really step (four down, four up; feet planted on the sand while he moves over them,
// tucked in as he sinks), pincers that open and snap, and his face: eye stalks that follow the nearest player, blink,
// squint, pop up as he rises and go dizzy when his shell is open; a lower lip that roars, huffs and gasps.
//   Fighting   grumpy heavy-lidded glare, the odd grumbling chew     Waking    eyes pop up, legs scrabble, then a ROAR
//   Snap       glare narrows, big pincer wide → slams shut           Charge    head down and huffing → yelling as he runs
//   Slam       mouth wide, eyes wide as he rises → shut on landing   Call      mouth open, eyes up, pincers clacking
//   Burrow     eyes squeezed shut as he digs → mouth wide bursting   Open      dizzy circling eyes, slack jaw, legs limp
//   Hit        a gasp (mouth and eyes pop)                           Round won "ow": eyes squeezed, mouth wide
// Each moment has a hook (UnityEvents) so effects and sounds can be dropped in without code. Drives the model made by
// ArtSource/Tools/build_snapjaw.py; everything is worked out in his own space, so the parts' import axes don't matter.
// Put it on OldSnapjaw next to SnapjawBoss.
using System;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

[RequireComponent(typeof(SnapjawBoss))]
public class SnapjawAnimator : MonoBehaviour
{
    [Header("Walking")]
    [Tooltip("Seconds one step takes: walking, charging (in between by speed).")]
    [SerializeField] private Vector2 stepSeconds = new Vector2(0.5f, 0.17f);
    [Tooltip("How high a foot lifts (m).")]
    [SerializeField] private float stepLift = 0.35f;
    [Tooltip("A foot steps when it's this far from where it belongs (m).")]
    [SerializeField] private float stepAfter = 0.5f;
    [Tooltip("How much he rises and falls as he breathes (m).")]
    [SerializeField] private float breathe = 0.03f;

    [Header("Face")]
    [Tooltip("His eyes follow the nearest player within this range (m).")]
    [SerializeField] private float lookRange = 30f;
    [Tooltip("How far the eye stalks turn to look (degrees).")]
    [SerializeField] private float eyeTurn = 40f;
    [Tooltip("Seconds between blinks (fewest, most).")]
    [SerializeField] private Vector2 blinkEvery = new Vector2(2.5f, 6f);
    [Tooltip("Seconds between grumbling chews while he's just walking (fewest, most).")]
    [SerializeField] private Vector2 grumbleEvery = new Vector2(4f, 8f);
    [Tooltip("How far the lower lip opens, fully open (degrees).")]
    [SerializeField] private float jawOpen = 32f;

    [Header("Pincers (degrees)")]
    [Tooltip("Wide open (a snap's wind-up).")]
    [SerializeField] private float pincerWide = 32f;
    [Tooltip("Slammed shut (the model's fingers start a little apart).")]
    [SerializeField] private float pincerShut = -18f;

    [Header("Effects & sound hooks (every PC)")]
    [Tooltip("A group of four feet lands (LastFoot says one of them): heavy thump, sand puff, a little shake.")]
    public UnityEvent onStep = new UnityEvent();
    [Tooltip("He starts rising out of the sand.")]
    public UnityEvent onWake = new UnityEvent();
    [Tooltip("Fully up: the big roar.")]
    public UnityEvent onRoar = new UnityEvent();
    public UnityEvent onSnapOpen = new UnityEvent();
    [Tooltip("The big pincer slams shut.")]
    public UnityEvent onSnap = new UnityEvent();
    [Tooltip("Scraping the sand before a charge.")]
    public UnityEvent onChargeScrape = new UnityEvent();
    public UnityEvent onChargeRun = new UnityEvent();
    public UnityEvent onChargeStop = new UnityEvent();
    public UnityEvent onSlamRise = new UnityEvent();
    public UnityEvent onSlamLand = new UnityEvent();
    public UnityEvent onCallCrabs = new UnityEvent();
    [Tooltip("Each pincer clack while he calls crabs.")]
    public UnityEvent onClack = new UnityEvent();
    public UnityEvent onBurrow = new UnityEvent();
    public UnityEvent onBurstOut = new UnityEvent();
    public UnityEvent onShellOpen = new UnityEvent();
    public UnityEvent onShellClose = new UnityEvent();
    [Tooltip("A hit that counts (shell open): the gasp.")]
    public UnityEvent onHurt = new UnityEvent();
    [Tooltip("A harpoon pins his big claw.")]
    public UnityEvent onPinned = new UnityEvent();
    public UnityEvent onRoundWon = new UnityEvent();
    [Tooltip("Everyone's gone or down: he digs back in.")]
    public UnityEvent onDigBackIn = new UnityEvent();
    public UnityEvent onBeaten = new UnityEvent();
    [Tooltip("An idle grumbling chew.")]
    public UnityEvent onGrumble = new UnityEvent();

    /// <summary>Every PC: a group of feet landed.</summary>
    public event Action<Transform> Stepped;
    /// <summary>One of the feet that landed last (for step effects).</summary>
    public Transform LastFoot { get; private set; }
    /// <summary>Where to put mouth effects (roar puffs, bubbles).</summary>
    public Transform Mouth => mouth != null ? mouth : transform;

    private class Leg
    {
        public Transform upper, lower, foot;
        public int group;
        public float a, b;
        public Vector3 hipRel, tuckRel;       // from the body's middle, in the body's own (his) axes
        public Vector3 home;                  // where the foot belongs, in his own space
        public Quaternion offUpper, offLower;
        public Vector3 footW, fromW;
        public bool stepping;
        public float t;
    }

    private class Pincer
    {
        public Transform arm, finger, tip;
        public Quaternion rest;
        public Vector3 axis;   // opens the finger downward, in the finger's own space
        public float open;
    }

    private class Eye
    {
        public Transform stalk, ball;
        public Quaternion stalkRest, ballRest, stalkIn, ballIn;
        public Vector3 stalkScale, ballScale;
        public int ballUp;     // which of the ball's own axes points up (it squashes along that to blink)
        public float side;     // -1 his left, +1 his right
        public float yaw, pitch;
    }

    private SnapjawBoss boss;
    private Transform body, mouth, jaw;
    private Quaternion bodyFix, jawRest, jawIn;
    private Leg[] legs;
    private Pincer[] pincers;   // 0 = big, 1 = small
    private Eye[] eyes;
    private float halfHeight;
    private readonly RaycastHit[] hits = new RaycastHit[8];
    private int groundMask;

    private Vector3 lastPosition, velocity;
    private float speed;
    private SnapjawBoss.State lastState;
    private bool lastPinned, started;
    private float jawNow, squintNow = 0.75f, perkNow, droopNow, dizzyNow, splayNow;
    private float roarT = -1f, gaspT = -1f, roundT = -1f, burstT = -1f, chompT = -1f, grumbleT = -1f, blinkT = -1f;
    private float nextBlink, nextGrumble, nextLookScan, clackPhase;
    private Transform lookAt;

    private const float RoarTime = 1.2f, GaspTime = 0.45f, BlinkTime = 0.14f, GrumbleTime = 0.7f, ChompTime = 0.3f;

    private void Awake()
    {
        boss = GetComponent<SnapjawBoss>();
        boss.Flashed += OnFlashed;
        boss.PhaseBegan += OnPhaseBegan;
        groundMask = ~LayerMask.GetMask("Player");
    }

    private void OnDestroy()
    {
        if (boss == null) return;
        boss.Flashed -= OnFlashed;
        boss.PhaseBegan -= OnPhaseBegan;
    }

    private void Start()
    {
        body = boss.BodyPart;
        if (body == null || FindPart(body, "LegL0") == null)
        {
            enabled = false;
            Debug.LogWarning($"[SnapjawAnimator] {name}: no Body with LegL0 found (is the Snapjaw model under him?).", this);
            return;
        }
        // His own axes, carried by the body: the body may have any rotation from the model file.
        bodyFix = Quaternion.Inverse(body.rotation) * transform.rotation;
        Quaternion inv = Quaternion.Inverse(transform.rotation);
        mouth = FindPart(body, "Mouth");
        Renderer look = body.GetComponent<Renderer>();
        halfHeight = look != null ? look.bounds.extents.y : 0.75f;

        legs = new Leg[8];
        string[] sides = { "L", "R" };
        for (int s = 0; s < 2; s++)
            for (int i = 0; i < 4; i++)
            {
                string n = $"Leg{sides[s]}{i}";
                var leg = new Leg { upper = FindPart(body, n), lower = FindPart(body, n + "_Lower"), foot = FindPart(body, n + "_Foot"), group = (i + s) % 2 };
                if (leg.upper == null || leg.lower == null || leg.foot == null)
                {
                    enabled = false; Debug.LogWarning($"[SnapjawAnimator] {name}: {n} (with _Lower and _Foot) not found.", this); return;
                }
                Vector3 hip = leg.upper.position, knee = leg.lower.position, foot = leg.foot.position;
                leg.a = Vector3.Distance(hip, knee);
                leg.b = Vector3.Distance(knee, foot);
                Vector3 u = (knee - hip) / leg.a, l = (foot - knee) / leg.b, normal = Vector3.Cross(u, l).normalized;
                leg.offUpper = Quaternion.Inverse(Quaternion.LookRotation(u, normal)) * leg.upper.rotation;
                leg.offLower = Quaternion.Inverse(Quaternion.LookRotation(l, normal)) * leg.lower.rotation;
                leg.hipRel = inv * (hip - body.position);
                // Tucked: folded in under the body's edge, so the legs go down into the sand with him.
                leg.tuckRel = new Vector3(leg.hipRel.x * 0.85f, -halfHeight * 0.7f, leg.hipRel.z * 0.9f);
                leg.home = transform.InverseTransformPoint(foot);
                leg.footW = foot;
                legs[s * 4 + i] = leg;
            }

        pincers = new Pincer[2];
        string[] clawNames = { "ClawBig", "ClawSmall" };
        for (int c = 0; c < 2; c++)
        {
            var p = new Pincer { arm = FindPart(body, clawNames[c]), finger = FindPart(body, clawNames[c] + "_Pincer"), tip = FindPart(body, clawNames[c] + "_Tip") };
            if (p.arm == null || p.finger == null || p.tip == null)
            {
                enabled = false; Debug.LogWarning($"[SnapjawAnimator] {name}: {clawNames[c]} (with _Pincer and _Tip) not found.", this); return;
            }
            Vector3 dirW = (p.tip.position - p.arm.position).normalized;
            Vector3 axis = Vector3.Cross(dirW, transform.up).normalized;
            if ((Quaternion.AngleAxis(10f, axis) * dirW).y > dirW.y) axis = -axis;   // +open = the finger drops
            p.axis = Quaternion.Inverse(p.finger.rotation) * axis;
            p.rest = p.finger.localRotation;
            pincers[c] = p;
        }

        eyes = new Eye[2];
        for (int s = 0; s < 2; s++)
        {
            Transform stalk = FindPart(body, $"Eye{sides[s]}"), ball = FindPart(body, $"Eye{sides[s]}_Ball");
            if (stalk == null || ball == null) { eyes = null; Debug.LogWarning($"[SnapjawAnimator] {name}: Eye{sides[s]} (with _Ball) not found: no eye moves.", this); break; }
            var e = new Eye
            {
                stalk = stalk, ball = ball, stalkRest = stalk.localRotation, ballRest = ball.localRotation,
                stalkIn = InBody(stalk), ballIn = InBody(ball), stalkScale = stalk.localScale, ballScale = ball.localScale,
                side = Mathf.Sign((inv * (stalk.position - body.position)).x),
            };
            Vector3 upLocal = Quaternion.Inverse(ball.rotation) * transform.up;
            e.ballUp = Mathf.Abs(upLocal.x) > Mathf.Abs(upLocal.y) ? (Mathf.Abs(upLocal.x) > Mathf.Abs(upLocal.z) ? 0 : 2) : (Mathf.Abs(upLocal.y) > Mathf.Abs(upLocal.z) ? 1 : 2);
            eyes[s] = e;
        }

        jaw = FindPart(body, "Jaw");
        if (jaw != null) { jawRest = jaw.localRotation; jawIn = InBody(jaw); }

        lastPosition = transform.position;
        lastState = boss.Now;
        nextBlink = Time.time + Random.Range(blinkEvery.x, blinkEvery.y);
        nextGrumble = Time.time + Random.Range(grumbleEvery.x, grumbleEvery.y);
        started = true;
    }

    private static Transform FindPart(Transform root, string partName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == partName) return t;
        return null;
    }

    // A part's parent, against the body's own (his) axes at rest.
    private Quaternion InBody(Transform part) => Quaternion.Inverse(body.rotation * bodyFix) * part.parent.rotation;

    // A part's local rotation: its rest pose turned by `turn` in his axes (x right, y up, z forward).
    private static Quaternion Turned(Quaternion parentIn, Quaternion rest, Quaternion turn) =>
        Quaternion.Inverse(parentIn) * turn * parentIn * rest;

    // ============ Moments arriving from SnapjawBoss (every PC) ============
    private void OnFlashed()
    {
        gaspT = 0f;
        onHurt.Invoke();
    }

    private void OnPhaseBegan(SnapjawBoss.Attack a, int p)
    {
        switch (a)
        {
            case SnapjawBoss.Attack.Snap:
                if (p == 0) onSnapOpen.Invoke();
                else if (p == 1) { chompT = 0f; onSnap.Invoke(); }
                break;
            case SnapjawBoss.Attack.Charge:
                if (p == 0) onChargeScrape.Invoke(); else if (p == 1) onChargeRun.Invoke(); else onChargeStop.Invoke();
                break;
            case SnapjawBoss.Attack.Slam:
                if (p == 0) onSlamRise.Invoke(); else if (p == 1) onSlamLand.Invoke();
                break;
            case SnapjawBoss.Attack.CallCrabs:
                if (p == 0) onCallCrabs.Invoke();
                break;
            case SnapjawBoss.Attack.Burrow:
                if (p == 0) onBurrow.Invoke(); else if (p == 3) { burstT = 0f; onBurstOut.Invoke(); }
                break;
        }
    }

    private void Watch()
    {
        SnapjawBoss.State s = boss.Now;
        if (s != lastState)
        {
            if (s == SnapjawBoss.State.Waking) onWake.Invoke();
            if (lastState == SnapjawBoss.State.Waking && s != SnapjawBoss.State.Resetting) { roarT = 0f; onRoar.Invoke(); }
            if (s == SnapjawBoss.State.Open) onShellOpen.Invoke();
            if (lastState == SnapjawBoss.State.Open) onShellClose.Invoke();
            if (s == SnapjawBoss.State.RoundBreak) { roundT = 0f; onRoundWon.Invoke(); }
            if (s == SnapjawBoss.State.Resetting) onDigBackIn.Invoke();
            if (s == SnapjawBoss.State.Beaten) onBeaten.Invoke();
            lastState = s;
        }
        bool pinned = boss.BigClawPinned;
        if (pinned && !lastPinned) onPinned.Invoke();
        lastPinned = pinned;
    }

    // ============ Every frame, after SnapjawBoss has placed his body, shell and claws ============
    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (!started || dt <= 0f) return;
        Watch();
        Vector3 moved = (transform.position - lastPosition) / dt;
        lastPosition = transform.position;
        if (boss.Hidden)
        {
            // Out of sight: keep the feet where they belong, so he reappears standing properly.
            foreach (Leg leg in legs) { leg.footW = Ground(transform.TransformPoint(leg.home)); leg.stepping = false; }
            velocity = Vector3.zero;
            return;
        }
        velocity = Vector3.Lerp(velocity, moved, 1f - Mathf.Exp(-dt * 8f));
        speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;

        SnapjawBoss.State state = boss.Now;
        SnapjawBoss.Attack attack = boss.Doing;
        int phase = boss.Phase;
        float age = boss.PhaseAge, t = Time.time;
        TickTimers(dt);

        // ---- What his face and pincers show right now ----
        // jaw 0..1 open; squint = eyeball height (1 = normal, below = narrowed, above = wide); perk = stalks tipped
        // forward (+) or thrown back (-); droop = stalks flopping outward; look = how much the eyes follow you.
        float tJaw = 0f, tSquint = 0.75f, tPerk = 0f, tDroop = 0f, tDizzy = 0f, tSplay = 0f, look = 1f;
        float tBig = 8f + Mathf.Sin(t * 1.3f) * 3f, tSmall = 8f + Mathf.Sin(t * 1.1f + 1f) * 3f, pinRate = 14f;
        bool squeezed = false;
        Transform glare = null;
        switch (state)
        {
            case SnapjawBoss.State.Waking:
                tSquint = 0.35f; tJaw = 0.12f + 0.1f * Mathf.Sin(t * 23f); look = 0f;
                tBig = tSmall = 15f + 12f * Mathf.Sin(t * 9f);
                break;
            case SnapjawBoss.State.Open:
                tDizzy = 1f; tSquint = 0.55f; tJaw = 0.45f + 0.08f * Mathf.Sin(t * 2.3f); tDroop = 30f; tSplay = 1f; look = 0f;
                tBig = 22f; tSmall = 22f;
                break;
            case SnapjawBoss.State.RoundBreak:
                tJaw = 0.85f; tSquint = 0.15f; tPerk = -30f; tDroop = 15f; tBig = tSmall = 30f; look = 0f; squeezed = true;
                break;
            case SnapjawBoss.State.Resetting:
                tSquint = 0.5f;
                break;
            case SnapjawBoss.State.Attacking:
                Attacking(attack, phase, age, t, ref tJaw, ref tSquint, ref tPerk, ref tDizzy, ref look, ref tBig, ref tSmall, ref pinRate, ref squeezed);
                break;
            default:   // Fighting: walking about, glaring; now and then a grumbling chew
                if (grumbleT >= 0f) tJaw = 0.22f * Mathf.Abs(Mathf.Sin(grumbleT * 11f));
                break;
        }
        // Overlays: the roar once he's up, a gasp when hit, a chomp with the snap, the burst out of the sand.
        if (roarT >= 0f)
        {
            float u = roarT / RoarTime, e = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.6f)) * (u < 0.62f ? 1f : 1f - (u - 0.62f) / 0.38f);
            tJaw = Mathf.Max(tJaw, Mathf.Clamp01(u * 5f) * (1f - Mathf.SmoothStep(0.7f, 1f, u)) + 0.05f * Mathf.Sin(t * 40f));
            tSquint = Mathf.Lerp(tSquint, 1.25f, Mathf.Clamp01(u * 5f)); tPerk = Mathf.Min(tPerk, -18f * Mathf.Clamp01(e + 0.2f));
            tBig = tSmall = pincerWide; look = 0.3f;
        }
        if (burstT >= 0f) { float e = 1f - burstT / 0.9f; tJaw = Mathf.Max(tJaw, 0.9f * e); tSquint = Mathf.Max(tSquint, Mathf.Lerp(0.75f, 1.25f, e)); }
        if (chompT >= 0f) tJaw = Mathf.Max(tJaw, 0.35f * Mathf.Sin(Mathf.PI * chompT / ChompTime));
        if (gaspT >= 0f)
        {
            float e = Mathf.Exp(-gaspT * 7f);
            tJaw = Mathf.Max(tJaw, 0.9f * e); tSquint = Mathf.Max(tSquint, 1.3f * e); tPerk -= 15f * e;
        }
        if (boss.BigClawPinned)
        {
            tBig = 28f + Mathf.Sin(t * 25f) * 6f;                     // hanging limp, tugging
            if (state != SnapjawBoss.State.Open) { glare = pincers[0].tip; tSquint = Mathf.Min(tSquint, 0.5f); }
        }

        float k = 1f - Mathf.Exp(-dt * 12f);
        jawNow = Mathf.Lerp(jawNow, Mathf.Clamp01(tJaw), 1f - Mathf.Exp(-dt * 18f));
        squintNow = Mathf.Lerp(squintNow, tSquint, k);
        perkNow = Mathf.Lerp(perkNow, tPerk, k);
        droopNow = Mathf.Lerp(droopNow, tDroop, 1f - Mathf.Exp(-dt * 4f));
        dizzyNow = Mathf.Lerp(dizzyNow, tDizzy, 1f - Mathf.Exp(-dt * 4f));
        splayNow = Mathf.Lerp(splayNow, tSplay, 1f - Mathf.Exp(-dt * 4f));
        pincers[0].open = Mathf.Lerp(pincers[0].open, tBig, 1f - Mathf.Exp(-dt * pinRate));
        pincers[1].open = Mathf.Lerp(pincers[1].open, tSmall, 1f - Mathf.Exp(-dt * Mathf.Min(pinRate, 30f)));

        // A blink (not while his eyes are already squeezed shut or popping).
        if (blinkT < 0f && t >= nextBlink && !squeezed && gaspT < 0f) blinkT = 0f;
        float lid = blinkT >= 0f ? 1f - 0.92f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(blinkT / BlinkTime)) : 1f;

        // ---- Body: breathing (SnapjawBoss sets it fresh each frame, so this never adds up) ----
        float calm = state == SnapjawBoss.State.Fighting || state == SnapjawBoss.State.Open ? 1f : 0.3f;
        body.position += transform.up * (Mathf.Sin(t * 1.6f) * breathe * calm);
        Quaternion B = body.rotation * bodyFix;

        // ---- Pincers ----
        foreach (Pincer p in pincers) p.finger.localRotation = p.rest * Quaternion.AngleAxis(p.open, p.axis);

        // ---- Face ----
        if (jaw != null) jaw.localRotation = Turned(jawIn, jawRest, Quaternion.Euler(jawNow * jawOpen, 0f, 0f));
        if (eyes != null) Face(dt, B, look, lid, glare);

        // ---- Legs ----
        float sinkT = Mathf.Clamp01(boss.Sunk / 1.2f);
        bool scrabble = state == SnapjawBoss.State.Waking || (attack == SnapjawBoss.Attack.Burrow && phase == 0);
        Step(dt, sinkT > 0.5f);
        Vector3 upW = B * Vector3.up;
        for (int i = 0; i < legs.Length; i++)
        {
            Leg leg = legs[i];
            Vector3 hip = body.position + B * leg.hipRel;
            Vector3 foot = leg.footW;
            if (scrabble)   // digging at the sand
                foot += upW * Mathf.Max(0f, Mathf.Sin(t * 11f + i * 1.9f)) * 0.3f + B * new Vector3(0f, 0f, Mathf.Cos(t * 11f + i * 1.9f) * 0.25f);
            if (splayNow > 0.01f)   // limp, and now and then a twitch
                foot += upW * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 3f + i * 2.3f)), 12f) * 0.3f * splayNow;
            foot = Vector3.Lerp(foot, body.position + B * leg.tuckRel, sinkT);
            Vector3 outward = B * new Vector3(leg.hipRel.x, 0f, leg.hipRel.z).normalized;
            Reach(leg, hip, foot, (upW + outward * (0.4f + 0.8f * splayNow)).normalized);
        }
    }

    // The attack poses: what each phase does to his face and pincers.
    private void Attacking(SnapjawBoss.Attack a, int p, float age, float t, ref float jawT, ref float squint, ref float perk,
                           ref float dizzy, ref float look, ref float big, ref float small, ref float rate, ref bool squeezed)
    {
        switch (a)
        {
            case SnapjawBoss.Attack.Snap:
                if (p == 0) { squint = 0.5f; big = pincerWide * 1.3f; small = 12f; }
                else if (p == 1) { squint = 1f; big = pincerShut; rate = 60f; }
                else { big = Mathf.Lerp(pincerShut, 8f, age / 0.6f); }
                break;
            case SnapjawBoss.Attack.Charge:
                if (p == 0) { look = 0.3f; perk = 25f; squint = 0.55f; jawT = 0.25f + 0.3f * Mathf.Abs(Mathf.Sin(t * 14f)); big = small = 30f; }
                else if (p == 1) { look = 0f; perk = -20f; squint = 0.6f; jawT = 0.6f; big = small = 20f; }
                else { dizzy = 0.6f; jawT = 0.3f; squint = 0.8f; look = 0.4f; }
                break;
            case SnapjawBoss.Attack.Slam:
                if (p == 0) { jawT = 0.7f; squint = 1.2f; perk = -20f; big = small = pincerWide; look = 0.5f; }
                else if (p == 1) { jawT = 0f; squint = 0.35f; big = small = pincerShut; rate = 40f; squeezed = true; }
                else jawT = 0.1f;
                break;
            case SnapjawBoss.Attack.CallCrabs:
                if (p == 0)
                {
                    jawT = 0.8f + 0.1f * Mathf.Sin(t * 9f); squint = 1.1f; perk = -25f; look = 0.2f;
                    float clack = Mathf.Sin(t * 18f);   // the same beat SnapjawBoss clacks the arms to
                    big = small = clack > 0f ? 30f : pincerShut;
                    rate = 50f;
                    if (clackPhase > 0f && clack <= 0f) onClack.Invoke();
                    clackPhase = clack;
                }
                else jawT = 0.2f;
                break;
            case SnapjawBoss.Attack.Burrow:
                if (p == 0) { squint = 0.1f; jawT = 0.1f; squeezed = true; look = 0f; }
                break;
        }
    }

    private void TickTimers(float dt)
    {
        float t = Time.time;
        Advance(ref roarT, dt, RoarTime);
        Advance(ref gaspT, dt, GaspTime);
        Advance(ref roundT, dt, 1f);
        Advance(ref burstT, dt, 0.9f);
        Advance(ref chompT, dt, ChompTime);
        if (Advance(ref blinkT, dt, BlinkTime)) nextBlink = t + Random.Range(blinkEvery.x, blinkEvery.y);
        Advance(ref grumbleT, dt, GrumbleTime);
        bool idle = boss.Now == SnapjawBoss.State.Fighting;
        if (!idle) nextGrumble = Mathf.Max(nextGrumble, t + 2f);
        else if (grumbleT < 0f && t >= nextGrumble)
        {
            grumbleT = 0f;
            nextGrumble = t + Random.Range(grumbleEvery.x, grumbleEvery.y);
            onGrumble.Invoke();
        }
    }

    // Moves a running timer on; true the frame it finishes (it goes back to -1 = not running).
    private static bool Advance(ref float timer, float dt, float length)
    {
        if (timer < 0f) return false;
        timer += dt;
        if (timer < length) return false;
        timer = -1f;
        return true;
    }

    // Eye stalks: each follows its own target (crab eyes don't agree), pops up as he rises out of the sand, circles
    // when he's dizzy and flops outward when he's beaten down; the eyeballs squash to blink and squint.
    private void Face(float dt, Quaternion B, float look, float lid, Transform glare)
    {
        if (Time.time >= nextLookScan) { nextLookScan = Time.time + 0.4f; lookAt = NearestPlayer(); }
        Transform target = glare != null ? glare : lookAt;
        float pop = Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(boss.Sunk / 1.5f));   // short while still in the sand
        float t = Time.time;
        foreach (Eye e in eyes)
        {
            float yaw = 0f, pitch = 0f;
            if (target != null && look > 0f)
            {
                Vector3 d = Quaternion.Inverse(B) * (target.position + Vector3.up * 1.2f - e.ball.position);
                if (target == glare) d = Quaternion.Inverse(B) * (target.position - e.ball.position);
                yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -eyeTurn, eyeTurn) * look;
                pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -eyeTurn * 0.7f, eyeTurn * 0.7f) * look;
            }
            float circle = t * 4f + (e.side > 0f ? Mathf.PI : 0f);
            yaw += Mathf.Sin(circle) * 25f * dizzyNow;
            pitch += Mathf.Cos(circle) * 15f * dizzyNow;
            float k = 1f - Mathf.Exp(-dt * 8f);
            e.yaw = Mathf.Lerp(e.yaw, yaw, k);
            e.pitch = Mathf.Lerp(e.pitch, pitch, k);
            float roll = -e.side * droopNow;   // outward: his left eye tips to his left
            e.stalk.localRotation = Turned(e.stalkIn, e.stalkRest, Quaternion.Euler(perkNow + e.pitch * 0.6f, e.yaw * 0.6f, roll));
            e.ball.localRotation = Turned(e.ballIn, e.ballRest, Quaternion.Euler(e.pitch * 0.4f, e.yaw * 0.4f, 0f));
            e.stalk.localScale = e.stalkScale * pop;
            Vector3 s = e.ballScale;
            s[e.ballUp] *= Mathf.Max(0.05f, squintNow * lid);
            e.ball.localScale = s;
        }
    }

    private Transform NearestPlayer()
    {
        Transform best = null;
        float bestSq = lookRange * lookRange;
        foreach (PlayerIdentity p in FindObjectsByType<PlayerIdentity>(FindObjectsSortMode.None))
        {
            if (p == null) continue;
            if (p.TryGetComponent(out PlayerHealth h) && h.IsDowned) continue;
            float sq = (p.transform.position - transform.position).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = p.transform; }
        }
        return best;
    }

    // Feet: each stays planted where it landed; when he has moved on so a foot is too far from where it belongs, its
    // whole group of four steps together (never both groups at once), aiming a little ahead. Tucked = he's in the sand.
    private void Step(float dt, bool tucked)
    {
        float duration = Mathf.Lerp(stepSeconds.x, stepSeconds.y, Mathf.Clamp01(speed / 12f));
        Vector3 up = transform.up;
        Vector3 lead = velocity * duration * 0.5f;
        if (tucked)
        {
            foreach (Leg leg in legs) { leg.stepping = false; leg.footW = Ground(transform.TransformPoint(leg.home)); }
            return;
        }
        bool busy = false;
        foreach (Leg leg in legs) busy |= leg.stepping;
        if (!busy)
        {
            float need = speed > 0.2f ? stepAfter : stepAfter * 0.3f;   // standing: settle small strays too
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
        bool landed = false;
        foreach (Leg leg in legs)
        {
            Vector3 home = transform.TransformPoint(leg.home);
            if (Flat(leg.footW - home).magnitude > stepAfter * 6f) { leg.footW = Ground(home); leg.stepping = false; continue; }   // a jump (bursting out somewhere else)
            if (!leg.stepping) continue;
            leg.t += dt / duration;
            Vector3 target = Ground(home + lead);
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(leg.t));
            leg.footW = Vector3.Lerp(leg.fromW, target, u) + up * (stepLift * Mathf.Sin(Mathf.PI * Mathf.Clamp01(leg.t)));
            if (leg.t >= 1f)
            {
                leg.footW = target;
                leg.stepping = false;
                LastFoot = leg.foot;
                landed = true;
            }
        }
        if (landed)
        {
            onStep.Invoke();
            Stepped?.Invoke(LastFoot);
        }
    }

    private Vector3 Flat(Vector3 v) => v - transform.up * Vector3.Dot(v, transform.up);

    // The sand under a point (his arena isn't flat everywhere); his own level if there's nothing there.
    private Vector3 Ground(Vector3 p)
    {
        Vector3 flat = p - transform.up * Vector3.Dot(p - transform.position, transform.up);
        int n = Physics.RaycastNonAlloc(flat + Vector3.up * 3f, Vector3.down, hits, 6f, groundMask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 at = flat;
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c.transform.IsChildOf(transform) || c.attachedRigidbody != null) continue;   // himself, crabs, crates
            if (hits[i].distance < best) { best = hits[i].distance; at = hits[i].point; }
        }
        return at;
    }

    // Two-bone reach: the knee bends up (and out) so the foot lands where it's meant to; too far and the leg hangs
    // straight toward it (the slam's hop lifts his feet off the sand).
    private static void Reach(Leg leg, Vector3 hip, Vector3 foot, Vector3 upHint)
    {
        float a = leg.a, b = leg.b;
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
}
