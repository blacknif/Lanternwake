// Lanternwake - ShopBuilder
// Lanternwake → Economy → Build Shop At Scene View: a walk-in placeholder shop (week 6) where the Scene view looks at
// the ground, its open front facing the Scene camera. Until the real building model arrives:
//   • 6 × 5 m room (cream walls, navy roof, 3 m wide opening), a 3 m porch in front, steps down to the ground, a
//     warm light inside, "HARBOUR STORE" over the door.
//   • Counter with the Shopkeeper behind it (the Keeper model in teal, idle; buys what you hold) and shelves on both
//     side walls.
//   • Goods (ShopOffer): Repair Patch 20 on the left shelf, Chart: Coral Steps 50 on the counter. More: duplicate an
//     offer, set Item/Location and Price, right-click ShopOffer → Refresh Display.
//   • A sell zone with its sign and bell on the porch (same as the dock's).
//   • Scene objects "CrewPurse" and "CrewChart" if missing; the Repair Hammer / Patch items if missing.
// The floor sits on the highest ground under the building, on a stone base that reaches below the lowest.
using FishNet.Object;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ShopBuilder
{
    private const float Width = 6f, Depth = 5f, WallHeight = 3f, Wall = 0.15f, Porch = 3f, Door = 3f;
    private const string KeeperModel = "Assets/Art/Characters/Keeper.vrm";
    private const string KeeperController = "Assets/Art/Characters/Keeper.controller";
    private const string KeeperCoat = "Assets/Art/Characters/Keeper_Coat_Tintable.png";
    private const string PatchItem = "Assets/Resources/Items/RepairPatch.asset";

    [MenuItem("Lanternwake/Economy/Build Shop At Scene View")]
    private static void Build()
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) { EditorUtility.DisplayDialog("Build Shop", "Open a Scene view and look at the spot first.", "OK"); return; }

        // Where the Scene view looks at the ground, front facing back at the Scene camera.
        Ray ray = view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 spot = Physics.Raycast(ray, out RaycastHit hit, 2000f) ? hit.point : view.pivot;
        Vector3 toCamera = view.camera.transform.position - spot;
        toCamera.y = 0f;
        Quaternion facing = toCamera.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCamera.normalized) : Quaternion.identity;

        // Floor height: the highest ground under the room and porch (so no terrain pokes through the floor).
        float sea = SeaLevel(), high = float.MinValue, low = float.MaxValue;
        for (float x = -Width * 0.5f; x <= Width * 0.5f + 0.01f; x += Width * 0.5f)
            for (float z = -Depth * 0.5f; z <= Depth * 0.5f + Porch + 0.01f; z += (Depth + Porch) / 4f)
            {
                float g = GroundBelow(spot + facing * new Vector3(x, 0f, z), sea);
                high = Mathf.Max(high, g);
                low = Mathf.Min(low, g);
            }
        if (high <= sea + 0.2f) Debug.LogWarning("[ShopBuilder] The spot is at or below sea level: put the shop on an island.");
        float floorY = Mathf.Max(high, sea + 0.3f) + 0.15f;

        var root = new GameObject("Shop");
        Undo.RegisterCreatedObjectUndo(root, "Build shop");
        root.transform.SetPositionAndRotation(new Vector3(spot.x, floorY, spot.z), facing);
        // Local space from here: y 0 = floor top, +z = out of the door.

        Material wood = EconomySetup.Mat("Dock_Wood_Mat", new Color32(0x9A, 0x70, 0x48, 0xFF));
        Material dark = EconomySetup.Mat("Dock_Post_Mat", new Color32(0x5E, 0x44, 0x30, 0xFF));
        Material wall = ShopOffer.ShopMaterial("Shop_Wall_Mat", new Color32(0xE9, 0xDF, 0xC9, 0xFF));
        Material roof = ShopOffer.ShopMaterial("Shop_Roof_Mat", new Color32(0x1D, 0x34, 0x48, 0xFF));
        Material stone = ShopOffer.ShopMaterial("Shop_Stone_Mat", new Color32(0x8A, 0x8F, 0x94, 0xFF));

        // ---- The building (static: drawn in one batch) ----
        Transform building = EconomySetup.Child(root.transform, "Building");
        float hw = Width * 0.5f, hd = Depth * 0.5f, porchMid = (Depth + Porch) * 0.5f - hd;   // floor runs z -hd .. hd + Porch
        float baseDepth = floorY - Mathf.Min(low, floorY) + 0.6f;
        Part(building, new Vector3(0f, -0.1f, porchMid), new Vector3(Width, 0.2f, Depth + Porch), wood);                       // floor + porch
        Part(building, new Vector3(0f, -0.2f - baseDepth * 0.5f, porchMid), new Vector3(Width + 0.1f, baseDepth, Depth + Porch + 0.1f), stone);
        Part(building, new Vector3(0f, WallHeight * 0.5f, -hd + Wall * 0.5f), new Vector3(Width, WallHeight, Wall), wall);     // back
        Part(building, new Vector3(-hw + Wall * 0.5f, WallHeight * 0.5f, 0f), new Vector3(Wall, WallHeight, Depth), wall);    // left
        Part(building, new Vector3(hw - Wall * 0.5f, WallHeight * 0.5f, 0f), new Vector3(Wall, WallHeight, Depth), wall);     // right
        float side = (Width - Door) * 0.5f;
        Part(building, new Vector3(-hw + side * 0.5f, WallHeight * 0.5f, hd - Wall * 0.5f), new Vector3(side, WallHeight, Wall), wall);   // front, left of the door
        Part(building, new Vector3(hw - side * 0.5f, WallHeight * 0.5f, hd - Wall * 0.5f), new Vector3(side, WallHeight, Wall), wall);    // front, right of the door
        Part(building, new Vector3(0f, WallHeight - 0.3f, hd - Wall * 0.5f), new Vector3(Door, 0.6f, Wall), wall);                        // over the door
        Part(building, new Vector3(0f, WallHeight + 0.08f, 0.7f), new Vector3(Width + 0.6f, 0.16f, Depth + 1.9f), roof);                  // roof, shading the porch
        // Counter (shopkeeper behind it) and shelves on both side walls.
        Part(building, new Vector3(0f, 0.5f, -0.9f), new Vector3(3f, 1f, 0.6f), wood);
        Part(building, new Vector3(0f, 1.03f, -0.9f), new Vector3(3.1f, 0.06f, 0.7f), dark);
        foreach (float sx in new[] { -1f, 1f })
            foreach (float y in new[] { 0.9f, 1.55f })
                Part(building, new Vector3(sx * (hw - Wall - 0.22f), y, 0.3f), new Vector3(0.45f, 0.05f, 2.6f), dark);
        Part(building, new Vector3(0f, 1.6f, -hd + Wall + 0.18f), new Vector3(3f, 0.05f, 0.35f), dark);   // shelf behind the counter
        // Steps from the porch's front edge down to the ground.
        float groundFront = GroundBelow(root.transform.TransformPoint(new Vector3(0f, 0f, hd + Porch + 0.3f)), sea) - floorY;
        float stepTop = 0f, stepZ = hd + Porch;
        for (int i = 0; i < 12 && stepTop - 0.2f > groundFront - 0.05f; i++)
        {
            stepTop -= 0.2f;
            Part(building, new Vector3(0f, stepTop - 0.1f, stepZ + 0.175f), new Vector3(2f, 0.2f, 0.35f), wood);
            stepZ += 0.35f;
        }
        foreach (Transform t in building.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

        // Name over the door, and a warm light inside (so it reads at dusk and in the fog).
        var nameText = Text(root.transform, "ShopName", new Vector3(0f, WallHeight - 0.3f, hd + 0.01f), new Vector2(2.8f, 0.5f), 1.6f, 4f);
        nameText.text = "<b>HARBOUR STORE</b>";
        var lamp = new GameObject("Lamp").AddComponent<Light>();
        lamp.transform.SetParent(root.transform, false);
        lamp.transform.localPosition = new Vector3(0f, WallHeight - 0.4f, 0f);
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.8f, 0.55f);
        lamp.range = 8f;
        lamp.intensity = 1.5f;
        lamp.shadows = LightShadows.None;

        // ---- Network: the shop itself, the crew's purse and chart ----
        var net = new GameObject("ShopNet");
        net.transform.SetParent(root.transform, false);
        net.AddComponent<NetworkObject>();
        Shop shop = net.AddComponent<Shop>();
        Transform drop = EconomySetup.Child(root.transform, "CounterDrop");
        drop.localPosition = new Vector3(-0.8f, 1.25f, -0.85f);
        var shopSo = new SerializedObject(shop);
        shopSo.FindProperty("building").objectReferenceValue = root.transform;
        shopSo.FindProperty("counterDrop").objectReferenceValue = drop;
        shopSo.ApplyModifiedPropertiesWithoutUndo();
        bool madePurse = EconomySetup.EnsureNetworkSingleton<CrewPurse>("CrewPurse", root.scene);
        bool madeChart = EconomySetup.EnsureNetworkSingleton<CrewChart>("CrewChart", root.scene);

        // ---- Shopkeeper ----
        string keeperNote = MakeShopkeeper(root.transform, new Vector3(0f, 0f, -1.8f));

        // ---- Goods ----
        var patch = AssetDatabase.LoadAssetAtPath<ItemData>(PatchItem);
        if (patch == null) { ItemTools.CreateWeek6Items(); patch = AssetDatabase.LoadAssetAtPath<ItemData>(PatchItem); }
        Offer(root.transform, "Offer RepairPatch", new Vector3(-(hw - Wall - 0.22f), 0.925f, 0.3f), Quaternion.Euler(0f, 90f, 0f),
              patch, null, 20, "Seals one leak instantly");
        Offer(root.transform, "Offer Chart CoralSteps", new Vector3(1f, 1.06f, -0.85f), Quaternion.identity,
              null, "Coral Steps", 50, "Adds it to the radar");

        // ---- Sell zone on the porch, left of the path to the door ----
        EconomySetup.BuildSellZone(root.transform, new Vector3(-1.8f, 0f, hd + 1.3f), Quaternion.identity, 2f, 2f, outerSide: -1f);

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[ShopBuilder] Shop built" + (madePurse ? ", CrewPurse created" : "") + (madeChart ? ", CrewChart created" : "") +
                  $". {keeperNote} Move the whole 'Shop' object if needed (then check the steps reach the ground). Press Ctrl+S.", root);
    }

    // The Keeper model behind the counter, in teal, standing idle; a capsule to look at (and not walk through).
    private static string MakeShopkeeper(Transform parent, Vector3 localPos)
    {
        var keeperGo = new GameObject("Shopkeeper");
        keeperGo.transform.SetParent(parent, false);
        keeperGo.transform.localPosition = localPos;   // faces +z: out over the counter
        var capsule = keeperGo.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 0.8f, 0f);
        capsule.height = 1.6f;
        capsule.radius = 0.3f;
        Shopkeeper keeper = keeperGo.AddComponent<Shopkeeper>();
        TextMeshPro speech = Text(keeperGo.transform, "Speech", new Vector3(0f, 1.95f, 0f), new Vector2(1.6f, 0.4f), 0.5f, 1.4f);
        speech.text = "";

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(KeeperModel);
        string note;
        Animator animator = null;
        KeeperLook look = null;
        if (model != null)
        {
            var body = (GameObject)PrefabUtility.InstantiatePrefab(model, keeperGo.transform);
            body.name = "Model";
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            animator = body.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(KeeperController);
                animator.applyRootMotion = false;
            }
            look = body.GetComponent<KeeperLook>();
            if (look == null) look = body.AddComponent<KeeperLook>();
            var lookSo = new SerializedObject(look);
            lookSo.FindProperty("coatTintable").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture>(KeeperCoat);
            lookSo.ApplyModifiedPropertiesWithoutUndo();
            if (body.GetComponent<KeeperFace>() == null) body.AddComponent<KeeperFace>();   // blinks
            note = "Shopkeeper uses the Keeper model.";
        }
        else note = $"{KeeperModel} not found: the shopkeeper is only a capsule.";

        var so = new SerializedObject(keeper);
        so.FindProperty("animator").objectReferenceValue = animator;
        so.FindProperty("look").objectReferenceValue = look;
        so.FindProperty("speech").objectReferenceValue = speech;
        so.ApplyModifiedPropertiesWithoutUndo();
        return note;
    }

    private static void Offer(Transform parent, string name, Vector3 localPos, Quaternion localRot, ItemData item, string location, int price, string description)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.AddComponent<BoxCollider>();
        ShopOffer offer = go.AddComponent<ShopOffer>();
        var so = new SerializedObject(offer);
        so.FindProperty("item").objectReferenceValue = item;
        so.FindProperty("location").stringValue = location ?? "";
        so.FindProperty("price").intValue = price;
        so.FindProperty("description").stringValue = description;
        so.ApplyModifiedPropertiesWithoutUndo();
        offer.RefreshDisplay();
    }

    private static void Part(Transform parent, Vector3 localPos, Vector3 size, Material mat) =>
        EconomySetup.Shape(parent, PrimitiveType.Cube, localPos, size, mat, true);

    // A TextMeshPro facing out along the parent's +z (it reads right when its own forward points away from you).
    private static TextMeshPro Text(Transform parent, string name, Vector3 localPos, Vector2 size, float minSize, float maxSize)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var t = go.AddComponent<TextMeshPro>();
        WorldFonts.Use(t);
        t.rectTransform.sizeDelta = size;
        t.alignment = TextAlignmentOptions.Center;
        t.enableAutoSizing = true;
        t.fontSizeMin = minSize;
        t.fontSizeMax = maxSize;
        t.color = new Color32(0xF4, 0xEF, 0xE4, 0xFF);
        t.outlineWidth = 0.25f;
        t.outlineColor = new Color32(0x0F, 0x1B, 0x26, 0xFF);
        return t;
    }

    // The island ground below a point, or `fallback` over open water.
    private static float GroundBelow(Vector3 at, float fallback)
    {
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            Vector3 p = t.transform.position, s = t.terrainData.size;
            if (at.x >= p.x && at.x <= p.x + s.x && at.z >= p.z && at.z <= p.z + s.z) return p.y + t.SampleHeight(at);
        }
        return fallback;
    }

    private static float SeaLevel()
    {
        Ocean ocean = Object.FindAnyObjectByType<Ocean>();
        return ocean != null ? ocean.SeaLevel : 0f;
    }
}
