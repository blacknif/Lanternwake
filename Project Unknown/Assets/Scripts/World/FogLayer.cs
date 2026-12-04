// Lanternwake - FogLayer
// Our extra fog on top of COZY's (COZY's is at its maximum and the Fog still looked thin, 16–18 Nov). Every frame, on
// every PC: how foggy it is where your camera is — the weathers COZY is blending right here (each area's own weather,
// faded by distance), each counting for its Strength below — then hands that to the Sea Fog full-screen pass
// (Assets/Shaders/LanternwakeSeaFog.shader) and to the drifting fog wisps around you. Nothing is sent over the
// network: every PC already shows the same weather (WeatherSync), so they agree.
// Lanternwake → World → Set Up Fog Layer adds this (to the WeatherSync object) and makes its materials.
using System.Collections.Generic;
using DistantLands.Cozy;
using DistantLands.Cozy.Data;
using UnityEngine;

public class FogLayer : MonoBehaviour
{
    [System.Serializable]
    public class FogWeather
    {
        public WeatherProfile weather;
        [Tooltip("How much of the full fog this weather brings (0–1). The Fog = 1.")]
        [Range(0f, 1f)] public float strength = 1f;
    }

    [Tooltip("Weathers that bring extra fog, and how much. Not listed = none (Clear, the harbour's weathers...).")]
    [SerializeField] private List<FogWeather> weathers = new List<FogWeather>();

    [Header("Fog (at full strength)")]
    [Tooltip("Fog per metre at the water. 0.05 ≈ things mostly gone by ~60 m.")]
    [SerializeField, Range(0f, 0.3f)] private float density = 0.05f;
    [Tooltip("How fast the fog thins going up (per metre). Bigger = a lower bank hugging the water, more sky above.")]
    [SerializeField, Range(0.005f, 0.5f)] private float heightFalloff = 0.06f;
    [Tooltip("Metres around you kept clear, so your own boat and crew stay crisp.")]
    [SerializeField, Range(0f, 30f)] private float nearClear = 6f;
    [Tooltip("A lit lantern keeps the Fog back this far around it (m): standing by one, your clear circle grows to this.")]
    [SerializeField, Range(0f, 40f)] private float lanternClear = 12f;
    [Tooltip("Seconds to settle when the fog changes (sailing in or out of it, a weather fading).")]
    [SerializeField, Min(0.1f)] private float settleSeconds = 2f;

    [Header("Wisps (soft patches drifting by near the water)")]
    [Tooltip("Made by Set Up Fog Layer: soft blob texture, URP particle shader. Empty = no wisps.")]
    [SerializeField] private Material wispMaterial;
    [Tooltip("Wisps per second at full fog.")]
    [SerializeField, Range(0f, 40f)] private float wispsPerSecond = 12f;
    [Tooltip("How far around you they appear (m).")]
    [SerializeField, Range(10f, 120f)] private float wispArea = 50f;
    [Tooltip("How see-through each wisp is at its thickest (0–1).")]
    [SerializeField, Range(0f, 1f)] private float wispOpacity = 0.18f;

    private static readonly int AmountId = Shader.PropertyToID("_LW_FogAmount");
    private static readonly int DensityId = Shader.PropertyToID("_LW_FogDensity");
    private static readonly int FalloffId = Shader.PropertyToID("_LW_FogHeightFalloff");
    private static readonly int SeaLevelId = Shader.PropertyToID("_LW_FogSeaLevel");
    private static readonly int NearClearId = Shader.PropertyToID("_LW_FogNearClear");
    private static readonly int CozyFogColourId = Shader.PropertyToID("CZY_FogColor4");

    private float amount;
    private Ocean ocean;
    private ParticleSystem wisps;

    /// <summary>How foggy it is where your camera is right now (0–1): readouts, radar range later.</summary>
    public float Amount => amount;
    private float lanternShown;

    private void OnDisable() => Shader.SetGlobalFloat(AmountId, 0f);

    // The nearest lit lantern pushes the Fog back around you: the full circle right beside it, shrinking as you walk
    // away (the Fog's clear zone is measured from your eyes). Eased, so lighting one fades the fog back softly.
    private float LanternClear()
    {
        Camera cam = Camera.main;
        float want = 0f;
        // In an area whose lighthouse is relit, a lantern holds the Fog back twice as far.
        float clear = lanternClear * (WeatherSync.Instance != null && WeatherSync.Instance.RelitHere ? 2f : 1f);
        if (cam != null)
            foreach (Light lamp in ItemGlow.LitLamps)
                if (lamp != null) want = Mathf.Max(want, clear - Vector3.Distance(cam.transform.position, lamp.transform.position) * 0.5f);
        // The boat's mast lantern (always lit; its upgrade tier sets how far). It fades slower with distance than a
        // hand lantern, so the whole deck, stern included, sits in its circle.
        if (cam != null && BoatLantern.Instance != null)
        {
            float boatClear = BoatUpgrades.LanternClear * (WeatherSync.Instance != null && WeatherSync.Instance.RelitHere ? 2f : 1f);
            want = Mathf.Max(want, boatClear - Vector3.Distance(cam.transform.position, BoatLantern.Instance.FlamePosition) * 0.25f);
            clear = Mathf.Max(clear, boatClear);
        }
        lanternShown = Mathf.MoveTowards(lanternShown, want, Time.deltaTime * clear * 0.8f);
        return lanternShown;
    }

    private void LateUpdate()
    {
        CozyWeather cozy = CozyWeather.instance;
        float target = 0f;
        if (cozy != null && cozy.weatherModule != null && cozy.weatherModule.currentWeatherProfiles != null)
            foreach (WeatherRelation w in cozy.weatherModule.currentWeatherProfiles)
                if (w != null && w.profile != null) target += w.weight * StrengthOf(w.profile);
        amount = Mathf.MoveTowards(amount, Mathf.Clamp01(target), Time.deltaTime / settleSeconds);

        if (ocean == null) ocean = FindAnyObjectByType<Ocean>();
        Shader.SetGlobalFloat(AmountId, amount);
        Shader.SetGlobalFloat(DensityId, density);
        Shader.SetGlobalFloat(FalloffId, heightFalloff);
        Shader.SetGlobalFloat(SeaLevelId, ocean != null ? ocean.SeaLevel : 0f);
        Shader.SetGlobalFloat(NearClearId, Mathf.Max(nearClear, LanternClear()));

        UpdateWisps(cozy);
    }

    private float StrengthOf(WeatherProfile profile)
    {
        foreach (FogWeather f in weathers)
            if (f.weather == profile) return f.strength;
        return 0f;
    }

    // ============ Wisps ============
    // One particle system that follows your camera; the wisps themselves stay where they were made (world space), so
    // sailing through them looks right. Made in code: only the material is an asset.
    private void UpdateWisps(CozyWeather cozy)
    {
        if (wispMaterial == null) return;
        Camera cam = cozy != null && cozy.cozyCamera != null ? cozy.cozyCamera : Camera.main;
        if (cam == null) return;
        if (wisps == null) wisps = MakeWisps();

        float sea = ocean != null ? ocean.SeaLevel : 0f;
        Vector3 eye = cam.transform.position;
        wisps.transform.position = new Vector3(eye.x, sea + 1.5f, eye.z);

        ParticleSystem.EmissionModule emission = wisps.emission;
        emission.rateOverTime = wispsPerSecond * amount;
        ParticleSystem.MainModule main = wisps.main;
        Color c = Shader.GetGlobalColor(CozyFogColourId);   // COZY's fog colour, so wisps match the fog
        c.a = wispOpacity;
        main.startColor = c;
    }

    private ParticleSystem MakeWisps()
    {
        var go = new GameObject("FogWisps");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // made where they are; you sail through them
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        // Kept modest: big see-through sprites over the whole screen are costly to draw (the first, 6-14 m version ran
        // at about 8 FPS in a check, 18 Nov). Many small soft patches read as fog just as well.
        main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 120;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(wispArea * 2f, 2.5f, wispArea * 2f);   // a flat slab of air just above the water

        // Fade in and out over each wisp's life, so none pops.
        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;   // a slow curl
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = wispMaterial;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maxParticleSize = 0.5f;   // never more than half the screen, even right in front of you

        ps.Play();
        return ps;
    }
}
