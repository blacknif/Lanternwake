// Lanternwake - IslandDecorator
// Scatters palms and bushes (as terrain trees) and rocks, shore rocks and driftwood (as scene objects) over an island,
// sparse, keeping the dock, the shop, the spawn points and the path between dock and shop clear. Called from the
// Island Maker window. Everything lands in the scene / terrain data, so every player sees the same island.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class IslandDecorator
{
    private const string ModelFolder = "Assets/Art/World/Props";
    private const string PrefabFolder = "Assets/Prefabs/Props";
    private const string TreeFolder = "Assets/Prefabs/Props/Trees";
    private const string PalmTreePath = TreeFolder + "/PalmTree_Tree.prefab";
    private const string BushTreePath = TreeFolder + "/Bush_Tree.prefab";
    private const string OldBushPath = ModelFolder + "/Bush.fbx";   // bushes were the bare model before 29 Nov
    private const string ContainerName = "Decoration";
    private const float ClearRadius = 12f;     // around the dock, the shop and each spawn point
    private const float PathHalfWidth = 3f;    // the walk from the dock to the shop

    private class Rule
    {
        public string name;
        public bool tree;            // terrain tree (palm, bush) or scene object (rocks, driftwood)
        public int count;
        public float minAbove, maxAbove;   // metres above sea level
        public float maxSlope;
        public float flatChance = 1f;      // chance to keep a spot flatter than 10° (rocks prefer slopes)
        public float spacing;              // metres kept free around it
        public float scaleMin, scaleMax;
        public float tiltToGround;         // 0 = stands upright, 1 = lies along the ground
        public float sink;                 // metres pushed into the ground, so it doesn't sit on top like a sticker
        public bool solid = true;          // false: players walk through it
    }

    // Sizes measured in Blender 28 Nov: palm 6 m tall, bush 2 × 1.2 m, rock 2.2 × 1.5 m, shore rocks 2 × 1.1 m,
    // driftwood 3 m long. All have their pivot at the bottom middle.
    private static Rule[] Rules() => new[]
    {
        new Rule { name = "PalmTree", tree = true, count = 25, minAbove = 2.2f, maxAbove = 99f, maxSlope = 18f,
                   spacing = 7f, scaleMin = 0.85f, scaleMax = 1.25f },
        new Rule { name = "Bush", tree = true, count = 30, minAbove = 1.8f, maxAbove = 99f, maxSlope = 25f,
                   spacing = 3.5f, scaleMin = 0.7f, scaleMax = 1.2f, solid = false },
        new Rule { name = "Rock", count = 15, minAbove = 1.6f, maxAbove = 99f, maxSlope = 40f, flatChance = 0.3f,
                   spacing = 5f, scaleMin = 0.6f, scaleMax = 1.4f, tiltToGround = 0.6f, sink = 0.2f },
        new Rule { name = "ShoreRocks", count = 10, minAbove = -0.7f, maxAbove = 0.3f, maxSlope = 35f,
                   spacing = 5f, scaleMin = 0.8f, scaleMax = 1.5f, tiltToGround = 0.5f, sink = 0.15f },
        new Rule { name = "Driftwood", count = 8, minAbove = 0.3f, maxAbove = 1.3f, maxSlope = 12f,
                   spacing = 6f, scaleMin = 0.8f, scaleMax = 1.1f, tiltToGround = 1f, sink = 0.1f, solid = false },
    };

    private struct Spot { public Vector2 xz; public float radius; }

    // ==================================================================== decorate / clear

    public static void Decorate(Terrain terrain, int seed, float density)
    {
        TerrainData data = terrain.terrainData;
        var prefabs = new Dictionary<string, GameObject>();
        foreach (Rule rule in Rules())
        {
            GameObject prefab = rule.name == "PalmTree" ? PalmTreePrefab()
                              : rule.name == "Bush" ? BushTreePrefab()
                              : AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{rule.name}.prefab");
            if (prefab == null) { EditorUtility.DisplayDialog("Island Maker", $"Can't find the {rule.name} prop.", "OK"); return; }
            prefabs[rule.name] = prefab;
        }

        Clear(terrain, false);   // a fresh layout each time (same seed = same layout)
        Undo.RegisterCompleteObjectUndo(data, "Decorate island");

        var container = new GameObject(ContainerName);
        Undo.RegisterCreatedObjectUndo(container, "Decorate island");
        container.transform.SetParent(terrain.transform, false);

        float sea = SeaLevel();
        List<Bounds> clearAreas = ClearAreas(out Vector2 pathA, out Vector2 pathB, out bool hasPath);
        var taken = new List<Spot>();
        var trees = new List<TreeInstance>(data.treeInstances);
        var rng = new System.Random(seed * 7919 + StableHash(terrain.name));   // the two islands differ on the same seed
        Physics.SyncTransforms();
        string report = "";

        foreach (Rule rule in Rules())
        {
            int want = Mathf.Max(0, Mathf.RoundToInt(rule.count * density)), placed = 0;
            int protoIndex = rule.tree ? TreePrototypeIndex(data, prefabs[rule.name]) : -1;
            float radius = rule.spacing * 0.5f;

            for (int attempt = 0; attempt < want * 80 && placed < want; attempt++)
            {
                float u = Mathf.Lerp(0.05f, 0.95f, (float)rng.NextDouble());
                float v = Mathf.Lerp(0.05f, 0.95f, (float)rng.NextDouble());
                float yaw = (float)rng.NextDouble() * 360f;
                float scale = Mathf.Lerp(rule.scaleMin, rule.scaleMax, (float)rng.NextDouble());
                float keepFlat = (float)rng.NextDouble();

                float ground = terrain.transform.position.y + data.GetInterpolatedHeight(u, v);
                float above = ground - sea;
                float slope = data.GetSteepness(u, v);
                if (above < rule.minAbove || above > rule.maxAbove || slope > rule.maxSlope) continue;
                if (slope < 10f && keepFlat > rule.flatChance) continue;

                var world = new Vector3(terrain.transform.position.x + u * data.size.x, ground,
                                        terrain.transform.position.z + v * data.size.z);
                var xz = new Vector2(world.x, world.z);
                if (InClearArea(xz, clearAreas) || (hasPath && DistanceToSegment(xz, pathA, pathB) < PathHalfWidth + radius)) continue;
                if (Crowded(xz, radius, taken)) continue;
                if (HitsSomething(world, radius, container.transform)) continue;   // loot, buildings, things placed by hand

                taken.Add(new Spot { xz = xz, radius = radius });
                placed++;
                if (rule.tree)
                {
                    trees.Add(new TreeInstance
                    {
                        position = new Vector3(u, data.GetInterpolatedHeight(u, v) / data.size.y, v),
                        widthScale = scale, heightScale = scale,
                        rotation = yaw * Mathf.Deg2Rad,
                        color = Color.white, lightmapColor = Color.white,
                        prototypeIndex = protoIndex,
                    });
                }
                else PlaceObject(prefabs[rule.name], rule, container.transform, world, data.GetInterpolatedNormal(u, v), yaw, scale);
            }
            report += $"{rule.name} {placed}/{want}  ";
        }

        data.SetTreeInstances(trees.ToArray(), true);
        terrain.drawTreesAndFoliage = true;   // tree colliders are on by default: palm trunks block you, bushes have none
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        Debug.Log($"[IslandMaker] Decorated '{terrain.name}' (seed {seed}, density {density:0.##}): {report}— save the scene.", terrain);
    }

    /// <summary>Removes our palms and bushes (and their tree types) from the terrain and deletes its Decoration object.</summary>
    public static void Clear(Terrain terrain, bool log = true)
    {
        TerrainData data = terrain.terrainData;
        Undo.RegisterCompleteObjectUndo(data, "Clear island decoration");
        // Keep everyone else's trees, renumbered to the tree types that are left (an unused old type would still warn).
        TreePrototype[] protos = data.treePrototypes;
        var keptProtos = new List<TreePrototype>();
        var newIndex = new int[protos.Length];
        for (int i = 0; i < protos.Length; i++)
        {
            bool ours = protos[i].prefab != null && IsOurs(protos[i].prefab);
            newIndex[i] = ours ? -1 : keptProtos.Count;
            if (!ours) keptProtos.Add(protos[i]);
        }
        var kept = new List<TreeInstance>();
        foreach (TreeInstance t in data.treeInstances)
        {
            if (t.prototypeIndex < 0 || t.prototypeIndex >= newIndex.Length || newIndex[t.prototypeIndex] < 0) continue;
            TreeInstance moved = t;
            moved.prototypeIndex = newIndex[t.prototypeIndex];
            kept.Add(moved);
        }
        data.SetTreeInstances(new TreeInstance[0], false);
        data.treePrototypes = keptProtos.ToArray();
        data.RefreshPrototypes();
        data.SetTreeInstances(kept.ToArray(), false);
        EditorUtility.SetDirty(data);

        Transform old = terrain.transform.Find(ContainerName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        if (log) Debug.Log($"[IslandMaker] Cleared the decoration on '{terrain.name}'.", terrain);
    }

    // ==================================================================== placing

    private static void PlaceObject(GameObject prefab, Rule rule, Transform parent, Vector3 world, Vector3 normal, float yaw, float scale)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(go, "Decorate island");
        go.transform.SetParent(parent, true);
        Quaternion lean = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), rule.tiltToGround);
        go.transform.SetPositionAndRotation(world - normal * rule.sink * scale, lean * Quaternion.Euler(0f, yaw, 0f));
        go.transform.localScale = Vector3.one * scale;
        if (!rule.solid)
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) c.enabled = false;   // nobody snags on driftwood
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
    }

    private static int TreePrototypeIndex(TerrainData data, GameObject prefab)
    {
        var protos = new List<TreePrototype>(data.treePrototypes);
        for (int i = 0; i < protos.Count; i++) if (protos[i].prefab == prefab) return i;
        protos.Add(new TreePrototype { prefab = prefab, bendFactor = 0f });
        data.treePrototypes = protos.ToArray();
        data.RefreshPrototypes();
        return protos.Count - 1;
    }

    private static bool IsOurs(GameObject prefab)
    {
        string path = AssetDatabase.GetAssetPath(prefab);
        return path == PalmTreePath || path == BushTreePath || path == OldBushPath;
    }

    // Terrain trees without an LOD Group must use Unity's old Nature shaders (else a warning every load). With a
    // one-level LOD Group they draw with our own URP materials, no warning; they just vanish when tiny on screen.
    private static void AddLodGroup(GameObject root)
    {
        LODGroup group = root.GetComponent<LODGroup>();
        if (group == null) group = root.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(0.01f, root.GetComponentsInChildren<Renderer>()) });
        group.RecalculateBounds();
    }

    // An existing tree prefab made before LOD Groups were added gets one now.
    private static GameObject WithLodGroup(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null || prefab.GetComponent<LODGroup>() != null) return prefab;
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        AddLodGroup(contents);
        PrefabUtility.SaveAsPrefabAsset(contents, path);
        PrefabUtility.UnloadPrefabContents(contents);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    // The bush as a terrain tree: the model plus an LOD Group, no collider (you walk through bushes).
    private static GameObject BushTreePrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(BushTreePath) != null) return WithLodGroup(BushTreePath);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(OldBushPath);
        if (model == null) return null;
        if (!AssetDatabase.IsValidFolder(TreeFolder)) AssetDatabase.CreateFolder(PrefabFolder, "Trees");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        AddLodGroup(go);
        PrefabUtility.SaveAsPrefabAsset(go, BushTreePath);
        Object.DestroyImmediate(go);
        return AssetDatabase.LoadAssetAtPath<GameObject>(BushTreePath);
    }

    // The palm as a terrain tree needs its collider on the root: one upright capsule round the bottom of the trunk
    // (the fronds stay walk-under). Made once from the model, in Assets/Prefabs/Props/Trees.
    private static GameObject PalmTreePrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PalmTreePath) != null) return WithLodGroup(PalmTreePath);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/PalmTree.fbx");
        if (model == null) return null;
        if (!AssetDatabase.IsValidFolder(TreeFolder)) AssetDatabase.CreateFolder(PrefabFolder, "Trees");

        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Vector3 sum = Vector3.zero;
        int n = 0;
        float top = 0f;
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Matrix4x4 toRoot = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            foreach (Vector3 vert in mf.sharedMesh.vertices)
            {
                Vector3 p = toRoot.MultiplyPoint3x4(vert);
                top = Mathf.Max(top, p.y);
                if (p.y < 1.5f) { sum += p; n++; }
            }
        }
        Vector3 trunk = n > 0 ? sum / n : Vector3.zero;
        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.direction = 1;
        capsule.radius = 0.35f;
        capsule.height = 3.5f;
        capsule.center = new Vector3(trunk.x, 1.75f, trunk.z);
        AddLodGroup(go);
        PrefabUtility.SaveAsPrefabAsset(go, PalmTreePath);
        Object.DestroyImmediate(go);
        Debug.Log($"[IslandMaker] Made {PalmTreePath}: palm {top:F1} m tall, trunk collider at ({trunk.x:F2}, {trunk.z:F2}).");
        return AssetDatabase.LoadAssetAtPath<GameObject>(PalmTreePath);
    }

    // ==================================================================== keeping places clear

    // The dock, the shop and the boat (their whole footprint) plus each player spawn point, each grown by ClearRadius.
    private static List<Bounds> ClearAreas(out Vector2 dock, out Vector2 shop, out bool hasPath)
    {
        var areas = new List<Bounds>();
        dock = shop = Vector2.zero;
        bool hasDock = false, hasShop = false;
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            bool isBoat = root.GetComponentInChildren<BoatDeck>() != null;
            if (root.name != "Dock" && root.name != "Shop" && !isBoat) continue;
            if (!Footprint(root, out Bounds b)) continue;
            b.Expand(new Vector3(ClearRadius * 2f, 0f, ClearRadius * 2f));
            areas.Add(b);
            if (root.name == "Dock") { dock = new Vector2(b.center.x, b.center.z); hasDock = true; }
            if (root.name == "Shop") { shop = new Vector2(b.center.x, b.center.z); hasShop = true; }
        }
        ScenePlayerSpawner spawner = Object.FindAnyObjectByType<ScenePlayerSpawner>();
        if (spawner != null)
        {
            SerializedProperty points = new SerializedObject(spawner).FindProperty("spawnPoints");
            for (int i = 0; points != null && i < points.arraySize; i++)
                if (points.GetArrayElementAtIndex(i).objectReferenceValue is Transform t)
                    areas.Add(new Bounds(t.position, new Vector3(ClearRadius * 2f, 1f, ClearRadius * 2f)));
        }
        hasPath = hasDock && hasShop;
        return areas;
    }

    private static bool Footprint(GameObject root, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return any;
    }

    private static bool InClearArea(Vector2 xz, List<Bounds> areas)
    {
        foreach (Bounds b in areas)
            if (xz.x > b.min.x && xz.x < b.max.x && xz.y > b.min.z && xz.y < b.max.z) return true;
        return false;
    }

    private static bool Crowded(Vector2 xz, float radius, List<Spot> taken)
    {
        foreach (Spot s in taken) if ((s.xz - xz).sqrMagnitude < (s.radius + radius) * (s.radius + radius)) return true;
        return false;
    }

    // Anything solid already there, other than the ground itself and what we just placed. Triggers are skipped:
    // the weather-area boxes cover whole islands.
    private static bool HitsSomething(Vector3 world, float radius, Transform ours)
    {
        foreach (Collider c in Physics.OverlapSphere(world + Vector3.up * 1f, radius * 0.6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c is TerrainCollider || c.transform.IsChildOf(ours)) continue;
            return true;
        }
        return false;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 0.001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    // ==================================================================== helpers

    private static float SeaLevel()
    {
        Ocean ocean = Object.FindAnyObjectByType<Ocean>();
        return ocean != null ? ocean.SeaLevel : 0f;
    }

    private static int StableHash(string s)
    {
        unchecked
        {
            int h = 17;
            foreach (char c in s) h = h * 31 + c;
            return h;
        }
    }
}
