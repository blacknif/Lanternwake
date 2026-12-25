// Lanternwake - WeaponPrefabFolders
// Keeps the weapon prefabs sorted, out of the long Items folder: Assets/Prefabs/Weapons/Guns, Blades and Harpoon.
// Lanternwake → Combat → Sort Weapon Prefabs moves them there. Unity does the moving, so everything that uses them (items,
// shops, scenes) still finds them. Safe to run again. ItemTools asks here too, so a remade weapon lands in the same place.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class WeaponPrefabFolders
{
    private const string Items = "Assets/Prefabs/Items", Weapons = "Assets/Prefabs/Weapons";

    // A new weapon: add it here.
    private static readonly Dictionary<string, string> kinds = new Dictionary<string, string>
    {
        { "Revolver", "Guns" }, { "CoachShotgun", "Guns" }, { "LeverRifle", "Guns" },
        { "Knife", "Blades" }, { "Cutlass", "Blades" }, { "BoardingAxe", "Blades" },
        { "HarpoonGun", "Harpoon" },
    };

    /// <summary>The folder this item's prefabs belong in (made if it isn't there): its weapon folder, or Items.</summary>
    public static string For(string itemName)
    {
        if (!kinds.TryGetValue(itemName, out string kind)) return Items;
        if (!AssetDatabase.IsValidFolder(Weapons)) AssetDatabase.CreateFolder("Assets/Prefabs", "Weapons");
        string folder = Weapons + "/" + kind;
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Weapons, kind);
        return folder;
    }

    [MenuItem("Lanternwake/Combat/Sort Weapon Prefabs")]
    private static void Sort()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[WeaponPrefabFolders] Stop playing first."); return; }
        int moved = 0;
        foreach (string item in kinds.Keys)
            foreach (string file in new[] { item + ".prefab", item + "_Held.prefab" })
            {
                string from = Items + "/" + file;
                if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(from, AssetPathToGUIDOptions.OnlyExistingAssets))) continue;   // already sorted
                string problem = AssetDatabase.MoveAsset(from, For(item) + "/" + file);
                if (string.IsNullOrEmpty(problem)) moved++;
                else Debug.LogError($"[WeaponPrefabFolders] {file} wasn't moved: {problem}");
            }
        AssetDatabase.SaveAssets();
        Debug.Log($"[WeaponPrefabFolders] Moved {moved} weapon prefabs into {Weapons}.");
    }
}
