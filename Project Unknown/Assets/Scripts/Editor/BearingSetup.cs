// Lanternwake - BearingSetup
// Lanternwake → Bearing → Add Bearing At Scene View: the placeholder Bearing where the middle of the Scene view looks
// (put it on the Driftwood dock, next to where the crew starts). About 0.6 m tall: a brass lantern on two stubby legs,
// a glowing glass middle with two dark eyes, a cap and a ring on top, and a warm light inside. A scene object
// (NetworkObject + NetworkTransform, host-moved, parent synced so it can ride the boat) with a small trigger so you
// can look at it and press E. A Tripo model can replace the shapes later (keep "Body" and the Light).
using FishNet.Component.Transforming;
using FishNet.Object;
using UnityEditor;
using UnityEngine;

public static class BearingSetup
{
    private const string Folder = "Assets/Art/Bearing";

    [MenuItem("Lanternwake/Bearing/Add Bearing At Scene View")]
    private static void AddBearing()
    {
        if (Object.FindAnyObjectByType<Bearing>() != null &&
            !EditorUtility.DisplayDialog("Bearing", "There's already a Bearing in the scene. Add another?", "Add", "Cancel")) return;
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) { EditorUtility.DisplayDialog("Bearing", "Open a Scene view first.", "OK"); return; }
        Physics.SyncTransforms();
        Ray ray = view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (!Physics.Raycast(ray, out RaycastHit hit, 3000f, ~(1 << 2), QueryTriggerInteraction.Ignore))
        { EditorUtility.DisplayDialog("Bearing", "Point the middle of the Scene view at the dock.", "OK"); return; }

        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "Bearing");
        Material brass = Mat("Bearing_Brass_Mat", new Color32(0xB8, 0x86, 0x3B, 0xFF), 0.55f, false);
        Material dark = Mat("Bearing_Dark_Mat", new Color32(0x0F, 0x1B, 0x26, 0xFF), 0.3f, false);
        Material glass = Mat("Bearing_Glow_Mat", new Color32(0xFF, 0xD9, 0x9A, 0xFF), 0.8f, true);

        var root = new GameObject("Bearing");
        Undo.RegisterCreatedObjectUndo(root, "Add Bearing");
        var body = new GameObject("Body");
        body.transform.SetParent(root.transform, false);
        // Legs, base, glass (the glow), eyes, cap, ring.
        foreach (float x in new[] { -0.07f, 0.07f })
        {
            Shape(body, PrimitiveType.Cylinder, new Vector3(x, 0.06f, 0f), new Vector3(0.05f, 0.06f, 0.05f), brass);
            Shape(body, PrimitiveType.Sphere, new Vector3(x, 0.015f, 0.025f), new Vector3(0.07f, 0.03f, 0.1f), dark);   // feet
        }
        Shape(body, PrimitiveType.Cylinder, new Vector3(0f, 0.15f, 0f), new Vector3(0.3f, 0.03f, 0.3f), brass);
        Shape(body, PrimitiveType.Cylinder, new Vector3(0f, 0.3f, 0f), new Vector3(0.24f, 0.12f, 0.24f), glass);
        foreach (float x in new[] { -0.045f, 0.045f })
            Shape(body, PrimitiveType.Sphere, new Vector3(x, 0.33f, 0.115f), new Vector3(0.045f, 0.06f, 0.02f), dark);
        foreach (float a in new[] { 45f, 135f, 225f, 315f })   // the frame's four posts
        {
            float r = Mathf.Deg2Rad * a;
            Shape(body, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(r) * 0.125f, 0.3f, Mathf.Sin(r) * 0.125f), new Vector3(0.025f, 0.13f, 0.025f), brass);
        }
        Shape(body, PrimitiveType.Sphere, new Vector3(0f, 0.45f, 0f), new Vector3(0.32f, 0.12f, 0.32f), brass);
        Shape(body, PrimitiveType.Cylinder, new Vector3(0f, 0.53f, 0f), new Vector3(0.06f, 0.03f, 0.06f), brass);
        Shape(body, PrimitiveType.Cube, new Vector3(0f, 0.6f, 0f), new Vector3(0.14f, 0.1f, 0.02f), brass);   // the carrying ring (flat)
        var lightGo = new GameObject("Glow");
        lightGo.transform.SetParent(body.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 4f;
        light.intensity = 1.5f;
        light.color = new Color(1f, 0.7f, 0.4f);
        light.shadows = LightShadows.None;

        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;   // you look at it and press E; nothing bumps into it
        trigger.center = new Vector3(0f, 0.32f, 0f);
        trigger.radius = 0.4f;

        root.AddComponent<NetworkObject>();
        var nt = root.AddComponent<NetworkTransform>();
        var so = new SerializedObject(nt);
        SerializedProperty auth = so.FindProperty("_clientAuthoritative");
        if (auth != null) auth.boolValue = false;          // the host moves it
        SerializedProperty parent = so.FindProperty("_synchronizeParent");
        if (parent != null) parent.boolValue = true;       // riding the boat
        so.ApplyModifiedPropertiesWithoutUndo();
        root.AddComponent<Bearing>();

        root.transform.SetPositionAndRotation(hit.point, Quaternion.LookRotation(Vector3.ProjectOnPlane(-view.camera.transform.forward, Vector3.up).normalized));
        Selection.activeGameObject = root;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[Bearing] Bearing added. Save the scene.", root);
    }

    private static void Shape(GameObject parent, PrimitiveType type, Vector3 position, Vector3 scale, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent.transform, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static Material Mat(string name, Color colour, float smooth, bool glows)
    {
        string path = $"{Folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Smoothness", smooth);
        if (!glows) mat.SetFloat("_Metallic", name.Contains("Brass") ? 0.6f : 0f);
        if (glows)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.15f) * 2f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
