// Lanternwake - WeaponModelSetup
// Lanternwake → Combat → Use Weapon Models: puts the real weapon models (Assets/Art/Items/Weapons, built by
// ArtSource/Tools/build_<weapon>.py) on the weapon items in place of the stand-ins: makes each one's material from its
// two textures, then swaps the model and redraws the icon. The item keeps its name, hold values and weapon numbers.
// Safe to run again after a model changes; a material that already exists is left as it is, so your tweaks stay.
using System.IO;
using UnityEditor;
using UnityEngine;

public static class WeaponModelSetup
{
    private const string Folder = "Assets/Art/Items/Weapons";

    [MenuItem("Lanternwake/Combat/Use Weapon Models")]
    private static void UseModels()
    {
        AssetDatabase.Refresh();
        int done = 0;
        foreach (string file in Directory.GetFiles(Folder, "*.fbx"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            var item = AssetDatabase.LoadAssetAtPath<ItemData>($"Assets/Resources/Items/{name}.asset");
            if (name.EndsWith("Round") || name.EndsWith("Bullet")) continue;   // go with their gun, below
            if (item == null || item.weapon == null)
            {
                Debug.LogWarning($"[Weapons] No weapon item called {name}: run its Lanternwake → Combat → Create menu first.");
                continue;
            }
            if (!Ready(name, out GameObject model)) continue;
            ItemTools.MakeIcon(ItemTools.CreateItem(model, name, item.heavy));
            // Its round (loaded by hand, thrown out spent) and the bullet that flies share one texture set.
            if (Ready(name + "Round", out GameObject round)) item.weapon.roundModel = round;
            if (Ready(name + "Bullet", out GameObject bullet, name + "Round")) item.weapon.projectileModel = bullet;
            Aim(name, item);
            // The left hand holds the fore-end. Set once: numbers you tune afterwards are kept.
            if (name == "HarpoonGun") HoldHarpoon(item);
            EditorUtility.SetDirty(item.weapon);
            Debug.Log($"[Weapons] {name} now uses its real model.", item);
            done++;
        }
        MakeRope();
        AssetDatabase.SaveAssets();
        Debug.Log($"[Weapons] Done: {done} weapon model(s) in use.");
    }

    // The Harpoon Gun held in both hands. It was held 40 cm out, like its stand-in: the left arm (41 cm long) couldn't reach
    // the fore-end from there, so its hand hung in the air beside the grip. Now it's held in close like the Lever Rifle.
    // Only our own old numbers are changed: ones you tuned yourself are kept.
    private static void HoldHarpoon(ItemData item)
    {
        if (item.handPosition == new Vector3(0.2f, -0.14f, 0.4f))
        {
            item.handPosition = new Vector3(0.115f, -0.14f, 0.26f);
            EditorUtility.SetDirty(item);
        }
        WeaponData w = item.weapon;
        if (w.HasSecondHand && w.secondHandPoint != new Vector3(0f, 0.045f, 0.16f)) return;
        w.secondHandPoint = new Vector3(0f, 0.0635f, 0.13f);   // the middle of the fore-end, just ahead of the guard
        w.secondHandTurn = new Vector3(0f, 90f, 90f);          // palm up, thumb forward
    }

    // The rope the harpoon flies on (HarpoonLooks loads it): the same hemp as on the gun's reel (make_harpoon_rope.py).
    private static void MakeRope()
    {
        const string path = "Assets/Resources/HarpoonRope.mat", skin = Folder + "/HarpoonRope_";
        if (AssetImporter.GetAtPath(skin + "Normal.png") is TextureImporter n && (n.textureType != TextureImporterType.NormalMap || n.anisoLevel != 8))
        {
            n.textureType = TextureImporterType.NormalMap;
            n.anisoLevel = 8;
            n.SaveAndReimport();
        }
        if (AssetImporter.GetAtPath(skin + "BaseColor.png") is TextureImporter c && c.anisoLevel != 8)
        {
            c.anisoLevel = 8;
            c.SaveAndReimport();
        }
        var colour = AssetDatabase.LoadAssetAtPath<Texture2D>(skin + "BaseColor.png");
        if (colour == null || AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetTexture("_BaseMap", colour);
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(skin + "Normal.png"));
        mat.EnableKeyword("_NORMALMAP");
        mat.SetFloat("_Smoothness", 0.14f);
        AssetDatabase.CreateAsset(mat, path);
    }

    // Right mouse aims down these guns' own sights (22 Dec). Set once: numbers you tune afterwards are kept.
    private static void Aim(string name, ItemData item)
    {
        WeaponData w = item.weapon;
        if (w.aimDownSights || (name != "Revolver" && name != "CoachShotgun")) return;
        bool revolver = name == "Revolver";
        // The sights' height above the fist, how far out it's held, and the tip that lines the front one up with the rear.
        float height = revolver ? 0.1017f : 0.0850f, ahead = revolver ? 0.36f : 0.29f;
        w.aimDownSights = true;
        w.aimPitch = revolver ? 1.2f : 0.4f;
        w.aimZoom = revolver ? 1.25f : 1.15f;
        w.aimWalk = revolver ? 0.7f : 0.65f;
        w.aimHandPosition = new Vector3(ArmRig.HandleOffset(item.handleRadius), -(item.holdPosition.y + height * item.viewScale), ahead);
    }

    /// <summary>The weapon's real model with its material on, if there is one. skin: whose textures it wears (its own if left out).</summary>
    internal static bool Ready(string name, out GameObject model, string skin = null)
    {
        skin ??= name;
        string fbx = $"{Folder}/{name}.fbx", colour = $"{Folder}/{skin}_BaseColor.png", metal = $"{Folder}/{skin}_MetallicSmoothness.png";
        model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (model == null) return false;

        const int Size = 4096;   // Unity's own limit is 2048, which showed its pixels up close
        if (AssetImporter.GetAtPath(metal) is TextureImporter t && (t.sRGBTexture || t.maxTextureSize != Size))
        {
            t.sRGBTexture = false;   // metal / smoothness are numbers, not colours
            t.maxTextureSize = Size;
            t.SaveAndReimport();
        }
        if (AssetImporter.GetAtPath(colour) is TextureImporter c && (c.textureCompression != TextureImporterCompression.CompressedHQ || c.anisoLevel != 8 || c.maxTextureSize != Size))
        {
            c.textureCompression = TextureImporterCompression.CompressedHQ;   // it's right up at your eyes: keep it crisp
            c.anisoLevel = 8;
            c.maxTextureSize = Size;
            c.SaveAndReimport();
        }
        string matPath = $"{Folder}/{skin}_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(colour));
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(metal));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic", 1f);
            mat.SetFloat("_Smoothness", 1f);   // with the map: a multiplier on its alpha
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        // Real depth (checkering, wood pores), for the weapons that have it.
        string depth = $"{Folder}/{skin}_Normal.png";
        if (AssetImporter.GetAtPath(depth) is TextureImporter n)
        {
            if (n.textureType != TextureImporterType.NormalMap || n.maxTextureSize != Size)
            {
                n.textureType = TextureImporterType.NormalMap;
                n.textureCompression = TextureImporterCompression.CompressedHQ;
                n.anisoLevel = 8;
                n.maxTextureSize = Size;
                n.SaveAndReimport();
            }
            if (mat.GetTexture("_BumpMap") == null)
            {
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(depth));
                mat.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(mat);
            }
        }
        var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
        imp.importLights = imp.importCameras = imp.importAnimation = false;
        imp.animationType = ModelImporterAnimationType.None;
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), skin + "_Mat"), mat);
        imp.SaveAndReimport();
        model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        return true;
    }
}
