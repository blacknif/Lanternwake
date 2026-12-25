// Lanternwake - BladeTrail
// The light on a blade, on every PC: a short streak behind the edge while it cuts (Jovan: bold but short), and a glint
// that runs along the edge when it's drawn, looked at, or an axe is raised all the way. The streak is made from where the
// blade really was over the last frames, smoothed between them, so it always fits the swing.
// It lives in your view (or beside the Keeper who swings), so walking, turning or a moving boat doesn't smear it.
using System.Collections.Generic;
using UnityEngine;

public class BladeTrail : MonoBehaviour
{
    private const int Smooth = 6;             // pieces between two frames
    private const float GlintSeconds = 0.32f;

    private struct Slice { public Vector3 low, high; public float at; public bool first; }
    private readonly List<Slice> slices = new List<Slice>();
    private readonly List<Vector3> points = new List<Vector3>();
    private readonly List<Color> colours = new List<Color>();
    private readonly List<Vector4> uvs = new List<Vector4>();
    private readonly List<int> corners = new List<int>();
    private static Material material;
    private Mesh mesh;
    private MeshRenderer look;
    private bool cutting;
    private float glintAt = -1f;
    private bool glintAtTip;

    /// <summary>Under this space (your view, or the player), so it moves along with it.</summary>
    public static BladeTrail Make(Transform space)
    {
        var go = new GameObject("Blade Trail");
        go.transform.SetParent(space, false);
        int layer = LayerMask.NameToLayer(Effects.LayerName);
        if (layer >= 0) go.layer = layer;
        var trail = go.AddComponent<BladeTrail>();
        trail.mesh = new Mesh { name = "Blade Trail" };
        trail.mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = trail.mesh;
        trail.look = go.AddComponent<MeshRenderer>();
        if (material == null) material = new Material(Resources.Load<Shader>("Effects/BladeLight"));
        trail.look.sharedMaterial = material;
        trail.look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.look.receiveShadows = false;
        trail.look.enabled = false;
        return trail;
    }

    private void OnDestroy() => Destroy(mesh);

    // The edge of each blade in the item's own space (metres: up the blade, and forward to its edge), measured on the
    // Blender models. low = where the streak starts, which is further up than the hilt.
    private static void Edge(WeaponData w, out Vector3 low, out Vector3 high)
    {
        if (w.IsCharged) { low = new Vector3(0f, 0.30f, 0.08f); high = new Vector3(0f, 0.57f, 0.15f); }        // the axe's head
        else if (w.canParry) { low = new Vector3(0f, 0.28f, 0.017f); high = new Vector3(0f, 0.785f, -0.055f); }  // the cutlass, curving back
        else { low = new Vector3(0f, 0.09f, 0.016f); high = new Vector3(0f, 0.245f, 0f); }                       // the knife
    }

    /// <summary>A star of light runs along the edge after this many seconds (atTip: it only flashes at the end).</summary>
    public void Glint(float after, bool atTip = false) { glintAt = Time.time + after; glintAtTip = atTip; }

    /// <summary>Put away or swapped: nothing left behind.</summary>
    public void Clear() { slices.Clear(); glintAt = -1f; cutting = false; look.enabled = false; }

    /// <summary>Every frame, after the hands have moved. blade = the weapon as this PC shows it.</summary>
    public void Step(WeaponData w, Transform blade, bool cut, bool stab, float strength)
    {
        float life = w.IsCharged ? 0.15f : w.canParry ? 0.13f : 0.10f, now = Time.time;
        Edge(w, out Vector3 low, out Vector3 high);
        if (cut)
        {
            Vector3 a = low, b = high;
            if (stab)   // thrust along its own length: the streak is as wide as the blade, not as long
            {
                float wide = w.canParry ? 0.05f : 0.03f;
                a = high + new Vector3(0f, -0.02f, -wide);
                b = high + new Vector3(0f, -0.02f, wide);
            }
            slices.Add(new Slice { low = transform.InverseTransformPoint(blade.TransformPoint(a)), high = transform.InverseTransformPoint(blade.TransformPoint(b)),
                                   at = now, first = !cutting });
        }
        cutting = cut;
        while (slices.Count > 0 && now - slices[0].at > life) slices.RemoveAt(0);

        if (slices.Count == 0 && (glintAt < 0f || now < glintAt)) { look.enabled = false; return; }

        points.Clear(); colours.Clear(); uvs.Clear(); corners.Clear();
        Color light = Effects.LightNow;
        // Steel only shines as bright as its surroundings, but a swing should still read at night.
        Color tint = new Color(Mathf.Clamp(light.r, 0.3f, 1f), Mathf.Clamp(light.g, 0.3f, 1f), Mathf.Clamp(light.b, 0.34f, 1f), strength);
        for (int i = 1; i < slices.Count; i++)
        {
            if (slices[i].first) continue;
            Slice p1 = slices[i - 1], p2 = slices[i];
            Slice p0 = i >= 2 && !p1.first ? slices[i - 2] : p1, p3 = i + 1 < slices.Count && !slices[i + 1].first ? slices[i + 1] : p2;
            for (int k = 0; k <= Smooth; k++)
            {
                float t = k / (float)Smooth, old = Mathf.Clamp01((now - Mathf.Lerp(p1.at, p2.at, t)) / life);
                int n = points.Count;
                Add(Curve(p0.low, p1.low, p2.low, p3.low, t), tint, new Vector4(old, stab ? 0.45f : 0f, 0f));
                Add(Curve(p0.high, p1.high, p2.high, p3.high, t), tint, new Vector4(old, stab ? 0.9f : 1f, 0f));
                if (k > 0) { corners.Add(n - 2); corners.Add(n - 1); corners.Add(n); corners.Add(n); corners.Add(n - 1); corners.Add(n + 1); }
            }
        }
        AddGlint(w, blade, low, high);

        look.enabled = corners.Count > 0;
        if (!look.enabled) return;
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetColors(colours);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(corners, 0);
        mesh.RecalculateBounds();
    }

    private void Add(Vector3 at, Color colour, Vector4 uv) { points.Add(at); colours.Add(colour); uvs.Add(uv); }

    private void AddGlint(WeaponData w, Transform blade, Vector3 low, Vector3 high)
    {
        if (glintAt < 0f || Time.time < glintAt) return;
        float t = (Time.time - glintAt) / GlintSeconds;
        Camera cam = Camera.main;
        if (t >= 1f || cam == null) { glintAt = -1f; return; }
        Vector3 at = blade.TransformPoint(Vector3.Lerp(low, high, glintAtTip ? 1f : t * t * (3f - 2f * t)));
        float scale = blade.lossyScale.x, size = (w.IsCharged ? 0.11f : w.canParry ? 0.10f : 0.055f) * scale * (glintAtTip ? 1.6f : 1f) * Mathf.Sin(t * Mathf.PI);
        at = Vector3.MoveTowards(at, cam.transform.position, 0.02f * scale);   // just in front of the steel, not half inside it
        Quaternion turn = cam.transform.rotation * Quaternion.Euler(0f, 0f, 20f + 50f * t);
        Color warm = new Color(1f, 0.96f, 0.86f, 1f);
        int n = points.Count;
        for (int i = 0; i < 4; i++)
        {
            float x = i % 2, y = i / 2;
            Add(transform.InverseTransformPoint(at + turn * new Vector3((x - 0.5f) * 2f * size, (y - 0.5f) * 2f * size, 0f)), warm, new Vector4(x, y, 1f));
        }
        corners.Add(n); corners.Add(n + 2); corners.Add(n + 1); corners.Add(n + 1); corners.Add(n + 2); corners.Add(n + 3);
    }

    // A smooth line through p1 and p2 (Catmull-Rom), bending the way the points before and after say.
    private static Vector3 Curve(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t) =>
        0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t) + (3f * p1 - p0 - 3f * p2 + p3) * (t * t * t));
}
