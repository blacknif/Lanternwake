// Lanternwake - FogLayerSetup
// Lanternwake → World → Set Up Fog Layer: everything the extra fog needs, in one click.
//   Assets/Settings/Weather/LW Sea Fog.mat — the full-screen fog (shader Lanternwake/Sea Fog Fullscreen). It has to be
//       added once to PC_Renderer as a Full Screen Pass (the Console says if it's missing and how).
//   Assets/Art/World/Fog/LW_FogWisp.png + LW Fog Wisp.mat — a soft cloudy blob for the drifting wisps (URP particles,
//       soft edges where they meet the water and the boat).
//   FogLayer on the WeatherSync object, with how much fog each weather brings (The Fog 1, Sea Fog 0.6, Sea Mist 0.3,
//       Sea Drizzle 0.15, Overcast 0.1). Your own changes to the list or the numbers are kept if you run it again.
using System.IO;
using DistantLands.Cozy.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class FogLayerSetup
{
    private const string WeatherFolder = "Assets/Settings/Weather";
    private const string FogFolder = "Assets/Art/World/Fog";
    private const string RendererPath = "Assets/Settings/PC_Renderer.asset";
    private const string CozyWeathers = "Packages/com.distantlands.cozy.core/Content/Resources/Profiles/Weather Profiles";

    [MenuItem("Lanternwake/World/Set Up Fog Layer")]
    private static void SetUp()
    {
        WeatherSync sync = Object.FindAnyObjectByType<WeatherSync>(FindObjectsInactive.Include);
        if (sync == null)
        {
            EditorUtility.DisplayDialog("Set Up Fog Layer", "No WeatherSync in the open scene. Open the Game scene (and run Set Up Weather And Fog first).", "OK");
            return;
        }

        Material fog = FogMaterial();
        Material wisp = WispMaterial();
        if (fog == null) return;

        FogLayer layer = sync.GetComponent<FogLayer>();
        bool added = layer == null;
        if (added) layer = Undo.AddComponent<FogLayer>(sync.gameObject);
        var so = new SerializedObject(layer);
        so.FindProperty("wispMaterial").objectReferenceValue = wisp;
        SerializedProperty list = so.FindProperty("weathers");
        if (list.arraySize == 0)
        {
            AddWeather(list, $"{WeatherFolder}/The Fog.asset", 1f);
            AddWeather(list, $"{WeatherFolder}/Sea Fog.asset", 0.6f);
            AddWeather(list, $"{WeatherFolder}/Sea Mist.asset", 0.3f);
            AddWeather(list, $"{WeatherFolder}/Sea Drizzle.asset", 0.15f);
            AddWeather(list, $"{CozyWeathers}/Overcast.asset", 0.1f);
        }
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(sync.gameObject.scene);
        Selection.activeGameObject = sync.gameObject;

        bool inRenderer = RendererHas(fog);
        Debug.Log($"[FogLayerSetup] Fog layer ready ({(added ? "added FogLayer to" : "updated FogLayer on")} '{sync.name}'). " +
                  (inRenderer ? "PC_Renderer draws it ✔. " : "") + "Press Ctrl+S.", sync);
        if (!inRenderer)
            Debug.LogWarning("[FogLayerSetup] The fog won't show until PC_Renderer draws it: select Assets/Settings/PC_Renderer → " +
                             "Add Renderer Feature → Full Screen Pass Renderer Feature → Pass Material: LW Sea Fog, Injection Point: " +
                             "Before Rendering Post Processing, Fetch Color Buffer ✔, Requirements: Depth. Drag it ABOVE the " +
                             "Underwater feature. Then run this menu again to check.", AssetDatabase.LoadAssetAtPath<Object>(RendererPath));
    }

    private static Material FogMaterial()
    {
        Shader shader = Shader.Find("Lanternwake/Sea Fog Fullscreen");
        if (shader == null) { Debug.LogError("[FogLayerSetup] Shader 'Lanternwake/Sea Fog Fullscreen' not found: let Unity finish importing Assets/Shaders/LanternwakeSeaFog.shader."); return null; }
        string path = $"{WeatherFolder}/LW Sea Fog.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // A soft, slightly lumpy white blob (alpha only), 128 px: drawn once, saved as a PNG.
    private static Material WispMaterial()
    {
        if (!AssetDatabase.IsValidFolder(FogFolder)) { Directory.CreateDirectory(FogFolder); AssetDatabase.Refresh(); }
        string texPath = $"{FogFolder}/LW_FogWisp.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (size - 1f) * 2f - 1f, v = y / (size - 1f) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float blob = Mathf.Clamp01(1f - r);
                    blob = blob * blob * (3f - 2f * blob);                                   // soft edge
                    float lumps = Mathf.PerlinNoise(x * 0.06f + 3.1f, y * 0.06f + 7.7f) * 0.6f
                                + Mathf.PerlinNoise(x * 0.15f + 11f, y * 0.15f + 5f) * 0.4f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(blob * (0.55f + 0.7f * lumps))));
                }
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        string matPath = $"{FogFolder}/LW Fog Wisp.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) { Debug.LogWarning("[FogLayerSetup] URP particle shader not found: no wisps."); return null; }
        mat = new Material(shader);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", Color.white);
        // Transparent, ordinary alpha blending, no depth writes.
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        // Soft where they meet the water or the boat, instead of a hard line.
        mat.SetFloat("_SoftParticlesEnabled", 1f);
        mat.SetFloat("_SoftParticlesNearFadeDistance", 0f);
        mat.SetFloat("_SoftParticlesFarFadeDistance", 2f);
        mat.SetVector("_SoftParticleFadeParams", new Vector4(0f, 0.5f, 0f, 0f));
        mat.EnableKeyword("_SOFTPARTICLES_ON");
        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    private static void AddWeather(SerializedProperty list, string path, float strength)
    {
        var profile = AssetDatabase.LoadAssetAtPath<WeatherProfile>(path);
        if (profile == null) return;
        int i = list.arraySize;
        list.InsertArrayElementAtIndex(i);
        SerializedProperty e = list.GetArrayElementAtIndex(i);
        e.FindPropertyRelative("weather").objectReferenceValue = profile;
        e.FindPropertyRelative("strength").floatValue = strength;
    }

    private static bool RendererHas(Material fog)
    {
        var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
        if (data == null) return false;
        foreach (ScriptableRendererFeature f in data.rendererFeatures)
            if (f is FullScreenPassRendererFeature full && full.passMaterial == fog) return true;
        return false;
    }
}
