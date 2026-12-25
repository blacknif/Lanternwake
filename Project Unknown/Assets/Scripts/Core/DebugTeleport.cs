// Lanternwake - DebugTeleport
// Test tool, only in the Editor and development builds (never in a release build): jump around the world fast.
//   F6 / Shift+F6 - you jump to the next / previous place (docks, charted islands and wrecks, lighthouses, Old
//                   Snapjaw's arena, the Lens Stand), on the ground beside it.
//   F7 / Shift+F7 - host only: the boat goes there too (moored at a dock, or out on deep water facing the place) and
//                   you're put on its deck. Anyone already aboard rides along.
// Made by itself when the game starts; nothing to add to a scene.
using System.Collections.Generic;
using FishNet;
using UnityEngine;
using UnityEngine.InputSystem;

public class DebugTeleport : MonoBehaviour
{
    private struct Place
    {
        public string name;
        public Vector3 land;            // where a player stands
        public bool hasMooring;
        public Vector3 boatAt;          // a dock's mooring point, if any
        public Quaternion boatFacing;
    }

    private static DebugTeleport instance;
    private int index = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (!Debug.isDebugBuild) return;   // true in the Editor and development builds: a release build never makes it
        if (instance != null) return;
        var go = new GameObject("DebugTeleport");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DebugTeleport>();
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || PlayerInteractor.Local == null) return;
        bool me = kb.f6Key.wasPressedThisFrame, boat = kb.f7Key.wasPressedThisFrame;
        if (!me && !boat) return;

        List<Place> places = Gather();
        if (places.Count == 0) { GameHud.ShowToast("No places"); return; }
        index = (index + (kb.shiftKey.isPressed ? -1 : 1) + places.Count) % places.Count;
        Place place = places[index];

        if (boat && !MoveBoat(place)) return;
        if (me) Jump(place.land);
        GameHud.ShowToast(place.name);
    }

    // ============ Where you can go ============
    private static List<Place> Gather()
    {
        var list = new List<Place>();
        var names = new HashSet<string>();
        void Add(Place p) { if (names.Add(p.name)) list.Add(p); }

        foreach (Dock dock in Dock.All)
        {
            if (dock == null) continue;
            Transform m = dock.MooringPoint;
            Add(new Place
            {
                name = "Dock " + dock.name, land = Ground(dock.transform.position, 0f, null) ?? dock.transform.position + Vector3.up,
                hasMooring = m != null, boatAt = m != null ? m.position : default, boatFacing = m != null ? m.rotation : default,
            });
        }
        foreach (RadarTarget t in RadarTarget.All)
        {
            if (t == null || t.Type == RadarTarget.Kind.Creature) continue;
            string label = string.IsNullOrEmpty(t.ChartName) ? t.name : t.ChartName;
            Vector3? at = Ground(t.Centre, 0f, null);
            if (at != null) Add(new Place { name = label, land = at.Value });
        }
        foreach (Lighthouse l in FindObjectsByType<Lighthouse>(FindObjectsInactive.Exclude))
        {
            Vector3? at = Ground(l.transform.position, 6f, l.transform);
            if (at != null) Add(new Place { name = l.name, land = at.Value });
        }
        foreach (SnapjawBoss b in SnapjawBoss.All)
        {
            if (b == null) continue;
            Vector3? at = Ground(b.ArenaCentre, 11f, b.transform);
            if (at != null) Add(new Place { name = "Old Snapjaw's arena", land = at.Value });
        }
        if (LensStand.Instance != null)
        {
            Vector3? at = Ground(LensStand.Instance.transform.position, 2.5f, LensStand.Instance.transform);
            if (at != null) Add(new Place { name = "Lens Stand", land = at.Value });
        }
        return list;
    }

    // Solid ground at (or, with a ring, beside) a spot: straight down from high above, skipping the thing itself (a
    // tower's roof, the boss's back). Ignores weather boxes (layer 2), players and loose items.
    private static Vector3? Ground(Vector3 at, float ring, Transform skip)
    {
        int mask = ~(1 << 2);
        int player = LayerMask.NameToLayer("Player");
        if (player >= 0) mask &= ~(1 << player);
        if (GameLayers.Item >= 0) mask &= ~(1 << GameLayers.Item);
        int tries = ring > 0f ? 8 : 1;
        for (int i = 0; i < tries; i++)
        {
            Vector3 p = at + (ring > 0f ? Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * ring : Vector3.zero);
            if (!Physics.Raycast(p + Vector3.up * 200f, Vector3.down, out RaycastHit hit, 400f, mask, QueryTriggerInteraction.Ignore)) continue;
            if (skip != null && hit.collider.transform.IsChildOf(skip)) continue;
            return hit.point + Vector3.up * 0.2f;
        }
        return null;
    }

    // ============ Moving ============
    private static void Jump(Vector3 to)
    {
        if (PlayerInteractor.Local.TryGetComponent(out PlayerMovement move)) move.TeleportForTesting(to);
    }

    // Host: the boat to the place (its dock, else deep water nearby), then you onto its deck.
    private static bool MoveBoat(Place place)
    {
        if (!InstanceFinder.IsServerStarted) { GameHud.ShowToast("Host only"); return false; }
        BoatDeck deck = BoatDeck.All.Count > 0 ? BoatDeck.All[0] : null;
        Rigidbody body = deck != null ? deck.Body : null;
        if (body == null) { GameHud.ShowToast("No boat"); return false; }

        Vector3 to; Quaternion facing;
        if (place.hasMooring) { to = place.boatAt; facing = place.boatFacing; }
        else if (!OpenWater(place.land, body.position, out to, out facing)) { GameHud.ShowToast("No water near " + place.name); return false; }

        if (body.TryGetComponent(out BoatMooring mooring)) mooring.CastOff();
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = to;
        body.rotation = facing;
        body.transform.SetPositionAndRotation(to, facing);
        Physics.SyncTransforms();

        // You come along if you weren't aboard (anyone aboard rides with the boat anyway).
        if (PlayerInteractor.Local.TryGetComponent(out PlayerMovement move)) move.ReturnToDeck();
        return true;
    }

    // Deep water for the 14 m boat on the way from the place toward where the boat is now, facing the place.
    private static bool OpenWater(Vector3 place, Vector3 boatNow, out Vector3 at, out Quaternion facing)
    {
        float sea = Ocean.Instance != null ? Ocean.Instance.SeaLevel : 0f;
        Vector3 dir = Vector3.ProjectOnPlane(boatNow - place, Vector3.up);
        dir = dir.sqrMagnitude > 1f ? dir.normalized : Vector3.forward;
        int mask = ~(1 << 2);
        for (float r = 30f; r <= 600f; r += 10f)
        {
            Vector3 p = place + dir * r;
            p.y = sea;
            bool deep = true;
            for (int i = 0; i < 5 && deep; i++)
            {
                Vector3 q = p + (i == 0 ? Vector3.zero : Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 9f);
                if (Physics.Raycast(q + Vector3.up * 60f, Vector3.down, out RaycastHit hit, 200f, mask, QueryTriggerInteraction.Ignore)
                    && hit.point.y > sea - 2f) deep = false;
            }
            if (!deep) continue;
            at = p;
            facing = Quaternion.LookRotation(-dir, Vector3.up);
            return true;
        }
        at = default; facing = Quaternion.identity;
        return false;
    }
}
