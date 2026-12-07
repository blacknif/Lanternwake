// Lanternwake - FogLayer
// Our extra fog on top of COZY's (COZY's is at its maximum and the Fog still looked thin, 16–18 Nov). Every frame, on
// every PC: how foggy it is where your camera is — the weathers COZY is blending right here (each area's own weather,
// faded by distance), each counting for its Strength below — then hands that to the Sea Fog full-screen pass
// (Assets/Shaders/LanternwakeSeaFog.shader) and to the drifting fog wisps around you. Nothing is sent over the
// network: every PC already shows the same weather (WeatherSync), so they agree.
// Each area also has its own fog colour (Areas below): COZY's fog colours are tinted toward it after COZY sets them
// each frame, so its sky, distance fog, this fog and the wisps all take the area's colour, blended as you sail between
// areas (WeatherSync.AreaMix). The tint keeps COZY's brightness, so nights stay dark. An area's Haze is a light fog it
// always has, whatever the weather (Driftwood Harbour's warm lantern haze).
// Lanternwake → World → Set Up Fog Layer adds this (to the WeatherSync object) and makes its materials.
using System.Collections.Generic;
using DistantLands.Cozy;
using DistantLands.Cozy.Data;
using UnityEngine;

[DefaultExecutionOrder(1000)]   // after COZY's Atmosphere module sets its fog colours (its LateUpdate), so the tint sticks
public class FogLayer : MonoBehaviour
{
    [System.Serializable]
    public class FogWeather
    {
        public WeatherProfile weather;
        [Tooltip("How much of the full fog this weather brings (0–1). The Fog = 1.")]
        [Range(0f, 1f)] public float strength = 1f;
    }

    [System.Serializable]
    public class AreaLook
    {
        [Tooltip("The area's name in WeatherSync's list (Open Sea, Shallows, Driftwood Harbour...).")]
        public string area;
        [Tooltip("The fog's colour here. Only its hue counts: COZY's time of day still sets how bright it is.")]
        public Color tint = Color.white;
        [Tooltip("How far COZY's fog colours are pulled toward the tint (0 = COZY's own, 1 = fully tinted).")]
        [Range(0f, 1f)] public float tintStrength = 0.5f;
        [Tooltip("Fog this area always has, whatever the weather (0–1 of the full Fog).")]
        [Range(0f, 1f)] public float haze;

        public AreaLook(string area, Color tint, float tintStrength, float haze)
        {
            this.area = area; this.tint = tint; this.tintStrength = tintStrength; this.haze = haze;
        }
    }

    [Tooltip("Weathers that bring extra fog, and how much. Not listed = none (Clear, the harbour's weathers...).")]
    [SerializeField] private List<FogWeather> weathers = new List<FogWeather>();

    [Tooltip("Each area's fog colour and lasting haze. Change them during Play to try colours (the list resets when Play stops).")]
    [SerializeField] private List<AreaLook> areas = new List<AreaLook>
    {
        new AreaLook("Open Sea", new Color(0.62f, 0.70f, 0.80f), 0.5f, 0f),            // the Fog: cool blue-grey
        new AreaLook("Shallows", new Color(0.52f, 0.82f, 0.72f), 0.5f, 0f),            // sea-green
        new AreaLook("Driftwood Harbour", new Color(1f, 0.74f, 0.52f), 0.55f, 0.3f),   // warm peach-amber, always a little hazy
    };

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

    private float amount, haze;
    private Ocean ocean;
    private readonly Dictionary<string, float> mix = new Dictionary<string, float>();
    private static readonly int[] CozyFogIds =
    {
        Shader.PropertyToID("CZY_FogColor1"), Shader.PropertyToID("CZY_FogColor2"), Shader.PropertyToID("CZY_FogColor3"),
        Shader.PropertyToID("CZY_FogColor4"), Shader.PropertyToID("CZY_FogColor5"),
    };
    private readonly Color[] written = new Color[5];   // what we set last frame: if COZY didn't set a new one, don't tint twice
    private ParticleSystem wisps;

    /// <summary>How foggy it is where your camera is right now (0–1), from the weather only (an area's haze isn't
    /// counted: it doesn't shrink the radar or make Bearing talk about fog).</summary>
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

        if (WeatherSync.Instance != null) WeatherSync.Instance.AreaMix(mix); else mix.Clear();
        haze = Mathf.MoveTowards(haze, AreaHaze(), Time.deltaTime / settleSeconds);
        TintCozyFog();

        if (ocean == null) ocean = FindAnyObjectByType<Ocean>();
        Shader.SetGlobalFloat(AmountId, Mathf.Max(amount, haze));
        float night = WeatherSync.Instance != null ? WeatherSync.Instance.Night : 0f;
        Shader.SetGlobalFloat(DensityId, density * NightMath.FogMultiplier(night));   // thicker at night (only where there's fog)
        Shader.SetGlobalFloat(FalloffId, heightFalloff);
        Shader.SetGlobalFloat(SeaLevelId, ocean != null ? ocean.SeaLevel : 0f);
        Shader.SetGlobalFloat(NearClearId, Mathf.Max(nearClear, LanternClear()));

        UpdateWisps(cozy);
    }

    // ============ Area colours and haze ============
    private float AreaHaze()
    {
        float h = 0f;
        foreach (AreaLook a in areas)
            if (a != null && mix.TryGetValue(a.area, out float w)) h += w * a.haze;
        return h;
    }

    // The tint here: the areas' tints blended by how much you're in each (as linear colour), and how strongly.
    private bool AreaTint(out Color tint, out float strength)
    {
        tint = Color.black;
        strength = 0f;
        float total = 0f;
        foreach (AreaLook a in areas)
        {
            if (a == null || !mix.TryGetValue(a.area, out float w) || w <= 0f) continue;
            tint += a.tint.linear * w;
            strength += a.tintStrength * w;
            total += w;
        }
        return total > 0.001f;
    }

    private static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

    // COZY has just set its fog colours this frame (in its Update): pull each toward the area's tint, keeping its
    // brightness, so the time of day still shows.
    private void TintCozyFog()
    {
        if (!AreaTint(out Color tint, out float strength) || strength <= 0f) return;
        float tintLum = Mathf.Max(Luminance(tint), 0.0001f);
        for (int i = 0; i < CozyFogIds.Length; i++)
        {
            Color c = Shader.GetGlobalColor(CozyFogIds[i]);
            if (c == written[i]) continue;   // COZY didn't set it again: it's still our tinted one
            Color tinted = tint * (Luminance(c) / tintLum);
            Color result = Color.Lerp(c, tinted, strength);
            result.a = c.a;
            Shader.SetGlobalColor(CozyFogIds[i], result);
            written[i] = result;
        }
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
