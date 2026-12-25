// Lanternwake - MistwoodGlow
// Makes light look like it really comes out of a lamp. Four tricks games use, all in one cheap see-through layer:
//   halo    a soft round glow that always faces you, on every lamp, flame and candle
//   window  the same, behind the upstairs windows that are lit tonight (MistwoodWorld decides which, with the same number)
//   shaft   thin sheets of sunlight behind the shop windows, swung along the real sun, gone when the sun isn't on that wall
//   fire    flames that turn to face you and lick upwards, in fireplaces, stoves and ovens
// The model says which one (UV1.y: 0 lamp outside, 1 lamp inside, 2 window, 3 shaft, 4 fire) and how big (UV1.x, metres).
Shader "Lanternwake/MistwoodGlow"
{
    Properties
    {
        _Halo ("Lamp glow", Range(0, 2)) = 0.55
        _Window ("Window glow", Range(0, 2)) = 0.30
        _Shaft ("Sun shafts", Range(0, 1)) = 0.16
        _Fire ("Flames", Range(0, 3)) = 1.1
        _DayShare ("Outdoor lamps by day", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _MIST_SOFT      // fade where the glow meets a wall (needs the depth texture)
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Halo, _Window, _Shaft, _Fire, _DayShare;
            CBUFFER_END
            #include "Assets/Shaders/Mistwood/MistwoodNight.hlsl"

            struct Input { float4 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 card : TEXCOORD1; half4 colour : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Mid { float4 at : SV_POSITION; float4 uv : TEXCOORD0; half4 colour : TEXCOORD1; };      // uv: xy, z = kind, w = fog

            Mid Vert(Input v)
            {
                Mid o; UNITY_SETUP_INSTANCE_ID(v);
                float size = v.card.x, kind = round(v.card.y); float3 p; half power, seed = 1;
                if (kind < 2.5)
                {
                    float2 c = v.uv - 0.5;
                    p = TransformObjectToWorld(v.at.xyz - float3(c.x, c.y, 0) * 2 * size);
                    float3 toEye = _WorldSpaceCameraPos - p; float far = length(toEye);
                    p += (UNITY_MATRIX_V[0].xyz * c.x + UNITY_MATRIX_V[1].xyz * c.y) * 2 * size;
                    p += toEye / max(far, 0.01) * min(size * 0.5 + 0.08, far * 0.4);      // a little nearer, so the lamp itself doesn't cut the glow
                    power = kind < 0.5 ? _Halo * lerp(_DayShare, 1, _MistNight) : kind < 1.5 ? _Halo : _Window * (v.colour.a < 0.02 ? lerp(0.3, 1, _MistNight) : LitTonight(v.colour.a));
                    power *= saturate(far / max(size, 0.1) - 0.6);                 // fades when you put your face in it
                }
                else if (kind > 3.5)
                {
                    float2 c = v.uv - 0.5;
                    p = TransformObjectToWorld(v.at.xyz - float3(c.x, c.y, 0) * 2 * size);
                    float2 toEye = _WorldSpaceCameraPos.xz - p.xz; toEye /= max(length(toEye), 0.01);
                    o.uv = float4(v.uv, kind, 0); seed = frac(dot(p, float3(0.37, 0.11, 0.73))) * 17;
                    p += float3(-toEye.y, 0, toEye.x) * c.x * 2 * size + float3(0, c.y * 2 * size, 0);
                    power = _Fire;
                }
                else
                {
                    float3 inward = v.normal; float along = 1 - v.uv.y;            // 0 at the window, 1 where the light ends
                    p = TransformObjectToWorld(v.at.xyz - along * (inward * 2.2 - float3(0, 1.6, 0)));
                    float3 fall = -_MainLightPosition.xyz; half onto = saturate(dot(fall, TransformObjectToWorldDir(inward)) * 2.5);
                    p += fall * along * 3.4;
                    power = _Shaft * onto * saturate(-fall.y * 4) * saturate(dot(_MainLightColor.rgb, 0.4)) * (1 - _MistNight);
                }
                o.at = TransformWorldToHClip(p); o.uv = float4(v.uv, kind, ComputeFogFactor(o.at.z));
                o.colour = half4(SRGBToLinear(v.colour.rgb) * power, seed);
                if (power < 0.002) o.at = float4(2, 2, 2, 1);                       // nothing to draw: thrown off the screen
                return o;
            }
            float Dice(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Wisps(float2 p)
            {
                float2 c = floor(p), f = p - c; f = f * f * (3 - 2 * f);
                return lerp(lerp(Dice(c), Dice(c + float2(1, 0)), f.x), lerp(Dice(c + float2(0, 1)), Dice(c + 1), f.x), f.y);
            }
            half3 Flames(float2 uv, float seed)      // three layers like cut paper: orange, gold, pale heart
            {
                float t = _Time.y + seed * 3; float y = uv.y, x = (uv.x - 0.5) * 2;
                x += (Wisps(float2(uv.x * 2.2 + seed, y * 2.0 - t * 1.5)) - 0.5) * 1.1 * y;
                float tongues = Wisps(float2(uv.x * 5.0 + seed * 2, y * 1.6 - t * 1.9)) * 0.62 + Wisps(float2(uv.x * 10 - seed, y * 3.2 - t * 2.8)) * 0.25;
                float body = (1 - abs(x) * 1.35) * (1 - y * 0.55) + tongues * 0.75 - y * 1.05 - 0.12;
                body *= smoothstep(0, 0.06, y);
                half3 c = half3(1.0, 0.20, 0.03) * smoothstep(0.10, 0.20, body);
                c = lerp(c, half3(1.0, 0.48, 0.07), smoothstep(0.32, 0.42, body));
                return lerp(c, half3(1.0, 0.82, 0.38), smoothstep(0.60, 0.72, body));
            }
            half4 Frag(Mid i) : SV_Target
            {
                half a;
                if (i.uv.z > 3.5) return half4(Flames(i.uv.xy, i.colour.a) * i.colour.rgb, 0);
                if (i.uv.z < 2.5) { half d = saturate(1 - length(i.uv.xy * 2 - 1)); a = d * d * (0.35 + 0.65 * d * d); }
                else { half v = i.uv.y; a = v * v * smoothstep(0, 0.12, i.uv.x) * smoothstep(1, 0.88, i.uv.x) * smoothstep(1.0, 0.93, v); }
            #if defined(_MIST_SOFT)
                float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)), _ZBufferParams) - i.at.w; a *= saturate(behind * 2.5);
            #endif
                half3 c = i.colour.rgb * a;
                return half4(MixFogColor(c, half3(0, 0, 0), (half)i.uv.w), 0);      // not ComputeFogIntensity: with Unity's own fog off, as in our Game scene, that is 0 and no lamp ever glowed (25 Dec)
            }
            ENDHLSL
        }
    }
    FallBack Off
}
