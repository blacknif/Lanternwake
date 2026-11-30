// Lanternwake - LootBeachSetup
// Lanternwake → World → Add Loot Beach At Scene View: a LootBeach box where the middle of the Scene view looks (put it
// over an island's beaches), filled with the Shallows' washed-up loot: Glass Float and Bottle common, Pearl Clam
// uncommon, Compass rare, Crate and Barrel rare (heavy). Count 6; set it to 3 for Driftwood Harbour.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class LootBeachSetup
{
    private static readonly (string id, float weight)[] Loot =
    {
        ("GlassFloat", 4f), ("Bottle", 4f), ("PearlClam", 2f), ("Compass", 1f), ("Crate", 0.6f), ("Barrel", 0.6f),
    };

    [MenuItem("Lanternwake/World/Add Loot Beach At Scene View")]
    private static void AddLootBeach()
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) { EditorUtility.DisplayDialog("Loot Beach", "Open a Scene view first.", "OK"); return; }
        Physics.SyncTransforms();
        Ray ray = view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (!Physics.Raycast(ray, out RaycastHit hit, 3000f, ~0, QueryTriggerInteraction.Ignore))
        { EditorUtility.DisplayDialog("Loot Beach", "Point the middle of the Scene view at the island.", "OK"); return; }

        int n = Object.FindObjectsByType<LootBeach>(FindObjectsSortMode.None).Length + 1;
        var go = new GameObject($"LootBeach_{n}");
        Undo.RegisterCreatedObjectUndo(go, "Add Loot Beach");
        go.transform.position = hit.point;
        var beach = go.AddComponent<LootBeach>();

        var so = new SerializedObject(beach);
        SerializedProperty list = so.FindProperty("loot");
        list.arraySize = 0;
        var missing = new List<string>();
        foreach ((string id, float weight) in Loot)
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>($"Assets/Resources/Items/{id}.asset");
            if (item == null) { missing.Add(id); continue; }
            list.arraySize++;
            SerializedProperty e = list.GetArrayElementAtIndex(list.arraySize - 1);
            e.FindPropertyRelative("item").objectReferenceValue = item;
            e.FindPropertyRelative("weight").floatValue = weight;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        if (missing.Count > 0) Debug.LogWarning($"[LootBeach] Items not found (left out): {string.Join(", ", missing)}");

        Selection.activeGameObject = go;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log($"[LootBeach] {go.name} added (6 a day, box 150 × 150 m). Fit its Size over the island's beaches, then save.", go);
    }
}
