// Lanternwake - BulletImpact
// What a bullet does where it lands, on every PC by itself (each flies its own copy of the shot): the graph for what it hit
// (Hit Stone, Hit Wood, Hit Sand, Hit Grass, Hit Water, Hit Creature: pale wisps, no blood), a short sound, and a hole that
// stays on wood and stone (BulletMark).
using UnityEngine;

public static class BulletImpact
{
    /// <summary>Shows a hit. size = 1 for a bullet, smaller for one pellet of many; sound = play its sound too; on = what
    /// was hit, so the mark can ride along with it; going = how the bullet was flying: a slanting hit throws things onward.</summary>
    public static void Play(SurfaceKind kind, Vector3 at, Vector3 normal, float size, bool sound, Transform on = null, Vector3 going = default)
    {
        if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
        Vector3 outward = normal;
        if (going.sqrMagnitude > 0.01f && kind != SurfaceKind.Water)
            outward = (normal + Vector3.Reflect(going.normalized, normal) * 0.6f).normalized;
        Effects.Play(Graph(kind), at, Effects.Facing(outward), 1.6f, size);
        if (kind == SurfaceKind.Rock || kind == SurfaceKind.Wood) BulletMark.Leave(kind == SurfaceKind.Wood, at, normal, size, on);
        if (sound && kind != SurfaceKind.Creature)   // a creature has its own hit sound
            Sfx.PlayClip(WeaponSounds.Impact(kind), "impact_" + kind, at, 0.5f, 35f, 0.1f);
    }

    /// <summary>Only the bits thrown off: no hole, no sound (a harpoon pulled out again).</summary>
    public static void Chips(SurfaceKind kind, Vector3 at, Vector3 normal, float size) => Effects.Play(Graph(kind), at, Effects.Facing(normal), 1.6f, size);

    private static string Graph(SurfaceKind kind) => kind switch
    {
        SurfaceKind.Wood => "Hit Wood",
        SurfaceKind.Sand => "Hit Sand",
        SurfaceKind.Grass => "Hit Grass",
        SurfaceKind.Water => "Hit Water",
        SurfaceKind.Creature => "Hit Creature",
        _ => "Hit Stone",
    };
}
