// Lanternwake - PropsSetup
// Lanternwake → Art → Set Up Week 6 Props: one click for the Batch 3 + 4 Tripo props (24 Nov) once clean_ai_part.py has
// put their FBX + base-colour PNG into Assets/Art:
//   1. every prop gets the usual import settings and its own URP Lit material (Set Up Selected Parts);
//   2. the Repair Hammer and Repair Patch items switch to the new models (Create Item From Selected Model keeps their
//      names, values, hold values and repair use; held, world and shelf copies all follow);
//   3. the new hammer gets its grip, worked out from the model in Blender (see HammerGrip below).
// The radar, map table, dock and shop pick up their models through their own Build/Add menus afterwards.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class PropsSetup
{
    private static readonly string[] Props =
    {
        "Assets/Art/Items/RepairHammer.fbx", "Assets/Art/Items/RepairPatch.fbx",
        "Assets/Art/Boat/Radar/RadarConsole.fbx", "Assets/Art/Boat/Radar/RadarDish.fbx", "Assets/Art/Boat/MapTable/MapTable.fbx",
        "Assets/Art/World/Dock/SellBell.fbx", "Assets/Art/World/Dock/SellSign.fbx", "Assets/Art/World/Dock/DockSection.fbx",
        "Assets/Art/World/Dock/DockSteps.fbx", "Assets/Art/World/Dock/DockPost.fbx", "Assets/Art/World/Dock/Bollard.fbx",
        "Assets/Art/World/Shop/ShopWall.fbx", "Assets/Art/World/Shop/ShopFront.fbx", "Assets/Art/World/Shop/ShopRoof.fbx",
        "Assets/Art/World/Shop/ShopCounter.fbx", "Assets/Art/World/Shop/ShopShelf.fbx",
    };
    private static readonly string[] ItemModels = { "Assets/Art/Items/RepairHammer.fbx", "Assets/Art/Items/RepairPatch.fbx" };

    [MenuItem("Lanternwake/Art/Set Up Week 6 Props")]
    private static void SetUp()
    {
        var missing = Props.Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p) == null).ToList();
        if (missing.Count > 0)
        {
            EditorUtility.DisplayDialog("Set Up Week 6 Props", "Not found (let Unity finish importing first):\n\n" + string.Join("\n", missing), "OK");
            return;
        }

        // 1. Materials and import settings, exactly as the Set Up Selected Parts menu does them.
        Selection.objects = Props.Select(p => (Object)AssetDatabase.LoadAssetAtPath<GameObject>(p)).ToArray();
        EditorApplication.ExecuteMenuItem("Lanternwake/Art/Set Up Selected Parts");

        // 2. The two tools take their new models (their item data is kept).
        Selection.objects = ItemModels.Select(p => (Object)AssetDatabase.LoadAssetAtPath<GameObject>(p)).ToArray();
        EditorApplication.ExecuteMenuItem("Lanternwake/Items/Create Item From Selected Model");

        // 3. The hammer's grip for the new model.
        string hammer = HammerGrip();
        Selection.objects = new Object[0];
        Debug.Log($"[PropsSetup] {Props.Length} props set up; Repair Hammer and Repair Patch use the new models. {hammer}");
    }

    // Measured 24 Nov in Blender (RepairHammer.glb, made 0.28 m long so its chunky rope grip is ~7.7 cm across, pivot at
    // its middle): it lies flat with the head at one end (Unity +X), the striking face towards Unity +Z and the claw
    // towards -Z, and the middle of the rope grip on the handle's centre line at (-0.056, -0.016, 0.028), radius 3.8 cm.
    // In the fist (24 Nov, from Chu's screenshots: in this hand pose the fingers point across your view and the back of
    // the hand faces forward): head up (+X -> the thumb side, +Y), striking face forward (+Z -> the back of the hand, +X),
    // i.e. Euler (0, 90, 90), the rope in the middle of the fist, and the fingers wrapping round it (Handle Radius).
    // The bell's wooden handle (Bell.fbx, measured the same day where the fist holds it): radius 2.7 cm.
    private static string HammerGrip()
    {
        var item = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Resources/Items/RepairHammer.asset");
        if (item == null) return "(RepairHammer item not found: grip not set.)";
        item.holdRotation = new Vector3(0f, 90f, 90f);
        item.holdPosition = new Vector3(-0.029f, 0.056f, 0.014f);
        item.handleRadius = 0.038f;
        item.grip = 1f;
        item.thumbWrap = 2.2f;
        item.repair = RepairUse.Hammer;
        EditorUtility.SetDirty(item);
        var bell = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Resources/Items/Bell.asset");
        if (bell != null) { bell.handleRadius = 0.027f; EditorUtility.SetDirty(bell); }
        AssetDatabase.SaveAssets();
        return "Hammer grip set (head up, striking face forward, fingers round the rope); the bell's fingers wrap its handle.";
    }
}
