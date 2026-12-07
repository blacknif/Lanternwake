// Lanternwake - NightDangerSetup
// Lanternwake → World → Add Night Danger To Points Of Interest: at the four key places (Saltjaw Wreck, Pearl Shoals,
// Drift Line, Eel Hollow) up to 2 extra eels come at night (a night-only eel spawner, or Eel Hollow's own spawner gets
// Night Extra 2), and 1 rarer item (Compass or Pearl Clam) washes up when full night falls. Gull Wreck and the harbour
// stay safe. Safe to run again.
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class NightDangerSetup
{
    private static readonly string[] Places = { "Saltjaw Wreck", "Pearl Shoals", "Drift Line", "Eel Hollow" };

    [MenuItem("Lanternwake/World/Add Night Danger To Points Of Interest")]
    private static void Add()
    {
        GameObject root = GameObject.Find("Points Of Interest");
        if (root == null) { EditorUtility.DisplayDialog("Night", "Run Lanternwake → World → Add Shallows Points Of Interest first.", "OK"); return; }
        var eel = AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/Prefabs/Creatures/Eel.prefab");
        var compass = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Resources/Items/Compass.asset");
        var clam = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Resources/Items/PearlClam.asset");
        var notes = new System.Collections.Generic.List<string>();

        foreach (string name in Places)
        {
            Transform place = root.transform.Find(name);
            if (place == null) { notes.Add($"NO '{name}'"); continue; }

            // Night eels: Eel Hollow's own spawner, or a night-only one (0 by day).
            CreatureSpawner spawner = place.Find("EelSpawner_Hollow")?.GetComponent<CreatureSpawner>();
            string nightName = "EelSpawner_Night_" + name.Replace(" ", "");
            if (spawner == null) spawner = place.Find(nightName)?.GetComponent<CreatureSpawner>();
            if (spawner == null)
            {
                if (eel == null) { notes.Add("NO Eel prefab"); continue; }
                var go = new GameObject(nightName);   // its save id
                Undo.RegisterCreatedObjectUndo(go, "Add Night Danger");
                go.transform.SetParent(place, false);
                spawner = go.AddComponent<CreatureSpawner>();
                var s = new SerializedObject(spawner);
                s.FindProperty("prefab").objectReferenceValue = eel;
                s.FindProperty("ground").enumValueIndex = (int)CreatureSpawner.Ground.Water;
                s.FindProperty("count").intValue = 0;
                s.FindProperty("size").vector3Value = new Vector3(90f, 20f, 90f);
                s.ApplyModifiedPropertiesWithoutUndo();
            }
            var so = new SerializedObject(spawner);
            so.FindProperty("nightExtra").intValue = 2;
            so.ApplyModifiedProperties();

            // The night bonus find.
            LootBeach loot = place.GetComponentInChildren<LootBeach>();
            if (loot == null) { notes.Add($"no loot box at {name}"); continue; }
            var lo = new SerializedObject(loot);
            lo.FindProperty("nightCount").intValue = 1;
            SerializedProperty list = lo.FindProperty("nightLoot");
            list.arraySize = 0;
            foreach (ItemData item in new[] { compass, clam })
            {
                if (item == null) continue;
                list.arraySize++;
                SerializedProperty e = list.GetArrayElementAtIndex(list.arraySize - 1);
                e.FindPropertyRelative("item").objectReferenceValue = item;
                e.FindPropertyRelative("weight").floatValue = 1f;
            }
            lo.ApplyModifiedProperties();
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[Night] Night eels (+2) and a night find at Saltjaw Wreck, Pearl Shoals, Drift Line, Eel Hollow" +
                  (notes.Count > 0 ? "; " + string.Join(", ", notes) : "") + ". Press Ctrl+S.", root);
    }
}
