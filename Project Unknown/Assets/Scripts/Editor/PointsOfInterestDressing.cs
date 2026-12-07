// Lanternwake - PointsOfInterestDressing
// Lanternwake → World → Dress Points Of Interest: puts Jovan's props (Assets/Prefabs/Props, Structures) on the five
// Shallows places made by Add Shallows Points Of Interest: rocks round the sand, palms, bushes, grass, a cabin on Pearl
// Shoals, tall rock sea stacks for Eel Hollow. Each prop is measured and sized here, so any model's scale works. All of
// it goes under a "Dressing" child of each place; running it again rebuilds the same layout (fixed seeds). Rocks and
// buildings get mesh colliders if they have none (the boat bumps them, loot rests on them); plants stay walk-through.
// Works on the sand discs and on the terrain islets (Make Points Of Interest Islets runs this itself): rocks go where
// the ground meets the sea, plants only on dry land.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PointsOfInterestDressing
{
    private const string Props = "Assets/Prefabs/Props/", Structures = "Assets/Prefabs/Structures/";
    private static float sea;
    private static System.Random rng;
    private static readonly List<(Vector3 at, float radius)> taken = new List<(Vector3, float)>();

    [MenuItem("Lanternwake/World/Dress Points Of Interest")]
    internal static void Dress()
    {
        GameObject root = GameObject.Find("Points Of Interest");
        if (root == null) { EditorUtility.DisplayDialog("Dress", "Run Lanternwake → World → Add Shallows Points Of Interest first.", "OK"); return; }
        Ocean ocean = Object.FindAnyObjectByType<Ocean>();
        sea = ocean != null ? ocean.SeaLevel : 0f;
        Physics.SyncTransforms();
        var done = new List<string>();

        Transform gull = root.transform.Find("Gull Wreck");
        if (gull != null)
        {
            Transform d = Begin(gull, 1);
            Avoid(gull, "Hull", 9f);
            EdgeRocks(d, gull.position, 20f, 9, 2.5f, 4.5f);
            Plants(d, gull.position, 15f, "Trees/PalmTree_Tree", 2, 7f, 9f, 3f);
            Plants(d, gull.position, 16f, "Trees/Bush_Tree", 3, 1.2f, 1.8f, 1.5f);
            Grass(d, gull.position, 17f, 8);
            done.Add("Gull Wreck");
        }

        Transform salt = root.transform.Find("Saltjaw Wreck");
        if (salt != null)
        {
            Transform d = Begin(salt, 2);
            Avoid(salt, "Hull", 12f);
            EdgeRocks(d, salt.position, 25f, 11, 4f, 7f);
            Plants(d, salt.position, 21f, "Desert/Desert Bush ", 5, 1f, 1.6f, 1.5f, 5);
            Plants(d, salt.position, 20f, "Desert/Desert Cactus", 1, 2.5f, 3f, 2f);
            Grass(d, salt.position, 21f, 6);
            done.Add("Saltjaw Wreck");
        }

        Transform pearl = root.transform.Find("Pearl Shoals");
        if (pearl != null)
        {
            Transform d = Begin(pearl, 3);
            bool terrain = pearl.Find("Islet Terrain") != null;
            Transform main = terrain ? null : GrowMainIslet(pearl, 26f);
            Vector3 c = main != null ? new Vector3(main.position.x, pearl.position.y, main.position.z) : pearl.position;
            // The old pearl diver's hut, door shut (doors come in the polish week).
            Vector3 hutAt = c + new Vector3(-5f, 0f, -4f);
            GameObject hut = Put(d, Structures + "A-Frame Cabin", hutAt, 200f, 6f, false, 0f, Ground(hutAt));
            if (hut != null) { Solid(hut); taken.Add((hutAt, 6f)); }
            EdgeRocks(d, c, 13f, 7, 2f, 3.5f);
            Plants(d, c, 10f, "Trees/PalmTree_Tree", 1, 7f, 8f, 3f);
            Grass(d, c, 11f, 5);
            var smaller = new List<(Vector3 centre, float radius)>();
            if (terrain)
                for (int i = 1; i < PointsOfInterestIslets.PearlIslets.Length; i++)
                {
                    (Vector2 at, float radius, float _) = PointsOfInterestIslets.PearlIslets[i];
                    smaller.Add((pearl.position + new Vector3(at.x, 0f, at.y), radius));
                }
            else
                foreach (Transform islet in Islets(pearl))
                    if (islet != main) smaller.Add((new Vector3(islet.position.x, pearl.position.y, islet.position.z), islet.localScale.x * 0.5f));
            foreach ((Vector3 ic, float r) in smaller)
            {
                EdgeRocks(d, ic, r, 4, 1.5f, 2.5f);
                Plants(d, ic, r - 3f, "Trees/Bush_Tree", 1, 1.2f, 1.6f, 1.5f);
                Plants(d, ic, r - 3f, "Trees/PalmTree_Tree", 1, 6f, 7.5f, 2.5f);
            }
            done.Add("Pearl Shoals");
        }

        Transform drift = root.transform.Find("Drift Line");
        if (drift != null)
        {
            Transform d = Begin(drift, 4);
            foreach (float x in new[] { -92f, 92f })
            {
                Vector3 at = drift.position + drift.right * x;
                Put(d, RandomRock(), at, (float)rng.NextDouble() * 360f, 6f, true, 0.45f, sea);
            }
            done.Add("Drift Line");
        }

        Transform hollow = root.transform.Find("Eel Hollow");
        if (hollow != null)
        {
            Transform d = Begin(hollow, 5);
            // Swap the grey box pillars for tall rocks (sea stacks), on the same ring.
            int removed = 0;
            for (int i = hollow.childCount - 1; i >= 0; i--)
                if (hollow.GetChild(i).name == "Rock") { Undo.DestroyObjectImmediate(hollow.GetChild(i).gameObject); removed++; }
            for (int i = 0; i < 7; i++)
            {
                float a = i * 360f / 7f;
                Vector3 at = hollow.position + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 30f;
                float width = 5f + (i % 3) * 1.5f, height = 9f + (i % 2) * 6f;
                Stack(d, at, width, height, a * 1.7f);
            }
            EdgeRocks(d, hollow.position, 7f, 4, 1.5f, 2.5f);
            Grass(d, hollow.position, 5f, 4);
            done.Add("Eel Hollow" + (removed > 0 ? " (box pillars swapped)" : ""));
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[Dress] Dressed: " + string.Join(", ", done) + ". Press Ctrl+S. Move or delete any prop under a place's 'Dressing'; " +
                  "running this again rebuilds them all.", root);
    }

    // ============ Layout ============
    // A fresh "Dressing" child (the old one goes), and a fixed seed per place so the layout comes out the same.
    private static Transform Begin(Transform place, int seed)
    {
        Transform old = place.Find("Dressing");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var go = new GameObject("Dressing");
        Undo.RegisterCreatedObjectUndo(go, "Dress Points Of Interest");
        go.transform.SetParent(place, false);
        rng = new System.Random(seed * 1009);
        taken.Clear();
        return go.transform;
    }

    private static void Avoid(Transform place, string child, float radius)
    {
        Transform t = place.Find(child);
        if (t != null) taken.Add((t.position, radius));
    }

    // Rocks round the edge of the land, partly in the water: where the ground meets the sea going out from the middle
    // (about radius away on a sand disc).
    private static void EdgeRocks(Transform parent, Vector3 centre, float radius, int count, float minWidth, float maxWidth)
    {
        float start = (float)rng.NextDouble() * 360f;
        for (int i = 0; i < count; i++)
        {
            float a = start + i * 360f / count + Range(-12f, 12f);
            Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            Vector3 at = centre + dir * (Shore(centre, dir, radius) + Range(-1f, 1.5f));
            Put(parent, RandomRock(), at, Range(0f, 360f), Range(minWidth, maxWidth), true, 0.35f, sea);
        }
    }

    // Plants on the sand, inside radius, not on top of each other or the hull/hut. name ending in a space = numbered
    // variants 1..variants ("Desert Bush 1".."Desert Bush 5").
    private static void Plants(Transform parent, Vector3 centre, float radius, string name, int count, float minHeight, float maxHeight,
                               float room, int variants = 0)
    {
        for (int i = 0; i < count; i++)
        {
            if (!FreeSpot(centre, radius, room, out Vector3 at)) continue;
            string path = Props + name + (variants > 0 ? rng.Next(1, variants + 1).ToString() : "");
            Put(parent, path, at, Range(0f, 360f), Range(minHeight, maxHeight), false, 0.1f, Ground(at));
        }
    }

    private static void Grass(Transform parent, Vector3 centre, float radius, int count)
    {
        string[] kinds = { "Batch 1", "Batch 2", "Batch 3", "Batch 4", "Tall Batch 1" };
        for (int i = 0; i < count; i++)
        {
            if (!FreeSpot(centre, radius, 1.5f, out Vector3 at)) continue;
            PutWide(parent, Props + "Green Grass/" + kinds[rng.Next(kinds.Length)], at, Range(0f, 360f), Range(2f, 3.5f), Ground(at));
        }
    }

    // A rock stretched up into a sea stack, standing in the water.
    private static void Stack(Transform parent, Vector3 at, float width, float height, float yaw)
    {
        GameObject go = Spawn(parent, RandomRock(), at, yaw);
        if (go == null) return;
        Bounds b = Measure(go);
        float s = width / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
        float stretch = height / Mathf.Max(0.01f, b.size.y * s);
        go.transform.localScale = new Vector3(s, s * stretch, s);
        float bottomOffset = (b.min.y - go.transform.position.y) * s * stretch;
        go.transform.position = new Vector3(at.x, sea - 6f - bottomOffset, at.z);   // its foot 6 m under the sea
        Solid(go);
    }

    // How far from centre, going along dir, the land meets the sea (the first spot under the waterline), or radius if
    // there's no ground there to measure.
    private static float Shore(Vector3 centre, Vector3 dir, float radius)
    {
        for (float r = 0.5f; r < radius * 3f; r += 0.5f)
        {
            float g = Ground(centre + dir * r, out bool found);
            if (!found) return radius;
            if (g < sea + 0.1f) return r;
        }
        return radius;
    }

    private static bool FreeSpot(Vector3 centre, float radius, float room, out Vector3 at)
    {
        for (int tries = 0; tries < 30; tries++)
        {
            float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt((float)rng.NextDouble()) * Mathf.Max(0.5f, radius);
            Vector3 p = centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            if (Ground(p) < sea + 0.8f) continue;   // plants only on dry land, above the beach
            bool clear = true;
            foreach ((Vector3 t, float tr) in taken)
                if (new Vector2(p.x - t.x, p.z - t.z).sqrMagnitude < (tr + room) * (tr + room)) { clear = false; break; }
            if (!clear) continue;
            taken.Add((p, room));
            at = p;
            return true;
        }
        at = default;
        return false;
    }

    // ============ Placing one prop ============
    // Sized so its height is `size` (or its width, for rocks: wide = true), its foot `sink` of its height below `groundY`.
    private static GameObject Put(Transform parent, string path, Vector3 at, float yaw, float size, bool wide, float sink, float groundY)
    {
        GameObject go = Spawn(parent, path, at, 0f);
        if (go == null) return null;
        Bounds b = Measure(go);
        float measured = wide ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
        float s = size / Mathf.Max(0.01f, measured);
        go.transform.localScale = Vector3.one * s;
        float bottomOffset = (b.min.y - go.transform.position.y) * s;
        float height = b.size.y * s;
        go.transform.SetPositionAndRotation(new Vector3(at.x, groundY - bottomOffset - height * sink, at.z), Quaternion.Euler(0f, yaw, 0f));
        if (wide) Solid(go);
        return go;
    }

    // Grass patches: sized by their spread, sitting on the sand.
    private static void PutWide(Transform parent, string path, Vector3 at, float yaw, float width, float groundY)
    {
        GameObject go = Spawn(parent, path, at, 0f);
        if (go == null) return;
        Bounds b = Measure(go);
        float s = width / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
        go.transform.localScale = Vector3.one * s;
        float bottomOffset = (b.min.y - go.transform.position.y) * s;
        go.transform.SetPositionAndRotation(new Vector3(at.x, groundY - bottomOffset - 0.05f, at.z), Quaternion.Euler(0f, yaw, 0f));
    }

    private static GameObject Spawn(Transform parent, string path, Vector3 at, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
        if (prefab == null) { Debug.LogWarning($"[Dress] Prop not found: {path}.prefab (skipped)."); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        go.transform.localScale = Vector3.one;
        return go;
    }

    private static Bounds Measure(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // Rocks and buildings: a mesh collider on each part, if the prefab came without any.
    private static void Solid(GameObject go)
    {
        if (go.GetComponentInChildren<Collider>() != null) return;
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
            if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
    }

    // The ground's top under a spot (a terrain islet or a sand disc), or 0.9 m above the sea if nothing's there.
    private static float Ground(Vector3 at) => Ground(at, out _);

    private static float Ground(Vector3 at, out bool found)
    {
        float best = float.NegativeInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(at.x, sea + 50f, at.z), Vector3.down, 90f, ~0, QueryTriggerInteraction.Ignore))
            if ((hit.collider is TerrainCollider || hit.collider.name == "Islet") && hit.point.y > best) best = hit.point.y;
        found = !float.IsNegativeInfinity(best);
        return found ? best : sea + 0.9f;
    }

    private static List<Transform> Islets(Transform place)
    {
        var list = new List<Transform>();
        foreach (Transform t in place) if (t.name == "Islet") list.Add(t);
        return list;
    }

    // Pearl Shoals' first (middle) islet grows so the hut fits with room for loot.
    private static Transform GrowMainIslet(Transform place, float diameter)
    {
        List<Transform> islets = Islets(place);
        if (islets.Count == 0) return null;
        Transform main = islets[0];
        Undo.RecordObject(main, "Dress Points Of Interest");
        main.localScale = new Vector3(diameter, main.localScale.y, diameter);
        Physics.SyncTransforms();
        return main;
    }

    private static string RandomRock() => Props + "Rocks/Rock " + rng.Next(1, 18);
    private static float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
}
