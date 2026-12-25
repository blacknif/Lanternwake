// Lanternwake - Effects
// Plays the game's effect graphs (Assets/Resources/Effects/*.vfx, Unity's Visual Effect Graph) by name, on this PC only:
// nothing here is networked, whoever sees the shot plays it. Each one is reused from the EffectPool.
// Every graph points along +Z: a shot's direction, or straight out of the surface that was hit.
// How to add one: lanternwake-effects.md.
using System.Collections.Generic;
using DistantLands.Cozy;
using UnityEngine;
using UnityEngine.VFX;

public static class Effects
{
    private static readonly Dictionary<string, VisualEffectAsset> graphs = new Dictionary<string, VisualEffectAsset>();
    private static readonly int LightId = Shader.PropertyToID("Light"), SizeId = Shader.PropertyToID("Size"), FlamesId = Shader.PropertyToID("Flames"),
                                SparksId = Shader.PropertyToID("Sparks"), SmokeId = Shader.PropertyToID("Smoke"), HangingId = Shader.PropertyToID("Hanging Smoke"),
                                PuffsId = Shader.PropertyToID("Puffs");
    /// <summary>The layer drawn after the sea fog (Editor/EffectLayerSetup). Only close effects use it: far ones should be fogged.</summary>
    public const string LayerName = "Effects";
    private const float CloseUp = 20f;
    private static int lightFrame = -1;
    private static Color lightNow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { graphs.Clear(); lightFrame = -1; }

    /// <summary>Plays a graph once. seconds = when it's put back (longer than its longest smoke). Null if there's no such graph.</summary>
    public static VisualEffect Play(string name, Vector3 at, Quaternion facing, float seconds = 2.6f, float scale = 1f)
    {
        VisualEffect effect = Ready(name, at, facing, seconds, scale);
        if (effect != null) effect.Reinit();
        return effect;
    }

    /// <summary>A gun going off. size = how big (1 = the Revolver), smoke = how much of it.</summary>
    public static VisualEffect Shot(Vector3 at, Vector3 dir, float size, float flames, float sparks, float smoke, float hanging)
    {
        VisualEffect effect = Ready("Shot", at, Facing(dir), 2.8f, 1f);
        if (effect == null) return null;
        effect.SetFloat(SizeId, size);
        effect.SetFloat(FlamesId, flames);
        effect.SetFloat(SparksId, sparks);
        effect.SetFloat(SmokeId, smoke);
        effect.SetFloat(HangingId, hanging);
        effect.Reinit();
        return effect;
    }

    /// <summary>A thin thread of smoke, from a barrel or a spent case. Move what it returns to keep it at the barrel.</summary>
    public static VisualEffect Wisp(Vector3 at, float size, float puffs)
    {
        VisualEffect effect = Ready("Wisp", at, Quaternion.identity, 2.6f, 1f);
        if (effect == null) return null;
        effect.SetFloat(SizeId, size);
        effect.SetFloat(PuffsId, puffs);
        effect.Reinit();
        return effect;
    }

    public static Quaternion Facing(Vector3 dir) => dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;

    private static VisualEffect Ready(string name, Vector3 at, Quaternion facing, float seconds, float scale)
    {
        if (!graphs.TryGetValue(name, out VisualEffectAsset graph))
        {
            graph = Resources.Load<VisualEffectAsset>("Effects/" + name);
            if (graph == null) Debug.LogWarning($"[Effects] No graph called \"{name}\" in Assets/Resources/Effects.");
            graphs[name] = graph;
        }
        if (graph == null) return null;
        GameObject go = EffectPool.Get("Effect " + name, () => Make(graph), at, facing);
        go.transform.localScale = Vector3.one * scale;
        int layer = LayerMask.NameToLayer(LayerName);
        Camera cam = Camera.main;
        go.layer = layer >= 0 && cam != null && (cam.transform.position - at).sqrMagnitude < CloseUp * CloseUp ? layer : 0;
        EffectPool.ReleaseAfter(go, seconds);
        var effect = go.GetComponent<VisualEffect>();
        if (effect.HasVector4(LightId)) effect.SetVector4(LightId, LightHere());
        return effect;
    }

    private static GameObject Make(VisualEffectAsset graph)
    {
        var go = new GameObject("Effect");
        go.AddComponent<VisualEffect>().visualEffectAsset = graph;
        return go;
    }

    /// <summary>How light it is here now, for looks made without a graph (BladeTrail).</summary>
    public static Color LightNow => LightHere();

    // How light it is now: smoke is a painted picture, so without this it would glow white at night.
    private static Color LightHere()
    {
        if (lightFrame == Time.frameCount) return lightNow;
        lightFrame = Time.frameCount;
        var up = new[] { Vector3.up };
        var sky = new Color[1];
        RenderSettings.ambientProbe.Evaluate(up, sky);
        Light sun = CozyWeather.instance != null ? CozyWeather.instance.sunLight : RenderSettings.sun;
        Color c = sky[0];
        if (sun != null && sun.isActiveAndEnabled) c += sun.color.linear * (sun.intensity * 0.6f * Mathf.Clamp01(-sun.transform.forward.y * 3f));
        c.r = Mathf.Clamp(c.r, 0.05f, 1.1f); c.g = Mathf.Clamp(c.g, 0.05f, 1.1f); c.b = Mathf.Clamp(c.b, 0.06f, 1.1f); c.a = 1f;
        return lightNow = c;
    }
}
