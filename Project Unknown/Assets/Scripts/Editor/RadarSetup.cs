// Lanternwake - RadarSetup
// Lanternwake → Boat → Add Radar Next To Helm: a placeholder radar console (week 6) just right of the ship's wheel,
// screen tilted up towards the helmsman, with a little dish turning on top; and a RadarTarget on every island terrain
// (Driftwood = the harbour, amber; others = sand), so the islands on the crew's chart show up. Until the RadarConsole /
// RadarDish props arrive. Running it again rebuilds the console (the old "Radar" is removed first).
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RadarSetup
{
    private const string Folder = "Assets/Art/Boat/Radar";
    private const float ScreenSize = 0.34f, Tilt = 35f;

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

        // Console stands on the deck right of the wheel and a little towards the bow, clear of the rim (the wheel is
        // 0.4 m each side): from the helm view it sits about 36° right and 20° below the middle of your view.
        float deckY = boat.InverseTransformPoint(helm.transform.position).y;
        Vector3 screenAt = wheelCentre + boat.right * 0.6f + boat.forward * 0.15f;
        var root = new GameObject("Radar").transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Add radar");
        root.SetParent(boat, false);
        Vector3 local = boat.InverseTransformPoint(screenAt);
        root.localPosition = new Vector3(local.x, deckY, local.z);
        root.localRotation = Quaternion.identity;   // faces the bow, like the boat
        float screenHeight = local.y - deckY;

        EconomySetup.Shape(root, PrimitiveType.Cube, new Vector3(0f, (screenHeight - 0.2f) * 0.5f, 0.05f), new Vector3(0.28f, screenHeight - 0.2f, 0.22f), wood, true);
        // Screen housing tilted back towards the helmsman, the screen on its face.
        var head = EconomySetup.Child(root, "Head");
        head.localPosition = new Vector3(0f, screenHeight, 0f);
        head.localRotation = Quaternion.Euler(Tilt, 0f, 0f);   // top leans away: the face looks up at you
        EconomySetup.Shape(head, PrimitiveType.Cube, new Vector3(0f, 0f, 0.03f), new Vector3(ScreenSize + 0.06f, ScreenSize + 0.06f, 0.06f), brass, false);
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);   // a quad's face looks along its -Z: at you
        quad.name = "Screen";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(head, false);
        quad.transform.localPosition = new Vector3(0f, 0f, -0.002f);
        quad.transform.localScale = new Vector3(ScreenSize, ScreenSize, 1f);
        var screenRenderer = quad.GetComponent<MeshRenderer>();
        screenRenderer.sharedMaterial = screenMat;
        screenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // A little dish on a short pole on top, turning with the sweep.
        EconomySetup.Shape(root, PrimitiveType.Cylinder, new Vector3(0f, screenHeight + 0.3f, 0.12f), new Vector3(0.03f, 0.12f, 0.03f), brass, false);
        var dish = EconomySetup.Child(root, "Dish");
        dish.localPosition = new Vector3(0f, screenHeight + 0.43f, 0.12f);
        EconomySetup.Shape(dish, PrimitiveType.Cube, Vector3.zero, new Vector3(0.28f, 0.03f, 0.05f), brass, false);

        // Range label just under the screen ("300 m").
        var labelGo = new GameObject("RangeLabel");
        labelGo.transform.SetParent(head, false);
        labelGo.transform.localPosition = new Vector3(0f, -ScreenSize * 0.5f - 0.012f, -0.004f);
        var label = labelGo.AddComponent<TMPro.TextMeshPro>();   // a quad-like face looking along -Z, like the screen
        WorldFonts.Use(label);
        label.rectTransform.sizeDelta = new Vector2(ScreenSize, 0.03f);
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
