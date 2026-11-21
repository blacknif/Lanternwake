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
