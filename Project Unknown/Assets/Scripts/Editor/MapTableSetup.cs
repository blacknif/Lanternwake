// Lanternwake - MapTableSetup
// Lanternwake → Boat → Add Map Table: a placeholder chart table (week 6) on the port side of the wheelhouse, opposite
// the radar, beside the helmsman: a wooden table with a raised rim, the map paper lying on it (top edge to the bow), and
// a small hanging lamp above it so the map can be read at night. Also puts the CrewMap (the crew's explored map) on the
// "CrewChart" scene object, centred on Driftwood Harbour. Until the MapTable prop arrives. Running it again rebuilds
// the table (the old "MapTable" is removed first) and keeps the CrewMap settings.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MapTableSetup
{
    private const string Folder = "Assets/Art/Boat/MapTable";

    // Measured 21 Nov (Wheelhouse_Colliders.fbx in Blender + the scene): the wheelhouse is open to the stern, its port
    // wall's inner face is 0.95 m from the middle, its bow wall 0.43 m in front of the helm post, the roof 2.0 m above
    // the deck. The helmsman stands in the middle, the radar is 0.6 m to the right of the wheel.
    private static readonly Vector3 FromHelm = new Vector3(-0.67f, 0f, -0.22f);   // boat space, from the helm post
    private static readonly Vector3 TableSize = new Vector3(0.52f, 0.82f, 0.65f);  // width, top height (placeholder), length (bow-stern)
    private const float PaperSize = 0.42f, LampHeight = 1.6f, RoofHeight = 1.99f, ModelPaperHeight = 0.866f;
    private const string TableModel = "Assets/Art/Boat/MapTable/MapTable.fbx";

    [MenuItem("Lanternwake/Boat/Add Map Table")]
    private static void Add()
    {
        BoatHelm helm = Object.FindAnyObjectByType<BoatHelm>(FindObjectsInactive.Include);
        BoatDeck deck = helm != null ? helm.GetComponentInParent<BoatDeck>() : null;
        if (helm == null || deck == null)
        {
            EditorUtility.DisplayDialog("Add Map Table", "No BoatHelm on a boat in the open scene. Open the Game scene first.", "OK");
            return;
        }
        Material chart = ChartMaterial();
        if (chart == null) return;
        Transform boat = deck.transform;

        Transform old = boat.Find("MapTable");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        Material wood = Mat("MapTable_Wood_Mat", new Color32(0x7A, 0x55, 0x36, 0xFF), 0.15f);
        Material brass = ShopOffer.ShopMaterial("Radar_Brass_Mat", new Color32(0xB0, 0x8D, 0x4A, 0xFF));
        Material paperMat = Mat("LW Map Paper", Color.white, 0.05f);
        Material glass = Mat("LW Lamp Glass", new Color32(0xF5, 0xD2, 0x9A, 0xFF), 0.6f);
        glass.EnableKeyword("_EMISSION");
        glass.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.25f) * 1.5f);
        glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(glass);

        // The table stands on the deck (the helm post's height), facing the bow like the boat.
        Vector3 helmLocal = boat.InverseTransformPoint(helm.transform.position);
        var root = new GameObject("MapTable").transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Add map table");
        root.SetParent(boat, false);
        root.localPosition = helmLocal + FromHelm;
        root.localRotation = Quaternion.identity;

        // One solid box for the whole table: players bump into it and the look ray finds it.
        var box = root.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, TableSize.y * 0.5f, 0f);
        box.size = new Vector3(TableSize.x, 0.9f, TableSize.z);
        box.center = new Vector3(0f, 0.45f, 0f);

        float top = TableSize.y, halfX = TableSize.x * 0.5f, halfZ = TableSize.z * 0.5f;
        var tableModel = AssetDatabase.LoadAssetAtPath<GameObject>(TableModel);
        if (tableModel != null)
        {
            // The MapTable model (24 Nov): a 1 m square chart table, slimmed to fit its spot beside the wheel (0.52 m
            // across, 0.65 m along the boat, its own 0.9 m height). Its cream paper top, measured in Blender, is 0.86 m
            // up and covers 0.82 m of the square, so the map paper (0.42 m) sits inside the rim.
            var model = (GameObject)PrefabUtility.InstantiatePrefab(tableModel, root);
            model.name = "MapTableModel";
            model.transform.localScale = new Vector3(TableSize.x, 1f, TableSize.z);
            top = ModelPaperHeight;
        }
        else
        {
            EconomySetup.Shape(root, PrimitiveType.Cube, new Vector3(0f, top - 0.02f, 0f), new Vector3(TableSize.x, 0.04f, TableSize.z), wood, false);
            // Raised rim round the top, so the chart can't slide off (the props doc's look).
            EconomySetup.Shape(root, PrimitiveType.Cube, new Vector3(0f, top + 0.012f, halfZ - 0.01f), new Vector3(TableSize.x, 0.025f, 0.02f), wood, false);
            EconomySetup.Shape(root, PrimitiveType.Cube, new Vector3(0f, top + 0.012f, -halfZ + 0.01f), new Vector3(TableSize.x, 0.025f, 0.02f), wood, false);
            EconomySetup.Shape(root, PrimitiveType.Cube, new Vector3(halfX - 0.01f, top + 0.012f, 0f), new Vector3(0.02f, 0.025f, TableSize.z - 0.04f), wood, false);
            EconomySetup.Shape(root, PrimitiveType.Cube, new Vector3(-halfX + 0.01f, top + 0.012f, 0f), new Vector3(0.02f, 0.025f, TableSize.z - 0.04f), wood, false);
            foreach (float x in new[] { -halfX + 0.04f, halfX - 0.04f })
                foreach (float z in new[] { -halfZ + 0.05f, halfZ - 0.05f })
                    EconomySetup.Shape(root, PrimitiveType.Cube, new Vector3(x, (top - 0.04f) * 0.5f, z), new Vector3(0.045f, top - 0.04f, 0.045f), wood, false);
        }

        // The paper: a quad lying face up (a quad's face looks along its -Z), its top edge (+Y) to the bow.
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Paper";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root, false);
        quad.transform.localPosition = new Vector3(0f, top + 0.0015f, 0f);
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        quad.transform.localScale = new Vector3(PaperSize, PaperSize, 1f);
        var paper = quad.GetComponent<MeshRenderer>();
        paper.sharedMaterial = paperMat;
        paper.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // A small lamp hanging from the roof above the table: the map stays readable at night.
        var lamp = EconomySetup.Child(root, "Lamp");
        lamp.localPosition = new Vector3(0f, LampHeight, 0f);
        float chain = RoofHeight - LampHeight - 0.03f;
        EconomySetup.Shape(lamp, PrimitiveType.Cylinder, new Vector3(0f, 0.03f + chain * 0.5f, 0f), new Vector3(0.01f, chain * 0.5f, 0.01f), brass, false);
        EconomySetup.Shape(lamp, PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(0.085f, 0.012f, 0.085f), brass, false);
        GameObject bulb = EconomySetup.Shape(lamp, PrimitiveType.Sphere, new Vector3(0f, -0.03f, 0f), new Vector3(0.075f, 0.085f, 0.075f), glass, false);
        bulb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var lightGo = new GameObject("LampLight");
        lightGo.transform.SetParent(lamp, false);
        lightGo.transform.localPosition = new Vector3(0f, -0.1f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 1.8f;
        light.intensity = 1.5f;
        light.color = new Color(1f, 0.8f, 0.52f);
        light.shadows = LightShadows.None;

        MapTable table = root.gameObject.AddComponent<MapTable>();
        var so = new SerializedObject(table);
        so.FindProperty("paper").objectReferenceValue = paper;
        so.FindProperty("chartMaterial").objectReferenceValue = chart;
        so.FindProperty("boat").objectReferenceValue = boat;
        so.ApplyModifiedPropertiesWithoutUndo();

        string mapNote = AddCrewMap(boat);
        if (Object.FindObjectsByType<RadarTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0)
            Debug.LogWarning("[MapTableSetup] No RadarTarget on the islands: run Lanternwake → Boat → Add Radar Next To Helm, or the map won't name places or show bought charts.");

        Selection.activeGameObject = root.gameObject;
        EditorSceneManager.MarkSceneDirty(boat.gameObject.scene);
        Debug.Log($"[MapTableSetup] Map table added in the wheelhouse, port side. {mapNote} Move 'Boat/MapTable' if it's in the way. Press Ctrl+S.", root);
    }

    // The crew's explored map lives on the CrewChart scene object (one per game, a NetworkObject already).
    private static string AddCrewMap(Transform boat)
    {
        CrewChart chart = Object.FindAnyObjectByType<CrewChart>(FindObjectsInactive.Include);
        if (chart == null)
        {
            EconomySetup.EnsureNetworkSingleton<CrewChart>("CrewChart", boat.gameObject.scene);
            chart = Object.FindAnyObjectByType<CrewChart>(FindObjectsInactive.Include);
        }
        if (chart.GetComponent<CrewMap>() != null) return "CrewMap already on 'CrewChart' (kept as it was).";

        CrewMap map = Undo.AddComponent<CrewMap>(chart.gameObject);
        Vector2 centre = new Vector2(boat.position.x, boat.position.z);
        string where = "the boat";
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.terrainData != null && t.name.IndexOf("Driftwood", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Vector3 p = t.transform.position, s = t.terrainData.size;
                centre = new Vector2(p.x + s.x * 0.5f, p.z + s.z * 0.5f);
                where = t.name;
                break;
            }
        var so = new SerializedObject(map);
        so.FindProperty("centre").vector2Value = centre;
        so.FindProperty("size").floatValue = 2000f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return $"CrewMap added to 'CrewChart': 2 km square centred on {where} ({centre.x:0}, {centre.y:0}).";
    }

    private static Material ChartMaterial()
    {
        Shader shader = Shader.Find("Lanternwake/Sea Chart");
        if (shader == null) { Debug.LogError("[MapTableSetup] Shader 'Lanternwake/Sea Chart' not found: let Unity finish importing Assets/Shaders/LanternwakeSeaChart.shader."); return null; }
        EnsureFolder();
        string path = $"{Folder}/LW Sea Chart.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = shader;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Mat(string name, Color colour, float smoothness)
    {
        EnsureFolder();
        string path = $"{Folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Smoothness", smoothness);
        mat.enableInstancing = true;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art/Boat", "MapTable");
    }
}
