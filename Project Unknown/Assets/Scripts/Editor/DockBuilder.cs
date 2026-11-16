// Lanternwake - DockBuilder
// Editor menus for a placeholder wooden dock (until a real model exists):
//   Lanternwake → World → Build Dock At Scene View        — planks, posts down to the seabed, steps into the water
//   Lanternwake → World → Move Spawns And Boat To Selected Dock — the 4 spawn points onto the dock, the boat moored beside it
// The dock starts where the middle of the Scene view looks (stand the view on the beach) and runs the way the view faces.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DockBuilder
{
    private const string Folder = "Assets/Art/World/Dock";
    private const float Length = 22f, Width = 3f, DeckHeight = 1.2f;   // deck top above sea level (≈ the boat's deck)
    private const float PlankWidth = 0.28f, PlankGap = 0.04f, PlankThick = 0.08f;
    private const float MooringSideOffset = 5.2f;   // dock half-width 1.5 + gap 0.5 + the boat's half-width 3.2
    private const float MooringAlong = 12f;         // the boat's middle this far out along the dock (deeper water)

    [MenuItem("Lanternwake/World/Build Dock At Scene View")]
    private static void Build()
    {
        float sea = SeaLevel();
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) { EditorUtility.DisplayDialog("Dock Builder", "Open a Scene view first.", "OK"); return; }
        Ray ray = view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 start = Physics.Raycast(ray, out RaycastHit hit, 3000f) ? hit.point
                      : new Plane(Vector3.up, new Vector3(0f, sea, 0f)).Raycast(ray, out float d) ? ray.GetPoint(d) : view.pivot;
        Vector3 forward = Vector3.ProjectOnPlane(view.camera.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();

        Material wood = Mat("Dock_Wood_Mat", new Color32(0x9A, 0x70, 0x48, 0xFF));
        Material dark = Mat("Dock_Post_Mat", new Color32(0x5E, 0x44, 0x30, 0xFF));

        var root = new GameObject("Dock");
        Undo.RegisterCreatedObjectUndo(root, "Build dock");
        root.transform.SetPositionAndRotation(new Vector3(start.x, sea, start.z), Quaternion.LookRotation(forward));
        float deckY = DeckHeight;   // local (the root sits at sea level)

        // Walkable deck: one box collider; the planks are only looks.
        var deck = new GameObject("Deck");
        deck.transform.SetParent(root.transform, false);
        var box = deck.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, deckY - PlankThick * 0.5f, Length * 0.5f);
        box.size = new Vector3(Width, PlankThick, Length);
        Transform planks = Child(root, "Planks");
        for (float z = PlankWidth * 0.5f; z < Length; z += PlankWidth + PlankGap)
            Shape(planks, PrimitiveType.Cube, new Vector3(0f, deckY - PlankThick * 0.5f, z), new Vector3(Width, PlankThick, PlankWidth), wood, false);
        // Two long beams under the planks, along the edges.
        Transform beams = Child(root, "Beams");
        foreach (float x in new[] { -Width * 0.5f + 0.15f, Width * 0.5f - 0.15f })
            Shape(beams, PrimitiveType.Cube, new Vector3(x, deckY - PlankThick - 0.1f, Length * 0.5f), new Vector3(0.2f, 0.2f, Length), dark, false);

        // Posts down to the seabed every 3 m, on both sides (solid: a boat bumps into them).
        Transform posts = Child(root, "Posts");
        for (float z = 0.5f; z <= Length; z += 3f)
            foreach (float x in new[] { -Width * 0.5f, Width * 0.5f })
            {
                Vector3 top = root.transform.TransformPoint(new Vector3(x, deckY + 0.25f, z));
                float bottom = GroundBelow(top, sea - 8f) - 0.5f;
                float height = top.y - bottom;
                Vector3 local = root.transform.InverseTransformPoint(new Vector3(top.x, (top.y + bottom) * 0.5f, top.z));
                Shape(posts, PrimitiveType.Cylinder, local, new Vector3(0.3f, height * 0.5f, 0.3f), dark, true);
            }

        // Steps from the far end down into the sea, so swimmers can walk out (0.25 m steps: easy for the player).
        Transform steps = Child(root, "Steps");
        float stepTop = deckY, stepZ = Length;
        while (stepTop > -1.3f)
        {
            stepTop -= 0.25f;
            Shape(steps, PrimitiveType.Cube, new Vector3(0f, stepTop - 0.15f, stepZ + 0.2f), new Vector3(1.6f, 0.3f, 0.4f), wood, true);
            stepZ += 0.4f;
        }

        // Bollards on the mooring side, and where the boat's middle goes.
        Transform bollards = Child(root, "Bollards");
        foreach (float z in new[] { MooringAlong - 6f, MooringAlong, MooringAlong + 6f })
            Shape(bollards, PrimitiveType.Cylinder, new Vector3(Width * 0.5f - 0.25f, deckY + 0.2f, z), new Vector3(0.25f, 0.2f, 0.25f), dark, false);
        var mooring = new GameObject("MooringPoint").transform;
        mooring.SetParent(root.transform, false);
        mooring.localPosition = new Vector3(MooringSideOffset, 0f, MooringAlong);   // bow points out to sea

        // Four spots near the shore end for players to appear on.
        Transform spots = Child(root, "SpawnSpots");
        int n = 1;
        foreach (float z in new[] { 2.5f, 4.5f })
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                var spot = new GameObject($"Spot ({n++})").transform;
                spot.SetParent(spots, false);
                spot.localPosition = new Vector3(x, deckY + 0.1f, z);
            }

        var dock = root.AddComponent<Dock>();
        var so = new SerializedObject(dock);
        so.FindProperty("mooringPoint").objectReferenceValue = mooring;
        so.ApplyModifiedPropertiesWithoutUndo();

        foreach (Transform t in root.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);   // one batch, cheap to draw

        float depth = sea - GroundBelow(mooring.position + Vector3.up * 5f, sea - 30f);
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[DockBuilder] Dock built. Water at the mooring spot is {depth:F1} m deep" +
                  (depth < 3f ? " — too shallow for the boat (needs ~3 m): build it further out or in the deep cove." : " — fine for the boat."), root);
    }

    [MenuItem("Lanternwake/World/Move Spawns And Boat To Selected Dock")]
    private static void MoveSpawnsAndBoat()
    {
        Dock dock = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<Dock>() : null;
        if (dock == null) { EditorUtility.DisplayDialog("Dock Builder", "Select the Dock in the Hierarchy first.", "OK"); return; }

        // Spawn points: the ones ScenePlayerSpawner uses, moved onto the dock's spots.
        ScenePlayerSpawner spawner = Object.FindFirstObjectByType<ScenePlayerSpawner>();
        Transform spots = dock.transform.Find("SpawnSpots");
        int moved = 0;
        if (spawner != null && spots != null)
        {
            SerializedProperty list = new SerializedObject(spawner).FindProperty("spawnPoints");
            for (int i = 0; i < list.arraySize && i < spots.childCount; i++)
            {
                var point = list.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                if (point == null) continue;
                Undo.RecordObject(point, "Move spawns to dock");
                point.SetPositionAndRotation(spots.GetChild(i).position, dock.transform.rotation);
                moved++;
            }
        }

        // The boat: moored beside the dock, bow out to sea, at its own current height.
        BoatDeck boat = Object.FindFirstObjectByType<BoatDeck>();
        if (boat != null && dock.MooringPoint != null)
        {
            Transform b = boat.transform;
            Undo.RecordObject(b, "Moor boat at dock");
            Vector3 p = dock.MooringPoint.position;
            b.SetPositionAndRotation(new Vector3(p.x, b.position.y, p.z), Quaternion.Euler(0f, dock.MooringPoint.eulerAngles.y, 0f));
            if (b.GetComponent<BoatMooring>() == null)
                Debug.LogWarning("[DockBuilder] The Boat has no BoatMooring yet: add it (Boat → Add Component → Boat Mooring), or it drifts off.", b);
        }
        EditorSceneManager.MarkSceneDirty(dock.gameObject.scene);
        Debug.Log($"[DockBuilder] Moved {moved} spawn point(s) onto the dock" + (boat != null ? " and moored the boat beside it." : "; no boat found."), dock);
    }

    // ==================================================================== helpers

    private static Transform Child(GameObject root, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root.transform, false);
        return t;
    }

    private static void Shape(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, bool solid)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        if (!solid) Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // The ground (an island terrain) below a point, or `fallback` over open water.
    private static float GroundBelow(Vector3 from, float fallback)
    {
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            Vector3 p = t.transform.position, s = t.terrainData.size;
            if (from.x >= p.x && from.x <= p.x + s.x && from.z >= p.z && from.z <= p.z + s.z)
                return p.y + t.SampleHeight(from);
        }
        return fallback;
    }

    private static Material Mat(string name, Color colour)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) { Directory.CreateDirectory(Folder); AssetDatabase.Refresh(); }
        string path = $"{Folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Smoothness", 0.1f);
        mat.enableInstancing = true;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static float SeaLevel()
    {
        Ocean ocean = Object.FindFirstObjectByType<Ocean>();
        return ocean != null ? ocean.SeaLevel : 0f;
    }
}
