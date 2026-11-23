// Lanternwake - PlayerHealthSetup
// Lanternwake → Player → Add Health To Player: puts PlayerHealth (breath, heart, downed and revive) on the Player prefab
// (Assets/Prefabs/Base Player.prefab), so you don't have to find it in the prefab yourself. Safe to run again.
using UnityEditor;
using UnityEngine;

public static class PlayerHealthSetup
{
    private const string PrefabPath = "Assets/Prefabs/Base Player.prefab";

    [MenuItem("Lanternwake/Player/Add Health To Player")]
    private static void Add()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            EditorUtility.DisplayDialog("Add Health", $"No player prefab at {PrefabPath}.", "OK");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (root.GetComponent<PlayerHealth>() != null)
            {
                Debug.Log("[PlayerHealthSetup] The Player already has PlayerHealth: nothing to do.");
                return;
            }
            root.AddComponent<PlayerHealth>();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[PlayerHealthSetup] PlayerHealth added to the Player prefab. Next: Lanternwake → Art → Set Up Keeper Animations (adds the downed pose).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
