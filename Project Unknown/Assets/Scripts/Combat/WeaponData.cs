// Lanternwake - WeaponData
// One kind of weapon: how hard it hits, how fast it fires, its ammo and magazine, and how its shot flies. An item
// becomes a weapon by pointing its ItemData's Weapon field at one of these, so a new gun (pistol, Uzi...) is a new
// WeaponData + item, not new code. Guns fire projectiles (HarpoonFlight); melee weapons swing (Magazine Size 0).
// Lanternwake → Combat → Create Harpoon Gun makes the Harpoon Gun's and the Repair Hammer's.
using UnityEngine;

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
    [Tooltip("Most shots you can carry, loaded ones included (the number on the hotbar). The boat's Supply Chest refills to this.")]
    [Min(0)] public int maxAmmo = 6;

    [Header("Projectile (guns)")]
    [Tooltip("How fast the shot leaves the gun (m/s).")]
    [Min(1f)] public float projectileSpeed = 40f;
    [Tooltip("How fast it drops (m/s²). 9.8 = real gravity; lower = flatter.")]
    [Min(0f)] public float projectileGravity = 3f;
    [Tooltip("It's gone after flying this far (m).")]
    [Min(1f)] public float range = 80f;
    [Tooltip("Under water it slows fast and stops after this far (m).")]
    [Min(0f)] public float underwaterRange = 6f;
    [Tooltip("What flies (pointing along its Z). Empty = a plain thin rod.")]
    public GameObject projectileModel;
    [Tooltip("Seconds a shot stays stuck in what it hit.")]
    [Min(0f)] public float stickSeconds = 10f;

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

    [Header("Gun feel")]
    [Tooltip("How far each shot kicks your view up (degrees); it settles back by itself. 0 = no kick (the harpoon).")]
    [Min(0f)] public float recoilDegrees;

    [Header("Sounds (empty = silent)")]
    public AudioClip fireSound;
    public AudioClip hitSound;

    /// <summary>Fires something (a gun or the harpoon), rather than swinging.</summary>
    public bool IsGun => magazineSize > 0 || tethered;
    /// <summary>Uses up shots (the hotbar number, the Supply Chest). The harpoon on its rope doesn't.</summary>
    public bool UsesAmmo => magazineSize > 0 && !tethered;

    /// <summary>A freshly bought, found or refilled weapon: all ammo, a full magazine.</summary>
    public int FullAmmo => UsesAmmo ? maxAmmo : 0;
    public int FullLoad => UsesAmmo ? Mathf.Min(magazineSize, maxAmmo) : 0;

    /// <summary>A blade with a combo (knife, cutlass), rather than one plain swing.</summary>
    public bool IsCombo => !IsGun && comboLength > 1;
    /// <summary>This swing of the combo is its last, harder one (the stab).</summary>
    public bool IsFinisher(int step) => IsCombo && step % comboLength == comboLength - 1;
    /// <summary>How long this swing of the combo takes (the stab a little longer).</summary>
    public float SwingSeconds(int step) => shotInterval * (IsFinisher(step) ? 1.4f : 1f);

    // How a blade's swing is split up (fractions of the swing): a long wind-up you can see coming, a short fast cut,
    // then the recovery. The hit lands a little way into the cut, when the blade is sweeping through the middle.
    private const float SwingWindUp = 0.38f, SwingCutEnd = 0.62f;
    /// <summary>How long after the click a blade's swing actually lands (s): as the blade cuts through.</summary>
    public float HitDelay(int step) => SwingSeconds(step) * (SwingWindUp + 0.2f * (SwingCutEnd - SwingWindUp));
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
