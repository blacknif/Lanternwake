// Lanternwake - HarpoonLooks
// The Harpoon Gun's moving parts and its rope, as looks (like LeverRifle for the rifle): the trigger and hammer, the reel
// turning as the line runs out and winds in, the harpoon sliding home, and the hemp rope from the reel to the harpoon.
// PlayerWeapons runs the harpoon itself and calls this on every PC to show it.
// The model has children "Hammer", "Trigger", "Reel" (turns on its axle), "Harpoon" (slides along the barrel) and "Line"
// (the rope from the reel to the harpoon while it's loaded). Points are in the item's own space (metres: right, up,
// forward; the fist at the pivot, barrel along +Z) and match ArtSource/Tools/build_harpoongun.py.
using System.Collections.Generic;
using UnityEngine;

public static class HarpoonLooks
{
    public static readonly Vector3 Axle = new Vector3(0f, 0.014f, 0.29f);      // the reel's
    public static readonly Vector3 Home = new Vector3(0f, 0.08f, 0.5f);        // where the harpoon's pivot sits when it's loaded
    public static readonly Vector3 Ring = new Vector3(0f, -0.0247f, -0.0796f); // from the harpoon's pivot: the ring its rope is tied to
    public const float WoundRadius = 0.0265f;                                  // the reel with its rope on, to the rope's middle
    public const float RopeRadius = 0.003f;
    public const float ForeEndRadius = 0.028f;                                 // what the left hand closes round
    public const float HammerCocked = -38f;                                    // degrees back
    public const float SlideSeconds = 0.12f, CockAfter = 0.25f;                // home again: slid in, then the hammer drawn back
    public const float KickDegrees = 3f;                                       // the view, on a shot
    private const float SlideFrom = 0.22f;                                     // metres out of the barrel as it comes home
    private const float FastestReel = 1500f;                                   // degrees a second: any faster and it seems to stand still

    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    /// <summary>The hammer (degrees back = minus) and the trigger: snapped down by the shot, drawn back once the harpoon is home.</summary>
    public static float Hammer(float sinceShot, bool loaded, float sinceHome, float sinceDrawn, out float trigger)
    {
        trigger = 14f * (1f - Mathf.Clamp01((sinceShot - 0.06f) / 0.1f));
        return loaded && sinceHome > CockAfter && sinceDrawn > 0.28f ? HammerCocked : 0f;
    }

    /// <summary>How far the harpoon still is from home (metres out along the barrel) this long after it came back.</summary>
    public static float Out(float sinceHome) => SlideFrom * (1f - Mathf.Clamp01(sinceHome / SlideSeconds));

    /// <summary>The gun pushed back a little as the harpoon knocks home (view metres).</summary>
    public static Vector3 HomePush(float sinceHome)
    {
        float t = (sinceHome - SlideSeconds) / 0.22f;
        return t <= 0f || t >= 1f ? Vector3.zero : new Vector3(0f, 0.003f, -0.018f) * (Mathf.Sin(Mathf.PI * Mathf.Sqrt(t)) * (1f - t * 0.5f));
    }

    /// <summary>Just stuck in something: the shaft quivers about its point and settles.</summary>
    public static Quaternion Quiver(float sinceLanded)
    {
        if (sinceLanded < 0f || sinceLanded > 0.8f) return Quaternion.identity;
        float shake = 5f * Mathf.Exp(-6f * sinceLanded) * Mathf.Sin(sinceLanded * 75f);
        return Quaternion.Euler(shake, shake * 0.35f, 0f);
    }

    /// <summary>The reel's turn (degrees) after the rope got `longer` metres longer this frame (shorter = minus). Rope runs
    /// off the bottom of the reel, forward.</summary>
    public static float Turn(float turn, float longer, float dt)
    {
        float most = FastestReel * dt;
        return Mathf.Repeat(turn - Mathf.Clamp(longer / WoundRadius * Mathf.Rad2Deg, -most, most), 360f);
    }

    /// <summary>Loaded again: the reel eases on to where its crank rests.</summary>
    public static float Settle(float turn, float dt) => Mathf.Repeat(Mathf.MoveTowardsAngle(turn, 0f, 720f * dt), 360f);

    // ---- the parts on a held copy (your view's, and your Keeper's for everyone else) ----
    private class Parts
    {
        public Transform hammer, trigger, reel, harpoon, line;
        public Quaternion hammerRest, triggerRest, reelRest;
        public Vector3 harpoonRest;
    }
    private static readonly Dictionary<Transform, Parts> parts = new Dictionary<Transform, Parts>();

    /// <summary>Poses a held copy. loaded = the harpoon is in the barrel (out metres from home); otherwise it and its
    /// line are hidden, and the flying one and the long rope are drawn instead.</summary>
    public static void Pose(GameObject visual, bool loaded, float outBy, float hammer, float trigger, float reel)
    {
        if (visual == null) return;
        Parts p = Find(visual.transform);
        if (p.hammer != null) p.hammer.localRotation = p.hammerRest * Quaternion.Euler(hammer, 0f, 0f);
        if (p.trigger != null) p.trigger.localRotation = p.triggerRest * Quaternion.Euler(trigger, 0f, 0f);
        if (p.reel != null) p.reel.localRotation = p.reelRest * Quaternion.Euler(reel, 0f, 0f);
        if (p.harpoon != null)
        {
            p.harpoon.localPosition = p.harpoonRest + Vector3.forward * outBy;
            if (p.harpoon.gameObject.activeSelf != loaded) p.harpoon.gameObject.SetActive(loaded);
        }
        bool tied = loaded && outBy <= 0f;
        if (p.line != null && p.line.gameObject.activeSelf != tied) p.line.gameObject.SetActive(tied);
    }

    private static Parts Find(Transform root)
    {
        if (parts.TryGetValue(root, out Parts p)) return p;
        if (parts.Count > 16) { var dead = new List<Transform>(); foreach (var k in parts.Keys) if (k == null) dead.Add(k); foreach (var k in dead) parts.Remove(k); }
        p = new Parts();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Hammer" && p.hammer == null) { p.hammer = t; p.hammerRest = t.localRotation; }
            else if (t.name == "Trigger" && p.trigger == null) { p.trigger = t; p.triggerRest = t.localRotation; }
            else if (t.name == "Reel" && p.reel == null) { p.reel = t; p.reelRest = t.localRotation; }
            else if (t.name == "Harpoon" && p.harpoon == null) { p.harpoon = t; p.harpoonRest = t.localPosition; }
            else if (t.name == "Line" && p.line == null) p.line = t;
        }
        parts[root] = p;
        return p;
    }

    /// <summary>Where the rope leaves the reel (item space) on its way to a point (item space): off the bottom or front of
    /// the reel, whichever lies in line with it.</summary>
    public static Vector3 OffReel(Vector3 to)
    {
        Vector3 d = to - Axle;
        float a = Mathf.Clamp(Mathf.Atan2(-d.z, d.y) * Mathf.Rad2Deg, -130f, -30f) * Mathf.Deg2Rad;
        if (d.z < 0f) a = -130f * Mathf.Deg2Rad;   // behind you: it can't wrap round the gun
        return Axle + new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * WoundRadius;
    }

    /// <summary>The rope that's out: a round tube wearing the same hemp as the rope on the reel. One mesh, moved every
    /// frame without making anything new.</summary>
    public class Rope
    {
        private const int Points = 40, Sides = 7;
        private const float TileLength = 0.076f;   // metres of rope in one texture (make_harpoon_rope.py)
        private const float NearFade = 2f;         // metres from the gun over which it goes from the hands' size to life size
        private readonly GameObject go;
        private readonly Mesh mesh;
        private readonly Vector3[] verts = new Vector3[Points * (Sides + 1)], normals = new Vector3[Points * (Sides + 1)];
        private readonly Vector4[] tangents = new Vector4[Points * (Sides + 1)];
        private readonly Vector2[] uvs = new Vector2[Points * (Sides + 1)];
        private readonly Vector3[] line = new Vector3[Points];
        private static readonly float[] cos = new float[Sides + 1], sin = new float[Sides + 1];
        private static Material material;

        public Rope()
        {
            for (int k = 0; k <= Sides; k++) { cos[k] = Mathf.Cos(k * 2f * Mathf.PI / Sides); sin[k] = Mathf.Sin(k * 2f * Mathf.PI / Sides); }
            if (material == null) material = Resources.Load<Material>("HarpoonRope");   // Lanternwake → Combat → Use Weapon Models makes it
            if (material == null) material = CoachGun.Paint(new Color(0.68f, 0.57f, 0.41f));   // not run yet: the hemp's plain colour
            mesh = new Mesh { name = "Harpoon Rope" };
            mesh.MarkDynamic();
            var tris = new int[(Points - 1) * Sides * 6];
            for (int i = 0, n = 0; i < Points - 1; i++)
                for (int k = 0; k < Sides; k++)
                {
                    int a = i * (Sides + 1) + k, b = a + Sides + 1;
                    tris[n++] = a; tris[n++] = a + 1; tris[n++] = b;
                    tris[n++] = b; tris[n++] = a + 1; tris[n++] = b + 1;
                }
            mesh.vertices = verts;
            mesh.triangles = tris;
            go = new GameObject("Harpoon Rope");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Show(bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }
        public void Destroy() { if (go != null) Object.Destroy(go); Object.Destroy(mesh); }

        /// <summary>How big something this far from the gun is drawn. Your own hands are drawn smaller and nearer to your
        /// eyes than they are (handScale); the rope and harpoon grow out of that to life size.</summary>
        public static float DrawnSize(float fromGun, float handScale) => Mathf.Lerp(handScale, 1f, Smooth(fromGun / NearFade));

        /// <summary>Hangs the rope from the harpoon's ring to the gun, both where they'd be at life size, sagging by a share
        /// of its length. eye = your eyes; handScale = the size your hands are drawn at (1 for everyone else's gun).</summary>
        public void Draw(Vector3 ring, Vector3 gun, float sag, Vector3 eye, float handScale)
        {
            float length = Vector3.Distance(ring, gun), drop = Mathf.Min(length * sag, 0.8f);
            for (int i = 0; i < Points; i++)
            {
                float t = 1f - (float)i / (Points - 1);
                t = 1f - t * t;                                  // closer together near the gun, where you see it best
                line[i] = Vector3.Lerp(ring, gun, t) + Vector3.down * (4f * t * (1f - t) * drop);
            }
            float along = 0f;
            for (int i = 0, n = 0; i < Points; i++)
            {
                if (i > 0) along += Vector3.Distance(line[i], line[i - 1]);
                Vector3 dir = line[Mathf.Min(i + 1, Points - 1)] - line[Mathf.Max(i - 1, 0)];
                dir = dir.sqrMagnitude > 1e-10f ? dir.normalized : Vector3.forward;
                Vector3 right = Vector3.Cross(Mathf.Abs(dir.y) > 0.98f ? Vector3.forward : Vector3.up, dir).normalized, up = Vector3.Cross(dir, right);
                float size = DrawnSize(Vector3.Distance(line[i], gun), handScale);
                Vector3 fromEye = line[i] - eye, at = handScale < 1f ? eye + fromEye * size : line[i];
                // Never thinner than about a pixel and a half, or it flickers far away.
                float radius = Mathf.Max(RopeRadius, fromEye.magnitude * 0.0008f) * (handScale < 1f ? size : 1f);
                var tangent = new Vector4(dir.x, dir.y, dir.z, -1f);
                for (int k = 0; k <= Sides; k++, n++)
                {
                    Vector3 normal = right * cos[k] + up * sin[k];
                    verts[n] = at + normal * radius;
                    normals[n] = normal;
                    tangents[n] = tangent;
                    uvs[n] = new Vector2(along / TileLength, (float)k / Sides);   // counted from the harpoon: the twist runs out with it
                }
            }
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateBounds();
        }
    }
}
