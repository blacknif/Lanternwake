// Lanternwake - MistwoodStill
// Water that doesn't run: the Mire's dark pools (brown like strong tea, from the peat), the mirror pool in Keeper's Ring, and the
// small water people keep: wells, the cattle's trough, the fountain. You look through the surface at the real bed, tinted by how much
// water is in between, sunlight dances on that bed, and the surface mirrors what stands around it (the picture StillWaters draws; the
// sky when there is none).
// The ripples are worked out with maths, not read from a picture: a picture has only 256 heights, and in a calm mirror its steps
// showed as black dashes (25 Dec).
// The model says what it is: UV1.x = metres of water below, UV1.y = how murky (1 clear, 6 a deep well), above 10 = the same with rings
// running out from the middle. Its blue paint says clear (1) or peaty (0).
Shader "Lanternwake/MistwoodStill"
{
    Properties
    {
        _Ripple ("Ripples", Range(0, 1)) = 0.35
        _Mirror ("Mirror strength", Range(0, 1.5)) = 1
        _Floor ("Mirror when you look straight down", Range(0, 0.6)) = 0.16
        _Dance ("Sunlight on the bed", Range(0, 1)) = 0.5
        _Hide ("How much the water hides its bed (wells, troughs)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Ripple, _Mirror, _Floor, _Dance, _Hide;
            CBUFFER_END
            TEXTURE2D(_PlanarReflectionTexture);
            float _PlannerReflectionBlend;      // 0 = use the mirror picture, 1 = only the sky (the name comes from the sea's shader)
            float _MistMirrorHeight;            // the height the mirror picture was made for
            float4 _MistOrigin;                 // where the island stands: 5.8 km out, too far for fine sums

            struct Attributes { float4 positionOS : POSITION; float2 water : TEXCOORD1; half4 colour : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half4 data : TEXCOORD1; float2 middle : TEXCOORD2; };      // data: metres of water, clear, fog, murk; middle = from the model's own middle

            Varyings Vert(Attributes v)
            {
                Varyings o; o.positionWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.middle = v.positionOS.xz;
                o.data = half4(v.water.x, v.colour.b, ComputeFogFactor(o.positionCS.z), max(v.water.y, 1)); return o;
            }

            // Soft hills of noise. Gives how steep they are (xy) and how high (z), both exact.
            float Dice(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float3 Hills(float2 p)
            {
                float2 c = floor(p), f = p - c, u = f * f * f * (f * (f * 6 - 15) + 10), du = 30 * f * f * (f * (f - 2) + 1);
                float a = Dice(c), b = Dice(c + float2(1, 0)), d = Dice(c + float2(0, 1)), e = Dice(c + 1), k = a - b - d + e;
                return float3(du * (float2(b - a, d - a) + k * u.yx), a + (b - a) * u.x + (d - a) * u.y + k * u.x * u.y);
            }
            // Which way the surface leans: slow swells and finer wrinkles sliding over each other, stronger where a breath of wind touches down.
            half2 Lean(float2 at, float away, float small)
            {
                float t = _Time.y; float2x2 turn = float2x2(0.80, 0.60, -0.60, 0.80);
                half breath = smoothstep(0.35, 0.75, Hills(at / 11 + t * 0.03).z); float scale = lerp(1, 2.6, small);
                float2 s = Hills(at * 0.45 * scale + t * float2(0.10, 0.07)).xy;
                s += mul(Hills(mul(turn, at) * 1.15 * scale - t * float2(0.16, 0.05)).xy, turn) * 0.60;
                s += Hills(at * 3.1 * scale + t * float2(-0.22, 0.31)).xy * (0.32 * breath) * saturate(1.3 - away / 22);
                return s * (0.028 * _Ripple * (0.55 + 0.9 * breath));
            }
            // The net of light the sun throws through moving water.
            float Net(float2 at) { float t = _Time.y * 0.35; float a = abs(Hills(at * 3.3 + t).z - Hills(at * 3.9 - t * 1.3 + 7).z), b = abs(Hills(at * 5.1 - t * 0.8 + 3).z - Hills(at * 4.4 + t + 11).z); return pow(saturate(1 - a * 2.6), 7) + pow(saturate(1 - b * 2.6), 9) * 0.6; }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS, v = normalize(_WorldSpaceCameraPos - p); float away = distance(p, _WorldSpaceCameraPos); bool above = v.y > 0; half clear = saturate(i.data.y);
                half rings = step(10.0h, i.data.w), murk = i.data.w - 10 * rings; murk *= lerp(1, 0.55h * murk, step(1.01h, murk)); float2 at = p.xz - _MistOrigin.xz;
                half2 lean = Lean(at, away, step(1.01h, i.data.w) );
                if (rings > 0.5h) { float r = max(length(i.middle), 0.05), w = r * 17 - _Time.y * 5.5; lean += i.middle / r * (cos(w) * 0.022 * _Ripple * saturate(1.25 - r * 0.42) * saturate(r * 4 - 1)); }
                half3 n = normalize(half3(-lean.x, 1, -lean.y)); float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                // The same lean as you see it on the screen: to the side, and towards or away from you.
                float2 side = normalize(UNITY_MATRIX_V[0].xz), ahead = float2(-side.y, side.x); float2 slip = float2(dot(n.xz, side), dot(n.xz, ahead)) / (1 + away * 0.05);

                // What you see through the surface, bent a little. If the bend picks something that stands in front of the water, take the straight view.
                float2 bent = uv + slip * 0.9 * saturate(i.data.x); float3 bed = ComputeWorldSpacePosition(bent, SampleSceneDepth(bent), UNITY_MATRIX_I_VP);
                if (above && bed.y > p.y) { bent = uv; bed = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP); }
                half3 through = SampleSceneColor(bent); float water = above ? min(distance(p, bed), 12) : 0;
                float down = above ? max(p.y - bed.y, 0) : 1;
                half3 keep = exp(-water * murk * lerp(half3(0.55h, 1.15h, 2.30h), half3(0.42h, 0.13h, 0.10h), clear));
                Light sun = GetMainLight(TransformWorldToShadowCoord(p)); half lit = sun.shadowAttenuation * saturate(sun.direction.y * 2);
                half3 day = sun.color * (0.35h + 0.65h * sun.shadowAttenuation) * saturate(sun.direction.y + 0.2h) + SampleSH(half3(0, 1, 0));
                half3 deep = lerp(half3(0.050h, 0.026h, 0.010h), half3(0.030h, 0.150h, 0.165h) / (0.6h + 0.4h * murk), clear) * day;
                if (above && _Dance * clear * lit > 0.01h && away < 30) through *= 1 + _Dance * lit * saturate(sun.color.g) * Net(bed.xz - _MistOrigin.xz) * saturate(down * 6) * saturate(1.5 - away / 20) * exp(-down * 1.2);
                keep *= 1 - _Hide;      // you stand right over a well: without this you only see its stones, never the water
                half3 c = through * keep + deep * (1 - keep);
                if (!above) return half4(lerp(through, deep, 0.35h), 1);      // from below: only a veil

                // The mirror. It gets softer the further the thing stands behind its picture, as real water does.
                half3 back = reflect(-v, n); half3 sky = GlossyEnvironmentReflection(half3(back.x, abs(back.y), back.z), p, 0.05h, 1.0h, uv);
                half use = (1 - saturate(_PlannerReflectionBlend)) * step(abs(p.y - _MistMirrorHeight), 0.35);
                if (use > 0.001h)
                {
                    float2 m = uv + slip * float2(1.6, 2.6), soft = float2(0, 0.0022);
                    half3 seen = SAMPLE_TEXTURE2D_LOD(_PlanarReflectionTexture, sampler_LinearClamp, m, 0).rgb * 0.5h;
                    seen += SAMPLE_TEXTURE2D_LOD(_PlanarReflectionTexture, sampler_LinearClamp, m + soft, 0).rgb * 0.25h + SAMPLE_TEXTURE2D_LOD(_PlanarReflectionTexture, sampler_LinearClamp, m - soft, 0).rgb * 0.25h;
                    sky = lerp(sky, seen, use);
                }
                half facing = saturate(dot(n, v)), edge = _Floor + (1 - _Floor) * pow(1 - facing, 2.6h);      // straight down you see in, along the surface you see the mirror
                c = lerp(c, sky * lerp(half3(0.86h, 0.80h, 0.72h), 1, clear), saturate(edge * _Mirror));
                half glint = pow(saturate(dot(normalize(v + sun.direction), n)), 900.0h) * sun.shadowAttenuation; c += sun.color * glint * 2.2h;
                c = MixFog(c, InitializeInputDataFog(float4(p, 1), i.data.z));
                return half4(c, saturate(min(down, i.data.x + 0.12h) / 0.07h));       // no hard line where it meets the moss
            }
            ENDHLSL
        }
    }
}
