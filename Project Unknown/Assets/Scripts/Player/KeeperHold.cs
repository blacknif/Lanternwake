// Lanternwake - KeeperHold
// How everyone sees you hold an item: the Keeper's right arm carries it in front of the body (the legs keep walking),
// fingers closed round the handle, tilting a little with where you look; a heavy item (crate) is held low in front with
// both hands on its sides. Runs on every PC from state that is already synced (your held item + the Keeper's
// animation), so nothing extra goes over the network. On your own PC it shapes your shadow. Lets go while swimming or
// climbing. The bell's swing plays off PlayerInventory.UseAge. At the helm both hands hold the wheel's rim instead
// (BoatHelm.GetGrip), turning with it.
using UnityEngine;

// After KeeperAnimator (-50: animation + look bend) and before UniVRM (0: the sleeve/hair physics follow the arm).
[DefaultExecutionOrder(-40)]
public class KeeperHold : MonoBehaviour
{
    private PlayerWeapons weapons;   // found when a weapon is first held
    [Tooltip("Player (KeeperAnimator): the Keeper to pose.")]
    [SerializeField] private KeeperAnimator keeper;
    [Tooltip("Player (PlayerInventory): what this player is holding.")]
    [SerializeField] private PlayerInventory inventory;

    [Header("Carry pose (tune during Play, watching from Player 2)")]
    [Tooltip("Where the right fist is, from the Keeper's head (m: right, up, forward).")]
    [SerializeField] private Vector3 carryPosition = new Vector3(0.18f, -0.4f, 0.28f);
    [Tooltip("Turn of the fist (degrees), before the item's own Hand Rotation. 0,0,0 = upright, knuckles forward.")]
    [SerializeField] private Vector3 carryRotation = Vector3.zero;
    [Tooltip("Which way the elbow points, from the shoulder (right, up, forward). The left arm uses the mirror.")]
    [SerializeField] private Vector3 elbowDirection = new Vector3(0.5f, -0.6f, -0.6f);
    [Tooltip("How much of the player's up/down look the carried item follows (0 = none, 1 = all).")]
    [SerializeField, Range(0f, 1f)] private float followLook = 0.35f;
    [Tooltip("Share of the hand's turn the forearm takes (0–1).")]
    [SerializeField, Range(0f, 1f)] private float forearmTwist = 0.5f;
    [Tooltip("Seconds for the arm to move into / out of the carry pose.")]
    [SerializeField] private float blendTime = 0.2f;

    [Header("Heavy items (both hands)")]
    [Tooltip("Where the middle of a heavy item is, from the Keeper's head (m: right, up, forward).")]
    [SerializeField] private Vector3 heavyCarryPosition = new Vector3(0f, -0.42f, 0.3f);
    [Tooltip("How much of the up/down look a heavy item follows (0–1).")]
    [SerializeField, Range(0f, 1f)] private float heavyFollowLook = 0.15f;
    [Tooltip("Which way the elbows point while carrying (right arm; the left uses the mirror).")]
    [SerializeField] private Vector3 heavyElbowDirection = new Vector3(0.7f, -0.6f, -0.3f);
    [Tooltip("Swimming with a heavy item: where it floats, from the Keeper's head (m) — out in front at the waterline.")]
    [SerializeField] private Vector3 swimCarryPosition = new Vector3(0f, -0.2f, 0.5f);

    [Header("At the helm (both hands on the wheel)")]
    [Tooltip("Which way the elbows point while steering (right arm; the left uses the mirror).")]
    [SerializeField] private Vector3 wheelElbowDirection = new Vector3(0.6f, -0.7f, -0.3f);

    /// <summary>Where a heavy item sits, between both hands (moved every frame). PlayerInventory puts the crate here.</summary>
    public Transform CarryAnchor { get; private set; }

    private ArmRig right, left;
    private Transform head;
    private ItemData lastItem;
    private float weight, steerWeight;
    private BoatHelm lastHelm;

    private void Reset()
    {
        keeper = GetComponent<KeeperAnimator>();
        inventory = GetComponent<PlayerInventory>();
    }

    private void Awake()
    {
        if (keeper == null) keeper = GetComponent<KeeperAnimator>();
        if (inventory == null) inventory = GetComponent<PlayerInventory>();
    }

    private void LateUpdate()
    {
        if (keeper == null || inventory == null) return;
        if (right == null && !TryBuild()) return;

        // At the helm: both hands on the rim (blending in and out), and nothing else this frame.
        BoatHelm helm = BoatHelm.SteeredBy(inventory.NetworkObject);
        if (helm != null) lastHelm = helm;
        steerWeight = Mathf.MoveTowards(steerWeight, helm != null ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, blendTime));
        if (steerWeight > 0f && lastHelm != null && left != null
            && lastHelm.GetGrip(true, out Vector3 rp, out Quaternion rr, out float rc) && lastHelm.GetGrip(false, out Vector3 lp, out Quaternion lr, out float lc))
        {
            Quaternion bodyRot = keeper.Animator.transform.rotation;
            Vector3 mirroredWheel = new Vector3(-wheelElbowDirection.x, wheelElbowDirection.y, wheelElbowDirection.z);
            float back = ArmRig.HandleOffset(lastHelm.HandleBarRadius);   // hands sit back by the handle's thickness
            right.Solve(rp - rr * right.PalmLocal * back, rr, right.Upper.position + bodyRot * wheelElbowDirection, steerWeight, forearmTwist);
            left.Solve(lp - lr * left.PalmLocal * back, lr, left.Upper.position + bodyRot * mirroredWheel, steerWeight, forearmTwist);
            right.Wrap(lastHelm.HandleBarRadius, rc * steerWeight);   // fingers round the handle; open while a hand moves
            left.Wrap(lastHelm.HandleBarRadius, lc * steerWeight);
            return;
        }

        ItemData item = inventory.HeldItem;
        if (item != null && item != lastItem)
        {
            if (lastItem != null && lastItem.heavy != item.heavy) weight = 0f;   // one hand ↔ two hands: start the pose afresh
            lastItem = item;                                                     // kept while the arms let go
        }
        bool holding = item != null && !inventory.IsPutAway;
        weight = Mathf.MoveTowards(weight, holding ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, blendTime));
        if (weight <= 0f || lastItem == null) return;

        Transform body = keeper.Animator.transform;
        if (lastItem.heavy && left != null)
        {
            bool swimming = keeper.IsSwimming;   // hanging on to it in the water: out in front, level
            Quaternion frame = body.rotation * Quaternion.Euler(swimming ? 0f : keeper.LookPitch * heavyFollowLook, 0f, 0f);
            CarryAnchor.SetPositionAndRotation(head.position + frame * (swimming ? swimCarryPosition : heavyCarryPosition), frame);
            Vector3 g = lastItem.gripOffset;
            Vector3 mirrored = new Vector3(-heavyElbowDirection.x, heavyElbowDirection.y, heavyElbowDirection.z);
            right.Solve(CarryAnchor.TransformPoint(g), frame, right.Upper.position + body.rotation * heavyElbowDirection, weight, forearmTwist);
            left.Solve(CarryAnchor.TransformPoint(new Vector3(-g.x, g.y, g.z)), frame, left.Upper.position + body.rotation * mirrored, weight, forearmTwist);
            right.Curl(lastItem.grip * weight, lastItem.thumbWrap);
            left.Curl(lastItem.grip * weight, lastItem.thumbWrap);
            return;
        }

        Quaternion look = body.rotation * Quaternion.Euler(keeper.LookPitch * followLook, 0f, 0f);
        if (weapons == null) weapons = GetComponent<PlayerWeapons>();
        Vector3 lift = weapons != null ? weapons.LanternLift(lastItem) : Vector3.zero;   // crewmates see it held up as it flares
        if (weapons != null) lift += weapons.HandOffset(lastItem);                        // and a blade's swing reach out
        Vector3 gripPos = head.position + look * (carryPosition + lift);
        Quaternion gripRot = look * Quaternion.Euler(carryRotation) * Quaternion.Euler(lastItem.handRotation);
        if (lastItem.use == ItemUse.Ring) gripRot *= Quaternion.Euler(PlayerInventory.BellSwing(inventory.UseAge), 0f, 0f);
        if (lastItem.weapon != null)
        {
            if (weapons == null) weapons = GetComponent<PlayerWeapons>();
            if (weapons != null) gripRot *= weapons.HandMotion(lastItem);   // crewmates see your swing / kick too
        }
        Vector3 elbow = weapons != null ? weapons.GuardElbow(lastItem, elbowDirection) : elbowDirection;   // crewmates see the guard's elbow too
        Vector3 pole = right.Upper.position + body.rotation * elbow;
        right.Solve(gripPos, gripRot, pole, weight, forearmTwist);
        if (lastItem.handleRadius > 0f) right.Wrap(lastItem.handleRadius, weight * (weapons != null ? weapons.GripClosed(lastItem) : 1f));   // round the handle, on its surface
        else right.Curl(lastItem.grip * weight, lastItem.thumbWrap);
        if (left != null && weapons != null && weapons.UsesSecondHand(lastItem))   // a two-handed weapon, or the Revolver being loaded
        {
            // A two-handed weapon (the axe): the left hand along the handle from the right, so crewmates see both hands on it.
            weapons.SecondHand(lastItem, 1f, out Vector3 at, out Quaternion turn);
            Vector3 mirroredElbow = new Vector3(-elbowDirection.x, elbowDirection.y, elbowDirection.z);
            left.HoldSameHandle(right, at, turn, weapons.SecondRadius(lastItem), left.Upper.position + body.rotation * weapons.SecondElbow(lastItem, mirroredElbow), weight, forearmTwist);
        }
    }

    private bool TryBuild()
    {
        Animator animator = keeper.Animator;
        if (animator == null || !animator.isHuman || keeper.RightHandSocket == null || keeper.RestPose == null) return false;
        head = animator.GetBoneTransform(HumanBodyBones.Head);
        if (head == null) return false;
        right = ArmRig.Create(animator, true, keeper.RestPose, null, keeper.RightHandSocket);   // same grip point the item hangs on
        left = ArmRig.Create(animator, false, keeper.RestPose, null, keeper.LeftHandSocket);
        CarryAnchor = new GameObject("CarryAnchor").transform;
        CarryAnchor.SetParent(animator.transform, false);
        return right != null;
    }
}
