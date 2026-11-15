// Lanternwake - KeeperTools
// Editor menu that makes a light, colour-free copy of the Keeper's coat texture, so the game can tint the coat in any crew colour.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class KeeperTools
{
    private const string MenuPath = "Lanternwake/Art/Make Tintable Coat Texture (Keeper)";
    private const string VrmPath = "Assets/Art/Characters/Keeper.vrm";
    private const string CoatMaterialName = "N00_007_01_Tops_01_CLOTH";
    private const string OutputPath = "Assets/Art/Characters/Keeper_Coat_Tintable.png";

    // The coat's own colour (blue from VRoid) becomes this light cream. In game the crew colour is MULTIPLIED over it,
    // and multiplying only gives clean colours on a light, colour-free base (amber over blue would turn muddy olive).
    private static readonly Color Cream = new Color(1f, 0.98f, 0.94f);
    // Where the plain fabric lands (1 = white). Below 1 so lighter details (stripes, zip) still show a little.
    private const float FabricBrightness = 0.93f;

    [MenuItem(MenuPath)]
    private static void MakeTintableCoat()
    {
        Material coat = AssetDatabase.LoadAllAssetsAtPath(VrmPath).OfType<Material>()
            .FirstOrDefault(m => m.name == CoatMaterialName);
        if (coat == null || coat.GetTexture("_MainTex") == null)
        {
            EditorUtility.DisplayDialog("Keeper coat",
                $"Couldn't find the coat material '{CoatMaterialName}' (with a texture) inside {VrmPath}.\n" +
                "Check the VRM imported without errors, or tell Claude the coat material's new name.", "OK");
            return;
        }

        Texture source = coat.GetTexture("_MainTex");
        Color32[] pixels = ReadPixels(source, out int width, out int height);

        // The most common brightness among visible pixels is the plain fabric: scale everything relative to it,
        // so folds, seams and cuffs keep their light/dark shading but lose their colour.
        int[] histogram = new int[256];
        foreach (Color32 c in pixels)
            if (c.a > 127) histogram[Mathf.Clamp(Mathf.RoundToInt(Luma(c) * 255f), 0, 255)]++;
        int peak = 1;
        for (int i = 1; i < 256; i++) if (histogram[i] > histogram[peak]) peak = i;
        float fabric = peak / 255f;

        var output = new Color32[pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            float v = Mathf.Clamp01(Luma(pixels[i]) / fabric * FabricBrightness);
            output[i] = new Color(v * Cream.r, v * Cream.g, v * Cream.b, pixels[i].a / 255f);
        }

        var result = new Texture2D(width, height, TextureFormat.RGBA32, false);
        result.SetPixels32(output);
        File.WriteAllBytes(OutputPath, result.EncodeToPNG());
        Object.DestroyImmediate(result);

        AssetDatabase.ImportAsset(OutputPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(OutputPath);
        importer.sRGBTexture = true;
        importer.alphaIsTransparency = true;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();

        Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture2D>(OutputPath);
        Debug.Log($"[KeeperTools] Wrote {OutputPath} ({width}x{height}, fabric brightness was {peak}/255).");
    }

    // The VRM's textures aren't CPU-readable, so draw the texture into a temporary render texture and read that back.
    // sRGB render texture = we get the same colour values the artist painted.
    private static Color32[] ReadPixels(Texture source, out int width, out int height)
    {
        width = source.width;
        height = source.height;
        RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(source, rt);
        RenderTexture.active = rt;
        var readable = new Texture2D(width, height, TextureFormat.RGBA32, false);
        readable.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        readable.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        Color32[] pixels = readable.GetPixels32();
        Object.DestroyImmediate(readable);
        return pixels;
    }

    private static float Luma(Color32 c) => (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
}
