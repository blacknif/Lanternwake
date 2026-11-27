// Lanternwake - WorldFontSetup
// Lanternwake → UI → Make World Text Fonts: makes TextMeshPro font assets from TT Trailers Bold and DemiBold
// (Assets/Resources/Fonts, so WorldFonts finds them in builds too), then switches every text in the open scene(s) to
// them and redraws the shop's price tags with the bigger, backed style. Safe to run again (existing assets are kept).
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public static class WorldFontSetup
{
    private const string Folder = "Assets/Resources/Fonts";
    // Everything our texts use, added up front so nothing has to be generated in the middle of play.
    private const string Characters = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·×−–—→…•";

    [MenuItem("Lanternwake/UI/Make World Text Fonts")]
    private static void Make()
    {
        TMP_FontAsset bold = MakeFont("Assets/Fonts/TT Trailers Trial Bold.ttf", "LW World Bold SDF");
        TMP_FontAsset demi = MakeFont("Assets/Fonts/TT Trailers Trial DemiBold.ttf", "LW World DemiBold SDF");
        if (bold == null || demi == null) return;

        int texts = 0;
        foreach (TextMeshPro t in Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.font == bold || t.font == demi) continue;
            Undo.RecordObject(t, "Use world font");
            t.font = bold;
            EditorUtility.SetDirty(t);
            texts++;
        }
        int offers = 0;
        foreach (ShopOffer offer in Object.FindObjectsByType<ShopOffer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            offer.RefreshDisplay();   // bigger price tag on a dark backing
            offers++;
        }
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"[WorldFontSetup] World fonts ready in {Folder}; {texts} text(s) switched to TT Trailers, {offers} price tag(s) redrawn. Press Ctrl+S.");
    }

    private static TMP_FontAsset MakeFont(string fontPath, string assetName)
    {
        string path = $"{Folder}/{assetName}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (existing != null) return existing;

        var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
        if (font == null) { Debug.LogError($"[WorldFontSetup] {fontPath} not found."); return null; }
        if (!AssetDatabase.IsValidFolder(Folder)) { Directory.CreateDirectory(Folder); AssetDatabase.Refresh(); }

        // Signed distance field at 90 pt with 9 px padding: sharp at any size, and a clean outline.
        TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        asset.name = assetName;
        AssetDatabase.CreateAsset(asset, path);
        // The atlas texture and material must live inside the font asset, or they're lost on reload.
        asset.atlasTextures[0].name = $"{assetName} Atlas";
        AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
        asset.material.name = $"{assetName} Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        asset.TryAddCharacters(Characters, out string missing);
        if (!string.IsNullOrEmpty(missing)) Debug.LogWarning($"[WorldFontSetup] {assetName}: the font has no '{missing}'.");
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset;
    }
}
