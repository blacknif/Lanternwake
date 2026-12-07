// Lanternwake - RequestBoardSetup
// Lanternwake → Economy → Add Shop Request Board: the scene object "ShopRequests" (NetworkObject + ShopRequests, its
// pool filled with what the Shallows has: Glass Float, Bottle, Pearl Clam, Eel Fang, Crab Claw up to 2, Compass 1) and
// the order board on the Harbour Store's front wall, right of the door (the upgrade cards are left of it).
// Safe to run again: it fills in what's missing and puts the board back in its spot.
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RequestBoardSetup
{
    private static readonly (string id, int max)[] Pool =
    {
        ("GlassFloat", 2), ("Bottle", 2), ("PearlClam", 2), ("Compass", 1), ("EelFang", 2), ("CrabClaw", 2),
    };

    [MenuItem("Lanternwake/Economy/Add Shop Request Board")]
    private static void Add()
    {
        Shop shop = Object.FindAnyObjectByType<Shop>(FindObjectsInactive.Include);
        Transform store = shop != null ? shop.transform.parent : null;
        if (store == null) { EditorUtility.DisplayDialog("Request Board", "No shop in the open scene.", "OK"); return; }
        var notes = new System.Collections.Generic.List<string>();

        ShopRequests requests = Object.FindAnyObjectByType<ShopRequests>(FindObjectsInactive.Include);
        if (requests == null)
        {
            var go = new GameObject("ShopRequests");
            Undo.RegisterCreatedObjectUndo(go, "Add Shop Request Board");
            go.AddComponent<NetworkObject>();
            requests = go.AddComponent<ShopRequests>();
            notes.Add("made ShopRequests");
        }
        var so = new SerializedObject(requests);
        SerializedProperty list = so.FindProperty("pool");
        if (list.arraySize == 0)
        {
            foreach ((string id, int max) in Pool)
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemData>($"Assets/Resources/Items/{id}.asset");
                if (item == null) { notes.Add($"item {id} not found (left out)"); continue; }
                list.arraySize++;
                SerializedProperty e = list.GetArrayElementAtIndex(list.arraySize - 1);
                e.FindPropertyRelative("item").objectReferenceValue = item;
                e.FindPropertyRelative("maxCount").intValue = max;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            notes.Add($"{list.arraySize} items in its pool");
        }

        // Front wall inner face at z 2.35; right of the door = x 1.22 (door edge) .. 2.48 (side wall).
        Transform board = store.Find("Request Board");
        if (board == null)
        {
            var go = new GameObject("Request Board");
            Undo.RegisterCreatedObjectUndo(go, "Add Shop Request Board");
            go.transform.SetParent(store, false);
            board = go.transform;
            GameObject back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "Back";
            back.transform.SetParent(board, false);
            back.transform.localPosition = new Vector3(0f, 0f, -0.012f);
            back.transform.localScale = new Vector3(0.62f, 0.5f, 0.02f);
            back.GetComponent<Renderer>().sharedMaterial = BoardMaterial();
            Object.DestroyImmediate(back.GetComponent<Collider>());   // flat on the wall: nothing to bump into
            go.AddComponent<RequestBoardSign>();
            notes.Add("board on the wall right of the door");
        }
        Undo.RecordObject(board, "Add Shop Request Board");
        board.localPosition = new Vector3(1.85f, 1.35f, 2.33f);
        board.localRotation = Quaternion.Euler(0f, 180f, 0f);   // facing into the room, like the upgrade cards

        EditorSceneManager.MarkSceneDirty(store.gameObject.scene);
        Selection.activeGameObject = board.gameObject;
        Debug.Log("[RequestBoard] " + (notes.Count > 0 ? string.Join(", ", notes) : "already set up, board put back in its spot") + ". Press Ctrl+S.", board);
    }

    private static Material BoardMaterial()
    {
        const string folder = "Assets/Art/World/Placeholders", path = folder + "/RequestBoard_Wood.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        if (!AssetDatabase.IsValidFolder(folder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art/World")) AssetDatabase.CreateFolder("Assets/Art", "World");
            AssetDatabase.CreateFolder("Assets/Art/World", "Placeholders");
        }
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", new Color(0.45f, 0.32f, 0.22f));
        mat.SetFloat("_Smoothness", 0.1f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
