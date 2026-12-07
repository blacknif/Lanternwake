// Lanternwake - SummoningSetup
// Lanternwake → Combat → Set Up Snapjaw Summoning: the four key items (Create Key Items), each one's home spot at its
// point of interest (Old Anchor → Saltjaw Wreck, Great Pearl → Pearl Shoals, Ship's Wheel → Drift Line, floating,
// Old Tooth → Eel Hollow), and the scene object "SnapjawSummoning" (NetworkObject + SnapjawSummoning) wired to Old
// Snapjaw. Needs Old Snapjaw with his 4 coral pillars and the Points Of Interest. Safe to run again.
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SummoningSetup
{
    // Key index → (place, spot offset from the place's middle; y ignored: on the sand, or on the water for the wheel).
    private static readonly (string place, Vector3 offset, bool onWater)[] Homes =
    {
        ("Saltjaw Wreck", new Vector3(9f, 0f, -9f), false),
        ("Pearl Shoals", new Vector3(4f, 0f, 5f), false),
        ("Drift Line", new Vector3(0f, 0f, 0f), true),
        ("Eel Hollow", new Vector3(1.5f, 0f, 1.5f), false),
    };

    [MenuItem("Lanternwake/Combat/Set Up Snapjaw Summoning")]
    private static void SetUp()
    {
        SnapjawBoss boss = Object.FindAnyObjectByType<SnapjawBoss>(FindObjectsInactive.Include);
        if (boss == null) { EditorUtility.DisplayDialog("Summoning", "No Old Snapjaw in the open scene.", "OK"); return; }
        if (boss.Pillars.Count < SummonState.Pillars)
        { EditorUtility.DisplayDialog("Summoning", "Old Snapjaw needs his 4 coral pillars first (Lanternwake → Combat → Add Coral Pillars Round Old Snapjaw).", "OK"); return; }
        GameObject places = GameObject.Find("Points Of Interest");
        if (places == null) { EditorUtility.DisplayDialog("Summoning", "Run Lanternwake → World → Add Shallows Points Of Interest first.", "OK"); return; }

        ItemData[] keys = ItemTools.CreateKeyItems();
        Ocean ocean = Object.FindAnyObjectByType<Ocean>();
        float sea = ocean != null ? ocean.SeaLevel : 0f;
        Physics.SyncTransforms();

        var homes = new Transform[SummonState.Pillars];
        var notes = new System.Collections.Generic.List<string>();
        for (int k = 0; k < Homes.Length; k++)
        {
            Transform place = places.transform.Find(Homes[k].place);
            if (place == null) { notes.Add($"NO '{Homes[k].place}' (key {k + 1} has no home)"); continue; }
            Transform spot = place.Find("KeySpot");
            if (spot == null)
            {
                var go = new GameObject("KeySpot");
                Undo.RegisterCreatedObjectUndo(go, "Set Up Snapjaw Summoning");
                go.transform.SetParent(place, false);
                spot = go.transform;
            }
            Vector3 at = place.position + Homes[k].offset;
            at.y = Homes[k].onWater ? sea : SandTop(at, sea);
            Undo.RecordObject(spot, "Set Up Snapjaw Summoning");
            spot.position = at;
            homes[k] = spot;
        }

        SnapjawSummoning summoning = Object.FindAnyObjectByType<SnapjawSummoning>(FindObjectsInactive.Include);
        if (summoning == null)
        {
            var go = new GameObject("SnapjawSummoning");
            Undo.RegisterCreatedObjectUndo(go, "Set Up Snapjaw Summoning");
            go.AddComponent<NetworkObject>();
            summoning = go.AddComponent<SnapjawSummoning>();
            notes.Add("made SnapjawSummoning");
        }
        var so = new SerializedObject(summoning);
        so.FindProperty("boss").objectReferenceValue = boss;
        SerializedProperty keyList = so.FindProperty("keys"), homeList = so.FindProperty("keyHomes");
        keyList.arraySize = homeList.arraySize = SummonState.Pillars;
        for (int i = 0; i < SummonState.Pillars; i++)
        {
            keyList.GetArrayElementAtIndex(i).objectReferenceValue = keys[i];
            homeList.GetArrayElementAtIndex(i).objectReferenceValue = homes[i];
        }
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(boss.gameObject.scene);
        Selection.activeGameObject = summoning.gameObject;
        Debug.Log("[Summoning] Set up: 4 key items, their spots (Saltjaw Wreck, Pearl Shoals, Drift Line, Eel Hollow)" +
                  (notes.Count > 0 ? ", " + string.Join(", ", notes) : "") + ". Press Ctrl+S.", summoning);
    }

    // The sand under a spot (an islet's top), or 0.9 m above the sea if there's none.
    private static float SandTop(Vector3 at, float sea)
    {
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(at.x, sea + 50f, at.z), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.name == "Islet") return hit.point.y;
        return sea + 0.9f;
    }
}
