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

#endif
