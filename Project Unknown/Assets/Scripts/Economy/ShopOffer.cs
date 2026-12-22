// Lanternwake - ShopOffer
// One thing for sale in a shop: an item on a shelf, on the floor or leaning on a wall, or a Location (a chart card:
// adds that place to the crew's chart and the radar, once). Look at it for its name and price; hold E to buy (the Shop
// asks the host). Its price tag floats above it and turns to face you: a sticker with the gem and the price (the number
// goes coral when the crew can't afford it); a chart also shows the place's name, and turns slate once it's on the chart.
// An upgrade card (Upgrade set): a card pinned on the wall that sells the next tier of a boat upgrade (BoatUpgrades) for
// the whole crew: Price for Tier 2, Tier 3 Price for Tier 3 (on sale from a story stage); "Owned" once at Tier 3.
// A box of rounds (Ammo For set, 21 Dec): fills the spare rounds of that gun in the buyer's hotbar (what's loaded stays);
// they must carry the gun and it mustn't be full. The box shows a small copy of its gun on the lid (no words needed).
// To sell something new: duplicate an offer under the shop building, set Item (or Location) and Price, then right-click
// this component's header → Refresh Display (rebuilds the model on show, the look-at box and the price tag).
using TMPro;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class ShopOffer : MonoBehaviour, IInteractable, IHoldToUse
{
    [Tooltip("The item sold here (unlimited). Leave empty for a Location.")]
    [SerializeField] private ItemData item;
    [Tooltip("Instead of an item: a place to add to the crew's chart (e.g. Coral Steps). Bought once for the whole crew.")]
    [SerializeField] private string location;
    [Tooltip("Instead of an item: a boat upgrade line. The card sells its next tier (Price = Tier 2, Tier 3 Price = Tier 3).")]
    [SerializeField] private UpgradeLine upgrade;
    [Tooltip("Instead of an item: rounds for this gun. Buying fills that gun's spare rounds in the buyer's hotbar (they must carry it, and it mustn't be full).")]
    [SerializeField] private ItemData ammoFor;
    [Tooltip("Upgrade cards only: the price of Tier 3.")]
    [SerializeField, Min(0)] private int tier3Price = 60;
    [Tooltip("Upgrade cards only: Tier 3 is on sale from this story stage on (2 = Shallows relit).")]
    [SerializeField, Range(0, 3)] private int tier3FromStage = 2;
    [Tooltip("Price in Sea Glass, paid from the crew purse.")]
    [SerializeField, Min(0)] private int price = 10;
    [Tooltip("Not shown any more (Chu, 24 Nov: few words): the item on the shelf and the prompt say what it is.")]
    [SerializeField] private string description;
    [Tooltip("Where the price sticker floats (made by Refresh Display). Its old text is hidden; a sticker takes its place.")]
    [SerializeField] private TextMeshPro priceTag;
    [Tooltip("Only on sale from this story stage on (StoryGoal: 0 start, 1 Old Snapjaw beaten, 2 Shallows relit, 3 its Lens Shard home). Hidden before.")]
    [SerializeField, Range(0, 3)] private int showFromStage = 0;
    [Tooltip("Seconds E must be held to buy.")]
    [SerializeField, Min(0f)] private float holdSeconds = 0.5f;

    private Shop shop;
    private float lastAsked = -10f;
    private WorldSticker sticker;
    private int shownState = -1;
    private static readonly Color Cream = new Color32(0xF4, 0xEF, 0xE4, 0xFF), Slate = new Color32(0x33, 0x49, 0x5A, 0xFF);
    private static readonly Color Navy = new Color32(0x0F, 0x1B, 0x26, 0xFF), Coral = new Color32(0xE0, 0x50, 0x3F, 0xFF);

    public int Index { get; private set; }
    public ItemData Item => item;
    public bool IsLocation => !string.IsNullOrEmpty(location);
    public string Location => location;
    public bool IsUpgrade => upgrade != UpgradeLine.None;
    public UpgradeLine Upgrade => upgrade;
    public bool IsAmmo => ammoFor != null && item == null;
    public ItemData AmmoFor => ammoFor;
    private int NextTier => BoatUpgrades.Tier(upgrade) + 1;   // 4 = all bought
    private bool UpgradeOwned => IsUpgrade && NextTier > BoatUpgrades.MaxTier;
    private bool UpgradeLocked => IsUpgrade && NextTier == 3 && StoryGoal.Stage < tier3FromStage;
    public int Price => IsUpgrade && NextTier >= 3 ? tier3Price : price;
    public string DisplayName => IsLocation ? $"Chart: {location}" : IsUpgrade ? BoatUpgrades.Label(upgrade, NextTier)
                               : item != null ? item.displayName : IsAmmo ? ammoFor.displayName + " rounds" : name;
    public float HoldSeconds => holdSeconds;

    private void Awake()
    {
        if (priceTag == null) return;
        // The sticker sits where the old text tag was; the old text stays in the scene, hidden (no scene edits needed).
        sticker = WorldSticker.Create(transform, "PriceSticker", 0.085f, Cream, Navy, WorldSticker.Facing.Upright);
        sticker.transform.position = priceTag.transform.position + Vector3.up * 0.05f;
        priceTag.gameObject.SetActive(false);
    }

    internal void Bind(Shop owner, int index)
    {
        shop = owner;
        Index = index;
    }

    private static int Purse => CrewPurse.Instance != null ? CrewPurse.Instance.SeaGlass : 0;
    private bool OnChart => IsLocation && CrewChart.Instance != null && CrewChart.Instance.Knows(location);

    /// <summary>Why it can't be bought with this much Sea Glass, or null if it can. The host asks the same. buyer = the
    /// buyer's hotbar (rounds need their gun in it).</summary>
    public string BlockedReason(int seaGlass, PlayerInventory buyer = null)
    {
        if (!OnSale) return "Not yet";
        if (IsAmmo && AmmoSlot(buyer, ammoFor, out bool carried) < 0) return carried ? "Full" : "No " + ammoFor.displayName;
        if (OnChart || UpgradeOwned) return "Owned";
        if (UpgradeLocked) return "Not yet";
        if (IsUpgrade && BoatUpgrades.Instance == null) return "No boat to upgrade";
        if (seaGlass < Price) return "Not enough";
        return null;
    }

    // ============ IInteractable (runs on your own PC) ============
    // Few words (Chu, 24 Nov): "Buy [gem] 20"; with too little Sea Glass the same, without the key and the number in
    // coral; a place already on the chart just says "Owned".
    public bool CanInteract(PlayerInteractor who) => shop != null && BlockedReason(Purse, Hotbar(who)) == null;

    public string GetPrompt(PlayerInteractor who)
    {
        if (shop == null) return null;
        if (IsAmmo && AmmoSlot(Hotbar(who), ammoFor, out bool carried) < 0) return carried ? "Full" : "No " + ammoFor.displayName;
        if (OnChart || UpgradeOwned) return "Owned";
        if (UpgradeLocked) return "Not yet";
        return "Buy" + GameHud.Price(Price);
    }

    public void Interact(PlayerInteractor who)
    {
        if (Time.time - lastAsked <= 0.6f) return;   // the host is still answering the last one
        lastAsked = Time.time;
        shop.RequestBuy(this);
    }

    private static PlayerInventory Hotbar(PlayerInteractor who) => who != null ? who.GetComponent<PlayerInventory>() : null;

    /// <summary>The first slot holding this gun with room for more rounds, or -1 (carried = there's one, but it's full).</summary>
    public static int AmmoSlot(PlayerInventory inventory, ItemData gun, out bool carried)
    {
        carried = false;
        if (inventory == null || gun == null || gun.weapon == null || !gun.weapon.UsesAmmo) return -1;
        for (int i = 0; i < PlayerInventory.AllSlots; i++)
        {
            ItemSlot s = inventory.Slot(i);
            if (s.Id != gun.Id) continue;
            carried = true;
            if (s.Ammo < gun.weapon.FullAmmo) return i;
        }
        return -1;
    }

    /// <summary>On sale yet? (Some offers wait for the story.)</summary>
    public bool OnSale => showFromStage <= 0 || StoryGoal.Stage >= showFromStage;
    private int shownSale = -1;

    // ============ The price sticker ============
    private void LateUpdate()
    {
        // Waiting for the story: the whole offer (model, look-at box, price tag) stays hidden until then.
        int sale = OnSale ? 1 : 0;
        if (sale != shownSale)
        {
            shownSale = sale;
            Transform display = transform.Find("Display");
            if (display != null) display.gameObject.SetActive(sale == 1);
            if (TryGetComponent(out BoxCollider box)) box.enabled = sale == 1;
            if (sticker != null) sticker.gameObject.SetActive(sale == 1);
        }
        if (sale == 0 || sticker == null) return;
        // 0 = affordable, 1 = too dear, 2 = owned (a chart on the chart, an upgrade at Tier 3), 3 = waiting for the story
        // (Tier 3). Upgrade cards also change with the tier. Only rebuilt when that changes.
        int state = OnChart || UpgradeOwned ? 2 : UpgradeLocked ? 3 : Purse < Price ? 1 : 0;
        if (IsUpgrade) state += 10 * NextTier;
        if (state == shownState) return;
        shownState = state;
        string label = IsLocation ? location : IsUpgrade ? BoatUpgrades.Label(upgrade, Mathf.Min(NextTier, BoatUpgrades.MaxTier)) : null;
        if (state % 10 == 2) { sticker.Set(label); sticker.SetColours(Slate, Cream); return; }   // owned: just the name, dimmed
        sticker.Set(Price.ToString(), withGem: true, beforeGem: label);
        if (state % 10 == 3) sticker.SetColours(Slate, Cream);                                   // not yet: dimmed
        else sticker.SetColours(Cream, state % 10 == 1 ? Coral : Navy);
    }

#if UNITY_EDITOR
    // ============ Editor: build what's on show ============
    // The item's held model (or a chart card) under "Display", sitting on this object's spot; the look-at box fitted
    // round it; the price sticker just above it.
    [ContextMenu("Refresh Display")]
    public void RefreshDisplay()
    {
        Transform old = transform.Find("Display");
        if (old != null) UnityEditor.Undo.DestroyObjectImmediate(old.gameObject);
        var display = new GameObject("Display").transform;
        UnityEditor.Undo.RegisterCreatedObjectUndo(display.gameObject, "Refresh shop display");
        display.SetParent(transform, false);

        if (IsUpgrade)
        {
            // An upright card pinned on the wall (it faces this object's forward), cream with an amber border.
            Card(display, new Vector3(0f, 0.22f, 0f), new Vector3(0.3f, 0.4f, 0.016f), "Shop_UpgradeCard_Mat", new Color32(0xF4, 0xEF, 0xE4, 0xFF));
            Card(display, new Vector3(0f, 0.22f, -0.008f), new Vector3(0.34f, 0.44f, 0.008f), "Shop_UpgradeEdge_Mat", new Color32(0xF5, 0xA6, 0x23, 0xFF));
        }
        else if (IsAmmo)
        {
            // A box of rounds: tan with a band (coral for shotgun shells, amber for bullets), and a small copy of its gun
            // lying on the lid, so you can tell which gun it's for without words.
            bool shells = ammoFor.weapon != null && ammoFor.weapon.pellets > 1;
            Card(display, new Vector3(0f, 0.035f, 0f), new Vector3(0.12f, 0.07f, 0.08f), "Shop_AmmoBox_Mat", new Color32(0xC9, 0xA4, 0x6A, 0xFF));
            Card(display, new Vector3(0f, 0.035f, 0f), new Vector3(0.124f, 0.024f, 0.084f), shells ? "Shop_AmmoShells_Mat" : "Shop_AmmoBullets_Mat",
                 shells ? new Color32(0xE0, 0x50, 0x3F, 0xFF) : new Color32(0xF5, 0xA6, 0x23, 0xFF));
            if (ammoFor.heldModel != null)
            {
                var gun = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(ammoFor.heldModel, display);
                foreach (Collider c in gun.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
                gun.transform.localRotation = Quaternion.Euler(0f, 90f, 90f);   // on its side, along the box
                Bounds full = WorldBounds(gun.transform);
                float length = Mathf.Max(0.01f, Mathf.Max(full.size.x, full.size.z));
                gun.transform.localScale = Vector3.one * Mathf.Min(0.35f, 0.14f / length);   // about as long as the box
                Bounds g = WorldBounds(gun.transform);
                Vector3 lid = transform.TransformPoint(new Vector3(0f, 0.07f, 0f));
                gun.transform.position += new Vector3(lid.x - g.center.x, lid.y - g.min.y, lid.z - g.center.z);
            }
        }
        else if (IsLocation || item == null || item.heldModel == null)
        {
            // A cream chart card lying flat, with a teal border (placeholder for a real chart prop).
            Card(display, new Vector3(0f, 0.008f, 0f), new Vector3(0.44f, 0.016f, 0.32f), "Shop_Chart_Mat", new Color32(0xF4, 0xEF, 0xE4, 0xFF));
            Card(display, new Vector3(0f, 0.004f, 0f), new Vector3(0.48f, 0.008f, 0.36f), "Shop_ChartEdge_Mat", new Color32(0x4F, 0xC1, 0xB6, 0xFF));
        }
        else
        {
            var model = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(item.heldModel, display);
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            // Sit it on this spot: lift it so its lowest point is at the offer's origin (centre-pivot models too).
            Bounds world = WorldBounds(display);
            display.position += Vector3.up * (transform.position.y - world.min.y);
        }

        Bounds b = WorldBounds(display);
        var box = GetComponent<BoxCollider>();
        box.isTrigger = true;   // only what you look at; nothing bumps into it
        box.center = transform.InverseTransformPoint(b.center);
        box.size = new Vector3(b.size.x, b.size.y, b.size.z) + Vector3.one * 0.06f;

        if (priceTag == null)
        {
            var tagGo = new GameObject("PriceTag");
            UnityEditor.Undo.RegisterCreatedObjectUndo(tagGo, "Refresh shop display");
            tagGo.transform.SetParent(transform, false);
            priceTag = tagGo.AddComponent<TextMeshPro>();
        }
        // The tag's look, applied every refresh (so older tags get it too): TT Trailers Bold, readable across the room.
        WorldFonts.Use(priceTag);
        priceTag.rectTransform.sizeDelta = new Vector2(0.9f, 0.45f);
        priceTag.alignment = TextAlignmentOptions.Bottom;
        priceTag.enableAutoSizing = true;
        priceTag.fontSizeMin = 0.4f;
        priceTag.fontSizeMax = 1.6f;
        priceTag.color = new Color32(0xF4, 0xEF, 0xE4, 0xFF);
        priceTag.outlineWidth = 0.15f;
        priceTag.outlineColor = new Color32(0x0F, 0x1B, 0x26, 0xFF);
        priceTag.transform.position = new Vector3(b.center.x, b.max.y + 0.2f, b.center.z);
        priceTag.text = $"<mark=#0F1B26CC> {DisplayName} \n <color=#F5A623>{Price} Sea Glass</color> </mark>";
        UnityEditor.EditorUtility.SetDirty(this);
    }

    private static Bounds WorldBounds(Transform root)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(root.position, Vector3.one * 0.2f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private static void Card(Transform parent, Vector3 pos, Vector3 size, string matName, Color colour)
    {
        GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(c.GetComponent<Collider>());
        c.transform.SetParent(parent, false);
        c.transform.localPosition = pos;
        c.transform.localScale = size;
        c.GetComponent<Renderer>().sharedMaterial = ShopMaterial(matName, colour);
    }

    /// <summary>Editor: a plain URP Lit material saved in Assets/Art/World/Shop (made once, then reused).</summary>
    public static Material ShopMaterial(string matName, Color colour)
    {
        const string folder = "Assets/Art/World/Shop";
        if (!UnityEditor.AssetDatabase.IsValidFolder(folder)) UnityEditor.AssetDatabase.CreateFolder("Assets/Art/World", "Shop");
        string path = $"{folder}/{matName}.mat";
        var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Smoothness", 0.1f);
        mat.enableInstancing = true;
        UnityEditor.AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
#endif
}
