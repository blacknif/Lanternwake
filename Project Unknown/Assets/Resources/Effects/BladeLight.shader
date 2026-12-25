// Lanternwake - BladeLight
// The light on a blade: the streak that follows its edge through a swing, and the star that glints along it. Painted by
// maths, no pictures. BladeTrail.cs builds the shape: uv.x = how old that part of the streak is (0 new, 1 gone),
// uv.y = from the hilt side (0) to the tip (1); uv.z = 0 for the streak, 1 for a glint (then xy is its square).
Shader "Lanternwake/BladeLight"
{
    SubShader
    {
        // After the sea (3002) and Mistwood's water (3003), like the other effects.
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+42" "IgnoreProjector" = "True" }
        Pass
        {
            Name "BladeLight"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float4 colour : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 colour : TEXCOORD0; float3 uv : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.colour = v.colour;
                o.uv = v.uv.xyz;
                return o;
            }

            float Dice(float n) { return frac(sin(n * 12.9898 + 4.1) * 43758.5453); }

            float4 Frag(Varyings i) : SV_Target
            {
                if (i.uv.z > 0.5)      // a four-pointed star
                {
                    float2 p = abs(i.uv.xy * 2 - 1);
                    float rays = pow(saturate(1 - p.x), 2) * exp(-p.y * 24) + pow(saturate(1 - p.y), 2) * exp(-p.x * 24);
                    float core = exp(-dot(p, p) * 26);
                    float s = saturate(rays + core) * i.colour.a;
                    return float4(i.colour.rgb * s * 1.8, s * 0.4);
                }
                // Brush strokes along the swing: each one runs out at its own time, so the streak's end is ragged like paint.
                float lane = i.uv.y * 11, n = floor(lane);
                float stroke = lerp(Dice(n), Dice(n + 1), smoothstep(0.25, 0.75, frac(lane)));
                float left = 1 - i.uv.x;
                float paint = saturate((left - stroke * 0.6) * 3.5) * smoothstep(0, 0.12, left);
                float across = smoothstep(0, 0.4, i.uv.y) * smoothstep(1.0, 0.94, i.uv.y);
                float a = paint * across * lerp(0.3, 0.95, i.uv.y) * i.colour.a;
                float3 c = i.colour.rgb * lerp(float3(0.72, 0.86, 1.0), float3(1.12, 1.08, 1.0), saturate(paint * i.uv.y * 1.2));
                return float4(c * a, a);
            }
            ENDHLSL
        }
    }
}
