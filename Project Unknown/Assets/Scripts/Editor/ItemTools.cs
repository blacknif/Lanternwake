// Lanternwake - ItemTools
// Editor menus that turn a model into a ready item in one click, so new loot needs no hand-built prefabs:
//   Lanternwake → Items → Create Item From Selected Model   (the model(s) you selected in the Project window)
//   Lanternwake → Items → Create Test Items (Bell, Lantern, Crate)
//   Lanternwake → Items → Make Item Icons                    (redraws every item's hotbar icon from its model)
// Each item = ItemData (Assets/Resources/Items/<Name>.asset) + world prefab + held prefab (Assets/Prefabs/Items) + icon.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishNet.Component.Transforming;
using FishNet.Object;
using UnityEditor;
using UnityEngine;

public static class ItemTools
{
    private const string DataFolder = "Assets/Resources/Items";
    private const string PrefabFolder = "Assets/Prefabs/Items";
    private const string IconFolder = "Assets/Art/Items/Icons";
    private const string PlaceholderFolder = "Assets/Art/Items/Placeholders";
    private const string LanternModel = "Assets/Art/Boat/Lantern_T1.fbx";
    private const int IconSize = 256;

    // ==================================================================== menus

    [MenuItem("Lanternwake/Items/Create Item From Selected Model")]
    private static void CreateFromSelection()
    {
        // Several at once is fine (a whole batch of loot); an existing item keeps its ItemData (name, value, heavy,
        // hold values) and only gets the new model.
        GameObject[] models = Selection.gameObjects.Where(EditorUtility.IsPersistent).ToArray();
        if (models.Length == 0)
        {
            EditorUtility.DisplayDialog("Create item", "Select one or more models (FBX/GLB) or prefabs in the Project window first.", "OK");
            return;
        }
        ItemData item = null;
        foreach (GameObject model in models)
        {
            item = CreateItem(model, ObjectNames.NicifyVariableName(model.name).Replace(" ", ""), heavy: false);
            MakeIcon(item);
            Debug.Log($"[ItemTools] Item '{item.name}' ready: {DataFolder}/{item.name}.asset — set its name, value and heavy flag there.", item);
        }
        Selection.activeObject = item;
    }

    [MenuItem("Lanternwake/Items/Create Test Items (Bell, Lantern, Crate)")]
    private static void CreateTestItems()
    {
        // Values (Sea Glass) are left alone: they're set up with the shop (week 6).
        ItemData bell = CreateItem(MakeBellPlaceholder(), "Bell", heavy: false, displayName: "Bell");
        // Held by the handle (0.24 m up), raised a little so the bell hangs in view. Left mouse rings it.
        ApplyHoldPreset(bell, hand: new Vector3(0.2f, 0f, 0.42f), hold: new Vector3(0f, -0.24f, 0f), viewScale: 1f);
        SetUse(bell, ItemUse.Ring);
        var made = new List<ItemData> { bell };

        var lantern = AssetDatabase.LoadAssetAtPath<GameObject>(LanternModel);
        if (lantern != null)
        {
            ItemData item = CreateItem(lantern, "Lantern", heavy: false, displayName: "Lantern");
            // The lantern's pivot is its top ring and it hangs 0.4 m below: held up high, drawn at 80% in your own view so it fits.
            ApplyHoldPreset(item, hand: new Vector3(0.24f, 0.04f, 0.44f), hold: new Vector3(0f, 0.025f, 0f), viewScale: 0.8f);
            if (SetUse(item, ItemUse.Light)) item.lightOffset = new Vector3(0f, -0.2f, 0f);   // the middle of its glass
            if (item.flameMaterial == null) item.flameMaterial = FlameMaterial();
            EditorUtility.SetDirty(item);
            made.Add(item);
        }
        else Debug.LogWarning($"[ItemTools] {LanternModel} not found — no Lantern made.");

        // Heavy: lifted with both hands, palms on its sides. Held low in your view.
        ItemData crate = CreateItem(MakeCratePlaceholder(), "Crate", heavy: true, displayName: "Crate");
        ApplyHoldPreset(crate, hand: new Vector3(0f, -0.36f, 0.4f), hold: Vector3.zero, viewScale: 1f,
                        grip: 0.3f, gripOffset: new Vector3(CrateSize * 0.5f + 0.03f, -0.05f, 0f));
        made.Add(crate);

        foreach (ItemData item in made) MakeIcon(item);
        AssetDatabase.SaveAssets();
        Selection.objects = made.Select(m => (Object)m.worldPrefab).ToArray();
        Debug.Log($"[ItemTools] Test items ready: {string.Join(", ", made.Select(m => m.name))}. " +
                  $"Drag them from {PrefabFolder} into the Game scene to place them.");
    }

    // Week 6 tools, as placeholder shapes until the Tripo models (props #13, #14) arrive — then Create Item From
    // Selected Model swaps the model in and keeps these settings. Neither can be sold (0 Sea Glass).
    //   Repair Hammer: free (two lie on the boat), held round its handle with the head on top. Fixes leaks (step 4).
    //   Repair Patch: bought in the shop, stacks 3 to a slot, carried flat on an open palm like the compass.
    [MenuItem("Lanternwake/Items/Create Week 6 Items (Repair Hammer, Repair Patch)")]
    internal static void CreateWeek6Items()
    {
        ItemData hammer = CreateItem(MakeHammerPlaceholder(), "RepairHammer", heavy: false, displayName: "Repair Hammer", value: 0);
        ApplyHoldPreset(hammer, hand: new Vector3(0.22f, -0.12f, 0.42f), hold: new Vector3(0f, 0.06f, 0f), viewScale: 1f, grip: 0.9f);

        ItemData patch = CreateItem(MakePatchPlaceholder(), "RepairPatch", heavy: false, displayName: "Repair Patch", value: 0);
        ApplyHoldPreset(patch, hand: new Vector3(0.16f, -0.16f, 0.4f), hold: new Vector3(0.005f, 0f, 0.03f), viewScale: 0.8f, grip: 0.2f,
                        handRotation: new Vector3(0f, 0f, -90f), holdRotation: new Vector3(180f, 0f, 90f));   // palm up, face up
        if (patch.maxStack < 3) { patch.maxStack = 3; EditorUtility.SetDirty(patch); }

        MakeIcon(hammer);
        MakeIcon(patch);
        AssetDatabase.SaveAssets();
        Debug.Log($"[ItemTools] Week 6 items ready: Repair Hammer and Repair Patch (prefabs in {PrefabFolder}). " +
                  "Drag two Repair Hammers onto the boat's deck; the shop sells Repair Patches.");
    }

    // A carpenter's hammer from Unity shapes: 0.28 m wooden handle along Y, iron head across the top. Pivot near the middle.
    private static GameObject MakeHammerPlaceholder()
    {
        EnsureFolders();
        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material iron = PlaceholderMaterial("Hammer_Iron_Mat", new Color32(0x4A, 0x4F, 0x55, 0xFF));
        var hammer = new GameObject("RepairHammer_Placeholder");
        AddShape(hammer, PrimitiveType.Cylinder, new Vector3(0f, -0.01f, 0f), new Vector3(0.035f, 0.14f, 0.035f), wood);
        AddShape(hammer, PrimitiveType.Cube, new Vector3(0f, 0.145f, 0f), new Vector3(0.13f, 0.05f, 0.05f), iron);
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(hammer, $"{PlaceholderFolder}/RepairHammer_Placeholder.prefab");
        Object.DestroyImmediate(hammer);
        return asset;
    }

    // A square wooden patch board with an iron nail in each corner. Pivot at the middle of its underside.
    private static GameObject MakePatchPlaceholder()
    {
        EnsureFolders();
        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material iron = PlaceholderMaterial("Hammer_Iron_Mat", new Color32(0x4A, 0x4F, 0x55, 0xFF));
        var patch = new GameObject("RepairPatch_Placeholder");
        AddShape(patch, PrimitiveType.Cube, new Vector3(0f, 0.015f, 0f), new Vector3(0.3f, 0.03f, 0.3f), wood);
        foreach (float x in new[] { -0.12f, 0.12f })
            foreach (float z in new[] { -0.12f, 0.12f })
                AddShape(patch, PrimitiveType.Cylinder, new Vector3(x, 0.032f, z), new Vector3(0.022f, 0.003f, 0.022f), iron);
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(patch, $"{PlaceholderFolder}/RepairPatch_Placeholder.prefab");
        Object.DestroyImmediate(patch);
        return asset;
    }

    // ==================================================================== week 7: weapons

    private const string WeaponFolder = "Assets/Data/Weapons";
    private const string PlayerPrefabPath = "Assets/Prefabs/Base Player.prefab";

    // The Harpoon Gun (item + weapon), the Repair Hammer's swing, and PlayerWeapons on the player. Safe to run again:
    // weapon numbers and hold values you've tuned are kept.
    [MenuItem("Lanternwake/Combat/Create Harpoon Gun")]
    internal static void CreateHarpoonGun()
    {
        EnsureFolders();
        if (!AssetDatabase.IsValidFolder(WeaponFolder)) { Directory.CreateDirectory(WeaponFolder); AssetDatabase.Refresh(); }

        WeaponData harpoon = WeaponAsset("HarpoonGun_Weapon", w =>
        {
            w.killType = KillType.Harpoon; w.damage = 2f; w.shotInterval = 1.2f;
            w.magazineSize = 1; w.reloadSeconds = 1.2f; w.maxAmmo = 6;
            w.projectileSpeed = 40f; w.projectileGravity = 3f; w.range = 80f; w.underwaterRange = 6f; w.stickSeconds = 10f;
            w.projectileModel = MakeHarpoonBoltPlaceholder();
        });
        if (!harpoon.tethered)   // 30 Nov (Chu): one harpoon on a 25 m rope instead of 6 free shots
        {
            harpoon.tethered = true; harpoon.ropeLength = 25f; harpoon.reelSpeed = 5f; harpoon.returnSpeed = 35f;
            harpoon.shotInterval = 0.4f;
            EditorUtility.SetDirty(harpoon);
        }
        WeaponData hammerSwing = WeaponAsset("RepairHammer_Weapon", w =>
        {
            w.killType = KillType.Melee; w.damage = 1f; w.shotInterval = 0.6f;
            w.magazineSize = 0; w.maxAmmo = 0; w.meleeRange = 1.8f; w.meleeRadius = 0.35f;
        });

        ItemData gun = CreateItem(MakeHarpoonGunPlaceholder(), "HarpoonGun", heavy: false, displayName: "Harpoon Gun", value: 0);
        ApplyHoldPreset(gun, hand: new Vector3(0.2f, -0.14f, 0.4f), hold: Vector3.zero, viewScale: 1f, grip: 0.9f);
        if (gun.weapon == null) { gun.weapon = harpoon; gun.thumbWrap = 2.2f; gun.handleRadius = 0.02f; EditorUtility.SetDirty(gun); }

        ItemData hammer = AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/RepairHammer.asset");
        if (hammer != null && hammer.weapon == null) { hammer.weapon = hammerSwing; EditorUtility.SetDirty(hammer); }

        MakeIcon(gun);
        AddWeaponsToPlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("[ItemTools] Harpoon Gun ready (Assets/Prefabs/Items/HarpoonGun, weapons in Assets/Data/Weapons). " +
                  "Drag a HarpoonGun onto the boat's deck, then Lanternwake → Combat → Add Supply Chest At Scene View.");
    }

    // Made with these numbers the first time only, so your tuning stays.
    private static WeaponData WeaponAsset(string name, System.Action<WeaponData> firstTime)
    {
        string path = $"{WeaponFolder}/{name}.asset";
        var w = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
        if (w != null) return w;
        w = ScriptableObject.CreateInstance<WeaponData>();
        firstTime(w);
        AssetDatabase.CreateAsset(w, path);
        return w;
    }

    private static void AddWeaponsToPlayer()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
        {
            Debug.LogWarning($"[ItemTools] {PlayerPrefabPath} not found: add Player Weapons to the player prefab by hand.");
            return;
        }
        GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        if (player.GetComponent<PlayerWeapons>() == null)
        {
            player.AddComponent<PlayerWeapons>();
            PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
            Debug.Log("[ItemTools] Added Player Weapons to Base Player.");
        }
        PrefabUtility.UnloadPrefabContents(player);
    }

    // A harpoon gun from Unity shapes: a wooden grip along Y at the pivot (the fist holds it there), an iron barrel
    // along +Z above it with a harpoon tip showing, and a short stock behind. About 0.8 m long.
    private static GameObject MakeHarpoonGunPlaceholder()
    {
        EnsureFolders();
        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material iron = PlaceholderMaterial("Hammer_Iron_Mat", new Color32(0x4A, 0x4F, 0x55, 0xFF));
        Material brass = PlaceholderMaterial("Harpoon_Brass_Mat", new Color32(0xC0, 0x8A, 0x2E, 0xFF));
        var gun = new GameObject("HarpoonGun_Placeholder");
        AddShape(gun, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.04f, 0.06f, 0.04f), wood);                         // grip
        AddShape(gun, PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0.18f), new Vector3(0.055f, 0.3f, 0.055f), iron, new Vector3(90f, 0f, 0f));   // barrel
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.08f, 0.51f), new Vector3(0.03f, 0.03f, 0.06f), brass);                       // harpoon tip
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.065f, -0.15f), new Vector3(0.06f, 0.09f, 0.22f), wood);                      // stock
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(gun, $"{PlaceholderFolder}/HarpoonGun_Placeholder.prefab");
        Object.DestroyImmediate(gun);
        return asset;
    }

    // What flies: a 0.9 m iron shaft with a brass tip, pointing along +Z, its tip at the pivot.
    private static GameObject MakeHarpoonBoltPlaceholder()
    {
        EnsureFolders();
        Material iron = PlaceholderMaterial("Hammer_Iron_Mat", new Color32(0x4A, 0x4F, 0x55, 0xFF));
        Material brass = PlaceholderMaterial("Harpoon_Brass_Mat", new Color32(0xC0, 0x8A, 0x2E, 0xFF));
        var bolt = new GameObject("HarpoonBolt_Placeholder");
        AddShape(bolt, PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.45f), new Vector3(0.025f, 0.45f, 0.025f), iron, new Vector3(90f, 0f, 0f));
        AddShape(bolt, PrimitiveType.Cube, new Vector3(0f, 0f, -0.03f), new Vector3(0.04f, 0.04f, 0.08f), brass);
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(bolt, $"{PlaceholderFolder}/HarpoonBolt_Placeholder.prefab");
        Object.DestroyImmediate(bolt);
        return asset;
    }

    // ==================================================================== Beta: 1800s guns (11 Dec)

    // The Revolver: 6 shots, damage 4 (12 Dec weapon list: 8 shots for a ~30 HP Mistwood creature), fast flat bullets to 60 m and
    // next to nothing under water. A Gun kill grades parts 1 star at most. Refilled at the boat's Supply Chest; sold in
    // the Harbour Store once the Shallows are relit (Restock Harbour Store). Safe to run again: tuned numbers are kept.
    [MenuItem("Lanternwake/Combat/Create Revolver")]
    internal static void CreateRevolver()
    {
        EnsureFolders();
        if (!AssetDatabase.IsValidFolder(WeaponFolder)) { Directory.CreateDirectory(WeaponFolder); AssetDatabase.Refresh(); }
        WeaponData revolver = WeaponAsset("Revolver_Weapon", w =>
        {
            w.killType = KillType.Gun; w.damage = 4f; w.shotInterval = 0.35f; w.automatic = false;
            w.magazineSize = 6; w.reloadSeconds = 2.5f; w.maxAmmo = 36;
            w.projectileSpeed = 150f; w.projectileGravity = 0.5f; w.range = 60f; w.underwaterRange = 1.5f;
            w.stickSeconds = 0.05f;   // a bullet doesn't stay stuck in things like a harpoon
            w.projectileModel = MakeBulletPlaceholder();
        });

        ItemData gun = CreateItem(MakeRevolverPlaceholder(), "Revolver", heavy: false, displayName: "Revolver", value: 0);
        ApplyHoldPreset(gun, hand: new Vector3(0.18f, -0.15f, 0.38f), hold: Vector3.zero, viewScale: 1f, grip: 0.9f);
        if (gun.weapon == null) { gun.weapon = revolver; gun.thumbWrap = 2f; gun.handleRadius = 0.018f; EditorUtility.SetDirty(gun); }
        if (revolver.recoilDegrees <= 0f) { revolver.recoilDegrees = 2.5f; EditorUtility.SetDirty(revolver); }   // step 1b (made before it existed)
        if (Mathf.Approximately(revolver.damage, 2f)) { revolver.damage = 4f; EditorUtility.SetDirty(revolver); }  // 12 Dec: 2 -> 4
        if (!revolver.reloadPerShell)
        {
            // 21 Dec: a top-break, loaded a round at a time by the left hand (RevolverLooks). It was a plain timed reload.
            revolver.reloadPerShell = true;
            revolver.shellLoad = ShellLoad.TopBreak;
            revolver.openSeconds = 0.45f; revolver.shellSeconds = 0.32f; revolver.closeSeconds = 0.4f;
            revolver.secondHandTurn = RevolverHandTurn;
            EditorUtility.SetDirty(revolver);
        }
        // 21 Dec: palm straight down made the arm reach over the top and across your view: angled onto the gun from below-left.
        if (revolver.secondHandTurn == new Vector3(0f, 0f, -90f)) { revolver.secondHandTurn = RevolverHandTurn; EditorUtility.SetDirty(revolver); }

        MakeIcon(gun);
        AddWeaponsToPlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("[ItemTools] Revolver ready (Assets/Resources/Items/Revolver, Assets/Data/Weapons/Revolver_Weapon). " +
                  "Open the Game scene and run Lanternwake → Economy → Restock Harbour Store to put it in the shop.");
    }

    private static readonly Vector3 RevolverHandTurn = new Vector3(0f, 0f, -35f);   // the left palm toward the gun, tipped down a little

    // A top-break revolver from Unity shapes, built to RevolverLooks' measurements: a wooden grip along Y at the pivot
    // (the fist holds it there), the iron frame with the recoil shield and hammer, and the "Barrel" that tips open on
    // its hinge under the front of the frame: the barrel along +Z, the top strap, and the "CylinderPivot" (dark grooves
    // so you can see it click round, and a brass case head in each chamber, "Round_0".."Round_5"). About 0.28 m long.
    private static GameObject MakeRevolverPlaceholder()
    {
        EnsureFolders();
        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material iron = PlaceholderMaterial("Hammer_Iron_Mat", new Color32(0x4A, 0x4F, 0x55, 0xFF));
        Material dark = PlaceholderMaterial("Revolver_Groove_Mat", new Color32(0x24, 0x27, 0x2B, 0xFF));
        Material brass = PlaceholderMaterial("Harpoon_Brass_Mat", new Color32(0xC0, 0x8A, 0x2E, 0xFF));
        var gun = new GameObject("Revolver_Placeholder");
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0f, -0.01f), new Vector3(0.03f, 0.1f, 0.042f), wood, new Vector3(15f, 0f, 0f));   // grip
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.044f, 0.02f), new Vector3(0.024f, 0.022f, 0.07f), iron);                        // frame, under the cylinder
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.068f, 0.003f), new Vector3(0.03f, 0.05f, 0.008f), iron);                        // recoil shield, behind it
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.09f, -0.015f), new Vector3(0.01f, 0.02f, 0.015f), iron);                        // hammer

        // What tips open: everything under "Barrel" is placed relative to the hinge.
        Vector3 h = RevolverLooks.Hinge;
        var top = new GameObject(RevolverLooks.BreakName);
        top.transform.SetParent(gun.transform, false);
        top.transform.localPosition = h;
        AddShape(top, PrimitiveType.Cylinder, new Vector3(0f, 0.075f, 0.13f) - h, new Vector3(0.018f, 0.07f, 0.018f), iron, new Vector3(90f, 0f, 0f));   // barrel
        AddShape(top, PrimitiveType.Cube, new Vector3(0f, 0.091f, 0.03f) - h, new Vector3(0.014f, 0.007f, 0.06f), iron);                                 // top strap
        AddShape(top, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.07f) - h, new Vector3(0.016f, 0.02f, 0.03f), iron);                                   // lug at the hinge

        var cylinder = new GameObject(RevolverLooks.CylinderName);
        cylinder.transform.SetParent(top.transform, false);
        cylinder.transform.localPosition = RevolverLooks.CylinderAt - h;
        AddShape(cylinder, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.046f, RevolverLooks.CylinderLength * 0.5f, 0.046f), iron, new Vector3(90f, 0f, 0f));
        for (int i = 0; i < RevolverLooks.Chambers; i++)
        {
            // A groove between each pair of chambers, and the case head of what's in each chamber at the back.
            float g = (i + 0.5f) * 360f / RevolverLooks.Chambers;
            Vector3 at = new Vector3(Mathf.Cos(g * Mathf.Deg2Rad), Mathf.Sin(g * Mathf.Deg2Rad), 0f) * 0.022f;
            AddShape(cylinder, PrimitiveType.Cube, at, new Vector3(0.006f, 0.006f, RevolverLooks.CylinderLength * 0.75f), dark, new Vector3(0f, 0f, g));
            float a = i * 360f / RevolverLooks.Chambers * Mathf.Deg2Rad;
            var round = new GameObject(RevolverLooks.RoundPrefix + i);
            round.transform.SetParent(cylinder.transform, false);
            round.transform.localPosition = new Vector3(Mathf.Cos(a) * RevolverLooks.ChamberRadius, Mathf.Sin(a) * RevolverLooks.ChamberRadius, -RevolverLooks.CylinderLength * 0.5f - 0.001f);
            AddShape(round, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.009f, 0.0015f, 0.009f), brass, new Vector3(90f, 0f, 0f));
        }

        GameObject asset = PrefabUtility.SaveAsPrefabAsset(gun, $"{PlaceholderFolder}/Revolver_Placeholder.prefab");
        Object.DestroyImmediate(gun);
        return asset;
    }

    // The Knife (12 Dec weapon list): a blade with a combo, swipe left (1), swipe right (1), stab (2), 0.6 s a swing,
    // 1.8 m reach. KillType Blade grades parts 2 stars. Sold for 60 from the start (Restock Harbour Store puts it on the
    // counter). Safe to run again: tuned numbers are kept.
    [MenuItem("Lanternwake/Combat/Create Knife")]
    internal static void CreateKnife()
    {
        EnsureFolders();
        if (!AssetDatabase.IsValidFolder(WeaponFolder)) { Directory.CreateDirectory(WeaponFolder); AssetDatabase.Refresh(); }
        WeaponData blade = WeaponAsset("Knife_Weapon", w =>
        {
            w.killType = KillType.Blade; w.damage = 1f; w.shotInterval = 0.6f; w.automatic = false;
            w.magazineSize = 0; w.maxAmmo = 0; w.meleeRange = 1.8f; w.meleeRadius = 0.4f;
            w.comboLength = 3; w.finisherMultiplier = 2f; w.comboResetSeconds = 0.8f;
        });
        if (Mathf.Approximately(blade.shotInterval, 0.3f) || Mathf.Approximately(blade.shotInterval, 0.45f))
        { blade.shotInterval = 0.6f; EditorUtility.SetDirty(blade); }   // 13 / 16 Dec: slower, heavier swing
        ItemData knife = CreateItem(MakeKnifePlaceholder(), "Knife", heavy: false, displayName: "Knife", value: 0);
        ApplyHoldPreset(knife, hand: new Vector3(0.2f, -0.13f, 0.4f), hold: Vector3.zero, viewScale: 1f, grip: 0.9f);
        if (knife.weapon == null) { knife.weapon = blade; knife.thumbWrap = 1.8f; knife.handleRadius = 0.016f; EditorUtility.SetDirty(knife); }
        MakeIcon(knife);
        AddWeaponsToPlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("[ItemTools] Knife ready (Assets/Resources/Items/Knife, Assets/Data/Weapons/Knife_Weapon). " +
                  "Open the Game scene and run Lanternwake → Economy → Restock Harbour Store to put it in the shop.");
    }

    // A sailor's knife from Unity shapes: a wooden handle along Y at the pivot (the fist holds it there), a small iron
    // guard and a flat iron blade above it. About 0.3 m long.
    private static GameObject MakeKnifePlaceholder()
    {
        EnsureFolders();
        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material iron = PlaceholderMaterial("Hammer_Iron_Mat", new Color32(0x4A, 0x4F, 0x55, 0xFF));
        Material steel = PlaceholderMaterial("Knife_Steel_Mat", new Color32(0xB8, 0xC0, 0xC6, 0xFF));
        var knife = new GameObject("Knife_Placeholder");
        AddShape(knife, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.03f, 0.055f, 0.03f), wood);             // handle
        AddShape(knife, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0f), new Vector3(0.06f, 0.012f, 0.025f), iron);   // guard
        AddShape(knife, PrimitiveType.Cube, new Vector3(0f, 0.145f, 0f), new Vector3(0.004f, 0.16f, 0.03f), steel);  // blade
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(knife, $"{PlaceholderFolder}/Knife_Placeholder.prefab");
        Object.DestroyImmediate(knife);
        return asset;
    }

    // The Cutlass (12 Dec weapon list, Mistwood): the Knife's combo with a heavier blade, swipe (3), swipe (3), stab (6),
    // 0.8 s a swing (slower than the Knife's 0.6 s, as the Knife was slowed 16 Dec), 2.3 m reach. KillType Blade grades
    // parts 2 stars. Sold for 250 once the Shallows are relit (Restock Harbour Store). Safe to run again: tuned numbers
    // are kept.
    [MenuItem("Lanternwake/Combat/Create Cutlass")]
    internal static void CreateCutlass()
    {
        EnsureFolders();
        if (!AssetDatabase.IsValidFolder(WeaponFolder)) { Directory.CreateDirectory(WeaponFolder); AssetDatabase.Refresh(); }
        WeaponData blade = WeaponAsset("Cutlass_Weapon", w =>
        {
            w.killType = KillType.Blade; w.damage = 3f; w.shotInterval = 0.8f; w.automatic = false;
            w.magazineSize = 0; w.maxAmmo = 0; w.meleeRange = 2.3f; w.meleeRadius = 0.5f;
            w.comboLength = 3; w.finisherMultiplier = 2f; w.comboResetSeconds = 0.9f;
        });
        if (!blade.canParry) { blade.canParry = true; blade.drawFlourish = true; EditorUtility.SetDirty(blade); }   // 18 Dec: parry + draw twirl
        ItemData cutlass = CreateItem(MakeCutlassPlaceholder(), "Cutlass", heavy: false, displayName: "Cutlass", value: 0);
        ApplyHoldPreset(cutlass, hand: new Vector3(0.2f, -0.15f, 0.4f), hold: Vector3.zero, viewScale: 1f, grip: 0.9f);
        if (cutlass.weapon == null) { cutlass.weapon = blade; cutlass.thumbWrap = 1.8f; cutlass.handleRadius = 0.017f; EditorUtility.SetDirty(cutlass); }
        MakeIcon(cutlass);
        AddWeaponsToPlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("[ItemTools] Cutlass ready (Assets/Resources/Items/Cutlass, Assets/Data/Weapons/Cutlass_Weapon). " +
                  "Open the Game scene and run Lanternwake → Economy → Restock Harbour Store to put it in the shop.");
    }

    // A sailor's cutlass from Unity shapes: a wooden grip along Y at the pivot, a brass hand guard, and a broad blade
    // above it in three pieces that curve back toward the tip. About 0.85 m long.
    private static GameObject MakeCutlassPlaceholder()
    {
        EnsureFolders();
        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material brass = PlaceholderMaterial("Harpoon_Brass_Mat", new Color32(0xC0, 0x8A, 0x2E, 0xFF));
        Material steel = PlaceholderMaterial("Knife_Steel_Mat", new Color32(0xB8, 0xC0, 0xC6, 0xFF));
        var sword = new GameObject("Cutlass_Placeholder");
        AddShape(sword, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.032f, 0.065f, 0.032f), wood);                     // grip
        AddShape(sword, PrimitiveType.Sphere, new Vector3(0f, -0.07f, 0f), new Vector3(0.04f, 0.03f, 0.04f), brass);           // pommel
        AddShape(sword, PrimitiveType.Cube, new Vector3(0f, 0.07f, 0f), new Vector3(0.05f, 0.015f, 0.11f), brass);             // guard
        AddShape(sword, PrimitiveType.Cube, new Vector3(0f, 0.01f, 0.06f), new Vector3(0.012f, 0.14f, 0.012f), brass);         // knuckle bow
        AddShape(sword, PrimitiveType.Cube, new Vector3(0f, 0.27f, 0f), new Vector3(0.005f, 0.38f, 0.042f), steel);            // blade
        AddShape(sword, PrimitiveType.Cube, new Vector3(0f, 0.57f, -0.015f), new Vector3(0.005f, 0.24f, 0.038f), steel, new Vector3(-7f, 0f, 0f));
        AddShape(sword, PrimitiveType.Cube, new Vector3(0f, 0.73f, -0.04f), new Vector3(0.005f, 0.11f, 0.026f), steel, new Vector3(-18f, 0f, 0f));   // tip
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(sword, $"{PlaceholderFolder}/Cutlass_Placeholder.prefab");
        Object.DestroyImmediate(sword);
        return asset;
    }

    // The Boarding Axe (12 Dec weapon list, Deepwater; charged chop agreed 18 Dec): hold left mouse to raise it, let go
    // to chop. A full charge (0.6 s) does 12 and shoves the creature back; a quick tap does half. 2 m reach. KillType
    // Blade grades parts 2 stars. Sold for 700 once Mistwood is relit (story stage 3). Safe to run again.
    [MenuItem("Lanternwake/Combat/Create Boarding Axe")]
    internal static void CreateBoardingAxe()
    {
        EnsureFolders();
        if (!AssetDatabase.IsValidFolder(WeaponFolder)) { Directory.CreateDirectory(WeaponFolder); AssetDatabase.Refresh(); }
        WeaponData axe = WeaponAsset("BoardingAxe_Weapon", w =>
        {
            w.killType = KillType.Blade; w.damage = 12f; w.shotInterval = 0.5f; w.automatic = false;
            w.magazineSize = 0; w.maxAmmo = 0; w.meleeRange = 2f; w.meleeRadius = 0.4f; w.comboLength = 0;
            w.chargeSeconds = 0.6f; w.tapShare = 0.5f; w.chopSeconds = 0.5f; w.shoveDistance = 1.5f;
        });
        // 21 Dec (Jovan's reference): held in both hands, the left at the end of the haft below the right.
        if (axe.secondHandAlong == 0f || Mathf.Approximately(axe.secondHandAlong, 0.22f)) { axe.secondHandAlong = -0.22f; EditorUtility.SetDirty(axe); }
        ItemData item = CreateItem(MakeBoardingAxePlaceholder(), "BoardingAxe", heavy: false, displayName: "Boarding Axe", value: 0);
        // Held across the view like Jovan's reference: right fist half way up the haft, low right of centre; the haft
        // leaning over to the right with the head up at the edge of the view; the left hand at the foot, near the bottom.
        Vector3 axeHand = new Vector3(0.14f, -0.06f, 0.42f), axeHold = new Vector3(0f, -0.25f, 0f), axeTurn = new Vector3(15f, 0f, -48f);
        ApplyHoldPreset(item, hand: axeHand, hold: axeHold, viewScale: 1f, grip: 0.9f, handRotation: axeTurn);
        if (item.handPosition == new Vector3(0.2f, -0.15f, 0.4f) && item.holdPosition == Vector3.zero && item.handRotation == Vector3.zero)
        { item.handPosition = axeHand; item.holdPosition = axeHold; item.handRotation = axeTurn; EditorUtility.SetDirty(item); }   // made before 21 Dec
        if (item.weapon == null) { item.weapon = axe; item.thumbWrap = 1.8f; item.handleRadius = 0.017f; EditorUtility.SetDirty(item); }
        MakeIcon(item);
        AddWeaponsToPlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("[ItemTools] Boarding Axe ready (Assets/Resources/Items/BoardingAxe, Assets/Data/Weapons/BoardingAxe_Weapon). " +
                  "Open the Game scene and run Lanternwake → Economy → Restock Harbour Store to put it in the shop.");
    }

    // A boarding axe from Unity shapes: a wooden haft along Y (held near its foot, at the pivot), an iron head at the
    // top with its edge forward (+Z) and a short spike behind. About 0.6 m long.
    private static GameObject MakeBoardingAxePlaceholder()
    {
        EnsureFolders();
        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material iron = PlaceholderMaterial("Hammer_Iron_Mat", new Color32(0x4A, 0x4F, 0x55, 0xFF));
        Material steel = PlaceholderMaterial("Knife_Steel_Mat", new Color32(0xB8, 0xC0, 0xC6, 0xFF));
        var axe = new GameObject("BoardingAxe_Placeholder");
        AddShape(axe, PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.03f, 0.3f, 0.03f), wood);         // haft
        AddShape(axe, PrimitiveType.Cube, new Vector3(0f, 0.47f, 0.07f), new Vector3(0.012f, 0.1f, 0.12f), iron);         // head
        AddShape(axe, PrimitiveType.Cube, new Vector3(0f, 0.47f, 0.14f), new Vector3(0.008f, 0.14f, 0.025f), steel);      // edge
        AddShape(axe, PrimitiveType.Cube, new Vector3(0f, 0.48f, -0.05f), new Vector3(0.014f, 0.025f, 0.07f), iron);      // spike
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(axe, $"{PlaceholderFolder}/BoardingAxe_Placeholder.prefab");
        Object.DestroyImmediate(axe);
        return asset;
    }

    // The Coach Shotgun (12 Dec weapon list, Mistwood; reload agreed 21 Dec): two barrels, 8 pellets of 1.5 in a 6°
    // spread out to 20 m, a big kick. Reloads shell by shell like the real thing: breaks open (spent shells fly out),
    // the left hand pushes each shell in, it snaps shut. Held in both hands (left on the fore-end). Gun kill: parts
    // 1 star. 24 shells, refilled at the Supply Chest. Sold for 600 once the Shallows are relit. Safe to run again.
    [MenuItem("Lanternwake/Combat/Create Coach Shotgun")]
    internal static void CreateCoachShotgun()
    {
        EnsureFolders();
        if (!AssetDatabase.IsValidFolder(WeaponFolder)) { Directory.CreateDirectory(WeaponFolder); AssetDatabase.Refresh(); }
        WeaponData gun = WeaponAsset("CoachShotgun_Weapon", w =>
        {
            w.killType = KillType.Gun; w.damage = 1.5f; w.shotInterval = 0.3f; w.automatic = false;
            w.magazineSize = 2; w.maxAmmo = 24; w.reloadPerShell = true;
            w.openSeconds = 0.35f; w.shellSeconds = 0.55f; w.closeSeconds = 0.25f;
            w.pellets = 8; w.spreadDegrees = 6f;
            w.projectileSpeed = 120f; w.projectileGravity = 1f; w.range = 20f; w.underwaterRange = 1f;
            w.stickSeconds = 0.05f;
            w.recoilDegrees = 7.5f;
            w.projectileModel = MakePelletPlaceholder();
            w.secondHandPoint = CoachGun.ForeEndInItem;
            // The left hand under the fore-end: its grip (Y) along the barrels, palm up.
            w.secondHandTurn = (Quaternion.AngleAxis(90f, Vector3.forward) * Quaternion.AngleAxis(90f, Vector3.right)).eulerAngles;
        });
        // 21 Dec: the left hand couldn't reach a fore-end that far out (it floated by the action): held closer in.
        if (gun.secondHandPoint == new Vector3(0f, 0.034f, 0.22f)) { gun.secondHandPoint = CoachGun.ForeEndInItem; EditorUtility.SetDirty(gun); }
        ItemData item = CreateItem(MakeCoachShotgunPlaceholder(), "CoachShotgun", heavy: false, displayName: "Coach Shotgun", value: 0);
        // Shouldered: the right fist nearer the middle and closer to you, so the left hand reaches the fore-end.
        Vector3 shotgunHand = new Vector3(0.12f, -0.14f, 0.27f);
        ApplyHoldPreset(item, hand: shotgunHand, hold: Vector3.zero, viewScale: 1f, grip: 0.9f);
        if (item.handPosition == new Vector3(0.17f, -0.17f, 0.36f)) { item.handPosition = shotgunHand; EditorUtility.SetDirty(item); }   // made before 21 Dec
        if (item.weapon == null) { item.weapon = gun; item.thumbWrap = 2f; item.handleRadius = 0.018f; EditorUtility.SetDirty(item); }
        MakeIcon(item);
        AddWeaponsToPlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("[ItemTools] Coach Shotgun ready (Assets/Resources/Items/CoachShotgun, Assets/Data/Weapons/CoachShotgun_Weapon). " +
                  "Open the Game scene and run Lanternwake → Economy → Restock Harbour Store to put it in the shop.");
    }

    // The Lever Rifle (Deepwater, 12 Dec list): 10 damage, 8 rounds, about 150 m. Each shot the lever swings down and
    // up and the spent case flies out; hold right mouse to aim down the sights (dead on, the view zooms in, slower
    // walk); from the hip a shot wanders a little. Loaded a round at a time through the gate in its side (R; click
    // to stop early), with a work of the lever at the end if it was empty. Gun kill: parts 1 star. 40 rounds,
    // refilled at the Supply Chest. Sold for 900 from story stage 3. Safe to run again.
    [MenuItem("Lanternwake/Combat/Create Lever Rifle")]
    internal static void CreateLeverRifle()
    {
        EnsureFolders();
        if (!AssetDatabase.IsValidFolder(WeaponFolder)) { Directory.CreateDirectory(WeaponFolder); AssetDatabase.Refresh(); }
        WeaponData rifle = WeaponAsset("LeverRifle_Weapon", w =>
        {
            w.killType = KillType.Gun; w.damage = 10f; w.shotInterval = 0.75f; w.automatic = false;
            w.magazineSize = 8; w.maxAmmo = 40; w.reloadPerShell = true; w.shellLoad = ShellLoad.LoadingGate; w.leverAction = true;
            w.openSeconds = 0.3f; w.shellSeconds = 0.5f; w.closeSeconds = 0.5f;
            w.pellets = 1; w.hipSpreadDegrees = 2.5f;
            w.projectileSpeed = 300f; w.projectileGravity = 0.3f; w.range = 150f; w.underwaterRange = 1f;
            w.stickSeconds = 0.05f;
            w.recoilDegrees = 4f;
            var bullet = AssetDatabase.LoadAssetAtPath<GameObject>(RevolverBulletPath);
            w.projectileModel = bullet != null ? bullet : MakeBulletPlaceholder();
            w.secondHandPoint = LeverRifle.ForeEndGrip;
            // The left hand under the fore-end: its grip (Y) along the barrel, palm up (as on the shotgun).
            w.secondHandTurn = (Quaternion.AngleAxis(90f, Vector3.forward) * Quaternion.AngleAxis(90f, Vector3.right)).eulerAngles;
            w.aimDownSights = true; w.aimZoom = 1.4f; w.aimWalk = 0.6f;
        });
        ItemData item = CreateItem(MakeLeverRiflePlaceholder(), "LeverRifle", heavy: false, displayName: "Lever Rifle", value: 0);
        ApplyHoldPreset(item, hand: new Vector3(0.12f, -0.14f, 0.27f), hold: Vector3.zero, viewScale: 1f, grip: 0.9f);
        if (item.weapon == null) { item.weapon = rifle; item.thumbWrap = 2f; item.handleRadius = 0.016f; EditorUtility.SetDirty(item); }
        // Aimed: the sights' line through the middle of your view (the fist sits a palm's width right of the stock's middle).
        if (rifle.aimHandPosition == new Vector3(0f, -0.088f, 0.24f))
        {
            rifle.aimHandPosition = new Vector3(ArmRig.HandleOffset(item.handleRadius), -(item.holdPosition.y + LeverRifle.SightHeight * item.viewScale), 0.26f);
            EditorUtility.SetDirty(rifle);
        }
        MakeIcon(item);
        AddWeaponsToPlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("[ItemTools] Lever Rifle ready (Assets/Resources/Items/LeverRifle, Assets/Data/Weapons/LeverRifle_Weapon). " +
                  "Open the Game scene and run Lanternwake → Economy → Restock Harbour Store to put it in the shop.");
    }

    // A lever-action rifle from Unity shapes, built to LeverRifle's measurements: the wooden wrist at the pivot and
    // the stock behind it, a brass receiver, a long iron barrel with the magazine tube under it, a short fore-end, the
    // sights, and a "Lever" pivoting under the receiver (its loop under your fingers). About 0.95 m long.
    private static GameObject MakeLeverRiflePlaceholder()
    {
        EnsureFolders();
        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material iron = PlaceholderMaterial("Hammer_Iron_Mat", new Color32(0x4A, 0x4F, 0x55, 0xFF));
        Material brass = PlaceholderMaterial("Harpoon_Brass_Mat", new Color32(0xC0, 0x8A, 0x2E, 0xFF));
        var gun = new GameObject("LeverRifle_Placeholder");
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.02f, -0.03f), new Vector3(0.028f, 0.035f, 0.08f), wood, new Vector3(10f, 0f, 0f));    // wrist
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, -0.005f, -0.18f), new Vector3(0.036f, 0.08f, 0.22f), wood, new Vector3(10f, 0f, 0f));   // stock, dropping away below the sights
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.03f, 0.06f), new Vector3(0.03f, 0.065f, 0.14f), brass);                              // receiver
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.065f, -0.005f), new Vector3(0.006f, 0.022f, 0.012f), iron, new Vector3(-20f, 0f, 0f)); // hammer
        AddShape(gun, PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0.38f), new Vector3(0.022f, 0.25f, 0.022f), iron, new Vector3(90f, 0f, 0f));  // barrel
        AddShape(gun, PrimitiveType.Cylinder, new Vector3(0f, 0.026f, 0.35f), new Vector3(0.017f, 0.22f, 0.017f), iron, new Vector3(90f, 0f, 0f)); // magazine tube
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.03f, 0.22f), new Vector3(0.034f, 0.03f, 0.18f), wood);                                // fore-end
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.038f, 0.57f), new Vector3(0.026f, 0.04f, 0.012f), brass);                            // muzzle band
        AddShape(gun, PrimitiveType.Cube, new Vector3(-0.006f, 0.066f, 0.2f), new Vector3(0.005f, 0.012f, 0.005f), iron);                         // rear sight (two posts: the notch between)
        AddShape(gun, PrimitiveType.Cube, new Vector3(0.006f, 0.066f, 0.2f), new Vector3(0.005f, 0.012f, 0.005f), iron);
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.066f, 0.6f), new Vector3(0.003f, 0.012f, 0.005f), brass);                            // front sight

        var lever = new GameObject(LeverRifle.LeverName);
        lever.transform.SetParent(gun.transform, false);
        lever.transform.localPosition = LeverRifle.LeverHinge;
        AddShape(lever, PrimitiveType.Cube, new Vector3(0f, -0.004f, -0.065f), new Vector3(0.008f, 0.008f, 0.13f), iron);   // along under the wrist
        AddShape(lever, PrimitiveType.Cube, new Vector3(0f, -0.024f, -0.13f), new Vector3(0.008f, 0.04f, 0.008f), iron);    // the loop's back
        AddShape(lever, PrimitiveType.Cube, new Vector3(0f, -0.044f, -0.105f), new Vector3(0.008f, 0.008f, 0.05f), iron);  // the loop's bottom

        GameObject asset = PrefabUtility.SaveAsPrefabAsset(gun, $"{PlaceholderFolder}/LeverRifle_Placeholder.prefab");
        Object.DestroyImmediate(gun);
        return asset;
    }

    // A coach gun from Unity shapes, built to CoachGun's measurements: a wooden pistol grip at the pivot, the stock
    // behind, the iron action with two hammers, and "Barrels" pivoting at the hinge with the fore-end under them and a
    // shell in each chamber ("Shell_L", "Shell_R"). About 0.85 m long.
    private static GameObject MakeCoachShotgunPlaceholder()
    {
        EnsureFolders();
        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material iron = PlaceholderMaterial("Hammer_Iron_Mat", new Color32(0x4A, 0x4F, 0x55, 0xFF));
        Material paper = PlaceholderMaterial("Shell_Paper_Mat", new Color32(0x9E, 0x1F, 0x1A, 0xFF));
        Material brass = PlaceholderMaterial("Harpoon_Brass_Mat", new Color32(0xC0, 0x8A, 0x2E, 0xFF));
        var gun = new GameObject("CoachShotgun_Placeholder");
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, -0.01f, -0.03f), new Vector3(0.03f, 0.1f, 0.04f), wood, new Vector3(20f, 0f, 0f));   // grip
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.0f, -0.15f), new Vector3(0.038f, 0.065f, 0.22f), wood, new Vector3(14f, 0f, 0f));  // stock: short, dropping away below your view
        AddShape(gun, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.03f), new Vector3(0.045f, 0.05f, 0.1f), iron);                              // action
        AddShape(gun, PrimitiveType.Cube, new Vector3(-0.012f, 0.092f, 0f), new Vector3(0.008f, 0.02f, 0.012f), iron);                         // hammers
        AddShape(gun, PrimitiveType.Cube, new Vector3(0.012f, 0.092f, 0f), new Vector3(0.008f, 0.02f, 0.012f), iron);

        var barrels = new GameObject(CoachGun.BarrelsName);
        barrels.transform.SetParent(gun.transform, false);
        barrels.transform.localPosition = CoachGun.Hinge;
        for (int i = 0; i < 2; i++)
        {
            Vector3 c = CoachGun.Chambers[i];
            AddShape(barrels, PrimitiveType.Cylinder, new Vector3(c.x, c.y, 0.25f), new Vector3(0.022f, 0.25f, 0.022f), iron, new Vector3(90f, 0f, 0f));
            var shell = new GameObject(CoachGun.ShellNames[i]);
            shell.transform.SetParent(barrels.transform, false);
            shell.transform.localPosition = c;
            AddShape(shell, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.033f), new Vector3(0.019f, 0.027f, 0.019f), paper, new Vector3(90f, 0f, 0f));
            AddShape(shell, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.003f), new Vector3(0.021f, 0.003f, 0.021f), brass, new Vector3(90f, 0f, 0f));
        }
        AddShape(barrels, PrimitiveType.Cube, CoachGun.ForeEnd, new Vector3(0.036f, 0.02f, 0.16f), wood);                                      // fore-end
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(gun, $"{PlaceholderFolder}/CoachShotgun_Placeholder.prefab");
        Object.DestroyImmediate(gun);
        return asset;
    }

    // What a shotgun fires: a small lead ball (barely seen at 120 m/s, eight at a time).
    private static GameObject MakePelletPlaceholder()
    {
        EnsureFolders();
        Material lead = PlaceholderMaterial("Pellet_Lead_Mat", new Color32(0x3A, 0x3D, 0x42, 0xFF));
        var pellet = new GameObject("Pellet_Placeholder");
        AddShape(pellet, PrimitiveType.Sphere, new Vector3(0f, 0f, -0.008f), new Vector3(0.014f, 0.014f, 0.014f), lead);
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(pellet, $"{PlaceholderFolder}/Pellet_Placeholder.prefab");
        Object.DestroyImmediate(pellet);
        return asset;
    }

    // What flies: a small brass bullet pointing along +Z, its tip at the pivot (barely seen at 150 m/s, but it's there).
    private static GameObject MakeBulletPlaceholder()
    {
        EnsureFolders();
        Material brass = PlaceholderMaterial("Harpoon_Brass_Mat", new Color32(0xC0, 0x8A, 0x2E, 0xFF));
        var bullet = new GameObject("Bullet_Placeholder");
        AddShape(bullet, PrimitiveType.Capsule, new Vector3(0f, 0f, -0.02f), new Vector3(0.012f, 0.02f, 0.012f), brass, new Vector3(90f, 0f, 0f));
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(bullet, $"{PlaceholderFolder}/Bullet_Placeholder.prefab");
        Object.DestroyImmediate(bullet);
        return asset;
    }

    // 16 Dec: the Revolver's bullet in flight from a real model (the Bullets Pack), instead of the brass capsule. Select a
    // bullet in the Project window first (a prefab or FBX), or it uses SM_Bullet_01. The model's own size and way round
    // don't matter: this turns its long side to face forward, the pointed end first with the tip at the pivot (as
    // HarpoonFlight expects), and sizes it to RevolverBulletLength. Safe to run again with another bullet.
    private const string DefaultBulletPath = "Assets/DuNguyn/Bullets Pack/Prefabs/SM_Bullet_01.prefab";
    private const string RevolverBulletPath = "Assets/Art/Items/Revolver_Bullet.prefab";
    private const float RevolverBulletLength = 0.04f;   // a touch bigger than real, so it can be seen at all at 150 m/s

    [MenuItem("Lanternwake/Combat/Use Selected Bullet For Revolver")]
    private static void UseSelectedBulletForRevolver()
    {
        var revolver = AssetDatabase.LoadAssetAtPath<WeaponData>($"{WeaponFolder}/Revolver_Weapon.asset");
        if (revolver == null) { Debug.LogWarning("[ItemTools] Run Lanternwake > Combat > Create Revolver first."); return; }
        GameObject source = Selection.activeObject as GameObject;
        if (source == null || !EditorUtility.IsPersistent(source)) source = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultBulletPath);
        if (source == null) { Debug.LogWarning($"[ItemTools] No bullet selected and {DefaultBulletPath} not found."); return; }

        var root = new GameObject("Revolver_Bullet");
        GameObject model = (GameObject)Object.Instantiate(source, root.transform);
        model.name = source.name;
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        // Every vertex, in the new root's space.
        var points = new List<Vector3>();
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null)
                foreach (Vector3 v in mf.sharedMesh.vertices) points.Add(root.transform.InverseTransformPoint(mf.transform.TransformPoint(v)));
        if (points.Count == 0) { Object.DestroyImmediate(root); Debug.LogWarning($"[ItemTools] {source.name} has no mesh."); return; }

        // The long side, and which end of it is the tip (the narrower end).
        Bounds b = new Bounds(points[0], Vector3.zero);
        foreach (Vector3 p in points) b.Encapsulate(p);
        int axis = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : b.size.y >= b.size.z ? 1 : 2;
        float lo = b.min[axis], hi = b.max[axis], length = hi - lo;
        float Width(bool top)
        {
            float widest = 0f;
            foreach (Vector3 p in points)
            {
                float along = (p[axis] - lo) / length;
                if (top ? along < 0.9f : along > 0.1f) continue;
                Vector3 side = p - b.center; side[axis] = 0f;
                widest = Mathf.Max(widest, side.magnitude);
            }
            return widest;
        }
        Vector3 forward = Vector3.zero;
        forward[axis] = Width(true) <= Width(false) ? 1f : -1f;

        model.transform.localRotation = Quaternion.FromToRotation(forward, Vector3.forward) * model.transform.localRotation;
        model.transform.localScale *= RevolverBulletLength / Mathf.Max(length, 0.0001f);
        // Move it so the tip sits at the pivot, centred on the line of flight.
        Vector3 tip = b.center; tip[axis] = forward[axis] > 0f ? hi : lo;
        Vector3 tipNow = Quaternion.FromToRotation(forward, Vector3.forward) * tip * (RevolverBulletLength / Mathf.Max(length, 0.0001f));
        model.transform.localPosition -= tipNow;

        GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, RevolverBulletPath);
        Object.DestroyImmediate(root);
        revolver.projectileModel = asset;
        EditorUtility.SetDirty(revolver);
        AssetDatabase.SaveAssets();
        Debug.Log($"[ItemTools] Revolver now fires {source.name} ({RevolverBulletPath}).");
    }

    // The boat's ammo box, where the middle of the Scene view looks (point it at the deck), part of the boat.
    [MenuItem("Lanternwake/Combat/Add Supply Chest At Scene View")]
    private static void AddSupplyChest()
    {
        SceneView sceneView = SceneView.lastActiveSceneView;
        if (sceneView == null) { EditorUtility.DisplayDialog("Supply Chest", "Open a Scene view first.", "OK"); return; }
        // The nearest boat collider under the middle of the view. Triggers (the weather-area boxes cover the whole
        // harbour) and anything that isn't the boat are looked through.
        Physics.SyncTransforms();
        Ray ray = sceneView.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        BoatDeck deck = null;
        Vector3 at = Vector3.zero;
        float nearest = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(ray, 1000f, ~0, QueryTriggerInteraction.Ignore))
        {
            BoatDeck d = h.collider.GetComponentInParent<BoatDeck>();
            if (d == null || h.distance >= nearest) continue;
            nearest = h.distance;
            deck = d;
            at = h.point;
        }
        // Fallback: an object on the boat selected in the Hierarchy (e.g. one of the Items): the chest goes there.
        if (deck == null && Selection.activeTransform != null && Selection.activeTransform.GetComponentInParent<BoatDeck>() != null)
        {
            deck = Selection.activeTransform.GetComponentInParent<BoatDeck>();
            at = Selection.activeTransform.position;
        }
        if (deck == null)
        {
            EditorUtility.DisplayDialog("Supply Chest", "Point the middle of the Scene view at the boat's deck (or select something " +
                                        "lying on the deck in the Hierarchy), then try again.", "OK");
            return;
        }
        RaycastHit hit = default;
        hit.point = at;

        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material teal = PlaceholderMaterial("Chest_Teal_Mat", new Color32(0x4F, 0xC1, 0xB6, 0xFF));
        Material iron = PlaceholderMaterial("Hammer_Iron_Mat", new Color32(0x4A, 0x4F, 0x55, 0xFF));
        var chest = new GameObject("SupplyChest");
        Undo.RegisterCreatedObjectUndo(chest, "Add Supply Chest");
        AddShape(chest, PrimitiveType.Cube, new Vector3(0f, 0.22f, 0f), new Vector3(0.8f, 0.44f, 0.5f), wood);     // box
        AddShape(chest, PrimitiveType.Cube, new Vector3(0f, 0.47f, 0f), new Vector3(0.84f, 0.08f, 0.54f), teal);   // lid
        AddShape(chest, PrimitiveType.Cube, new Vector3(0f, 0.3f, 0.26f), new Vector3(0.1f, 0.12f, 0.03f), iron);  // latch
        var box = chest.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.255f, 0f);
        box.size = new Vector3(0.84f, 0.51f, 0.54f);
        chest.AddComponent<SupplyChest>();

        Vector3 facing = Vector3.ProjectOnPlane(-sceneView.camera.transform.forward, deck.transform.up);
        chest.transform.SetParent(deck.transform, true);
        chest.transform.SetPositionAndRotation(hit.point,
            Quaternion.LookRotation(facing.sqrMagnitude > 0.001f ? facing : deck.transform.forward, deck.transform.up));   // latch towards you
        Selection.activeGameObject = chest;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(chest.scene);
        Debug.Log($"[ItemTools] Supply Chest added on {deck.name}. Move or turn it as you like, then save the scene.", chest);
    }

    // A teal practice "eel" to hit (week 7 step 2b): 2 m long, lying flat where the middle of the Scene view looks
    // (on the sea, at the surface). 3 hits, comes back 8 s after dying, drops a Pearl Clam.
    [MenuItem("Lanternwake/Combat/Add Test Creature At Scene View")]
    private static void AddTestCreature()
    {
        SceneView sceneView = SceneView.lastActiveSceneView;
        if (sceneView == null) { EditorUtility.DisplayDialog("Test Creature", "Open a Scene view first.", "OK"); return; }
        Physics.SyncTransforms();
        Ray ray = sceneView.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Ocean ocean = Object.FindAnyObjectByType<Ocean>();
        float sea = ocean != null ? ocean.SeaLevel : 0f;
        Vector3 at;
        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y > sea) at = hit.point + Vector3.up * 0.35f;
        else if (new Plane(Vector3.up, new Vector3(0f, sea, 0f)).Raycast(ray, out float d) && d < 1000f) at = ray.GetPoint(d);
        else { EditorUtility.DisplayDialog("Test Creature", "Point the middle of the Scene view at the sea or the ground.", "OK"); return; }

        EnsureFolders();
        Material teal = PlaceholderMaterial("Creature_Teal_Mat", new Color32(0x4F, 0xC1, 0xB6, 0xFF));
        Material eye = PlaceholderMaterial("Creature_Eye_Mat", new Color32(0x0F, 0x1B, 0x26, 0xFF));
        var root = new GameObject("TestCreature");
        Undo.RegisterCreatedObjectUndo(root, "Add Test Creature");
        AddShape(root, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.6f, 1f, 0.6f), teal, new Vector3(90f, 0f, 0f));   // body along Z
        AddShape(root, PrimitiveType.Sphere, new Vector3(0.18f, 0.12f, 0.8f), Vector3.one * 0.12f, eye);
        AddShape(root, PrimitiveType.Sphere, new Vector3(-0.18f, 0.12f, 0.8f), Vector3.one * 0.12f, eye);
        var capsule = root.AddComponent<CapsuleCollider>();
        capsule.direction = 2;
        capsule.radius = 0.3f;
        capsule.height = 2f;
        var body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        root.AddComponent<NetworkObject>();
        var netTransform = root.AddComponent<NetworkTransform>();
        SetField(netTransform, "_clientAuthoritative", false);   // the host moves creatures
        var creature = root.AddComponent<Creature>();
        creature.SetUpForTesting(3f, 8f, AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/PearlClam.asset"));

        Vector3 facing = Vector3.ProjectOnPlane(sceneView.camera.transform.forward, Vector3.up);
        root.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing.sqrMagnitude > 0.001f ? -facing : Vector3.forward));
        Selection.activeGameObject = root;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[ItemTools] Test Creature added (3 hits, back 8 s after dying, drops a Pearl Clam). Save the scene.", root);
    }

    // ==================================================================== week 7: creature parts (placeholders)

    // Eel Fillet / Eel Fang / Crab Claw / Crab Shell: graded items (0–3 stars) the eel and crab drop. Safe to run again:
    // values, grades and hold tuning you've changed are kept.
    [MenuItem("Lanternwake/Combat/Create Creature Parts")]
    internal static void CreateCreatureParts()
    {
        EnsureFolders();
        Material flesh = PlaceholderMaterial("Fillet_Mat", new Color32(0xE8, 0x9A, 0x88, 0xFF));
        Material ivory = PlaceholderMaterial("Fang_Mat", new Color32(0xF1, 0xEA, 0xD6, 0xFF));
        Material orange = PlaceholderMaterial("Crab_Orange_Mat", new Color32(0xD9, 0x64, 0x3A, 0xFF));
        Material cream = PlaceholderMaterial("Shell_Cream_Mat", new Color32(0xF4, 0xD9, 0xB0, 0xFF));

        Part("EelFillet", "Eel Fillet", 10, p =>
        {
            AddShape(p, PrimitiveType.Cube, new Vector3(0f, 0.025f, 0f), new Vector3(0.28f, 0.05f, 0.12f), flesh);
            AddShape(p, PrimitiveType.Cube, new Vector3(0f, 0.051f, 0f), new Vector3(0.26f, 0.004f, 0.02f), cream);
        });
        Part("EelFang", "Eel Fang", 5, p =>
        {
            AddShape(p, PrimitiveType.Capsule, new Vector3(0f, 0.07f, 0f), new Vector3(0.035f, 0.07f, 0.035f), ivory, new Vector3(0f, 0f, 12f));
        });
        Part("CrabClaw", "Crab Claw", 6, p =>
        {
            AddShape(p, PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0f), new Vector3(0.14f, 0.09f, 0.2f), orange);
            AddShape(p, PrimitiveType.Cube, new Vector3(0.035f, 0.05f, 0.13f), new Vector3(0.03f, 0.04f, 0.1f), orange, new Vector3(0f, -12f, 0f));
            AddShape(p, PrimitiveType.Cube, new Vector3(-0.035f, 0.05f, 0.13f), new Vector3(0.03f, 0.04f, 0.1f), orange, new Vector3(0f, 12f, 0f));
        });
        Part("CrabShell", "Crab Shell", 4, p =>
        {
            AddShape(p, PrimitiveType.Sphere, new Vector3(0f, 0.04f, 0f), new Vector3(0.32f, 0.1f, 0.26f), orange);
            AddShape(p, PrimitiveType.Sphere, new Vector3(0f, 0.035f, 0f), new Vector3(0.3f, 0.06f, 0.24f), cream);
        });
        AssetDatabase.SaveAssets();
        Debug.Log("[ItemTools] Creature parts ready: Eel Fillet 10, Eel Fang 5, Crab Claw 6, Crab Shell 4 (before stars). " +
                  "Run Create Eel And Crab again so they drop them.");
    }

    private static ItemData Part(string id, string displayName, int value, System.Action<GameObject> build)
    {
        var model = new GameObject($"{id}_Placeholder");
        build(model);
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(model, $"{PlaceholderFolder}/{id}_Placeholder.prefab");
        Object.DestroyImmediate(model);
        bool isNew = AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/{id}.asset") == null;
        ItemData item = CreateItem(asset, id, heavy: false, displayName: displayName, value: value);
        ApplyHoldPreset(item, hand: new Vector3(0.18f, -0.15f, 0.4f), hold: new Vector3(0f, 0.02f, 0.03f), viewScale: 1f, grip: 0.5f);
        if (isNew) { item.graded = true; item.maxStack = 1; EditorUtility.SetDirty(item); }
        MakeIcon(item);
        return item;
    }

    // ==================================================================== week 7: Old Snapjaw (placeholder)

    // The Snapjaw Shell trophy (heavy, graded, 150) and the Ember Heart (heavy, the lighthouse key). Safe to run again.
    [MenuItem("Lanternwake/Combat/Create Snapjaw Items")]
    internal static void CreateSnapjawItems()
    {
        EnsureFolders();
        Material grey = PlaceholderMaterial("Snapjaw_Shell_Mat", new Color32(0x8C, 0x8A, 0x82, 0xFF));
        Material barnacle = PlaceholderMaterial("Snapjaw_Barnacle_Mat", new Color32(0xD8, 0xD2, 0xC2, 0xFF));
        Material ember = EmberMaterial();

        var shellModel = new GameObject("SnapjawShell_Placeholder");
        AddShape(shellModel, PrimitiveType.Sphere, new Vector3(0f, 0.15f, 0f), new Vector3(0.9f, 0.3f, 0.75f), grey);
        AddShape(shellModel, PrimitiveType.Sphere, new Vector3(0.18f, 0.27f, 0.1f), Vector3.one * 0.1f, barnacle);
        AddShape(shellModel, PrimitiveType.Sphere, new Vector3(-0.2f, 0.25f, -0.12f), Vector3.one * 0.08f, barnacle);
        GameObject shellAsset = PrefabUtility.SaveAsPrefabAsset(shellModel, $"{PlaceholderFolder}/SnapjawShell_Placeholder.prefab");
        Object.DestroyImmediate(shellModel);
        bool shellNew = AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/SnapjawShell.asset") == null;
        ItemData shell = CreateItem(shellAsset, "SnapjawShell", heavy: true, displayName: "Snapjaw Shell", value: 150);
        ApplyHoldPreset(shell, hand: new Vector3(0f, -0.36f, 0.45f), hold: Vector3.zero, viewScale: 1f, grip: 0.3f,
                        gripOffset: new Vector3(0.46f, 0f, 0f));
        if (shellNew) { shell.graded = true; EditorUtility.SetDirty(shell); }
        MakeIcon(shell);

        var heartModel = new GameObject("EmberHeart_Placeholder");
        AddShape(heartModel, PrimitiveType.Sphere, new Vector3(0f, 0.2f, 0f), Vector3.one * 0.4f, ember);
        GameObject heartAsset = PrefabUtility.SaveAsPrefabAsset(heartModel, $"{PlaceholderFolder}/EmberHeart_Placeholder.prefab");
        Object.DestroyImmediate(heartModel);
        ItemData heart = CreateItem(heartAsset, "EmberHeart", heavy: true, displayName: "Ember Heart", value: 0);
        ApplyHoldPreset(heart, hand: new Vector3(0f, -0.3f, 0.42f), hold: Vector3.zero, viewScale: 1f, grip: 0.3f,
                        gripOffset: new Vector3(0.22f, 0f, 0f));
        MakeIcon(heart);

        AssetDatabase.SaveAssets();
        Debug.Log("[ItemTools] Snapjaw Shell (150, graded) and Ember Heart (the lighthouse key) ready.");
    }

    // A glowing ember: warm orange that shines (bloom gives it a halo).
    // The Lens Shard: what a relit lighthouse gives (heavy, glowing teal glass, can't be sold: value 0). It goes on the
    // Lens Stand at Driftwood Harbour. Also hands it to every Lighthouse and Lens Stand in the open scene. Safe to run again.
    [MenuItem("Lanternwake/World/Create Lens Shard Item")]
    internal static void CreateLensShard()
    {
        EnsureFolders();
        Material teal = TealGlowMaterial();
        var model = new GameObject("LensShard_Placeholder");
        AddShape(model, PrimitiveType.Cube, new Vector3(0f, 0.22f, 0f), new Vector3(0.16f, 0.42f, 0.16f), teal, new Vector3(0f, 45f, 12f));
        AddShape(model, PrimitiveType.Cube, new Vector3(0.09f, 0.13f, 0.03f), new Vector3(0.09f, 0.24f, 0.09f), teal, new Vector3(0f, 20f, -28f));
        AddShape(model, PrimitiveType.Cube, new Vector3(-0.08f, 0.11f, -0.04f), new Vector3(0.08f, 0.2f, 0.08f), teal, new Vector3(10f, 60f, 30f));
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(model, $"{PlaceholderFolder}/LensShard_Placeholder.prefab");
        Object.DestroyImmediate(model);
        ItemData shard = CreateItem(asset, "LensShard", heavy: true, displayName: "Lens Shard", value: 0);
        ApplyHoldPreset(shard, hand: new Vector3(0f, -0.3f, 0.42f), hold: Vector3.zero, viewScale: 1f, grip: 0.3f,
                        gripOffset: new Vector3(0.16f, 0f, 0f));
        MakeIcon(shard);
        AssetDatabase.SaveAssets();

        int handed = 0;
        foreach (MonoBehaviour b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!(b is Lighthouse) && !(b is LensStand)) continue;
            var so = new SerializedObject(b);
            SerializedProperty field = so.FindProperty("lensShard");
            if (field == null) continue;
            field.objectReferenceValue = shard;
            so.ApplyModifiedProperties();
            handed++;
        }
        if (handed > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"[ItemTools] Lens Shard ready (heavy, can't be sold){(handed > 0 ? $"; set on {handed} lighthouse/stand(s) — save the scene" : "")}.");
    }

    // The four summoning key items (SnapjawSummoning), in order: Old Anchor, Great Pearl, Ship's Wheel, Old Tooth. Heavy,
    // can't be sold (value 0), placeholder shapes until the Tripo models (lanternwake-creatures-genai.md). Safe to run again.
    [MenuItem("Lanternwake/Items/Create Key Items")]
    internal static ItemData[] CreateKeyItems()
    {
        EnsureFolders();
        Material iron = PlaceholderMaterial("Key_Iron_Mat", new Color32(0x4A, 0x50, 0x55, 0xFF));
        Material pearl = PlaceholderMaterial("Key_Pearl_Mat", new Color32(0xF2, 0xEE, 0xE6, 0xFF));
        Material wood = PlaceholderMaterial("Key_Wood_Mat", new Color32(0x7A, 0x52, 0x33, 0xFF));
        Material bone = PlaceholderMaterial("Key_Bone_Mat", new Color32(0xE8, 0xDF, 0xC4, 0xFF));
        if (pearl.GetFloat("_Smoothness") < 0.8f) { pearl.SetFloat("_Smoothness", 0.9f); EditorUtility.SetDirty(pearl); }

        var anchor = new GameObject("Key_Anchor_Placeholder");
        AddShape(anchor, PrimitiveType.Cube, new Vector3(0f, 0.4f, 0f), new Vector3(0.09f, 0.75f, 0.09f), iron);                       // shank
        AddShape(anchor, PrimitiveType.Cube, new Vector3(0f, 0.7f, 0f), new Vector3(0.45f, 0.07f, 0.07f), iron);                       // stock
        AddShape(anchor, PrimitiveType.Cube, new Vector3(0.14f, 0.1f, 0f), new Vector3(0.32f, 0.08f, 0.08f), iron, new Vector3(0f, 0f, 35f));
        AddShape(anchor, PrimitiveType.Cube, new Vector3(-0.14f, 0.1f, 0f), new Vector3(0.32f, 0.08f, 0.08f), iron, new Vector3(0f, 0f, -35f));
        AddShape(anchor, PrimitiveType.Sphere, new Vector3(0f, 0.82f, 0f), new Vector3(0.12f, 0.12f, 0.05f), iron);                  // ring

        var bigPearl = new GameObject("Key_Pearl_Placeholder");
        AddShape(bigPearl, PrimitiveType.Sphere, new Vector3(0f, 0.22f, 0f), Vector3.one * 0.44f, pearl);

        var wheel = new GameObject("Key_Wheel_Placeholder");
        AddShape(wheel, PrimitiveType.Cylinder, new Vector3(0f, 0.4f, 0f), new Vector3(0.62f, 0.03f, 0.62f), wood, new Vector3(90f, 0f, 0f));   // rim
        AddShape(wheel, PrimitiveType.Cylinder, new Vector3(0f, 0.4f, 0f), new Vector3(0.14f, 0.06f, 0.14f), wood, new Vector3(90f, 0f, 0f));   // hub
        for (int i = 0; i < 4; i++)
            AddShape(wheel, PrimitiveType.Cube, new Vector3(0f, 0.4f, 0f), new Vector3(0.05f, 0.85f, 0.05f), wood, new Vector3(0f, 0f, i * 45f)); // spokes + handles

        var tooth = new GameObject("Key_Tooth_Placeholder");
        AddShape(tooth, PrimitiveType.Capsule, new Vector3(0f, 0.3f, 0f), new Vector3(0.22f, 0.3f, 0.22f), bone, new Vector3(0f, 0f, 12f));
        AddShape(tooth, PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), new Vector3(0.24f, 0.1f, 0.2f), bone);

        var made = new ItemData[4];
        (GameObject model, string id, string name)[] list =
        {
            (anchor, "Key_Anchor", "Old Anchor"), (bigPearl, "Key_Pearl", "Great Pearl"),
            (wheel, "Key_Wheel", "Ship's Wheel"), (tooth, "Key_Tooth", "Old Tooth"),
        };
        for (int i = 0; i < list.Length; i++)
        {
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(list[i].model, $"{PlaceholderFolder}/{list[i].model.name}.prefab");
            Object.DestroyImmediate(list[i].model);
            ItemData key = CreateItem(asset, list[i].id, heavy: true, displayName: list[i].name, value: 0);
            ApplyHoldPreset(key, hand: new Vector3(0f, -0.35f, 0.45f), hold: Vector3.zero, viewScale: 1f, grip: 0.3f,
                            gripOffset: new Vector3(0.25f, 0f, 0f));
            MakeIcon(key);
            made[i] = key;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[ItemTools] Key items ready: Old Anchor, Great Pearl, Ship's Wheel, Old Tooth (heavy, can't be sold).");
        return made;
    }

    private static Material TealGlowMaterial()
    {
        string path = $"{PlaceholderFolder}/LensShard_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", new Color32(0x9F, 0xE6, 0xDD, 0xFF));
        mat.SetFloat("_Smoothness", 0.9f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(0.31f, 0.76f, 0.71f) * 2.5f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static Material EmberMaterial()
    {
        string path = $"{PlaceholderFolder}/Ember_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", new Color32(0xFF, 0x8A, 0x2A, 0xFF));
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.1f) * 3f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // Old Snapjaw, asleep where the middle of the Scene view looks (a beach on Coral Steps). A scene object: there's
    // only one of him. About 4 m across: orange body, grey barnacled shell (lifts open from the back), one big claw.
    [MenuItem("Lanternwake/Combat/Add Old Snapjaw At Scene View")]
    private static void AddSnapjaw()
    {
        if (Object.FindAnyObjectByType<SnapjawBoss>() != null &&
            !EditorUtility.DisplayDialog("Old Snapjaw", "There's already an Old Snapjaw in the scene. Add another?", "Add", "Cancel")) return;
        SceneView sceneView = SceneView.lastActiveSceneView;
        if (sceneView == null) { EditorUtility.DisplayDialog("Old Snapjaw", "Open a Scene view first.", "OK"); return; }
        Physics.SyncTransforms();
        Ray ray = sceneView.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (!Physics.Raycast(ray, out RaycastHit hit, 3000f, ~0, QueryTriggerInteraction.Ignore))
        { EditorUtility.DisplayDialog("Old Snapjaw", "Point the middle of the Scene view at the beach where he sleeps.", "OK"); return; }

        EnsureFolders();
        CreateSnapjawItems();
        Material orange = PlaceholderMaterial("Crab_Orange_Mat", new Color32(0xD9, 0x64, 0x3A, 0xFF));
        Material grey = PlaceholderMaterial("Snapjaw_Shell_Mat", new Color32(0x8C, 0x8A, 0x82, 0xFF));
        Material barnacle = PlaceholderMaterial("Snapjaw_Barnacle_Mat", new Color32(0xD8, 0xD2, 0xC2, 0xFF));
        Material crack = PlaceholderMaterial("Snapjaw_Crack_Mat", new Color32(0x2A, 0x1E, 0x18, 0xFF));
        Material eye = PlaceholderMaterial("Creature_Eye_Mat", new Color32(0x0F, 0x1B, 0x26, 0xFF));

        var root = new GameObject("OldSnapjaw");
        Undo.RegisterCreatedObjectUndo(root, "Add Old Snapjaw");
        var body = new GameObject("Body");
        body.transform.SetParent(root.transform, false);
        AddShape(body, PrimitiveType.Sphere, new Vector3(0f, 0.8f, 0f), new Vector3(3f, 1.2f, 2.4f), orange);
        // The shell: pivot at its back edge so it lifts open like a lid.
        var shellPivot = new GameObject("Shell");
        shellPivot.transform.SetParent(body.transform, false);
        shellPivot.transform.localPosition = new Vector3(0f, 1.1f, -1.4f);
        AddShape(shellPivot, PrimitiveType.Sphere, new Vector3(0f, 0.15f, 1.4f), new Vector3(3.6f, 1.3f, 3f), grey);
        Vector3[] barnacles = { new Vector3(0.8f, 0.75f, 1.6f), new Vector3(-0.9f, 0.7f, 1.1f), new Vector3(0.2f, 0.8f, 0.6f),
                                new Vector3(-0.4f, 0.75f, 2.1f), new Vector3(1.1f, 0.6f, 0.7f) };
        foreach (Vector3 b in barnacles) AddShape(shellPivot, PrimitiveType.Sphere, b, Vector3.one * 0.28f, barnacle);
        for (int i = 0; i < 2; i++)   // shown one by one as he loses rounds
        {
            var c = new GameObject($"Crack{i + 1}");
            c.transform.SetParent(shellPivot.transform, false);
            AddShape(c, PrimitiveType.Cube, new Vector3(i == 0 ? 0.5f : -0.6f, 0.79f, 1.4f), new Vector3(0.08f, 0.04f, 1.6f), crack,
                     new Vector3(0f, i == 0 ? 25f : -30f, 0f));
        }
        // Claws: the big one on his right, the small one on his left; eye stalks; six legs.
        var big = new GameObject("ClawBig");
        big.transform.SetParent(body.transform, false);
        big.transform.localPosition = new Vector3(1.3f, 0.8f, 1.2f);
        AddShape(big, PrimitiveType.Sphere, new Vector3(0.2f, 0f, 0.7f), new Vector3(1.1f, 0.75f, 1.5f), orange);
        var small = new GameObject("ClawSmall");
        small.transform.SetParent(body.transform, false);
        small.transform.localPosition = new Vector3(-1.2f, 0.8f, 1.1f);
        AddShape(small, PrimitiveType.Sphere, new Vector3(-0.1f, 0f, 0.5f), new Vector3(0.7f, 0.5f, 1f), orange);
        foreach (float x in new[] { -0.35f, 0.35f })
        {
            AddShape(body, PrimitiveType.Cylinder, new Vector3(x, 1.5f, 1.05f), new Vector3(0.1f, 0.3f, 0.1f), orange);
            AddShape(body, PrimitiveType.Sphere, new Vector3(x, 1.85f, 1.05f), Vector3.one * 0.22f, eye);
        }
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < 3; i++)
                AddShape(body, PrimitiveType.Cube, new Vector3(1.6f * side, 0.35f, -0.7f + i * 0.6f), new Vector3(1.4f, 0.15f, 0.15f),
                         orange, new Vector3(0f, 0f, -25f * side));

        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.9f, 0.2f);
        box.size = new Vector3(3.8f, 1.8f, 3.6f);
        var rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        root.AddComponent<NetworkObject>();
        var netTransform = root.AddComponent<NetworkTransform>();
        SetField(netTransform, "_clientAuthoritative", false);
        var boss = root.AddComponent<SnapjawBoss>();
        SetField(boss, "trophy", AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/SnapjawShell.asset"));
        SetField(boss, "emberHeart", AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/EmberHeart.asset"));
        GameObject crab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CreatureFolder}/Crab.prefab");
        if (crab != null) SetField(boss, "crabPrefab", crab.GetComponent<NetworkObject>());

        Vector3 facing = Vector3.ProjectOnPlane(-sceneView.camera.transform.forward, Vector3.up);
        root.transform.SetPositionAndRotation(hit.point, Quaternion.LookRotation(facing.sqrMagnitude > 0.001f ? facing : Vector3.forward));
        Selection.activeGameObject = root;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[ItemTools] Old Snapjaw added (asleep). Select him to see his arena circle (12.5 m). Save the scene.", root);
    }

    // Four coral pillars round Old Snapjaw (7 m out, at the diagonals of the way he faces), handed to his Pillars list.
    // Placeholder look: a coral-pink column with knobs, 3.2 m tall; the Top breaks off and leaves a stump and rubble.
    // Running it again replaces the old ones. Move them about freely afterwards (keep them inside his circle).
    [MenuItem("Lanternwake/Combat/Add Coral Pillars Round Old Snapjaw")]
    private static void AddCoralPillars()
    {
        SnapjawBoss boss = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<SnapjawBoss>() : null;
        if (boss == null) boss = Object.FindAnyObjectByType<SnapjawBoss>();
        if (boss == null) { EditorUtility.DisplayDialog("Coral Pillars", "Add Old Snapjaw first (Lanternwake → Combat → Add Old Snapjaw At Scene View).", "OK"); return; }

        var so = new SerializedObject(boss);
        SerializedProperty list = so.FindProperty("pillars");
        if (list.arraySize > 0)
        {
            if (!EditorUtility.DisplayDialog("Coral Pillars", "Old Snapjaw already has pillars. Replace them?", "Replace", "Cancel")) return;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is CoralPillar old)
                {
                    Transform group = old.transform.parent;
                    Undo.DestroyObjectImmediate(old.gameObject);
                    if (group != null && group.childCount == 0 && group.name == "Snapjaw Pillars") Undo.DestroyObjectImmediate(group.gameObject);
                }
        }

        EnsureFolders();
        Material coral = PlaceholderMaterial("Coral_Pink_Mat", new Color32(0xE0, 0x7A, 0x6B, 0xFF));
        Material knob = PlaceholderMaterial("Coral_Knob_Mat", new Color32(0xF2, 0xB0, 0x8E, 0xFF));
        Material rubbleMat = PlaceholderMaterial("Coral_Rubble_Mat", new Color32(0xB8, 0x62, 0x55, 0xFF));

        var root = new GameObject("Snapjaw Pillars");
        Undo.RegisterCreatedObjectUndo(root, "Add Coral Pillars");
        Vector3 centre = boss.transform.position;
        Physics.SyncTransforms();
        list.arraySize = 4;
        for (int i = 0; i < 4; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 45f + 90f * i, 0f) * Vector3.ProjectOnPlane(boss.transform.forward, Vector3.up).normalized;
            Vector3 at = centre + dir * 7f;
            at.y = GroundUnder(at, centre.y, boss.transform) - 0.2f;   // sunk a little into the sand

            var pillar = new GameObject($"Coral Pillar {i + 1}");
            pillar.transform.SetParent(root.transform, false);
            pillar.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            // The stump (stays when it breaks)
            AddShape(pillar, PrimitiveType.Cylinder, new Vector3(0f, 0.4f, 0f), new Vector3(1.8f, 0.4f, 1.8f), coral);
            var stumpBox = pillar.AddComponent<BoxCollider>();
            stumpBox.center = new Vector3(0f, 0.4f, 0f);
            stumpBox.size = new Vector3(1.6f, 0.8f, 1.6f);
            // The top (breaks off)
            var top = new GameObject("Top");
            top.transform.SetParent(pillar.transform, false);
            AddShape(top, PrimitiveType.Cylinder, new Vector3(0f, 2f, 0f), new Vector3(1.5f, 1.2f, 1.5f), coral);
            AddShape(top, PrimitiveType.Sphere, new Vector3(0f, 3.2f, 0f), new Vector3(1.6f, 0.7f, 1.6f), coral);
            Vector3[] knobs = { new Vector3(0.7f, 1.6f, 0.2f), new Vector3(-0.6f, 2.3f, 0.4f), new Vector3(0.2f, 2.8f, -0.7f),
                                new Vector3(-0.3f, 1.2f, -0.7f), new Vector3(0.5f, 3.4f, 0.3f) };
            foreach (Vector3 k in knobs) AddShape(top, PrimitiveType.Sphere, k, Vector3.one * 0.45f, knob);
            var topCapsule = top.AddComponent<CapsuleCollider>();
            topCapsule.center = new Vector3(0f, 2.1f, 0f);
            topCapsule.radius = 0.8f;
            topCapsule.height = 2.8f;
            // Rubble (shown once broken)
            var rubble = new GameObject("Rubble");
            rubble.transform.SetParent(pillar.transform, false);
            for (int r = 0; r < 6; r++)
            {
                float a = r / 6f * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                float d = Random.Range(1.1f, 2f);
                AddShape(rubble, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * d, 0.2f, Mathf.Sin(a) * d),
                         new Vector3(Random.Range(0.4f, 0.7f), Random.Range(0.25f, 0.4f), Random.Range(0.4f, 0.7f)), rubbleMat);
            }
            rubble.SetActive(false);

            var cp = pillar.AddComponent<CoralPillar>();
            SetField(cp, "top", top);
            SetField(cp, "rubble", rubble);
            list.GetArrayElementAtIndex(i).objectReferenceValue = cp;
        }
        so.ApplyModifiedProperties();
        Selection.activeGameObject = root;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[ItemTools] 4 coral pillars added round Old Snapjaw and set on his Pillars list. Save the scene.", root);
    }

    // The ground at this point (not Old Snapjaw himself); `fallback` if there's none.
    private static float GroundUnder(Vector3 p, float fallback, Transform ignore)
    {
        float best = float.MaxValue, y = fallback;
        foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, fallback + 30f, p.z), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= best || h.collider.transform.IsChildOf(ignore)) continue;
            best = h.distance;
            y = h.point.y;
        }
        return y;
    }

    // ==================================================================== week 7: eel and crab (placeholders)

    private const string CreatureFolder = "Assets/Prefabs/Creatures";

    // Placeholder Eel and Crab prefabs (networked creatures) until the Tripo models are in. Safe to run again:
    // the prefabs are rebuilt, keeping FishNet's path hash.
    [MenuItem("Lanternwake/Combat/Create Eel And Crab")]
    internal static void CreateEelAndCrab()
    {
        EnsureFolders();
        if (!AssetDatabase.IsValidFolder(CreatureFolder)) { Directory.CreateDirectory(CreatureFolder); AssetDatabase.Refresh(); }
        Material green = PlaceholderMaterial("Eel_Green_Mat", new Color32(0x2E, 0x5A, 0x4A, 0xFF));
        Material orange = PlaceholderMaterial("Crab_Orange_Mat", new Color32(0xD9, 0x64, 0x3A, 0xFF));
        Material eye = PlaceholderMaterial("Creature_Eye_Mat", new Color32(0x0F, 0x1B, 0x26, 0xFF));

        // Eel: six body pieces along +Z (head first), 2.4 m long, swaying side to side (EelBrain).
        var eel = new GameObject("Eel");
        float[] z = { 1.0f, 0.6f, 0.2f, -0.2f, -0.6f, -1.0f };
        for (int i = 0; i < z.Length; i++)
        {
            float w = Mathf.Lerp(0.42f, 0.18f, i / (z.Length - 1f));
            var seg = new GameObject($"Segment{i}");
            seg.transform.SetParent(eel.transform, false);
            seg.transform.localPosition = new Vector3(0f, 0f, z[i]);
            AddShape(seg, PrimitiveType.Sphere, Vector3.zero, new Vector3(w, w * 0.8f, 0.55f), green);
            if (i == 0)
            {
                AddShape(seg, PrimitiveType.Sphere, new Vector3(0.13f, 0.1f, 0.12f), Vector3.one * 0.08f, eye);
                AddShape(seg, PrimitiveType.Sphere, new Vector3(-0.13f, 0.1f, 0.12f), Vector3.one * 0.08f, eye);
            }
        }
        var eelShape = eel.AddComponent<CapsuleCollider>();
        eelShape.direction = 2; eelShape.radius = 0.22f; eelShape.height = 2.4f;
        SaveCreature(eel, 3f, typeof(EelBrain), "EelFillet", "EelFang");

        // Crab: a flat orange shell on six legs, two claws in front (+Z), 0.9 m across.
        var crab = new GameObject("Crab");
        AddShape(crab, PrimitiveType.Sphere, new Vector3(0f, 0.25f, 0f), new Vector3(0.7f, 0.3f, 0.55f), orange);
        AddShape(crab, PrimitiveType.Sphere, new Vector3(0.12f, 0.42f, 0.22f), Vector3.one * 0.07f, eye);
        AddShape(crab, PrimitiveType.Sphere, new Vector3(-0.12f, 0.42f, 0.22f), Vector3.one * 0.07f, eye);
        foreach (float side in new[] { -1f, 1f })
        {
            var claw = new GameObject(side < 0 ? "ClawL" : "ClawR");
            claw.transform.SetParent(crab.transform, false);
            claw.transform.localPosition = new Vector3(0.3f * side, 0.25f, 0.3f);
            AddShape(claw, PrimitiveType.Sphere, new Vector3(0.1f * side, 0f, 0.12f), new Vector3(0.22f, 0.14f, 0.28f), orange);
            for (int i = 0; i < 3; i++)
            {
                var leg = new GameObject($"Leg{(side < 0 ? 0 : 3) + i}");
                leg.transform.SetParent(crab.transform, false);
                leg.transform.localPosition = new Vector3(0.36f * side, 0.12f, -0.15f + i * 0.15f);
                AddShape(leg, PrimitiveType.Cube, Vector3.zero, new Vector3(0.4f, 0.04f, 0.04f), orange, new Vector3(0f, 0f, -25f * side));
            }
        }
        var crabShape = crab.AddComponent<BoxCollider>();
        crabShape.center = new Vector3(0f, 0.25f, 0.05f);
        crabShape.size = new Vector3(0.95f, 0.4f, 0.75f);
        SaveCreature(crab, 2f, typeof(CrabBrain), "CrabClaw", "CrabShell");

        AssetDatabase.SaveAssets();
        Debug.Log($"[ItemTools] Eel and Crab placeholders ready in {CreatureFolder}. " +
                  "Next: Lanternwake → Combat → Add Eel Spawner / Add Crab Spawner At Scene View.");
    }

    // Networking, physics and the creature parts around a placeholder body, saved as a prefab.
    private static void SaveCreature(GameObject root, float health, System.Type brain, params string[] dropItems)
    {
        var body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        string path = $"{CreatureFolder}/{root.name}.prefab";
        var previous = AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
        var nob = root.AddComponent<NetworkObject>();
        if (previous != null && previous.AssetPathHash != 0) nob.SetAssetPathHash(previous.AssetPathHash);
        var netTransform = root.AddComponent<NetworkTransform>();
        SetField(netTransform, "_clientAuthoritative", false);   // the host moves creatures
        var creature = root.AddComponent<Creature>();
        // Its parts (Create Creature Parts makes them); until then the old stand-ins (Glass Float / Pearl Clam).
        var drops = new List<ItemData>();
        foreach (string id in dropItems)
        {
            ItemData d = AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/{id}.asset");
            if (d != null) drops.Add(d);
        }
        if (drops.Count == 0) drops.Add(AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/{(brain == typeof(EelBrain) ? "GlassFloat" : "PearlClam")}.asset"));
        creature.SetUpForTesting(health, 0f, drops.ToArray());
        root.AddComponent(brain);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    [MenuItem("Lanternwake/Combat/Add Eel Spawner At Scene View")]
    private static void AddEelSpawner() => AddSpawner("Eel", CreatureSpawner.Ground.Water, 3, new Vector3(300f, 20f, 300f));

    [MenuItem("Lanternwake/Combat/Add Crab Spawner At Scene View")]
    private static void AddCrabSpawner() => AddSpawner("Crab", CreatureSpawner.Ground.Beach, 4, new Vector3(140f, 30f, 140f));

    // A spawn area where the middle of the Scene view looks (open sea for eels, the middle of an island for crabs).
    private static void AddSpawner(string kind, CreatureSpawner.Ground ground, int count, Vector3 size)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>($"{CreatureFolder}/{kind}.prefab");
        if (prefab == null) { EditorUtility.DisplayDialog("Spawner", "Run Lanternwake → Combat → Create Eel And Crab first.", "OK"); return; }
        SceneView sceneView = SceneView.lastActiveSceneView;
        if (sceneView == null) { EditorUtility.DisplayDialog("Spawner", "Open a Scene view first.", "OK"); return; }
        Physics.SyncTransforms();
        Ray ray = sceneView.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Ocean ocean = Object.FindAnyObjectByType<Ocean>();
        float sea = ocean != null ? ocean.SeaLevel : 0f;
        Vector3 at;
        if (Physics.Raycast(ray, out RaycastHit hit, 3000f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y > sea) at = hit.point;
        else if (new Plane(Vector3.up, new Vector3(0f, sea, 0f)).Raycast(ray, out float d) && d < 3000f) at = ray.GetPoint(d);
        else { EditorUtility.DisplayDialog("Spawner", "Point the middle of the Scene view at the sea or an island.", "OK"); return; }
        at.y = sea;

        int n = 1;
        foreach (CreatureSpawner existing in Object.FindObjectsByType<CreatureSpawner>(FindObjectsSortMode.None))
            if (existing.name.StartsWith($"{kind}Spawner")) n++;
        var go = new GameObject($"{kind}Spawner_{n}");   // the name is its save id: keep it unique
        Undo.RegisterCreatedObjectUndo(go, $"Add {kind} Spawner");
        go.transform.position = at;
        var spawner = go.AddComponent<CreatureSpawner>();
        SetField(spawner, "prefab", prefab);
        SetField(spawner, "ground", (int)ground);
        SetField(spawner, "count", count);
        SetField(spawner, "size", size);
        Selection.activeGameObject = go;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log($"[ItemTools] {go.name} added ({count} {kind}s, box {size.x:F0} x {size.z:F0} m; resize Size on it). Save the scene.", go);
    }

    private static void AddShape(GameObject parent, PrimitiveType type, Vector3 position, Vector3 scale, Material mat, Vector3 euler)
    {
        AddShape(parent, type, position, scale, mat);
        parent.transform.GetChild(parent.transform.childCount - 1).localRotation = Quaternion.Euler(euler);
    }

    // Every "Use = Light" item (the lantern) gets a glowing copy of its model's material, swapped in while it's lit
    // (ItemGlow). Emission map = its own colour texture, so bright parts (the glass) glow and the dark frame stays dark.
    // Made once next to the original as <Material>_Lit; tune its Emission colour/intensity there. Safe to run again.
    [MenuItem("Lanternwake/Items/Make Lit Material For Light Items")]
    private static void MakeLitMaterials()
    {
        int made = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:ItemData", new[] { DataFolder }))
        {
            var data = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if (data == null || data.use != ItemUse.Light || data.heldModel == null) continue;
            Renderer r = data.heldModel.GetComponentInChildren<Renderer>(true);
            Material normal = r != null ? r.sharedMaterial : null;
            if (normal == null) { Debug.LogWarning($"[ItemTools] {data.name}: its model has no material to copy.", data); continue; }

            string normalPath = AssetDatabase.GetAssetPath(normal);
            string folder = string.IsNullOrEmpty(normalPath) || normalPath.EndsWith(".fbx") ? PlaceholderFolder : System.IO.Path.GetDirectoryName(normalPath).Replace('\\', '/');
            string litPath = $"{folder}/{normal.name}_Lit.mat";
            var lit = AssetDatabase.LoadAssetAtPath<Material>(litPath);
            if (lit == null)
            {
                lit = new Material(normal) { name = $"{normal.name}_Lit" };
                lit.EnableKeyword("_EMISSION");
                lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (lit.HasProperty("_BaseMap")) lit.SetTexture("_EmissionMap", lit.GetTexture("_BaseMap"));
                lit.SetColor("_EmissionColor", data.lightColour * 1.6f);   // above 1 = HDR: bloom makes it shine
                AssetDatabase.CreateAsset(lit, litPath);
            }
            data.litMaterial = lit;
            EditorUtility.SetDirty(data);
            made++;
            Debug.Log($"[ItemTools] {data.name}: glows with {litPath} while lit (tune its Emission there).", lit);
        }
        AssetDatabase.SaveAssets();
        if (made == 0) Debug.LogWarning("[ItemTools] No Use = Light item with a model found in " + DataFolder);
    }

    [MenuItem("Lanternwake/Items/Make Item Icons")]
    private static void MakeAllIcons()
    {
        string[] guids = AssetDatabase.FindAssets("t:ItemData", new[] { DataFolder });
        foreach (string guid in guids) MakeIcon(AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid)));
        Debug.Log($"[ItemTools] Redrew {guids.Length} item icon(s) in {IconFolder}.");
    }

    // ==================================================================== building an item

    // Makes (or updates, keeping your edits to name/value) the ItemData, the world prefab and the held prefab.
    private static ItemData CreateItem(GameObject model, string itemName, bool heavy, string displayName = null, int value = 1)
    {
        EnsureFolders();
        string dataPath = $"{DataFolder}/{itemName}.asset";
        ItemData data = AssetDatabase.LoadAssetAtPath<ItemData>(dataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<ItemData>();
            data.displayName = displayName ?? ObjectNames.NicifyVariableName(itemName);
            data.seaGlassValue = value;
            data.heavy = heavy;
            AssetDatabase.CreateAsset(data, dataPath);
        }

        // Held: just the model, no colliders.
        GameObject held = Instantiate(model);
        held.name = itemName + "_Held";
        StripColliders(held);
        data.heldModel = PrefabUtility.SaveAsPrefabAsset(held, $"{PrefabFolder}/{itemName}_Held.prefab");
        Object.DestroyImmediate(held);

        // World: physics + networking around the model. Box collider fitted to the model.
        var root = new GameObject(itemName);
        GameObject look = Instantiate(model);
        look.name = "Model";
        look.transform.SetParent(root.transform, false);
        StripColliders(look);
        Bounds bounds = RendererBounds(root);
        var box = root.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = Vector3.Max(bounds.size, Vector3.one * 0.05f);
        var body = root.AddComponent<Rigidbody>();
        body.mass = heavy ? 20f : 2f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;   // thrown items don't pass through thin rails
        // Re-saving replaces the prefab's NetworkObject, which would wipe the path hash FishNet gave it (FishNet only
        // hashes newly ADDED prefabs) → "same assetPath hash of 0" errors. Carry the old hash over.
        string worldPath = $"{PrefabFolder}/{itemName}.prefab";
        var previous = AssetDatabase.LoadAssetAtPath<NetworkObject>(worldPath);
        var nob = root.AddComponent<NetworkObject>();
        if (previous != null && previous.AssetPathHash != 0) nob.SetAssetPathHash(previous.AssetPathHash);
        var netTransform = root.AddComponent<NetworkTransform>();
        SetField(netTransform, "_clientAuthoritative", false);   // the host simulates items
        SetField(netTransform, "_synchronizeParent", true);      // week 4 step 3: items riding the boat
        var worldItem = root.AddComponent<WorldItem>();
        SetField(worldItem, "data", data);
        data.worldPrefab = PrefabUtility.SaveAsPrefabAsset(root, worldPath);
        Object.DestroyImmediate(root);

        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        return data;
    }

    // Starting hold values for a test item — only while its values are still the defaults, so your own tuning is kept.
    private static void ApplyHoldPreset(ItemData item, Vector3 hand, Vector3 hold, float viewScale,
                                        float? grip = null, Vector3? gripOffset = null,
                                        Vector3? handRotation = null, Vector3? holdRotation = null)
    {
        var fresh = ScriptableObject.CreateInstance<ItemData>();
        bool untouched = item.handPosition == fresh.handPosition && item.holdPosition == fresh.holdPosition &&
                         Mathf.Approximately(item.viewScale, fresh.viewScale) && item.gripOffset == fresh.gripOffset &&
                         Mathf.Approximately(item.grip, fresh.grip);
        Object.DestroyImmediate(fresh);
        if (!untouched) return;
        item.handPosition = hand;
        item.holdPosition = hold;
        item.viewScale = viewScale;
        if (grip.HasValue) item.grip = grip.Value;
        if (gripOffset.HasValue) item.gripOffset = gripOffset.Value;
        if (handRotation.HasValue) item.handRotation = handRotation.Value;
        if (holdRotation.HasValue) item.holdRotation = holdRotation.Value;
        EditorUtility.SetDirty(item);
        AssetDatabase.SaveAssets();
    }

    // Sets what left mouse does, unless you've already chosen something. True if it was set now.
    private static bool SetUse(ItemData item, ItemUse use)
    {
        if (item.use != ItemUse.None) return false;
        item.use = use;
        EditorUtility.SetDirty(item);
        return true;
    }

    // A small, warm, unlit glow for the lantern's flame (bright enough to bloom if bloom is on).
    private static Material FlameMaterial()
    {
        EnsureFolders();
        string path = $"{PlaceholderFolder}/Flame_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", new Color(1f, 0.62f, 0.25f) * 2.5f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private const float CrateSize = 0.45f;

    // A plain wooden crate from Unity shapes (pivot in its middle), until a real model exists.
    private static GameObject MakeCratePlaceholder()
    {
        EnsureFolders();
        Material wood = PlaceholderMaterial("Crate_Wood_Mat", new Color32(0xA8, 0x78, 0x48, 0xFF));
        Material frame = PlaceholderMaterial("Crate_Frame_Mat", new Color32(0x6B, 0x47, 0x28, 0xFF));
        var crate = new GameObject("Crate_Placeholder");
        float s = CrateSize, e = s * 0.5f, t = 0.04f;   // size, half size, frame thickness
        AddShape(crate, PrimitiveType.Cube, Vector3.zero, Vector3.one * (s - 0.01f), wood);
        // Dark frame along the 12 edges.
        foreach (float a in new[] { -e, e })
            foreach (float b in new[] { -e, e })
            {
                AddShape(crate, PrimitiveType.Cube, new Vector3(0f, a, b), new Vector3(s, t, t), frame);
                AddShape(crate, PrimitiveType.Cube, new Vector3(a, 0f, b), new Vector3(t, s, t), frame);
                AddShape(crate, PrimitiveType.Cube, new Vector3(a, b, 0f), new Vector3(t, t, s), frame);
            }
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(crate, $"{PlaceholderFolder}/Crate_Placeholder.prefab");
        Object.DestroyImmediate(crate);
        return asset;
    }

    private static Material PlaceholderMaterial(string name, Color colour)
    {
        string path = $"{PlaceholderFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Smoothness", 0.15f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // A simple bronze bell from Unity shapes, until a real model exists. Saved as a model prefab like any import.
    private static GameObject MakeBellPlaceholder()
    {
        EnsureFolders();
        string matPath = $"{PlaceholderFolder}/Bell_Placeholder_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color32(0xC0, 0x8A, 0x2E, 0xFF));
            mat.SetFloat("_Metallic", 0.6f);
            mat.SetFloat("_Smoothness", 0.55f);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        var bell = new GameObject("Bell_Placeholder");
        AddShape(bell, PrimitiveType.Cylinder, new Vector3(0f, 0.09f, 0f), new Vector3(0.14f, 0.07f, 0.14f), mat);    // body
        AddShape(bell, PrimitiveType.Cylinder, new Vector3(0f, 0.025f, 0f), new Vector3(0.2f, 0.025f, 0.2f), mat);    // flared rim
        AddShape(bell, PrimitiveType.Sphere, new Vector3(0f, 0.165f, 0f), new Vector3(0.14f, 0.07f, 0.14f), mat);     // rounded top
        AddShape(bell, PrimitiveType.Capsule, new Vector3(0f, 0.24f, 0f), new Vector3(0.045f, 0.05f, 0.045f), mat);   // handle
        AddShape(bell, PrimitiveType.Sphere, new Vector3(0f, 0.005f, 0f), new Vector3(0.04f, 0.04f, 0.04f), mat);     // clapper
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(bell, $"{PlaceholderFolder}/Bell_Placeholder.prefab");
        Object.DestroyImmediate(bell);
        return asset;
    }

    private static void AddShape(GameObject parent, PrimitiveType type, Vector3 position, Vector3 scale, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent.transform, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // ==================================================================== icons

    // Photographs the held model twice (on black, then on white): the difference gives a clean transparent background.
    private static void MakeIcon(ItemData item)
    {
        if (item == null || item.heldModel == null) return;
        EnsureFolders();
        Texture2D onBlack = Shoot(item.heldModel, Color.black), onWhite = Shoot(item.heldModel, Color.white);
        if (onBlack == null || onWhite == null) { Debug.LogWarning($"[ItemTools] Couldn't draw an icon for {item.name}."); return; }

        var icon = new Texture2D(onBlack.width, onBlack.height, TextureFormat.RGBA32, false);
        Color[] b = onBlack.GetPixels(), w = onWhite.GetPixels(), result = new Color[b.Length];
        for (int i = 0; i < b.Length; i++)
        {
            float alpha = Mathf.Clamp01(1f - ((w[i].r - b[i].r) + (w[i].g - b[i].g) + (w[i].b - b[i].b)) / 3f);
            result[i] = alpha > 0.001f ? new Color(b[i].r / alpha, b[i].g / alpha, b[i].b / alpha, alpha) : Color.clear;
        }
        icon.SetPixels(result);
        string path = $"{IconFolder}/{item.name}_Icon.png";
        File.WriteAllBytes(path, icon.EncodeToPNG());
        Object.DestroyImmediate(icon);
        Object.DestroyImmediate(onBlack);
        Object.DestroyImmediate(onWhite);

        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = IconSize;
        importer.SaveAndReimport();
        item.icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        EditorUtility.SetDirty(item);
        AssetDatabase.SaveAssets();
    }

    private static Texture2D Shoot(GameObject model, Color background)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            GameObject subject = Object.Instantiate(model);
            preview.AddSingleGO(subject);
            Bounds bounds = RendererBounds(subject);
            Camera cam = preview.camera;
            var view = Quaternion.Euler(20f, -35f, 0f);                         // a little from above and to the side
            cam.fieldOfView = 30f;
            float distance = bounds.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            cam.transform.SetPositionAndRotation(bounds.center - view * Vector3.forward * distance, view);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = distance * 4f + 10f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            preview.lights[0].intensity = 1.3f;
            preview.lights[0].transform.rotation = Quaternion.Euler(40f, -40f, 0f);
            preview.lights[1].intensity = 0.6f;
            preview.lights[1].transform.rotation = Quaternion.Euler(-20f, 140f, 0f);
            preview.ambientColor = new Color(0.35f, 0.35f, 0.4f);

            preview.BeginStaticPreview(new Rect(0, 0, IconSize, IconSize));
            preview.Render(true);                                               // true = through URP, like the game
            return preview.EndStaticPreview();
        }
        finally
        {
            preview.Cleanup();
        }
    }

    // ==================================================================== helpers

    // A plain (unpacked) copy of the model, so parts can be removed and the saved prefab doesn't depend on the model's.
    private static GameObject Instantiate(GameObject model)
    {
        if (PrefabUtility.GetPrefabAssetType(model) == PrefabAssetType.NotAPrefab) return Object.Instantiate(model);
        var copy = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        return copy;
    }

    private static void StripColliders(GameObject go)
    {
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
    }

    private static Bounds RendererBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.2f);
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    private static void SetField(Object target, string field, object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning($"[ItemTools] {target.GetType().Name} has no field '{field}'."); return; }
        if (value is bool b) p.boolValue = b;
        else if (value is int i && p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = i;
        else if (value is int n) p.intValue = n;
        else if (value is float f) p.floatValue = f;
        else if (value is Vector3 v) p.vector3Value = v;
        else if (value is Object o) p.objectReferenceValue = o;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureFolders()
    {
        bool made = false;
        foreach (string folder in new[] { DataFolder, PrefabFolder, IconFolder, PlaceholderFolder })
            if (!AssetDatabase.IsValidFolder(folder)) { Directory.CreateDirectory(folder); made = true; }
        if (made) AssetDatabase.Refresh();
    }
}
