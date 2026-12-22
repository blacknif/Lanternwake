// Lanternwake - Shop
// One shop building (week 6): the goods on its shelves, floor and walls (ShopOffer, each with a price tag) and the
// shopkeeper behind the counter (Shopkeeper, who also buys whatever you're holding). Look at a good and hold E to buy.
// The host checks every purchase — close enough, enough Sea Glass in the crew purse, a place not already on the chart —
// then takes the Sea Glass and hands it over: into your hotbar (onto a stack with room, else a free slot), or onto the
// counter if your hands are full. Goods can be bought as often as you like; Locations only once for the whole crew;
// boat upgrades (cards on the wall) one tier at a time, for the whole crew; boxes of rounds straight into your gun.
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
        // The name over the door: an amber SHOP sticker on the sign board, where the old text sits (hidden).
        Transform sign = building.Find("ShopName");
        if (sign != null && sign.GetComponent<TMPro.TextMeshPro>() != null)
        {
            WorldSticker sticker = WorldSticker.Create(sign.parent, "ShopSticker", 0.26f, new Color32(0xF5, 0xA6, 0x23, 0xFF),
                                                       new Color32(0x0F, 0x1B, 0x26, 0xFF), WorldSticker.Facing.Fixed);
            sticker.transform.SetPositionAndRotation(sign.position, sign.rotation);
            sticker.Set("SHOP");
            sign.gameObject.SetActive(false);
        }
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
        PlayerInventory buyer = player.GetComponent<PlayerInventory>();
        string blocked = offer.BlockedReason(purse.SeaGlass, buyer);
        if (blocked != null) { TellTargetRpc(caller, blocked); return; }   // another crewmate spent it, or bought the place

        if (offer.IsAmmo)
        {
            // Rounds: the buyer's gun gets its spare rounds filled (what's loaded stays; they reload as usual).
            int slot = ShopOffer.AmmoSlot(buyer, offer.AmmoFor, out _);
            if (slot < 0 || !purse.TrySpend(offer.Price)) return;
            buyer.SetAmmo(slot, offer.AmmoFor.weapon.FullAmmo, buyer.Slot(slot).Loaded);
            return;
        }

        if (offer.IsUpgrade)
        {
            // A boat upgrade: the next tier, for the whole crew (BlockedReason above already checked it isn't maxed).
            if (!purse.TrySpend(offer.Price)) return;
            if (!BoatUpgrades.Instance.Raise(offer.Upgrade)) purse.Add(offer.Price);   // raced to Tier 3: refund
            return;
        }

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
            GameObject go = WorldItem.FromPool(offer.Item.worldPrefab, at, counterDrop != null ? counterDrop.rotation : Quaternion.identity);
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
        int grade = 0;
        ItemData sold = inventory != null ? inventory.TakeHeldForSale(out grade) : null;   // null: empty hands, or worth nothing
        if (sold == null) return;
        int price = sold.SellPrice(grade);   // a creature part: more for a cleaner kill
        if (ShopRequests.Instance != null) price += ShopRequests.Instance.OnSold(new[] { sold.Id });   // + a finished order's bonus
        CrewPurse.Instance.Add(price);
        KeeperBoughtObserversRpc(sold.Id, price, CrewPurse.Instance.SeaGlass);
        SellZone.RaiseSold();
    }

    // ============ What players see ============
    // Few words (Chu, 24 Nov): the purse pops "-20" by itself and the item shows up in your hotbar; only an item that
    // couldn't reach your hands needs a note.
    [TargetRpc]
    private void BoughtTargetRpc(NetworkConnection conn, int index, bool inHands)
    {
        if (!inHands) GameHud.ShowToast("On the counter");
    }

    [TargetRpc]
    private void TellTargetRpc(NetworkConnection conn, string text) => GameHud.ShowToast(text);

    // A new place on the chart: it appears on the radar and the map table, no message needed.
    [ObserversRpc]
    private void LocationBoughtObserversRpc(int index) { }

    // Everyone: the purse goes up (the total comes with it, like the sell bell), and the shopkeeper nods and thanks you.
    [ObserversRpc]
    private void KeeperBoughtObserversRpc(string itemId, int value, int total)
    {
        GameHud.SetPurse(total);   // pops "+15" by itself
        if (keeper != null) keeper.React();
    }
}
