// Lanternwake - PointsOfInterestIslets
// Lanternwake → World → Make Points Of Interest Islets: swaps the flat sand discs of four Shallows places for small
// Unity Terrain islets (Island Maker's sand / grass / rock / seabed look), then dresses them again (Dress Points Of
// Interest) so every prop, rock and plant sits on the new ground:
//   Gull Wreck     a long low sandbar along the beached hull, a shallow shelf round it
//   Saltjaw Wreck  a rocky reef islet in rough shelves, a sandy cove where the hull lies, rocks under the water
//   Pearl Shoals   three low sand islets on wide shallow shoals (the big one holds the diver's hut)
//   Eel Hollow     an atoll: a rocky ring round a lagoon (two gaps for boats), the tiny loot islet in the middle
// Drift Line stays open water. Each islet is a child "Islet Terrain" of its place (its data in Assets/Art/World/
// Terrain/POI_*), so moving a place still moves everything; running this again rebuilds the four from scratch (sculpt
// by hand afterwards with Unity's Terrain tools if you like, but re-running would undo that). Terrains also show up on
// the map table and count as land for the sea sounds, with no extra steps.
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PointsOfInterestIslets
{
    private const string TerrainName = "Islet Terrain";
    private static float sea;

    // Pearl Shoals' islets (offset from the place's middle in m, radius, top above the sea). Dressing uses them too.
    internal static readonly (Vector2 at, float radius, float top)[] PearlIslets =
    {
        (new Vector2(0f, 0f), 15f, 2.3f), (new Vector2(30f, 16f), 8f, 1.4f), (new Vector2(-22f, 28f), 7f, 1.3f),
    };

    // Eel Hollow's ring: radius of its crest (the sea stacks stand on it), half its width, and where the two gaps are.
    private const float RingRadius = 30f, RingHalfWidth = 6f, HollowIsletRadius = 7.5f;
    private static readonly float[] RingGaps = { 25.7f, 205.7f };   // degrees from +Z, between the stacks

    [MenuItem("Lanternwake/World/Make Points Of Interest Islets")]
    private static void Make()
    {
        GameObject root = GameObject.Find("Points Of Interest");
        if (root == null) { EditorUtility.DisplayDialog("Islets", "Run Lanternwake → World → Add Shallows Points Of Interest first.", "OK"); return; }
        Ocean ocean = UnityEngine.Object.FindAnyObjectByType<Ocean>();
        sea = ocean != null ? ocean.SeaLevel : 0f;

        int made = 0;
        Transform gull = root.transform.Find("Gull Wreck");
        if (gull != null) { Build(gull, 120f, 11, Sandbar(HullYaw(gull, 25f)), null); made++; }
        Transform salt = root.transform.Find("Saltjaw Wreck");
        if (salt != null) { Build(salt, 130f, 22, Reef(HullSpot(salt, new Vector2(-5f, 3f))), ReefRock); made++; }
        Transform pearl = root.transform.Find("Pearl Shoals");
        if (pearl != null) { Build(pearl, 180f, 33, Shoals, null); made++; }
        Transform hollow = root.transform.Find("Eel Hollow");
        if (hollow != null) { Build(hollow, 140f, 44, Atoll, AtollRock); made++; }

        Physics.SyncTransforms();
        PointsOfInterestDressing.Dress();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log($"[Islets] {made} islets made and dressed. Press Ctrl+S.", root);
    }

    // ============ One islet ============
    // height(x, z, noise) = metres above the sea, x/z from the place's middle. rock(x, z, above) = extra rock paint 0..1.
    private static void Build(Transform place, float size, int seed, Func<float, float, float, float> height,
                              Func<float, float, float, float> rock)
    {
        // The old sand discs go; the hull stays (re-seated below).
        for (int i = place.childCount - 1; i >= 0; i--)
            if (place.GetChild(i).name == "Islet") Undo.DestroyObjectImmediate(place.GetChild(i).gameObject);

        string file = "";
        foreach (char c in place.name) if (char.IsLetterOrDigit(c)) file += c;
        string path = $"{IslandMaker.Folder}/POI_{file}_TerrainData.asset";
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
        if (data == null) { data = new TerrainData(); AssetDatabase.CreateAsset(data, path); }
        Undo.RegisterCompleteObjectUndo(data, "Make Islets");
        int res = IslandMaker.HeightRes;
        data.heightmapResolution = res;
        data.alphamapResolution = IslandMaker.PaintRes;
        data.baseMapResolution = 512;
        data.SetDetailResolution(32, 16);
        float depth = IslandMaker.EdgeDepth, range = IslandMaker.EdgeDepth + IslandMaker.MaxLand;
        data.size = new Vector3(size, range, size);

        var rng = new System.Random(seed);
        float ox = (float)rng.NextDouble() * 1000f, oz = (float)rng.NextDouble() * 1000f;
        float half = size * 0.5f;
        var heights = new float[res, res];
        for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float x = xi / (float)(res - 1) * size - half, z = zi / (float)(res - 1) * size - half;
                float e = height(x, z, IslandMaker.Fbm(ox + x, oz + z));
                // Fall away to the deepest water at the square's edge, so its outline never shows.
                float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) / half;
                e = Mathf.Lerp(e, -depth, IslandMaker.Smooth(Mathf.Clamp01((edge - 0.8f) / 0.2f)));
                heights[zi, xi] = Mathf.Clamp01((e + depth) / range);
            }
        data.SetHeights(0, 0, heights);
        data.terrainLayers = IslandMaker.Layers();
        float bottom = sea - depth;
        IslandMaker.Paint(data, sea, bottom);
        if (rock != null) AddRock(data, half, bottom, rock);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();

        Transform old = place.Find(TerrainName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        GameObject go = Terrain.CreateTerrainGameObject(data);
        Undo.RegisterCreatedObjectUndo(go, "Make Islets");
        go.name = TerrainName;
        go.transform.SetParent(place, false);
        go.transform.position = new Vector3(place.position.x - half, bottom, place.position.z - half);
        go.isStatic = true;
        IslandMaker.SetUpTerrain(go.GetComponent<Terrain>());

        // The wreck rests in the new sand: its keel a little under the ground where it lies.
        Transform hull = place.Find("Hull");
        if (hull != null)
        {
            Vector3 local = hull.position - place.position;
            float ground = sea + height(local.x, local.z, 0f);
            Undo.RecordObject(hull, "Make Islets");
            hull.position = new Vector3(hull.position.x, ground - 0.6f, hull.position.z);
        }
    }

    // More rock where the shape asks for it (reefs, the atoll ring), on top of Island Maker's height/slope paint.
    private static void AddRock(TerrainData data, float half, float bottom, Func<float, float, float, float> rock)
    {
        int res = data.alphamapResolution;
        float[,,] a = data.GetAlphamaps(0, 0, res, res);
        for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float u = (xi + 0.5f) / res, v = (zi + 0.5f) / res;
                float above = bottom + data.GetInterpolatedHeight(u, v) - sea;
                float want = Mathf.Clamp01(rock(u * half * 2f - half, v * half * 2f - half, above));
                if (want <= a[zi, xi, 2]) continue;
                float keep = (1f - want) / Mathf.Max(0.0001f, 1f - a[zi, xi, 2]);
                for (int l = 0; l < 4; l++) a[zi, xi, l] = l == 2 ? want : a[zi, xi, l] * keep;
            }
        data.SetAlphamaps(0, 0, a);
    }

    // ============ The shapes (metres above the sea; noise is -1..1) ============
    // Gull Wreck: a long low sandbar along the hull, a shallow sand shelf round it, then deep water.
    private static Func<float, float, float, float> Sandbar(float yawDegrees)
    {
        float yaw = yawDegrees * Mathf.Deg2Rad;
        Vector2 along = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)), across = new Vector2(along.y, -along.x);
        return (x, z, n) =>
        {
            var p = new Vector2(x, z);
            float u = Vector2.Dot(p, along) / 32f, v = Vector2.Dot(p, across) / 15f;
            float r = Mathf.Sqrt(u * u + v * v) * (1f + 0.12f * n);
            if (r < 0.8f) return Mathf.Lerp(2f, 1.4f, IslandMaker.Smooth(r / 0.8f)) + 0.35f * n * (1f - r / 0.8f);   // low dunes
            if (r < 1f) return Mathf.Lerp(1.4f, -0.6f, (r - 0.8f) / 0.2f);                                             // beach
            if (r < 1.9f)                                                                                               // the shelf
            {
                float s = (r - 1f) / 0.9f;
                return Mathf.Lerp(-0.6f, -3.5f, IslandMaker.Smooth(s)) + 0.3f * n * Mathf.Sin(s * Mathf.PI);
            }
            return Mathf.Lerp(-3.5f, -IslandMaker.SeabedDepth, IslandMaker.Smooth(Mathf.Clamp01((r - 1.9f) / 0.8f)));
        };
    }

    // Saltjaw Wreck: a ragged reef islet rising in rocky shelves, a sandy cove where the hull lies, rock heads under water.
    private static Func<float, float, float, float> Reef(Vector2 hull)
    {
        return (x, z, n) =>
        {
            float d = Mathf.Sqrt(x * x + z * z);
            float ang = Mathf.Atan2(x, z);
            float coast = 25f * (1f + 0.3f * Mathf.Sin(ang * 3f + 0.7f) * 0.5f + 0.22f * n);
            float r = d / coast;
            float ridge = 1f - Mathf.Abs(n);   // ridged: sharp crests
            float e;
            if (r < 0.85f) e = 1.3f + IslandMaker.Terrace(3.6f * ridge * ridge * (1f - r / 0.85f) + 1.2f * (1f - r), 1.1f);
            else if (r < 1f) e = Mathf.Lerp(1.3f, -0.8f, (r - 0.85f) / 0.15f);
            else if (r < 1.6f)   // rock heads under the water, fading in and out so there's no step
                e = Mathf.Lerp(-0.8f, -4f, (r - 1f) / 0.6f) + 1.6f * Mathf.Max(0f, ridge - 0.55f) * Mathf.Sin((r - 1f) / 0.6f * Mathf.PI);
            else e = Mathf.Lerp(-4f, -IslandMaker.SeabedDepth, IslandMaker.Smooth(Mathf.Clamp01((r - 1.6f) / 0.8f)));
            // The cove: low sand where the wreck washed up.
            float toHull = Vector2.Distance(new Vector2(x, z), hull);
            if (toHull < 13f) e = Mathf.Lerp(Mathf.Min(e, 1.1f + 0.1f * n), e, IslandMaker.Smooth(Mathf.Clamp01((toHull - 8f) / 5f)));
            return e;
        };
    }

    private static float ReefRock(float x, float z, float above) =>
        above > 1.6f ? 0.85f : above < -0.5f && above > -5f ? 0.5f : 0f;   // the shelves and the rock heads, not the beach

    // Pearl Shoals: three low sand islets on wide shallow shoals.
    private static float Shoals(float x, float z, float n)
    {
        float land = -99f, nearEdge = 999f;
        foreach ((Vector2 at, float radius, float top) in PearlIslets)
        {
            float d = Vector2.Distance(new Vector2(x, z), at);
            float r = d / (radius * (1f + 0.15f * n));
            nearEdge = Mathf.Min(nearEdge, d - radius);
            float e = r < 0.75f ? Mathf.Lerp(top, 1.3f, IslandMaker.Smooth(r / 0.75f)) + 0.2f * n
                    : r < 1f ? Mathf.Lerp(1.3f, -0.5f, (r - 0.75f) / 0.25f)
                    : -99f;
            land = Mathf.Max(land, e);
        }
        // The shoals: a broad sandy flat about 2 m deep (deep enough for the boat), dropping off further out.
        float shoal = -2f + 0.5f * n;
        float off = IslandMaker.Smooth(Mathf.Clamp01((nearEdge - 30f) / 25f));
        float near = Mathf.Lerp(-0.5f, shoal, IslandMaker.Smooth(Mathf.Clamp01(nearEdge / 8f)));   // beach toe → flat
        return Mathf.Max(land, Mathf.Lerp(near, -IslandMaker.SeabedDepth, off));
    }

    // Eel Hollow: a rocky ring (an atoll) round a 4–5 m deep lagoon, two gaps for the boat, the tiny islet in the middle.
    private static float Atoll(float x, float z, float n)
    {
        float d = Mathf.Sqrt(x * x + z * z);
        float ang = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
        // Lagoon floor inside, the open sea outside.
        float e = d < RingRadius ? Mathf.Lerp(-4.5f, -3f, IslandMaker.Smooth(Mathf.Clamp01((d - 14f) / 12f)))
                                 : Mathf.Lerp(-3f, -IslandMaker.SeabedDepth, IslandMaker.Smooth(Mathf.Clamp01((d - RingRadius - 6f) / 20f)));
        // The ring (its crest, then its underwater foot), broken at the gaps: 3 m deep there, enough for the boat.
        float t = Mathf.Abs(d - RingRadius) / (RingHalfWidth * (1f + 0.25f * n));
        float gap = 1f;
        foreach (float g in RingGaps) gap = Mathf.Min(gap, Mathf.Clamp01((Mathf.Abs(Mathf.DeltaAngle(ang, g)) - 8f) / 6f));
        if (t < 1.6f)
        {
            float ring = t < 1f ? Mathf.Lerp(2.6f, -0.5f, IslandMaker.Smooth(t)) + 0.7f * n * (1f - t)
                                : Mathf.Lerp(-0.5f, -3.5f, (t - 1f) / 0.6f);
            e = Mathf.Max(e, Mathf.Lerp(-3.5f, ring, gap));
        }
        // The loot islet in the middle.
        float r = d / HollowIsletRadius;
        if (r < 1f) e = Mathf.Max(e, r < 0.7f ? 1.5f + 0.15f * n : Mathf.Lerp(1.5f, -0.6f, (r - 0.7f) / 0.3f));
        return e;
    }

    private static float AtollRock(float x, float z, float above)
    {
        float d = Mathf.Sqrt(x * x + z * z);
        return Mathf.Abs(d - RingRadius) < RingHalfWidth + 2f && above > -2f ? 0.75f : 0f;   // the ring, not the middle islet
    }

    // ============ Helpers ============
    private static float HullYaw(Transform place, float fallback)
    {
        Transform hull = place.Find("Hull");
        return hull != null ? hull.eulerAngles.y : fallback;
    }

    private static Vector2 HullSpot(Transform place, Vector2 fallback)
    {
        Transform hull = place.Find("Hull");
        if (hull == null) return fallback;
        Vector3 d = hull.position - place.position;
        return new Vector2(d.x, d.z);
    }
}
