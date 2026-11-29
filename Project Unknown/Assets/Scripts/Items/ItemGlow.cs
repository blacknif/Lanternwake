// Lanternwake - ItemGlow
// The lit look of a "Use = Light" item (the lantern): a small glowing flame inside, a warm point light, and the model
// itself switched to a glowing copy of its material (ItemData.litMaterial). Added by code
// to whichever copy needs it — the lantern in a Keeper's hand, in your first-person view (flame only: the real-size
// copy in your Keeper's hand already lights the world), or lying on the deck.
using UnityEngine;
using UnityEngine.Rendering;

public class ItemGlow : MonoBehaviour
{
    private Light lamp;
    private GameObject flame;
    private static Mesh sphere;

    private static readonly System.Collections.Generic.HashSet<Light> lit = new System.Collections.Generic.HashSet<Light>();
    /// <summary>Every lantern light shining right now on this PC (FogLayer thins the Fog around them).</summary>
    public static System.Collections.Generic.IReadOnlyCollection<Light> LitLamps => lit;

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

    private void OnDisable() { if (lamp != null) lit.Remove(lamp); }
    private void OnEnable() { if (lamp != null && lamp.enabled) lit.Add(lamp); }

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
            if (lightOn) lit.Add(lamp); else lit.Remove(lamp);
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

        // The model itself glows while lit: swap its material for the glowing copy (every copy, even without the flame).
        bool glowOn = on && data.litMaterial != null;
        if (glowOn != glowing) SwapMaterials(data, glowOn);
    }

    private bool glowing;
    private Renderer[] modelRenderers;
    private Material[][] normalMaterials;

    private void SwapMaterials(ItemData data, bool glowOn)
    {
        if (modelRenderers == null)
        {
            // The model's renderers as they are now (before any glow), not the flame we add ourselves.
            modelRenderers = GetComponentsInChildren<Renderer>(true);
            if (flame != null) modelRenderers = System.Array.FindAll(modelRenderers, r => r.gameObject != flame);
            normalMaterials = new Material[modelRenderers.Length][];
            for (int i = 0; i < modelRenderers.Length; i++) normalMaterials[i] = modelRenderers[i].sharedMaterials;
        }
        for (int i = 0; i < modelRenderers.Length; i++)
        {
            if (modelRenderers[i] == null) continue;
            Material[] mats = (Material[])normalMaterials[i].Clone();
            if (glowOn) for (int m = 0; m < mats.Length; m++) mats[m] = data.litMaterial;
            modelRenderers[i].sharedMaterials = mats;
        }
        glowing = glowOn;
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
