// Lanternwake - FirstPersonHands
// Your own arms in first person: the Keeper's real sleeves and hands, cut out of the model, holding whatever is in your
// selected hotbar slot. Only on your own PC, and only while you hold something. They sway when you look around, bob as
// you walk, dip when you land, pull back while you charge a throw, and lower out of sight while you swim or climb.
// Everything is drawn smaller AND closer to your eyes by the same amount (Draw Scale): it looks exactly the same, but the
// hands are always nearer to you than any wall, so they never poke into the scenery.
// At the helm both hands hold the wheel's rim (BoatHelm.GetGrip) while you look its way, and sink out of view when you
// look elsewhere, so the arms never stretch across the screen.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class FirstPersonHands : MonoBehaviour
{
    private PlayerWeapons weapons;   // found when a weapon is first held
    [Tooltip("Player (PlayerMovement): your speed, jumps and look.")]
    [SerializeField] private PlayerMovement movement;
    [Tooltip("Player (KeeperAnimator): the Keeper whose arms are copied.")]
    [SerializeField] private KeeperAnimator keeper;
    [Tooltip("Player (PlayerInventory): what you're holding.")]
    [SerializeField] private PlayerInventory inventory;
    [Tooltip("Player/OwnerObjects/Camera/ViewModel: your eyes.")]
    [SerializeField] private Transform viewModel;

    [Header("Arms")]
    [Tooltip("Moves your shoulders from where the Keeper's really are (m: right, up, forward). More forward = more bend in the elbow.")]
    [SerializeField] private Vector3 shoulderOffset = new Vector3(0f, -0.02f, 0.05f);
    [Tooltip("Which way your elbow points, from the shoulder (right, up, forward).")]
    [SerializeField] private Vector3 elbowDirection = new Vector3(0.6f, -0.8f, -0.3f);
    [Tooltip("Share of the hand's turn the forearm takes (0–1), so the wrist doesn't twist like a sweet wrapper.")]
    [SerializeField, Range(0f, 1f)] private float forearmTwist = 0.5f;
    [Tooltip("Hands and item are drawn this much smaller AND this much closer to your eyes. They look the same, but nothing " +
             "can get between them and you. Lower = safer against walls; too low and the camera's Near clip cuts into them.")]
    [SerializeField, Range(0.2f, 1f)] private float drawScale = 0.4f;

    [Header("Movement")]
    [Tooltip("Strength of all the hand movement (look sway, walking bob, landing dip). 0 = still hands, for players who get motion sick.")]
    [SerializeField, Range(0f, 2f)] private float viewMotion = 1f;
    [Tooltip("Seconds for the hands to come up when you switch to an item (and to go down when you swim or climb).")]
    [SerializeField] private float raiseTime = 0.25f;
    [Header("At the helm")]
    [Tooltip("Which way your elbows point while steering (right arm; the left uses the mirror).")]
    [SerializeField] private Vector3 wheelElbowDirection = new Vector3(0.6f, -0.8f, -0.3f);
    [Tooltip("Your hands stay on the wheel while it's within this many degrees of the middle of your view.")]
    [SerializeField, Range(20f, 90f)] private float wheelViewAngle = 65f;

    // Tuned by eye; Movement → View Motion scales them all.
    private const float SwayPerDegreePerSecond = 0.012f;   // 300°/s of turning = 3.6° of lag
    private const float MaxSway = 5f;                      // degrees
    private const float SwayFollow = 10f;                  // how fast the lag catches up
    private const float StrideLength = 2.6f;               // m per two steps (matches the Run clip at walk and sprint speed)
    private const float WalkSpeed = 3.5f, SprintSpeed = 4.6f;
    private const float LandSpring = 150f, LandDamping = 14f;

    /// <summary>The middle of your first-person right fist (null until built). PlayerInventory puts your item here.</summary>
    public Transform RightGrip => right?.Grip;
    /// <summary>Where a heavy item sits in your view, between both hands (null until built).</summary>
    public Transform CarryPoint { get; private set; }

    private ArmRig right, left;
    private GameObject rightSide, leftSide;
    private Transform sway, rigRoot;
    private readonly Dictionary<Transform, Transform> clones = new Dictionary<Transform, Transform>();
    private readonly List<Mesh> madeMeshes = new List<Mesh>();
    private KeeperRestPose rest;
    private bool built, failed;

    private ItemData lastItem;
    private float raise, bobPhase, bobWeight, sprint, air, landPos, landVel, lastAirVy, lastYaw, lastPitch;
    private Vector2 lookSway;
    private bool hasLastLook, wasGrounded = true;
    private float steerRaise;
    private Vector3 rigRootRest;   // where the arms sit relative to your eyes (before any helm pull-back)
    private BoatHelm lastHelm;

    private void Reset()
    {
        movement = GetComponent<PlayerMovement>();
        keeper = GetComponent<KeeperAnimator>();
        inventory = GetComponent<PlayerInventory>();
        viewModel = FindChild(transform, "ViewModel");
    }

    private void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (keeper == null) keeper = GetComponent<KeeperAnimator>();
        if (inventory == null) inventory = GetComponent<PlayerInventory>();
        if (viewModel == null) viewModel = FindChild(transform, "ViewModel");
    }

    private void OnDestroy()
    {
        foreach (Mesh m in madeMeshes) if (m != null) Destroy(m);
    }

    private void LateUpdate()
    {
        if (movement == null || !movement.IsOwner || failed) return;
        if (!built && !TryBuild()) return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        // At the helm your view sits a little behind your head: move the arms forward by the same amount, so they still
        // come from your shoulders and reach the wheel.
        Vector3 pull = viewModel.InverseTransformDirection(movement.transform.TransformDirection(Vector3.back * movement.CameraPullBack));
        rigRoot.localPosition = rigRootRest - pull;
        ItemData item = inventory != null ? inventory.HeldItem : null;
        // Swimming or on the ladder (holding a crate: only on the ladder); or your view is on the radar or the map table,
        // so the item doesn't cover it.
        bool away = inventory.IsPutAway || movement.ViewFocused;
        if (item != lastItem)
        {
            if (item != null) raise = 0f;   // a new item comes up from below
            lastItem = item;
        }
        raise = Mathf.MoveTowards(raise, item != null && !away ? 1f : 0f, dt / Mathf.Max(0.01f, raiseTime));
        UpdateMotion(dt);

        // At the helm: both hands on the rim while you look its way.
        BoatHelm helm = BoatHelm.SteeredBy(inventory != null ? inventory.NetworkObject : null);
        if (helm != null) lastHelm = helm;
        bool wheelInView = helm != null && !movement.ViewFocused   // looking at the radar: hands step aside
                           && Vector3.Angle(viewModel.forward, helm.WheelCentre - viewModel.position) < wheelViewAngle;
        steerRaise = Mathf.MoveTowards(steerRaise, wheelInView ? 1f : 0f, dt / Mathf.Max(0.01f, raiseTime));
        if (steerRaise > 0.001f && lastHelm != null && left != null && SteerHands(lastHelm)) return;

        bool show = item != null && raise > 0.001f;
        if (sway.gameObject.activeSelf != show) sway.gameObject.SetActive(show);   // arms + the item in your fist
        if (!show) return;
        bool twoHands = item.heavy && left != null;
        if (weapons == null && item.weapon != null) weapons = GetComponent<PlayerWeapons>();
        bool secondHand = !item.heavy && left != null && weapons != null && weapons.UsesSecondHand(item);   // a two-handed weapon (the axe), or the Revolver being loaded
        if (leftSide.activeSelf != (twoHands || secondHand)) leftSide.SetActive(twoHands || secondHand);

        PlaceSway(raise);
        right.ResetPose();
        Vector3 mirroredElbow = new Vector3(-elbowDirection.x, elbowDirection.y, elbowDirection.z);
        if (twoHands)
        {
            // Both palms on the sides of the item, which sits at Hand Position in your view.
            left.ResetPose();
            CarryPoint.localPosition = item.handPosition;
            CarryPoint.localRotation = Quaternion.Euler(item.handRotation);
            Vector3 g = item.gripOffset;
            right.Solve(CarryPoint.TransformPoint(g), CarryPoint.rotation, right.Upper.position + sway.rotation * elbowDirection, 1f, forearmTwist);
            left.Solve(CarryPoint.TransformPoint(new Vector3(-g.x, g.y, g.z)), CarryPoint.rotation,
                       left.Upper.position + sway.rotation * mirroredElbow, 1f, forearmTwist);
            right.Curl(item.grip, item.thumbWrap);
            left.Curl(item.grip, item.thumbWrap);
            return;
        }
        if (weapons == null) weapons = GetComponent<PlayerWeapons>();
        Vector3 lift = weapons != null ? weapons.LanternLift(item) : Vector3.zero;   // the lantern held up to flare
        if (weapons != null) lift += weapons.HandOffset(item);                        // a blade's swing: the hand reaches out along the arc
        Vector3 gripPos = sway.TransformPoint(item.handPosition + lift);
        Quaternion gripRot = sway.rotation * Quaternion.Euler(item.handRotation);
        if (item.use == ItemUse.Ring) gripRot *= Quaternion.Euler(PlayerInventory.BellSwing(inventory.UseAge), 0f, 0f);   // flick
        if (item.weapon != null)
        {
            if (weapons == null) weapons = GetComponent<PlayerWeapons>();
            if (weapons != null) gripRot *= weapons.HandMotion(item);   // a swing or a gun's kick
        }
        PlayerInteractor me = PlayerInteractor.Local;
        if (item.repair == RepairUse.Hammer && me != null && me.HoldTarget is HullLeak)   // hammering a leak shut
            gripRot *= Quaternion.Euler(0f, 0f, -HullLeak.HammerSwing(me.HeldTime));   // about the fingers' line: the head comes forward
        Vector3 elbow = weapons != null ? weapons.GuardElbow(item, elbowDirection) : elbowDirection;   // out to the side for a cutlass guard
        Vector3 pole = right.Upper.position + sway.rotation * elbow;
        right.Solve(gripPos, gripRot, pole, 1f, forearmTwist);
        if (item.handleRadius > 0f) right.Wrap(item.handleRadius, weapons != null ? weapons.GripClosed(item) : 1f);   // round the handle, stopping on its surface
        else right.Curl(item.grip, item.thumbWrap);
        if (secondHand)
        {
            // The left hand on the handle / fore-end, following the item through every swing (and a shotgun's reload).
            left.ResetPose();
            if (weapons == null) weapons = GetComponent<PlayerWeapons>();
            weapons.SecondHand(item, item.viewScale, out Vector3 at, out Quaternion turn);
            left.HoldSameHandle(right, at, turn, weapons.SecondRadius(item), left.Upper.position + sway.rotation * weapons.SecondElbow(item, mirroredElbow), 1f, forearmTwist);
        }
    }

    // ============ Motion ============
    private void UpdateMotion(float dt)
    {
        // Look sway: the hands lag a little behind fast turns.
        float yaw = movement.transform.eulerAngles.y, pitch = movement.LookPitch;
        if (hasLastLook && dt > 0f)
        {
            Vector2 turnSpeed = new Vector2(Mathf.DeltaAngle(lastYaw, yaw), pitch - lastPitch) / dt;   // degrees per second
            Vector2 target = Vector2.ClampMagnitude(-turnSpeed * SwayPerDegreePerSecond, MaxSway);
            lookSway = Vector2.Lerp(lookSway, target, 1f - Mathf.Exp(-SwayFollow * dt));
        }
        lastYaw = yaw;
        lastPitch = pitch;
        hasLastLook = true;

        // Walking bob, in step with the legs; a bit more and lower while sprinting.
        Vector3 v = movement.Velocity;
        float planar = new Vector2(v.x, v.z).magnitude;
        bool onFoot = movement.IsGrounded && !movement.IsSwimming && !movement.IsClimbing;
        bobWeight = Mathf.MoveTowards(bobWeight, onFoot ? Mathf.Clamp01(planar / WalkSpeed) : 0f, 4f * dt);
        if (onFoot) bobPhase = (bobPhase + dt * planar / StrideLength * Mathf.PI * 2f) % (Mathf.PI * 2f);
        sprint = Mathf.MoveTowards(sprint, onFoot && planar > SprintSpeed ? 1f : 0f, 4f * dt);

        // In the air the hands trail behind (lower going up, higher coming down); landing gives a springy dip.
        float airTarget = movement.IsGrounded ? 0f : Mathf.Clamp(-v.y * 0.004f, -0.03f, 0.03f);
        air = Mathf.Lerp(air, airTarget, 1f - Mathf.Exp(-8f * dt));
        if (movement.IsGrounded && !wasGrounded && lastAirVy < -1.5f) landVel -= Mathf.Min(-lastAirVy, 8f) * 0.05f;
        if (!movement.IsGrounded) lastAirVy = v.y;
        wasGrounded = movement.IsGrounded;
        landVel += (-LandSpring * landPos - LandDamping * landVel) * dt;
        landPos += landVel * dt;
    }

    // The wheel is a real thing out in the world: its grips are drawn at Draw Scale like everything in your hands, and
    // sink below your view as you look away from it. False if the wheel has no grips (then: normal hands).
    private bool SteerHands(BoatHelm helm)
    {
        if (!helm.GetGrip(true, out Vector3 rp, out Quaternion rr, out float rc) || !helm.GetGrip(false, out Vector3 lp, out Quaternion lr, out float lc)) return false;
        if (!sway.gameObject.activeSelf) sway.gameObject.SetActive(true);
        if (!leftSide.activeSelf) leftSide.SetActive(true);
        PlaceSway(steerRaise);
        right.ResetPose();
        left.ResetPose();
        float up = 1f - Mathf.Pow(1f - steerRaise, 3f);
        Vector3 eye = viewModel.position, drop = -viewModel.up * (0.35f * (1f - up));
        Vector3 Drawn(Vector3 world) => eye + (world + drop - eye) * drawScale;
        Vector3 mirrored = new Vector3(-wheelElbowDirection.x, wheelElbowDirection.y, wheelElbowDirection.z);
        // The hands sit back from the handles by the handle's thickness, then the fingers wrap round them (open while a
        // hand moves to the next handle).
        float back = ArmRig.HandleOffset(helm.HandleBarRadius) * drawScale;
        right.Solve(Drawn(rp) - rr * right.PalmLocal * back, rr, right.Upper.position + sway.rotation * wheelElbowDirection, 1f, forearmTwist);
        left.Solve(Drawn(lp) - lr * left.PalmLocal * back, lr, left.Upper.position + sway.rotation * mirrored, 1f, forearmTwist);
        right.Wrap(helm.HandleBarRadius, rc);
        left.Wrap(helm.HandleBarRadius, lc);
        return true;
    }

    // lift: 1 = hands up in view, 0 = lowered out of sight (raising for an item, or for the wheel).
    private void PlaceSway(float lift)
    {
        float m = viewMotion * (weapons != null ? 1f - 0.85f * weapons.AimBlend : 1f);   // aiming down the sights: the gun holds still
        float up = 1f - Mathf.Pow(1f - lift, 3f);                         // eased: fast start, soft stop
        float charge = inventory != null ? inventory.ThrowCharge : 0f;  // holding G: wind up

        float bobX = Mathf.Sin(bobPhase) * 0.010f * bobWeight * (1f + 0.4f * sprint);
        float bobY = (Mathf.Cos(2f * bobPhase) - 1f) * 0.006f * bobWeight * (1f + 0.4f * sprint);
        Vector3 offset = new Vector3(bobX, bobY + air + landPos, 0f) * m
                       + new Vector3(0f, -0.03f * sprint - 0.3f * (1f - up), 0f)
                       + new Vector3(0f, 0.03f, -0.08f) * charge;
        Vector3 euler = new Vector3(lookSway.y, lookSway.x, -lookSway.x * 0.5f) * m
                      + new Vector3(8f * sprint + 35f * (1f - up) - 12f * charge, 0f, 0f);

        sway.localPosition = offset * drawScale;
        sway.localRotation = Quaternion.Euler(euler);
        sway.localScale = Vector3.one * drawScale;
    }

    // ============ Building your arms (once, on your own PC) ============
    private bool TryBuild()
    {
        Animator animator = keeper != null ? keeper.Animator : null;
        if (animator == null || !animator.isHuman || viewModel == null || inventory == null) return false;

        rest = new KeeperRestPose(animator);
        Transform keeperRoot = rest.Root, player = movement.transform;

        sway = new GameObject("Hands").transform;
        sway.SetParent(viewModel, false);
        rigRoot = new GameObject("ArmsRig").transform;
        rigRoot.SetParent(sway, false);
        // Line the copy up so the Keeper's eyes are at the camera, then nudge the shoulders.
        Vector3 eyes = player.InverseTransformPoint(viewModel.position);
        rigRoot.localPosition = player.InverseTransformPoint(keeperRoot.position) - eyes + shoulderOffset;
        rigRootRest = rigRoot.localPosition;
        rigRoot.localRotation = Quaternion.Inverse(player.rotation) * keeperRoot.rotation;

        CarryPoint = new GameObject("CarryPoint").transform;
        CarryPoint.SetParent(sway, false);
        rightSide = BuildArmMeshes(animator, HumanBodyBones.RightUpperArm, "RightArm");
        right = ArmRig.Create(animator, true, rest, CloneBone);
        leftSide = BuildArmMeshes(animator, HumanBodyBones.LeftUpperArm, "LeftArm");   // only for two-handed (heavy) items
        left = leftSide != null ? ArmRig.Create(animator, false, rest, CloneBone) : null;
        if (leftSide == null)
        {
            leftSide = new GameObject("LeftArm (missing)");
            leftSide.transform.SetParent(rigRoot, false);
        }
        leftSide.SetActive(false);
        if (rightSide == null || right == null)
        {
            Debug.LogWarning("[FirstPersonHands] Couldn't cut the arms out of the Keeper (see messages above). Items float in view instead.", this);
            if (sway != null) Destroy(sway.gameObject);
            failed = true;
            return false;
        }
        sway.gameObject.SetActive(false);

        Camera cam = viewModel.GetComponentInParent<Camera>();
        if (cam != null && cam.nearClipPlane > 0.15f * drawScale)
            Debug.LogWarning($"[FirstPersonHands] Camera Near clip is {cam.nearClipPlane} — it will cut your hands. Set it to 0.03 " +
                             "(Base Player → OwnerObjects/Camera → Camera → Clipping Planes → Near).", cam);
        built = true;
        return true;
    }

    // A copy of the Keeper's bone, in the rest pose, inside rigRoot (its parents are copied too, up to the Keeper root).
    private Transform CloneBone(Transform original)
    {
        if (original == null) return null;
        if (original == rest.Root) return rigRoot;
        if (clones.TryGetValue(original, out Transform copy)) return copy;
        Transform parentCopy = original.parent != null ? CloneBone(original.parent) : rigRoot;
        copy = new GameObject(original.name).transform;
        copy.SetParent(parentCopy, false);
        Matrix4x4 local = rest.Of(original.parent).inverse * rest.Of(original);
        copy.localPosition = local.GetColumn(3);
        copy.localRotation = local.rotation;
        clones[original] = copy;
        return copy;
    }

    // One skinned mesh per Keeper mesh that has part of this arm in it (skin, sleeve…), skinned to the copied bones.
    private GameObject BuildArmMeshes(Animator animator, HumanBodyBones upperArmBone, string objectName)
    {
        Transform upperArm = animator.GetBoneTransform(upperArmBone);
        if (upperArm == null) return null;
        var side = new GameObject(objectName);
        side.transform.SetParent(rigRoot, false);
        KeeperLook look = animator.GetComponentInParent<KeeperLook>();
        if (look == null) look = GetComponentInChildren<KeeperLook>(true);

        int made = 0;
        foreach (SkinnedMeshRenderer source in rest.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh cut = CutArm(source, upperArm, out List<int> usedBones, out List<int> usedSubmeshes);
            if (cut == null) continue;
            madeMeshes.Add(cut);

            var part = new GameObject(source.name + "_FirstPerson");
            part.transform.SetParent(side.transform, false);
            Matrix4x4 rootFromMesh = rest.Root.worldToLocalMatrix * source.transform.localToWorldMatrix;
            part.transform.localPosition = rootFromMesh.GetColumn(3);
            part.transform.localRotation = rootFromMesh.rotation;

            var smr = part.AddComponent<SkinnedMeshRenderer>();
            Transform[] sourceBones = source.bones;
            var bones = new Transform[usedBones.Count];
            for (int i = 0; i < bones.Length; i++) bones[i] = CloneBone(sourceBones[usedBones[i]]);
            smr.bones = bones;
            smr.rootBone = CloneBone(upperArm);
            smr.sharedMesh = cut;
            Material[] sourceMats = source.sharedMaterials;
            var mats = new Material[usedSubmeshes.Count];
            for (int i = 0; i < mats.Length; i++) mats[i] = sourceMats[Mathf.Min(usedSubmeshes[i], sourceMats.Length - 1)];
            smr.sharedMaterials = mats;
            smr.updateWhenOffscreen = true;                    // tiny mesh; saves working out bounds for the moving rig
            smr.shadowCastingMode = ShadowCastingMode.Off;     // your real body already casts your shadow
            if (look != null) look.Track(smr);                 // crew colour on the sleeves too
            made++;
        }
        if (made == 0) { Destroy(side); return null; }
        return side;
    }

    // Keeps the triangles that mostly move with this arm (upper arm and everything below it: sleeve, hand, fingers).
    private static Mesh CutArm(SkinnedMeshRenderer source, Transform upperArm, out List<int> usedBones, out List<int> usedSubmeshes)
    {
        usedBones = new List<int>();
        usedSubmeshes = new List<int>();
        Mesh mesh = source.sharedMesh;
        if (mesh == null) return null;
        if (!mesh.isReadable) { Debug.LogWarning($"[FirstPersonHands] Mesh '{mesh.name}' isn't readable."); return null; }
        Transform[] bones = source.bones;
        BoneWeight[] weights = mesh.boneWeights;
        if (weights.Length != mesh.vertexCount || bones.Length == 0) return null;

        var armBone = new bool[bones.Length];
        bool any = false;
        for (int i = 0; i < bones.Length; i++) any |= armBone[i] = bones[i] != null && bones[i].IsChildOf(upperArm);
        if (!any) return null;

        float Share(int index, float w) => index >= 0 && index < armBone.Length && armBone[index] ? w : 0f;
        var keep = new bool[weights.Length];
        for (int v = 0; v < weights.Length; v++)
        {
            BoneWeight w = weights[v];
            keep[v] = Share(w.boneIndex0, w.weight0) + Share(w.boneIndex1, w.weight1) +
                      Share(w.boneIndex2, w.weight2) + Share(w.boneIndex3, w.weight3) >= 0.5f;
        }

        var newIndex = new int[weights.Length];
        for (int v = 0; v < newIndex.Length; v++) newIndex[v] = -1;
        var order = new List<int>();
        var keptTriangles = new List<int[]>();
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
            int[] tris = mesh.GetTriangles(s);
            var kept = new List<int>();
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                if (!keep[tris[t]] || !keep[tris[t + 1]] || !keep[tris[t + 2]]) continue;
                for (int k = 0; k < 3; k++)
                {
                    int v = tris[t + k];
                    if (newIndex[v] < 0) { newIndex[v] = order.Count; order.Add(v); }
                    kept.Add(newIndex[v]);
                }
            }
            if (kept.Count == 0) continue;
            usedSubmeshes.Add(s);
            keptTriangles.Add(kept.ToArray());
        }
        if (order.Count == 0) return null;

        // Only the bones the kept vertices use.
        var boneMap = new Dictionary<int, int>();
        var bonesUsed = usedBones;
        int Map(int old)
        {
            if (!boneMap.TryGetValue(old, out int n)) { n = bonesUsed.Count; boneMap[old] = n; bonesUsed.Add(old); }
            return n;
        }
        var newWeights = new BoneWeight[order.Count];
        for (int i = 0; i < order.Count; i++)
        {
            BoneWeight w = weights[order[i]];
            int first = Map(w.boneIndex0);
            w.boneIndex0 = first;
            w.boneIndex1 = w.weight1 > 0f ? Map(w.boneIndex1) : first;
            w.boneIndex2 = w.weight2 > 0f ? Map(w.boneIndex2) : first;
            w.boneIndex3 = w.weight3 > 0f ? Map(w.boneIndex3) : first;
            newWeights[i] = w;
        }
        Matrix4x4[] bind = mesh.bindposes;
        var newBind = new Matrix4x4[usedBones.Count];
        for (int i = 0; i < newBind.Length; i++) newBind[i] = bind[usedBones[i]];

        var cut = new Mesh { name = mesh.name + "_FirstPerson" };
        if (order.Count > 65000) cut.indexFormat = IndexFormat.UInt32;
        cut.SetVertices(Pick(mesh.vertices, order));
        if (mesh.HasVertexAttribute(VertexAttribute.Normal)) cut.SetNormals(Pick(mesh.normals, order));
        if (mesh.HasVertexAttribute(VertexAttribute.Tangent)) cut.SetTangents(Pick(mesh.tangents, order));
        if (mesh.HasVertexAttribute(VertexAttribute.Color)) cut.SetColors(Pick(mesh.colors, order));
        var uvs = new List<Vector4>();
        for (int ch = 0; ch < 8; ch++)
        {
            if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord0 + ch)) continue;
            mesh.GetUVs(ch, uvs);
            cut.SetUVs(ch, Pick(uvs.ToArray(), order));
        }
        cut.boneWeights = newWeights;
        cut.bindposes = newBind;
        cut.subMeshCount = keptTriangles.Count;
        for (int s = 0; s < keptTriangles.Count; s++) cut.SetTriangles(keptTriangles[s], s);
        cut.RecalculateBounds();
        return cut;
    }

    private static T[] Pick<T>(T[] source, List<int> order)
    {
        var result = new T[order.Count];
        for (int i = 0; i < result.Length; i++) result[i] = source[order[i]];
        return result;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == childName) return t;
        return null;
    }
}
