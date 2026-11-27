// Lanternwake - KeeperAnimator
// Feeds the Keeper's Animator from your own movement; FishNet's NetworkAnimator then plays the same on everyone else's screen.
using FishNet.Component.Animating;
using UnityEngine;

// Runs before UniVRM's Vrm10Instance (order 0), so the hair/coat physics see the arms where we finally put them.
[DefaultExecutionOrder(-50)]
public class KeeperAnimator : MonoBehaviour
{
    [Tooltip("Player (PlayerMovement) — where speed, jumping, swimming and climbing come from.")]
    [SerializeField] private PlayerMovement movement;
    [Tooltip("Player/Body/Keeper (its Animator).")]
    [SerializeField] private Animator animator;
    [Tooltip("The NetworkAnimator on Player — sends triggers (Jump) to the other players.")]
    [SerializeField] private NetworkAnimator networkAnimator;
    [Tooltip("Seconds to ease the Speed value, so walk/jog/run blend smoothly instead of snapping.")]
    [SerializeField] private float speedDamp = 0.1f;
    [Tooltip("You must fall faster than this (m/s, negative = down) before the falling pose plays — skips tiny drops like steps.")]
    [SerializeField] private float fallThreshold = -3f;
    [Tooltip("Tilts the Keeper while on a ladder (degrees). + leans the top of the body toward the ladder, − away. " +
             "Try values during Play and keep the one that looks upright against the rungs.")]
    [SerializeField, Range(-30f, 30f)] private float climbLean = 0f;
    [Tooltip("Swings both arms out from the body (degrees), so the hands clear the coat. Off on the ladder and in the water.")]
    [SerializeField, Range(0f, 30f)] private float armSpread = 10f;

    [Header("Looking up/down (seen by everyone)")]
    [Tooltip("Share of your up/down look taken by each bone, from the waist up. They add up to 1, so the head points exactly " +
             "where you look. The Keeper's rig has no upper chest: Spine → Chest → Neck → Head.")]
    [SerializeField, Range(0f, 1f)] private float spineShare = 0.15f;
    [SerializeField, Range(0f, 1f)] private float chestShare = 0.2f, neckShare = 0.25f, headShare = 0.4f;

    [Header("Feet and arms")]
    [Tooltip("Lowers the Keeper while walking/running on the ground (m, negative = down). Walk/Run start mid-stride, so their " +
             "feet sit ~0.7–1.4 cm high (measured 15 Nov). Tune by eye from another player's view; 0 = off.")]
    [SerializeField, Range(-0.08f, 0.04f)] private float movingGroundOffset = -0.012f;
    [Tooltip("Logs landings and animation switches to the Console (tracking down foot sliding). Leave off normally.")]
    [SerializeField] private bool debugLog;

    [Header("Downed")]
    [Tooltip("Downed in the water, the lying Keeper is raised this much (m) so it floats on its back at the surface. " +
             "Swimmers' feet hang ~1.05 m under the water, and the lying clip has its back 0.1 m above them.")]
    [SerializeField, Range(0f, 1.5f)] private float downedFloatLift = 0.85f;

    private float currentLean, armWeight = 1f, baseKeeperY, currentDrop, currentLift;
    private bool hasDowned;   // the controller has the Downed parameter (after Set Up Keeper Animations, 23 Nov)
    private const float WalkClipSpeed = 1.33f;   // m/s: from here up the walk/run clips are fully playing (see KeeperAnimationSetup)
    private Transform leftUpperArm, rightUpperArm, spine, chest, neck, head;

    /// <summary>The middle of each closed fist, moving with the Keeper's real hands: held items hang here. Y = out of the
    /// thumb side (along the handle), Z = where the fingers point (see ArmRig.Grip).</summary>
    public Transform RightHandSocket { get; private set; }
    public Transform LeftHandSocket { get; private set; }
    /// <summary>Player/Body/Keeper's Animator.</summary>
    public Animator Animator => animator;
    /// <summary>The Keeper's T-pose, for arm posing (KeeperHold, FirstPersonHands).</summary>
    public KeeperRestPose RestPose { get; private set; }
    /// <summary>Swimming, on the ladder or downed (synced, so true on every PC): the hands can't hold an item.</summary>
    public bool HandsBusy => animator != null && (animator.GetBool(ClimbingId) || animator.GetBool(SwimmingId) || IsDowned);
    /// <summary>Downed, waiting for a crewmate (synced).</summary>
    public bool IsDowned => hasDowned && animator != null && animator.GetBool(DownedId);
    /// <summary>How far the lying Keeper is raised right now (m): floating at the surface when downed in the water.</summary>
    public float DownedLift => currentLift;
    /// <summary>Swimming (synced).</summary>
    public bool IsSwimming => animator != null && animator.GetBool(SwimmingId);
    /// <summary>Hands on the ladder rungs (synced).</summary>
    public bool OnLadder => animator != null && animator.GetBool(ClimbingId);
    /// <summary>The synced up/down look (degrees, + = down).</summary>
    public float LookPitch => animator != null ? animator.GetFloat(LookPitchId) : 0f;
    private int lastStateHash, lastNextHash;
    private bool lastGrounded = true;
    private static readonly string[] StateNames = { "Locomotion", "Jump", "Fall", "Swim", "Climb", "Downed" };

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int FallingId = Animator.StringToHash("Falling");
    private static readonly int SwimmingId = Animator.StringToHash("Swimming");
    private static readonly int ClimbingId = Animator.StringToHash("Climbing");
    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int LookPitchId = Animator.StringToHash("LookPitch");
    private static readonly int DownedId = Animator.StringToHash("Downed");

    private void Start()
    {
        if (animator != null) baseKeeperY = animator.transform.localPosition.y;   // Body/Keeper's own offset (-0.04 for the skin width)
        if (animator != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.nameHash == DownedId) hasDowned = true;
        if (animator != null && !hasDowned)
            Debug.LogWarning("[KeeperAnimator] Keeper.controller has no 'Downed' yet: run Lanternwake → Art → Set Up Keeper Animations.");
        if (animator != null && animator.isHuman)
        {
            leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            // Children of the hand bones, in the middle of the fist. On every PC, so everyone sees an item in your hand.
            RestPose = new KeeperRestPose(animator);
            RightHandSocket = ArmRig.MakeGrip(animator, true, RestPose, "RightHandSocket");
            LeftHandSocket = ArmRig.MakeGrip(animator, false, RestPose, "LeftHandSocket");
        }
    }

    // After the Animator has posed the Keeper this frame. Every PC does this to its own copy (purely visual), and the
    // Animator rewrites these bones every frame, so nothing adds up.
    private void LateUpdate()
    {
        if (animator == null) return;

        // Look up/down: bend spine, chest, neck and head together, using the synced LookPitch, so crewmates see where
        // you look. On a ladder only the neck and head turn (the hands are on the rungs). Positive = looking down.
        float pitch = IsDowned ? 0f : animator.GetFloat(LookPitchId);   // lying down: no bending the spine about
        bool onLadder = animator.GetBool(ClimbingId);
        Vector3 right = animator.transform.right;
        Bend(spine, onLadder ? 0f : pitch * spineShare, right);
        Bend(chest, onLadder ? 0f : pitch * chestShare, right);
        Bend(neck, pitch * neckShare, right);
        Bend(head, pitch * headShare, right);

        // Arms out a little, so the hands clear the coat.
        if (leftUpperArm == null || rightUpperArm == null) return;
        bool armsBusy = HandsBusy;   // hands on rungs / swim strokes / lying down
        armWeight = Mathf.MoveTowards(armWeight, armsBusy ? 0f : 1f, 4f * Time.deltaTime);
        float angle = armSpread * armWeight;
        if (angle <= 0.01f) return;
        Vector3 forward = animator.transform.forward;
        leftUpperArm.rotation = Quaternion.AngleAxis(-angle, forward) * leftUpperArm.rotation;    // left hand out to the left
        rightUpperArm.rotation = Quaternion.AngleAxis(angle, forward) * rightUpperArm.rotation;   // right hand out to the right
    }

    private static void Bend(Transform bone, float degrees, Vector3 axis)
    {
        if (bone != null && Mathf.Abs(degrees) > 0.01f) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
    }

    private void OnEnable() => movement.Jumped += OnJumped;
    private void OnDisable() => movement.Jumped -= OnJumped;

    private void Update()
    {
        if (animator == null) return;

        // Ladder lean: on every PC, because "Climbing" is synced by the NetworkAnimator, so crewmates see it too.
        float targetLean = animator.GetBool(ClimbingId) ? climbLean : 0f;
        currentLean = Mathf.MoveTowards(currentLean, targetLean, 90f * Time.deltaTime);
        animator.transform.localRotation = Quaternion.Euler(currentLean, 0f, 0f);

        // Moving on the ground: sink the Keeper the last centimetre or so (every PC: Speed/Grounded are synced).
        bool onFoot = animator.GetBool(GroundedId) && !animator.GetBool(SwimmingId) && !animator.GetBool(ClimbingId);
        float moving = onFoot ? Mathf.Clamp01(animator.GetFloat(SpeedId) / WalkClipSpeed) : 0f;
        currentDrop = Mathf.MoveTowards(currentDrop, movingGroundOffset * moving, 0.2f * Time.deltaTime);   // eases, no pop
        // Downed in the water: float on your back at the surface (the player's feet stay where swimmers' feet are).
        float lift = IsDowned && animator.GetBool(SwimmingId) ? downedFloatLift : 0f;
        currentLift = Mathf.MoveTowards(currentLift, lift, 1.5f * Time.deltaTime);
        Vector3 local = animator.transform.localPosition;
        local.y = baseKeeperY + currentDrop + currentLift;
        animator.transform.localPosition = local;

        if (debugLog) LogDebug();

        // Only your own PC decides your animation. Everyone else's copy of you is driven by the NetworkAnimator.
        if (!movement.IsOwner) return;

        Vector3 v = movement.Velocity;               // your own walking/swimming speed — the boat's motion isn't in it
        float planar = new Vector2(v.x, v.z).magnitude;
        animator.SetFloat(SpeedId, planar, speedDamp, Time.deltaTime);
        animator.SetBool(GroundedId, movement.IsGrounded);
        animator.SetBool(FallingId, !movement.IsGrounded && v.y < fallThreshold);
        animator.SetBool(SwimmingId, movement.IsSwimming);
        animator.SetBool(ClimbingId, movement.IsOnLadder);   // off while stepping over the rail: the legs walk
        animator.SetFloat(LookPitchId, movement.LookPitch);   // synced, so every PC bends your neck/head the same way
        if (hasDowned) animator.SetBool(DownedId, movement.IsDowned);
    }

    // Debug: one Console line per landing / take-off and per animation switch, for your own Keeper ("own") and for
    // other players' Keepers on your screen ("other"), with the time, so they can be lined up.
    private void LogDebug()
    {
        string who = movement.IsOwner ? "own" : "other";
        bool grounded = animator.GetBool(GroundedId);
        float speed = animator.GetFloat(SpeedId);
        if (grounded != lastGrounded)
        {
            Debug.Log($"[KeeperAnim:{who}] t={Time.time:F2}  {(grounded ? "LANDED" : "left the ground")}  speed={speed:F2}");
            lastGrounded = grounded;
        }
        AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
        int next = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0).shortNameHash : 0;
        if (next != 0 && next != lastNextHash)
            Debug.Log($"[KeeperAnim:{who}] t={Time.time:F2}  starting {Name(now.shortNameHash)} -> {Name(next)} (at {now.normalizedTime:F2} of the clip)  grounded={grounded} speed={speed:F2}");
        if (now.shortNameHash != lastStateHash)
            Debug.Log($"[KeeperAnim:{who}] t={Time.time:F2}  now in {Name(now.shortNameHash)}  grounded={grounded} speed={speed:F2}");
        lastNextHash = next;
        lastStateHash = now.shortNameHash;
    }

    private static string Name(int hash)
    {
        foreach (string n in StateNames) if (Animator.StringToHash(n) == hash) return n;
        return hash.ToString();
    }

    // Triggers must go through the NetworkAnimator, or only you would see the jump.
    private void OnJumped()
    {
        if (networkAnimator != null) networkAnimator.SetTrigger(JumpId);
        else if (animator != null) animator.SetTrigger(JumpId);
    }
}
