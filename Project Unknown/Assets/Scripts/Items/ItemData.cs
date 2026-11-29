// Lanternwake - ItemData
// One kind of item (Bell, Lantern, Crate…): its name, hotbar icon, value, and the two looks it has (lying in the world,
// held in hands). Made by Lanternwake → Items → Create Item From Selected Model; kept in Assets/Resources/Items so every
// PC can find an item by its file name — which is all that goes over the network.
using System.Collections.Generic;
using UnityEngine;

/// <summary>What left mouse does with an item in your hand.</summary>
public enum ItemUse { None, Ring, Light }

/// <summary>What an item does to a leak in the hull: a Hammer fixes it while you hold E (and is kept), a Patch fixes
/// it at once (and is used up).</summary>
public enum RepairUse { None, Hammer, Patch }

[CreateAssetMenu(menuName = "Lanternwake/Item", fileName = "NewItem")]
public class ItemData : ScriptableObject
{
    [Tooltip("Shown in the hotbar, the pick-up prompt and the loot pop-up.")]
    public string displayName = "Item";
    [Tooltip("Hotbar picture. Lanternwake → Items → Make Item Icons draws one from the model (or use your own).")]
    public Texture2D icon;
    [Tooltip("Sea Glass the crew gets for it in the dock's sell zone. 0 = can't be sold (tools: Lantern, Bell).")]
    public int seaGlassValue = 1;
    [Tooltip("A creature part: how cleanly it was taken shows as 0–3 stars, and sets its price (Sea Glass Value × " +
             "0.5 crushed by a ram, ×1 hammer, ×1.5 harpoon, ×2 stunned + harpoon). Keep Max Stack 1 for these.")]
    public bool graded;
    [Tooltip("How many fit in one hotbar slot (Repair Patch 3). 1 = no stacking.")]
    [Min(1)] public int maxStack = 1;
    [Tooltip("Heavy = lifted with both hands, carried slowly (no sprint, no jumping), not in the hotbar.")]
    public bool heavy;
    [Tooltip("Left mouse with it in your hand: Ring (a bell everyone nearby hears) or Light (switch its light on/off).")]
    public ItemUse use;
    [Tooltip("Fixes leaks in the hull: Hammer (hold E, kept) or Patch (E, used up). Lanternwake → Boat → Add Leaks sets " +
             "it on the Repair Hammer and Repair Patch.")]
    public RepairUse repair;
    [Tooltip("Makes it a weapon: left mouse fires or swings it (Lanternwake → Combat → Create Harpoon Gun).")]
    public WeaponData weapon;

    [Header("Looks")]
    [Tooltip("The item lying in the world: NetworkObject + NetworkTransform + Rigidbody + collider + WorldItem.")]
    public GameObject worldPrefab;
    [Tooltip("Just the model (no physics, no networking): what you see in hands.")]
    public GameObject heldModel;

    // Tune these during Play: select this asset and change the numbers. Changes to an asset stay after you stop Play.
    [Header("In your own view")]
    [Tooltip("Where your right fist is in your view, from your eyes (m: right, up, forward). Heavy items: where the item's middle is.")]
    public Vector3 handPosition = new Vector3(0.22f, -0.1f, 0.42f);
    [Tooltip("Turn of the fist (degrees). 0,0,0 = upright, knuckles forward, like holding a pole. Crewmates see the same turn.")]
    public Vector3 handRotation;
    [Tooltip("Your own view only: draw it smaller (< 1) or bigger than real, e.g. so a tall lantern fits on screen. " +
             "Crewmates always see the real size.")]
    [Range(0.3f, 1.5f)] public float viewScale = 1f;

    [Header("In the hand (you and crewmates)")]
    [Tooltip("Where the item sits in the fist (m), from the middle of the fist: X = right (back of the hand), " +
             "Y = up out of the thumb side, Z = where the fingers point. E.g. a bell whose handle is 0.24 m up = 0, -0.24, 0.")]
    public Vector3 holdPosition;
    [Tooltip("Turn of the item in the fist (degrees).")]
    public Vector3 holdRotation;
    [Tooltip("How closed the fingers are: 0 = open hand, 1 = tight fist.")]
    [Range(0f, 1f)] public float grip = 0.85f;
    [Tooltip("How far the thumb wraps round: 1 = resting along the handle (lantern, bell); ~2.2 = closed round a thin " +
             "handle like a tool (Repair Hammer, the ship's wheel). Too low on a tool looks like a thumbs-up.")]
    [Range(1f, 2.5f)] public float thumbWrap = 1f;
    [Tooltip("Held by a handle: its radius (m). The fingers then wrap round it and stop on its surface (no gaps, no " +
             "clipping), and a thick handle sits further into the palm. The handle must run along the fist's Y (the " +
             "thumb side) through the hold point. 0 = no handle: the fingers just close by Grip (palm-up items, the lantern's ring).")]
    [Min(0f)] public float handleRadius;
    [Tooltip("Heavy items only: where the RIGHT hand holds it, from the item's pivot (m). The left hand holds the mirror " +
             "spot (x flipped). Palms face the item, fingers forward.")]
    public Vector3 gripOffset = new Vector3(0.25f, 0f, 0f);

    [Header("Use = Ring")]
    [Tooltip("The sound. Empty = a bell made in code (BellSound).")]
    public AudioClip useSound;
    [Tooltip("How far away crewmates still hear it (m).")]
    public float soundRange = 40f;

    [Header("Use = Light")]
    [Tooltip("Where the flame and its light sit, from the item's pivot (m).")]
    public Vector3 lightOffset;
    public Color lightColour = new Color(1f, 0.72f, 0.4f);
    [Tooltip("How far the light reaches (m).")]
    public float lightRange = 10f;
    public float lightIntensity = 2.5f;
    [Tooltip("The little glowing flame inside (Create Test Items makes Flame_Mat). Empty = light only.")]
    public Material flameMaterial;
    [Tooltip("The model's own material while lit: a glowing copy, so the lantern itself shines (bloom adds the halo). " +
             "Lanternwake → Items → Make Lit Material For Light Items makes it. Empty = the model doesn't glow.")]
    public Material litMaterial;

    /// <summary>A part's grade: 0 = not graded (anything else), 1–4 = 0–3 stars. Stored with the item in hand,
    /// in the world and in saves.</summary>
    public static int Stars(int grade) => Mathf.Clamp(grade - 1, 0, 3);

    /// <summary>What the crew gets for one, at this grade.</summary>
    public int SellPrice(int grade)
    {
        if (!graded || grade <= 0) return seaGlassValue;
        float[] times = { 0.5f, 1f, 1.5f, 2f };
        return Mathf.Max(1, Mathf.RoundToInt(seaGlassValue * times[Stars(grade)]));
    }

    /// <summary>The asset's file name: the id sent over the network and stored in the hotbar.</summary>
    public string Id => name;

    private static Dictionary<string, ItemData> all;

    /// <summary>Finds an item by id (its file name in Resources/Items). Null for "" or unknown ids.</summary>
    public static ItemData Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (all == null)
        {
            all = new Dictionary<string, ItemData>();
            foreach (ItemData item in Resources.LoadAll<ItemData>("Items")) all[item.name] = item;
        }
        return all.TryGetValue(id, out ItemData data) ? data : null;
    }
}
