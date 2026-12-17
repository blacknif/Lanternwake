// Lanternwake - Damage
// What a hit is, and what can take one. The host is the only one that deals damage: weapons (PlayerWeapons), the boat
// ramming (week 7 step 2c) and anything else call TakeHit on the host. How the creature died (the kill type of the
// last hit, and whether it was stunned) sets what its parts are worth (step 2e).
using FishNet.Object;
using UnityEngine;

/// <summary>How something was hit. Each weapon's WeaponData says which one it deals. Melee = blunt (the hammer); Blade =
/// knife, cutlass. New ones go last so the saved numbers of the others don't change.</summary>
public enum KillType { None, Harpoon, Melee, Ram, Gun, Blade }

public struct HitInfo
{
    public float damage;
    public KillType kind;
    public Vector3 point;
    public Vector3 direction;      // which way the hit was travelling
    public NetworkObject attacker; // the player who hit it (null for the boat or the world)
}

/// <summary>Anything weapons can hurt (creatures from step 2b). Only ever called on the host.</summary>
public interface IDamageable
{
    void TakeHit(HitInfo hit);
}
