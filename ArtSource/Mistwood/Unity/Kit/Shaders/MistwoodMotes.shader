// Lanternwake - MistwoodMotes
// Small things that float in Mistwood's air, all moved by the graphics card so they cost nothing to run: dust in the sunlight
// by day, fireflies after dusk, golden petals falling from the two old trees. MistwoodAir draws one cloud of little squares
// that travels with you; each square wraps round to the other side when you walk past it, so the air is never empty.
Shader "Lanternwake/MistwoodMotes"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+30" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Motes"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_vertex _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Box;        // xyz = size of the cloud (m), w = which kind: 0 dust, 1 firefly, 2 petal
                float4 _Middle;     // xyz = its middle, w = how many of them show (0-1)
            CBUFFER_END
            struct Attributes { float4 corner : POSITION; float4 dice : TEXCOORD0; };       // xy = corner, dice = four numbers of its own
            struct Varyings { float4 positionCS : SV_POSITION; half4 colour : TEXCOORD0; half3 uv : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0; float4 d = v.dice; float t = _Time.y; float kind = _Box.w; float3 drift; o.positionCS = float4(0, 0, -5, 1);
                if (frac(d.w * 7.31 + d.x) >= _Middle.w) return o;
                if (kind < 0.5) drift = float3(t * 0.16, t * -0.03, t * 0.10) + 0.25 * sin(t * (0.3 + d.xyz * 0.4) + d.yzx * 6.28);
                else if (kind < 1.5) drift = float3(sin(t * (0.21 + d.x * 0.3) + d.y * 6.28), 0.35 * sin(t * (0.5 + d.z * 0.5) + d.x * 6.28), cos(t * (0.17 + d.y * 0.3) + d.z * 6.28)) * 1.6;
                else drift = float3(t * 0.25 + 0.6 * sin(t * 0.9 + d.x * 6.28), t * -(0.45 + 0.3 * d.w), t * 0.17 + 0.6 * cos(t * 0.7 + d.y * 6.28));
                float3 low = _Middle.xyz - _Box.xyz * 0.5, at = low + frac((d.xyz * _Box.xyz + drift - low) / _Box.xyz) * _Box.xyz;
                float3 q = abs((at - _Middle.xyz) / _Box.xyz) * 2; half show = saturate((1 - max(q.x, q.z)) * 5) * saturate((1 - q.y) * 5);
                if (kind > 1.5) show = saturate((1 - length(q.xz)) * 4) * saturate((1 - q.y) * 8);
                float away = distance(at, _WorldSpaceCameraPos); show *= smoothstep(0.35, 1.1, away);
                float size; half3 c; half a = 0;
                if (kind < 0.5)
                {
                    // Dust only shows where the sun falls on it, best when you look towards the sun.
                    Light sun = GetMainLight(TransformWorldToShadowCoord(at)); half to = saturate(dot(normalize(at - _WorldSpaceCameraPos), sun.direction));
                    c = sun.color * half3(1, 0.93h, 0.74h) * sun.shadowAttenuation * (0.10h + 0.55h * to * to) * (0.5h + 0.5h * sin(t * (0.8 + d.x) + d.w * 6.28)); size = 0.006 + 0.007 * d.w;
                }
                else if (kind < 1.5)
                {
                    half on = smoothstep(0.15h, 0.75h, sin(t * (0.7 + d.x * 0.9) + d.w * 6.28)); c = lerp(half3(1.0h, 0.80h, 0.26h), half3(0.72h, 1.0h, 0.34h), d.y) * on * 3.4h; size = 0.055;
                }
                else { Light sun = GetMainLight(TransformWorldToShadowCoord(at)); c = lerp(half3(0.95h, 0.58h, 0.14h), half3(1.0h, 0.84h, 0.42h), d.x) * (sun.color * (0.25h + 0.6h * sun.shadowAttenuation) + SampleSH(half3(0, 1, 0)) * 0.7h); a = 1; size = 0.045 + 0.02 * d.w; }
                size = max(size, away * 0.0011);        // never thinner than a pixel, or they would flicker
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                if (kind > 1.5) { float s = t * (1.2 + d.x) + d.y * 6.28; right = normalize(float3(cos(s), 0.3 * sin(s * 1.3), sin(s))); up = normalize(cross(right, float3(0.4 * sin(s * 0.8), 0.5, cos(s * 0.8)))); }
                o.positionCS = TransformWorldToHClip(at + (right * v.corner.x + up * v.corner.y) * size); o.uv = half3(v.corner.xy, kind); o.colour = half4(c * show, a * show); return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half r = length(i.uv.xy);
                if (i.uv.z > 1.5h) { half2 q = i.uv.xy; half leaf = 1 - smoothstep(0.80h, 0.95h, length(half2(q.x * (1.45h + 0.4h * q.y), q.y))); return i.colour * leaf; }
                half soft = saturate(1 - r); return half4(i.colour.rgb * (soft * soft + (i.uv.z > 0.5h ? 1.6h * smoothstep(0.30h, 0.16h, r) : 0)), 0);
            }
            ENDHLSL
        }
    }
}
