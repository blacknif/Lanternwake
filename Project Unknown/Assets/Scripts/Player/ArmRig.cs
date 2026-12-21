// Lanternwake - ArmRig
// Points one Keeper arm at a target: puts the fist where an item should be held, bends the elbow the way a real elbow
// bends (never backwards), and curls the fingers round the handle. Used for your own first-person arms
// (FirstPersonHands) and for how crewmates see you hold things (KeeperHold).
using System;
using System.Collections.Generic;
using UnityEngine;

public class ArmRig
{
    public Transform Upper { get; }
    public Transform Lower { get; }
    public Transform Hand { get; }
    /// <summary>The middle of the closed fist. Y = out of the thumb side (along the handle), Z = where the fingers point,
    /// X = the back of the right hand / the palm of the left. Items are placed relative to this.</summary>
    public Transform Grip { get; }

    // All "local" vectors below are in the bone's own frame, worked out once from the Keeper's rest pose (VRoid's T-pose).
    private readonly Vector3 upperDir, lowerDir, upperHinge, lowerHinge, curlAxis, thumbAxis;
    private readonly Quaternion restHand;           // the hand's turn on the forearm when relaxed
    private readonly Transform[][] fingers;         // index, middle, ring, little: proximal → distal
    private readonly Transform[] thumb;
    private readonly Transform[] posed;             // every bone this rig rewrites (for ResetPose)
    private readonly Quaternion[] posedRest;

    private static readonly float[] FingerCurl = { 70f, 85f, 55f };   // degrees at a full fist: knuckle, middle, tip
    private static readonly float[] ThumbCurl = { 20f, 20f, 15f };

    // Wrapping round a handle (Wrap): the Keeper's hand, in metres at its own size.
    private const float GripDepth = 0.025f;   // the grip point sits this far in front of the finger bones (GripPosition)
    private const float PalmSkin = 0.012f;    // from the finger bones to the palm's surface
    private const float FingerSkin = 0.008f;  // a finger's half-thickness: it stops this far off the handle
    private readonly bool rightHand;
    private readonly float buildSegment;      // middle finger's first bone when the rig was built (life size): tells how big the hand is drawn now
    private readonly Vector3[] tipLocal = new Vector3[5];   // fingertip past each last bone, in that bone's frame
    private readonly bool[] tipKnown = new bool[5];
    private static readonly string[] FingerNames = { "Index", "Middle", "Ring", "Little" };
    private static readonly string[] Segments = { "Proximal", "Intermediate", "Distal" };

    /// <summary>One arm of a humanoid Keeper. map turns the Keeper's bones into the ones to move (null = the Keeper's
    /// own bones). grip = an existing grip point on the (mapped) hand, or null to make one. Null if the rig is missing bones.</summary>
    public static ArmRig Create(Animator animator, bool right, KeeperRestPose rest, Func<Transform, Transform> map = null, Transform grip = null)
    {
        if (animator == null || !animator.isHuman) return null;
        map ??= t => t;
        string side = right ? "Right" : "Left";
        Transform Bone(string n) => animator.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), side + n));
        Transform upper = Bone("UpperArm"), lower = Bone("LowerArm"), hand = Bone("Hand");
        if (upper == null || lower == null || hand == null) return null;

        var fingerBones = new Transform[FingerNames.Length][];
        for (int f = 0; f < FingerNames.Length; f++)
        {
            fingerBones[f] = new Transform[Segments.Length];
            for (int s = 0; s < Segments.Length; s++) fingerBones[f][s] = Bone(FingerNames[f] + Segments[s]);
        }
        var thumbBones = new Transform[Segments.Length];
        for (int s = 0; s < Segments.Length; s++) thumbBones[s] = Bone("Thumb" + Segments[s]);
        return new ArmRig(right, rest, map, upper, lower, hand, fingerBones, thumbBones, grip);
    }

    private ArmRig(bool right, KeeperRestPose rest, Func<Transform, Transform> map, Transform upper, Transform lower,
                   Transform hand, Transform[][] fingerBones, Transform[] thumbBones, Transform grip)
    {
        // --- The elbow's hinge, from the rest pose: a bending elbow swings the forearm FORWARD (the Keeper faces +Z).
        Quaternion rU = rest.Rotation(upper), rL = rest.Rotation(lower), rH = rest.Rotation(hand);
        Vector3 armDir = (rest.Position(lower) - rest.Position(upper)).normalized;
        Vector3 hinge = Vector3.Cross(armDir, Vector3.forward).normalized;
        upperDir = Quaternion.Inverse(rU) * armDir;
        lowerDir = Quaternion.Inverse(rL) * (rest.Position(hand) - rest.Position(lower)).normalized;
        upperHinge = Quaternion.Inverse(rU) * hinge;
        lowerHinge = Quaternion.Inverse(rL) * hinge;
        restHand = Quaternion.Inverse(rL) * rH;
        rightHand = right;

        // --- The fist, in the hand's own frame: which way the fingers point, and the line across the knuckles.
        Vector3 Local(Transform t) => t != null ? Quaternion.Inverse(rH) * (rest.Position(t) - rest.Position(hand)) : Vector3.zero;
        Vector3 middle = Local(fingerBones[1][0]), index = Local(fingerBones[0][0]), little = Local(fingerBones[3][0]);
        Vector3 f = middle.sqrMagnitude > 1e-8f ? middle.normalized : lowerDir;
        Vector3 across = Vector3.ProjectOnPlane(index - little, f);
        if (across.sqrMagnitude < 1e-8f) across = Vector3.ProjectOnPlane(Vector3.forward, f);
        across.Normalize();
        Vector3 palm = right ? Vector3.Cross(f, across) : Vector3.Cross(across, f);   // the way the palm faces
        curlAxis = right ? -across : across;                                         // fingers roll toward the palm
        Vector3 thumbDir = (Local(thumbBones[2]) - Local(thumbBones[0]));
        thumbAxis = thumbDir.sqrMagnitude > 1e-8f ? Vector3.Cross(thumbDir.normalized, palm).normalized : curlAxis;

        Upper = map(upper);
        Lower = map(lower);
        Hand = map(hand);
        fingers = new Transform[fingerBones.Length][];
        for (int i = 0; i < fingerBones.Length; i++) fingers[i] = Array.ConvertAll(fingerBones[i], b => b != null ? map(b) : null);
        thumb = Array.ConvertAll(thumbBones, b => b != null ? map(b) : null);

        if (grip == null)
        {
            grip = new GameObject(right ? "RightGrip" : "LeftGrip").transform;
            grip.SetParent(Hand, false);
            grip.localPosition = GripPosition(middle, palm, Hand);
            grip.localRotation = Quaternion.LookRotation(f, across);
        }
        Grip = grip;

        var list = new List<Transform> { Upper, Lower, Hand };
        foreach (Transform[] chain in fingers) list.AddRange(chain);
        list.AddRange(thumb);
        list.RemoveAll(t => t == null);
        posed = list.ToArray();
        posedRest = Array.ConvertAll(posed, t => t.localRotation);   // FirstPersonHands builds its copy in the rest pose
        // Measured on the bones themselves while they're still life size (your first-person copy is only shrunk to its
        // draw scale after it's built), so Wrap can tell how big the hand is drawn later.
        buildSegment = fingers[1][0] != null && fingers[1][1] != null ? Vector3.Distance(fingers[1][0].position, fingers[1][1].position) : 0f;
    }

    /// <summary>The grip point for a hand that isn't rigged by an ArmRig yet (KeeperAnimator's hand sockets): same frame.</summary>
    public static Transform MakeGrip(Animator animator, bool right, KeeperRestPose rest, string name)
    {
        string side = right ? "Right" : "Left";
        Transform Bone(string n) => animator.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), side + n));
        Transform hand = Bone("Hand"), middle = Bone("MiddleProximal"), index = Bone("IndexProximal"), little = Bone("LittleProximal");
        if (hand == null) return null;
        Quaternion rH = rest.Rotation(hand);
        Vector3 Local(Transform t) => t != null ? Quaternion.Inverse(rH) * (rest.Position(t) - rest.Position(hand)) : Vector3.zero;
        Vector3 m = Local(middle);
        Vector3 f = m.sqrMagnitude > 1e-8f ? m.normalized : Vector3.right;
        Vector3 across = Vector3.ProjectOnPlane(Local(index) - Local(little), f);
        if (across.sqrMagnitude < 1e-8f) across = Vector3.ProjectOnPlane(Vector3.forward, f);
        across.Normalize();
        Vector3 palm = right ? Vector3.Cross(f, across) : Vector3.Cross(across, f);

        var socket = new GameObject(name).transform;
        socket.SetParent(hand, false);
        socket.localPosition = GripPosition(m, palm, hand);
        socket.localRotation = Quaternion.LookRotation(f, across);
        return socket;
    }

    // Halfway to the middle knuckle, and a little toward the palm: where a handle sits in a closed fist.
    private static Vector3 GripPosition(Vector3 middleKnuckle, Vector3 palm, Transform hand)
        => middleKnuckle * 0.5f + palm * (0.025f / Mathf.Max(1e-4f, hand.lossyScale.x));

    /// <summary>Back to the pose the rig was built in (your first-person copy: the rest pose), before solving again.</summary>
    public void ResetPose()
    {
        for (int i = 0; i < posed.Length; i++) posed[i].localRotation = posedRest[i];
    }

    /// <summary>Moves the arm so the Grip lands on gripPosition/gripRotation (world). pole = a point the elbow points
    /// toward. weight 0–1 blends from the current (animated) pose. forearmTwist = share of the hand's turn the forearm takes.</summary>
    public void Solve(Vector3 gripPosition, Quaternion gripRotation, Vector3 pole, float weight, float forearmTwist)
    {
        if (weight <= 0f) return;
        Quaternion u0 = Upper.rotation, l0 = Lower.rotation, h0 = Hand.rotation;

        // Where the hand bone must be for the grip point to land on the target.
        Quaternion handRot = gripRotation * Quaternion.Inverse(Grip.localRotation);
        Vector3 handPos = gripPosition - handRot * (Grip.localPosition * Hand.lossyScale.x);

        // Two-bone IK: the elbow sits on the circle where both bone lengths meet, on the pole's side.
        Vector3 a = Upper.position;
        float lab = Vector3.Distance(a, Lower.position), lbc = Vector3.Distance(Lower.position, Hand.position);
        Vector3 toTarget = handPos - a;
        float d = toTarget.magnitude;
        Vector3 dir = d > 1e-5f ? toTarget / d : u0 * upperDir;
        d = Mathf.Clamp(d, Mathf.Abs(lab - lbc) + 1e-4f, (lab + lbc) * 0.9999f);   // out of reach: stretch as far as it goes
        float along = (lab * lab - lbc * lbc + d * d) / (2f * d);
        float side = Mathf.Sqrt(Mathf.Max(0f, lab * lab - along * along));
        Vector3 perp = Vector3.ProjectOnPlane(pole - a, dir);
        if (perp.sqrMagnitude < 1e-8f) perp = Vector3.ProjectOnPlane(Vector3.down, dir);
        if (perp.sqrMagnitude < 1e-8f) perp = Vector3.ProjectOnPlane(Vector3.back, dir);
        perp.Normalize();
        Vector3 elbow = a + dir * along + perp * side;
        Vector3 wrist = a + dir * d;
        Vector3 uDir = (elbow - a).normalized, lDir = (wrist - elbow).normalized;
        Vector3 n = Vector3.Cross(uDir, lDir);
        if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(uDir, -perp);
        n.Normalize();

        // Turn each bone so it points the right way AND its hinge lines up with the bend: the mesh folds like an elbow.
        Upper.rotation = Quaternion.LookRotation(uDir, n) * Quaternion.Inverse(Quaternion.LookRotation(upperDir, upperHinge));
        Lower.rotation = Quaternion.LookRotation(lDir, n) * Quaternion.Inverse(Quaternion.LookRotation(lowerDir, lowerHinge));

        // Let the forearm take part of the wrist's twist, so the wrist doesn't wring like a sweet wrapper.
        Quaternion delta = handRot * Quaternion.Inverse(Lower.rotation * restHand);
        Lower.rotation = Quaternion.Slerp(Quaternion.identity, Twist(delta, lDir), forearmTwist) * Lower.rotation;
        Hand.rotation = handRot;

        if (weight < 1f)
        {
            Quaternion su = Upper.rotation, sl = Lower.rotation, sh = Hand.rotation;
            Upper.rotation = Quaternion.Slerp(u0, su, weight);
            Lower.rotation = Quaternion.Slerp(l0, sl, weight);
            Hand.rotation = Quaternion.Slerp(h0, sh, weight);
        }
    }

    /// <summary>Closes the fingers round a handle, on top of their current pose. 0 = as they are, 1 = a full fist.
    /// thumbWrap = how far the thumb follows: 1 = the light thumb of a lantern/bell hold; ~2 wraps it round a handle
    /// (the ship's wheel) instead of lying along it like a thumbs-up.</summary>
    public void Curl(float amount, float thumbWrap = 1f)
    {
        if (amount <= 0f) return;
        Vector3 axis = Hand.rotation * curlAxis;
        foreach (Transform[] chain in fingers)
            for (int s = 0; s < chain.Length; s++)
                if (chain[s] != null) chain[s].rotation = Quaternion.AngleAxis(FingerCurl[s] * amount, axis) * chain[s].rotation;
        Vector3 tAxis = Hand.rotation * thumbAxis;
        for (int s = 0; s < thumb.Length; s++)
            if (thumb[s] != null) thumb[s].rotation = Quaternion.AngleAxis(ThumbCurl[s] * amount * thumbWrap, tAxis) * thumb[s].rotation;
    }

    // ============ Wrapping round a handle (24 Nov) ============
    /// <summary>How far a handle of this radius (m) sits further into the palm than the grip point, so it rests on the
    /// palm's surface instead of sinking into it. 0 for thin handles (and for radius 0 = no handle).</summary>
    /// <summary>Puts this hand on the same handle as other's fist (a two-handed weapon): at alongHandle (in other's Grip
    /// space, usually a little up the handle from the item's hold point), turned the same way so the handle runs along
    /// both grips' Y, on the far side of the handle from the other palm, fingers wrapped round it.</summary>
    public void HoldSameHandle(ArmRig other, Vector3 alongHandle, Quaternion turn, float radius, Vector3 pole, float weight, float forearmTwist)
    {
        Transform g = other.Grip;
        Vector3 centre = g.TransformPoint(alongHandle);
        Quaternion rot = g.rotation * turn;
        Solve(centre - rot * PalmLocal * (HandleOffset(radius) * g.lossyScale.x), rot, pole, weight, forearmTwist);
        Wrap(radius, weight);
    }

    public static float HandleOffset(float radius) => radius > 0f ? Mathf.Max(0f, radius + PalmSkin - GripDepth) : 0f;

    /// <summary>Which way the palm faces, in the Grip's own frame (the right palm faces its -X, the left its +X).</summary>
    public Vector3 PalmLocal => rightHand ? Vector3.left : Vector3.right;

    /// <summary>Closes the fingers round a handle: a round bar of this radius (m, at the Keeper's own size) running along
    /// the Grip's Y (thumb side) through the middle of the fist, moved palm-wards by HandleOffset. Each finger bends one
    /// joint at a time, knuckle first, and stops where it meets the bar (a finger's thickness off it), so fingers neither
    /// float nor sink in whatever the handle's size; the thumb closes over it the same way. closed scales the bend
    /// (0 = open, 1 = wrapped) for a hand letting go. Works on top of the current pose, like Curl.</summary>
    public void Wrap(float radius, float closed = 1f)
    {
        if (closed <= 0f || radius <= 0f || Grip == null) return;
        // First-person hands are drawn smaller than life: measure the hand as drawn and size the handle with it.
        float scale = buildSegment > 1e-5f && fingers[1][0] != null && fingers[1][1] != null
            ? Vector3.Distance(fingers[1][0].position, fingers[1][1].position) / buildSegment : 1f;
        Vector3 along = Grip.up;
        Vector3 centre = Grip.position + Grip.rotation * PalmLocal * (HandleOffset(radius) * scale);
        float reach = (radius + FingerSkin) * scale;
        Vector3 fingerAxis = Hand.rotation * curlAxis, thumbAxisWorld = Hand.rotation * thumbAxis;
        for (int f = 0; f < fingers.Length; f++) WrapChain(fingers[f], f, fingerAxis, FingerCurl, 1.45f, centre, along, reach, closed);
        WrapChain(thumb, 4, thumbAxisWorld, ThumbCurl, 2.6f, centre, along, reach, closed);
    }

    // One finger, knuckle to tip: bend each joint until its bone first touches the bar (scan, then narrow it down).
    private void WrapChain(Transform[] chain, int id, Vector3 axis, float[] full, float stretch, Vector3 centre, Vector3 along,
                           float reach, float closed)
    {
        for (int s = 0; s < chain.Length; s++)
        {
            Transform bone = chain[s];
            if (bone == null) return;
            Quaternion start = bone.rotation;
            float max = full[s] * stretch, hit = max;
            if (Touches(chain, s, id, centre, along, reach)) hit = 0f;   // already resting on it
            else
            {
                const int Steps = 8;
                float before = 0f;
                for (int k = 1; k <= Steps; k++)
                {
                    float a = max * k / Steps;
                    bone.rotation = Quaternion.AngleAxis(a, axis) * start;
                    if (!Touches(chain, s, id, centre, along, reach)) { before = a; continue; }
                    float lo = before, hi = a;   // the first touch is between these: halve it down
                    for (int i = 0; i < 5; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        bone.rotation = Quaternion.AngleAxis(mid, axis) * start;
                        if (Touches(chain, s, id, centre, along, reach)) hi = mid; else lo = mid;
                    }
                    hit = lo;
                    break;
                }
            }
            bone.rotation = Quaternion.AngleAxis(hit * closed, axis) * start;
        }
    }

    // Is any part of bone s (from its joint to the next joint, or to the fingertip) within reach of the bar's middle line?
    private bool Touches(Transform[] chain, int s, int id, Vector3 centre, Vector3 along, float reach)
    {
        Vector3 a = chain[s].position;
        Vector3 b = s + 1 < chain.Length && chain[s + 1] != null ? chain[s + 1].position : Tip(chain, s, id);
        for (int k = 1; k <= 3; k++)
        {
            Vector3 p = Vector3.Lerp(a, b, k / 3f) - centre;
            if ((p - Vector3.Dot(p, along) * along).sqrMagnitude < reach * reach) return true;
        }
        return false;
    }

    // The fingertip past the last bone: its "end" child if the rig has one, else 0.8 of the bone before it, carried on.
    private Vector3 Tip(Transform[] chain, int s, int id)
    {
        Transform last = chain[s];
        if (!tipKnown[id])
        {
            tipKnown[id] = true;
            Transform end = null;
            foreach (Transform c in last)
                if (c.name.IndexOf("end", StringComparison.OrdinalIgnoreCase) >= 0) { end = c; break; }
            tipLocal[id] = end != null ? end.localPosition
                         : s > 0 && chain[s - 1] != null ? last.InverseTransformVector(last.position - chain[s - 1].position) * 0.8f
                         : Vector3.zero;
        }
        return last.TransformPoint(tipLocal[id]);
    }

    // The part of rotation q that turns around axis (swing-twist split).
    private static Quaternion Twist(Quaternion q, Vector3 axis)
    {
        if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
        Vector3 p = Vector3.Project(new Vector3(q.x, q.y, q.z), axis);
        var t = new Quaternion(p.x, p.y, p.z, q.w);
        float m = Mathf.Sqrt(t.x * t.x + t.y * t.y + t.z * t.z + t.w * t.w);
        return m < 1e-6f ? Quaternion.identity : new Quaternion(t.x / m, t.y / m, t.z / m, t.w / m);
    }
}

/// <summary>The Keeper's rest pose (VRoid's T-pose), read from the skinned meshes' bind poses — the same on every
/// Keeper whatever the Animator is doing. Positions/rotations are relative to the Keeper's root (Body/Keeper).</summary>
public class KeeperRestPose
{
    public Transform Root { get; }
    private readonly Dictionary<Transform, Matrix4x4> poses = new Dictionary<Transform, Matrix4x4>();

    public KeeperRestPose(Animator animator)
    {
        Root = animator.transform;
        foreach (SkinnedMeshRenderer smr in Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = smr.sharedMesh;
            if (mesh == null) continue;
            Matrix4x4[] bind = mesh.bindposes;
            Transform[] bones = smr.bones;
            Matrix4x4 rootFromMesh = Root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            for (int i = 0; i < Mathf.Min(bones.Length, bind.Length); i++)
                if (bones[i] != null && !poses.ContainsKey(bones[i])) poses[bones[i]] = rootFromMesh * bind[i].inverse;
        }
    }

    /// <summary>A bone's rest pose. Bones without a bind pose (not skinned) use their parent's rest pose + their own offset.</summary>
    public Matrix4x4 Of(Transform t)
    {
        if (t == null || t == Root) return Matrix4x4.identity;
        if (poses.TryGetValue(t, out Matrix4x4 m)) return m;
        m = Of(t.parent) * Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
        poses[t] = m;
        return m;
    }

    public Vector3 Position(Transform t) => Of(t).GetColumn(3);
    public Quaternion Rotation(Transform t) => Of(t).rotation;
}
