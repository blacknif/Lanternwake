// Lanternwake - LanternfallLight
// Lanternwake → World → Mistwood → 3. Add Lanternfall Light: puts the game's lighthouse (the same Lighthouse script and the
// same beam as the Shallows) into the great lens at the top of Lanternfall's tower. The heart sits in the middle of the lens
// and the crew holds E there. A scene object of its own (NetworkObject + Lighthouse), because the tower is a prefab that is
// built again and again. Run it again after moving Mistwood: it replaces the old one.
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class LanternfallLight
{
    private const string Name = "Lanternfall Lighthouse", Art = "Assets/Art/World/Lighthouse";
    private const float Gallery = 21.2f;         // the lens room's floor above the tower's foot (DECK_ in ArtSource/Mistwood/keepers.py)
    private const float LensMiddle = 1.80f;      // the middle of the lens above that floor

    [MenuItem("Lanternwake/World/Mistwood/3. Add Lanternfall Light")]
    private static void Add()
    {
        GameObject village = GameObject.Find("Lanternfall");
        Transform tower = null;
        if (village != null)
            foreach (Transform t in village.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("LightTower")) { tower = t; break; }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/Lighthouse.fbx");
        if (tower == null || model == null)
        {
            EditorUtility.DisplayDialog("Lanternfall Light", tower == null
                ? "Lanternfall isn't in this scene. Open Game and run 2. Add Mistwood To Scene first."
                : "Lighthouse.fbx is missing from " + Art + ".", "OK");
            return;
        }
        GameObject old = GameObject.Find(Name);
        if (old != null) Undo.DestroyObjectImmediate(old);

        // Forward = the lens room's open doorway (135 degrees round the tower), so the Lens Shard drops on free floor.
        Vector3 door = tower.TransformDirection(new Vector3(-0.7071f, 0f, 0.7071f));
        var root = new GameObject(Name);
        Undo.RegisterCreatedObjectUndo(root, "Add Lanternfall Light");
        root.transform.SetPositionAndRotation(tower.TransformPoint(Vector3.up * Gallery), Quaternion.LookRotation(door, Vector3.up));
        var reach = root.AddComponent<CapsuleCollider>();      // a touch wider than the glass, so looking at the lens finds it
        reach.center = new Vector3(0f, 1.5f, 0f);
        reach.radius = 0.90f;
        reach.height = 3f;

        Transform lamp = Child(root.transform, "Lamp", new Vector3(0f, LensMiddle, 0f));
        Light glow = Glow(Child(lamp, "Lamp Light", Vector3.zero), LightType.Point, new Color(1f, 0.72f, 0.4f));
        glow.range = 45f;

        // The beam: the cones of the Shallows' model with their two spotlights.
        var copy = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Transform beam = copy.transform.Find("Lamp/Beam");
        if (beam != null)
        {
            beam.SetParent(lamp, true);
            beam.localPosition = Vector3.zero;
            var r = beam.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            Bounds b = beam.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 axis = b.extents.x >= b.extents.y && b.extents.x >= b.extents.z ? Vector3.right
                         : b.extents.y >= b.extents.z ? Vector3.up : Vector3.forward;
            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 along = Vector3.ProjectOnPlane(beam.TransformDirection(axis * side), Vector3.up).normalized;
                Light spot = Glow(Child(beam, side > 0 ? "Beam Light A" : "Beam Light B", Vector3.zero), LightType.Spot, new Color(1f, 0.85f, 0.6f));
                spot.transform.position += along * 3.4f;       // outside the panes: from inside they flashed white
                spot.transform.rotation = Quaternion.LookRotation(along - Vector3.up * 0.12f, Vector3.up);   // higher than the Shallows' tower, so tipped further down
                spot.spotAngle = 16f;
                spot.innerSpotAngle = 6f;
                spot.range = 300f;
            }
            beam.gameObject.SetActive(false);
        }
        Object.DestroyImmediate(copy);

        // The heart, in the middle of the lens (hidden until it is placed).
        Transform heart = Child(root.transform, "Heart", new Vector3(0f, LensMiddle, 0f));
        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Look";
        Object.DestroyImmediate(ball.GetComponent<Collider>());
        ball.transform.SetParent(heart, false);
        ball.transform.localScale = Vector3.one * 0.5f;
        var ember = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Lighthouse_Heart_Mat.mat");
        if (ember != null) ball.GetComponent<MeshRenderer>().sharedMaterial = ember;
        Glow(Child(heart, "Heart Light", Vector3.zero), LightType.Point, new Color(1f, 0.6f, 0.25f)).range = 6f;
        heart.gameObject.SetActive(false);
        Transform shard = Child(root.transform, "Shard Spot", new Vector3(0f, 1.3f, 1.35f));

        root.AddComponent<NetworkObject>();
        var so = new SerializedObject(root.AddComponent<Lighthouse>());
        so.FindProperty("region").stringValue = "Mistwood";
        so.FindProperty("emberHeart").objectReferenceValue = null;      // the Mossbound Warden's heart, once he exists
        so.FindProperty("storyStage").intValue = 0;
        so.FindProperty("lensOrder").intValue = 2;
        so.FindProperty("lensShard").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Resources/Items/LensShard.asset");
        so.FindProperty("lampLightPower").floatValue = 4f;      // you stand right next to this lamp, not under it
        so.FindProperty("chartPlaces").arraySize = 0;
        so.FindProperty("revealSize").vector2Value = new Vector2(1100f, 1100f);
        so.FindProperty("heart").objectReferenceValue = heart.gameObject;
        so.FindProperty("lamp").objectReferenceValue = lamp;
        so.FindProperty("beam").objectReferenceValue = beam;
        so.FindProperty("shardSpot").objectReferenceValue = shard;
        so.ApplyModifiedPropertiesWithoutUndo();
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[Lighthouse] Lanternfall's light is in place (beam {(beam != null ? "found" : "MISSING")}). Save the scene.", root);
    }

    private static Transform Child(Transform parent, string name, Vector3 at)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        return g.transform;
    }

    private static Light Glow(Transform on, LightType type, Color colour)
    {
        var l = on.gameObject.AddComponent<Light>();
        l.type = type;
        l.color = colour;
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        l.enabled = false;
        return l;
    }
}
