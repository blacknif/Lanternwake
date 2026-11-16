// Lanternwake - ItemGlow
// The lit look of a "Use = Light" item (the lantern): a small glowing flame inside and a warm point light. Added by code
// to whichever copy needs it — the lantern in a Keeper's hand, in your first-person view (flame only: the real-size
// copy in your Keeper's hand already lights the world), or lying on the deck.
using UnityEngine;
using UnityEngine.Rendering;

public class ItemGlow : MonoBehaviour
{
    private Light lamp;
    private GameObject flame;
    private static Mesh sphere;

    /// <summary>Shows or hides the glow on target. withLight = also light the world; withFlame = show the flame.
    /// Cheap to call every frame (values are re-read, so tuning the ItemData during Play shows straight away).</summary>
    public static void Apply(GameObject target, ItemData data, bool on, bool withLight, bool withFlame)
    {
        if (target == null || data == null || data.use != ItemUse.Light) return;
        if (!target.TryGetComponent(out ItemGlow glow))
        {
            if (!on) return;   // never lit: nothing to make
            glow = target.AddComponent<ItemGlow>();
        }
        glow.Set(data, on, withLight, withFlame);
    }

    private void Set(ItemData data, bool on, bool withLight, bool withFlame)
    {
        bool lightOn = on && withLight, flameOn = on && withFlame && data.flameMaterial != null;

        if (lightOn && lamp == null)
        {
            lamp = new GameObject("LanternLight").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;   // keeps it cheap with four lanterns about
        }
        if (lamp != null)
        {
            lamp.enabled = lightOn;
            lamp.transform.localPosition = data.lightOffset;
            lamp.color = data.lightColour;
            lamp.range = data.lightRange;
            lamp.intensity = data.lightIntensity;
        }

        if (flameOn && flame == null)
        {
            flame = new GameObject("Flame");
            flame.transform.SetParent(transform, false);
            flame.transform.localScale = Vector3.one * 0.05f;
            flame.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
            var r = flame.AddComponent<MeshRenderer>();
            r.sharedMaterial = data.flameMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        if (flame != null)
        {
            if (flame.activeSelf != flameOn) flame.SetActive(flameOn);
            flame.transform.localPosition = data.lightOffset;
        }
    }

    // Unity's built-in sphere, without a collider (a collider here would join the item's physics).
    private static Mesh SphereMesh()
    {
        if (sphere != null) return sphere;
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere = temp.GetComponent<MeshFilter>().sharedMesh;
        DestroyImmediate(temp);
        return sphere;
    }
}
