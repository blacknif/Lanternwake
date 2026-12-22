// Lanternwake - LootBeach
// A box over a beach where things wash up (bottles, glass floats, clams, now and then a crate or barrel). Each dawn the
// host tops it up to Count items, at random spots on the sand near the waterline: what's still lying there counts, so
// beaches never pile up, and what the crew picked up today stays gone until tomorrow (the world save remembers how
// many). The spots are new each time (also after loading). Washed-up items glint now and then (LootGlint), so you can
// spot them from the boat. Not networked itself: the items it spawns are.
// Floating: on the open sea in the box instead (a drift line of crates to harpoon in); they bob where they land.
// While the crew still has places to find, some washed-up Bottles hold a note: picking one up puts a place on the chart.
// Lanternwake → World → Add Loot Beach At Scene View makes one. Each needs a unique name (its save id).
using System;
using System.Collections.Generic;
using FishNet;
using UnityEngine;

public class LootBeach : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public ItemData item;
        [Min(0f)] public float weight = 1f;
    }

    [Tooltip("What washes up here, and how often (weights: 4 = common, 1 = rare).")]
    [SerializeField] private List<Entry> loot = new List<Entry>();
    [Tooltip("How many items lie here after each dawn.")]
    [SerializeField, Min(0)] private int count = 6;
    [Tooltip("The box they wash up in (m), centred on this object. Drawn in the Scene view when selected.")]
    [SerializeField] private Vector3 size = new Vector3(150f, 30f, 150f);
    [Tooltip("On the sand between these heights above the sea (m): just above the waterline.")]
    [SerializeField] private Vector2 beachHeight = new Vector2(0.25f, 1.6f);
    [Tooltip("At least this far apart (m).")]
    [SerializeField, Min(0f)] private float spacing = 5f;
    [Tooltip("On the open sea in the box (they float) instead of on the sand.")]
    [SerializeField] private bool floating;
    [Tooltip("Night bonus: this many extra items wash up when full night falls (20:00), once a night. 0 = none.")]
    [SerializeField, Min(0)] private int nightCount;
    [Tooltip("What the night bonus can be (rarer things: a Compass, a Pearl Clam).")]
    [SerializeField] private List<Entry> nightLoot = new List<Entry>();

    [Tooltip("How often a washed-up Bottle holds a note (0..1), while the crew still has places to find.")]
    [SerializeField, Range(0f, 1f)] private float noteChance = 0.4f;

    private const string NoteItem = "Bottle";   // the item that can hold a note

    private static readonly List<LootBeach> all = new List<LootBeach>();
    private static List<SpawnerSave> pendingLoad;

    private readonly List<WorldItem> lying = new List<WorldItem>();
    private readonly List<int> lyingLife = new List<int>();   // each one's WorldItem.Life when it washed up (objects are reused)
    private int refillDay = int.MinValue, collected;
    private int nightBonusDay = int.MinValue;   // the day whose night bonus has washed up (not saved: a reload at night may bring one more)
    private bool started;
    private float serverSince = -1f;

    public string Id => name;

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    // ============ The world save ============
    /// <summary>Host (WorldSave, while loading): how many each beach had picked up on the saved day.</summary>
    public static void LoadAll(List<SpawnerSave> saved) => pendingLoad = saved;

    public static List<SpawnerSave> SaveAll()
    {
        var list = new List<SpawnerSave>();
        foreach (LootBeach b in all)
            if (b.started) list.Add(new SpawnerSave { id = b.Id, day = b.refillDay, killed = b.collected });
        return list;
    }

    // ============ Host ============
    private void Update()
    {
        if (!InstanceFinder.IsServerStarted) { started = false; serverSince = -1f; lying.Clear(); lyingLife.Clear(); return; }
        if (serverSince < 0f) serverSince = Time.unscaledTime;
        if (!started)
        {
            // Wait for the save, like the creature spawners (so a reload doesn't bring back today's finds).
            if (WeatherSync.Instance == null || !WeatherSync.Instance.IsServerInitialized) return;
            if (!WorldSave.IsLoaded && Time.unscaledTime - serverSince < 3f) return;
            started = true;
            refillDay = Today();
            if (pendingLoad != null)
                foreach (SpawnerSave s in pendingLoad)
                    if (s != null && s.id == Id && s.day == refillDay) collected = s.killed;
        }

        int today = Today();
        if (today != refillDay) { refillDay = today; collected = 0; }   // dawn: the tide brings more
        for (int i = lying.Count - 1; i >= 0; i--)
            if (lying[i] == null || lying[i].Taken || lying[i].Life != lyingLife[i])   // picked up (and perhaps already reused)
            {
                lying.RemoveAt(i);
                lyingLife.RemoveAt(i);
                collected++;
            }
        int wanted = count - collected - lying.Count;
        for (int i = 0; i < wanted; i++) if (!WashUpOne()) break;

        // Full night: a rarer find or two, on top of the day's lot (they don't count against it).
        if (nightCount > 0 && nightBonusDay != today && WeatherSync.Instance.Night >= 1f && WeatherSync.Instance.Hour > 12f)
        {
            nightBonusDay = today;
            for (int i = 0; i < nightCount; i++) WashUp(Pick(nightLoot), null);
        }
    }

    private static int Today() => WeatherSync.Instance != null ? Mathf.FloorToInt((float)(WeatherSync.Instance.Day - 0.25)) : 0;

    private bool WashUpOne() => WashUp(Pick(loot), lying);

    // One item at a random spot in the box, glinting. Kept in `into` (the day's lot) if given.
    private bool WashUp(ItemData item, List<WorldItem> into)
    {
        if (item == null || item.worldPrefab == null) return false;
        if (!TryFindSpot(out Vector3 at)) return false;
        GameObject go = WorldItem.FromPool(item.worldPrefab, at + Vector3.up * 0.3f, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
        InstanceFinder.ServerManager.Spawn(go);
        if (go.TryGetComponent(out WorldItem w))
        {
            w.SetWashedUp();
            if (item.Id == NoteItem && UnityEngine.Random.value < noteChance && PointOfInterest.NearestUnfound(at) != null) w.SetNote();
            if (into != null)
            {
                into.Add(w);
                if (into == lying) lyingLife.Add(w.Life);
            }
        }
        return true;
    }

    private static ItemData Pick(List<Entry> from)
    {
        float total = 0f;
        foreach (Entry e in from) if (e != null && e.item != null) total += e.weight;
        if (total <= 0f) return null;
        float r = UnityEngine.Random.value * total;
        foreach (Entry e in from)
        {
            if (e == null || e.item == null) continue;
            r -= e.weight;
            if (r <= 0f) return e.item;
        }
        return null;
    }

    // A random spot on the sand in the box: just above the sea, flat, not the boat, not a boss arena, not too close
    // to another washed-up item.
    private bool TryFindSpot(out Vector3 at)
    {
        float sea = Ocean.Instance != null ? Ocean.Instance.SeaLevel : 0f;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            Vector3 p = transform.position + new Vector3((UnityEngine.Random.value - 0.5f) * size.x, 0f, (UnityEngine.Random.value - 0.5f) * size.z);
            if (floating)
            {
                // Open water: nothing solid within 2 m under the surface, and not where another one floats.
                Vector3 surface = new Vector3(p.x, sea, p.z);
                if (Physics.Raycast(surface + Vector3.up * 0.5f, Vector3.down, 2.5f, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore)) continue;
                if (Crowded(surface)) continue;
                at = surface;
                return true;
            }
            Vector3 high = new Vector3(p.x, transform.position.y + size.y * 0.5f + 30f, p.z);
            if (!Physics.Raycast(high, Vector3.down, out RaycastHit hit, size.y + 80f, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore)) continue;
            float above = hit.point.y - sea;
            if (above < beachHeight.x || above > beachHeight.y || hit.normal.y < 0.85f) continue;
            if (hit.collider.GetComponentInParent<BoatDeck>() != null || hit.collider.GetComponentInParent<Dock>() != null) continue;
            if (SnapjawBoss.InsideAnyArena(hit.point)) continue;
            if (Crowded(hit.point)) continue;
            at = hit.point;
            return true;
        }
        at = default;
        return false;
    }

    private bool Crowded(Vector3 point)
    {
        foreach (WorldItem w in lying)
            if (w != null && (w.transform.position - point).sqrMagnitude < spacing * spacing) return true;
        return false;
    }

    // ============ Test tools (right-click the component's header during Play, as the host) ============
    [ContextMenu("Host: Next Tide (test, washes up a fresh lot)")]
    private void NextTideForTesting()
    {
        if (!InstanceFinder.IsServerStarted) { Debug.Log("[LootBeach] Only the host, during Play."); return; }
        collected = 0;
        Debug.Log($"[LootBeach] {name}: fresh tide ({count - lying.Count} more washing up).", this);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.95f, 0.85f, 0.45f, 0.35f);
        Gizmos.DrawWireCube(transform.position, size);
    }
}
