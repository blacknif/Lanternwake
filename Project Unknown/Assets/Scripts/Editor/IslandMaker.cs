// Lanternwake - IslandMaker
// Editor window (Lanternwake → World → Island Maker) that makes a small island as a Unity Terrain: deep water at the
// edges, an underwater slope, a beach ring, grassland and a hill, painted sand / grass / rock / seabed by height and
// slope. You then sculpt and paint the details with Unity's own Terrain tools; "Repaint Selected Terrain" re-paints
// a terrain from its new shape. Terrain is part of the scene, so every player gets the same island — nothing to sync.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public class IslandMaker : EditorWindow
{
    private enum Style { Harbour, Terraced }

    private string islandName = "Driftwood Harbour";
    private Style style = Style.Harbour;
    private float size = 200f;
    private float hillHeight = 14f;
    private float coveDirection = 180f;
    private int seed = 1;
    private int decorSeed = 1;
    private float density = 1f;

    internal const string Folder = "Assets/Art/World/Terrain";
    internal const float SeabedDepth = 12f;   // m below sea level around the island
    internal const float EdgeDepth = 22f;     // ...sloping to this at the terrain's edges, so the square edge fades in the murk
    internal const float MaxLand = 28f;       // highest land the terrain can hold (m above sea level)
    internal const int HeightRes = 257, PaintRes = 256;

    [MenuItem("Lanternwake/World/Island Maker")]
    private static void Open() => GetWindow<IslandMaker>("Island Maker");

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Point the Scene view at the sea where the island should go (the middle of the Scene view), " +
                                "then press Create. Afterwards sculpt and paint it with the Terrain tools as you like.", MessageType.Info);
        islandName = EditorGUILayout.TextField("Name", islandName);
        style = (Style)EditorGUILayout.EnumPopup(new GUIContent("Style",
            "Harbour: rolling grass, a hill and a deep cove for the dock. Terraced: the land and the reef rise in steps (Coral Steps)."), style);
        size = EditorGUILayout.Slider(new GUIContent("Terrain size (m)", "The square terrain. The island itself is about 60 % of it."), size, 100f, 400f);
        hillHeight = EditorGUILayout.Slider("Hill height (m above sea)", hillHeight, 3f, MaxLand - 2f);
        using (new EditorGUI.DisabledScope(style != Style.Harbour))
            coveDirection = EditorGUILayout.Slider(new GUIContent("Cove faces (°)",
                "Where the deep-water cove for the dock is: 0 = +Z, 90 = +X, 180 = −Z, 270 = −X."), coveDirection, 0f, 360f);
        seed = EditorGUILayout.IntField(new GUIContent("Seed", "Change it for a differently shaped coast."), seed);
        if (GUILayout.Button("Create at Scene View")) Create();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("After sculpting", EditorStyles.boldLabel);
        if (GUILayout.Button("Repaint Selected Terrain From Height")) RepaintSelected();
        if (GUILayout.Button(new GUIContent("Update Island Textures",
                "Re-applies the sand / grass / rock / seabed textures, tints and tiling to every island (islands made earlier too).")))
        {
            Layers();
            AssetDatabase.SaveAssets();
            Debug.Log("[IslandMaker] Island textures updated (Assets/Art/World/Terrain).");
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Decoration", EditorStyles.boldLabel);
        decorSeed = EditorGUILayout.IntField(new GUIContent("Layout seed", "Same seed = same layout."), decorSeed);
        density = EditorGUILayout.Slider(new GUIContent("Density", "1 = about 25 palms, 30 bushes, 15 rocks, 10 shore rocks, 8 driftwood."),
                                         density, 0.5f, 2f);
        if (GUILayout.Button("Decorate Selected Island")) WithSelectedTerrain(t => IslandDecorator.Decorate(t, decorSeed, density));
        if (GUILayout.Button("Reroll")) WithSelectedTerrain(t => { decorSeed++; IslandDecorator.Decorate(t, decorSeed, density); });
        if (GUILayout.Button("Clear Decoration")) WithSelectedTerrain(t => IslandDecorator.Clear(t));
    }

    private static void WithSelectedTerrain(System.Action<Terrain> action)
    {
        Terrain terrain = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<Terrain>() : null;
        if (terrain == null) { EditorUtility.DisplayDialog("Island Maker", "Select an island terrain in the Hierarchy first.", "OK"); return; }
        action(terrain);
    }

    // ==================================================================== making the island

    private void Create()
    {
        float sea = SeaLevel();
        Vector3 centre = SceneCentre(sea);
        string fileName = MakeFileName(islandName);
        EnsureFolder();

        string dataPath = $"{Folder}/{fileName}_TerrainData.asset";
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
        if (data != null && !EditorUtility.DisplayDialog("Island Maker",
                $"'{islandName}' already exists. Make a new shape for it? (Your sculpting on it is lost.)", "Replace", "Cancel"))
            return;
        if (data == null)
        {
            data = new TerrainData();
            AssetDatabase.CreateAsset(data, dataPath);
        }
        Undo.RegisterCompleteObjectUndo(data, "Island Maker");
        data.heightmapResolution = HeightRes;
        data.alphamapResolution = PaintRes;
        data.baseMapResolution = 512;
        data.SetDetailResolution(32, 16);   // grass details aren't used; keep it tiny
        data.size = new Vector3(size, EdgeDepth + MaxLand, size);
        data.SetHeights(0, 0, Heights());
        data.terrainLayers = Layers();
        float bottom = sea - EdgeDepth;
        Paint(data, sea, bottom);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();

        // Reuse the island's terrain if it's already in the scene, else make one.
        Terrain terrain = null;
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
            if (t.terrainData == data) terrain = t;
        if (terrain == null)
        {
            GameObject go = Terrain.CreateTerrainGameObject(data);
            Undo.RegisterCreatedObjectUndo(go, "Island Maker");
            terrain = go.GetComponent<Terrain>();
        }
        else Undo.RecordObject(terrain.transform, "Island Maker");
        terrain.name = islandName;
        terrain.transform.position = new Vector3(centre.x - size * 0.5f, bottom, centre.z - size * 0.5f);
        SetUpTerrain(terrain);

        Selection.activeGameObject = terrain.gameObject;
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        BoatDeck boat = Object.FindAnyObjectByType<BoatDeck>();
        string fromBoat = boat != null ? $" — about {Vector3.Distance(Flat(boat.transform.position), Flat(centre)):F0} m from the boat" : "";
        Debug.Log($"[IslandMaker] '{islandName}' made at ({centre.x:F0}, {centre.z:F0}){fromBoat}. Save the scene.", terrain);
    }

    internal static void SetUpTerrain(Terrain terrain)
    {
        RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
        if (pipeline != null && pipeline.defaultTerrainMaterial != null) terrain.materialTemplate = pipeline.defaultTerrainMaterial;
        terrain.heightmapPixelError = 6;    // a little coarser in the distance: cheaper, invisible on soft hills
        terrain.basemapDistance = 250f;
        terrain.drawInstanced = true;
        terrain.shadowCastingMode = ShadowCastingMode.On;
    }

    // Heights, row by row (Unity wants [z, x], 0–1 of the terrain's height range).
    private float[,] Heights()
    {
        var heights = new float[HeightRes, HeightRes];
        var rng = new System.Random(seed);
        float ox = (float)rng.NextDouble() * 1000f, oz = (float)rng.NextDouble() * 1000f;
        float half = size * 0.5f, radius = size * 0.31f;
        float coveAngle = coveDirection * Mathf.Deg2Rad;
        var coveDir = new Vector2(Mathf.Sin(coveAngle), Mathf.Cos(coveAngle));
        // The hill sits away from the cove (Harbour) or anywhere near the middle (Terraced).
        Vector2 hill = style == Style.Harbour ? -coveDir * radius * 0.3f
                                              : new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * radius * 0.5f;

        for (int zi = 0; zi < HeightRes; zi++)
        for (int xi = 0; xi < HeightRes; xi++)
        {
            float x = xi / (float)(HeightRes - 1) * size - half;
            float z = zi / (float)(HeightRes - 1) * size - half;
            float d = Mathf.Sqrt(x * x + z * z);
            Vector2 dir = d > 0.001f ? new Vector2(x / d, z / d) : Vector2.zero;

            // A ragged coast: the shore's distance from the middle wobbles with direction.
            float coast = radius * (1f + 0.44f * (Mathf.PerlinNoise(ox + dir.x * 1.5f, oz + dir.y * 1.5f) - 0.5f));
            float cove = 0f;
            if (style == Style.Harbour)
            {
                cove = Mathf.Clamp01((Vector2.Dot(dir, coveDir) - 0.75f) / 0.25f);   // within ~40° of the cove direction
                coast *= 1f - 0.4f * cove;                                            // the bay bites into the island
            }
            float r = d / coast;
            float noise = Fbm(ox + x, oz + z);
            float e;   // metres above sea level

            if (r >= 1f)
            {
                // Under water: the cove drops off steeply (deep enough to moor the boat right at the dock).
                float span = Mathf.Lerp(0.5f, 0.12f, cove);
                e = Mathf.Lerp(-1f, -SeabedDepth, Smooth(Mathf.Clamp01((r - 1f) / span))) + noise * 0.6f;
            }
            else if (r >= 0.82f)
            {
                e = Mathf.Lerp(1.4f, -1f, (r - 0.82f) / 0.18f) + noise * 0.15f;     // the beach
            }
            else
            {
                float t = r / 0.82f;                                                 // 0 = middle, 1 = top of the beach
                e = Mathf.Lerp(4.5f, 1.4f, Smooth(t)) + noise * 1.6f * (1f - t);
                float hd = Vector2.Distance(new Vector2(x, z), hill) / (radius * 0.45f);
                e += Mathf.Max(0f, hillHeight - 4.5f) * Mathf.Exp(-hd * hd * 2.2f);
            }

            if (style == Style.Terraced)
            {
                if (e > 1.4f) e = 1.4f + Terrace(e - 1.4f, 2.5f);                    // the land rises in steps
                else if (e < -0.8f && e > -9f) e = -0.8f - Terrace(-0.8f - e, 1.8f); // and so does the reef below
            }

            // Fall away to the deepest water at the terrain's square edge.
            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) / half;
            e = Mathf.Lerp(e, -EdgeDepth, Smooth(Mathf.Clamp01((edge - 0.8f) / 0.2f)));

            heights[zi, xi] = Mathf.Clamp01((e + EdgeDepth) / (EdgeDepth + MaxLand));
        }
        return heights;
    }

    internal static float Fbm(float x, float z)
    {
        float sum = 0f, amp = 1f, freq = 0.02f, norm = 0f;
        for (int i = 0; i < 3; i++)
        {
            sum += (Mathf.PerlinNoise(x * freq, z * freq) - 0.5f) * 2f * amp;
            norm += amp;
            amp *= 0.5f;
            freq *= 2.5f;
        }
        return sum / norm;
    }

    internal static float Smooth(float t) => t * t * (3f - 2f * t);

    // Flat steps of `step` metres with short rounded risers between them.
    internal static float Terrace(float e, float step)
    {
        float t = e / step, floor = Mathf.Floor(t);
        float riser = Mathf.Clamp01((t - floor - 0.7f) / 0.3f);
        return (floor + Smooth(riser)) * step;
    }

    // ==================================================================== painting

    private static void RepaintSelected()
    {
        Terrain terrain = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<Terrain>() : null;
        if (terrain == null) { EditorUtility.DisplayDialog("Island Maker", "Select an island terrain in the Hierarchy first.", "OK"); return; }
        TerrainData data = terrain.terrainData;
        Undo.RegisterCompleteObjectUndo(data, "Repaint island");
        if (data.terrainLayers == null || data.terrainLayers.Length < 4) data.terrainLayers = Layers();
        Paint(data, SeaLevel(), terrain.transform.position.y);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        Debug.Log($"[IslandMaker] Repainted '{terrain.name}' from its height and slopes.", terrain);
    }

    // Layers: 0 Sand, 1 Grass, 2 Rock, 3 Seabed. Beach and shallows sand, grass above the beach, rock on steep slopes.
    internal static void Paint(TerrainData data, float sea, float terrainBottom)
    {
        int res = data.alphamapResolution;
        var alpha = new float[res, res, 4];
        for (int zi = 0; zi < res; zi++)
        for (int xi = 0; xi < res; xi++)
        {
            float u = (xi + 0.5f) / res, v = (zi + 0.5f) / res;
            float above = terrainBottom + data.GetInterpolatedHeight(u, v) - sea;
            float slope = data.GetSteepness(u, v);
            float seabed = 1f - Smooth(Mathf.Clamp01((above + 3f) / 1.5f));   // all seabed below −3 m
            float grass = Smooth(Mathf.Clamp01((above - 1.3f) / 0.8f));      // all grass above +2.1 m
            float sand = Mathf.Max(0f, 1f - seabed - grass);
            float rock = Smooth(Mathf.Clamp01((slope - 30f) / 10f)) * (above > -1f ? 1f : 0.5f);
            float rest = 1f - rock;
            alpha[zi, xi, 0] = sand * rest;
            alpha[zi, xi, 1] = grass * rest;
            alpha[zi, xi, 2] = rock;
            alpha[zi, xi, 3] = seabed * rest;
        }
        data.SetAlphamaps(0, 0, alpha);
    }

    // The four ground layers, built from the hand-painted textures that came with the asset packs (Chu, 16 Nov):
    //   Sand / Grass = Uber Stylized Water's painted sand and grass; Rock / Seabed = COZY's white watercolour base with
    //   its chunky-rock and sand-ripple normal maps, tinted. They're copied into Assets/Art/World/Terrain/Textures at
    //   1024 px (so deleting a pack's demo folder can't break the islands). If a pack texture is missing, that layer
    //   falls back to a plain colour made in code. Asset Store content: fine inside the game, never in a public repo.
    private const string UberTerrain = "Assets/Uber Stylized Water/Demo/Terrain";
    private const string CozyTextures = "Packages/com.distantlands.cozy.core/Content/Demo/Textures";

    internal static TerrainLayer[] Layers() => new[]
    {
        Layer("Island_Sand", $"{UberTerrain}/sand_01_color_2k.png", $"{UberTerrain}/sand_01_normal_gl_2k.png",
              Color.white, 0.6f, 4f, new Color32(0xE9, 0xD6, 0xA7, 0xFF), new Color32(0xD6, 0xBC, 0x86, 0xFF), 11),
        Layer("Island_Grass", $"{UberTerrain}/ground_05_baseColor_2k.png", $"{UberTerrain}/ground_05_normal_gl_2k.png",
              Color.white, 0.6f, 4f, new Color32(0x8B, 0xBE, 0x6C, 0xFF), new Color32(0x6A, 0x9C, 0x55, 0xFF), 23),
        Layer("Island_Rock", $"{CozyTextures}/Tex4.png", $"{CozyTextures}/Rocks_N.png",
              new Color(0.62f, 0.6f, 0.57f), 1f, 6f, new Color32(0x9C, 0x98, 0x90, 0xFF), new Color32(0x77, 0x73, 0x6C, 0xFF), 37),
        Layer("Island_Seabed", $"{CozyTextures}/Tex4.png", $"{CozyTextures}/Sand_N.png",
              new Color(0.8f, 0.7f, 0.52f), 0.7f, 5f, new Color32(0xC9, 0xB5, 0x8A, 0xFF), new Color32(0xA4, 0x91, 0x6B, 0xFF), 41),
    };

    /// <summary>Makes or updates one layer. tint multiplies the texture (URP's terrain "colour tint" = diffuse remap).</summary>
    private static TerrainLayer Layer(string name, string diffuseSource, string normalSource, Color tint, float normalScale,
                                      float tileSize, Color fallbackLight, Color fallbackDark, int noiseSeed)
    {
        EnsureFolder();
        string layerPath = $"{Folder}/{name}.terrainlayer";
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
        if (layer == null)
        {
            layer = new TerrainLayer();
            AssetDatabase.CreateAsset(layer, layerPath);
        }

        Texture2D diffuse = CopyTexture(diffuseSource, false);
        Texture2D normal = diffuse != null ? CopyTexture(normalSource, true) : null;
        if (diffuse == null)
        {
            diffuse = NoiseTexture(name, fallbackLight, fallbackDark, noiseSeed);   // no pack texture: plain colour
            tint = Color.white;
        }
        layer.diffuseTexture = diffuse;
        layer.normalMapTexture = normal;
        layer.normalScale = normalScale;
        layer.tileSize = new Vector2(tileSize, tileSize);
        layer.diffuseRemapMin = Vector4.zero;
        layer.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);   // w = 1: "opacity as density" off
        layer.metallic = 0f;
        layer.smoothness = 0f;
        EditorUtility.SetDirty(layer);
        return layer;
    }

    // Copies a pack texture into our folder at no more than 1024 px (read straight from the PNG file, so normal maps
    // keep their real colours), imported as a colour or normal map. Null if the source isn't there.
    private static Texture2D CopyTexture(string sourcePath, bool isNormal)
    {
        string targetFolder = $"{Folder}/Textures";
        string targetPath = $"{targetFolder}/{Path.GetFileNameWithoutExtension(sourcePath)}.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(targetPath);
        if (existing != null) return existing;
        string full = Path.GetFullPath(sourcePath);
        if (!File.Exists(full)) { Debug.LogWarning($"[IslandMaker] {sourcePath} not found — using a plain colour instead."); return null; }

        if (!AssetDatabase.IsValidFolder(targetFolder)) { Directory.CreateDirectory(targetFolder); AssetDatabase.Refresh(); }
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(full));
        while (tex.width > 1024) tex = HalfSize(tex);
        File.WriteAllBytes(targetPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(targetPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(targetPath);
        importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !isNormal;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(targetPath);
    }

    // 2×2 box average: a clean half-size copy.
    private static Texture2D HalfSize(Texture2D source)
    {
        int w = source.width / 2, h = source.height / 2;
        Color[] src = source.GetPixels();
        var dst = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = (y * 2) * source.width + x * 2;
            dst[y * w + x] = (src[i] + src[i + 1] + src[i + source.width] + src[i + source.width + 1]) * 0.25f;
        }
        var half = new Texture2D(w, h, TextureFormat.RGBA32, false);
        half.SetPixels(dst);
        half.Apply();
        Object.DestroyImmediate(source);
        return half;
    }

    // The fallback: soft, tiling two-colour noise (made once).
    private static Texture2D NoiseTexture(string name, Color light, Color dark, int noiseSeed)
    {
        string texPath = $"{Folder}/{name}.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var pixels = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float t = 0.55f * TileNoise(x, y, n, 8, noiseSeed) + 0.3f * TileNoise(x, y, n, 32, noiseSeed + 1)
                        + 0.15f * TileNoise(x, y, n, 128, noiseSeed + 2);
                pixels[y * n + x] = Color.Lerp(light, dark, t);
            }
            tex.SetPixels(pixels);
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
    }

    // Value noise on a grid that wraps around, so the texture tiles without seams. 0–1.
    private static float TileNoise(int px, int py, int size, int cells, int noiseSeed)
    {
        float fx = px / (float)size * cells, fy = py / (float)size * cells;
        int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
        float tx = Smooth(fx - x0), ty = Smooth(fy - y0);
        float Corner(int cx, int cy)
        {
            cx = ((cx % cells) + cells) % cells;
            cy = ((cy % cells) + cells) % cells;
            uint h = (uint)(cx * 374761393 + cy * 668265263 + noiseSeed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }
        float a = Mathf.Lerp(Corner(x0, y0), Corner(x0 + 1, y0), tx);
        float b = Mathf.Lerp(Corner(x0, y0 + 1), Corner(x0 + 1, y0 + 1), tx);
        return Mathf.Lerp(a, b, ty);
    }

    // ==================================================================== helpers

    private static float SeaLevel()
    {
        Ocean ocean = Object.FindAnyObjectByType<Ocean>();
        return ocean != null ? ocean.SeaLevel : 0f;
    }

    // Where the middle of the Scene view looks at the sea (or the view's pivot if it isn't looking at the sea).
    private static Vector3 SceneCentre(float sea)
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) return new Vector3(0f, sea, 0f);
        Ray ray = view.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        var plane = new Plane(Vector3.up, new Vector3(0f, sea, 0f));
        if (plane.Raycast(ray, out float hit) && hit < 3000f) { Vector3 p = ray.GetPoint(hit); return new Vector3(p.x, sea, p.z); }
        return new Vector3(view.pivot.x, sea, view.pivot.z);
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private static string MakeFileName(string name)
    {
        string safe = "";
        foreach (char c in name) if (char.IsLetterOrDigit(c)) safe += c;
        return safe.Length > 0 ? safe : "Island";
    }

    private static void EnsureFolder()
    {
        if (AssetDatabase.IsValidFolder(Folder)) return;
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
    }
}
