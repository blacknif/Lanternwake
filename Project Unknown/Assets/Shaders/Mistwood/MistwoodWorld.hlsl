// Lanternwake - MistwoodWorld (code for MistwoodWorld.shader)
#ifndef LW_MISTWOOD_WORLD
#define LW_MISTWOOD_WORLD
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
    half _Bump, _Moss, _Glow, _Indoor, _Toon, _Ink, _Cut;
CBUFFER_END
#include "Assets/Shaders/Mistwood/MistwoodCommon.hlsl"
#include "Assets/Shaders/Mistwood/MistwoodNight.hlsl"
#define METAL_SLICE 13

Varyings Vert(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uv = float4(v.uv, v.card);
    o.normalWS = half4(TransformObjectToWorldNormal(v.normalOS), ComputeFogFactor(o.positionCS.z));
    o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
    o.colour = v.colour;
    o.field.x = v.positionOS.y;
    return o;
}

// Fretwork, nets, lace and climbing plants are flat pictures: the mask's blue says where there is something and where there is
// a hole. Far away the small copies of the picture get thin, so they are filled out a little or the lace would vanish.
#if defined(_CUT)
void Holes(Varyings i)
{
    float far = max(0, ComputeTextureLOD(i.uv.xy * 1024.0));
    clip(SAMPLE_TEXTURE2D_ARRAY(_Masks, sampler_Masks, i.uv.xy, round(i.uv.z)).b * (1.0 + far * 0.25) - 0.5);
}
#define MIST_HOLES(i) Holes(i)
#endif

half4 Frag(Varyings i, FRONT_FACE_TYPE side : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    i.normalWS.xyz *= IS_FRONT_VFACE(side, 1.0h, -1.0h);      // the back of a surface is lit as a back
#if defined(_CUT)
    Holes(i);
#endif
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(i.positionCS);
#endif
    float slice = round(i.uv.z); half code = i.uv.w; float3 p = i.positionWS;
    half3 tint = SRGBToLinear(i.colour.rgb);
    if (code > 1.5) return half4(MixFog(SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, i.uv.xy, slice).rgb * tint * (code - 2.0h) * _Glow, InitializeInputDataFog(float4(p, 1), i.normalWS.w)), 1);

    half4 mask = SAMPLE_TEXTURE2D_ARRAY(_Masks, sampler_Masks, i.uv.xy, slice);
    // The mask's red says "metal" on metal, and "keep your own colour" on everything else (bare wood under chipped paint).
    half metal = slice == METAL_SLICE ? mask.r : 0, own = slice == METAL_SLICE ? 0 : mask.r;
    half3 picture = SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, i.uv.xy, slice).rgb;
    if (code < -0.5h)      // window glass: dark and shiny by day, somebody's lit room after dusk
    {
        half on = LitTonight(i.colour.a); half3 g = normalize(i.normalWS.xyz);
        half4 pane = LightIt(i, g, tint * 0.8h + picture * 0.05h, 0, lerp(0.93h, 0.6h, on), 1, 0);
        pane.rgb += MixFogColor(picture * lerp(1.0h, picture, 0.35h) * on * _Glow * 0.62h, 0, InitializeInputDataFog(float4(p, 1), i.normalWS.w)); return pane;
    }
    half3 c = picture * lerp(tint, 1.0h, own);
    half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D_ARRAY(_Normals, sampler_Normals, i.uv.xy, slice), _Bump);
    half3 n0 = normalize(i.normalWS.xyz), t = i.tangentWS.xyz, b = i.tangentWS.w * cross(n0, t);
    half3 n = normalize(bump.x * t + bump.y * b + bump.z * n0);
    half smooth = mask.a, indoor = max(_Indoor, step(0.25h, i.colour.a) * step(i.colour.a, 0.75h));

    // Soft patches so the repeat never shows; walls get rain streaks and a damp foot.
    half4 big = Noise(p.xz + p.y * 0.7, 34.0);
    c *= lerp(1.0h, half3(0.69h, 0.72h, 0.82h), 0.55h * smoothstep(0.38h, 0.66h, big.g) * (1 - indoor));
    if (i.colour.a > 0.75h)
    {
        half run = Noise(float2(dot(p.xz, half2(0.8h, 0.6h)) * 3.0, p.y * 0.22), 10.0).b;
        c *= lerp(1.0h, half3(0.48h, 0.44h, 0.46h), 0.34h * smoothstep(0.52h, 0.74h, run));
        c *= lerp(half3(0.38h, 0.35h, 0.45h), 1.0h, lerp(1.0h, smoothstep(1.2h, 3.3h, i.field.x + big.b * 1.8h), 0.55h));
    }
    // Moss: top faces first, and the low spots of the surface.
    half moss = saturate(code) * _Moss * (1 - indoor);
    if (moss > 0.02h)
    {
        half grow = Noise(p.xz + p.y, 16.0).b + (0.5h - mask.b) * 0.3h;
        half m = smoothstep(0.62h - 0.16h * moss, 0.68h - 0.12h * moss, grow) * (0.15h + 0.85h * smoothstep(0.25h, 0.8h, n0.y)) * saturate(moss * 1.3h);
        if (m > 0.01h)
        {
            // Laid on from above, and from the side on walls. Its cushions are thick, so they cover the wood grain or stone below.
            half up = smoothstep(0.35h, 0.70h, abs(n0.y)); float2 wall = abs(n0.x) > abs(n0.z) ? p.zy : p.xy;
            half3 cushion = lerp(SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, wall / 1.1, MOSS_SLICE).rgb, SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, p.xz / 1.1, MOSS_SLICE).rgb, up);
            half3 soft = UnpackNormalScale(SAMPLE_TEXTURE2D_ARRAY(_Normals, sampler_Normals, p.xz / 1.1, MOSS_SLICE), _Bump) * up;
            c = lerp(c, cushion * lerp(half3(0.70h, 0.80h, 0.84h), half3(0.98h, 0.96h, 0.88h), Noise(p.xz + p.y, 3.0).a), m); smooth *= 1 - m; n = normalize(lerp(n, n0 + half3(soft.x, 0, soft.y), m));
        }
    }
    half shade = lerp(1.0h, mask.g, 0.8h) * lerp(1.0h, 0.55h, indoor);
    return LightIt(i, n, c, metal, smooth, shade, 0);
}
#endif
