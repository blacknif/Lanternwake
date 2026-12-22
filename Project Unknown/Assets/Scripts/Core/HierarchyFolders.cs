// Lanternwake - HierarchyFolders
// Keeps the Hierarchy tidy during play (Jovan, 21 Dec): things made at runtime (creatures, items) go into folders such
// as Creatures/Eel or Items/Bottle on every PC instead of lying loose at the top. The folders sit at the world's centre,
// unturned and unscaled, so a thing's position inside one is its world position: nothing moves, and every PC sees it in
// the same place. Looks only (FishNet doesn't mind a parent without a NetworkObject).
using System.Collections.Generic;
using UnityEngine;

public static class HierarchyFolders
{
    private static readonly Dictionary<string, Transform> folders = new Dictionary<string, Transform>();

    // Play Mode starts without a domain reload in this project, so forget the last session's folders.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => folders.Clear();

    /// <summary>Puts t into group/kind (made if missing), keeping where it is. "Eel(Clone)" becomes "Eel".</summary>
    public static void Put(Transform t, string group, string kind)
    {
        kind = kind.Replace("(Clone)", "").Trim();
        string key = group + "/" + kind;
        if (!folders.TryGetValue(key, out Transform folder) || folder == null)
        {
            if (!folders.TryGetValue(group, out Transform root) || root == null)
            {
                root = new GameObject(group).transform;
                folders[group] = root;
            }
            folder = new GameObject(kind).transform;
            folder.SetParent(root, false);
            folders[key] = folder;
        }
        t.SetParent(folder, true);
    }
}
