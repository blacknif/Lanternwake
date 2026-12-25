// Lanternwake - MistwoodPasses
// The passes every Mistwood shader needs besides its colour one: shadows, depth, and depth with normals (for the soft
// contact shading). The shader that includes this has already defined Vert() and, if it wants, SoftNormal().
#ifndef LW_MISTWOOD_PASSES
#define LW_MISTWOOD_PASSES
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

#ifndef MIST_HOLES
#define MIST_HOLES(i)      // a shader with cut-out pictures says here how to throw its holes away
#endif

float3 _LightDirection;
float3 _LightPosition;

Varyings ShadowVert(Attributes v)
{
    Varyings o = Vert(v);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 l = normalize(_LightPosition - o.positionWS);
#else
    float3 l = _LightDirection;
#endif
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, normalize(o.normalWS.xyz), l)));
    return o;
}
half4 ShadowFrag(Varyings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i); MIST_HOLES(i);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(i.positionCS);
#endif
    return 0;
}
half DepthFrag(Varyings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i); MIST_HOLES(i);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(i.positionCS);
#endif
    return i.positionCS.z;
}
half4 DepthNormalsFrag(Varyings i, FRONT_FACE_TYPE side : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i); MIST_HOLES(i);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(i.positionCS);
#endif
    float3 n = NormalizeNormalPerPixel(i.normalWS.xyz);
#if defined(LW_MISTWOOD_WORLD)      // walls and wood: seen from behind, the surface looks the other way (leaves keep their round light)
    n *= IS_FRONT_VFACE(side, 1.0, -1.0);
#endif
#if defined(_GBUFFER_NORMALS_OCT)
    float2 o = saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5);
    return half4(PackFloat2To888(o), 0);
#else
    return half4(n, 0);
#endif
}
#endif
