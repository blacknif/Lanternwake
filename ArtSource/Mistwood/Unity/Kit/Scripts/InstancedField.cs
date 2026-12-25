// Lanternwake - InstancedField
// Draws a whole island's grass, flowers, bushes, trees and loose rocks from a plain list of positions, in bulk on the
// graphics card, instead of thousands of objects in the scene. Near things use their full model, far things simpler ones,
// and grass stops altogether past its distance. Trees and rocks near the player get a real collider from a small pool.
// Same on every PC (it's only looks and scenery), so nothing here is networked. Filled in by Lanternwake → World → Mistwood.
using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public class InstancedField : MonoBehaviour
{
    public enum Kind { Grass, Flower, Bush, Rock, Tree }

    [Serializable]
    public class Level
    {
        public Mesh mesh;
        [Tooltip("In this model's own order: a far tree has no trunk, so its list is shorter.")]
        public Material[] materials;
    }

    [Serializable]
    public class Plant
    {
        public string name;
        public Kind kind;
        [Tooltip("Full model first, then the simpler ones.")]
        public Level[] levels;
        [Tooltip("How far (m) each level reaches. Past the last one it isn't drawn.")]
        public float[] reach;
        [Tooltip("Levels up to this one cast a shadow (-1 = none).")]
        public int shadowLevels = -1;
        [Tooltip("Solid part: radius and height (m). 0 = walk through it.")]
        public Vector2 solid;
    }

    [Tooltip("The positions, written by ArtSource/Mistwood/unity_pack.py: kind, x, y, z, turn, size, slope of the ground along x and along z, for each plant.")]
    [SerializeField] private TextAsset list;
    [SerializeField] private Plant[] plants = Array.Empty<Plant>();
    [Tooltip("The island's own grass: packed slots of 82 cm (unity_pack.py). Only the part near the camera is ever unpacked.")]
    [SerializeField] private TextAsset carpet;
    [Tooltip("Which plants the carpet uses: four tufts, then the flowers.")]
    [SerializeField] private int[] carpetPlants = Array.Empty<int>();
    [Tooltip("Three colours for each kind of leaf: shade, middle, light.")]
    [SerializeField] private Color[] leafColours = Array.Empty<Color>();
    [Tooltip("More or less grass distance. 1 = as set on each plant.")]
    [SerializeField, Range(0.3f, 2f)] private float grassDistance = 1f;
    [SerializeField, Range(0.5f, 2f)] private float treeDistance = 1f;

    private const float CellSize = 24f;
    private const int Batch = 1000;
    private const float SolidRange = 14f;
    private const int SolidPool = 28;

    private class Cell
    {
        public Bounds bounds;
        public Matrix4x4[][] things;    // per plant
    }

    private const int CarpetSide = 1248, CarpetCell = 30;       // slots across the island, slots across one patch
    private const float CarpetStep = 0.82f, CarpetHalf = 512f;
    // 6 bytes a slot: kind, size, nudge, turn, height (2). NonSerialized matters: without it a script recompile hands this back as an EMPTY
    // list instead of null, the grass is never read again and every frame throws.
    [NonSerialized] private byte[] slots;
    private readonly Dictionary<Vector2Int, Cell> patches = new Dictionary<Vector2Int, Cell>();
    private readonly List<Vector2Int> old = new List<Vector2Int>();
    private bool moreToUnpack;

    private readonly List<Cell> cells = new List<Cell>();
    private readonly Plane[] view = new Plane[6];
    // What one camera draws right now, and where that camera stood. Your own view and the mirror in the water each have one.
    private class Sight { public List<Matrix4x4>[][] draw; public Camera by; public Vector3 at; public Quaternion turn; }     // draw = per plant, per level
    private Sight own, mirrored;
    private readonly List<CapsuleCollider> pool = new List<CapsuleCollider>();
    private readonly List<(Vector3 at, float r, float h)> solids = new List<(Vector3, float, float)>();
    private Vector3 poolAt = Vector3.positiveInfinity;
    private Matrix4x4 loadedAt;         // where the island was when the positions were worked out

    private static readonly int LeavesId = Shader.PropertyToID("_MistLeaves"), FadeId = Shader.PropertyToID("_MistFieldFade"), StepsId = Shader.PropertyToID("_MistSteps"), StepCountId = Shader.PropertyToID("_MistStepCount");

    /// Everyone who should push the grass aside: each player, and later the animals. Add yourself (the point at your feet) when
    /// you appear and take yourself out when you go. Every PC does this for itself, so it costs no network traffic.
    public static readonly List<Transform> Walkers = new();
    private const int MaxSteps = 24;                                            // same number as in MistwoodFoliage.hlsl
    private const float StepEvery = 0.55f, Pressed = 0.45f, Spring = 1.7f;      // metres between prints, seconds held down, seconds of springing back
    private struct Print { public Vector3 at; public float time; }
    private static readonly List<Print> prints = new();
    private static readonly Dictionary<Transform, Vector3> lastPrint = new();
    private static readonly List<Vector4> steps = new();
    private static readonly Vector4[] sent = new Vector4[MaxSteps];
    private static int stepFrame = -1;
    private static readonly Vector4[] feet = new Vector4[8];                    // same number as in MistwoodCommon.hlsl
    private static readonly int FeetId = Shader.PropertyToID("_MistFeet"), FeetCountId = Shader.PropertyToID("_MistFeetCount");

    public void Fill(TextAsset positions, Plant[] kinds, Color[] leaves, TextAsset grass = null, int[] grassPlants = null) { list = positions; plants = kinds; leafColours = leaves; carpet = grass; carpetPlants = grassPlants ?? Array.Empty<int>(); slots = null; Load(); }

    private void OnEnable() { Load(); RenderPipelineManager.beginContextRendering += Draw; }

    private void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= Draw;
        cells.Clear(); patches.Clear(); slots = null;
        foreach (CapsuleCollider c in pool) if (c != null) { if (Application.isPlaying) Destroy(c.gameObject); else DestroyImmediate(c.gameObject); }
        pool.Clear();
    }

    private void Load()
    {
        cells.Clear(); patches.Clear(); solids.Clear(); own = mirrored = null; poolAt = Vector3.positiveInfinity;
        if (list == null || plants.Length == 0) return;
        NativeArray<float> f = list.GetData<byte>().Reinterpret<float>(1);
        Matrix4x4 root = loadedAt = transform.localToWorldMatrix;
        var sorted = new Dictionary<Vector2Int, List<Matrix4x4>[]>();
        for (int i = 0; i + 7 < f.Length; i += 8)
        {
            int k = (int)f[i];
            if (k < 0 || k >= plants.Length) continue;
            Matrix4x4 m = root * Planted(new Vector3(f[i + 1], f[i + 2], f[i + 3]), f[i + 4], f[i + 5], new Vector2(f[i + 6], f[i + 7]));
            Vector3 p = m.GetColumn(3);
            var key = new Vector2Int(Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.z / CellSize));
            if (!sorted.TryGetValue(key, out List<Matrix4x4>[] lists)) sorted[key] = lists = new List<Matrix4x4>[plants.Length];
            (lists[k] ??= new List<Matrix4x4>()).Add(m);
            if (plants[k].solid.x > 0f) solids.Add((p, plants[k].solid.x * f[i + 5], plants[k].solid.y * f[i + 5]));
        }
        foreach (List<Matrix4x4>[] lists in sorted.Values)
        {
            var c = new Cell { things = new Matrix4x4[plants.Length][] };
            bool first = true;
            for (int k = 0; k < plants.Length; k++)
            {
                if (lists[k] == null) continue;
                c.things[k] = lists[k].ToArray();
                Bounds mesh = plants[k].levels[0].mesh.bounds;
                float wide = Mathf.Max(mesh.extents.x, mesh.extents.z) * 1.5f, high = mesh.max.y * 1.6f;
                foreach (Matrix4x4 m in lists[k])
                {
                    var b = new Bounds((Vector3)m.GetColumn(3) + Vector3.up * high * 0.5f, new Vector3(wide * 2f, high, wide * 2f));
                    if (first) { c.bounds = b; first = false; } else c.bounds.Encapsulate(b);
                }
            }
            cells.Add(c);
        }
        own = NewSight(); mirrored = NewSight();
        if (carpet != null && carpetPlants.Length > 4 && (slots == null || slots.Length == 0))
        {
            slots = new byte[CarpetSide * CarpetSide * 6];
            using var zip = new System.IO.Compression.GZipStream(new System.IO.MemoryStream(carpet.bytes), System.IO.Compression.CompressionMode.Decompress);
            for (int got = 0, n; got < slots.Length && (n = zip.Read(slots, got, slots.Length - got)) > 0;) got += n;
        }
        var leaves = new Vector4[36];
        for (int i = 0; i < leaves.Length && i < leafColours.Length; i++) leaves[i] = leafColours[i].linear;
        Shader.SetGlobalVectorArray(LeavesId, leaves);
    }

    private Sight NewSight()
    {
        var s = new Sight { draw = new List<Matrix4x4>[plants.Length][] };
        for (int k = 0; k < plants.Length; k++)
        {
            s.draw[k] = new List<Matrix4x4>[plants[k].levels.Length];
            for (int l = 0; l < s.draw[k].Length; l++) s.draw[k][l] = new List<Matrix4x4>();
        }
        return s;
    }

    // Half a million tufts would be slow to unpack at once and nobody sees them, so patches (25 m) come and go around the camera.
    private void Unpack(Vector3 eye, float reach)
    {
        moreToUnpack = false;
        Vector3 at = transform.InverseTransformPoint(eye);
        float side = CarpetCell * CarpetStep; int most = CarpetSide / CarpetCell, n = Mathf.CeilToInt(reach / side);
        int ci = Mathf.FloorToInt((at.x + CarpetHalf) / side), cj = Mathf.FloorToInt((at.z + CarpetHalf) / side);
        bool here = patches.ContainsKey(new Vector2Int(Mathf.Clamp(ci, 0, most), Mathf.Clamp(cj, 0, most)));
        int left = here ? 2 : int.MaxValue;     // walking: two a frame. Just arrived: all of them
        for (int ring = 0; ring <= n; ring++)
            for (int j = cj - ring; j <= cj + ring; j++)
                for (int i = ci - ring; i <= ci + ring; i++)
                {
                    if (Mathf.Max(Mathf.Abs(i - ci), Mathf.Abs(j - cj)) != ring || i < 0 || j < 0 || i > most || j > most) continue;
                    var key = new Vector2Int(i, j);
                    if (patches.ContainsKey(key)) continue;
                    float dx = Mathf.Max(i * side - CarpetHalf - at.x, at.x - (i + 1) * side + CarpetHalf, 0f), dz = Mathf.Max(j * side - CarpetHalf - at.z, at.z - (j + 1) * side + CarpetHalf, 0f);
                    if (dx * dx + dz * dz > reach * reach) continue;
                    if (left-- <= 0) { moreToUnpack = true; return; }
                    patches[key] = Patch(i * CarpetCell, j * CarpetCell);
                }
        if (patches.Count < 80) return;
        old.Clear();
        foreach (Vector2Int k in patches.Keys) if (Mathf.Max(Mathf.Abs(k.x - ci), Mathf.Abs(k.y - cj)) > n + 1) old.Add(k);
        foreach (Vector2Int k in old) patches.Remove(k);
    }

    /// A plant that stands upright with its foot along the slope. Without this the downhill half of every tuft started in the air.
    private static Matrix4x4 Planted(Vector3 at, float turn, float size, Vector2 slope)
    {
        Matrix4x4 m = Matrix4x4.TRS(at, Quaternion.Euler(0f, turn, 0f), Vector3.one * size);
        m.m10 = slope.x * m.m00 + slope.y * m.m20;
        m.m12 = slope.x * m.m02 + slope.y * m.m22;
        return m;
    }

    /// Where the tuft of this carpet slot stands.
    private Vector3 Slot(int i, int j)
    {
        int b = (j * CarpetSide + i) * 6;
        return new Vector3(i * CarpetStep - CarpetHalf + (slots[b + 2] & 15) * 0.05f - 0.375f, (slots[b + 4] | slots[b + 5] << 8) / 400f - 5f, j * CarpetStep - CarpetHalf + (slots[b + 2] >> 4) * 0.05f - 0.375f);
    }

    /// How steep the ground is there, worked out from the tufts around it (the flat plane that fits them best).
    private Vector2 Slope(int i, int j, Vector3 at)
    {
        float xx = 0f, xz = 0f, zz = 0f, xy = 0f, zy = 0f;
        for (int v = Mathf.Max(j - 1, 0); v <= Mathf.Min(j + 1, CarpetSide - 1); v++)
            for (int u = Mathf.Max(i - 1, 0); u <= Mathf.Min(i + 1, CarpetSide - 1); u++)
            {
                if ((slots[(v * CarpetSide + u) * 6] & 7) == 0 || (u == i && v == j)) continue;
                Vector3 d = Slot(u, v) - at;
                xx += d.x * d.x; xz += d.x * d.z; zz += d.z * d.z; xy += d.x * d.y; zy += d.z * d.y;
            }
        float whole = xx * zz - xz * xz;
        if (whole < 0.05f) return Vector2.zero;     // too few neighbours, or all in one line
        return new Vector2(Mathf.Clamp((xy * zz - zy * xz) / whole, -1.2f, 1.2f), Mathf.Clamp((zy * xx - xy * xz) / whole, -1.2f, 1.2f));
    }

    private Cell Patch(int i0, int j0)
    {
        var lists = new List<Matrix4x4>[plants.Length];
        Matrix4x4 root = transform.localToWorldMatrix;
        float low = float.MaxValue, high = float.MinValue; bool any = false;
        for (int j = j0; j < Mathf.Min(j0 + CarpetCell, CarpetSide); j++)
            for (int i = i0; i < Mathf.Min(i0 + CarpetCell, CarpetSide); i++)
            {
                int b = (j * CarpetSide + i) * 6, kind = slots[b] & 7, flower = slots[b] >> 3;
                if (kind == 0) continue;
                Vector3 at = Slot(i, j);
                float size = slots[b + 1] * 0.01f, turn = slots[b + 3] * 360f / 255f;
                Vector2 slope = Slope(i, j, at);
                (lists[carpetPlants[kind - 1]] ??= new List<Matrix4x4>()).Add(root * Planted(at + Vector3.down * 0.02f, turn, size, slope));
                if (flower > 0) (lists[carpetPlants[Mathf.Min(3 + flower, carpetPlants.Length - 1)]] ??= new List<Matrix4x4>()).Add(root * Planted(at + new Vector3(0.2f, 0.2f * slope.x, 0f), turn, 0.9f + size * 0.3f, slope));
                low = Mathf.Min(low, at.y); high = Mathf.Max(high, at.y); any = true;
            }
        if (!any) return new Cell();
        var c = new Cell { things = new Matrix4x4[plants.Length][] };
        for (int k = 0; k < lists.Length; k++) c.things[k] = lists[k]?.ToArray();
        float wide = CarpetCell * CarpetStep;
        c.bounds = new Bounds(root.MultiplyPoint3x4(new Vector3(i0 * CarpetStep - CarpetHalf + wide * 0.5f, (low + high) * 0.5f + 0.5f, j0 * CarpetStep - CarpetHalf + wide * 0.5f)), new Vector3(wide + 2f, high - low + 2f, wide + 2f));
        return c;
    }

    private float Reach(Plant p, int level) => p.reach[Mathf.Min(level, p.reach.Length - 1)] * (p.kind == Kind.Tree || p.kind == Kind.Rock ? treeDistance : grassDistance);

    // Runs once per camera batch, before anything is drawn.
    private void Draw(ScriptableRenderContext context, List<Camera> cameras)
    {
        if (loadedAt != transform.localToWorldMatrix) Load();       // the island was moved: the plants go with it
        if ((cells.Count == 0 && slots == null) || own == null) return;
        foreach (Camera cam in cameras)
            if (cam.cameraType == CameraType.Game || cam.cameraType == CameraType.SceneView) DrawFor(cam);
    }

    private void DrawFor(Camera cam)
    {
        Vector3 eye = cam.transform.position; bool mirror = cam == StillWaters.Mirror; Sight sight = mirror ? mirrored : own;
        float grass = 0f;
        foreach (Plant p in plants) if (p.kind == Kind.Grass) grass = Mathf.Max(grass, Reach(p, p.levels.Length - 1));
        // The island has several fields (one per village, one for the wild trees). One without grass has no say in where grass fades.
        if (grass > 0f && !mirror) Shader.SetGlobalVector(FadeId, new Vector4(grass * 0.62f, grass * 0.98f, 0f, 0f));
        // The lists only change when the view does; standing still costs nothing but the draw calls.
        if ((moreToUnpack && !mirror) || cam != sight.by || (eye - sight.at).sqrMagnitude > 0.25f || Quaternion.Angle(cam.transform.rotation, sight.turn) > 1f) Sort(cam, eye, sight, mirror);

        for (int k = 0; k < plants.Length; k++)
        {
            Plant p = plants[k];
            for (int l = 0; l < p.levels.Length; l++)
            {
                List<Matrix4x4> all = sight.draw[k][l];
                if (all.Count == 0) continue;
                Level model = p.levels[l];
                for (int s = 0; s < model.mesh.subMeshCount && s < model.materials.Length; s++)
                {
                    var how = new RenderParams(model.materials[s])
                    {
                        camera = cam, layer = gameObject.layer, receiveShadows = true, worldBounds = new Bounds(eye, Vector3.one * 4000f),
                        shadowCastingMode = l <= p.shadowLevels && !mirror ? ShadowCastingMode.On : ShadowCastingMode.Off, lightProbeUsage = LightProbeUsage.Off,
                    };
                    for (int i = 0; i < all.Count; i += Batch) Graphics.RenderMeshInstanced(how, model.mesh, s, all, Mathf.Min(Batch, all.Count - i), i);
                }
            }
        }
    }

    private void Sort(Camera cam, Vector3 eye, Sight sight, bool mirror)
    {
        sight.by = cam; sight.at = eye; sight.turn = cam.transform.rotation;
        foreach (List<Matrix4x4>[] levels in sight.draw) foreach (List<Matrix4x4> l in levels) l.Clear();
        if (mirror) GeometryUtility.CalculateFrustumPlanes(StillWaters.MirrorView, view); else GeometryUtility.CalculateFrustumPlanes(cam, view);
        if (slots != null && !mirror)
        {
            float reach = 0f;
            foreach (int k in carpetPlants) reach = Mathf.Max(reach, Reach(plants[k], plants[k].levels.Length - 1));
            Unpack(eye, reach + 2f);
            foreach (Cell c in patches.Values) if (c.things != null) Gather(c, eye, sight, false);
        }
        foreach (Cell c in cells) Gather(c, eye, sight, mirror);
    }

    private void Gather(Cell c, Vector3 eye, Sight sight, bool mirror)
    {
        {
            // A little wider than the view, so shadows and the turn of one frame never show a gap.
            Bounds b = c.bounds; float away = Mathf.Sqrt(b.SqrDistance(eye));
            b.Expand(away < 60f ? 16f : 3f);
            if (!GeometryUtility.TestPlanesAABB(view, b)) return;
            for (int k = 0; k < plants.Length; k++)
            {
                Matrix4x4[] things = c.things[k];
                if (things == null) continue;
                Plant p = plants[k]; int last = p.levels.Length - 1;
                float end = Reach(p, last), thin = p.kind == Kind.Tree ? float.MaxValue : end * 0.82f;
                if (away > end || (mirror && (p.kind == Kind.Grass || p.kind == Kind.Flower))) continue;
                float simpler = mirror ? 2.2f : 1f;     // the mirror picture is small and rippled: simpler trees will do
                foreach (Matrix4x4 m in things)
                {
                    float dx = m.m03 - eye.x, dy = m.m13 - eye.y, dz = m.m23 - eye.z, d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (d >= end) continue;
                    // The last stretch before something is dropped it shrinks into the ground, so nothing pops in or out.
                    Matrix4x4 put = m;
                    if (d > thin && p.kind != Kind.Grass) { float s = (end - d) / (end - thin); for (int col = 0; col < 3; col++) put.SetColumn(col, m.GetColumn(col) * s); }
                    for (int l = 0; l <= last; l++) if (l == last || d * simpler < Reach(p, l)) { sight.draw[k][l].Add(put); break; }
                }
            }
        }
    }

    /// Tells the grass where feet are now, and where they were a moment ago. Old prints let go like a spring: up, a little past, still.
    private static void TreadGrass(Vector3 eye)
    {
        if (stepFrame == Time.frameCount) return;       // once a frame, however many islands there are
        stepFrame = Time.frameCount;
        float now = Time.time;
        steps.Clear();
        for (int i = Walkers.Count - 1; i >= 0; i--)
        {
            Transform w = Walkers[i];
            if (w == null) { Walkers.RemoveAt(i); if (w is not null) lastPrint.Remove(w); continue; }
            Vector3 p = w.position;
            steps.Add(new Vector4(p.x, p.y, p.z, 1f));
            if (lastPrint.TryGetValue(w, out Vector3 before) && (p - before).sqrMagnitude < StepEvery * StepEvery) continue;
            if (lastPrint.ContainsKey(w)) prints.Add(new Print { at = before, time = now });
            lastPrint[w] = p;
        }
        int standing = steps.Count;
        for (int i = prints.Count - 1; i >= 0; i--)
        {
            float age = now - prints[i].time - Pressed;
            if (age > Spring) { prints.RemoveAt(i); continue; }
            float hold = age <= 0f ? 1f : Mathf.Exp(-2.6f * age) * Mathf.Cos(7f * age) * Mathf.Clamp01((Spring - age) * 3f);
            Vector3 p = prints[i].at;
            steps.Add(new Vector4(p.x, p.y, p.z, hold));
        }
        // Where people stand now (they are first in the list), for the soft dark patch under everyone: LightIt in MistwoodCommon.hlsl.
        int people = Mathf.Min(standing, feet.Length);
        for (int i = 0; i < people; i++) feet[i] = steps[i];
        Shader.SetGlobalVectorArray(FeetId, feet); Shader.SetGlobalFloat(FeetCountId, people);
        if (steps.Count > MaxSteps) steps.Sort((a, b) => (((Vector3)a) - eye).sqrMagnitude.CompareTo((((Vector3)b) - eye).sqrMagnitude));
        int n = Mathf.Min(steps.Count, MaxSteps);
        for (int i = 0; i < n; i++) sent[i] = steps[i];
        Shader.SetGlobalVectorArray(StepsId, sent);
        Shader.SetGlobalFloat(StepCountId, n);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget() { Walkers.Clear(); prints.Clear(); lastPrint.Clear(); stepFrame = -1; Shader.SetGlobalFloat(StepCountId, 0f); Shader.SetGlobalFloat(FeetCountId, 0f); }

    private void LateUpdate()
    {
        if (!Application.isPlaying) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 at = cam.transform.position;
        TreadGrass(at);
        if ((at - poolAt).sqrMagnitude < 9f) return;
        poolAt = at;
        int used = 0;
        foreach ((Vector3 p, float r, float h) in solids)
        {
            if ((p - at).sqrMagnitude > SolidRange * SolidRange) continue;
            if (used >= SolidPool) break;
            if (used == pool.Count)
            {
                var go = new GameObject("Tree Trunk (near you)") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                pool.Add(go.AddComponent<CapsuleCollider>());
            }
            CapsuleCollider c = pool[used++];
            c.radius = r; c.height = h; c.center = Vector3.up * h * 0.45f;
            c.transform.position = p; c.gameObject.SetActive(true);
        }
        for (int i = used; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
    }
}
