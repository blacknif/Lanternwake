// Lanternwake - PointsOfInterestSetup
// Lanternwake → World → Add Shallows Points Of Interest: the five places worth sailing to between Driftwood Harbour and
// Coral Steps, in placeholder shapes (sand discs, box wrecks, rock pillars, amber buoys), each with its own washed-up
// loot (a LootBeach) and a PointOfInterest (hidden on the chart until found). Eel Hollow also gets 3 guarding eels.
// Everything goes under one "Points Of Interest" object, so moving a place = moving its child. Delete that object to
// build them again.
using System.Collections.Generic;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PointsOfInterestSetup
{
    private const string MatFolder = "Assets/Art/World/Placeholders";
    private const string RootName = "Points Of Interest";

    private static Material sand, wood, rock, amber;
    private static float sea;

    [MenuItem("Lanternwake/World/Add Shallows Points Of Interest")]
    private static void Build()
    {
        if (GameObject.Find(RootName) != null)
        { EditorUtility.DisplayDialog("Points Of Interest", $"'{RootName}' is already in the scene. Delete it first to build them again.", "OK"); return; }
        Ocean ocean = Object.FindAnyObjectByType<Ocean>();
        sea = ocean != null ? ocean.SeaLevel : 0f;
        MakeMaterials();

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Add Points Of Interest");

        // 1 Gull Wreck: close to home, safe, a broken hull on a sandbar.
        GameObject gull = Place(root, "Gull Wreck", new Vector3(-120f, 0f, -60f), RadarTarget.Kind.Wreck, 25f, 80f);
        Islet(gull, Vector3.zero, 40f);
        Hull(gull, new Vector3(4f, 0f, 2f), 25f, 1f);
        Loot(gull, "Loot_GullWreck", 4, new Vector3(44f, 30f, 44f), false,
            ("Bottle", 4f), ("GlassFloat", 4f), ("Crate", 1f));

        // 2 Saltjaw Wreck: bigger, richer (a Compass now and then).
        GameObject salt = Place(root, "Saltjaw Wreck", new Vector3(150f, 0f, 150f), RadarTarget.Kind.Wreck, 30f, 80f);
        Islet(salt, Vector3.zero, 50f);
        Hull(salt, new Vector3(-5f, 0f, 3f), -35f, 1.5f);
        Loot(salt, "Loot_SaltjawWreck", 5, new Vector3(54f, 30f, 54f), false,
            ("Crate", 2f), ("Barrel", 2f), ("Bottle", 2f), ("Compass", 1f));

        // 3 Pearl Shoals: three small sand islets, clams.
        GameObject pearl = Place(root, "Pearl Shoals", new Vector3(-60f, 0f, 470f), RadarTarget.Kind.Island, 45f, 90f);
        Islet(pearl, new Vector3(0f, 0f, 0f), 18f);
        Islet(pearl, new Vector3(28f, 0f, 14f), 14f);
        Islet(pearl, new Vector3(-20f, 0f, 26f), 12f);
        Loot(pearl, "Loot_PearlShoals", 6, new Vector3(90f, 30f, 90f), false,
            ("PearlClam", 4f), ("GlassFloat", 3f), ("Bottle", 1f));

        // 4 Drift Line: amber buoys in a row, crates and barrels floating along it (harpoon them in).
        GameObject drift = Place(root, "Drift Line", new Vector3(260f, 0f, 260f), RadarTarget.Kind.Wreck, 80f, 110f);
        for (int i = 0; i < 6; i++) Buoy(drift, new Vector3(-75f + i * 30f, 0f, 0f));
        Loot(drift, "Loot_DriftLine", 6, new Vector3(160f, 20f, 30f), true,
            ("Crate", 2f), ("Barrel", 2f), ("GlassFloat", 3f));

        // 5 Eel Hollow: a ring of rocks round a tiny islet with rare loot, and 3 eels that stay even once relit.
        GameObject hollow = Place(root, "Eel Hollow", new Vector3(230f, 0f, 620f), RadarTarget.Kind.Island, 35f, 80f);
        Islet(hollow, Vector3.zero, 14f);
        for (int i = 0; i < 7; i++)
        {
            float a = i * 360f / 7f;
            Vector3 at = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 30f;
            Rock(hollow, at, 4f + (i % 3) * 1.5f, 8f + (i % 2) * 5f, a * 1.7f);
        }
        Loot(hollow, "Loot_EelHollow", 3, new Vector3(16f, 30f, 16f), false,
            ("Compass", 2f), ("PearlClam", 2f), ("Crate", 1f));
        Eels(hollow);

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[PointsOfInterest] 5 places added under 'Points Of Interest'. Move a child to move a place, then save.", root);
    }

    // ============ Pieces ============
    private static GameObject Place(GameObject root, string chartName, Vector3 at, RadarTarget.Kind kind, float radius, float find)
    {
        var go = new GameObject(chartName);
        go.transform.SetParent(root.transform, false);
        go.transform.position = new Vector3(at.x, sea, at.z);
        var target = go.AddComponent<RadarTarget>();
        SetField(target, "kind", (int)kind);
        SetField(target, "chartName", chartName);
        SetField(target, "radius", radius);
        var poi = go.AddComponent<PointOfInterest>();
        SetField(poi, "findDistance", find);
        return go;
    }

    // A flat sand disc: top 0.9 m above the sea (the loot's "beach"), reaching 12 m down. A mesh collider, so the top
    // is flat (a primitive cylinder only gets a capsule).
    private static void Islet(GameObject parent, Vector3 local, float diameter)
    {
        GameObject disc = Shape(parent, PrimitiveType.Cylinder, "Islet", sand,
            local + new Vector3(0f, (0.9f - 12f) * 0.5f, 0f), new Vector3(diameter, 12.9f * 0.5f, diameter), Vector3.zero);
        Object.DestroyImmediate(disc.GetComponent<Collider>());
        disc.AddComponent<MeshCollider>();
    }

    // A broken hull lying on its side, half sunk in the sand.
    private static void Hull(GameObject parent, Vector3 local, float yaw, float size)
    {
        var hull = new GameObject("Hull");
        hull.transform.SetParent(parent.transform, false);
        hull.transform.localPosition = local;
        hull.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Shape(hull, PrimitiveType.Cube, "Keel", wood, new Vector3(0f, 0.9f, 0f) * size, new Vector3(1.2f, 1.2f, 16f) * size, new Vector3(0f, 0f, 25f));
        Shape(hull, PrimitiveType.Cube, "Side", wood, new Vector3(-2f, 2f, -1f) * size, new Vector3(0.4f, 4f, 12f) * size, new Vector3(0f, 0f, -20f));
        Shape(hull, PrimitiveType.Cube, "Rib", wood, new Vector3(1.5f, 1.6f, 4f) * size, new Vector3(0.3f, 3.5f, 0.4f) * size, new Vector3(0f, 0f, 35f));
        Shape(hull, PrimitiveType.Cube, "Rib", wood, new Vector3(1.5f, 1.6f, -3f) * size, new Vector3(0.3f, 3.2f, 0.4f) * size, new Vector3(0f, 0f, 40f));
        Shape(hull, PrimitiveType.Cube, "Mast", wood, new Vector3(3f, 1.4f, 0f) * size, new Vector3(0.35f, 0.35f, 9f) * size, new Vector3(10f, 60f, 0f));
    }

    private static void Buoy(GameObject parent, Vector3 local)
    {
        Shape(parent, PrimitiveType.Cylinder, "Buoy", amber, local + new Vector3(0f, 0.2f, 0f), new Vector3(0.9f, 1.2f, 0.9f), Vector3.zero);
    }

    private static void Rock(GameObject parent, Vector3 local, float width, float height, float yaw)
    {
        Shape(parent, PrimitiveType.Cube, "Rock", rock, local + new Vector3(0f, height * 0.5f - 6f, 0f),
            new Vector3(width, height + 6f, width * 0.8f), new Vector3(4f, yaw, 6f));
    }

    private static GameObject Shape(GameObject parent, PrimitiveType type, string name, Material mat, Vector3 local, Vector3 scale, Vector3 euler)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.isStatic = true;
        return go;
    }

    // Its washed-up loot. The name is its save id: unique per place.
    private static void Loot(GameObject parent, string id, int count, Vector3 size, bool floating, params (string item, float weight)[] loot)
    {
        var go = new GameObject(id);
        go.transform.SetParent(parent.transform, false);
        var beach = go.AddComponent<LootBeach>();
        var so = new SerializedObject(beach);
        SerializedProperty list = so.FindProperty("loot");
        list.arraySize = 0;
        foreach ((string item, float weight) in loot)
        {
            var data = AssetDatabase.LoadAssetAtPath<ItemData>($"Assets/Resources/Items/{item}.asset");
            if (data == null) { Debug.LogWarning($"[PointsOfInterest] Item '{item}' not found (left out of {id})."); continue; }
            list.arraySize++;
            SerializedProperty e = list.GetArrayElementAtIndex(list.arraySize - 1);
            e.FindPropertyRelative("item").objectReferenceValue = data;
            e.FindPropertyRelative("weight").floatValue = weight;
        }
        so.FindProperty("count").intValue = count;
        so.FindProperty("size").vector3Value = size;
        so.FindProperty("spacing").floatValue = floating ? 8f : 3f;
        so.FindProperty("floating").boolValue = floating;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Eels(GameObject parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/Prefabs/Creatures/Eel.prefab");
        if (prefab == null) { Debug.LogWarning("[PointsOfInterest] Assets/Prefabs/Creatures/Eel.prefab not found: Eel Hollow has no eels."); return; }
        var go = new GameObject("EelSpawner_Hollow");   // its save id
        go.transform.SetParent(parent.transform, false);
        var spawner = go.AddComponent<CreatureSpawner>();
        SetField(spawner, "prefab", prefab);
        SetField(spawner, "ground", (int)CreatureSpawner.Ground.Water);
        SetField(spawner, "count", 3);
        SetField(spawner, "relitShare", 1f);   // they guard the place: relighting doesn't send them away
        SetField(spawner, "size", new Vector3(70f, 20f, 70f));
    }

    // ============ Materials (made once, plain URP Lit colours) ============
    private static void MakeMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MatFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art/World")) AssetDatabase.CreateFolder("Assets/Art", "World");
            AssetDatabase.CreateFolder("Assets/Art/World", "Placeholders");
        }
        sand = Mat("POI_Sand", new Color(0.91f, 0.85f, 0.66f));
        wood = Mat("POI_WreckWood", new Color(0.35f, 0.26f, 0.19f));
        rock = Mat("POI_Rock", new Color(0.42f, 0.44f, 0.46f));
        amber = Mat("POI_BuoyAmber", new Color(0.96f, 0.65f, 0.14f));
    }

    private static Material Mat(string name, Color colour)
    {
        string path = $"{MatFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Smoothness", 0.15f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static void SetField(Object target, string field, object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning($"[PointsOfInterest] {target.GetType().Name} has no field '{field}'."); return; }
        if (value is int i && p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = i;
        else if (value is int n) p.intValue = n;
        else if (value is float f) p.floatValue = f;
        else if (value is string s) p.stringValue = s;
        else if (value is Vector3 v) p.vector3Value = v;
        else if (value is Object o) p.objectReferenceValue = o;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
