// Lanternwake - MistwoodCommon
// Shared by every Mistwood shader: the soft noise picture, the colour of the grass field (ground and blades both ask for
// it, so they melt together), the wind, and the lighting call. Mirrors ArtSource/Mistwood/look.py, where the look was made.
#ifndef LW_MISTWOOD_COMMON
#define LW_MISTWOOD_COMMON

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

TEXTURE2D(_MistNoise);          SAMPLER(sampler_MistNoise);     // R 4 blobs across, G 9, B 20, A 45
TEXTURE2D_ARRAY(_Colours);      SAMPLER(sampler_Colours);
TEXTURE2D_ARRAY(_Normals);      SAMPLER(sampler_Normals);
TEXTURE2D_ARRAY(_Masks);        SAMPLER(sampler_Masks);         // R metal, G crevice shade, B height, A smoothness

// Set by InstancedField every frame: where the camera is, so grass can shrink away before it is dropped.
float4 _MistFieldFade;          // x = grass starts shrinking, y = grass is gone (m)

float4 _MistOrigin;             // where the island stands in the world: the blades and the ground must ask about the same spot
float4 _MistBog;                // the Mire: x, z on the island, how far it reaches (m), the height of its water in the world
#define MIST_FEET 8
float4 _MistFeet[MIST_FEET];    // where everyone stands
float _MistFeetCount;

half3 Hex(half r, half g, half b) { return SRGBToLinear(half3(r, g, b) / 255.0h); }
half4 Noise(float2 at, float metres) { return SAMPLE_TEXTURE2D(_MistNoise, sampler_MistNoise, at / metres); }
half4 NoiseV(float2 at, float metres) { return SAMPLE_TEXTURE2D_LOD(_MistNoise, sampler_MistNoise, at / metres, 0); }

/// The finished, flat colour of the field at a spot: two greens and a hard cloud-shaped shade from one soft bump.
half3 FieldColour(float2 at, half4 shapes)      // shapes = field noise at this spot (see FieldShapes)
{
    half h = smoothstep(0.34h, 0.66h, shapes.x);
    half3 c = lerp(Hex(127, 171, 98), Hex(173, 200, 115), smoothstep(0.42h, 0.60h, h));
    c *= lerp(1.0h, Hex(242, 226, 168), 0.6h * smoothstep(0.46h, 0.64h, shapes.z));
    half lit = smoothstep(0.42h, 0.54h, shapes.y);
    c *= lerp(Hex(126, 169, 164), 1.0h, lit);
    return c;
}
/// From far off, the crisp patches of the field would look like camouflage: they melt into one green. Ground and blades both ask.
half3 Afar(half3 c, float3 at) { return lerp(c, Hex(128, 163, 104), 0.86h * smoothstep(14.0, 62.0, distance(at, _WorldSpaceCameraPos))); }
/// Moss has a picture of its own (surfaces.py "Moss", the last in the stack). MOSS_MEAN = its average colour, to tint it without darkening it.
#define MOSS_SLICE 64
#define MOSS_MEAN half3(0.170h, 0.281h, 0.062h)
/// How boggy a spot is (0-1): close to the Mire's water and hardly above it.
half Boggy(float2 at, float high) { return smoothstep(_MistBog.z, _MistBog.z - 14.0, distance(at, _MistBog.xy)) * smoothstep(1.35, 0.45, high - _MistBog.w); }
/// Peat moss instead of meadow: olive cushions, straw-coloured sedge and patches of deep red.
half3 BogColour(float2 at)
{
    half a = Noise(at, 11.0).g, b = Noise(at + 5.0, 6.0).b, d = Noise(at + 13.0, 17.0).g;
    half3 c = lerp(Hex(94, 108, 58), Hex(150, 150, 80), smoothstep(0.40h, 0.60h, a)); c = lerp(c, Hex(184, 156, 92), 0.7h * smoothstep(0.50h, 0.66h, b));
    return lerp(c, Hex(158, 84, 62), 0.75h * smoothstep(0.56h, 0.66h, d));
}
half4 FieldShapes(float2 at)
{
    half a = Noise(at, 27.0).g, b = Noise(at + 0.35, 27.0).g, big = Noise(at, 90.0).r;
    return half4(a, 0.5h + (a - b) * 9.0h, big, 0);
}
half4 FieldShapesV(float2 at)
{
    half a = NoiseV(at, 27.0).g, b = NoiseV(at + 0.35, 27.0).g, big = NoiseV(at, 90.0).r;
    return half4(a, 0.5h + (a - b) * 9.0h, big, 0);
}

/// A slow gust that rolls over the island, plus a small quick flutter. Returns a sideways push in metres (for sway = 1).
float3 Wind(float3 at)
{
    float gust = NoiseV(at.xz + _Time.y * float2(2.6, 1.7), 46.0).r;
    float2 push = float2(0.82, 0.57) * (gust * gust * 0.55 + 0.06);
    push += float2(sin(_Time.y * 2.1 + at.x * 0.7 + at.z * 0.4), cos(_Time.y * 1.7 + at.z * 0.6)) * 0.05;
    return float3(push.x, -dot(push, push) * 0.35, push.y);
}

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;      // already scaled to the texture
    float2 card : TEXCOORD1;    // x = which texture, y = moss (0-1), glow (2+) or glass (-1)
    half4 colour : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float4 uv : TEXCOORD1;                  // xy = uv, zw = card
    half4 normalWS : TEXCOORD2;             // w = fog
    half4 tangentWS : TEXCOORD3;
    half4 colour : TEXCOORD4;
    half4 field : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

/// Light from the sky: probe volumes if the scene has them, otherwise the ambient colour.
half3 SkyLight(float3 at, half3 n, half3 view, float2 pixel)
{
    half4 occlusion = 1, shadowMask = 1;
#if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
    return SAMPLE_GI(half3(0, 0, 0), GetAbsolutePositionWS(at), n, view, pixel, occlusion, shadowMask);
#else
    return max(0, SampleSH(n));
#endif
}
InputData Spot(Varyings i, half3 n)
{
    InputData d = (InputData)0;
    d.positionWS = i.positionWS; d.positionCS = i.positionCS; d.normalWS = n;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
    d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
    d.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1), i.normalWS.w);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    d.bakedGI = SkyLight(i.positionWS, n, d.viewDirectionWS, i.positionCS.xy);
    d.shadowMask = half4(1, 1, 1, 1);
    return d;
}
#if defined(_TOON)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
half Band(half x, half edge) { return smoothstep(edge - 0.03h, edge + 0.03h, x); }
/// Thin drawn lines where one thing stops and another starts, found in the depth and normals the game already makes for its soft
/// contact shadows. They fade out with distance.
half Ink(InputData d)
{
    float2 px = 1.0 / _ScreenParams.xy * max(1.0, _ScreenParams.y / 1080.0), uv = d.normalizedScreenSpaceUV; float far = distance(d.positionWS, _WorldSpaceCameraPos);
    float c = SampleSceneDepth(uv), e = 0; half3 n = SampleSceneNormals(uv); half turn = 0; float2 O[2] = { float2(1, 1), float2(1, -1) };
    for (int k = 0; k < 2; k++)
    {
        float2 o = O[k] * px * 0.75; e = max(e, abs(SampleSceneDepth(uv + o) + SampleSceneDepth(uv - o) - 2 * c) / max(c, 1e-6));
        turn = max(turn, max(distance(SampleSceneNormals(uv + o), n), distance(SampleSceneNormals(uv - o), n)));
    }
    return max(smoothstep(0.02, 0.06, e), smoothstep(0.45h, 0.85h, turn) * 0.75h) * saturate(1.3 - far / 28.0);
}
/// Anime light: every surface is either lit or in shade, with a clean edge between. Shade is a deeper version of the same colour.
half3 ToonLight(InputData inputData, SurfaceData s)
{
    half3 n = inputData.normalWS, v = inputData.viewDirectionWS; half4 mask = half4(1, 1, 1, 1); AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, s);
    Light light = GetMainLight(inputData, mask, ao); half on = Band(dot(n, light.direction) * light.shadowAttenuation, 0.16h);
    half3 sum = inputData.bakedGI * lerp(1.0h, ao.indirectAmbientOcclusion, 0.5h) + light.color * on * 0.80h; half lit = on * 0.5h;
#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        light = GetAdditionalLight(lightIndex, inputData, mask, ao); half a = light.distanceAttenuation * Band(dot(n, light.direction) * light.shadowAttenuation, 0.10h); sum += light.color * a * 0.62h; lit += saturate(a) * 0.4h;
    LIGHT_LOOP_END
#endif
    half3 deep = s.albedo * lerp(half3(0.86h, 0.80h, 0.92h), 1.0h, saturate(lit * 1.6h)); half rim = Band(pow(1 - saturate(dot(n, v)), 3), 0.55h) * saturate(lit);
    return deep * sum * (1 + rim * 0.35h);
}
#endif
/// The soft dark patch people leave on whatever they stand next to: each body counts as an upright capsule.
half Bodies(float3 p, half3 n)
{
    half open = 1;
    [loop] for (int k = 0; k < (int)_MistFeetCount; k++)
    {
        float3 to = _MistFeet[k].xyz + float3(0, clamp(p.y - _MistFeet[k].y, 0.30, 1.50), 0) - p; float d2 = max(dot(to, to), 0.0784);
        if (d2 < 4.0) open *= 1 - saturate(dot(n, to) / sqrt(d2) + 0.25) * 0.0784 / d2 * 0.75;
    }
    return open;
}
half4 LightIt(Varyings i, half3 n, half3 colour, half metal, half smooth, half shade, half3 glow)
{
    InputData d = Spot(i, n); SurfaceData s = (SurfaceData)0;
    half bodies = Bodies(i.positionWS, n); colour *= lerp(1.0h, bodies, 0.45h);
    s.albedo = colour; s.metallic = metal; s.smoothness = smooth; s.occlusion = shade * bodies; s.emission = glow; s.alpha = 1; s.normalTS = half3(0, 0, 1);
#if defined(_TOON)
    half4 c = half4(ToonLight(d, s), 1); c.rgb = lerp(c.rgb, c.rgb * half3(0.30h, 0.22h, 0.27h), Ink(d) * _Ink) + glow;
#else
    half4 c = UniversalFragmentPBR(d, s);
#endif
    c.rgb = MixFog(c.rgb, d.fogCoord);
    return half4(c.rgb, 1);
}
#endif
