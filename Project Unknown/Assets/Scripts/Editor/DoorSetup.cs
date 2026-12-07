// Lanternwake - DoorSetup
// Lanternwake → World → Add Doors To Structures: puts a Door on every door child (named "Door" or "... Door") of the
// structure prefabs in Assets/Prefabs/Structures, with a collider fitted to it if it has none (you look at it to
// open it, and it blocks while shut), and makes the scene's "Doors" object (DoorSync) if it's missing. Changing the
// prefabs means every structure placed later has working doors too. Safe to run again.
using System.Collections.Generic;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DoorSetup
{
    private const string Folder = "Assets/Prefabs/Structures";

    [MenuItem("Lanternwake/World/Add Doors To Structures")]
    private static void Add()
    {
        var notes = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            int doors = 0, added = 0;
            try
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t == root.transform || !(t.name == "Door" || t.name.EndsWith(" Door"))) continue;
                    doors++;
                    if (t.GetComponent<Collider>() == null)
                    {
                        if (t.GetComponent<MeshFilter>() == null) { notes.Add($"{name}: '{t.name}' has no mesh, skipped"); continue; }
                        t.gameObject.AddComponent<BoxCollider>();   // sizes itself to the mesh
                    }
                    if (t.GetComponent<Door>() == null) { t.gameObject.AddComponent<Door>(); added++; }
                }
                if (added > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            notes.Add(doors == 0 ? $"{name}: no door" : $"{name}: {(added > 0 ? "door added" : "already done")}");
        }

        DoorSync sync = Object.FindAnyObjectByType<DoorSync>(FindObjectsInactive.Include);
        if (sync == null)
        {
            var go = new GameObject("Doors");
            Undo.RegisterCreatedObjectUndo(go, "Add Doors");
            go.AddComponent<NetworkObject>();
            go.AddComponent<DoorSync>();
            EditorSceneManager.MarkSceneDirty(go.scene);
            notes.Add("made the scene's Doors object");
        }
        Debug.Log("[Doors] " + string.Join("; ", notes) + ". Press Ctrl+S.");
    }
}
