// Lanternwake - MistwoodFoliage (code for MistwoodFoliage.shader)
#ifndef LW_MISTWOOD_FOLIAGE
#define LW_MISTWOOD_FOLIAGE
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
    half _Grass, _Through, _Sway;
CBUFFER_END
float4 _MistLeaves[36];         // three colours for each kind of leaf: shade, middle, light (set by InstancedField)
#include "Assets/Shaders/Mistwood/MistwoodCommon.hlsl"
#define MAX_STEPS 24
float4 _MistSteps[MAX_STEPS];   // where feet are, and were a moment ago; w = how hard it is pressed (below 0 while it springs past)
float _MistStepCount;
/// How far feet push this blade: outwards and down, most at the tip. tall = how high this point stands above its root.
float3 Trodden(float3 p, float tip, float tall)
{
    float3 lean = 0; float all = 0;
    for (int k = 0; k < (int)_MistStepCount; k++)
    {
        float3 off = p - _MistSteps[k].xyz; float d = length(off.xz), near = smoothstep(1.0, 0.15, d) * step(abs(off.y), 1.3), w = near * _MistSteps[k].w;
        lean += float3(off.x, 0, off.z) / max(d, 0.08) * w * 0.50; lean.y -= max(w, 0) * tall * 0.62; all += near;
    }
    return lean / max(1, all) * tip;
}

Varyings Vert(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 p = TransformObjectToWorld(v.positionOS.xyz), root = TransformObjectToWorld(float3(0, 0, 0)); half3 n = TransformObjectToWorldNormal(v.normalOS);
#if defined(_GRASS)
    half tip = v.colour.a; float away = distance(root, _WorldSpaceCameraPos);
    p = lerp(p, root, smoothstep(_MistFieldFade.x, max(_MistFieldFade.x + 1, _MistFieldFade.y), away));        // sinks away before it is dropped
    float3 push = Wind(p) * _Sway * tip * tip * 0.75;
    if (away < 45) push += Trodden(p, tip, max(0, p.y - root.y));
    p += push; n = half3(0, 1, 0);
    o.field = FieldShapesV(p.xz - _MistOrigin.xz); o.field.w = NoiseV(p.xz + _Time.y * float2(2.6, 1.7), 46.0).r;
#else
    p += Wind(root + v.positionOS.xyz * 0.6) * _Sway * v.colour.a * 0.55;
    if (distance(root, _WorldSpaceCameraPos) < 45) p += Trodden(p, v.colour.a, max(0, p.y - root.y)) * 0.6;       // flowers and bushes rustle too
#endif
    o.positionWS = p; o.positionCS = TransformWorldToHClip(p); o.uv = float4(v.uv, v.card);
    o.normalWS = half4(n, ComputeFogFactor(o.positionCS.z)); o.colour = v.colour;
    return o;
}

half4 Frag(Varyings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(i.positionCS);
#endif
    half3 n = normalize(i.normalWS.xyz), c; Light sun = GetMainLight(); half facing = dot(n, sun.direction), shade;
#if defined(_GRASS)
    half tip = i.colour.a; float2 on = i.positionWS.xz - _MistOrigin.xz; c = Afar(FieldColour(on, i.field), i.positionWS);
    half bog = Boggy(on, i.positionWS.y - tip * 0.5h); if (bog > 0.01h) c = lerp(c, BogColour(on), bog);
    c = lerp(c * half3(0.35h, 0.53h, 0.37h), c, smoothstep(0.0h, 0.55h, tip)); c = lerp(c, Hex(233, 231, 156), 0.34h * smoothstep(0.45h, 1.0h, tip));
    c *= 1.0h + 0.20h * smoothstep(0.45h, 0.8h, i.field.w) * tip;       // a gust shows as a pale wave
    float3 at = i.positionWS; shade = 1;
#else
    int k = (int)round(i.uv.z) * 3; half soft = Noise(i.positionWS.xz + i.positionWS.y, 7.0).g; half v = facing + soft * 0.7h;
    c = lerp(_MistLeaves[k].rgb, _MistLeaves[k + 1].rgb, smoothstep(0.10h, 0.42h, v)); c = lerp(c, _MistLeaves[k + 2].rgb, smoothstep(0.74h, 1.0h, v));
    c *= lerp(1.0h, half3(1.0h, 0.76h, 0.39h), 0.30h * i.colour.r); shade = lerp(0.72h, 1.0h, i.colour.a);
    float3 at = i.positionWS + n * 0.5 + sun.direction * 0.9;           // look for shade a step outside the crown, so leaves don't speckle each other
#endif
    InputData d = Spot(i, n); half3 sky = d.bakedGI;
    half seen = MainLightRealtimeShadow(TransformWorldToShadowCoord(at)); seen = lerp(seen, 1, GetMainLightShadowFade(i.positionWS));
#if defined(_SCREEN_SPACE_OCCLUSION)
    shade *= lerp(1.0h, SampleAmbientOcclusion(d.normalizedScreenSpaceUV), 0.6h);
#endif
    half round_ = smoothstep(-0.35h, 0.75h, facing);                    // soft edge between light and shade
    half behind = pow(saturate(dot(-d.viewDirectionWS, sun.direction)), 4.0h) * _Through;
    half3 light = sun.color * seen * (round_ * 0.85h + 0.12h) + sky * shade;
    half3 col = c * light + c * half3(1.0h, 0.92h, 0.42h) * sun.color * seen * behind * 0.9h;
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = d; uint count = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++) { Light l = GetAdditionalLight(li, d.positionWS, d.shadowMask); col += c * l.color * l.distanceAttenuation * saturate(dot(n, l.direction) * 0.5h + 0.5h); }
    #endif
    LIGHT_LOOP_BEGIN(count)
        Light l = GetAdditionalLight(lightIndex, d.positionWS, d.shadowMask); col += c * l.color * (l.distanceAttenuation * l.shadowAttenuation) * saturate(dot(n, l.direction) * 0.5h + 0.5h);
    LIGHT_LOOP_END
#endif
    return half4(MixFog(col, d.fogCoord), 1);
}
#endif
