// Lanternwake - KeeperLook
// Dresses one Keeper model in its crew colour (coat + hat) and switches off physics we don't want (VRoid's chest springs).
using System.Collections.Generic;
using UniVRM10;
using UnityEngine;

public class KeeperLook : MonoBehaviour
{
    [Tooltip("Made by Lanternwake → Art → Make Tintable Coat Texture (Keeper): a light, colour-free copy of the coat.")]
    [SerializeField] private Texture coatTintable;
    [Tooltip("Inspector test only: change it during Play to try a tint. In game the colour comes from PlayerIdentity.")]
    [SerializeField] private Color crewColour = new Color32(0xF5, 0xA6, 0x23, 0xFF);
    [Tooltip("Shaded side of the coat/hat = crew colour × this (1 = no darker than the lit side).")]
    [SerializeField, Range(0.3f, 1f)] private float shadeFactor = 0.7f;
    [Tooltip("Material names inside Keeper.vrm. Only change these if the model is re-exported with different names.")]
    [SerializeField] private string coatMaterial = "N00_007_01_Tops_01_CLOTH";
    [SerializeField] private string hatMaterial = "Winter Fur Beret";
    [Tooltip("The Keeper is unisex: VRoid's two chest springs only add jiggle.")]
    [SerializeField] private bool removeChestSprings = true;

    // One entry per coat/hat material slot on the model's renderers (the coat shares a renderer with trousers and shoes).
    private readonly List<(Renderer renderer, int index, bool isCoat)> slots = new List<(Renderer, int, bool)>();
    private MaterialPropertyBlock block;
    private bool tinted;   // false = Default crew colour: the Keeper exactly as designed in VRoid

    public Color CrewColour => crewColour;

    private void Awake()
    {
        // Must run before Vrm10Instance.Start, which is where UniVRM builds the spring physics. Awake always runs first.
        if (removeChestSprings) RemoveChestSprings();
        FindSlots();
        Apply();   // starts untinted (Default) until PlayerIdentity knows this player's colour
    }

    /// <summary>Crew slot from CrewColours: 0 = Default (untinted), 1–3 = Yellow, Green, Red.</summary>
    public void SetCrew(int slot)
    {
        slot = CrewColours.Clamp(slot);
        tinted = slot != CrewColours.Default;
        if (tinted) crewColour = CrewColours.Tint[slot];
        Apply();
    }

    /// <summary>Repaints coat and hat in any colour (tests).</summary>
    public void SetCrewColour(Color colour)
    {
        crewColour = colour;
        tinted = true;
        Apply();
    }

    private void OnValidate()
    {
        // Lets you try colours in the Inspector during Play.
        if (Application.isPlaying && slots.Count > 0) { tinted = true; Apply(); }
    }

    private void RemoveChestSprings()
    {
        if (!TryGetComponent(out Vrm10Instance vrm)) return;
        vrm.SpringBone.Springs.RemoveAll(s => s.Name != null && s.Name.Contains("Bust"));
    }

    /// <summary>Also dresses a renderer outside this model that uses the Keeper's materials (your first-person arms).</summary>
    public void Track(Renderer r)
    {
        if (r == null) return;
        AddSlots(r);
        Apply();
    }

    private void FindSlots()
    {
        slots.Clear();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) AddSlots(r);
        if (slots.Count == 0)
            Debug.LogWarning($"[KeeperLook] No '{coatMaterial}' or '{hatMaterial}' material found under {name} — coat/hat won't be tinted.", this);
    }

    private void AddSlots(Renderer r)
    {
        Material[] materials = r.sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] == null) continue;
            string n = materials[i].name;
            if (n.StartsWith(coatMaterial)) slots.Add((r, i, true));
            else if (n.StartsWith(hatMaterial)) slots.Add((r, i, false));
        }
    }

    // A property block changes the colour for THIS model only; the shared material (and the other players) stay untouched.
    // Supports both the VRM toon shader (_Color/_MainTex) and Chu's cel shader (_BaseColor/_BaseMap).
    private void Apply()
    {
        block ??= new MaterialPropertyBlock();
        Color lit = crewColour;
        lit.a = 1f;                                   // the materials cut out by alpha: keep the colour fully opaque
        Color shade = lit * shadeFactor;
        shade.a = 1f;

        foreach ((Renderer r, int index, bool isCoat) in slots)
        {
            if (r == null) continue;
            if (!tinted)
            {
                block.Clear();                     // an empty block = the material's own colours and textures
                r.SetPropertyBlock(block, index);
                continue;
            }
            Material m = r.sharedMaterials[index];
            r.GetPropertyBlock(block, index);
            if (m.HasProperty("_Color")) block.SetColor("_Color", lit);
            if (m.HasProperty("_BaseColor")) block.SetColor("_BaseColor", lit);
            if (m.HasProperty("_ShadeColor")) block.SetColor("_ShadeColor", shade);
            if (isCoat && coatTintable != null)
            {
                if (m.HasProperty("_MainTex")) block.SetTexture("_MainTex", coatTintable);
                if (m.HasProperty("_BaseMap")) block.SetTexture("_BaseMap", coatTintable);
                if (m.HasProperty("_ShadeTex")) block.SetTexture("_ShadeTex", coatTintable);
            }
            r.SetPropertyBlock(block, index);
        }
    }
}
