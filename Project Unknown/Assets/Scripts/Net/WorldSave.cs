// Lanternwake - WorldSave
// The host's world save: loads the chosen slot when a game starts, and saves it when the boat moors at a dock, every
// few minutes, when the host leaves and when the game closes. Guests do nothing here — the host's save holds the
// whole crew's world, and everything in it reaches guests through the usual SyncVars.
// Items: everything lying on the boat is saved where it lies, and each player's hotbar is saved under their name —
// a guest who rejoins with the same name gets theirs back. Items loose on land or floating are saved where they lie
// (6 Dec), except washed-up finds nobody has touched yet: their beach brings those back by itself.
// Spots (6 Dec): the boat (moored at a dock, or where it floated), and each player's spot and health under their
// name. On the boat a spot is kept relative to the boat; swimming or downed players load on the deck. A name the save
// doesn't know starts next to the host.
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
            Bounds startArea = BoatArea();   // before the boat moves: the starting items may not have settled aboard yet
            PlaceBoat(current);
            playerItems.Clear();
            foreach (PlayerItemsSave p in current.players)
                if (p != null && !string.IsNullOrEmpty(p.name)) playerItems[p.name] = p;
            StartCoroutine(LoadItems(current, startArea));
            Debug.Log($"[WorldSave] Slot {slot + 1} loaded: day {current.DayNumber}, {current.seaGlass} Sea Glass, " +
                      $"{current.charts.Count} charts, {current.explored.Count} map points, " +
                      $"{(current.hasBoatItems ? current.boatItems.Count : 0)} items on the boat, " +
                      $"{(current.hasLooseItems ? current.looseItems.Count : 0)} loose items, {playerItems.Count} hotbars.");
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
        if (!playerItems.TryGetValue(player.PlayerName, out PlayerItemsSave items))
        {
            if (current != null && current.hasBoat) PlaceNextToHost(player);   // new to this crew: join where the crew is
            return;
        }
        if (player.TryGetComponent(out PlayerInventory inventory)) inventory.LoadItems(items);
        if (player.TryGetComponent(out PlayerHealth health)) health.LoadHeart(items.heart);
        if (items.hasSpot) Place(player, items.onBoat, items.spot, items.yaw);
        Debug.Log($"[WorldSave] {player.PlayerName} got their saved hotbar back" +
                  (items.hasSpot ? (items.onBoat ? ", on the boat." : $", at {items.spot:F0}.") : "."));
    }

    private void OnLeaving(PlayerIdentity player)
    {
        if (!loaded || player == null || !handedBack.Remove(player)) return;   // never handed back: nothing of theirs to keep
        Remember(player);
    }

    private void Remember(PlayerIdentity player)
    {
        if (!player.TryGetComponent(out PlayerInventory inventory)) return;
        PlayerItemsSave save = inventory.SaveItems(player.PlayerName);
        if (player.TryGetComponent(out PlayerHealth health)) save.heart = health.IsDowned ? 0.25f : health.Heart;
        TakeSpot(player, save);
        playerItems[player.PlayerName] = save;
    }

    // ============ Spots: players and the boat ============
    private static Transform Boat(out BoatDeck deck)
    {
        deck = BoatDeck.All.Count > 0 ? BoatDeck.All[0] : null;
        return deck != null && deck.ParentTarget != null ? deck.ParentTarget.transform : null;
    }

    // Where this player is now, as a spot to save: on the boat (relative to it), on dry ground (in the world), or
    // anywhere else (swimming, downed, mid-jump off a cliff) → on the deck.
    private static void TakeSpot(PlayerIdentity player, PlayerItemsSave save)
    {
        Transform t = player.transform;
        Transform boat = Boat(out BoatDeck deck);
        bool downed = player.TryGetComponent(out PlayerHealth health) && health.IsDowned;
        bool aboard = boat != null && t.IsChildOf(boat);
        if (!downed && !aboard && OnDryGround(t.position))
        {
            save.hasSpot = true; save.onBoat = false;
            save.spot = t.position;
            save.yaw = t.eulerAngles.y;
            return;
        }
        if (boat == null) { save.hasSpot = false; return; }
        save.hasSpot = true; save.onBoat = true;
        save.spot = boat.InverseTransformPoint(aboard && !downed ? t.position : deck.RespawnPosition);
        save.yaw = Mathf.DeltaAngle(boat.eulerAngles.y, t.eulerAngles.y);
    }

    // Standing (or just above) something solid that isn't under the sea.
    private static bool OnDryGround(Vector3 feet)
    {
        Ocean ocean = Ocean.Instance;
        if (ocean != null && feet.y < ocean.GetHeight(feet) - 0.2f) return false;
        return Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, 2f, ~GameLayers.ItemMask, QueryTriggerInteraction.Ignore);
    }

    private static void Place(PlayerIdentity player, bool onBoat, Vector3 spot, float yaw)
    {
        if (player.Owner == null || !player.TryGetComponent(out PlayerMovement movement)) return;
        movement.PlaceTargetRpc(player.Owner, onBoat, spot, yaw);
    }

    // Beside the host (1 m to their right), aboard if they're aboard.
    private static void PlaceNextToHost(PlayerIdentity player)
    {
        foreach (PlayerIdentity host in PlayerIdentity.OnServer)
        {
            if (host == null || host == player || host.Owner == null || !host.Owner.IsLocalClient) continue;
            var spot = new PlayerItemsSave();
            TakeSpot(host, spot);
            if (!spot.hasSpot) return;
            Transform boat = Boat(out _);
            Vector3 right = spot.onBoat && boat != null ? Quaternion.Euler(0f, spot.yaw, 0f) * Vector3.right
                                                        : host.transform.right;
            Place(player, spot.onBoat, spot.spot + right, spot.yaw);
            Debug.Log($"[WorldSave] {player.PlayerName} is new to this crew: starting next to the host.");
            return;
        }
    }

    // The boat back where it was saved: tied to the nearest dock if it was moored, otherwise floating there, stopped.
    private void PlaceBoat(WorldSaveData data)
    {
        if (!data.hasBoat || mooring == null) return;
        Quaternion rotation = Quaternion.Euler(0f, data.boatYaw, 0f);
        mooring.transform.SetPositionAndRotation(data.boatPosition, rotation);
        if (mooring.TryGetComponent(out Rigidbody body))
        {
            body.position = data.boatPosition;
            body.rotation = rotation;
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }
        Physics.SyncTransforms();
        mooring.CastOff();
        if (data.boatMoored)
        {
            Dock nearest = null;
            float best = 40f;
            foreach (Dock dock in Dock.All)
            {
                if (dock.MooringPoint == null) continue;
                float d = Vector3.Distance(dock.MooringPoint.position, data.boatPosition);
                if (d < best) { best = d; nearest = dock; }
            }
            mooring.MoorAt(nearest);
        }
        lastMoored = mooring.MooredAt;   // loading moored isn't a reason to save
        Debug.Log($"[WorldSave] Boat {(mooring.MooredAt != null ? "moored at " + mooring.MooredAt.transform.parent?.name : "at sea")}.");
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

    // Loose items: everything lying off the boat, on land or floating, where it lies. Washed-up finds nobody has
    // touched are their beach's (LootBeach brings them back itself), so they're left out.
    private const int MaxLooseItems = 200;

    private static List<BoatItemSave> SaveLooseItems()
    {
        var list = new List<BoatItemSave>();
        foreach (WorldItem item in FindObjectsByType<WorldItem>(FindObjectsSortMode.None))
        {
            if (list.Count >= MaxLooseItems) break;
            if (!item.IsSpawned || item.Taken || item.Data == null || item.StuckOn != null || item.WashedUp) continue;
            if (item.transform.position.y < -50f) continue;   // fell out of the world
            list.Add(new BoatItemSave
            {
                id = item.Data.Id,
                position = item.transform.position,
                rotation = item.transform.rotation,
                lit = item.Lit,
                ammo = item.Ammo,
                loaded = item.Loaded,
                grade = item.Grade,
            });
        }
        return list;
    }

    private IEnumerator LoadItems(WorldSaveData data, Bounds startArea)
    {
        yield return null;   // every scene item has spawned by now
        if (!InstanceFinder.IsServerStarted) yield break;
        if (data.hasBoatItems) LoadBoatItems(data.boatItems, startArea);
        if (data.hasLooseItems)   // after the boat's clear-up, so one lying beside the boat isn't swept away with it
            foreach (BoatItemSave saved in data.looseItems) SpawnSaved(saved, saved.position, saved.rotation);
    }

    private static WorldItem SpawnSaved(BoatItemSave saved, Vector3 position, Quaternion rotation)
    {
        ItemData data = ItemData.Find(saved.id);
        if (data == null || data.worldPrefab == null) return null;
        GameObject go = WorldItem.FromPool(data.worldPrefab, position, rotation);
        InstanceFinder.ServerManager.Spawn(go);
        if (!go.TryGetComponent(out WorldItem placed)) return null;
        placed.SetLit(saved.lit);
        placed.SetAmmo(saved.ammo, saved.loaded);
        if (data.graded) placed.SetGrade(saved.grade);
        return placed;
    }

    // The saved items replace whatever the scene put on the boat (the starting hammers, lantern...).
    private static void LoadBoatItems(List<BoatItemSave> items, Bounds startArea)
    {
        BoatDeck deck = BoatDeck.All.Count > 0 ? BoatDeck.All[0] : null;
        if (deck == null || deck.ParentTarget == null) return;
        Transform boat = deck.ParentTarget.transform;

        Bounds area = HullBounds(deck);
        foreach (WorldItem item in FindObjectsByType<WorldItem>(FindObjectsSortMode.None))
        {
            if (!item.IsSpawned || item.Taken) continue;
            Vector3 at = item.transform.position;
            if (item.StuckOn != null || area.Contains(at) || startArea.Contains(at)) InstanceFinder.ServerManager.Despawn(item.NetworkObject);
        }

        foreach (BoatItemSave saved in items)
        {
            WorldItem placed = SpawnSaved(saved, boat.TransformPoint(saved.position), boat.rotation * saved.rotation);
            if (placed != null) placed.PlaceOnBoat(deck);
        }
    }

    private static Bounds BoatArea()
    {
        BoatDeck deck = BoatDeck.All.Count > 0 ? BoatDeck.All[0] : null;
        return deck != null ? HullBounds(deck) : new Bounds(Vector3.down * 10000f, Vector3.zero);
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
        if (CrewChart.Instance != null) CrewChart.Instance.LoadSave(data.charts, data.sensed, data.unvisited);
        if (CrewMap.Instance != null) CrewMap.Instance.LoadSave(data.explored);
        if (BoatUpgrades.Instance != null) BoatUpgrades.Instance.LoadSave(data.upgrades);
        ShopRequests.LoadSave(data.requests);
    }

    /// <summary>Host: write the save now. Does nothing on guests or before the slot has loaded.</summary>
    public void SaveNow()
    {
        if (!loaded || !InstanceFinder.IsServerStarted) return;
        nextAutosave = Time.unscaledTime + autosaveMinutes * 60f;
        WorldSaveData data = current ?? new WorldSaveData();
        if (WeatherSync.Instance != null) { data.day = WeatherSync.Instance.Day; data.weather = WeatherSync.Instance.SaveWeather(); }
        if (CrewPurse.Instance != null) data.seaGlass = CrewPurse.Instance.SeaGlass;
        if (CrewChart.Instance != null) { data.charts = new List<string>(CrewChart.Instance.Known); data.sensed = new List<string>(CrewChart.Instance.Sensed); data.unvisited = new List<string>(CrewChart.Instance.UnvisitedPlaces); }
        if (CrewMap.Instance != null) data.explored = CrewMap.Instance.SavePoints();
        if (BoatUpgrades.Instance != null) data.upgrades = BoatUpgrades.Instance.SaveList();
        if (ShopRequests.Instance != null) data.requests = ShopRequests.Instance.SaveState();
        foreach (PlayerIdentity p in PlayerIdentity.OnServer) if (p != null && handedBack.Contains(p)) Remember(p);
        data.players = new List<PlayerItemsSave>(playerItems.Values);
        data.boatItems = SaveBoatItems();
        data.hasBoatItems = true;
        data.looseItems = SaveLooseItems();
        data.hasLooseItems = true;
        if (mooring != null)
        {
            data.hasBoat = true;
            data.boatPosition = mooring.transform.position;
            data.boatYaw = mooring.transform.eulerAngles.y;
            data.boatMoored = mooring.MooredAt != null;
        }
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
