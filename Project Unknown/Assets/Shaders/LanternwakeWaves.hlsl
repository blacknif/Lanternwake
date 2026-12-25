// Lanternwake - LanternwakeWaves
// Gerstner waves for the ocean shader (Shader Graph Custom Function). SAME maths as Assets/Scripts/World/WaveMath.cs - change both together.
#ifndef LANTERNWAKE_WAVES_INCLUDED
#define LANTERNWAKE_WAVES_INCLUDED

// Set every frame by Ocean.cs (Shader.SetGlobal...), so every ocean material reads the same waves.
float4 _LW_WaveA[4];       // x,y = travel direction (XZ), z = k (2π / wavelength), w = crest height (m)
float4 _LW_WaveB[4];       // x = sideways push (m), y = phase (radians), zw unused
float  _LW_WaveCount;      // how many of the 4 slots are in use
float  _LW_SeaLevel;       // world Y of the calm sea
float  _LW_WaveFadeStart;  // a wave starts fading out this many wavelengths from the camera...
float  _LW_WaveFadeEnd;    // ...and is gone by this many (far vertices are too far apart to draw short waves)

// PositionWS: the vertex's world position (Shader Graph Position node, World).
// PositionOS / NormalOS: go into the Vertex Position / Normal blocks.
// Displacement: how far the wave moved this vertex (world metres); Uber's crest colour uses its Y.
void LanternwakeWaves_float(float3 PositionWS, out float3 PositionOS, out float3 NormalOS, out float3 Displacement)
{
#if defined(SHADERGRAPH_PREVIEW)
    // The node preview has no Ocean in it, so leave the preview shape alone.
    PositionOS = TransformWorldToObject(PositionWS);
    NormalOS = float3(0, 1, 0);
    Displacement = float3(0, 0, 0);
#else
    // Work fully in world space, on a calm sea at sea level: the object's scale and height can't distort the waves.
    float3 rest = float3(PositionWS.x, _LW_SeaLevel, PositionWS.z);
    float camDistance = distance(rest.xz, _WorldSpaceCameraPos.xz);

    float3 d = float3(0, 0, 0);
    float3 tangent = float3(1, 0, 0);
    float3 binormal = float3(0, 0, 1);

    [unroll]
    for (int i = 0; i < 4; i++)
    {
        if (i < (int)_LW_WaveCount)
        {
            float4 a = _LW_WaveA[i];
            float4 b = _LW_WaveB[i];

            float wavelength = 6.2831853 / a.z;
            float fade = 1.0 - smoothstep(wavelength * _LW_WaveFadeStart, wavelength * _LW_WaveFadeEnd, camDistance);
            float height = a.w * fade;
            float side = b.x * fade;

            float f = a.z * (a.x * rest.x + a.y * rest.z) - b.y;
            float s, c;
            sincos(f, s, c);

            d.x += side * a.x * c;
            d.y += height * s;
            d.z += side * a.y * c;

            float sideK = side * a.z * s;
            float heightK = height * a.z * c;
            tangent  += float3(-sideK * a.x * a.x, heightK * a.x, -sideK * a.x * a.y);
            binormal += float3(-sideK * a.x * a.y, heightK * a.y, -sideK * a.y * a.y);
        }
    }

    PositionOS = TransformWorldToObject(rest + d);
    NormalOS = TransformWorldToObjectNormal(normalize(cross(binormal, tangent)));
    Displacement = d;
#endif
}

// How far the waves move the water that started at calm-sea point restXZ. Same as WaveMath.GetDisplacement (no fade:
// this is used right at the camera, where nothing fades anyway).
float3 LanternwakeDisplacement(float2 restXZ)
{
    float3 d = float3(0, 0, 0);
    [unroll]
    for (int i = 0; i < 4; i++)
    {
        if (i < (int)_LW_WaveCount)
        {
            float4 a = _LW_WaveA[i];
            float4 b = _LW_WaveB[i];
            float f = a.z * (a.x * restXZ.x + a.y * restXZ.y) - b.y;
            float s, c;
            sincos(f, s, c);
            d.x += b.x * a.x * c;
            d.y += a.w * s;
            d.z += b.x * a.y * c;
        }
    }
    return d;
}

// World height of the water surface exactly above world point xz. Same as WaveMath.GetHeight: the waves push water
// sideways, so first walk back (4 small steps) to where the water above xz started.
float LanternwakeWaveHeight(float2 xz)
{
    float2 rest = xz;
    [unroll]
    for (int step = 0; step < 4; step++)
        rest = xz - LanternwakeDisplacement(rest).xz;
    return _LW_SeaLevel + LanternwakeDisplacement(rest).y;
}

// ---- Rivers and lakes (LanternwakeRiver.shadergraph: the sea's graph with these two functions in it) ----

// Like LanternwakeWaves_float, but the surface stays at the river's own height. In the last metre above the sea it picks up
// the sea's waves, so the two surfaces move together where they meet.
void LanternwakeRiver_float(float3 PositionWS, out float3 PositionOS, out float3 NormalOS, out float3 Displacement)
{
#if defined(SHADERGRAPH_PREVIEW)
    PositionOS = TransformWorldToObject(PositionWS);
    NormalOS = float3(0, 1, 0);
    Displacement = float3(0, 0, 0);
#else
    float share = 1.0 - smoothstep(0.0, 0.9, PositionWS.y - _LW_SeaLevel);
    float3 seaPosition, seaNormal, d;
    LanternwakeWaves_float(PositionWS, seaPosition, seaNormal, d);
    Displacement = d * share;
    PositionOS = TransformWorldToObject(PositionWS + Displacement);
    NormalOS = normalize(lerp(TransformWorldToObjectNormal(float3(0, 1, 0)), seaNormal, share));
#endif
}

// Soft blobs of light and dark, 0-1, one blob per unit.
float LanternwakeBlobs(float2 p)
{
    float2 c = floor(p), f = p - c;
    f = f * f * (3.0 - 2.0 * f);
    float4 n = frac(sin(float4(dot(c, float2(127.1, 311.7)), dot(c + float2(1, 0), float2(127.1, 311.7)),
                               dot(c + float2(0, 1), float2(127.1, 311.7)), dot(c + 1.0, float2(127.1, 311.7)))) * 43758.5453);
    return lerp(lerp(n.x, n.y, f.x), lerp(n.z, n.w, f.x), f.y);
}

// Only where URP's lighting is loaded (the underwater pass includes this file without it).
#if defined(UNIVERSAL_LIGHTING_INCLUDED) || defined(SHADERGRAPH_PREVIEW)
// The river's own touches on top of the sea's water. The model carries what they need (unity_pack.py):
//   River   b = how steeply it falls here, a = white water (lasts a few metres below a fall)
//   Depth   y = 1 on the river, going to 0 where it has become the sea
//   Along   x = metres down the river, y = metres across it: foam is drawn on these, so it follows every bend
void LanternwakeRiverFoam_float(float4 Colour, float Alpha, float4 River, float4 Depth, float4 Along, float3 PositionWS,
    out float4 OutColour, out float OutAlpha)
{
    OutColour = Colour;
    OutAlpha = Alpha;
#if !defined(SHADERGRAPH_PREVIEW)
    float t = _Time.y, fall = saturate(River.b), white = saturate(River.a), inland = saturate(Depth.y);
    float2 p = Along.xy;

    // Everything wobbles a little, so nothing looks ruled with a pen.
    float2 bend = float2(LanternwakeBlobs(p * 0.7 + 3.0), LanternwakeBlobs(p * 0.7 + 19.0)) - 0.5;

    // Falling: long ribbons at three sizes, the thin ones faster.
    float ribbons = LanternwakeBlobs(float2(p.x * 0.45 - t * 1.4, p.y * 2.6 + bend.y * 1.6)) * 0.34
                  + LanternwakeBlobs(float2(p.x * 0.90 - t * 2.8, p.y * 5.6 + bend.y * 2.4 + 7.0)) * 0.36
                  + LanternwakeBlobs(float2(p.x * 2.00 - t * 5.4, p.y * 11.0 + 31.0)) * 0.30;
    float lie = 0.62 - 0.17 * smoothstep(0.1, 0.7, fall);
    float falling = smoothstep(lie, lie + 0.07, ribbons) * smoothstep(0.04, 0.25, fall);

    // Below a fall, and where the river pushes into the sea: round froth that thins out as it drifts off.
    float meet = saturate(1.0 - abs(inland - 0.45) * 2.2) * step(0.001, inland);
    float churn = max(white, meet * 0.55);
    float froth = LanternwakeBlobs(float2(p.x * 1.7 - t * 1.3, p.y * 2.0) + bend * 1.6) * 0.42
                + LanternwakeBlobs(float2(p.x * 3.6 - t * 2.3, p.y * 4.2 + 11.0) + bend * 2.0) * 0.34
                + LanternwakeBlobs(float2(p.x * 8.0 - t * 3.8, p.y * 9.0 + 5.0)) * 0.24;
    float edge = 0.80 - 0.27 * churn;
    froth = smoothstep(edge, edge + 0.07, froth) * smoothstep(0.03, 0.3, churn);

    // Foam is lit by the day like everything else, but never brighter than the sea's own foam.
    Light sun = GetMainLight();
    float3 light = saturate(SampleSH(float3(0, 1, 0)) + sun.color * saturate(sun.direction.y));
    float3 foam = float3(0.94, 0.98, 0.98) * light;
    float far = saturate(1.5 - distance(PositionWS, _WorldSpaceCameraPos) / 220.0);

    OutColour.rgb = lerp(OutColour.rgb, foam, 0.20 * white);                                  // the water itself goes milky
    OutColour.rgb = lerp(OutColour.rgb, foam, saturate(max(falling * 0.85, froth * 0.75)) * far);
    OutAlpha = Alpha * smoothstep(0.0, 0.85, inland);                                         // melts into the sea

    // Seen from below (you dived in the lake): the same bright ceiling as the sea's (LanternwakeOceanUnderside).
    float3 face = cross(ddy(PositionWS), ddx(PositionWS)), toCamera = normalize(_WorldSpaceCameraPos - PositionWS);
    if (face.y * dot(face, toCamera) < 0.0)
    {
        float up = saturate(-toCamera.y);
        OutColour.rgb = float3(0.42, 0.76, 0.78) * (1.0 + 0.7 * up * up) * light;
        OutAlpha = lerp(0.55, 0.9, up);
    }
#endif
}
#endif

#endif
