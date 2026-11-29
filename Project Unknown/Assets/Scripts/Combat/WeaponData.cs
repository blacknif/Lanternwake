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

    /// <summary>How the weapon moves in the hand this long after firing / swinging: a swing brings a melee weapon's
    /// head forward and back; a gun kicks up and settles.</summary>
    public Quaternion HandMotion(float age)
    {
        if (age < 0f) return Quaternion.identity;
        if (!IsGun)
        {
            float t = age / Mathf.Max(0.1f, Mathf.Min(shotInterval, 0.5f));
            return t >= 1f ? Quaternion.identity : Quaternion.Euler(0f, 0f, -70f * Mathf.Sin(t * Mathf.PI));   // about the fingers' line
        }
        return age > 0.6f ? Quaternion.identity : Quaternion.Euler(-14f * Mathf.Exp(-age * 9f), 0f, 0f);
    }
}
