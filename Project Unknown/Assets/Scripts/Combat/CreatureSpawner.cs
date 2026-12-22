// Lanternwake - CreatureSpawner
// A box in the world where one kind of creature lives (eels in open water, crabs on a beach). The host keeps it at
// Count creatures, refilled at dawn each in-game day: what the crew kills today stays dead until tomorrow, and the
// world save remembers it. Not networked itself; the creatures it spawns are.
// Lanternwake → Combat → Add Eel Spawner / Add Crab Spawner At Scene View makes one. Each needs a unique name (its save id).
// Creatures come out of FishNet's object pool and go back into it (21 Dec): a dawn refill reuses the day's dead.
using System.Collections.Generic;
using FishNet;
using FishNet.Object;
using UnityEngine;

public class CreatureSpawner : MonoBehaviour
{
    public enum Ground { Water, Beach }

    [Tooltip("The creature (a prefab with NetworkObject + Creature), e.g. Assets/Prefabs/Creatures/Eel.")]
    [SerializeField] private NetworkObject prefab;
    [Tooltip("Water: anywhere in the box deep enough to swim. Beach: on the ground near the waterline (sand).")]
    [SerializeField] private Ground ground = Ground.Water;
    [Tooltip("How many live here each day.")]
    [SerializeField, Min(0)] private int count = 3;
    [Tooltip("The area this spawner is in (a WeatherSync region name). Once its lighthouse is relit, fewer live here.")]
    [SerializeField] private string region = "Shallows";
    [Tooltip("Share of Count that still live here once the area is relit (0.45: 5 → 2, 6 → 3).")]
    [SerializeField, Range(0f, 1f)] private float relitShare = 0.45f;
    [Tooltip("Extra creatures here at night (NightMath: some at dusk, all of them 20:00–05:00). They swim off at dawn. " +
             "Only for the points of interest; leave 0 near the harbour.")]
    [SerializeField, Min(0)] private int nightExtra;
    [Tooltip("The box they spawn in (m), centred on this object. Drawn in the Scene view when selected.")]
    [SerializeField] private Vector3 size = new Vector3(200f, 20f, 200f);
    [Tooltip("Water: the sea floor must be at least this deep (m) where one spawns.")]
    [SerializeField] private float minDepth = 3f;
    [Tooltip("Beach: spawn between these heights above the sea (m).")]
    [SerializeField] private Vector2 beachHeight = new Vector2(0.2f, 2.2f);

    private static readonly List<CreatureSpawner> all = new List<CreatureSpawner>();
    private static List<SpawnerSave> pendingLoad;   // from the world save, until each spawner picks up its own

    private readonly List<Creature> living = new List<Creature>();
    private int refillDay = int.MinValue, killed;
    private bool started;
    private float serverSince = -1f;

    public string Id => name;
    public Vector3 Size => size;
    public Ground Kind => ground;

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    // ============ The world save ============
    /// <summary>Host (WorldSave, while loading): what each spawn area had killed on the saved day.</summary>
    public static void LoadAll(List<SpawnerSave> saved) => pendingLoad = saved;

    public static List<SpawnerSave> SaveAll()
    {
        var list = new List<SpawnerSave>();
        foreach (CreatureSpawner s in all)
            if (s.started) list.Add(new SpawnerSave { id = s.Id, day = s.refillDay, killed = s.killed });
        return list;
    }

    // ============ Host ============
    private void Update()
    {
        if (!InstanceFinder.IsServerStarted) { started = false; serverSince = -1f; return; }
        if (serverSince < 0f) serverSince = Time.unscaledTime;
        // Wait for the save (so a reload doesn't bring back today's kills); with no WorldSave in the scene, go anyway.
        if (!started)
        {
            if (WeatherSync.Instance == null || !WeatherSync.Instance.IsServerInitialized) return;
            if (!WorldSave.IsLoaded && Time.unscaledTime - serverSince < 3f) return;
            started = true;
            refillDay = Today();
            if (pendingLoad != null)
                foreach (SpawnerSave s in pendingLoad)
                    if (s != null && s.id == Id && s.day == refillDay) killed = s.killed;   // same day: today's kills stay dead
        }

        int today = Today();
        if (today != refillDay) { refillDay = today; killed = 0; }   // dawn: everyone's back
        living.RemoveAll(c => c == null);
        if (nightExtra > 0) SendNightOnesAway();
        int wanted = Count() - killed - living.Count;   // once relit, the extras still alive stay until killed
        for (int i = 0; i < wanted; i++) if (!SpawnOne()) break;
    }

    // How many live here now: more at night, fewer once the area's lighthouse is relit.
    private int Count()
    {
        bool relit = !string.IsNullOrEmpty(region) && WeatherSync.Instance != null && WeatherSync.Instance.IsRelit(region);
        int total = count + NightMath.ExtraEels(WeatherSync.Instance != null ? WeatherSync.Instance.Night : 0f, nightExtra);
        return relit ? Mathf.RoundToInt(total * relitShare) : total;
    }

    // Full day again: the night's extras still alive leave (despawned, not counted as killed), the ones farthest
    // from the crew first. Nothing leaves while it's still a little dark.
    private void SendNightOnesAway()
    {
        if (WeatherSync.Instance == null || WeatherSync.Instance.Night > 0f) return;
        int keep = Mathf.Max(0, Count() - killed);
        while (living.Count > keep)
        {
            Creature far = null;
            float farthest = -1f;
            foreach (Creature c in living)
            {
                float nearest = float.MaxValue;
                foreach (PlayerIdentity p in PlayerIdentity.OnServer)
                    if (p != null) nearest = Mathf.Min(nearest, (p.transform.position - c.transform.position).sqrMagnitude);
                if (nearest > farthest) { farthest = nearest; far = c; }
            }
            if (far == null) return;
            living.Remove(far);
            far.Died -= OnDied;
            if (far.TryGetComponent(out NetworkObject nob) && nob.IsSpawned) InstanceFinder.ServerManager.Despawn(nob, DespawnType.Pool);
        }
    }

    // The day number changes at dawn (6:00), not midnight: a night's kills come back with the morning.
    private static int Today() => WeatherSync.Instance != null ? Mathf.FloorToInt((float)(WeatherSync.Instance.Day - 0.25)) : 0;

    private bool SpawnOne()
    {
        if (prefab == null) return false;
        if (!TryFindSpot(out Vector3 at)) return false;
        NetworkObject nob = InstanceFinder.NetworkManager.GetPooledInstantiated(prefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), asServer: true);
        if (nob.TryGetComponent(out Creature creature))
        {
            creature.Died += OnDied;
            living.Add(creature);
        }
        if (nob.TryGetComponent(out CreatureBrain brain)) brain.SetHome(this);
        InstanceFinder.ServerManager.Spawn(nob);
        return true;
    }

    private void OnDied(Creature creature)
    {
        creature.Died -= OnDied;
        living.Remove(creature);
        killed++;
    }

    /// <summary>A random point in the box where this spawner's creature can live.</summary>
    public bool TryFindSpot(out Vector3 at)
    {
        float sea = Ocean.Instance != null ? Ocean.Instance.SeaLevel : 0f;
        for (int attempt = 0; attempt < 30; attempt++)
        {
            Vector3 p = transform.position + new Vector3((Random.value - 0.5f) * size.x, 0f, (Random.value - 0.5f) * size.z);
            if (ground == Ground.Water)
            {
                // Deep enough: nothing solid within Min Depth under the surface (the sea floor, a rock, the boat).
                Vector3 top = new Vector3(p.x, sea + 0.5f, p.z);
                if (Physics.Raycast(top, Vector3.down, minDepth + 0.5f, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore)) continue;
                at = new Vector3(p.x, sea - 0.4f, p.z);
                return true;
            }
            Vector3 high = new Vector3(p.x, transform.position.y + size.y * 0.5f + 30f, p.z);
            if (!Physics.Raycast(high, Vector3.down, out RaycastHit hit, size.y + 80f, HarpoonFlight.Mask, QueryTriggerInteraction.Ignore)) continue;
            float above = hit.point.y - sea;
            if (above < beachHeight.x || above > beachHeight.y || hit.normal.y < 0.85f) continue;   // the sand, not a cliff
            if (hit.collider.GetComponentInParent<BoatDeck>() != null) continue;
            if (SnapjawBoss.InsideAnyArena(hit.point)) continue;   // the boss's arena stays clear
            at = hit.point;
            return true;
        }
        at = default;
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = ground == Ground.Water ? new Color(0.3f, 0.75f, 0.9f, 0.35f) : new Color(0.95f, 0.65f, 0.3f, 0.35f);
        Gizmos.DrawWireCube(transform.position, size);
    }
}
