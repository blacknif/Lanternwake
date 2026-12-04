// Lanternwake - LighthouseSetup
// Lanternwake → World → Add Shallows Lighthouse At Scene View: a placeholder lighthouse where the middle of the Scene
// view looks (the top of Coral Steps' terrace). A 10 m cream tower with navy bands, a lamp room on top (lamp + light +
// a turning two-armed beam), and at its foot, on the side facing the Scene camera, a stone cradle for the Ember Heart.
// A scene object (NetworkObject + Lighthouse); the real model can replace the shapes later (keep the names).
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class LighthouseSetup
{
    private const string Folder = "Assets/Art/World/Lighthouse";

    [MenuItem("Lanternwake/World/Add Shallows Lighthouse At Scene View")]
    private static void AddLighthouse()
    {
        if (Object.FindAnyObjectByType<Lighthouse>() != null &&
            !EditorUtility.DisplayDialog("Lighthouse", "There's already a lighthouse in the scene. Add another?", "Add", "Cancel")) return;
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) { EditorUtility.DisplayDialog("Lighthouse", "Open a Scene view first.", "OK"); return; }
        Physics.SyncTransforms();
        Ray ray = view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (!Physics.Raycast(ray, out RaycastHit hit, 3000f, ~0, QueryTriggerInteraction.Ignore))
        { EditorUtility.DisplayDialog("Lighthouse", "Point the middle of the Scene view at the spot (the top of Coral Steps).", "OK"); return; }

        if (!AssetDatabase.IsValidFolder("Assets/Art/World")) AssetDatabase.CreateFolder("Assets/Art", "World");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art/World", "Lighthouse");
        Material cream = Lit("Lighthouse_Cream_Mat", new Color32(0xF4, 0xEF, 0xE4, 0xFF), false);
        Material navy = Lit("Lighthouse_Navy_Mat", new Color32(0x16, 0x29, 0x3A, 0xFF), false);
        Material stone = Lit("Lighthouse_Stone_Mat", new Color32(0x8E, 0x8A, 0x80, 0xFF), false);
        Material glass = Lit("Lighthouse_Lamp_Mat", new Color32(0xFF, 0xE2, 0xB0, 0xFF), true);
        Material ember = Lit("Lighthouse_Heart_Mat", new Color32(0xFF, 0x8A, 0x2A, 0xFF), true);
        Material beamMat = Beam();

        var root = new GameObject("Shallows Lighthouse");
        Undo.RegisterCreatedObjectUndo(root, "Add Lighthouse");

        // Tower: three stacked drums, narrowing, with navy bands; a gallery and the lamp room on top.
        Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 2f, 0f), new Vector3(3.2f, 2f, 3.2f), cream);
        Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 4.2f, 0f), new Vector3(3.25f, 0.2f, 3.25f), navy);
        Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 5.9f, 0f), new Vector3(2.8f, 1.5f, 2.8f), cream);
        Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 7.5f, 0f), new Vector3(2.85f, 0.2f, 2.85f), navy);
        Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 8.8f, 0f), new Vector3(2.4f, 1.2f, 2.4f), cream);
        Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 10.05f, 0f), new Vector3(3.4f, 0.08f, 3.4f), navy);   // gallery
        Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 11.8f, 0f), new Vector3(1.9f, 0.08f, 1.9f), navy);    // lamp-room roof
        Shape(root, PrimitiveType.Sphere, new Vector3(0f, 12.1f, 0f), new Vector3(1.6f, 0.8f, 1.6f), navy);
        // The door (painted on), facing the camera.
        Shape(root, PrimitiveType.Cube, new Vector3(0f, 1.1f, 1.58f), new Vector3(1f, 2f, 0.1f), navy);
        var tower = root.AddComponent<CapsuleCollider>();
        tower.center = new Vector3(0f, 6.2f, 0f);
        tower.radius = 1.6f;
        tower.height = 12.6f;

        // The lamp: a glowing glass drum, its light, and the beam (two long arms either side, turning).
        var lamp = new GameObject("Lamp");
        lamp.transform.SetParent(root.transform, false);
        lamp.transform.localPosition = new Vector3(0f, 10.9f, 0f);
        Shape(lamp, PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.5f, 0.8f, 1.5f), glass);
        var lampLight = new GameObject("Lamp Light").AddComponent<Light>();
        lampLight.transform.SetParent(lamp.transform, false);
        lampLight.type = LightType.Point;
        lampLight.range = 45f;
        lampLight.color = new Color(1f, 0.72f, 0.4f);
        lampLight.intensity = 0f;
        lampLight.shadows = LightShadows.None;
        lampLight.enabled = false;
        var beam = new GameObject("Beam");
        beam.transform.SetParent(lamp.transform, false);
        foreach (float side in new[] { 1f, -1f })
        {
            // A long see-through rod, widening a little away from the lamp (two pieces).
            Shape(beam, PrimitiveType.Cylinder, new Vector3(0f, 0f, side * 9f), new Vector3(0.9f, 8f, 0.9f), beamMat, new Vector3(90f, 0f, 0f));
            Shape(beam, PrimitiveType.Cylinder, new Vector3(0f, 0f, side * 25f), new Vector3(1.8f, 8f, 1.8f), beamMat, new Vector3(90f, 0f, 0f));
        }
        beam.SetActive(false);

        // The cradle at the foot, in front of the door: a stone pedestal with a bowl; the heart sits in it once placed.
        var cradle = new GameObject("Cradle");
        cradle.transform.SetParent(root.transform, false);
        cradle.transform.localPosition = new Vector3(0f, 0f, 3.2f);
        Shape(cradle, PrimitiveType.Cylinder, new Vector3(0f, 0.5f, 0f), new Vector3(0.7f, 0.5f, 0.7f), stone);
        Shape(cradle, PrimitiveType.Cylinder, new Vector3(0f, 1.05f, 0f), new Vector3(1.1f, 0.06f, 1.1f), stone);
        var box = cradle.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.6f, 0f);
        box.size = new Vector3(1.1f, 1.2f, 1.1f);
        var heart = new GameObject("Heart");
        heart.transform.SetParent(cradle.transform, false);
        heart.transform.localPosition = new Vector3(0f, 1.35f, 0f);
        Shape(heart, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.5f, ember);
        var heartLight = new GameObject("Heart Light").AddComponent<Light>();
        heartLight.transform.SetParent(heart.transform, false);
        heartLight.type = LightType.Point;
        heartLight.range = 6f;
        heartLight.color = new Color(1f, 0.6f, 0.25f);
        heartLight.shadows = LightShadows.None;
        heart.SetActive(false);

        root.AddComponent<NetworkObject>();
        var lighthouse = root.AddComponent<Lighthouse>();
        var so = new SerializedObject(lighthouse);
        so.FindProperty("emberHeart").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Resources/Items/EmberHeart.asset");
        so.FindProperty("heart").objectReferenceValue = heart;
        so.FindProperty("lamp").objectReferenceValue = lamp.transform;
        so.FindProperty("beam").objectReferenceValue = beam.transform;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (so.FindProperty("emberHeart").objectReferenceValue == null)
            Debug.LogWarning("[Lighthouse] No Ember Heart item yet: run Lanternwake → Combat → Create Snapjaw Items, then set Ember Heart on the Lighthouse.");

        Vector3 facing = Vector3.ProjectOnPlane(-view.camera.transform.forward, Vector3.up);
        root.transform.SetPositionAndRotation(hit.point - Vector3.up * 0.2f,
                                              Quaternion.LookRotation(facing.sqrMagnitude > 0.001f ? facing : Vector3.forward));
        Selection.activeGameObject = root;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[Lighthouse] Shallows Lighthouse added (dark). The cradle is on the side facing you. Save the scene.", root);
    }

    // The Lens Stand where the crew brings each Lens Shard home: a stone plinth with three small cradles (Slot1-3), each
    // with its shard (hidden until placed). Put it on Driftwood Harbour, by the dock. A scene object (NetworkObject +
    // LensStand); it gets the Lens Shard item (made now if it doesn't exist yet).
    [MenuItem("Lanternwake/World/Add Lens Stand At Scene View")]
    private static void AddLensStand()
    {
        if (Object.FindAnyObjectByType<LensStand>() != null &&
            !EditorUtility.DisplayDialog("Lens Stand", "There's already a Lens Stand in the scene. Add another?", "Add", "Cancel")) return;
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) { EditorUtility.DisplayDialog("Lens Stand", "Open a Scene view first.", "OK"); return; }
        Physics.SyncTransforms();
        Ray ray = view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (!Physics.Raycast(ray, out RaycastHit hit, 3000f, ~(1 << 2), QueryTriggerInteraction.Ignore))
        { EditorUtility.DisplayDialog("Lens Stand", "Point the middle of the Scene view at Driftwood Harbour, by the dock.", "OK"); return; }

        if (!AssetDatabase.IsValidFolder("Assets/Art/World")) AssetDatabase.CreateFolder("Assets/Art", "World");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art/World", "Lighthouse");
        Material stone = Lit("Lighthouse_Stone_Mat", new Color32(0x8E, 0x8A, 0x80, 0xFF), false);
        Material navy = Lit("Lighthouse_Navy_Mat", new Color32(0x16, 0x29, 0x3A, 0xFF), false);
        Material teal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Items/Placeholders/LensShard_Mat.mat");
        if (AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Resources/Items/LensShard.asset") == null || teal == null)
        {
            ItemTools.CreateLensShard();
            teal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Items/Placeholders/LensShard_Mat.mat");
        }

        var root = new GameObject("Lens Stand");
        Undo.RegisterCreatedObjectUndo(root, "Add Lens Stand");
        Shape(root, PrimitiveType.Cube, new Vector3(0f, 0.35f, 0f), new Vector3(1.9f, 0.7f, 0.8f), stone);
        Shape(root, PrimitiveType.Cube, new Vector3(0f, 0.72f, 0f), new Vector3(2f, 0.06f, 0.9f), navy);
        for (int i = 0; i < LensStand.Slots; i++)
        {
            var slot = new GameObject($"Slot{i + 1}");
            slot.transform.SetParent(root.transform, false);
            slot.transform.localPosition = new Vector3((i - 1) * 0.62f, 0.75f, 0f);
            Shape(slot, PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(0.3f, 0.04f, 0.3f), stone);
            var shard = new GameObject("Shard");
            shard.transform.SetParent(slot.transform, false);
            shard.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            if (teal != null)
            {
                Shape(shard, PrimitiveType.Cube, new Vector3(0f, 0.2f, 0f), new Vector3(0.14f, 0.38f, 0.14f), teal, new Vector3(0f, 45f, 8f));
                Shape(shard, PrimitiveType.Cube, new Vector3(0.07f, 0.11f, 0.02f), new Vector3(0.08f, 0.2f, 0.08f), teal, new Vector3(0f, 20f, -25f));
            }
            shard.SetActive(false);
        }
        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.6f, 0f);
        box.size = new Vector3(2f, 1.2f, 0.9f);
        root.AddComponent<NetworkObject>();
        var stand = root.AddComponent<LensStand>();
        var so = new SerializedObject(stand);
        so.FindProperty("lensShard").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Resources/Items/LensShard.asset");
        so.ApplyModifiedPropertiesWithoutUndo();

        Vector3 facing = Vector3.ProjectOnPlane(-view.camera.transform.forward, Vector3.up);
        root.transform.SetPositionAndRotation(hit.point, Quaternion.LookRotation(facing.sqrMagnitude > 0.001f ? facing : Vector3.forward));
        Selection.activeGameObject = root;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[Lighthouse] Lens Stand added. Save the scene.", root);
    }

    private static void Shape(GameObject parent, PrimitiveType type, Vector3 position, Vector3 scale, Material mat, Vector3 euler = default)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent.transform, false);
        part.transform.localPosition = position;
        part.transform.localRotation = Quaternion.Euler(euler);
        part.transform.localScale = scale;
        var r = part.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        if (mat.renderQueue >= 3000) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
    }

    private static Material Lit(string name, Color colour, bool glows)
    {
        string path = $"{Folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Smoothness", 0.15f);
        if (glows)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);   // the script lights it
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // See-through, adding light (URP Unlit, transparent, additive, both sides, no depth write).
    private static Material Beam()
    {
        string path = $"{Folder}/Lighthouse_Beam_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", new Color(0.45f, 0.32f, 0.12f, 1f));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);   // additive
        mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
