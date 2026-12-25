// Lanternwake - RoomLoader
// Every house has a furnished room, but nobody can see 87 rooms at once: this shows a room (its furniture and lamps) only
// while your camera is near the house. Lamps come on a bit closer than the furniture. Street lamps and door lamps come on
// at dusk (FogLayer tells the shaders how dark it is; this reads the same number). It also knows when your camera is inside
// a room (and which one), so the fog can start at its walls, and how close the nearest house is, so towns are less foggy.
// Looks only, so each PC does its own.
using System;
using System.Collections.Generic;
using UnityEngine;

public class RoomLoader : MonoBehaviour
{
    [Serializable]
    public class Room
    {
        public Vector3 middle;          // in this object's own space
        public GameObject furniture;
        public Light[] lamps;
    }

    [SerializeField] private Room[] rooms = Array.Empty<Room>();
    [Tooltip("Furniture shows within this distance (m) of the camera.")]
    [SerializeField, Min(5f)] private float furnitureRange = 38f;
    [Tooltip("Lamps shine within this distance (m).")]
    [SerializeField, Min(5f)] private float lampRange = 26f;

    [Tooltip("Other insides without furniture to load (Lanternfall's tower): the fog stays out of these too.")]
    [SerializeField] private MeshFilter[] shelters = Array.Empty<MeshFilter>();

    [Header("Outside after dark")]
    [SerializeField] private Light[] street = Array.Empty<Light>();
    [SerializeField, Min(5f)] private float streetRange = 60f;
    [SerializeField, Min(0f)] private float streetBrightness = 5f;

    private static readonly int NightId = Shader.PropertyToID("_MistNight");
    private int next, nextStreet;
    private static int insideFrame = -10;
    private static float indoors;
    private static int easedFrame = -1;

    /// <summary>0 = outdoors, 1 = your camera is inside a house. Eased, so stepping through a door fades the fog.</summary>
    public static float Indoors
    {
        get
        {
            if (easedFrame == Time.frameCount) return indoors;
            easedFrame = Time.frameCount;
            return indoors = Mathf.MoveTowards(indoors, Time.frameCount - insideFrame <= 1 ? 1f : 0f, Time.deltaTime * 2.5f);
        }
    }

    /// <summary>Turns a spot in the world into a spot in the room you are in (or were in last): -1 to 1 = between its walls.</summary>
    public static Matrix4x4 Walls { get; private set; } = Matrix4x4.identity;

    private static float nearest = float.MaxValue;
    private static int nearestFrame = -1;
    private const int TownSize = 4;     // fewer houses than this is no town: the lone hut in the Mire kept the whole bog clear of mist (25 Dec)
    /// <summary>1 = between the houses, 0 = out of town.</summary>
    public static float Town => Time.frameCount - nearestFrame > 1 ? 0f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 110f, nearest));

    private static readonly List<RoomLoader> all = new List<RoomLoader>();
    public static IReadOnlyList<RoomLoader> All => all;
    public Light[] Street => street;
    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget() { insideFrame = -10; indoors = 0f; easedFrame = -1; nearestFrame = -1; all.Clear(); }

    public void Fill(Room[] every, Light[] outside, MeshFilter[] others) { rooms = every; street = outside; shelters = others; }

    private void Update()
    {
        Camera cam = Camera.main;
        if (cam == null || rooms.Length == 0) return;
        StreetLights(cam.transform.position);
        Vector3 at = transform.InverseTransformPoint(cam.transform.position);
        if (InAnyRoom(cam.transform.position, at)) insideFrame = Time.frameCount;
        // A few rooms a frame is plenty: you can't cross 5 m in the time it takes to go round.
        for (int n = Mathf.Min(6, rooms.Length); n > 0; n--)
        {
            Room r = rooms[next = (next + 1) % rooms.Length];
            float d = (r.middle - at).sqrMagnitude;
            Show(r.furniture, d, furnitureRange);
            bool lit = d < lampRange * lampRange;
            foreach (Light l in r.lamps) if (l != null && l.enabled != lit) l.enabled = lit;
        }
    }

    // Only rooms close by are measured; a room is as big as its furniture, floor and wallpaper together.
    private bool InAnyRoom(Vector3 eye, Vector3 at)
    {
        if (nearestFrame != Time.frameCount) { nearestFrame = Time.frameCount; nearest = float.MaxValue; }      // every village adds its own
        bool inside = false;
        foreach (Room r in rooms)
        {
            float d = (r.middle - at).sqrMagnitude;
            if (rooms.Length >= TownSize) nearest = Mathf.Min(nearest, Mathf.Sqrt(d));
            if (!inside && r.furniture != null && d < 100f && r.furniture.TryGetComponent(out MeshFilter f)) inside = Within(f, eye);
        }
        foreach (MeshFilter f in shelters) if (!inside && f != null) inside = Within(f, eye);
        return inside;
    }

    private static bool Within(MeshFilter f, Vector3 eye)
    {
        if (f.sharedMesh == null) return false;
        Bounds b = f.sharedMesh.bounds;
        if (!b.Contains(f.transform.InverseTransformPoint(eye))) return false;
        Vector3 half = b.extents;
        Walls = Matrix4x4.Scale(new Vector3(1f / half.x, 1f / half.y, 1f / half.z)) * Matrix4x4.Translate(-b.center) * f.transform.worldToLocalMatrix;
        return true;
    }

    private void StreetLights(Vector3 eye)
    {
        float night = Shader.GetGlobalFloat(NightId);
        for (int n = Mathf.Min(4, street.Length); n > 0; n--)
        {
            Light l = street[nextStreet = (nextStreet + 1) % street.Length];
            if (l == null) continue;
            bool on = night > 0.08f && (l.transform.position - eye).sqrMagnitude < streetRange * streetRange;
            if (l.enabled != on) l.enabled = on;
            if (on) l.intensity = streetBrightness * night;
        }
    }

    private static void Show(GameObject go, float squared, float range)
    {
        if (go == null) return;
        float edge = go.activeSelf ? range + 3f : range;    // a small gap between on and off, so standing on the line doesn't flicker
        bool want = squared < edge * edge;
        if (go.activeSelf != want) go.SetActive(want);
    }
}
