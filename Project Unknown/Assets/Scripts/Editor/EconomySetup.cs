// Lanternwake - EconomySetup
// Lanternwake → Economy → Add Sell Zone To Selected Dock: builds the dock's sell zone (week 6) in one click.
//   Selected Dock → child "SellZone": a 1.6 × 3 m trigger box on the planks, on the side away from the boat, so the
//       walkway beside the boat stays free (layer Ignore Raycast; NetworkObject + SellZone), an amber border on the
//       planks, a sign at the zone's outer edge facing the walkway (TextMeshPro), and the bell on a post at the zone's
//       sea end (the Bell model; its trigger box is what you look at to sell).
//   Scene: "CrewPurse" (NetworkObject + CrewPurse), if there isn't one yet.
// Running it again rebuilds the zone (the old one is removed first). Placeholder shapes until the props arrive.
// BuildSellZone is shared with ShopBuilder (the zone on a shop's porch).
using FishNet.Object;
using TMPro;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EconomySetup
{
    private const string Folder = "Assets/Art/World/Dock";
    private const string BellModel = "Assets/Art/Items/Bell.fbx";
    private const float ZoneWidth = 1.6f, ZoneLength = 3f, ZoneHeight = 1.2f;
    private const int IgnoreRaycast = 2;

    [MenuItem("Lanternwake/Economy/Add Sell Zone To Selected Dock")]
    private static void AddSellZone()
    {
        Dock dock = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<Dock>() : null;
        if (dock == null)
        {
            EditorUtility.DisplayDialog("Add Sell Zone", "Select the Dock in the Hierarchy first (the object with the Dock component).", "OK");
            return;
        }

        // The dock's walkable box (DockBuilder's "Deck"): its top is the plank surface, its width and length the dock's.
        BoxCollider deckBox = dock.transform.Find("Deck") != null ? dock.transform.Find("Deck").GetComponent<BoxCollider>() : null;
        float deckTop = deckBox != null ? deckBox.center.y + deckBox.size.y * 0.5f : 1.2f;
        float halfWidth = deckBox != null ? deckBox.size.x * 0.5f : 1.5f;
        float length = deckBox != null ? deckBox.size.z : 22f;
        // The boat moors on one side (MooringPoint x > 0 = right): the zone goes on the other side, level with the boat.
        Vector3 mooring = dock.MooringPoint != null ? dock.MooringPoint.localPosition : new Vector3(5.2f, 0f, length * 0.55f);
        float boatSide = Mathf.Sign(mooring.x == 0f ? 1f : mooring.x);
        float zoneX = -boatSide * (halfWidth - 0.05f - ZoneWidth * 0.5f);
        float zoneZ = Mathf.Clamp(mooring.z - 2f, ZoneLength * 0.5f + 1f, length - ZoneLength * 0.5f - 1f);

        Transform old = dock.transform.Find("SellZone");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        SellZone zone = BuildSellZone(dock.transform, new Vector3(zoneX, deckTop, zoneZ), Quaternion.identity,
                                      ZoneWidth, ZoneLength, outerSide: -boatSide);
        string purseNote = EnsureNetworkSingleton<CrewPurse>("CrewPurse", dock.gameObject.scene) ? "created CrewPurse" : "CrewPurse already in the scene";

        Selection.activeGameObject = zone.gameObject;
        EditorSceneManager.MarkSceneDirty(dock.gameObject.scene);
        Debug.Log($"[EconomySetup] Sell zone ready on '{dock.name}' ({purseNote}). Press Ctrl+S to save the scene.", zone);
    }

    /// <summary>A sell zone (trigger box + NetworkObject + SellZone, amber border, sign, bell) at localPosition on
    /// parent, its floor at that point. outerSide = which local X side (+1 / -1) gets the sign and the bell post;
    /// the other side is where people walk and read the sign from.</summary>
    internal static SellZone BuildSellZone(Transform parent, Vector3 localPosition, Quaternion localRotation,
                                           float width, float length, float outerSide)
    {
        float inner = -outerSide;   // towards the walkway
        Material wood = Mat("Dock_Post_Mat", new Color32(0x5E, 0x44, 0x30, 0xFF));
        Material amber = Mat("SellZone_Mat", new Color32(0xF5, 0xA6, 0x23, 0xFF));

        // ---- The zone: trigger box + NetworkObject + SellZone ----
        var zone = new GameObject("SellZone");
        Undo.RegisterCreatedObjectUndo(zone, "Add sell zone");
        zone.transform.SetParent(parent, false);
        zone.transform.localPosition = localPosition;
        zone.transform.localRotation = localRotation;
        zone.layer = IgnoreRaycast;   // the look ray (PlayerInteractor) skips it; items and players pass through (trigger)
        var box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, ZoneHeight * 0.5f, 0f);
        box.size = new Vector3(width, ZoneHeight, length);
        zone.AddComponent<NetworkObject>();
        SellZone sellZone = zone.AddComponent<SellZone>();

        // ---- Amber border lying on the floor ----
        Transform border = Child(zone.transform, "Border");
        const float strip = 0.07f, thick = 0.012f;
        float hx = width * 0.5f, hz = length * 0.5f;
        foreach (float x in new[] { -hx + strip * 0.5f, hx - strip * 0.5f })
            Shape(border, PrimitiveType.Cube, new Vector3(x, thick * 0.5f, 0f), new Vector3(strip, thick, length), amber, false);
        foreach (float z in new[] { -hz + strip * 0.5f, hz - strip * 0.5f })
            Shape(border, PrimitiveType.Cube, new Vector3(0f, thick * 0.5f, z), new Vector3(width - strip * 2f, thick, strip), amber, false);

        // ---- Sign on the outer edge, facing the walkway ----
        Transform sign = Child(zone.transform, "Sign");
        sign.localPosition = new Vector3(outerSide * (hx - 0.05f), 0f, 0f);   // on the outer strip
        sign.localRotation = Quaternion.LookRotation(new Vector3(inner, 0f, 0f));   // +Z of the sign = towards the walkway
        Shape(sign, PrimitiveType.Cylinder, new Vector3(0f, 0.75f, -0.05f), new Vector3(0.1f, 0.75f, 0.1f), wood, true);
        Shape(sign, PrimitiveType.Cube, new Vector3(0f, 1.45f, 0f), new Vector3(1.3f, 0.6f, 0.06f), wood, false);
        var textGo = new GameObject("SignText");
        textGo.transform.SetParent(sign, false);
        textGo.transform.localPosition = new Vector3(0f, 1.45f, 0.035f);
        textGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // TextMeshPro reads right when it faces away from you
        var text = textGo.AddComponent<TextMeshPro>();
        WorldFonts.Use(text);
        text.rectTransform.sizeDelta = new Vector2(1.2f, 0.52f);
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 0.4f;
        text.fontSizeMax = 2.2f;
        text.color = new Color32(0xF4, 0xEF, 0xE4, 0xFF);
        text.text = "<b>SELL ZONE</b>\n<size=60%>Put loot here, then ring the bell</size>";

        // ---- Bell on a post at the zone's far end, hanging over the zone ----
        Transform bellPost = Child(zone.transform, "Bell");
        bellPost.localPosition = new Vector3(outerSide * (hx - 0.25f), 0f, hz + 0.45f);
        Shape(bellPost, PrimitiveType.Cylinder, new Vector3(0f, 1.0f, 0f), new Vector3(0.12f, 1.0f, 0.12f), wood, true);
        Shape(bellPost, PrimitiveType.Cube, new Vector3(inner * 0.25f, 1.95f, 0f), new Vector3(0.6f, 0.07f, 0.07f), wood, false);
        Transform bell = MakeBell(bellPost);
        bell.localPosition = new Vector3(inner * 0.45f, 1.92f - 0.45f, 0f);   // 0.45 m bell hanging from the arm
        // What you look at to ring it: a trigger box around the bell (PlayerInteractor's ray sees triggers).
        var target = new GameObject("BellTarget");
        target.transform.SetParent(bellPost, false);
        target.transform.localPosition = new Vector3(inner * 0.4f, 1.65f, 0f);
        var targetBox = target.AddComponent<BoxCollider>();
        targetBox.isTrigger = true;
        targetBox.size = new Vector3(0.7f, 0.8f, 0.7f);

        var so = new SerializedObject(sellZone);
        so.FindProperty("signText").objectReferenceValue = text;
        so.FindProperty("bell").objectReferenceValue = bell;
        so.ApplyModifiedPropertiesWithoutUndo();
        DressSellZone(sellZone);   // the SellSign / SellBell models when they're in
        return sellZone;
    }

    // ---- The SellSign and SellBell models (24 Nov) in place of the placeholder post, board, arm and bell ----
    // Measured in Blender: the sign's board spans 0.7-1.35 m up, its plain panel face 8 cm in front of the post (model
    // +Z = front, already facing the walkway); the bell hangs 0.54 m out along the arm (model +X), its middle ~1.35 m up.
    private const string SignModel = "Assets/Art/World/Dock/SellSign.fbx", BellPostModel = "Assets/Art/World/Dock/SellBell.fbx";

    internal static bool DressSellZone(SellZone zone)
    {
        var signModel = AssetDatabase.LoadAssetAtPath<GameObject>(SignModel);
        var bellModel = AssetDatabase.LoadAssetAtPath<GameObject>(BellPostModel);
        if (zone == null || signModel == null || bellModel == null) return false;
        Transform sign = zone.transform.Find("Sign"), bellPost = zone.transform.Find("Bell");
        if (sign == null || bellPost == null) return false;

        // Sign: drop the placeholder shapes (and an older model), put the model in, move the text spot onto its board.
        foreach (Transform c in sign.Cast<Transform>().ToList())
            if (c.name != "SignText") Undo.DestroyObjectImmediate(c.gameObject);
        var s = (GameObject)PrefabUtility.InstantiatePrefab(signModel, sign);
        s.name = "SellSignModel";
        var post = s.AddComponent<BoxCollider>();   // solid post, like the placeholder's
        post.center = new Vector3(0f, 0.9f, 0f);
        post.size = new Vector3(0.25f, 1.8f, 0.25f);
        Transform text = sign.Find("SignText");
        if (text != null) { Undo.RecordObject(text, "Dress sell zone"); text.localPosition = new Vector3(0f, 1.05f, 0.09f); }

        // Bell: which way the old arm pointed (its look-at box hangs that side), then the model turned that way.
        Transform target = bellPost.Find("BellTarget");
        float inner = target != null && target.localPosition.x < 0f ? -1f : 1f;
        foreach (Transform c in bellPost.Cast<Transform>().ToList())
            if (c.name != "BellTarget") Undo.DestroyObjectImmediate(c.gameObject);
        var b = (GameObject)PrefabUtility.InstantiatePrefab(bellModel, bellPost);
        b.name = "SellBellModel";
        b.transform.localRotation = inner > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
        var bellCollider = b.AddComponent<BoxCollider>();   // the post itself
        bellCollider.center = new Vector3(0f, 1f, 0f);
        bellCollider.size = new Vector3(0.3f, 2f, 0.3f);
        var sound = new GameObject("BellSound").transform;
        sound.SetParent(bellPost, false);
        sound.localPosition = new Vector3(inner * 0.54f, 1.35f, 0f);
        if (target != null)
        {
            Undo.RecordObject(target, "Dress sell zone");
            target.localPosition = new Vector3(inner * 0.54f, 1.3f, 0f);
            var box = target.GetComponent<BoxCollider>();
            if (box != null) { Undo.RecordObject(box, "Dress sell zone"); box.size = new Vector3(0.55f, 0.75f, 0.55f); }
        }
        var so = new SerializedObject(zone);
        so.FindProperty("bell").objectReferenceValue = sound;
        so.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    /// <summary>Makes a scene object "name" with NetworkObject + T if the scene has no T yet. True if it made one.</summary>
    internal static bool EnsureNetworkSingleton<T>(string name, Scene scene) where T : NetworkBehaviour
    {
        if (Object.FindAnyObjectByType<T>(FindObjectsInactive.Include) != null) return false;
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, $"Add {name}");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<NetworkObject>();
        go.AddComponent<T>();
        return true;
    }

    // The real Bell model (Assets/Art/Items/Bell.fbx) scaled to a dock bell, or a placeholder cylinder without it.
    private static Transform MakeBell(Transform parent)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(BellModel);
        GameObject bell;
        if (model != null)
        {
            bell = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            bell.name = "BellModel";
            bell.transform.localScale = Vector3.one * 1.5f;   // the hand bell is 0.3 m; the dock bell is 0.45 m
            foreach (Collider c in bell.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }
        else
        {
            bell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bell.name = "BellModel";
            Object.DestroyImmediate(bell.GetComponent<Collider>());
            bell.transform.SetParent(parent, false);
            bell.transform.localScale = new Vector3(0.35f, 0.22f, 0.35f);
            bell.GetComponent<Renderer>().sharedMaterial = Mat("SellZone_Mat", new Color32(0xF5, 0xA6, 0x23, 0xFF));
            Debug.LogWarning($"[EconomySetup] {BellModel} not found: using a placeholder bell.");
        }
        return bell.transform;
    }

    internal static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    internal static GameObject Shape(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, bool solid)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        if (!solid) Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = mat;
        return part;
    }

    internal static Material Mat(string name, Color colour)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) { System.IO.Directory.CreateDirectory(Folder); AssetDatabase.Refresh(); }
        string path = $"{Folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Smoothness", 0.1f);
        mat.enableInstancing = true;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
