// Lanternwake - EffectLayerSetup
// Lanternwake → World → Draw Effects On Top Of Fog: the sea fog is painted over the finished picture, and see-through things
// aren't in the depth it reads, so it fogged the smoke in front of you as if it were the sky far behind it. This gives
// close effects a layer of their own ("Effects") that PC_Renderer draws after the fog instead of before it. Walls and
// hulls still hide them. Safe to run again.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class EffectLayerSetup
{
    private const string RendererPath = "Assets/Settings/PC_Renderer.asset", FeatureName = "Effects After Fog";

    [MenuItem("Lanternwake/World/Draw Effects On Top Of Fog")]
    private static void SetUp()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[EffectLayerSetup] Stop playing first."); return; }
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (renderer == null) { Debug.LogError($"[EffectLayerSetup] {RendererPath} not found."); return; }
        int layer = Layer();
        if (layer < 0) { Debug.LogError("[EffectLayerSetup] No free layer left."); return; }

        RenderObjects feature = null;
        foreach (ScriptableRendererFeature f in renderer.rendererFeatures)
            if (f is RenderObjects r && f.name == FeatureName) feature = r;
        if (feature == null)
        {
            // The same steps as the Add Renderer Feature button. Last in the list = after the fog and underwater passes.
            feature = ScriptableObject.CreateInstance<RenderObjects>();
            feature.name = FeatureName;
            feature.hideFlags |= HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(feature, renderer);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
            var so = new SerializedObject(renderer);
            SerializedProperty list = so.FindProperty("m_RendererFeatures"), map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            so.ApplyModifiedProperties();
        }
        RenderObjects.RenderObjectsSettings s = feature.settings;
        s.passTag = FeatureName;
        s.Event = RenderPassEvent.BeforeRenderingPostProcessing;   // where the fog is drawn; before the glow, so fire still glows
        s.filterSettings.RenderQueueType = RenderQueueType.Transparent;
        s.filterSettings.LayerMask = 1 << layer;
        s.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.None;
        renderer.transparentLayerMask = renderer.transparentLayerMask & ~(1 << layer);   // or they'd be drawn twice
        feature.Create();
        EditorUtility.SetDirty(feature);
        EditorUtility.SetDirty(renderer);
        AssetDatabase.SaveAssets();
        Debug.Log($"[EffectLayerSetup] Close effects (layer {layer}, \"{Effects.LayerName}\") are now drawn after the fog.");
    }

    // The effects' layer, named in the first free slot if it doesn't exist yet.
    private static int Layer()
    {
        int found = LayerMask.NameToLayer(Effects.LayerName);
        if (found >= 0) return found;
        var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tags.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
        {
            if (!string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue)) continue;
            layers.GetArrayElementAtIndex(i).stringValue = Effects.LayerName;
            tags.ApplyModifiedProperties();
            return i;
        }
        return -1;
    }
}
