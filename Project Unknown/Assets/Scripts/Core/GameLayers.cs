// Lanternwake - GameLayers
// The "Item" layer: every dropped item (WorldItem) is put on it, and players never collide with it, so you walk
// through loot instead of standing on it, stacking crates to climb, or getting pushed around by them (decided 17 Nov).
// Items still land on the deck, the dock and each other, and the look ray still finds them to pick up.
// The layer itself is made once in Unity: Project Settings → Tags and Layers → an empty User Layer → "Item".
using UnityEngine;

public static class GameLayers
{
    /// <summary>The Item layer's number, or -1 if it hasn't been added in Tags and Layers yet.</summary>
    public static int Item { get; private set; } = -1;

    /// <summary>Bit mask of the Item layer (0 if it's missing), for adding to or removing from ray masks.</summary>
    public static int ItemMask => Item >= 0 ? 1 << Item : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Setup()
    {
        Item = LayerMask.NameToLayer("Item");
        int player = LayerMask.NameToLayer("Player");
        if (Item < 0)
        {
            Debug.LogWarning("[GameLayers] No \"Item\" layer: players can still stand on dropped items. " +
                             "Add it in Project Settings → Tags and Layers (any empty User Layer).");
            return;
        }
        if (player >= 0) Physics.IgnoreLayerCollision(player, Item, true);   // CharacterControllers obey this too
    }

    /// <summary>Puts an object and all its children on the Item layer (no-op without the layer).</summary>
    public static void SetItemLayer(GameObject root)
    {
        if (Item < 0 || root == null) return;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Item;
    }
}
