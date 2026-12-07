// Lanternwake - NoAurora
// Turns COZY's aurora off (Jovan, 6 Dec: "maybe we can just remove the auroras"). COZY sizes the aurora to the camera's
// 300 m view distance, so its curtains hung ~100 m away and turned the whole sky (and the scenery behind them) green.
// Whenever COZY starts an aurora, this stops it and hides it. Looks only, on each PC; starts itself, nothing to set up.
// To bring auroras back later: delete this script (and give them a proper sky-only look first).
using DistantLands.Cozy;
using UnityEngine;

public class NoAurora : MonoBehaviour
{
    private const float CheckEvery = 0.5f;   // COZY starts the aurora when the night's ambience changes

    private static NoAurora running;
    private float nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (running != null) return;
        var go = new GameObject("NoAurora") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        running = go.AddComponent<NoAurora>();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + CheckEvery;
        CozyWeather weather = CozyWeather.instance;
        if (weather == null || weather.particleFXParent == null) return;

        foreach (ParticleSystemRenderer r in weather.particleFXParent.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            if (!r.enabled || !IsAurora(r)) continue;
            r.enabled = false;
            if (r.TryGetComponent(out ParticleSystem ps)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    // COZY names the effect after its profile ("Aurora Borealis (Green) Particle FX"); its materials are "Aurora"/"Aurora 1".
    private static bool IsAurora(ParticleSystemRenderer r)
    {
        if (r.sharedMaterial != null && r.sharedMaterial.name.Contains("Aurora")) return true;
        CozyParticles fx = r.GetComponentInParent<CozyParticles>(true);
        return fx != null && fx.name.Contains("Aurora");
    }
}
