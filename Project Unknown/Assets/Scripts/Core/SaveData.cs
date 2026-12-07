// Lanternwake - SaveData
// What one world save holds, as plain fields JsonUtility can write. The host writes it; guests never touch saves.
// Leaks and water in the boat are left out on purpose (28 Nov): a loaded game starts dry. Since 6 Dec the boat's
// spot, each player's spot and each player's health are saved (older saves leave the boat where the scene puts it).
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class WorldSaveData
{
    public const int CurrentFormat = 1;

    public int format = CurrentFormat;
    public string savedAtUtc;            // ISO 8601, for the slot card and "newest first"
    public double day;                   // days since the voyage began; the fraction is the time of day (0.5 = noon)
    public List<RegionWeatherSave> weather = new List<RegionWeatherSave>();
    public int seaGlass;
    public List<string> charts = new List<string>();
    public List<string> sensed = new List<string>();
    public List<string> unvisited = new List<string>();   // on the chart, nobody's been there yet (their marks pulse)      // places Bearing felt nearby, not found yet (the "?" marks)
    public List<Vector2> explored = new List<Vector2>();   // CrewMap's reveal points (world X, Z)
    public int storyStage;               // 0 start · 1 Old Snapjaw beaten · 2 Shallows lighthouse relit
    public List<string> flags = new List<string>();        // story details, e.g. "Shallows heart placed"
    public List<string> upgrades = new List<string>();     // boat upgrade tiers: "engine:2", "hull:1", "lantern:3" (BoatUpgrades)
    public bool hasBoatItems;            // false in saves from before items were saved: keep the scene's own items then
    public List<BoatItemSave> boatItems = new List<BoatItemSave>();
    public List<PlayerItemsSave> players = new List<PlayerItemsSave>();   // hotbars, by player name
    public List<SpawnerSave> spawners = new List<SpawnerSave>();         // creatures killed today, per spawn area
    public List<SpawnerSave> lootBeaches = new List<SpawnerSave>();      // washed-up items picked up today, per beach
    public RequestsSave requests = new RequestsSave();                  // the shopkeeper's orders today (ShopRequests)
    public bool hasLooseItems;           // false in saves from before loose items were saved
    public List<BoatItemSave> looseItems = new List<BoatItemSave>();   // off the boat: position/rotation are world ones
    public bool hasBoat;                 // false in saves from before the boat's spot was saved: leave it where the scene puts it
    public Vector3 boatPosition;
    public float boatYaw;
    public bool boatMoored;              // tied up at the dock nearest boatPosition

    /// <summary>Day 1 is the first day.</summary>
    public int DayNumber => (int)Math.Floor(day) + 1;
}

/// <summary>An item lying on the boat, where it lies relative to the boat.</summary>
[Serializable]
public class BoatItemSave
{
    public string id;
    public Vector3 position;
    public Quaternion rotation;
    public bool lit;
    public int ammo = -1;     // guns only
    public int loaded = -1;
    public int grade;         // creature parts only: stars + 1
}

/// <summary>One player's hotbar and the heavy item in their arms, kept under their name.</summary>
[Serializable]
public class PlayerItemsSave
{
    public string name;
    public List<SlotSave> slots = new List<SlotSave>();
    public int selected;
    public string carried = "";
    public bool hasSpot;      // false in saves from before player spots: they start on the dock
    public bool onBoat;       // spot and yaw are relative to the boat (it may have sailed since)
    public Vector3 spot;
    public float yaw;
    public float heart = 1f;  // 0..1; a downed player is kept at a quarter
}

[Serializable]
public class SlotSave
{
    public string id = "";
    public bool on;
    public int count;
    public int ammo = -1;     // guns only (-1 = full, e.g. saves from before guns)
    public int loaded = -1;
    public int grade;         // creature parts only: stars + 1
}

/// <summary>A creature spawn area: which day it last refilled, and how many of its creatures were killed since.</summary>
[Serializable]
public class SpawnerSave
{
    public string id;
    public int day;
    public int killed;
}

/// <summary>The shopkeeper's orders: the day they're for, how many lots were finished that day, and each order.</summary>
[Serializable]
public class RequestsSave
{
    public int day;
    public int round;
    public List<RequestSlotSave> open = new List<RequestSlotSave>();
}

[Serializable]
public class RequestSlotSave
{
    public string id;
    public int count;
    public int progress;
    public int bonus;
    public bool accepted;   // taken by the crew (8 Dec); older saves read as not taken
}

[Serializable]
public class RegionWeatherSave
{
    public string name;
    public bool relit;
    public int choice;   // entry in the region's unlit / relit list
}
