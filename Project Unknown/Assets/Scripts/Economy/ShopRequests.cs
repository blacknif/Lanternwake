// Lanternwake - ShopRequests
// The shopkeeper's orders: 2 a day ("2 Glass Floats"), each paying a Bonus on top of the normal price once complete.
// Sales at the bell and to the shopkeeper both count, from anyone, all day. New orders at dawn, or a few seconds after
// the last one is done. The host runs the rules (RequestBook) and owns the list; it's a SyncList, so late joiners get
// it too, and the world save keeps it. RequestBoardSign shows it on the shop wall.
// Lanternwake → Economy → Add Shop Request Board makes this scene object (NetworkObject + ShopRequests) and the board.
using System;
using System.Collections.Generic;
using FishNet;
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
    [Tooltip("Orders at a time.")]
    [SerializeField, Min(1)] private int perDay = 2;
    [Tooltip("Sea Glass on top of the sale price for each finished order (cheap placeholder until the pricing pass).")]
    [SerializeField, Min(0)] private int bonus = 10;
    [Tooltip("Seconds the finished orders stay ticked on the board before new ones replace them.")]
    [SerializeField, Min(0f)] private float newOrdersDelay = 6f;

    public static ShopRequests Instance { get; private set; }

    private readonly SyncList<RequestEntry> open = new SyncList<RequestEntry>();
    public IReadOnlyList<RequestEntry> Open => open;
    /// <summary>Goes up each time the list changes on this PC (the board redraws when it sees a new number).</summary>
    public int Version { get; private set; }

    private static RequestsSave pendingLoad;
    // Host
    private int day = int.MinValue, round;
    private bool started;
    private float serverSince = -1f, renewAt = -1f;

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
            s.open.Add(new RequestSlotSave { id = e.ItemId, count = e.Count, progress = e.Progress, bonus = e.Bonus });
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
            if (pendingLoad != null && pendingLoad.day == day && pendingLoad.open != null && pendingLoad.open.Count > 0)
            {
                round = pendingLoad.round;
                open.Clear();
                foreach (RequestSlotSave s in pendingLoad.open)
                    open.Add(new RequestEntry { ItemId = s.id, Count = s.count, Progress = s.progress, Bonus = s.bonus });
                if (AllDone()) renewAt = Time.time + newOrdersDelay;
            }
            else NewOrders();
            pendingLoad = null;
            return;
        }

        int today = Today();
        if (today != day) { day = today; round = 0; renewAt = -1f; NewOrders(); }   // dawn: a fresh list
        else if (renewAt >= 0f && Time.time >= renewAt) { renewAt = -1f; round++; NewOrders(); }
    }

    private static int Today() => WeatherSync.Instance != null ? Mathf.FloorToInt((float)(WeatherSync.Instance.Day - 0.25)) : 0;

    private void NewOrders()
    {
        var entries = new List<RequestPoolEntry>();
        foreach (PoolItem p in pool)
            if (p != null && p.item != null) entries.Add(new RequestPoolEntry(p.item.Id, p.maxCount));
        open.Clear();
        foreach (Request r in RequestBook.Generate(day * 7919 + round, perDay, entries, bonus))
            open.Add(new RequestEntry { ItemId = r.ItemId, Count = r.Count, Progress = r.Progress, Bonus = r.Bonus });
    }

    /// <summary>Host (SellZone, Shop): these items were just sold. Counts them against the orders and returns the bonus
    /// earned (orders this sale completed).</summary>
    [Server]
    public int OnSold(IEnumerable<string> soldIds)
    {
        var rules = new List<Request>();
        foreach (RequestEntry e in open) rules.Add(new Request { ItemId = e.ItemId, Count = e.Count, Progress = e.Progress, Bonus = e.Bonus });
        int earned = RequestBook.Fulfil(rules, soldIds);
        for (int i = 0; i < rules.Count; i++)
            if (rules[i].Progress != open[i].Progress)
            {
                RequestEntry e = open[i];
                e.Progress = rules[i].Progress;
                open[i] = e;   // setting the entry is what sends it to everyone
            }
        if (renewAt < 0f && RequestBook.AllDone(rules)) renewAt = Time.time + newOrdersDelay;
        return earned;
    }

    private bool AllDone()
    {
        if (open.Count == 0) return false;
        foreach (RequestEntry e in open) if (!e.Done) return false;
        return true;
    }

    // ============ Test tools (right-click the component's header during Play, as the host) ============
    [ContextMenu("Host: New Orders Now (test)")]
    private void NewOrdersForTesting()
    {
        if (!IsServerInitialized) { Debug.Log("[ShopRequests] Only the host, during Play."); return; }
        round++;
        NewOrders();
    }
}
