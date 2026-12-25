// Lanternwake - LighthouseModelSetup
// Lanternwake → World → Use Lighthouse Model: swaps the placeholder shapes of every lighthouse in the open scene for
// the real models (Assets/Art/World/Lighthouse: Lighthouse.fbx from ArtSource/Tools/build_lighthouse.py and
// LighthouseCradle.fbx from build_cradle.py). It keeps the lighthouse object itself (its NetworkObject, Lighthouse
// settings and save state) and the Ember Heart placeholder, so nothing about how it plays changes. Also makes the
// materials from the textures, the beam's soft-light material, the lamp's light and one spotlight per beam.
// Safe to run again (it rebuilds the look from scratch); materials that already exist are left as they are, so
// tweaks made in the Inspector stay.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class LighthouseModelSetup
{
    private const string Folder = "Assets/Art/World/Lighthouse";
    private const string Tex = Folder + "/Textures/Lighthouse_";
    private const string ModelPath = Folder + "/Lighthouse.fbx";
    private const string CradlePath = Folder + "/LighthouseCradle.fbx";
    // In front of the door (the model's +Z), clear of the 2 m wide base with room to walk round the cradle.
    private static readonly Vector3 CradleSpot = new Vector3(0f, 0f, 3.6f);

    [MenuItem("Lanternwake/World/Use Lighthouse Model")]
    private static void UseModel()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null || AssetDatabase.LoadAssetAtPath<GameObject>(CradlePath) == null)
        {
            EditorUtility.DisplayDialog("Lighthouse", "Lighthouse.fbx or LighthouseCradle.fbx is missing from " + Folder +
                                        ". Run ArtSource/Tools/build_lighthouse.py and build_cradle.py first.", "OK");
            return;
        }
        Lighthouse[] all = Object.FindObjectsByType<Lighthouse>(FindObjectsInactive.Include);
        if (all.Length == 0)
        {
            EditorUtility.DisplayDialog("Lighthouse", "No lighthouse in this scene. Open Game, or add one with Lanternwake → World → Add Shallows Lighthouse At Scene View.", "OK");
            return;
        }
        SetUpAssets();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var cradle = AssetDatabase.LoadAssetAtPath<GameObject>(CradlePath);
        foreach (Lighthouse l in all)
            if (l.Region == "Shallows") Rebuild(l, model, cradle);   // Lanternfall has its own tower, made in Blender
    }

    // ============ Assets: texture types, materials, the FBX material slots ============
    private static void SetUpAssets()
    {
        foreach (string n in new[] { Tex + "WallNormal.png", Tex + "MetalNormal.png", Tex + "DoorNormal.png", Tex + "GlassNormal.png",
                                     Folder + "/LighthouseCradle_Normal.png" })
            Import(n, normal: true);
        Import(Folder + "/LighthouseCradle_MetallicSmoothness.png", normal: false, linear: true);

        Material red = Lit("Lighthouse_Red_Mat", Tex + "RedWall.png", Color.white, Tex + "WallNormal.png", 0f, 0.5f);
        Material white = Lit("Lighthouse_White_Mat", Tex + "WhiteWall.jpeg", Color.white, Tex + "WallNormal.png", 0f, 0.5f);
        Material slate = Lit("Lighthouse_Slate_Mat", Tex + "Metal.png", Color.white, Tex + "MetalNormal.png", 0.85f, 0.7f);
        Material door = Lit("Lighthouse_Door_Mat", Tex + "DoorTexture.jpg", Color.white, Tex + "DoorNormal.png", 0.1f, 0.3f);
        Material outside = Lit("Lighthouse_OutsideWindows_Mat", Tex + "OutsideWindows.jpg", Color.white, null, 0.3f, 0.7f);
        Material window = Lit("Lighthouse_Window_Mat", null, new Color(0.35f, 0.4f, 0.42f, 0.3f), null, 0f, 0.95f, transparent: true);
        Material lens = Lit("Lighthouse_LampGlass_Mat", null, new Color(0.8f, 0.65f, 0.1f), Tex + "GlassNormal.png", 0.4f, 0.9f, glows: true);
        Material beam = BeamMaterial();
        Material cradle = Lit("LighthouseCradle_Mat", Folder + "/LighthouseCradle_BaseColor.png", Color.white,
                              Folder + "/LighthouseCradle_Normal.png", 1f, 1f, metallicMap: Folder + "/LighthouseCradle_MetallicSmoothness.png");

        Remap(ModelPath, ("Red", red), ("White", white), ("Slate", slate), ("Door", door), ("OutsideWindows", outside),
              ("Window", window), ("LampGlass", lens), ("Beam", beam));
        Remap(CradlePath, ("LighthouseCradle", cradle));
        AssetDatabase.SaveAssets();
    }

    private static void Import(string path, bool normal, bool linear = false)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) { Debug.LogWarning($"[Lighthouse] Missing texture {path}"); return; }
        TextureImporterType want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (t.textureType == want && t.sRGBTexture == !linear) return;
        t.textureType = want;
        if (!normal) t.sRGBTexture = !linear;   // metal / smoothness are numbers, not colours
        t.SaveAndReimport();
    }

    private static Material Lit(string name, string baseMap, Color colour, string normalMap, float metallic, float smoothness,
                                bool transparent = false, bool glows = false, string metallicMap = null)
    {
        string path = $"{Folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", colour);
        if (baseMap != null) mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap));
        if (normalMap != null)
        {
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalMap));
            mat.EnableKeyword("_NORMALMAP");
        }
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);   // with a metallic map: a multiplier on its alpha
        if (metallicMap != null)
        {
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(metallicMap));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_SmoothnessTextureChannel", 0f);   // smoothness from the metallic map's alpha
        }
        if (transparent)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);   // alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        if (glows)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);   // Lighthouse.cs lights it
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // The placeholder's beam material, moved onto the soft-light shader (the placeholder tower uses it too).
    private static Material BeamMaterial()
    {
        string path = $"{Folder}/Lighthouse_Beam_Mat.mat";
        Shader soft = Shader.Find("Lanternwake/Lighthouse Beam");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null && mat.shader == soft) return mat;
        if (mat == null) { mat = new Material(soft); AssetDatabase.CreateAsset(mat, path); }
        else mat.shader = soft;
        mat.SetColor("_Color", new Color(1f, 0.78f, 0.45f));
        mat.SetFloat("_Intensity", 0.5f);
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void Remap(string fbx, params (string slot, Material mat)[] pairs)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        imp.importLights = false;
        imp.importCameras = false;
        imp.importAnimation = false;
        imp.animationType = ModelImporterAnimationType.None;
        foreach ((string slot, Material mat) in pairs)
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
        imp.SaveAndReimport();
    }

    // ============ One lighthouse in the scene ============
    private static void Rebuild(Lighthouse lighthouse, GameObject model, GameObject cradleModel)
    {
        Transform root = lighthouse.transform;
        if (PrefabUtility.IsPartOfPrefabInstance(root))
        {
            Debug.LogWarning("[Lighthouse] This lighthouse is a prefab instance: change the prefab instead.", root);
            return;
        }
        var so = new SerializedObject(lighthouse);
        var heart = so.FindProperty("heart").objectReferenceValue as GameObject;
        if (heart == null) heart = root.Find("Cradle/Heart")?.gameObject;

        // Keep the heart (its look and its light); everything else under the root is the old look.
        if (heart != null) Undo.SetTransformParent(heart.transform, root, "Use Lighthouse Model");
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform c = root.GetChild(i);
            if (heart == null || c != heart.transform) Undo.DestroyObjectImmediate(c.gameObject);
        }
        foreach (Collider c in root.GetComponents<Collider>()) Undo.DestroyObjectImmediate(c);

        // The tower.
        var tower = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
        Undo.RegisterCreatedObjectUndo(tower, "Use Lighthouse Model");
        tower.name = "Model";
        tower.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        tower.transform.localScale = Vector3.one;
        Transform lamp = tower.transform.Find("Lamp");
        Transform beam = lamp != null ? lamp.Find("Beam") : null;
        Transform lens = lamp != null ? lamp.Find("Lens") : null;
        Transform hull = tower.transform.Find("TowerCollider");
        if (hull != null)
        {
            var mc = hull.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = hull.GetComponent<MeshFilter>().sharedMesh;
            hull.GetComponent<MeshRenderer>().enabled = false;   // only there to bump into
        }
        if (lamp != null)
        {
            var glow = new GameObject("Lamp Light").AddComponent<Light>();
            glow.transform.SetParent(lamp, false);
            glow.type = LightType.Point;
            glow.range = 45f;
            glow.color = new Color(1f, 0.72f, 0.4f);
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
            glow.enabled = false;
        }
        if (beam != null)
        {
            var r = beam.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            // One spotlight along each cone, tipped a little down so it sweeps the sea and the hill.
            Bounds b = beam.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 axis = b.extents.x >= b.extents.y && b.extents.x >= b.extents.z ? Vector3.right
                         : b.extents.y >= b.extents.z ? Vector3.up : Vector3.forward;
            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 dir = Vector3.ProjectOnPlane(beam.TransformDirection(axis * side), root.up).normalized - root.up * 0.07f;
                var spot = new GameObject(side > 0 ? "Beam Light A" : "Beam Light B").AddComponent<Light>();
                spot.transform.SetParent(beam, false);
                spot.transform.rotation = Quaternion.LookRotation(dir, root.up);
                spot.type = LightType.Spot;
                spot.spotAngle = 16f;
                spot.innerSpotAngle = 6f;
                spot.range = 300f;   // (Lighthouse sets it again at runtime: beamRange)
                spot.color = new Color(1f, 0.85f, 0.6f);
                spot.intensity = 0f;
                spot.shadows = LightShadows.None;
                spot.enabled = false;
            }
        }

        // The cradle, with the heart sitting in it.
        var cradle = (GameObject)PrefabUtility.InstantiatePrefab(cradleModel, root);
        Undo.RegisterCreatedObjectUndo(cradle, "Use Lighthouse Model");
        cradle.name = "Cradle";
        cradle.transform.SetLocalPositionAndRotation(CradleSpot, Quaternion.identity);
        var box = cradle.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.5f, 0f);
        box.size = new Vector3(1.1f, 1f, 1.1f);
        if (heart != null)
        {
            Transform seat = cradle.transform.Find("HeartSpot");
            heart.transform.SetParent(seat != null ? seat : cradle.transform, false);
            heart.transform.SetLocalPositionAndRotation(seat != null ? Vector3.zero : new Vector3(0f, 0.85f, 0f), Quaternion.identity);
        }
        else Debug.LogWarning("[Lighthouse] No Heart placeholder found: the Ember Heart won't show in the cradle.", root);

        so.FindProperty("heart").objectReferenceValue = heart;
        so.FindProperty("lamp").objectReferenceValue = lamp;
        so.FindProperty("beam").objectReferenceValue = beam;
        so.FindProperty("lens").objectReferenceValue = lens;
        so.ApplyModifiedProperties();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log($"[Lighthouse] {root.name} now uses the lighthouse model (lamp {(lamp != null ? "found" : "MISSING")}, " +
                  $"beam {(beam != null ? "found" : "MISSING")}, lens {(lens != null ? "found" : "MISSING")}). Save the scene.", root);
    }
}
