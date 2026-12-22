// Lanternwake - EelAnimator
// The eel's looks, on every PC: a smooth S-wave swimming down its body, and a clear move for everything it does, each
// with its own hook below (UnityEvents) so effects and sounds can be dropped in without code:
//   Cruise   lazy, floaty wandering                      Hunt     circling a boat or closing on a swimmer
//   Coil     bunches into a tight S before a charge      Charge   fast, huge tail beats
//   Ram      hits the hull: head jolts back, body whips  Bite     pulls back mouth wide, lunges, snaps shut
//   Hurt     flinches away from the hit                  Hooked   thrashes on the line
//   Stunned  goes limp and half rolls over              Dying    curls up and shrinks away
// Calm moves ease in and out slowly; attacks are big on purpose. The host decides the moves (EelBrain → Creature's
// SetMode / Act, its stun and its death); this only reads them, so every PC shows the same.
// Drives the rig made by ArtSource/Tools/rig_eel.py: bones Segment0 (head) … Segment9 (tail) and Jaw (a child of
// Segment0). Each bone is placed in the eel's own space every frame, so the bones' import axes don't matter.
// Put it on the Eel root next to EelBrain.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>What an eel is doing. The first five are its ways of moving (Creature.Mode), Bite and Ram are one-off
/// moves (Creature.Act), and the last three come from being hit, stunned or killed.</summary>
public enum EelMove : byte { Cruise, Hunt, Coil, Charge, Hooked, Bite, Ram, Hurt, Stunned, Dying }

[RequireComponent(typeof(Creature))]
public class EelAnimator : MonoBehaviour
{
    [Header("Rig (found by name if empty)")]
    [Tooltip("Body bones, head first (Segment0 … Segment9).")]
    [SerializeField] private Transform[] segments;
    [Tooltip("The lower jaw bone (Jaw).")]
    [SerializeField] private Transform jaw;

    [Header("Swimming")]
    [Tooltip("How hard the body bends into its S (degrees, at the tail; the head bends about half): Cruise, Hunt, " +
             "Charge, Hooked. On this thick eel the inside of a bend starts to fold past about 65.")]
    [SerializeField] private Vector4 swing = new Vector4(30f, 38f, 55f, 60f);
    [Tooltip("Tail beats per second: Cruise, Hunt, Charge, Hooked (it also beats a little faster the faster it goes).")]
    [SerializeField] private Vector4 beats = new Vector4(0.6f, 1.0f, 3.8f, 3.0f);
    [Tooltip("Body lengths per wave (under 1 = more S-bends along the body).")]
    [SerializeField] private float waveLength = 0.85f;
    [Tooltip("How quickly calm swimming eases from one move to the next (lower = smoother).")]
    [SerializeField] private float calmEase = 2.5f;
    [Tooltip("...and how quickly attacks kick in (higher = snappier).")]
    [SerializeField] private float attackEase = 9f;
    [Tooltip("A slow rise and fall while it swims (m).")]
    [SerializeField] private float bob = 0.05f;

    [Header("Attacks (big on purpose)")]
    [Tooltip("Seconds from the bite starting to the snap (EelBrain lands the bite then).")]
    [SerializeField] private float biteWindup = 0.35f;
    [SerializeField] private float jawOpenDegrees = 55f;
    [Tooltip("How far the head pulls back in a wind-up (m).")]
    [SerializeField] private float pullBack = 0.25f;
    [Tooltip("How far the head lunges forward in the snap (m).")]
    [SerializeField] private float lunge = 0.55f;
    [Tooltip("How hard it bends into the held S before a charge (degrees, like Swing).")]
    [SerializeField] private float coilBend = 62f;

    [Header("Effects & sound hooks (every PC)")]
    public UnityEvent onCoil = new UnityEvent();
    public UnityEvent onChargeStart = new UnityEvent();
    [Tooltip("Every full swing of the tail, in any move: splashes, swooshes.")]
    public UnityEvent onTailBeat = new UnityEvent();
    public UnityEvent onRam = new UnityEvent();
    [Tooltip("The bite starts: mouth opening wide.")]
    public UnityEvent onBiteOpen = new UnityEvent();
    [Tooltip("The jaw slams shut (the moment the bite lands).")]
    public UnityEvent onBiteSnap = new UnityEvent();
    public UnityEvent onHurt = new UnityEvent();
    public UnityEvent onHooked = new UnityEvent();
    public UnityEvent onStunned = new UnityEvent();
    public UnityEvent onStunEnd = new UnityEvent();
    public UnityEvent onDying = new UnityEvent();

    /// <summary>Every PC: a move started (for code that wants them all in one place).</summary>
    public event Action<EelMove> MoveStarted;
    /// <summary>What it's showing right now (a one-off move while it plays, otherwise its way of moving).</summary>
    public EelMove Current { get; private set; }
    public float BiteWindup => biteWindup;
    /// <summary>Where to put mouth effects (bubbles, a chomp).</summary>
    public Transform Mouth => jaw != null ? jaw : Head;
    public Transform Head => segments != null && segments.Length > 0 ? segments[0] : transform;

    private const float BiteSnapTime = 0.1f, BiteRecover = 0.5f, RamTime = 0.9f, HurtTime = 0.6f, ShrinkTime = 1.2f;

    private Creature creature;
    private Vector3[] restPos;      // in the eel's own space
    private Quaternion[] restRot;
    private float[] along;          // 0 at the head bone, 1 at the tail bone
    private float length, span;     // the whole body; head bone to tail bone
    private const int Samples = 48;  // points along the body the bend is worked out on
    private readonly float[] bendAngle = new float[Samples], bendX = new float[Samples], bendZ = new float[Samples];
    private Quaternion jawRest;
    private Vector3 jawAxis;        // the eel's sideways axis, in the jaw's own space

    private Vector3 lastPosition;
    private float speed, phase;
    private float amp, beat, curl, roll, wave;   // eased towards the current move's values
    private byte lastMode = 255;
    private float biteT = -1f, ramT = -1f, hurtT = -1f, dyingT = -1f;
    private float hurtSide = 1f, limpSide = 1f;
    private bool snapped;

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
        if (segments == null || segments.Length == 0)
        {
            var found = new List<Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Segment") && int.TryParse(t.name.Substring(7), out _)) found.Add(t);
            found.Sort((a, b) => int.Parse(a.name.Substring(7)).CompareTo(int.Parse(b.name.Substring(7))));
            segments = found.ToArray();
        }
        if (jaw == null)
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name == "Jaw") { jaw = t; break; }
        if (segments.Length < 2) { enabled = false; Debug.LogWarning($"[EelAnimator] {name}: no Segment bones found.", this); return; }

        // The rest pose, in the eel's own space (+Z = forward).
        int n = segments.Length;
        restPos = new Vector3[n];
        restRot = new Quaternion[n];
        along = new float[n];
        Quaternion inv = Quaternion.Inverse(transform.rotation);
        for (int i = 0; i < n; i++)
        {
            restPos[i] = transform.InverseTransformPoint(segments[i].position);
            restRot[i] = inv * segments[i].rotation;
        }
        float head = restPos[0].z, tail = restPos[n - 1].z;
        for (int i = 0; i < n; i++) along[i] = Mathf.InverseLerp(head, tail, restPos[i].z);
        span = Mathf.Abs(head - tail);
        length = span * n / (n - 1f);   // the bones sit in the middle of their stretch of body
        if (jaw != null)
        {
            jawRest = jaw.localRotation;
            jawAxis = Quaternion.Inverse(jaw.rotation) * transform.right;
        }
        lastPosition = transform.position;
        amp = swing.x; beat = beats.x; wave = waveLength;
    }

    // ============ The moves arriving (every PC) ============
    private void OnActed(byte move)
    {
        if (move == (byte)EelMove.Bite) { biteT = 0f; snapped = false; Started(EelMove.Bite); onBiteOpen.Invoke(); }
        else if (move == (byte)EelMove.Ram) { ramT = 0f; Started(EelMove.Ram); onRam.Invoke(); }
    }

    private void OnHurt(Vector3 direction)
    {
        hurtT = 0f;
        // Flinch away from the hit: the body bows to the side the hit came from.
        float side = Vector3.Dot(direction, transform.right);
        hurtSide = Mathf.Abs(side) > 0.05f ? Mathf.Sign(side) : (UnityEngine.Random.value < 0.5f ? -1f : 1f);
        Started(EelMove.Hurt);
        onHurt.Invoke();
    }

    private void OnStunChanged(bool stunned)
    {
        if (stunned) { limpSide = UnityEngine.Random.value < 0.5f ? -1f : 1f; Started(EelMove.Stunned); onStunned.Invoke(); }
        else onStunEnd.Invoke();
    }

    private void OnDying()
    {
        dyingT = 0f;
        Started(EelMove.Dying);
        onDying.Invoke();
    }

    private void Started(EelMove move) => MoveStarted?.Invoke(move);

    // ============ Every frame, after the brain has moved it ============
    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || restPos == null) return;
        // Far from this PC's camera (lost in the fog): no wiggle, it isn't worth the work (Jovan, 21 Dec).
        if (!Creature.NearView(transform.position)) { lastPosition = transform.position; return; }
        if ((transform.position - lastPosition).sqrMagnitude > 25f) lastPosition = transform.position;   // reused somewhere else: not a burst of speed
        speed = Mathf.Lerp(speed, Vector3.Distance(transform.position, lastPosition) / dt, 1f - Mathf.Exp(-dt * 6f));
        lastPosition = transform.position;

        if (creature.IsAlive && dyingT >= 0f) { dyingT = -1f; curl = roll = 0f; }   // came back (the test dummy)
        byte mode = creature.Mode;
        if (mode != lastMode)
        {
            if (lastMode != 255)
            {
                if (mode == (byte)EelMove.Coil) onCoil.Invoke();
                else if (mode == (byte)EelMove.Charge) onChargeStart.Invoke();
                else if (mode == (byte)EelMove.Hooked) onHooked.Invoke();
                Started((EelMove)mode);
            }
            lastMode = mode;
        }

        // What this move looks like.
        EelMove move = dyingT >= 0f ? EelMove.Dying : creature.IsStunned ? EelMove.Stunned : (EelMove)mode;
        float tAmp, tBeat, tCurl = 0f, tRoll = 0f, tWave = waveLength, push = 0f, lift = 0f, open = 0f;
        bool attack = false;
        switch (move)
        {
            case EelMove.Hunt:    tAmp = swing.y; tBeat = beats.y + speed * 0.1f; break;
            case EelMove.Coil:    tAmp = coilBend; tBeat = 0.12f; tWave = 0.8f; push = -pullBack * 0.6f; attack = true;
                                  lift = Mathf.Sin(Time.time * 40f) * 0.015f; break;   // a held, trembling S
            case EelMove.Charge:  tAmp = swing.z; tBeat = beats.z; attack = true; break;
            case EelMove.Hooked:  tAmp = swing.w; tBeat = beats.w; tCurl = Mathf.Sin(Time.time * 3.1f) * 0.22f; attack = true; break;
            case EelMove.Stunned: tAmp = 4f; tBeat = 0.2f; tCurl = 0.12f * limpSide; tRoll = 70f * limpSide; break;
            case EelMove.Dying:   tAmp = 0f; tBeat = 0f; tCurl = 0.35f * limpSide; tRoll = 150f * limpSide; attack = true; break;
            default:              tAmp = swing.x; tBeat = beats.x + speed * 0.1f; break;
        }
        float k = 1f - Mathf.Exp(-dt * (attack ? attackEase : calmEase));
        amp = Mathf.Lerp(amp, tAmp, k);
        beat = Mathf.Lerp(beat, tBeat, k);
        wave = Mathf.Lerp(wave, tWave, k);
        curl = Mathf.Lerp(curl, tCurl, 1f - Mathf.Exp(-dt * (attack ? attackEase : calmEase * 1.5f)));
        roll = Mathf.Lerp(roll, tRoll, 1f - Mathf.Exp(-dt * 3f));

        // The wave only ever moves forward, so changing speed never makes it jump.
        float before = phase;
        phase += 2f * Mathf.PI * beat * dt;
        if (Mathf.Floor(phase / (2f * Mathf.PI)) > Mathf.Floor(before / (2f * Mathf.PI))) onTailBeat.Invoke();
        if (phase > 2000f * Mathf.PI) phase -= 2000f * Mathf.PI;

        // One-off moves on top.
        float extraCurl = 0f;
        if (biteT >= 0f) PlayBite(dt, ref push, ref lift, ref open);
        if (ramT >= 0f)
        {
            ramT += dt;
            float u = ramT;
            push += -pullBack * 1.2f * Mathf.Exp(-u * 8f);                        // head squashed back
            extraCurl += Mathf.Sin(u * 16f) * 0.3f * Mathf.Exp(-u * 4f);           // body whips
            open = Mathf.Max(open, jawOpenDegrees * 0.4f * Mathf.Exp(-u * 6f));
            if (ramT > RamTime) ramT = -1f;
        }
        if (hurtT >= 0f)
        {
            hurtT += dt;
            extraCurl += hurtSide * 0.25f * Mathf.Exp(-hurtT * 7f) * (1f + 0.3f * Mathf.Sin(hurtT * 40f));
            if (hurtT > HurtTime) hurtT = -1f;
        }
        float shrink = 1f;
        if (dyingT >= 0f)
        {
            dyingT += dt;
            float t = Mathf.Clamp01(dyingT / ShrinkTime);
            shrink = Mathf.Max(0.01f, 1f - t * t);   // matches Creature's fade
        }
        Current = biteT >= 0f ? EelMove.Bite : ramT >= 0f ? EelMove.Ram : hurtT >= 0f ? EelMove.Hurt : move;

        Place(curl + extraCurl, push, lift, open, shrink);
    }

    // Bite: pull back with the mouth opening wide → lunge and slam shut (the snap) → settle back.
    private void PlayBite(float dt, ref float push, ref float lift, ref float open)
    {
        biteT += dt;
        float w = biteWindup, t = biteT;
        if (t < w)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / w);
            push += -pullBack * u;
            lift += 0.12f * u;
            open = jawOpenDegrees * u;
        }
        else if (t < w + BiteSnapTime)
        {
            float u = (t - w) / BiteSnapTime;
            push += Mathf.Lerp(-pullBack, lunge, 1f - (1f - u) * (1f - u));
            lift += Mathf.Lerp(0.12f, -0.05f, u);
            open = jawOpenDegrees * (1f - u * u);
        }
        else
        {
            if (!snapped) { snapped = true; onBiteSnap.Invoke(); }
            float u = Mathf.Clamp01((t - w - BiteSnapTime) / BiteRecover);
            push += lunge * (1f - Mathf.SmoothStep(0f, 1f, u)) + Mathf.Sin(u * 30f) * 0.04f * (1f - u);   // a chomping shake
            lift += -0.05f * (1f - u);
            if (u >= 1f) biteT = -1f;
        }
    }

    // The bend: the body's angle runs in a wave from head to tail (a real eel's swim), and the body is walked out
    // along that angle, so it keeps its length and the bend is spread evenly; a big S never kinks at one spot.
    // Its average direction stays straight ahead and it's centred side to side; the head stays where it is.
    // Then each bone sits on that curve, turned along it, with pulls/lunges and the roll on top.
    private void Place(float curlNow, float push, float lift, float open, float shrink)
    {
        float k = 2f * Mathf.PI / Mathf.Max(0.2f, wave);
        float bend = amp * Mathf.Deg2Rad, bow = 2f * curlNow;
        float mean = 0f;
        for (int j = 0; j < Samples; j++)
        {
            float s = j / (Samples - 1f);
            bendAngle[j] = bend * (0.45f + 0.55f * s) * Mathf.Sin(k * s - phase) + bow * s;
            mean += bendAngle[j];
        }
        mean /= Samples;
        float step = span / (Samples - 1f), meanX = 0f;
        bendX[0] = bendZ[0] = 0f;
        for (int j = 1; j < Samples; j++)
        {
            float a = 0.5f * (bendAngle[j - 1] + bendAngle[j]) - mean;
            bendX[j] = bendX[j - 1] + Mathf.Sin(a) * step;
            bendZ[j] = bendZ[j - 1] - Mathf.Cos(a) * step;
            meanX += bendX[j];
        }
        meanX /= Samples;

        Quaternion rollQ = Quaternion.AngleAxis(roll, Vector3.forward);
        for (int i = 0; i < segments.Length; i++)
        {
            Transform bone = segments[i];
            if (bone == null) continue;
            float s = along[i];
            float f = Mathf.Clamp(s * (Samples - 1), 0f, Samples - 1.001f);
            int j0 = (int)f;
            float u = f - j0;
            float x = Mathf.Lerp(bendX[j0], bendX[j0 + 1], u) - meanX;
            float z = restPos[0].z + Mathf.Lerp(bendZ[j0], bendZ[j0 + 1], u);
            float yaw = -(Mathf.Lerp(bendAngle[j0], bendAngle[j0 + 1], u) - mean) * Mathf.Rad2Deg;
            float front = Mathf.Max(0f, 1f - s / 0.45f);
            float y = lift * front + bob * Mathf.Sin(phase * 0.5f + s * 2f) * s;
            // Pulls and lunges move the whole body, the head a bit more (a stretch, not a squashed neck).
            Vector3 p = new Vector3(restPos[i].x + x, restPos[i].y + y, z + push * (0.6f + 0.4f * front));
            p = rollQ * (p * shrink);
            bone.position = transform.TransformPoint(p);
            bone.rotation = transform.rotation * rollQ * Quaternion.AngleAxis(yaw, Vector3.up) * restRot[i];
            bone.localScale = Vector3.one * shrink;
        }
        if (jaw != null) jaw.localRotation = jawRest * Quaternion.AngleAxis(open, jawAxis);
    }
}
