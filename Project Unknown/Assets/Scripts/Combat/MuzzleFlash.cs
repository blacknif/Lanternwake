// Lanternwake - MuzzleFlash
// The look of a gunshot at the muzzle, on every PC: a split second of warm light and a small bright puff that swells
// and is gone. Looks only (PlayerWeapons plays it with the shot). Reused from the EffectPool, not made each shot.
// Placeholder: when a proper VFX exists, swap what Play() makes here; nothing else needs to change.
using UnityEngine;

public class MuzzleFlash : MonoBehaviour
{
    private const float Life = 0.07f;
    private static Mesh puffMesh;
    private static Material puffMaterial;

    private Light glow;
    private Transform puff;
    private float age;

    /// <summary>A flash at the muzzle, the puff pushed a little along the shot.</summary>
    public static void Play(Vector3 at, Vector3 dir)
    {
        Quaternion facing = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;
        GameObject go = EffectPool.Get("MuzzleFlash", Make, at, facing);
        var flash = go.GetComponent<MuzzleFlash>();
        flash.age = 0f;
        flash.Update();
    }

    private static GameObject Make()
    {
        var go = new GameObject("MuzzleFlash");
        var flash = go.AddComponent<MuzzleFlash>();
        flash.glow = go.AddComponent<Light>();
        flash.glow.type = LightType.Point;
        flash.glow.color = new Color(1f, 0.75f, 0.4f);
        flash.glow.range = 6f;
        flash.glow.shadows = LightShadows.None;

        if (puffMesh == null)
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            puffMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            puffMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            puffMaterial.SetColor("_BaseColor", new Color(1f, 0.85f, 0.5f));
        }
        var p = new GameObject("Puff");
        p.transform.SetParent(go.transform, false);
        p.transform.localPosition = new Vector3(0f, 0f, 0.06f);   // pushed a little along the shot (the flash faces it)
        p.AddComponent<MeshFilter>().sharedMesh = puffMesh;
        var r = p.AddComponent<MeshRenderer>();
        r.sharedMaterial = puffMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        flash.puff = p.transform;
        return go;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = age / Life;
        if (t >= 1f) { EffectPool.Release(gameObject); return; }
        glow.intensity = 6f * (1f - t);
        float s = Mathf.Lerp(0.05f, 0.14f, t);
        puff.localScale = new Vector3(s, s, s * 1.8f);   // stretched along the shot
    }
}
