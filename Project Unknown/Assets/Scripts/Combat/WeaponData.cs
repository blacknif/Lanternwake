// Lanternwake - WeaponData
// One kind of weapon: how hard it hits, how fast it fires, its ammo and magazine, and how its shot flies. An item
// becomes a weapon by pointing its ItemData's Weapon field at one of these, so a new gun (pistol, Uzi...) is a new
// WeaponData + item, not new code. Guns fire projectiles (HarpoonFlight); melee weapons swing (Magazine Size 0).
// Lanternwake → Combat → Create Harpoon Gun makes the Harpoon Gun's and the Repair Hammer's.
using UnityEngine;

/// <summary>How a gun that loads one at a time is loaded: broken open (the shotgun), or through a gate in its side (the lever rifle).</summary>
public enum ShellLoad { BreakOpen, LoadingGate, TopBreak }

[CreateAssetMenu(menuName = "Lanternwake/Weapon", fileName = "NewWeapon")]
public class WeaponData : ScriptableObject
{
    [Tooltip("What a kill with it counts as (sets what the creature's parts are worth).")]
    public KillType killType = KillType.Harpoon;
    [Tooltip("Damage per hit. A creature's health is in the same units (an eel might take 3 harpoons).")]
    [Min(0f)] public float damage = 1f;
    [Tooltip("Seconds between shots or swings.")]
    [Min(0.02f)] public float shotInterval = 0.5f;
    [Tooltip("Hold left mouse to keep firing (an Uzi). Off = one shot per click.")]
    public bool automatic;

    [Header("Ammo (guns)")]
    [Tooltip("Shots in one load. 0 = a melee weapon: no ammo, it swings.")]
    [Min(0)] public int magazineSize = 1;
    [Tooltip("Seconds to load again. An empty magazine reloads by itself; R reloads early.")]
    [Min(0f)] public float reloadSeconds = 1.2f;
    [Tooltip("Most shots you can carry, loaded ones included (the number on the hotbar). Boxes of rounds from the shop fill it to this.")]
    [Min(0)] public int maxAmmo = 6;
    [Tooltip("Load one shell at a time (a break-open shotgun): it opens, each shell goes in by hand, then it snaps shut. " +
             "Click while it's loading to stop after the shell in your hand. (Reload Seconds isn't used then.)")]
    public bool reloadPerShell;
    [Tooltip("Shell by shell: how it's loaded. Break Open = the barrels drop (CoachGun); Loading Gate = rounds pushed in through its side, a work of the lever after if it was empty (LeverRifle); Top Break = a revolver tipped open, the left hand loading each chamber (RevolverLooks).")]
    public ShellLoad shellLoad;
    [Tooltip("A lever action: the lever swings down and up after every shot and a spent case flies out (LeverRifle).")]
    public bool leverAction;
    [Tooltip("Shell by shell: seconds to break it open (the spent shells fly out).")]
    [Min(0.05f)] public float openSeconds = 0.35f;
    [Tooltip("Shell by shell: seconds for each shell, from the pocket into the chamber.")]
    [Min(0.05f)] public float shellSeconds = 0.55f;
    [Tooltip("Shell by shell: seconds to snap it shut.")]
    [Min(0.05f)] public float closeSeconds = 0.25f;

    [Header("Projectile (guns)")]
    [Tooltip("How fast the shot leaves the gun (m/s).")]
    [Min(1f)] public float projectileSpeed = 40f;
    [Tooltip("How fast it drops (m/s²). 9.8 = real gravity; lower = flatter.")]
    [Min(0f)] public float projectileGravity = 3f;
    [Tooltip("It's gone after flying this far (m).")]
    [Min(1f)] public float range = 80f;
    [Tooltip("Under water it slows fast and stops after this far (m).")]
    [Min(0f)] public float underwaterRange = 6f;
    [Tooltip("Shots from the hip wander this far from where you aim (degrees). Aiming down the sights: dead on.")]
    [Min(0f)] public float hipSpreadDegrees;

    [Header("Aim down the sights (hold right mouse: a gun)")]
    public bool aimDownSights;
    [Tooltip("Where the gun is held while aiming (view metres: right, up, forward): its sights on the middle of your view.")]
    public Vector3 aimHandPosition = new Vector3(0f, -0.088f, 0.24f);
    [Tooltip("How far the muzzle is tipped up while aiming (degrees), so the front sight sits in the rear one.")]
    public float aimPitch;
    [Tooltip("How much the view zooms in while aiming (1 = not at all).")]
    [Min(1f)] public float aimZoom = 1.4f;
    [Tooltip("Share of walking speed while aiming.")]
    [Range(0.2f, 1f)] public float aimWalk = 0.6f;

    [Header("Shots")]
    [Tooltip("Shots that leave the gun at once (a shotgun's pellets). Each one does Damage.")]
    [Min(1)] public int pellets = 1;
    [Tooltip("How far the pellets spread out from where you aim (degrees).")]
    [Min(0f)] public float spreadDegrees;
    [Tooltip("What flies (pointing along its Z). Empty = a plain thin rod.")]
    public GameObject projectileModel;
    [Tooltip("The round your left hand loads: children \"Case\" and \"Bullet\", its base at the pivot, pointing along Z. A spent one is just the Case. Empty = plain shapes.")]
    public GameObject roundModel;
    [Tooltip("Seconds a shot stays stuck in what it hit.")]
    [Min(0f)] public float stickSeconds = 10f;

    [Header("Effects")]
    [Tooltip("How big the fire and smoke of a shot are. 1 = made for this gun.")]
    [Range(0.3f, 2.5f)] public float shotSize = 1f;
    [Tooltip("How much smoke a shot leaves. 1 = made for this gun, 0 = none.")]
    [Range(0f, 3f)] public float shotSmoke = 1f;

    [Header("Rope (the harpoon)")]
    [Tooltip("The shot stays tied to the gun by a rope: hit a creature and it's hooked (hold left mouse to reel it in, " +
             "right mouse to let go); a miss reels back by itself. No ammo: the one harpoon comes back.")]
    public bool tethered;
    [Tooltip("Longest the rope reaches (m). The harpoon comes back past this, and a hooked creature can't swim further.")]
    [Min(2f)] public float ropeLength = 25f;
    [Tooltip("How fast holding left mouse reels a hooked creature in (m/s).")]
    [Min(0.1f)] public float reelSpeed = 5f;
    [Tooltip("How fast the harpoon flies back to the gun after a miss or letting go (m/s).")]
    [Min(1f)] public float returnSpeed = 35f;

    [Header("Melee")]
    [Tooltip("How far in front of your eyes a swing reaches (m).")]
    [Min(0.1f)] public float meleeRange = 1.8f;
    [Tooltip("How wide the swing is (m): bigger = easier to land.")]
    [Min(0.05f)] public float meleeRadius = 0.35f;
    [Tooltip("Swings in a row for a blade: 3 = swipe left, swipe right, stab, then again. 0 or 1 = one plain swing (the hammer).")]
    [Min(0)] public int comboLength;
    [Tooltip("The last swing of the combo (the stab) hits this many times harder.")]
    [Min(1f)] public float finisherMultiplier = 2f;
    [Tooltip("Stop swinging this long (s) and the combo starts again from the first swipe.")]
    [Min(0.1f)] public float comboResetSeconds = 0.8f;

    [Header("Charged chop (hold left mouse: an axe)")]
    [Tooltip("Two-handed: the left hand holds the handle this far (m, along the item) from the right fist, and follows it: " +
             "below it if negative (the axe: left hand at the end of the haft). 0 = one hand.")]
    public float secondHandAlong;
    [Tooltip("Two-handed: where the left hand holds, in the item's own space (m), e.g. a shotgun's fore-end. Used when Second Hand Along is 0.")]
    public Vector3 secondHandPoint;
    [Tooltip("How the left hand is turned there (degrees, in the item's space; the handle runs along the hand's Y, the palm faces its X).")]
    public Vector3 secondHandTurn;
    [Tooltip("Hold left mouse this long (s) to raise it all the way for a full-power chop; let go to chop. 0 = not an axe.")]
    [Min(0f)] public float chargeSeconds;
    [Tooltip("Share of Damage a quick tap does (a full charge does all of it).")]
    [Range(0f, 1f)] public float tapShare = 0.5f;
    [Tooltip("How long the chop takes, from the top to back in the hand (s).")]
    [Min(0.1f)] public float chopSeconds = 0.5f;
    [Tooltip("A full-power chop shoves the creature back this far (m).")]
    [Min(0f)] public float shoveDistance = 1.5f;

    [Header("Parry (hold right mouse: a cutlass)")]
    [Tooltip("Right mouse holds the blade up across you: a block. Only for blades with a combo.")]
    public bool canParry;
    [Tooltip("A hit this soon (s) after you raise the guard is a perfect parry: no damage, and the creature is stunned.")]
    [Min(0f)] public float parryWindow = 0.3f;
    [Tooltip("How long a perfect parry stuns the creature (s).")]
    [Min(0f)] public float parryStunSeconds = 2f;
    [Tooltip("Share of a hit you still take when you block it, but not in time for a perfect parry.")]
    [Range(0f, 1f)] public float blockShare = 0.5f;
    [Tooltip("Your first swing this soon (s) after a perfect parry is a riposte...")]
    [Min(0f)] public float riposteSeconds = 1f;
    [Tooltip("...and hits this many times harder.")]
    [Min(1f)] public float riposteMultiplier = 2f;
    [Tooltip("Guard pose: how far the hand moves from where it's held (view metres: right, up, forward). Can be changed while playing.")]
    public Vector3 guardHandMove = new Vector3(0.25f, 0.17f, 0.1f);   // Jovan's tuned pose (21 Dec)
    [Tooltip("Guard pose: how the blade tilts in the hand (degrees). Z = tip leaning left (0 straight up), X = tip leaning forward. Can be changed while playing.")]
    public Vector3 guardBladeAngle = new Vector3(15f, 0f, 40f);
    [Tooltip("Guard pose: which way the elbow points (view: right, up, forward). Bigger X = the arm out to the right. Can be changed while playing.")]
    public Vector3 guardElbow = new Vector3(1f, -0.15f, 0f);
    [Tooltip("A quick twirl in the hand when you take it out (looks only).")]
    public bool drawFlourish;

    [Header("Gun feel")]
    [Tooltip("How far each shot kicks your view up (degrees); it settles back by itself. 0 = no kick (the harpoon).")]
    [Min(0f)] public float recoilDegrees;

    [Header("Sounds (empty = silent)")]
    public AudioClip fireSound;
    public AudioClip hitSound;

    /// <summary>Fires something (a gun or the harpoon), rather than swinging.</summary>
    public bool IsGun => magazineSize > 0 || tethered;
    /// <summary>Damage per hit; a harpoon's goes up with the crew's Harpoon upgrade (BoatUpgrades).</summary>
    public float HitDamage => tethered ? BoatUpgrades.HarpoonDamage(damage) : damage;
    /// <summary>The rope's length and reel speed, with the crew's Harpoon upgrade.</summary>
    public float Rope => tethered ? BoatUpgrades.HarpoonRope(ropeLength) : ropeLength;
    public float Reel => tethered ? BoatUpgrades.HarpoonReel(reelSpeed) : reelSpeed;
    /// <summary>Uses up shots (the hotbar number; refilled by boxes of rounds from the shop). The harpoon on its rope doesn't.</summary>
    public bool UsesAmmo => magazineSize > 0 && !tethered;

    /// <summary>A freshly bought, found or refilled weapon: all ammo, a full magazine.</summary>
    public int FullAmmo => UsesAmmo ? maxAmmo : 0;
    public int FullLoad => UsesAmmo ? Mathf.Min(magazineSize, maxAmmo) : 0;

    /// <summary>A blade with a combo (knife, cutlass), rather than one plain swing.</summary>
    public bool IsCombo => !IsGun && comboLength > 1;
    /// <summary>Has a pull-out and an inspect (F): see WeaponShow.</summary>
    public bool CanInspect => WeaponShow.For(this) != null;
    /// <summary>Held in both hands (the axe, the shotgun).</summary>
    public bool HasSecondHand => secondHandAlong != 0f || secondHandPoint != Vector3.zero;

    /// <summary>Which way pellet i of a shot flies: the first straight where you aim, the rest in a ring round it (every
    /// other one a little closer in). The same pattern on every PC, so everyone sees the same spread.</summary>
    public Vector3 PelletDirection(Vector3 aim, int i)
    {
        if (pellets <= 1 || i == 0 || spreadDegrees <= 0f) return aim;
        float a = (i - 1) * Mathf.PI * 2f / (pellets - 1);
        float r = spreadDegrees * (i % 2 == 0 ? 1f : 0.6f);
        return Quaternion.LookRotation(aim) * (Quaternion.Euler(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0f) * Vector3.forward);
    }
    /// <summary>An axe: hold to raise it, let go to chop.</summary>
    public bool IsCharged => !IsGun && !IsCombo && chargeSeconds > 0f;
    /// <summary>How long after letting go an axe's chop lands (s): as the head comes down in front of you.</summary>
    public float ChopHitDelay => chopSeconds * 0.3f;

    // The axe raised: the hand goes up and back over your shoulder, the head tipped back behind you. k = 0..1 (it rises
    // at the charge's pace, so how high it is shows how hard the chop will be). rest = how it's held when idle (its Hand
    // Rotation, e.g. the axe across your view): turns here are whole poses, blended from and back to rest, so the
    // raise and chop come out the same however it's held.
    private static readonly Vector3 RaisedHand = new Vector3(-0.08f, 0.36f, -0.14f), ChopHand = new Vector3(-0.1f, -0.04f, 0.38f);
    private static readonly Quaternion RaisedTurn = Quaternion.Euler(-75f, 0f, 12f), ChopTurn = Quaternion.Euler(88f, 0f, 0f);
    public void RaisePose(float k, Quaternion rest, out Vector3 offset, out Quaternion turn)
    {
        k = Smooth(k);
        offset = RaisedHand * k;
        turn = Quaternion.Slerp(rest, RaisedTurn, k);
    }

    /// <summary>The chop this long after letting go: down hard from wherever it was raised to, out in front with the
    /// head forward and down, a short stop at the bottom, then back to the hold.</summary>
    public void ChopPose(float age, float charge, Quaternion rest, out Vector3 offset, out Quaternion turn)
    {
        offset = Vector3.zero;
        turn = rest;
        if (age < 0f || age >= chopSeconds) return;
        float t = age / chopSeconds;
        RaisePose(Mathf.Max(charge, 0.35f), rest, out Vector3 top, out Quaternion topTurn);   // even a tap lifts it a little
        const float down = 0.3f, hold = 0.5f;
        if (t < down)
        {
            float k = t / down;
            k *= k;                                                   // speeding up all the way down
            offset = Vector3.Lerp(top, ChopHand, k);
            turn = Quaternion.Slerp(topTurn, ChopTurn, k);
        }
        else if (t < hold) { offset = ChopHand; turn = ChopTurn; }   // buried for a moment
        else
        {
            float k = Smooth((t - hold) / (1f - hold));
            offset = Vector3.Lerp(ChopHand, Vector3.zero, k);
            turn = Quaternion.Slerp(ChopTurn, rest, k);
        }
    }
    /// <summary>This swing of the combo is its last, harder one (the stab).</summary>
    public bool IsFinisher(int step) => IsCombo && step % comboLength == comboLength - 1;
    /// <summary>How long this swing of the combo takes (the stab a little longer).</summary>
    public float SwingSeconds(int step) => shotInterval * (IsFinisher(step) ? 1.4f : 1f);

    // How a blade's swing is split up (fractions of the swing): a long wind-up you can see coming, a short fast cut,
    // then the recovery. The hit lands a little way into the cut, when the blade is sweeping through the middle.
    private const float SwingWindUp = 0.38f, SwingCutEnd = 0.62f;
    /// <summary>How long after the click a blade's swing actually lands (s): as the blade cuts through.</summary>
    public float HitDelay(int step) => SwingSeconds(step) * (SwingWindUp + 0.2f * (SwingCutEnd - SwingWindUp));
    /// <summary>The blade is really cutting (when its streak of light shows), not winding up or coming back.</summary>
    public bool Cutting(float age, int step)
    {
        if (IsCharged) return age > ChopHitDelay * 0.35f && age < ChopHitDelay + 0.03f;
        float t = age / SwingSeconds(step);
        return IsCombo && t > SwingWindUp - 0.02f && t < SwingCutEnd + 0.04f;
    }
    /// <summary>Which way a swipe cuts: +1 right-to-left (the first), -1 left-to-right, 0 for the stab.</summary>
    public float SwipeSide(int step) => IsFinisher(step) ? 0f : step % 2 == 0 ? 1f : -1f;

    /// <summary>How far the hand moves from where it's held this long into a blade's swing (view metres: right, up,
    /// forward). The arm follows the hand, so it reaches out. reach = how far the middle of the swing bends toward a
    /// creature in front (see PlayerWeapons.ReachToward). Zero for everything else.</summary>
    public Vector3 HandOffset(float age, int step, Vector3 reach)
    {
        if (!IsCombo) return Vector3.zero;
        SwipePose(age, step, reach, out Vector3 offset, out _);
        return offset;
    }

    /// <summary>How the weapon moves in the hand this long after firing / swinging: a swing brings a melee weapon's
    /// head forward and back; a blade sweeps across (step = which swing of its combo); a gun kicks up and settles.</summary>
    public Quaternion HandMotion(float age, int step = 0)
    {
        if (age < 0f) return Quaternion.identity;
        if (IsCombo) { SwipePose(age, step, Vector3.zero, out _, out Quaternion turn); return turn; }
        if (IsCharged) return Quaternion.identity;   // PlayerWeapons poses the raise and the chop itself
        if (!IsGun)
        {
            float t = age / Mathf.Max(0.1f, Mathf.Min(shotInterval, 0.5f));
            return t >= 1f ? Quaternion.identity : Quaternion.Euler(0f, 0f, -70f * Mathf.Sin(t * Mathf.PI));   // about the fingers' line
        }
        return age > 0.6f ? Quaternion.identity : Quaternion.Euler(-14f * Mathf.Exp(-age * 9f), 0f, 0f);
    }

    // A blade's swing: a slow wind-up to the start of the arc, a fast cut that slows as it carries on past the far
    // side (the follow-through), then back to rest. Swipes go right-to-left, then left-to-right, wide across the
    // middle of the screen with the arm almost straight halfway; the finisher pulls back and thrusts straight out.
    // The blade tips forward (about X) so it points ahead, and sweeps round the up axis (Y) across the cut.
    // Hand offsets are from where the knife is held (a little right of and below the middle of the view), so
    // centre = -0.15 puts the swing across the middle of the screen, not off to the right.
    private void SwipePose(float age, int step, Vector3 reach, out Vector3 offset, out Quaternion turn)
    {
        offset = Vector3.zero;
        turn = Quaternion.identity;
        float duration = SwingSeconds(step);
        if (age < 0f || age >= duration) return;
        float t = age / duration;
        const float windUp = SwingWindUp, cutEnd = SwingCutEnd, centre = -0.15f;

        Vector3 from, to, mid;
        Quaternion fromTurn, toTurn;
        bool finisher = IsFinisher(step);
        if (finisher)
        {
            from = new Vector3(0.07f, 0.07f, -0.16f);               // drawn well back
            to = new Vector3(centre, 0.05f, 0.58f);                  // thrust straight out, arm straight
            mid = to;
            fromTurn = Quaternion.Euler(55f, 15f, 0f);
            toTurn = Quaternion.Euler(90f, 0f, 0f);
        }
        else
        {
            float side = SwipeSide(step);                          // first swipe starts on the right
            from = new Vector3(centre + 0.55f * side, 0.24f, -0.06f);   // wound up high and wide
            to = new Vector3(centre - 0.62f * side, -0.2f, 0.04f);      // a diagonal slash, high to low
            // The curve only goes half way to its middle point, so this puts the hand about 0.5 m out, centred.
            mid = new Vector3(centre * 2f, 0f, 1f);
            fromTurn = Quaternion.Euler(50f, 110f * side, -35f * side);
            toTurn = Quaternion.Euler(80f, -110f * side, -35f * side);
        }

        if (t < windUp)
        {
            float k = Smooth(t / windUp);
            offset = Vector3.Lerp(Vector3.zero, from, k);
            turn = Quaternion.Slerp(Quaternion.identity, fromTurn, k);
        }
        else if (t < cutEnd)
        {
            float u = (t - windUp) / (cutEnd - windUp);
            float k = 1f - Mathf.Pow(1f - u, 4f);                    // snaps through fast, easing out past the target
            // A curve through the middle point (quadratic Bezier), so the hand swings out and round, not straight across.
            Vector3 a = Vector3.Lerp(from, mid, k), b = Vector3.Lerp(mid, to, k);
            offset = Vector3.Lerp(a, b, k);
            turn = Quaternion.Slerp(fromTurn, toTurn, k);
            // Bend toward the creature: most in the middle of a swipe, all the way at the end of the stab.
            offset += reach * (finisher ? k : 4f * k * (1f - k));
        }
        else
        {
            float k = Smooth((t - cutEnd) / (1f - cutEnd));
            offset = Vector3.Lerp(to, Vector3.zero, k);
            turn = Quaternion.Slerp(toTurn, Quaternion.identity, k);
            if (finisher) offset += reach * (1f - k);
        }
    }

    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
}
