// Lanternwake - MistwoodBuilder
// Lanternwake → World → Mistwood: turns the packs from ArtSource/Mistwood (unity_pack.py) into the village in the game.
//   1. Build Mistwood         textures into one stack, materials, models, then a prefab for the land and one for each village
//   2. Add Mistwood To Scene  puts whatever is missing in the open scene, out at sea west of Driftwood Harbour
//   Go To <village>           while playing: puts your player there, to look around without sailing
// "Land" is the island itself (far ground, wild trees), with a hole for each finished village. All pieces sit at the same
// spot in the scene, because they all use the island's own map.
// Safe to run again: Build replaces the prefabs, and the copies in the scene follow them.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class MistwoodBuilder
{
    private const string Art = "Assets/Art/World/Mistwood", Look = Art + "/Look", Prefabs = "Assets/Prefabs/World/Mistwood";
    private const string Land = "Land", Paths = Art + "/Land/Mistwood_Paths.png";
    private static readonly string[] Pieces = { Land, "Kelpwick", "Mossbarrow", "Stillmere", "Fernhollow", "Turfell", "Lanternfall", "TheMire", "KeepersRing" };
    private static string Village = Land;       // the piece being built right now
    private static string InScene(string piece) => piece == Land ? "Mistwood Land" : piece;
    // Where Mistwood's middle sits in the world. Kelpwick is on its east shore, so its quay looks at Driftwood (x -400..-200).
    // About 5 km of open sea west of Driftwood (Jovan, 24 Dec: regions should be far apart). Height: the island was modelled
    // with its water at 0 and the game's sea is at -1 (WaveSettings_Shallow). Lower than that floods the moored boats.
    private static readonly Vector3 MistwoodSpot = new Vector3(-5800f, -1f, 60f);
    private static readonly Vector3 KelpwickQuay = new Vector3(331f, 3.2f, 60f), MossbarrowCanal = new Vector3(-79f, 3.2f, -290.4f), StillmereLanding = new Vector3(6.6f, 19.7f, 15f), FernhollowRoad = new Vector3(-292f, 28.4f, -36f), TurfellRoad = new Vector3(-119f, 55f, 176f), LanternfallRoad = new Vector3(149f, 31f, 379f), MireWalk = new Vector3(214f, 3f, -238f), RingPath = new Vector3(-324f, 46f, 152f);    // on the island's own map

#pragma warning disable 0649    // filled in by JsonUtility
    [System.Serializable] private class Pack { public string village; public float[] box; public string[] slices; public Leaf[] leaves; public PlantKind[] kinds; public Type[] types; public Thing[] things; public string[] tiles, waters; public int[] carpet; public Slots[] slots; public StillWaters.Water[] stills; public MistwoodAir.Tree[] golden; }
    [System.Serializable] private class Leaf { public string name, dark, mid, light; }
    [System.Serializable] private class PlantKind { public string name, kind; public string[] levels; }
    [System.Serializable] private class Lamp { public float x, y, z, power; }
    [System.Serializable] private class Type { public string model, room, roomBlock, block, glow, basin; public string[] levels; public Lamp[] lamps, posts; public bool door; public float[] inner; }
    [System.Serializable] private class Thing { public string model; public float x, y, z, turn, size; }
    [System.Serializable] private class Slots { public string mesh; public string[] use; }
#pragma warning restore 0649

    private static Dictionary<string, Material> mats;

    [MenuItem("Lanternwake/World/Mistwood/1. Build Mistwood")]
    public static void Build()
    {
        foreach (string piece in Pieces)
        {
            string json = $"{Art}/{piece}/{piece}_Pack.json";
            if (!File.Exists(json)) { EditorUtility.DisplayDialog("Mistwood", "Missing " + json + ". Run ArtSource/Mistwood/unity_pack.py first.", "OK"); return; }
        }
        try
        {
            mats = null;
            for (int i = 0; i < Pieces.Length; i++)
            {
                Village = Pieces[i];
                Pack pack = JsonUtility.FromJson<Pack>(File.ReadAllText($"{Art}/{Village}/{Village}_Pack.json"));
                float done = (float)i / Pieces.Length;
                if (mats == null)
                {
                    EditorUtility.DisplayProgressBar("Mistwood", "Textures (the first time takes a few minutes)", 0.05f);
                    MakeMaterials(pack);        // the same for every piece
                }
                EditorUtility.DisplayProgressBar("Mistwood", InScene(Village) + ": models", done + 0.1f);
                Dictionary<string, Mesh> meshes = Models($"{Art}/{Village}/{Village}_Models.fbx"), ground = Models($"{Art}/{Village}/{Village}_Ground.fbx");
                EditorUtility.DisplayProgressBar("Mistwood", InScene(Village) + ": putting it together", done + 0.25f);
                GameObject root = Assemble(pack, meshes, ground);
                Directory.CreateDirectory(Prefabs);
                PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{InScene(Village)}.prefab");
                Object.DestroyImmediate(root);
                meshes = ground = null;
                EditorUtility.UnloadUnusedAssetsImmediate();      // this village's models, before the next one's are loaded
                Debug.Log($"[Mistwood] {InScene(Village)} is built: {pack.things.Length} things, {pack.kinds.Length} kinds of plant.");
            }
            // Kelpwick used to carry the whole island's map by itself. The land has it now.
            foreach (string old in new[] { "Paths.png", "Heights.bytes", "Kinds.bytes" }) if (File.Exists($"{Art}/Kelpwick/Kelpwick_{old}")) AssetDatabase.DeleteAsset($"{Art}/Kelpwick/Kelpwick_{old}");
            StorybookColours();
            AssetDatabase.SaveAssets();
            Debug.Log("[Mistwood] Done. Next: Lanternwake → World → Mistwood → 2. Add Mistwood To Scene.");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    [MenuItem("Lanternwake/World/Mistwood/2. Add Mistwood To Scene")]
    public static void AddToScene()
    {
        Vector3 spot = MistwoodSpot;        // if a piece is already in the scene, the others go exactly where it is
        foreach (string piece in Pieces) { GameObject there = GameObject.Find(InScene(piece)); if (there != null) spot = there.transform.position; }
        var added = new List<string>();
        foreach (string piece in Pieces)
        {
            string name = InScene(piece);
            if (GameObject.Find(name) != null) continue;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/{name}.prefab");
            if (prefab == null) { EditorUtility.DisplayDialog("Mistwood", "Run 1. Build Mistwood first.", "OK"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = spot;
            Undo.RegisterCreatedObjectUndo(go, "Add " + name);
            EditorSceneManager.MarkSceneDirty(go.scene);
            added.Add(name);
        }
        Debug.Log(added.Count == 0 ? "[Mistwood] Everything is already in this scene. It follows the prefabs, so there's nothing to add." : $"[Mistwood] Added {string.Join(", ", added)}. Press Ctrl+S.");
    }

    // The first version put Kelpwick 1 m too high and right next to Driftwood. If the open scene still has it there, move it
    // to MistwoodSpot (Ctrl+Z undoes it). It never saves by itself, and does nothing once the village is far out at sea.
    [InitializeOnLoadMethod]
    private static void MoveOffTheOldSpot()
    {
        EditorApplication.delayCall += Move;
        EditorApplication.playModeStateChanged += change => { if (change == PlayModeStateChange.EnteredEditMode) Move(); };

        void Move()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            GameObject village = GameObject.Find("Kelpwick");
            if (village == null || village.transform.parent != null || village.transform.position.x < -3000f) return;
            Undo.RecordObject(village.transform, "Move Kelpwick");
            village.transform.position = MistwoodSpot;
            PrefabUtility.RecordPrefabInstancePropertyModifications(village.transform);
            EditorSceneManager.MarkSceneDirty(village.scene);
            Debug.Log($"[Mistwood] Moved Kelpwick to {MistwoodSpot}. Press Ctrl+S to keep it.");
        }
    }

    [MenuItem("Lanternwake/World/Mistwood/Go To Kelpwick (while playing)", true)]
    [MenuItem("Lanternwake/World/Mistwood/Go To Mossbarrow (while playing)", true)]
    [MenuItem("Lanternwake/World/Mistwood/Go To Stillmere (while playing)", true)]
    [MenuItem("Lanternwake/World/Mistwood/Go To Fernhollow (while playing)", true)]
    [MenuItem("Lanternwake/World/Mistwood/Go To Turfell (while playing)", true)]
    [MenuItem("Lanternwake/World/Mistwood/Go To Lanternfall (while playing)", true)]
    [MenuItem("Lanternwake/World/Mistwood/Go To The Mire (while playing)", true)]
    [MenuItem("Lanternwake/World/Mistwood/Go To Keeper's Ring (while playing)", true)]
    private static bool CanGo() => Application.isPlaying;

    [MenuItem("Lanternwake/World/Mistwood/Go To Kelpwick (while playing)")]
    private static void GoKelpwick() => Go("Kelpwick", KelpwickQuay);

    [MenuItem("Lanternwake/World/Mistwood/Go To Mossbarrow (while playing)")]
    private static void GoMossbarrow() => Go("Mossbarrow", MossbarrowCanal);

    [MenuItem("Lanternwake/World/Mistwood/Go To Stillmere (while playing)")]
    private static void GoStillmere() => Go("Stillmere", StillmereLanding);

    [MenuItem("Lanternwake/World/Mistwood/Go To Fernhollow (while playing)")]
    private static void GoFernhollow() => Go("Fernhollow", FernhollowRoad);

    [MenuItem("Lanternwake/World/Mistwood/Go To Turfell (while playing)")]
    private static void GoTurfell() => Go("Turfell", TurfellRoad);

    [MenuItem("Lanternwake/World/Mistwood/Go To Lanternfall (while playing)")]
    private static void GoLanternfall() => Go("Lanternfall", LanternfallRoad);

    [MenuItem("Lanternwake/World/Mistwood/Go To The Mire (while playing)")]
    private static void GoMire() => Go("TheMire", MireWalk);

    [MenuItem("Lanternwake/World/Mistwood/Go To Keeper's Ring (while playing)")]
    private static void GoRing() => Go("KeepersRing", RingPath);

    private static void Go(string piece, Vector3 spot)
    {
        GameObject village = GameObject.Find(piece);
        Camera cam = Camera.main;
        CharacterController body = cam != null ? cam.GetComponentInParent<CharacterController>() : null;
        if (village == null || body == null) { Debug.LogWarning("[Mistwood] Needs the village in the scene and you walking around in the game."); return; }
        body.enabled = false;       // a CharacterController ignores being moved while it's on
        body.transform.position = village.transform.TransformPoint(spot);
        body.enabled = true;
    }

    // ============ Textures and materials ============
    /// <summary>The game's colour look (Jovan picked "storybook", 24 Dec): a LUT in the scene's Volume profile, so it covers every region.
    /// Only added when it's missing. To tune it: Assets/Settings/VolumeProfile -> Color Lookup -> Contribution (0 = off).</summary>
    public static void StorybookColours()
    {
        const string path = Look + "/LUT_Storybook.png", settings = "Assets/Settings/VolumeProfile.asset";
        var import = AssetImporter.GetAtPath(path) as TextureImporter;
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(settings);
        if (import == null || profile == null) { Debug.LogWarning($"[Mistwood] No colour look: missing {(import == null ? path : settings)}."); return; }
        if (import.sRGBTexture || import.mipmapEnabled || import.textureCompression != TextureImporterCompression.Uncompressed)
        {
            // URP refuses a colour table that is squashed, resized or marked as an sRGB picture.
            import.sRGBTexture = false; import.mipmapEnabled = false; import.textureCompression = TextureImporterCompression.Uncompressed;
            import.npotScale = TextureImporterNPOTScale.None; import.wrapMode = TextureWrapMode.Clamp; import.filterMode = FilterMode.Bilinear; import.maxTextureSize = 1024;
            import.SaveAndReimport();
        }
        if (profile.Has<ColorLookup>()) return;
        ColorLookup look = profile.Add<ColorLookup>(false);
        look.name = nameof(ColorLookup); look.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        look.texture.Override(AssetDatabase.LoadAssetAtPath<Texture2D>(path)); look.contribution.Override(0.85f);
        AssetDatabase.AddObjectToAsset(look, profile);
        EditorUtility.SetDirty(look); EditorUtility.SetDirty(profile);
        Debug.Log("[Mistwood] Storybook colours are on (Assets/Settings/VolumeProfile, Color Lookup).");
    }

    private static void MakeMaterials(Pack pack)
    {
        string arrays = Look + "/Stack";
        Directory.CreateDirectory(arrays);
        Texture2DArray colours = Stack(pack, "_BC", $"{arrays}/Colours.asset"), normals = Stack(pack, "_N", $"{arrays}/Normals.asset"), masks = Stack(pack, "_M", $"{arrays}/Masks.asset");
        foreach (string old in new[] { "Colours", "Normals", "Masks" }) if (File.Exists($"{arrays}/Mistwood_{old}.asset")) AssetDatabase.DeleteAsset($"{arrays}/Mistwood_{old}.asset");     // the first version, saved as text
        string noisePath = Look + "/Mistwood_Noise.png";
        Import(noisePath, "_M", false);
        var noise = AssetDatabase.LoadAssetAtPath<Texture2D>(noisePath);
        mats = new Dictionary<string, Material>
        {
            ["World"] = Make("MW_World", "Lanternwake/MistwoodWorld"), ["Room"] = Make("MW_Room", "Lanternwake/MistwoodWorld"),
            ["Cut"] = Make("MW_Cut", "Lanternwake/MistwoodWorld"), ["RoomCut"] = Make("MW_RoomCut", "Lanternwake/MistwoodWorld"),
            ["Ground"] = Make("MW_Ground", "Lanternwake/MistwoodGround"), ["Leaves"] = Make("MW_Leaves", "Lanternwake/MistwoodFoliage"),
            ["Blade"] = Make("MW_Grass", "Lanternwake/MistwoodFoliage"), ["Glass"] = Make("MW_WindowGlass", "Universal Render Pipeline/Lit"), ["Glow"] = Make("MW_Glow", "Lanternwake/MistwoodGlow"), ["Water"] = RiverWater(),
            ["Bog"] = Make("MW_StillWater", "Lanternwake/MistwoodStill"), ["Basin"] = Make("MW_BasinWater", "Lanternwake/MistwoodStill"), ["Motes"] = Make("MW_Motes", "Lanternwake/MistwoodMotes"), ["Shafts"] = Make("MW_Shafts", "Lanternwake/MistwoodShafts"),
        };
        foreach (string n in new[] { "World", "Room", "Cut", "RoomCut", "Ground" }) { mats[n].SetTexture("_Colours", colours); mats[n].SetTexture("_Normals", normals); mats[n].SetTexture("_Masks", masks); }
        foreach (string n in new[] { "World", "Room", "Cut", "RoomCut", "Ground", "Leaves", "Blade" }) { mats[n].SetTexture("_MistNoise", noise); mats[n].enableInstancing = true; EditorUtility.SetDirty(mats[n]); }
        mats["Bog"].SetFloat("_Ripple", 0.35f); mats["Bog"].SetFloat("_Mirror", 1f); mats["Bog"].SetFloat("_Floor", 0.16f); mats["Bog"].renderQueue = 3003; EditorUtility.SetDirty(mats["Bog"]);      // drawn with the river, after the sea
        mats["Basin"].SetFloat("_Ripple", 0.55f); mats["Basin"].SetFloat("_Floor", 0.55f); mats["Basin"].SetFloat("_Hide", 0.8f); mats["Basin"].renderQueue = 3003; EditorUtility.SetDirty(mats["Basin"]);      // wells, troughs, the fountain
        mats["Glow"].SetFloat("_Halo", 0.85f); mats["Glow"].SetFloat("_DayShare", 0.3f);
        mats["Ground"].SetTexture("_Paths", PathPicture());
        mats["Room"].SetFloat("_Indoor", 1f); mats["Glow"].enableInstancing = true; mats["Glow"].EnableKeyword("_MIST_SOFT"); EditorUtility.SetDirty(mats["Glow"]);
        mats["RoomCut"].SetFloat("_Indoor", 1f);
        foreach (string n in new[] { "Cut", "RoomCut" }) { mats[n].SetFloat("_Cut", 1f); mats[n].EnableKeyword("_CUT"); mats[n].SetOverrideTag("RenderType", "TransparentCutout"); mats[n].renderQueue = (int)RenderQueue.AlphaTest; }     // lace, nets and vines: pictures with holes
        mats["Blade"].SetFloat("_Grass", 1f); mats["Blade"].EnableKeyword("_GRASS");
        Material g = mats["Glass"];     // see-through shop windows
        g.SetFloat("_Surface", 1f); g.SetFloat("_ZWrite", 0f); g.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); g.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        g.SetOverrideTag("RenderType", "Transparent"); g.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); g.renderQueue = (int)RenderQueue.Transparent;
        g.SetColor("_BaseColor", new Color(0.62f, 0.78f, 0.85f, 0.16f)); g.SetFloat("_Smoothness", 0.95f); EditorUtility.SetDirty(g);
    }

    /// <summary>The picture of where roads, paving, rock and beach are (paths.py). It holds distances, so it must not be squashed.</summary>
    private static Texture2D PathPicture()
    {
        const string path = Paths;
        if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) { Debug.LogError("[Mistwood] Missing " + path + ". Run ArtSource/Mistwood/paths.py first."); return null; }
        TextureImporterPlatformSettings pc = t.GetPlatformTextureSettings("Standalone");
        if (t.sRGBTexture || t.wrapMode != TextureWrapMode.Clamp || !pc.overridden || pc.format != TextureImporterFormat.RGBA32)
        {
            t.textureType = TextureImporterType.Default; t.sRGBTexture = false; t.alphaIsTransparency = false; t.alphaSource = TextureImporterAlphaSource.FromInput; t.mipmapEnabled = true; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.maxTextureSize = 2048;
            pc.overridden = true; pc.maxTextureSize = 2048; pc.format = TextureImporterFormat.RGBA32;
            t.SetPlatformTextureSettings(pc);
            t.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material Make(string name, string shader)
    {
        string path = $"{Look}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        return m;
    }

    private const string MirrorKeyword = "_ENABLEPLANERREFLECTION";      // spelled like this in the sea's shader

    /// <summary>A second, simple renderer for the mirror pictures: the game's own one without its extra passes (fog, contact shadows,
    /// underwater). Added to the end of the pipeline's Renderer List once. Returns its number in that list.</summary>
    private static int MirrorRenderer()
    {
        const string pipeline = "Assets/Settings/PC_RPAsset.asset", mine = "Assets/Settings/Mirror_Renderer.asset";
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipeline);
        if (asset == null) asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (asset == null) return 0;
        var so = new SerializedObject(asset); SerializedProperty list = so.FindProperty("m_RendererDataList");
        for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue is Object o && o != null && o.name == "Mirror_Renderer") return i;
        if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(mine) == null) AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(list.GetArrayElementAtIndex(so.FindProperty("m_DefaultRendererIndex").intValue).objectReferenceValue), mine);
        var simple = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(mine);
        if (simple == null) return 0;
        var data = new SerializedObject(simple); data.FindProperty("m_RendererFeatures").ClearArray(); data.FindProperty("m_RendererFeatureMap").ClearArray(); data.ApplyModifiedPropertiesWithoutUndo();
        foreach (Object part in AssetDatabase.LoadAllAssetsAtPath(mine)) if (part is ScriptableRendererFeature) Object.DestroyImmediate(part, true);
        EditorUtility.SetDirty(simple);
        list.InsertArrayElementAtIndex(list.arraySize); list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = simple;
        so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(asset); AssetDatabase.SaveAssets();
        Debug.Log($"[Mistwood] Added the mirror's simple renderer to {AssetDatabase.GetAssetPath(asset)}.");
        return list.arraySize - 1;
    }

    /// <summary>The river and the lake are the sea's own water: every colour and setting is copied from the sea's material on
    /// each build. Drawn just after the sea (3002), so it can melt into it at the river's mouth.</summary>
    private static Material RiverWater()
    {
        const string graph = "Assets/Shaders/Mistwood/LanternwakeRiver.shadergraph", seaPath = "Assets/Materials/Ocean_Shallows.mat";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(graph);
        var sea = AssetDatabase.LoadAssetAtPath<Material>(seaPath);
        if (shader == null || sea == null) { Debug.LogError("[Mistwood] Missing " + (shader == null ? graph : seaPath)); return null; }
        string path = Look + "/MW_Water.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        if (!sea.IsKeywordEnabled(MirrorKeyword)) { sea.EnableKeyword(MirrorKeyword); if (sea.HasProperty(MirrorKeyword)) sea.SetFloat(MirrorKeyword, 1f); EditorUtility.SetDirty(sea); }      // the sea can mirror the shore (StillWaters says when)
        m.CopyPropertiesFromMaterial(sea);
        m.shader = shader;
        m.shaderKeywords = sea.shaderKeywords;
        m.renderQueue = 3003;
        // Inland water is calm: the mirror picture stays in one piece and shows from a normal standing height, not only along the surface.
        m.SetFloat("_Normal_Strength", 0.35f); m.SetFloat("_Refraction_Strength", 0.2f); m.SetFloat("_Reflection_Distortion", 0.06f); m.SetFloat("_Reflection_Fresnel", 2.6f); m.SetFloat("_Reflection_Strength", 0.95f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static bool Import(string path, string end, bool readable)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) { Debug.LogError("[Mistwood] Missing texture " + path); return false; }
        TextureImporterType want = end == "_N" ? TextureImporterType.NormalMap : TextureImporterType.Default;
        TextureImporterFormat format = end == "_N" ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
        TextureImporterPlatformSettings pc = t.GetPlatformTextureSettings("Standalone");
        if (t.textureType == want && t.sRGBTexture == (end == "_BC") && t.isReadable == readable && pc.overridden && pc.format == format) return true;
        t.textureType = want; t.sRGBTexture = end == "_BC"; t.isReadable = readable; t.mipmapEnabled = true; t.maxTextureSize = 2048; t.wrapMode = TextureWrapMode.Repeat; t.alphaIsTransparency = false;
        pc.overridden = true; pc.maxTextureSize = 2048; pc.format = format; pc.compressionQuality = 50;
        t.SetPlatformTextureSettings(pc);
        t.SaveAndReimport();
        return true;
    }

    /// <summary>All the pictures of one sort in one texture, so one material can show any of them.</summary>
    private static Texture2DArray Stack(Pack pack, string end, string path)
    {
        var all = new List<string>();
        System.DateTime newest = System.DateTime.MinValue;
        foreach (string s in pack.slices)
        {
            string p = $"{Look}/Textures/{s}{end}.png";
            if (!Import(p, end, true)) return null;
            all.Add(p);
            if (File.GetLastWriteTime(p) > newest) newest = File.GetLastWriteTime(p);
        }
        var box = AssetDatabase.LoadAssetAtPath<TextureStack>(path);
        Texture2DArray stack = box != null ? box.pictures : null;
        if (stack != null && stack.depth == all.Count && File.GetLastWriteTime(path) > newest) return stack;
        // The old one goes first, and the new one is saved straight away. Copying the new one over the old one needed a single
        // block of memory of over 300 MB, and crashed Unity at 60 pictures (24 Dec). Build gives the materials the new one.
        if (stack != null)
        {
            box.pictures = null;
            AssetDatabase.RemoveObjectFromAsset(stack);
            Object.DestroyImmediate(stack, true);
        }
        var a = AssetDatabase.LoadAssetAtPath<Texture2D>(all[0]);
        var fresh = new Texture2DArray(a.width, a.height, all.Count, a.format, a.mipmapCount, end != "_BC") { name = Path.GetFileNameWithoutExtension(path), wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 6 };
        for (int i = 0; i < all.Count; i++)
        {
            var t = i == 0 ? a : AssetDatabase.LoadAssetAtPath<Texture2D>(all[i]);
            if (t.width != a.width || t.format != a.format) { Debug.LogError($"[Mistwood] {t.name} is {t.width} px {t.format}, the others are {a.width} px {a.format}."); continue; }
            for (int m = 0; m < a.mipmapCount; m++) fresh.SetPixelData(t.GetPixelData<byte>(m), m, i);
            if (i > 0) Resources.UnloadAsset(t);        // one picture in memory at a time: all of them together take over 1 GB
        }
        Resources.UnloadAsset(a);
        fresh.Apply(false, true);
        if (box == null) { box = ScriptableObject.CreateInstance<TextureStack>(); AssetDatabase.CreateAsset(box, path); }
        AssetDatabase.AddObjectToAsset(fresh, box);
        box.pictures = fresh;
        EditorUtility.SetDirty(fresh); EditorUtility.SetDirty(box);
        AssetDatabase.SaveAssetIfDirty(box);
        return fresh;
    }

    // ============ Models ============
    private static Dictionary<string, Mesh> Models(string path)
    {
        var all = new Dictionary<string, Mesh>();
        if (!(AssetImporter.GetAtPath(path) is ModelImporter m)) { Debug.LogError("[Mistwood] Missing " + path); return all; }
        if (m.materialImportMode != ModelImporterMaterialImportMode.None || m.importAnimation || m.importNormals != ModelImporterNormals.Import)
        {
            m.materialImportMode = ModelImporterMaterialImportMode.None; m.importAnimation = false; m.animationType = ModelImporterAnimationType.None; m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.CalculateMikk; m.importBlendShapes = false; m.importCameras = false; m.importLights = false; m.isReadable = false; m.meshCompression = ModelImporterMeshCompression.Off; m.indexFormat = ModelImporterIndexFormat.Auto;
            m.SaveAndReimport();
        }
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Mesh mesh) all[mesh.name] = mesh;
        return all;
    }

    // ============ The village ============
    private static Dictionary<string, string[]> slots;

    private static GameObject Assemble(Pack pack, Dictionary<string, Mesh> meshes, Dictionary<string, Mesh> ground)
    {
        slots = new Dictionary<string, string[]>();
        foreach (Slots s in pack.slots) slots[s.mesh] = s.use;
        var root = new GameObject(InScene(pack.village));
        Transform land = Group(root, "Ground"), homes = Group(root, "Homes"), doors = Group(root, "Doors"), props = Group(root, "Props");
        foreach (string n in pack.tiles)
        {
            if (!ground.TryGetValue(n, out Mesh mesh)) { Debug.LogError("[Mistwood] No ground tile " + n); continue; }
            GameObject t = Show(n, mesh, land, new[] { mats["Ground"] });
            t.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (n.StartsWith("Island")) t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        if (pack.waters != null && pack.waters.Length > 0)      // the river and the lake. Not solid: Ocean.GetHeight knows where they are
        {
            Transform water = Group(root, "Water");
            foreach (string n in pack.waters)
            {
                if (!ground.TryGetValue(n, out Mesh mesh)) { Debug.LogError("[Mistwood] No water " + n); continue; }
                MeshRenderer r = Show(n, mesh, water, new[] { mats[n.StartsWith("Bog") ? "Bog" : "Water"] }).GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        var types = new Dictionary<string, Type>();
        foreach (Type t in pack.types) types[t.model] = t;
        var rooms = new List<RoomLoader.Room>(); var street = new List<Light>(); var shelters = new List<MeshFilter>();
        int number = 0;
        foreach (Thing th in pack.things)
        {
            Type t = types[th.model];
            bool home = !string.IsNullOrEmpty(t.room);
            var go = new GameObject(t.door ? $"Door {++number}" : t.model);
            go.transform.SetParent(t.door ? doors : home ? homes : props, false);
            go.transform.localPosition = new Vector3(th.x, th.y, th.z);
            go.transform.localRotation = Quaternion.Euler(0f, th.turn, 0f);
            go.transform.localScale = Vector3.one * th.size;
            if (t.door)
            {
                Mesh mesh = meshes[t.levels[0]];
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = Materials(mesh.name, false);
                BoxCollider slab = go.AddComponent<BoxCollider>();      // the leaf only: the knobs stick out 12 cm and pushed people about
                slab.size = new Vector3(slab.size.x, slab.size.y, 0.08f); slab.center = new Vector3(slab.center.x, slab.center.y, 0f);
                AddDoor(go);
                continue;
            }
            Renderer glow = null;       // halos and sun shafts: seen at every distance, never solid, no shadow
            if (!string.IsNullOrEmpty(t.glow))
            {
                glow = Show("Glow", meshes[t.glow], go.transform, Materials(t.glow, false)).GetComponent<MeshRenderer>();
                glow.shadowCastingMode = ShadowCastingMode.Off; glow.receiveShadows = false;
            }
            Renderer basin = null;      // the water in a well, trough or fountain: not solid
            if (!string.IsNullOrEmpty(t.basin))
            {
                basin = Show("Basin Water", meshes[t.basin], go.transform, Materials(t.basin, false)).GetComponent<MeshRenderer>();
                basin.shadowCastingMode = ShadowCastingMode.Off; basin.gameObject.AddComponent<BasinWater>();
            }
            var levels = new List<LOD>();
            float[] small = home ? new[] { 0.16f, 0.05f, 0.004f } : new[] { 0.10f, 0.03f, 0.006f };
            for (int i = 0; i < t.levels.Length; i++)
            {
                GameObject part = Show(t.levels[i], meshes[t.levels[i]], go.transform, Materials(t.levels[i], false));
                levels.Add(new LOD(t.levels.Length == 1 ? 0.012f : small[Mathf.Min(i, 2)], new Renderer[] { part.GetComponent<MeshRenderer>(), glow, basin }.Where(r => r != null).ToArray()));
            }
            LODGroup group = go.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.CrossFade; group.animateCrossFading = true;
            group.SetLODs(levels.ToArray()); group.RecalculateBounds();
            bool turns = t.model.StartsWith("MillSails");      // the windmill's sails move, so they are never solid and never static
            if (turns) go.AddComponent<Turning>();
            else if (meshes.TryGetValue(t.block, out Mesh solid)) go.AddComponent<MeshCollider>().sharedMesh = solid;
            if (t.model.StartsWith("LightInside")) shelters.Add(go.transform.Find(t.levels[0]).GetComponent<MeshFilter>());      // no fog inside the tower
            if (home) rooms.Add(MakeRoom(t, go.transform, root.transform, meshes));
            foreach (Lamp l in t.posts ?? new Lamp[0])      // lamps outside: a real light, switched on after dusk by RoomLoader
            {
                Light light = MakeLight("Street light", go.transform, l);
                light.range = Mathf.Min(6f + l.power * 8f, 22f); street.Add(light);
            }
        }
        if (rooms.Count > 0) root.AddComponent<RoomLoader>().Fill(rooms.ToArray(), street.ToArray(), shelters.ToArray());
        root.AddComponent<MeshIsland>().Fill(AssetDatabase.LoadAssetAtPath<TextAsset>($"{Art}/{Land}/{Land}_Heights.bytes"), AssetDatabase.LoadAssetAtPath<TextAsset>($"{Art}/{Land}/{Land}_Kinds.bytes"), pack.village == Land ? AssetDatabase.LoadAssetAtPath<TextAsset>($"{Art}/{Land}/{Land}_Water.bytes") : null);
        foreach (GameObject g in new[] { land.gameObject, homes.gameObject, props.gameObject }) foreach (Transform c in g.GetComponentsInChildren<Transform>(true)) if (c.GetComponent<Light>() == null && c.GetComponentInParent<Turning>(true) == null) GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.ReflectionProbeStatic);
        Plants(pack, meshes, Group(root, "Plants").gameObject);
        if (pack.village == Land && pack.stills != null && pack.stills.Length > 0)
        {
            StillWaters.Water bog = pack.stills[0];
            root.AddComponent<StillWaters>().Fill(pack.stills, MirrorRenderer());
            root.AddComponent<MistwoodAir>().Fill(pack.golden, new Vector3((bog.x0 + bog.x1) * 0.5f, (bog.z0 + bog.z1) * 0.5f, Mathf.Max(bog.x1 - bog.x0, bog.z1 - bog.z0) * 0.5f + 20f), mats["Motes"], mats["Shafts"]);
        }
        return root;
    }

    private static Transform Group(GameObject root, string name) { var g = new GameObject(name); g.transform.SetParent(root.transform, false); return g.transform; }

    private static GameObject Show(string name, Mesh mesh, Transform parent, Material[] look)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = look;
        return go;
    }

    private static Material[] Materials(string mesh, bool room)
    {
        string[] use = slots[mesh]; var m = new Material[use.Length];
        for (int i = 0; i < m.Length; i++) m[i] = mats[room && use[i] == "World" ? "Room" : room && use[i] == "Cut" ? "RoomCut" : use[i]];
        return m;
    }

    private static RoomLoader.Room MakeRoom(Type t, Transform home, Transform root, Dictionary<string, Mesh> meshes)
    {
        GameObject room = Show("Room", meshes[t.room], home, Materials(t.room, true));
        room.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;    // the house already shades it
        if (meshes.TryGetValue(t.roomBlock ?? "", out Mesh solid)) room.AddComponent<MeshCollider>().sharedMesh = solid;
        var lamps = new List<Light>();
        foreach (Lamp l in t.lamps)
        {
            Light light = MakeLight("Lamp", home, l);
            light.range = 7f; light.intensity = 3.2f * l.power;
            lamps.Add(light);
        }
        return new RoomLoader.Room { middle = root.InverseTransformPoint(home.TransformPoint(new Vector3(0f, 1.8f, t.inner.Length > 1 ? t.inner[1] * 0.5f : 4f))), furniture = room, lamps = lamps.ToArray() };
    }

    private static Light MakeLight(string name, Transform parent, Lamp at)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(at.x, at.y, at.z);
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point; light.color = new Color(1f, 0.76f, 0.48f); light.shadows = LightShadows.None; light.enabled = false;
        return light;
    }

    // The game's own door (look at it, press E). Found by name so this tool also works in a project without it.
    private static void AddDoor(GameObject go)
    {
        foreach (System.Type t in TypeCache.GetTypesDerivedFrom<MonoBehaviour>()) if (t.Name == "Door" && t.Namespace == null)
        {
            // These doors turn inside a frame: past a right angle they would go into it (Driftwood's swing 100 degrees, in the open).
            var so = new SerializedObject(go.AddComponent(t)); SerializedProperty angle = so.FindProperty("openAngle");
            if (angle != null) { angle.floatValue = 88f; so.ApplyModifiedPropertiesWithoutUndo(); }
            return;
        }
    }

    private static void Plants(Pack pack, Dictionary<string, Mesh> meshes, GameObject go)
    {
        var plants = new List<InstancedField.Plant>();
        foreach (PlantKind k in pack.kinds)
        {
            var kind = (InstancedField.Kind)System.Enum.Parse(typeof(InstancedField.Kind), k.kind, true);
            var p = new InstancedField.Plant { name = k.name, kind = kind, levels = new InstancedField.Level[k.levels.Length] };
            for (int i = 0; i < k.levels.Length; i++) p.levels[i] = new InstancedField.Level { mesh = meshes[k.levels[i]], materials = Materials(k.levels[i], false) };
            switch (kind)
            {
                case InstancedField.Kind.Tree: p.reach = new[] { 22f, 60f, 170f, 1000f }; p.shadowLevels = 1; p.solid = new Vector2(0.38f, 6f); break;
                case InstancedField.Kind.Bush: p.reach = new[] { 16f, 90f }; p.shadowLevels = 0; break;
                case InstancedField.Kind.Grass: p.reach = new[] { 13f, 46f }; break;
                case InstancedField.Kind.Flower: p.reach = new[] { 32f }; break;
                default: p.reach = new[] { 120f }; p.shadowLevels = 0; p.solid = new Vector2(0.6f, 1.2f); break;
            }
            plants.Add(p);
        }
        var leaves = new List<Color>();
        foreach (Leaf l in pack.leaves) foreach (string c in new[] { l.dark, l.mid, l.light }) { ColorUtility.TryParseHtmlString("#" + c, out Color q); leaves.Add(q); }
        go.AddComponent<InstancedField>().Fill(AssetDatabase.LoadAssetAtPath<TextAsset>($"{Art}/{Village}/{Village}_Field.bytes"), plants.ToArray(), leaves.ToArray(), pack.carpet != null && pack.carpet.Length > 0 ? AssetDatabase.LoadAssetAtPath<TextAsset>($"{Art}/{Village}/{Village}_Grass.bytes") : null, pack.carpet);
    }
}
