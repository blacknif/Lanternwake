// Lanternwake - ShopBuilder
// Lanternwake → Economy → Build Shop At Scene View: a walk-in placeholder shop (week 6) where the Scene view looks at
// the ground, its open front facing the Scene camera. Until the real building model arrives:
//   • 6 × 5 m room (cream walls, navy roof, 3 m wide opening), a 3 m porch in front, steps down to the ground, a
//     warm light inside, "HARBOUR STORE" over the door.
//   • Counter with the Shopkeeper behind it (the Keeper model in teal, idle; buys what you hold) and shelves on both
//     side walls.
//   • Goods (ShopOffer): Lanternwake → Economy → Restock Harbour Store fills the shelves (every tool + the Coral Steps chart). More: duplicate an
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

    // ==================================================================== the kit (24 Nov)
    // Lanternwake → Economy → Rebuild Shop With Kit: the shop keeps its place, its network object, shopkeeper, goods,
    // lamp and porch sell zone; the placeholder "Building" is swapped for the Batch 4 models, as a 6 x 6 m room (the
    // front stays on its line, the back moves 1 m out): ShopFront (2.4 x 1.94 m doorway), two ShopWall panels on each
    // other side, ShopRoof, ShopCounter, a ShopShelf on the back and both side walls, DockSection floor and porch,
    // DockSteps down from the porch (with a walkable ramp under them), on a stone base. Walls are solid except the door.
    // Measured in Blender: wall panels 0.52 m thick (plaster -0.33..+0.19 from their middle, outside = model +Z, the
    // shutters beyond), front 0.3 m with its blank sign board 2.0-3.0 m up and 0.19 m proud, shelves 0.67 m deep with
    // their middle shelf at 1.08 m, counter top 1.02 m, roof eaves 0.09 m above its base.
    private const string Kit = "Assets/Art/World/Shop/", DockKit = "Assets/Art/World/Dock/";
    private const float KitBack = -3.5f, KitFront = 2.5f, KitPorchEnd = 5.5f, KitHalf = 3f;

    [MenuItem("Lanternwake/Economy/Rebuild Shop With Kit")]
    private static void RebuildWithKit()
    {
        Shop shop = Object.FindAnyObjectByType<Shop>(FindObjectsInactive.Include);
        Transform root = shop != null ? shop.transform.parent : null;
        GameObject front = M(Kit + "ShopFront.fbx"), wallPanel = M(Kit + "ShopWall.fbx"), roofModel = M(Kit + "ShopRoof.fbx"),
                   counter = M(Kit + "ShopCounter.fbx"), shelf = M(Kit + "ShopShelf.fbx"),
                   floor = M(DockKit + "DockSection.fbx"), steps = M(DockKit + "DockSteps.fbx");
        if (root == null) { EditorUtility.DisplayDialog("Rebuild Shop", "No shop in the open scene (Build Shop At Scene View makes one).", "OK"); return; }
        if (front == null || wallPanel == null || roofModel == null || counter == null || shelf == null || floor == null || steps == null)
        {
            EditorUtility.DisplayDialog("Rebuild Shop", "Shop models not found. Run Lanternwake → Art → Set Up Week 6 Props first.", "OK");
            return;
        }
        Transform old = root.Find("Building");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        Transform b = EconomySetup.Child(root, "Building");
        Undo.RegisterCreatedObjectUndo(b.gameObject, "Rebuild shop");

        // Stone base down to the lowest ground under the room and porch, and the walkable floor on top.
        float sea = SeaLevel(), low = float.MaxValue;
        for (float x = -KitHalf; x <= KitHalf + 0.01f; x += KitHalf)
            for (float z = KitBack; z <= KitPorchEnd + 0.01f; z += (KitPorchEnd - KitBack) / 4f)
                low = Mathf.Min(low, GroundBelow(root.TransformPoint(new Vector3(x, 0f, z)), sea) - root.position.y);
        float baseDepth = Mathf.Max(0.5f, -low + 0.6f), midZ = (KitBack + KitPorchEnd) * 0.5f, len = KitPorchEnd - KitBack;
        Part(b, new Vector3(0f, -0.2f - baseDepth * 0.5f, midZ), new Vector3(KitHalf * 2f + 0.1f, baseDepth, len + 0.1f),
             ShopOffer.ShopMaterial("Shop_Stone_Mat", new Color32(0x8A, 0x8F, 0x94, 0xFF)));
        var floorBox = EconomySetup.Child(b, "Floor").gameObject.AddComponent<BoxCollider>();
        floorBox.center = new Vector3(0f, -0.1f, midZ);
        floorBox.size = new Vector3(KitHalf * 2f, 0.2f, len);
        foreach (float z in new[] { -2f, 1f, 4f })
            foreach (float x in new[] { -1.5f, 1.5f })
                K(floor, b, new Vector3(x, 0f, z), 0f).transform.localScale = new Vector3(3f / 2.715f, 1f, 1f);

        // Walls: the front on its line; two panels down each side and across the back, plaster on the room's edge.
        GameObject f = K(front, b, new Vector3(0f, 0f, KitFront), 0f);
        Solid(f, new Vector3(-2.11f, 1.5f, 0f), new Vector3(1.78f, 3f, 0.3f));      // left of the door
        Solid(f, new Vector3(2.11f, 1.5f, 0f), new Vector3(1.78f, 3f, 0.3f));       // right of the door
        Solid(f, new Vector3(0f, 2.47f, 0f), new Vector3(2.44f, 1.06f, 0.3f));      // over it
        foreach (float z in new[] { 1f, -2f })
        {
            Solid(K(wallPanel, b, new Vector3(-KitHalf + 0.19f, 0f, z), -90f), new Vector3(0f, 1.5f, -0.07f), new Vector3(3f, 3f, 0.52f));
            Solid(K(wallPanel, b, new Vector3(KitHalf - 0.19f, 0f, z), 90f), new Vector3(0f, 1.5f, -0.07f), new Vector3(3f, 3f, 0.52f));
        }
        foreach (float x in new[] { -1.5f, 1.5f })
            Solid(K(wallPanel, b, new Vector3(x, 0f, KitBack + 0.19f), 180f), new Vector3(0f, 1.5f, -0.07f), new Vector3(3f, 3f, 0.52f));
        K(roofModel, b, new Vector3(0f, 2.95f, (KitBack + KitFront) * 0.5f), 0f);

        // Counter (customers in front, the shopkeeper behind) and shelves against the back and side walls.
        Solid(K(counter, b, new Vector3(0f, 0f, -0.9f), 0f), new Vector3(0f, 0.51f, 0f), new Vector3(3f, 1.02f, 0.92f));
        float inner = KitHalf - 0.52f;   // the side walls' inner face
        Solid(K(shelf, b, new Vector3(0f, 0f, KitBack + 0.52f + 0.337f), 0f), new Vector3(0f, 1.245f, 0f), new Vector3(2.6f, 2.49f, 0.67f));
        Solid(K(shelf, b, new Vector3(-inner + 0.337f, 0f, 0.3f), 90f), new Vector3(0f, 1.245f, 0f), new Vector3(2.6f, 2.49f, 0.67f));
        Solid(K(shelf, b, new Vector3(inner - 0.337f, 0f, 0.3f), -90f), new Vector3(0f, 1.245f, 0f), new Vector3(2.6f, 2.49f, 0.67f));

        // Steps down from the porch, and a ramp under them to the ground in front (32 degrees, like the docks).
        K(steps, b, new Vector3(0f, -1.259f, KitPorchEnd + 1f), 0f);
        float ground = GroundBelow(root.TransformPoint(new Vector3(0f, 0f, KitPorchEnd + 1.5f)), sea) - root.position.y;
        float drop = Mathf.Max(0.3f, -ground + 0.1f), slope = Mathf.Atan2(1.259f, 2f), run = drop / Mathf.Tan(slope);
        var ramp = EconomySetup.Child(b, "StepsRamp");
        ramp.localRotation = Quaternion.Euler(slope * Mathf.Rad2Deg, 0f, 0f);
        ramp.localPosition = new Vector3(0f, -drop * 0.5f, KitPorchEnd + run * 0.5f) - ramp.localRotation * Vector3.up * 0.05f;
        ramp.gameObject.AddComponent<BoxCollider>().size = new Vector3(1.2f, 0.1f, Mathf.Sqrt(run * run + drop * drop));
        foreach (Transform t in b.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

        // What sits in or on the building moves onto the new pieces.
        Move(root, "Offer RepairPatch", new Vector3(-inner + 0.337f, 1.09f, 0.3f));   // the side shelf's middle shelf
        Move(root, "Offer Chart CoralSteps", new Vector3(1f, 1.03f, -0.85f));        // on the counter
        Move(root, "CounterDrop", new Vector3(-0.8f, 1.2f, -0.85f));
        Move(root, "ShopName", new Vector3(0f, 2.5f, KitFront + 0.22f));             // on the front's sign board (SHOP sticker)
        Move(root, "Lamp", new Vector3(0f, 2.6f, -0.5f));
        foreach (ShopOffer offer in root.GetComponentsInChildren<ShopOffer>(true)) offer.RefreshDisplay();
        foreach (SellZone zone in root.GetComponentsInChildren<SellZone>(true)) EconomySetup.DressSellZone(zone);

        Selection.activeGameObject = root.gameObject;
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log("[ShopBuilder] Shop rebuilt with the kit (6 x 6 m room). Press Ctrl+S.", root);
    }

    // ==================================================================== restock (1 Dec)
    // Lanternwake → Economy → Restock Harbour Store: every tool the game has goes on the side shelves (middle shelf,
    // 1.09 m), the chart stays on the counter. Prices from the balance pass (Jovan, 8 Dec); the Revolver (11 Dec) and Cutlass (18 Dec) only
// shows once the Shallows are relit (story stage 2). Run it
    // again any time: offers it finds by name get the new item, price and spot; missing ones are made. Tools sell for 0,
    // so buying and selling back can't make Sea Glass.
    private struct Stock
    {
        public string name, item, location, ammoFor; public int price; public Vector3 pos; public float yaw; public int fromStage;
        public Stock(string name, string item, string location, int price, Vector3 pos, float yaw, int fromStage = 0, string ammoFor = null)
        { this.name = name; this.item = item; this.location = location; this.price = price; this.pos = pos; this.yaw = yaw; this.fromStage = fromStage; this.ammoFor = ammoFor; }
    }

    [MenuItem("Lanternwake/Economy/Restock Harbour Store")]
    private static void Restock()
    {
        Shop shop = Object.FindAnyObjectByType<Shop>(FindObjectsInactive.Include);
        Transform root = shop != null ? shop.transform.parent : null;
        if (root == null) { EditorUtility.DisplayDialog("Restock", "No shop in the open scene.", "OK"); return; }
        const float shelfX = 2.143f, shelfY = 1.09f;   // the side shelves' middle shelf (see the kit above)
        var stock = new[]
        {
            new Stock("Offer RepairHammer",  "RepairHammer", null, 25, new Vector3(-shelfX, shelfY, -0.55f), 90f),
            new Stock("Offer RepairPatch",   "RepairPatch",  null, 8,  new Vector3(-shelfX, shelfY, 0.3f), 90f),
            new Stock("Offer Bell",          "Bell",         null, 15, new Vector3(-shelfX, shelfY, 1.15f), 90f),
            new Stock("Offer Lantern",       "Lantern",      null, 40, new Vector3(shelfX, shelfY, -0.55f), -90f),
            new Stock("Offer HarpoonGun",    "HarpoonGun",   null, 120, new Vector3(shelfX, shelfY, 0.3f), -90f),
            new Stock("Offer Revolver",      "Revolver",     null, 350, new Vector3(shelfX, shelfY, 1.15f), -90f, fromStage: 2),
            new Stock("Offer Knife",         "Knife",        null, 60, new Vector3(0.45f, 1.03f, -0.8f), 0f),   // on the counter
            new Stock("Offer Cutlass",       "Cutlass",      null, 250, new Vector3(-0.35f, 1.03f, -0.8f), 0f, fromStage: 2),   // on the counter
            new Stock("Offer CoachShotgun",  "CoachShotgun", null, 600, new Vector3(0.05f, 1.03f, -0.8f), 0f, fromStage: 2),   // on the counter
            new Stock("Offer BoardingAxe",   "BoardingAxe",  null, 700, new Vector3(-0.95f, 1.03f, -0.8f), 0f, fromStage: 3),   // on the counter, from Mistwood
            new Stock("Offer LeverRifle",    "LeverRifle",   null, 900, new Vector3(-0.65f, 1.03f, -0.8f), 0f, fromStage: 3),   // on the counter (Deepwater's stage when there is one)
            new Stock("Offer Chart CoralSteps", null, "Coral Steps", 60, new Vector3(1f, 1.03f, -0.85f), 0f),
            // Boxes of rounds (21 Dec, the Supply Chest is gone): on the right shelf between the tools, each from its gun's stage.
            new Stock("Offer Rounds Revolver",     null, null, 20, new Vector3(shelfX, shelfY, 1.5f), -90f, fromStage: 2, ammoFor: "Revolver"),
            new Stock("Offer Rounds CoachShotgun", null, null, 30, new Vector3(shelfX, shelfY, 0.72f), -90f, fromStage: 2, ammoFor: "CoachShotgun"),
            new Stock("Offer Rounds LeverRifle",   null, null, 45, new Vector3(shelfX, shelfY, -0.12f), -90f, fromStage: 3, ammoFor: "LeverRifle"),
        };
        int made = 0, updated = 0;
        var missing = new System.Collections.Generic.List<string>();
        foreach (Stock s in stock)
        {
            ItemData item = s.item != null ? Resources.Load<ItemData>("Items/" + s.item) : null;
            if (s.item != null && item == null) { missing.Add(s.item); continue; }
            ItemData gun = s.ammoFor != null ? Resources.Load<ItemData>("Items/" + s.ammoFor) : null;
            if (s.ammoFor != null && gun == null) { missing.Add(s.ammoFor); continue; }
            Transform t = root.Find(s.name);
            if (t == null)
            {
                Offer(root, s.name, s.pos, Quaternion.Euler(0f, s.yaw, 0f), item, s.location, s.price, "");
                t = root.Find(s.name);
                var fresh = new SerializedObject(t.GetComponent<ShopOffer>());
                fresh.FindProperty("showFromStage").intValue = s.fromStage;
                fresh.FindProperty("ammoFor").objectReferenceValue = gun;
                fresh.ApplyModifiedPropertiesWithoutUndo();
                if (gun != null) t.GetComponent<ShopOffer>().RefreshDisplay();   // the box, not a chart card
                made++;
                continue;
            }
            Undo.RecordObject(t, "Restock shop");
            t.localPosition = s.pos;
            t.localRotation = Quaternion.Euler(0f, s.yaw, 0f);
            ShopOffer offer = t.GetComponent<ShopOffer>();
            if (offer == null) continue;
            var so = new SerializedObject(offer);
            so.FindProperty("item").objectReferenceValue = item;
            so.FindProperty("location").stringValue = s.location ?? "";
            so.FindProperty("ammoFor").objectReferenceValue = gun;
            so.FindProperty("price").intValue = s.price;
            so.FindProperty("showFromStage").intValue = s.fromStage;
            so.ApplyModifiedProperties();
            offer.RefreshDisplay();
            updated++;
        }
        Selection.activeGameObject = root.gameObject;
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        string note = missing.Count > 0 ? " Not found in Resources/Items: " + string.Join(", ", missing) + "." : "";
        Debug.Log($"[ShopBuilder] Harbour Store restocked: {made} new, {updated} updated.{note} Press Ctrl+S.", root);
    }

    // ==================================================================== boat upgrades (1 Dec)
    // Lanternwake → Economy → Add Boat Upgrades: the scene object "BoatUpgrades" (NetworkObject + BoatUpgrades), the
    // BoatLantern on the boat's mast lantern (Lantern_T1), and three upgrade cards pinned on the shop's front wall, left
    // of the door, facing into the room: Engine, Hull, Lantern (Tier 2 for 250, Tier 3 for 600 once the Shallows are lit;
    // balance-pass prices, 8 Dec). Safe to run again: what exists is kept and the cards are moved back and refreshed.
    [MenuItem("Lanternwake/Economy/Add Boat Upgrades")]
    private static void AddBoatUpgrades()
    {
        var notes = new System.Collections.Generic.List<string>();

        if (Object.FindAnyObjectByType<BoatUpgrades>(FindObjectsInactive.Include) == null)
        {
            var go = new GameObject("BoatUpgrades");
            Undo.RegisterCreatedObjectUndo(go, "Add boat upgrades");
            go.AddComponent<NetworkObject>();
            go.AddComponent<BoatUpgrades>();
            notes.Add("made BoatUpgrades");
        }

        BoatDeck boat = Object.FindAnyObjectByType<BoatDeck>(FindObjectsInactive.Include);
        Transform lamp = boat != null ? FindDeep(boat.transform, "Lantern_T1") : null;
        if (lamp == null) notes.Add("NO Lantern_T1 found under the Boat (add BoatLantern to the mast lantern by hand)");
        else if (lamp.GetComponent<BoatLantern>() == null) { Undo.AddComponent<BoatLantern>(lamp.gameObject); notes.Add("mast lantern lit"); }

        Shop shop = Object.FindAnyObjectByType<Shop>(FindObjectsInactive.Include);
        Transform root = shop != null ? shop.transform.parent : null;
        if (root == null) notes.Add("NO shop in the scene (no cards made)");
        else
        {
            // Front wall inner face at z 2.35; left of the door = x -2.48 (side wall) .. -1.22 (door edge).
            var lines = new[] { UpgradeLine.Engine, UpgradeLine.Hull, UpgradeLine.Lantern };
            float[] xs = { -2.25f, -1.85f, -1.45f };
            for (int i = 0; i < lines.Length; i++)
            {
                string cardName = "Offer Upgrade " + lines[i];
                Vector3 pos = new Vector3(xs[i], 1.1f, 2.33f);
                Quaternion rot = Quaternion.Euler(0f, 180f, 0f);   // facing into the room
                Transform t = root.Find(cardName);
                if (t == null)
                {
                    Offer(root, cardName, pos, rot, null, null, 30, "");
                    t = root.Find(cardName);
                }
                Undo.RecordObject(t, "Add boat upgrades");
                t.localPosition = pos;
                t.localRotation = rot;
                ShopOffer offer = t.GetComponent<ShopOffer>();
                var so = new SerializedObject(offer);
                so.FindProperty("item").objectReferenceValue = null;
                so.FindProperty("location").stringValue = "";
                so.FindProperty("upgrade").enumValueIndex = (int)lines[i];
                so.FindProperty("price").intValue = 250;
                so.FindProperty("tier3Price").intValue = 600;
                so.FindProperty("tier3FromStage").intValue = 2;
                so.ApplyModifiedProperties();
                offer.RefreshDisplay();
            }
            notes.Add("3 upgrade cards by the shop door");
        }

        if (boat != null) EditorSceneManager.MarkSceneDirty(boat.gameObject.scene);
        Debug.Log("[ShopBuilder] Boat upgrades: " + string.Join(", ", notes) + ". Press Ctrl+S.");
    }

    // The Harpoon Gun upgrade card (21 Dec): above the Engine card by the shop door, on sale once the Shallows are
    // relit: Tier 2 for 400 (damage 4, rope 30 m), Tier 3 for 900 from the next story stage (damage 7, rope 35 m).
    // Only touches its own card (Add Boat Upgrades would reset the boat cards' balanced prices). Safe to run again.
    [MenuItem("Lanternwake/Economy/Add Harpoon Upgrade Card")]
    private static void AddHarpoonCard()
    {
        Shop shop = Object.FindAnyObjectByType<Shop>(FindObjectsInactive.Include);
        Transform root = shop != null ? shop.transform.parent : null;
        if (root == null) { EditorUtility.DisplayDialog("Harpoon card", "No shop in the open scene.", "OK"); return; }
        if (Object.FindAnyObjectByType<BoatUpgrades>(FindObjectsInactive.Include) == null)
            Debug.LogWarning("[ShopBuilder] No BoatUpgrades in the scene: run Lanternwake → Economy → Add Boat Upgrades first.");
        const string cardName = "Offer Upgrade Harpoon";
        Vector3 pos = new Vector3(-2.25f, 1.6f, 2.33f);        // a row above the boat cards (front wall, left of the door)
        Quaternion rot = Quaternion.Euler(0f, 180f, 0f);      // facing into the room
        Transform t = root.Find(cardName);
        if (t == null) { Offer(root, cardName, pos, rot, null, null, 400, ""); t = root.Find(cardName); }
        Undo.RecordObject(t, "Add harpoon card");
        t.localPosition = pos;
        t.localRotation = rot;
        var so = new SerializedObject(t.GetComponent<ShopOffer>());
        so.FindProperty("item").objectReferenceValue = null;
        so.FindProperty("location").stringValue = "";
        so.FindProperty("upgrade").enumValueIndex = (int)UpgradeLine.Harpoon;
        so.FindProperty("price").intValue = 400;
        so.FindProperty("tier3Price").intValue = 900;
        so.FindProperty("tier3FromStage").intValue = 3;
        so.FindProperty("showFromStage").intValue = 2;
        so.ApplyModifiedProperties();
        t.GetComponent<ShopOffer>().RefreshDisplay();
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
        Debug.Log("[ShopBuilder] Harpoon upgrade card ready (Tier 2: 400 once the Shallows are relit, Tier 3: 900 from stage 3). Press Ctrl+S.");
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    private static GameObject M(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

    // A model placed in the building, turned about the vertical (degrees).
    private static GameObject K(GameObject model, Transform parent, Vector3 localPos, float yaw)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return go;
    }

    // A solid box on a model (in the model's own frame), so players and items stop at it.
    private static GameObject Solid(GameObject model, Vector3 centre, Vector3 size)
    {
        var box = model.AddComponent<BoxCollider>();
        box.center = centre;
        box.size = size;
        return model;
    }

    private static void Move(Transform root, string name, Vector3 localPos)
    {
        Transform t = root.Find(name);
        if (t == null) return;
        Undo.RecordObject(t, "Rebuild shop");
        t.localPosition = localPos;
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
