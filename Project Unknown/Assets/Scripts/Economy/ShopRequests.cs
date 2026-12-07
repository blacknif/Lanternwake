// Lanternwake - ShopRequests
// The shopkeeper's orders ("2 Glass Floats, +50"): the board on the shop wall offers a few, and the crew accepts up to
// a limit by pressing E on one (RequestBoardRow); hold E on an accepted one to give it back. Accepted orders show top
// right on everyone's HUD (HudOrders) and never expire; untaken ones are swapped for new ones at dawn. A finished order
// pays its Bonus (bigger for bigger orders), stays ticked for a few seconds, then leaves and the board is topped up.
// Taken orders are filled by handing items in at the board (E on a taken row), or by selling them at the bell or to the
// shopkeeper (Jovan, 8 Dec): each item pays its normal price (stars too), the bonus once the order is complete.
// Orders nobody took count nothing. The host runs the rules (RequestBook) and owns the list; it's a SyncList, so
// late joiners get it too, and the world save keeps it.
// Lanternwake → Economy → Add Shop Request Board makes this scene object (NetworkObject + ShopRequests) and the board.
using System;
using System.Collections.Generic;
using FishNet;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

/// <summary>One order as it travels over the network and into the save (RequestBook's Request, with the item's id).</summary>
[Serializable]
public struct RequestEntry
{
    public string ItemId;
    public int Count;
    public int Progress;
    public int Bonus;
    public bool Accepted;

    public bool Done => Progress >= Count;
}

public class ShopRequests : NetworkBehaviour
{
    [Serializable]
    public class PoolItem
    {
        public ItemData item;
        [Min(1)] public int maxCount = 2;
    }

    [Tooltip("What the shopkeeper may ask for (only things the crew can find in the Shallows), and at most how many.")]
    [SerializeField] private List<PoolItem> pool = new List<PoolItem>();
    [Tooltip("Orders on the board at a time (taken ones included).")]
    [SerializeField, Min(1)] private int offered = 4;
    [Tooltip("How many orders the crew can have taken at once.")]
    [SerializeField, Min(1)] private int maxAccepted = 2;
    [Tooltip("Sea Glass bonus per item an order asks for, paid when it's complete (an order for 2 pays twice this).")]
    [SerializeField, Min(0)] private int bonusPerItem = 25;
    [Tooltip("Seconds a finished order stays ticked before it leaves and the board is topped up.")]
    [SerializeField, Min(0f)] private float newOrdersDelay = 6f;
    [Tooltip("The host only takes a hand-in from a player this close to the board (m). A bit more than reach, for lag.")]
    [SerializeField, Min(1f)] private float maxHandInDistance = 5f;

    public static ShopRequests Instance { get; private set; }

    private readonly SyncList<RequestEntry> open = new SyncList<RequestEntry>();
    public IReadOnlyList<RequestEntry> Open => open;
    /// <summary>True while the crew can take another order (every PC can tell: the list is synced).</summary>
    public bool CanAcceptMore => RequestBook.AcceptedCount(ToRules()) < maxAccepted;
    /// <summary>Goes up each time the list changes on this PC (the board redraws when it sees a new number).</summary>
    public int Version { get; private set; }

    private static RequestsSave pendingLoad;
    // Host
    private int day = int.MinValue, round;
    private bool started;
    private float serverSince = -1f;
    private readonly Dictionary<string, float> doneSince = new Dictionary<string, float>();   // finished orders, by item

    private void Awake() => open.OnChange += (_, _, _, _, _) => Version++;

    public override void OnStartNetwork()
    {
        base.OnStartNetwork();
        Instance = this;
    }

    public override void OnStopNetwork()
    {
        base.OnStopNetwork();
        if (Instance == this) Instance = null;
        started = false;
        serverSince = -1f;
    }

    // ============ The world save ============
    /// <summary>Host (WorldSave, while loading): today's orders as they were saved.</summary>
    public static void LoadSave(RequestsSave saved) => pendingLoad = saved;

    public RequestsSave SaveState()
    {
        var s = new RequestsSave { day = day, round = round };
        foreach (RequestEntry e in open)
            s.open.Add(new RequestSlotSave { id = e.ItemId, count = e.Count, progress = e.Progress, bonus = e.Bonus, accepted = e.Accepted });
        return s;
    }

    // ============ Host ============
    private void Update()
    {
        if (!IsServerInitialized) return;
        if (serverSince < 0f) serverSince = Time.unscaledTime;
        if (!started)
        {
            // Wait for the save, like LootBeach (so a reload keeps today's orders and their progress).
            if (WeatherSync.Instance == null || !WeatherSync.Instance.IsServerInitialized) return;
            if (!WorldSave.IsLoaded && Time.unscaledTime - serverSince < 3f) return;
            started = true;
            day = Today();
            var rules = new List<Request>();
            if (pendingLoad != null && pendingLoad.open != null)
            {
                foreach (RequestSlotSave s in pendingLoad.open)
                    rules.Add(new Request { ItemId = s.id, Count = s.count, Progress = s.progress, Bonus = s.bonus, Accepted = s.accepted });
                if (pendingLoad.day == day) round = pendingLoad.round;
                else RequestBook.DropUntaken(rules);   // saved on an earlier day: only the taken orders carry over
            }
            pendingLoad = null;
            RequestBook.Refill(rules, offered, day * 7919 + round, Pool(), bonusPerItem);
            SetAll(rules);
            return;
        }

        int today = Today();
        if (today != day)
        {
            // Dawn: orders nobody took make way for new ones; taken ones stay until they're done.
            day = today;
            round = 0;
            List<Request> rules = ToRules();
            RequestBook.DropUntaken(rules);
            RequestBook.Refill(rules, offered, day * 7919 + round, Pool(), bonusPerItem);
            SetAll(rules);
            doneSince.Clear();
            return;
        }

        // A finished order stays ticked for a moment, then leaves, and a new one takes its place on the board.
        bool removed = false;
        for (int i = open.Count - 1; i >= 0; i--)
        {
            if (!open[i].Done) continue;
            if (!doneSince.TryGetValue(open[i].ItemId, out float since)) { doneSince[open[i].ItemId] = Time.time; continue; }
            if (Time.time - since < newOrdersDelay) continue;
            doneSince.Remove(open[i].ItemId);
            open.RemoveAt(i);
            removed = true;
        }
        if (removed)
        {
            round++;
            List<Request> rules = ToRules();
            RequestBook.Refill(rules, offered, day * 7919 + round, Pool(), bonusPerItem);
            for (int i = open.Count; i < rules.Count; i++) open.Add(ToEntry(rules[i]));
        }
    }

    // ============ Taking and giving back orders (any player, from the board) ============
    /// <summary>Your PC (RequestBoardRow): take the order in this board slot for the crew.</summary>
    public void Accept(int index)
    {
        if (index >= 0 && index < open.Count) AcceptServerRpc(index, open[index].ItemId);
    }

    /// <summary>Your PC (RequestBoardRow): give a taken order back to the board (what's done so far is kept).</summary>
    public void GiveBack(int index)
    {
        if (index >= 0 && index < open.Count) GiveBackServerRpc(index, open[index].ItemId);
    }

    // The item id travels too: if the board changed in the meantime (an order finished and left), the slot may hold
    // a different order now, and nothing happens rather than the wrong one being taken.
    [ServerRpc(RequireOwnership = false)]
    private void AcceptServerRpc(int index, string itemId)
    {
        if (index < 0 || index >= open.Count || open[index].ItemId != itemId) return;
        if (!RequestBook.CanAccept(ToRules(), index, maxAccepted)) return;
        RequestEntry e = open[index];
        e.Accepted = true;
        open[index] = e;
    }

    [ServerRpc(RequireOwnership = false)]
    private void GiveBackServerRpc(int index, string itemId)
    {
        if (index < 0 || index >= open.Count || open[index].ItemId != itemId || !open[index].Accepted || open[index].Done) return;
        RequestEntry e = open[index];
        e.Accepted = false;
        open[index] = e;
    }

    // ============ Handing in (any player, at the board) ============
    /// <summary>Your PC (RequestBoardRow): hand in what you carry for the taken order in this board slot.</summary>
    public void HandIn(int index)
    {
        if (index >= 0 && index < open.Count) HandInServerRpc(index, open[index].ItemId);
    }

    /// <summary>What handing in would pay right now: the items' prices, plus the bonus if it completes the order
    /// (your PC, for the prompt; the host works it out again for real). 0 = you carry none of it.</summary>
    public static int HandInValue(RequestEntry e, PlayerInventory inventory)
    {
        if (inventory == null || !e.Accepted || e.Done) return 0;
        ItemData item = ItemData.Find(e.ItemId);
        if (item == null) return 0;
        var grades = new List<int>();
        int n = inventory.CollectForOrder(e.ItemId, e.Count - e.Progress, grades, take: false);
        if (n == 0) return 0;
        int value = 0;
        foreach (int g in grades) value += item.SellPrice(g);
        return value + (e.Progress + n >= e.Count ? e.Bonus : 0);
    }

    [ServerRpc(RequireOwnership = false)]
    private void HandInServerRpc(int index, string itemId, NetworkConnection caller = null)
    {
        NetworkObject player = caller?.FirstObject;   // the player object the spawner gave this connection
        if (player == null || CrewPurse.Instance == null) return;
        if (index < 0 || index >= open.Count || open[index].ItemId != itemId) return;   // the board changed meanwhile
        RequestEntry e = open[index];
        if (!e.Accepted || e.Done) return;
        RequestBoardSign board = RequestBoardSign.Main;
        if (board != null && Vector3.Distance(player.transform.position, board.transform.position) > maxHandInDistance) return;
        ItemData item = ItemData.Find(itemId);
        PlayerInventory inventory = player.GetComponent<PlayerInventory>();
        if (item == null || inventory == null) return;

        var grades = new List<int>();
        int n = inventory.CollectForOrder(itemId, e.Count - e.Progress, grades, take: true);
        if (n == 0) return;
        int value = 0;
        foreach (int g in grades) value += item.SellPrice(g);   // a creature part: more for a cleaner kill

        // Only this order counts what was handed in (the rules fill the first taken order for that item: this one,
        // since an item is never on the board twice).
        List<Request> rules = ToRules();
        var ids = new List<string>();
        for (int i = 0; i < n; i++) ids.Add(itemId);
        value += RequestBook.Fulfil(rules, ids);
        e.Progress = rules[index].Progress;
        open[index] = e;   // setting the entry is what sends it to everyone

        CrewPurse.Instance.Add(value);
        HandedInObserversRpc(CrewPurse.Instance.SeaGlass, e.Done);
        SellZone.RaiseSold();   // Bearing cheers for a sale
    }

    // Everyone: the purse pops "+value" by itself; coins when an order is complete, a softer sound for part of one.
    [ObserversRpc]
    private void HandedInObserversRpc(int total, bool done)
    {
        GameHud.SetPurse(total);
        Sfx.Play2D(done ? "coins" : "pickup", done ? 0.8f : 0.6f);
    }

    /// <summary>Host (SellZone, Shop): these items were just sold. Counts them against the taken orders and returns
    /// the bonus earned (orders this sale completed).</summary>
    [Server]
    public int OnSold(IEnumerable<string> soldIds)
    {
        List<Request> rules = ToRules();
        int earned = RequestBook.Fulfil(rules, soldIds);
        for (int i = 0; i < rules.Count; i++)
            if (rules[i].Progress != open[i].Progress)
            {
                RequestEntry e = open[i];
                e.Progress = rules[i].Progress;
                open[i] = e;   // setting the entry is what sends it to everyone
            }
        return earned;
    }

    // ============ Between the synced list and the rules ============
    private List<Request> ToRules()
    {
        var rules = new List<Request>();
        foreach (RequestEntry e in open)
            rules.Add(new Request { ItemId = e.ItemId, Count = e.Count, Progress = e.Progress, Bonus = e.Bonus, Accepted = e.Accepted });
        return rules;
    }

    private static RequestEntry ToEntry(Request r) =>
        new RequestEntry { ItemId = r.ItemId, Count = r.Count, Progress = r.Progress, Bonus = r.Bonus, Accepted = r.Accepted };

    private void SetAll(List<Request> rules)
    {
        open.Clear();
        foreach (Request r in rules) open.Add(ToEntry(r));
    }

    private List<RequestPoolEntry> Pool()
    {
        var entries = new List<RequestPoolEntry>();
        foreach (PoolItem p in pool)
            if (p != null && p.item != null) entries.Add(new RequestPoolEntry(p.item.Id, p.maxCount));
        return entries;
    }

    private static int Today() => WeatherSync.Instance != null ? Mathf.FloorToInt((float)(WeatherSync.Instance.Day - 0.25)) : 0;

    // ============ Test tools (right-click the component's header during Play, as the host) ============
    [ContextMenu("Host: New Orders Now (test)")]
    private void NewOrdersForTesting()
    {
        if (!IsServerInitialized) { Debug.Log("[ShopRequests] Only the host, during Play."); return; }
        round++;
        List<Request> rules = ToRules();
        RequestBook.DropUntaken(rules);   // like a dawn: taken orders stay
        RequestBook.Refill(rules, offered, day * 7919 + round, Pool(), bonusPerItem);
        SetAll(rules);
    }
}
