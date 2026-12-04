// Lanternwake - WorldSave
// The host's world save: loads the chosen slot when a game starts, and saves it when the boat moors at a dock, every
// few minutes, when the host leaves and when the game closes. Guests do nothing here — the host's save holds the
// whole crew's world, and everything in it reaches guests through the usual SyncVars.
// Items: everything lying on the boat is saved where it lies, and each player's hotbar is saved under their name —
// a guest who rejoins with the same name gets theirs back. Items loose in the sea or on land aren't saved.
// Put it on an empty scene object "WorldSave" in the Game scene (no NetworkObject needed).
using System;
using System.Collections;
using System.Collections.Generic;
using FishNet;
using UnityEngine;

public class WorldSave : MonoBehaviour
{
    public static WorldSave Instance { get; private set; }

    [Tooltip("The slot used when the game wasn't started from the menu's slot cards (0 = slot 1), e.g. playing the " +
             "Game scene straight from the editor.")]
    [SerializeField, Range(0, SaveSlots.Count - 1)] private int fallbackSlot = 0;
    [Tooltip("Minutes between autosaves.")]
    [SerializeField, Min(0.5f)] private float autosaveMinutes = 5f;
    [Tooltip("Seconds to wait for the purse, chart, map and clock to start before loading anyway (one is missing).")]
    [SerializeField] private float readyTimeout = 3f;

    private int slot = -1;
    private bool loaded;
    private float serverSince = -1f, nextAutosave;
    private WorldSaveData current;   // the last save read or written: keeps fields this version doesn't use yet
    private BoatMooring mooring;
    private Dock lastMoored;
    // Hotbars by player name: from the save, updated whenever a player leaves or the game saves.
    private readonly Dictionary<string, PlayerItemsSave> playerItems = new Dictionary<string, PlayerItemsSave>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<PlayerIdentity> handedBack = new HashSet<PlayerIdentity>();   // got their saved hotbar this game
    private readonly List<PlayerIdentity> arrivedEarly = new List<PlayerIdentity>();       // named before the save loaded

    public int Slot => slot;
    /// <summary>Host: how far the story has got (0 = start, 1 = Old Snapjaw beaten, 2 = Shallows lighthouse lit).
    /// Kept in the save.</summary>
    public int StoryStage
    {
        get => current != null ? current.storyStage : 0;
        set { if (current == null) current = new WorldSaveData(); current.storyStage = Mathf.Max(0, value); }
    }
    /// <summary>Host: a story detail kept in the save (e.g. "Shallows heart placed").</summary>
    public bool HasFlag(string flag) => current != null && current.flags != null && current.flags.Contains(flag);

    public void SetFlag(string flag)
    {
        if (current == null) current = new WorldSaveData();
        if (current.flags == null) current.flags = new List<string>();
        if (!current.flags.Contains(flag)) current.flags.Add(flag);
    }

    public void ClearFlag(string flag)
    {
        if (current != null && current.flags != null) current.flags.Remove(flag);
    }

    /// <summary>The slot has been read (or there was nothing to read): creature spawners wait for this.</summary>
    public static bool IsLoaded => Instance != null && Instance.loaded;

    private void Awake()
    {
        Instance = this;
        RelayConnector.BeforeLeave += SaveNow;
        PlayerIdentity.NameArrived += OnNameArrived;
        PlayerIdentity.Leaving += OnLeaving;
    }

    private void OnDestroy()
    {
        RelayConnector.BeforeLeave -= SaveNow;
        PlayerIdentity.NameArrived -= OnNameArrived;
        PlayerIdentity.Leaving -= OnLeaving;
        if (Instance == this) Instance = null;
    }

    private void OnApplicationQuit() => SaveNow();   // closing the game window (or stopping Play) while hosting

    private void Update()
    {
        if (!InstanceFinder.IsServerStarted) { serverSince = -1f; return; }
        if (serverSince < 0f) serverSince = Time.unscaledTime;

        if (!loaded)
        {
            // Load only once the things we fill have set up their new-game values, or they'd overwrite ours.
            if (Ready() || Time.unscaledTime - serverSince > readyTimeout) Begin();
            return;
        }

        if (Time.unscaledTime >= nextAutosave) SaveNow();

        // Moored at a dock: a safe moment to save.
        Dock moored = mooring != null ? mooring.MooredAt : null;
        if (moored != null && moored != lastMoored) SaveNow();
        lastMoored = moored;
    }

    private static bool Ready() =>
        CrewPurse.Instance != null && CrewPurse.Instance.IsServerInitialized &&
        CrewChart.Instance != null && CrewChart.Instance.IsServerInitialized &&
        CrewMap.Instance != null && CrewMap.Instance.IsServerInitialized &&
        WeatherSync.Instance != null && WeatherSync.Instance.IsServerInitialized;

    private void Begin()
    {
        loaded = true;
        slot = SaveSlots.Valid(SessionInfo.SaveSlot) ? SessionInfo.SaveSlot : fallbackSlot;
        mooring = FindAnyObjectByType<BoatMooring>();
        lastMoored = mooring != null ? mooring.MooredAt : null;   // starting moored isn't a reason to save
        nextAutosave = Time.unscaledTime + autosaveMinutes * 60f;

        current = SaveSlots.Load(slot);
        CreatureSpawner.LoadAll(current != null ? current.spawners : null);
        LootBeach.LoadAll(current != null ? current.lootBeaches : null);
        if (current == null)
        {
            current = new WorldSaveData();
            Debug.Log($"[WorldSave] Slot {slot + 1}: new voyage.");
        }
        else
        {
            Apply(current);
            playerItems.Clear();
            foreach (PlayerItemsSave p in current.players)
                if (p != null && !string.IsNullOrEmpty(p.name)) playerItems[p.name] = p;
            if (current.hasBoatItems) StartCoroutine(LoadBoatItems(current.boatItems));
            Debug.Log($"[WorldSave] Slot {slot + 1} loaded: day {current.DayNumber}, {current.seaGlass} Sea Glass, " +
                      $"{current.charts.Count} charts, {current.explored.Count} map points, " +
                      $"{(current.hasBoatItems ? current.boatItems.Count : 0)} items on the boat, {playerItems.Count} hotbars.");
        }
        foreach (PlayerIdentity p in arrivedEarly) if (p != null) HandBack(p);
        arrivedEarly.Clear();
    }

    // ============ Hotbars, by name ============
    private void OnNameArrived(PlayerIdentity player)
    {
        if (!InstanceFinder.IsServerStarted || player == null) return;
        if (!loaded) { arrivedEarly.Add(player); return; }
        HandBack(player);
    }

    private void HandBack(PlayerIdentity player)
    {
        if (!handedBack.Add(player)) return;
        if (!playerItems.TryGetValue(player.PlayerName, out PlayerItemsSave items)) return;
        if (player.TryGetComponent(out PlayerInventory inventory)) inventory.LoadItems(items);
        Debug.Log($"[WorldSave] {player.PlayerName} got their saved hotbar back.");
    }

    private void OnLeaving(PlayerIdentity player)
    {
        if (!loaded || player == null || !handedBack.Remove(player)) return;   // never handed back: nothing of theirs to keep
        Remember(player);
    }

    private void Remember(PlayerIdentity player)
    {
        if (player.TryGetComponent(out PlayerInventory inventory))
            playerItems[player.PlayerName] = inventory.SaveItems(player.PlayerName);
    }

    // ============ Items on the boat ============
    private static List<BoatItemSave> SaveBoatItems()
    {
        var list = new List<BoatItemSave>();
        foreach (WorldItem item in FindObjectsByType<WorldItem>(FindObjectsSortMode.None))
        {
            if (!item.IsSpawned || item.Taken || item.Data == null || item.StuckOn == null || item.StuckOn.ParentTarget == null) continue;
            Transform boat = item.StuckOn.ParentTarget.transform;
            list.Add(new BoatItemSave
            {
                id = item.Data.Id,
                position = boat.InverseTransformPoint(item.transform.position),
                rotation = Quaternion.Inverse(boat.rotation) * item.transform.rotation,
                lit = item.Lit,
                ammo = item.Ammo,
                loaded = item.Loaded,
                grade = item.Grade,
            });
        }
        return list;
    }

    // The saved items replace whatever the scene put on the boat (the starting hammers, lantern...).
    private IEnumerator LoadBoatItems(List<BoatItemSave> items)
    {
        yield return null;   // every scene item has spawned by now
        BoatDeck deck = BoatDeck.All.Count > 0 ? BoatDeck.All[0] : null;
        if (deck == null || deck.ParentTarget == null || !InstanceFinder.IsServerStarted) yield break;
        Transform boat = deck.ParentTarget.transform;

        Bounds area = HullBounds(deck);
        foreach (WorldItem item in FindObjectsByType<WorldItem>(FindObjectsSortMode.None))
        {
            if (!item.IsSpawned || item.Taken) continue;
            if (item.StuckOn != null || area.Contains(item.transform.position)) InstanceFinder.ServerManager.Despawn(item.NetworkObject);
        }

        foreach (BoatItemSave saved in items)
        {
            ItemData data = ItemData.Find(saved.id);
            if (data == null || data.worldPrefab == null) continue;
            GameObject go = Instantiate(data.worldPrefab, boat.TransformPoint(saved.position), boat.rotation * saved.rotation);
            InstanceFinder.ServerManager.Spawn(go);
            if (!go.TryGetComponent(out WorldItem placed)) continue;
            placed.SetLit(saved.lit);
            placed.SetAmmo(saved.ammo, saved.loaded);
            if (data.graded) placed.SetGrade(saved.grade);
            placed.PlaceOnBoat(deck);
        }
    }

    // The hull's colliders, reaching 3 m above the deck: anything inside is lying on (or settling onto) the boat.
    private static Bounds HullBounds(BoatDeck deck)
    {
        Bounds b = new Bounds(deck.transform.position, Vector3.zero);
        bool any = false;
        foreach (Collider c in deck.HullColliders)
        {
            if (c == null) continue;
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        b.max += Vector3.up * 3f;
        return b;
    }

    private static void Apply(WorldSaveData data)
    {
        if (WeatherSync.Instance != null) WeatherSync.Instance.LoadSave(data.day, data.weather);
        if (CrewPurse.Instance != null) CrewPurse.Instance.LoadSave(data.seaGlass);
        if (CrewChart.Instance != null) CrewChart.Instance.LoadSave(data.charts);
        if (CrewMap.Instance != null) CrewMap.Instance.LoadSave(data.explored);
        if (BoatUpgrades.Instance != null) BoatUpgrades.Instance.LoadSave(data.upgrades);
    }

    /// <summary>Host: write the save now. Does nothing on guests or before the slot has loaded.</summary>
    public void SaveNow()
    {
        if (!loaded || !InstanceFinder.IsServerStarted) return;
        nextAutosave = Time.unscaledTime + autosaveMinutes * 60f;
        WorldSaveData data = current ?? new WorldSaveData();
        if (WeatherSync.Instance != null) { data.day = WeatherSync.Instance.Day; data.weather = WeatherSync.Instance.SaveWeather(); }
        if (CrewPurse.Instance != null) data.seaGlass = CrewPurse.Instance.SeaGlass;
        if (CrewChart.Instance != null) data.charts = new List<string>(CrewChart.Instance.Known);
        if (CrewMap.Instance != null) data.explored = CrewMap.Instance.SavePoints();
        if (BoatUpgrades.Instance != null) data.upgrades = BoatUpgrades.Instance.SaveList();
        foreach (PlayerIdentity p in PlayerIdentity.OnServer) if (p != null && handedBack.Contains(p)) Remember(p);
        data.players = new List<PlayerItemsSave>(playerItems.Values);
        data.boatItems = SaveBoatItems();
        data.hasBoatItems = true;
        data.spawners = CreatureSpawner.SaveAll();
        data.lootBeaches = LootBeach.SaveAll();
        if (!SaveSlots.Write(slot, data)) return;
        current = data;
        Debug.Log($"[WorldSave] Saved slot {slot + 1}: day {data.DayNumber}, {data.seaGlass} Sea Glass.");
    }

    // ============ Test tools (right-click the component's header during Play, as the host) ============
    [ContextMenu("Host: Save Now (test)")]
    private void SaveNowForTesting()
    {
        if (!loaded) { Debug.Log("[WorldSave] Only the host, during Play."); return; }
        SaveNow();
    }

    [ContextMenu("Host: Load Slot Again (test)")]
    private void LoadAgainForTesting()
    {
        if (!loaded) { Debug.Log("[WorldSave] Only the host, during Play."); return; }
        WorldSaveData data = SaveSlots.Load(slot);
        if (data == null) { Debug.Log($"[WorldSave] Slot {slot + 1} is empty."); return; }
        current = data;
        Apply(data);
        Debug.Log($"[WorldSave] Slot {slot + 1} loaded again: day {data.DayNumber}, {data.seaGlass} Sea Glass.");
    }

    [ContextMenu("Show Save Folder")]
    private void ShowFolder()
    {
        System.IO.Directory.CreateDirectory(SaveSlots.Folder);
        Application.OpenURL("file:///" + SaveSlots.Folder.Replace('\\', '/'));
    }
}
