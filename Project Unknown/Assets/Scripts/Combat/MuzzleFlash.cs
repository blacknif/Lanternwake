// Lanternwake - MuzzleFlash
// What a gunshot looks like at the barrel, on every PC: the Shot graph (fire, sparks, powder smoke) sized for the gun that
// fired, and a split second of warm light on everything around. Looks only; PlayerWeapons plays it with the shot.
using UnityEngine;
using UnityEngine.VFX;

public class MuzzleFlash : MonoBehaviour
{
    private const float Life = 0.08f;
    private Light glow;
    private float age, bright;

    // The end of each gun's barrel, in the item's own space (metres: right, up, forward), measured on the Blender models.
    private static readonly Vector3 RevolverTip = new Vector3(0f, 0.08f, 0.205f), ShotgunTip = new Vector3(0f, 0.063f, 0.585f),
                                    RifleTip = new Vector3(0f, 0.05f, 0.605f), HarpoonTip = new Vector3(0f, 0.08f, 0.4f);
    /// <summary>The slit between the Revolver's cylinder and barrel: it spits a little fire to both sides.</summary>
    public static readonly Vector3 CylinderGap = new Vector3(0f, 0.07f, 0.055f);

    public static Vector3 Tip(WeaponData w) => w.tethered ? HarpoonTip : w.pellets > 1 ? ShotgunTip : w.leverAction ? RifleTip : RevolverTip;
    public static bool HasGap(WeaponData w) => !w.tethered && w.pellets <= 1 && !w.leverAction && w.shellLoad == ShellLoad.TopBreak;

    /// <summary>How far each of the Coach Shotgun's barrels is from the middle: only one fires at a time.</summary>
    public const float BarrelApart = 0.012f;

    /// <summary>This gun going off, at the end of its barrel. Keep what it returns at the barrel while it still burns.</summary>
    public static VisualEffect Play(WeaponData w, Vector3 at, Vector3 dir)
    {
        float big = w.shotSize, smoke = w.shotSmoke;
        Glow(at, 6f * big);
        if (w.tethered) return Effects.Shot(at, dir, 1.05f * big, 1f, 8f, 16f * smoke, 8f * smoke);             // a dull thump and a lot of smoke
        if (w.pellets > 1) return Effects.Shot(at, dir, 1.55f * big, 3f, 26f, 18f * smoke, 8f * smoke);  // a wide bore: the biggest
        if (w.leverAction) return Effects.Shot(at, dir, 1.2f * big, 2f, 16f, 12f * smoke, 5f * smoke);
        return Effects.Shot(at, dir, big, 2f, 14f, 11f * smoke, 5f * smoke);
    }

    /// <summary>Fire out of the slit beside the Revolver's cylinder.</summary>
    public static void PlayGap(WeaponData w, Vector3 at, Vector3 right)
    {
        Effects.Shot(at + right * 0.02f, right, 0.32f * w.shotSize, 1f, 3f, 2f * w.shotSmoke, 1f * w.shotSmoke);
        Effects.Shot(at - right * 0.02f, -right, 0.32f * w.shotSize, 1f, 3f, 2f * w.shotSmoke, 0f);
    }

    /// <summary>A blade stopped by a blade: sparks and a flash.</summary>
    public static void Clash(Vector3 at, Vector3 dir, bool perfect)
    {
        Effects.Play("Clash", at, Effects.Facing(dir), 1f, perfect ? 1.5f : 0.9f);
        Glow(at, perfect ? 5f : 3f);
    }

    /// <summary>A split second of warm light.</summary>
    public static void Glow(Vector3 at, float brightness)
    {
        var flash = EffectPool.Get("Flash Light", Make, at, Quaternion.identity).GetComponent<MuzzleFlash>();
        flash.age = 0f;
        flash.bright = brightness;
        flash.Update();
    }

    private static GameObject Make()
    {
        var go = new GameObject("Flash Light");
        var flash = go.AddComponent<MuzzleFlash>();
        flash.glow = go.AddComponent<Light>();
        flash.glow.type = LightType.Point;
        flash.glow.color = new Color(1f, 0.75f, 0.4f);
        flash.glow.range = 7f;
        flash.glow.shadows = LightShadows.None;
        return go;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= Life) { EffectPool.Release(gameObject); return; }
        glow.intensity = bright * (1f - age / Life);
    }
}
