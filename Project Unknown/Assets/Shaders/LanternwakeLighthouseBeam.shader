// Lanternwake - Lighthouse Beam
// The relit lighthouse's turning beams: soft light, not solid cones. Adds light (additive, both sides, no depth
// write) and fades it four ways: along the beam (bright at the lamp, gone at the tip; uv.y from build_lighthouse.py),
// toward the cone's outline (where you see through less "air", so the middle reads brighter, like a real beam in mist),
// near the camera (no blinding flash when it sweeps over you) and where it meets the ground or a cliff (no hard cut
// line; needs the URP depth texture, and without it this part just does nothing). Lighthouse.cs sets _Fade 0 → 1 as
// the lamp blazes up.
Shader "Lanternwake/Lighthouse Beam"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.78, 0.45, 1)
        _Intensity ("Intensity", Range(0, 4)) = 0.5
        _Fade ("Fade (set by Lighthouse)", Range(0, 1)) = 1
        _SoftEdge ("Soft edge (higher = thinner core)", Range(0.5, 6)) = 2
        _Falloff ("Falloff along the beam", Range(0.5, 4)) = 1.6
        _NearFade ("Fade near the camera (m)", Float) = 8
        _DepthFade ("Fade into the ground (m)", Float) = 3
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity, _Fade, _SoftEdge, _Falloff;
                float _NearFade, _DepthFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 toEye = _WorldSpaceCameraPos - i.positionWS;
                float3 view = normalize(toEye);
                // Seen face-on (the cone's middle) = bright; seen edge-on (its outline) = gone. Both sides count.
                float edge = pow(abs(dot(normalize(i.normalWS), view)), _SoftEdge);
                float along = smoothstep(0.0, 0.03, i.uv.y) * pow(saturate(1.0 - i.uv.y), _Falloff);
                float nearCam = saturate(length(toEye) / _NearFade);
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float myDepth = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float soft = saturate((sceneDepth - myDepth) / _DepthFade);
                half a = _Intensity * _Fade * edge * along * nearCam * soft;
                return half4(_Color.rgb * a, a);
            }
            ENDHLSL
        }
    }
}
