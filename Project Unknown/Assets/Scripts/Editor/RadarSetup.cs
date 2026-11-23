// Lanternwake - RadarSetup
// Lanternwake → Boat → Add Radar Next To Helm: the radar console (week 6; the RadarConsole/RadarDish models since 24 Nov,
// a placeholder without them) just right of the ship's wheel,
// screen tilted up towards the helmsman, with a little dish turning on top; and a RadarTarget on every island terrain
// (Driftwood = the harbour, amber; others = sand), so the islands on the crew's chart show up. Until the RadarConsole /
// RadarDish props arrive. Running it again rebuilds the console (the old "Radar" is removed first).
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RadarSetup
{
    private const string Folder = "Assets/Art/Boat/Radar";
    private const float ScreenSize = 0.34f, Tilt = 35f, GlassSize = 0.34f;   // GlassSize: the picture on the model's 0.36 m glass
    private const string ConsoleModel = "Assets/Art/Boat/Radar/RadarConsole.fbx", DishModel = "Assets/Art/Boat/Radar/RadarDish.fbx";

    [MenuItem("Lanternwake/Boat/Add Radar Next To Helm")]
    private static void Add()
    {
        BoatHelm helm = Object.FindAnyObjectByType<BoatHelm>(FindObjectsInactive.Include);
        BoatDeck deck = helm != null ? helm.GetComponentInParent<BoatDeck>() : null;
        if (helm == null || deck == null)
        {
            EditorUtility.DisplayDialog("Add Radar", "No BoatHelm on a boat in the open scene. Open the Game scene first.", "OK");
            return;
        }
        Transform boat = deck.transform;

        // The wheel's middle (from its model), or the helm post itself.
        Vector3 wheelCentre = helm.transform.position + boat.up * 0.86f;
        foreach (Transform t in helm.GetComponentsInChildren<Transform>(true))
            if (t != helm.transform && t.name.IndexOf("Wheel", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                MeshFilter mf = t.GetComponentInChildren<MeshFilter>();
                wheelCentre = mf != null && mf.sharedMesh != null ? mf.transform.TransformPoint(mf.sharedMesh.bounds.center) : t.position;
                break;
            }

        Transform old = boat.Find("Radar");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        Material wood = EconomySetup.Mat("Dock_Post_Mat", new Color32(0x5E, 0x44, 0x30, 0xFF));
        Material brass = ShopOffer.ShopMaterial("Radar_Brass_Mat", new Color32(0xB0, 0x8D, 0x4A, 0xFF));
        Material screenMat = ScreenMaterial();
        if (screenMat == null) return;

        float deckY = boat.InverseTransformPoint(helm.transform.position).y;
        var console = AssetDatabase.LoadAssetAtPath<GameObject>(ConsoleModel);
        var dishModel = AssetDatabase.LoadAssetAtPath<GameObject>(DishModel);
        Transform head, dish;
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);   // a quad's face looks along its -Z: at you
        quad.name = "Screen";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        var root = new GameObject("Radar").transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Add radar");
        root.SetParent(boat, false);

        if (console != null)
        {
            // The RadarConsole model (24 Nov): 0.58 m wide, so it stands a little further right than the placeholder,
            // clear of the wheel's rim (0.33 m) and inside the starboard wall; turned round so its glass faces you at the
            // helm (the model's front is +Z, the helmsman looks towards the bow).
            Vector3 at = boat.InverseTransformPoint(wheelCentre + boat.right * 0.66f + boat.forward * 0.1f);
            root.localPosition = new Vector3(at.x, deckY, at.z);
            root.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(console, root);
            model.name = "RadarConsole";
            // The glass, measured in Blender: centre (0.031, 0.884, -0.029), facing (0, 0.445, 0.881) (forward and 27
            // degrees up), about 0.36 m across. The picture sits 4 mm in front of it.
            Vector3 normal = new Vector3(0f, 0.445f, 0.881f).normalized;
            head = EconomySetup.Child(root, "Head");
            head.localPosition = new Vector3(0.031f, 0.884f, -0.029f) + normal * 0.004f;
            head.localRotation = Quaternion.LookRotation(-normal, Vector3.Cross(Vector3.right, -normal));   // face out of the glass, top up
            quad.transform.SetParent(head, false);
            quad.transform.localScale = new Vector3(GlassSize, GlassSize, 1f);

            // The dish on the wheelhouse roof (where the boat concept has it), turning with the sweep.
            dish = EconomySetup.Child(root, "Dish");
            Transform house = boat.Find("Wheelhouse");
            Renderer roof = house != null ? house.GetComponentInChildren<Renderer>() : null;
            Vector3 top = roof != null ? new Vector3(roof.bounds.center.x, roof.bounds.max.y - 0.03f, roof.bounds.center.z)
                                       : root.position + boat.up * 2.4f;
            dish.position = top;
            dish.rotation = boat.rotation;
            if (dishModel != null)
            {
                var d = (GameObject)PrefabUtility.InstantiatePrefab(dishModel, dish);
                d.name = "RadarDish";
            }
            else EconomySetup.Shape(dish, PrimitiveType.Cube, new Vector3(0f, 0.15f, 0f), new Vector3(0.7f, 0.06f, 0.1f), brass, false);
        }
        else
        {
            // Placeholder (no model yet): console right of the wheel, screen tilted back towards the helmsman.
            Vector3 screenAt = wheelCentre + boat.right * 0.6f + boat.forward * 0.15f;
            Vector3 local = boat.InverseTransformPoint(screenAt);
            root.localPosition = new Vector3(local.x, deckY, local.z);
            root.localRotation = Quaternion.identity;
            float screenHeight = local.y - deckY;
            EconomySetup.Shape(root, PrimitiveType.Cube, new Vector3(0f, (screenHeight - 0.2f) * 0.5f, 0.05f), new Vector3(0.28f, screenHeight - 0.2f, 0.22f), wood, true);
            head = EconomySetup.Child(root, "Head");
            head.localPosition = new Vector3(0f, screenHeight, 0f);
            head.localRotation = Quaternion.Euler(Tilt, 0f, 0f);
            EconomySetup.Shape(head, PrimitiveType.Cube, new Vector3(0f, 0f, 0.03f), new Vector3(ScreenSize + 0.06f, ScreenSize + 0.06f, 0.06f), brass, false);
            quad.transform.SetParent(head, false);
            quad.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            quad.transform.localScale = new Vector3(ScreenSize, ScreenSize, 1f);
            EconomySetup.Shape(root, PrimitiveType.Cylinder, new Vector3(0f, screenHeight + 0.3f, 0.12f), new Vector3(0.03f, 0.12f, 0.03f), brass, false);
            dish = EconomySetup.Child(root, "Dish");
            dish.localPosition = new Vector3(0f, screenHeight + 0.43f, 0.12f);
            EconomySetup.Shape(dish, PrimitiveType.Cube, Vector3.zero, new Vector3(0.28f, 0.03f, 0.05f), brass, false);
        }
        var screenRenderer = quad.GetComponent<MeshRenderer>();
        screenRenderer.sharedMaterial = screenMat;
        screenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        float shown = console != null ? GlassSize : ScreenSize;

        // Range label just under the screen ("300 m").
        var labelGo = new GameObject("RangeLabel");
        labelGo.transform.SetParent(head, false);
        labelGo.transform.localPosition = new Vector3(0f, -shown * 0.5f - 0.012f, -0.004f);
        var label = labelGo.AddComponent<TMPro.TextMeshPro>();   // a quad-like face looking along -Z, like the screen
        WorldFonts.Use(label);
        label.rectTransform.sizeDelta = new Vector2(shown, 0.03f);
        label.alignment = TMPro.TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 0.05f;
        label.fontSizeMax = 0.25f;
        label.color = new Color32(0x4F, 0xC1, 0xB6, 0xFF);
        label.text = "300 m";

        RadarScreen radar = quad.AddComponent<RadarScreen>();
        var so = new SerializedObject(radar);
        so.FindProperty("boat").objectReferenceValue = boat;
        so.FindProperty("dish").objectReferenceValue = dish;
        so.FindProperty("rangeLabel").objectReferenceValue = label;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Islands on the radar: every terrain gets a RadarTarget named after it (the name the chart uses).
        int islands = 0;
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.GetComponent<RadarTarget>() != null) continue;
            RadarTarget target = Undo.AddComponent<RadarTarget>(t.gameObject);
            var ts = new SerializedObject(target);
            bool home = t.name.IndexOf("Driftwood", System.StringComparison.OrdinalIgnoreCase) >= 0;
            ts.FindProperty("kind").enumValueIndex = (int)(home ? RadarTarget.Kind.Harbour : RadarTarget.Kind.Island);
            ts.FindProperty("chartName").stringValue = t.name;
            ts.ApplyModifiedPropertiesWithoutUndo();
            islands++;
        }

        Selection.activeGameObject = root.gameObject;
        EditorSceneManager.MarkSceneDirty(boat.gameObject.scene);
        Debug.Log($"[RadarSetup] Radar added next to the wheel; {islands} island(s) marked for the radar. " +
                  "Move 'Boat/Radar' if it's in the way. Press Ctrl+S.", root);
    }

    private static Material ScreenMaterial()
    {
        Shader shader = Shader.Find("Lanternwake/Radar Screen");
        if (shader == null) { Debug.LogError("[RadarSetup] Shader 'Lanternwake/Radar Screen' not found: let Unity finish importing Assets/Shaders/LanternwakeRadar.shader."); return null; }
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art/Boat", "Radar");
        string path = $"{Folder}/LW Radar Screen.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        // The look, set every run so an older screen picks up the newer defaults (18 Nov: smoother sweep, rings).
        mat.shader = shader;
        mat.SetColor("_BackColour", new Color(0.015f, 0.035f, 0.045f));
        mat.SetColor("_CentreColour", new Color(0.04f, 0.12f, 0.13f));
        mat.SetColor("_GridColour", new Color(0.31f, 0.76f, 0.71f));
        mat.SetColor("_SweepColour", new Color(0.36f, 0.86f, 0.78f));
        mat.SetFloat("_GridCells", 10f);
        mat.SetFloat("_Rings", 3f);
        mat.SetFloat("_SweepTrail", 2.2f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
