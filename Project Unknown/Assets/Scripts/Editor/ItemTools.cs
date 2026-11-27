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
