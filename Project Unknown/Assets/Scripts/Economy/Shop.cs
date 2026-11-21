// Lanternwake - Shop
// One shop building (week 6): the goods on its shelves, floor and walls (ShopOffer, each with a price tag) and the
// shopkeeper behind the counter (Shopkeeper, who also buys whatever you're holding). Look at a good and hold E to buy.
// The host checks every purchase — close enough, enough Sea Glass in the crew purse, a place not already on the chart —
// then takes the Sea Glass and hands it over: into your hotbar (onto a stack with room, else a free slot), or onto the
// counter if your hands are full. Goods can be bought as often as you like; Locations only once for the whole crew.
// This sits on the building's "ShopNet" child; the offers and the shopkeeper are found anywhere under the building.
// Lanternwake → Economy → Build Shop At Scene View makes one (a placeholder building until the real model arrives).
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

public class Shop : NetworkBehaviour
{
    [Tooltip("The building: every ShopOffer and the Shopkeeper under it belong to this shop. Empty = this object's parent.")]
    [SerializeField] private Transform building;
    [Tooltip("Where a bought item appears when the buyer's hands and hotbar are full (on the counter).")]
    [SerializeField] private Transform counterDrop;
    [Tooltip("Host check: how close the buyer must be to what they buy or sell (m). A bit more than your reach, for lag.")]
    [SerializeField, Min(1f)] private float maxDistance = 4.5f;

    private ShopOffer[] offers = new ShopOffer[0];
    private Shopkeeper keeper;

    private void Awake()
    {
        if (building == null) building = transform.parent != null ? transform.parent : transform;
        // Same hierarchy on every PC, so offer number i is the same good everywhere (that's what the host is sent).
        offers = building.GetComponentsInChildren<ShopOffer>(true);
        for (int i = 0; i < offers.Length; i++) offers[i].Bind(this, i);
        keeper = building.GetComponentInChildren<Shopkeeper>(true);
        if (keeper != null) keeper.Bind(this);
    }

    public void RequestBuy(ShopOffer offer)
    {
        if (offer != null) BuyServerRpc(offer.Index);
    }

    public void RequestSellHeld() => SellHeldServerRpc();

    // ============ Host ============
    [ServerRpc(RequireOwnership = false)]
    private void BuyServerRpc(int index, NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;   // the player object the spawner gave this connection
        if (player == null || index < 0 || index >= offers.Length) return;
        ShopOffer offer = offers[index];
        if (Vector3.Distance(player.transform.position, offer.transform.position) > maxDistance) return;   // too far: refuse

        CrewPurse purse = CrewPurse.Instance;
        if (purse == null) { TellTargetRpc(caller, "The shop can't take Sea Glass (no CrewPurse in the scene)"); return; }
        string blocked = offer.BlockedReason(purse.SeaGlass);
        if (blocked != null) { TellTargetRpc(caller, blocked); return; }   // another crewmate spent it, or bought the place

        if (offer.IsLocation)
        {
            CrewChart chart = CrewChart.Instance;
            if (chart == null) { TellTargetRpc(caller, "No chart to mark it on (no CrewChart in the scene)"); return; }
            if (!purse.TrySpend(offer.Price)) return;
            chart.Reveal(offer.Location);
            LocationBoughtObserversRpc(index);
            return;
        }

        if (offer.Item == null || offer.Item.worldPrefab == null) return;
        if (!purse.TrySpend(offer.Price)) return;
        PlayerInventory inventory = player.GetComponent<PlayerInventory>();
        bool inHands = inventory != null && inventory.Give(offer.Item);
        if (!inHands)
        {
            // Hands and hotbar full: it waits on the counter for you.
            Vector3 at = counterDrop != null ? counterDrop.position : offer.transform.position + Vector3.up * 0.3f;
            GameObject go = Instantiate(offer.Item.worldPrefab, at, counterDrop != null ? counterDrop.rotation : Quaternion.identity);
            ServerManager.Spawn(go);
        }
        BoughtTargetRpc(caller, index, inHands);
    }

    [ServerRpc(RequireOwnership = false)]
    private void SellHeldServerRpc(NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;
        if (player == null || keeper == null || CrewPurse.Instance == null) return;
        if (Vector3.Distance(player.transform.position, keeper.transform.position) > maxDistance) return;
        PlayerInventory inventory = player.GetComponent<PlayerInventory>();
        ItemData sold = inventory != null ? inventory.TakeHeldForSale() : null;   // null: empty hands, or worth nothing
        if (sold == null) return;
        CrewPurse.Instance.Add(sold.seaGlassValue);
        KeeperBoughtObserversRpc(sold.Id, sold.seaGlassValue, CrewPurse.Instance.SeaGlass);
    }

    // ============ What players see ============
    [TargetRpc]
    private void BoughtTargetRpc(NetworkConnection conn, int index, bool inHands)
    {
        if (index < 0 || index >= offers.Length) return;
        ShopOffer offer = offers[index];
        GameHud.ShowToast(inHands ? $"Bought {offer.DisplayName}  ·  −{offer.Price} Sea Glass"
                                  : $"{offer.DisplayName} is on the counter (your hands are full)");
    }

    [TargetRpc]
    private void TellTargetRpc(NetworkConnection conn, string text) => GameHud.ShowToast(text);

    // The whole crew hears about a new place on the chart.
    [ObserversRpc]
    private void LocationBoughtObserversRpc(int index)
    {
        if (index >= 0 && index < offers.Length) GameHud.ShowToast($"{offers[index].Location} is on the crew's chart now");
    }

    // Everyone: the purse goes up (the total comes with it, like the sell bell), and the shopkeeper nods and thanks you.
    [ObserversRpc]
    private void KeeperBoughtObserversRpc(string itemId, int value, int total)
    {
        GameHud.SetPurse(total);
        GameHud.ShowPurseGain(value);
        ItemData item = ItemData.Find(itemId);
        GameHud.ShowToast($"Sold {(item != null ? item.displayName : itemId)}  ·  +{value} Sea Glass");
        if (keeper != null) keeper.React();
    }
}
