// Lanternwake - MistwoodShafts
// Sunlight you can see in the air between the trees. For each spot on screen it walks from your eye into the scene in a few
// steps, asks the sun's shadow map at each one whether the sun reaches it, and adds that much light. Drawn by MistwoodAir over
// the whole screen, together with the other see-through things (that is when the shadow map is ready to be read).
Shader "Lanternwake/MistwoodShafts"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+90" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Shafts"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Strength; float _Reach;
            CBUFFER_END
            struct Attributes { float4 corner : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = float4(v.corner.xy, UNITY_NEAR_CLIP_VALUE, 1); o.uv = v.corner.xy * 0.5 + 0.5; if (_ProjectionParams.x < 0) o.uv.y = 1 - o.uv.y; return o; }
            #define STEPS 8
            half4 Frag(Varyings i) : SV_Target
            {
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                float3 eye = _WorldSpaceCameraPos, hit = ComputeWorldSpacePosition(i.uv, SampleSceneDepth(i.uv), UNITY_MATRIX_I_VP); float len = distance(eye, hit); float3 dir = (hit - eye) / max(len, 0.001);
                float3 sun = _MainLightPosition.xyz; half to = saturate(dot(dir, sun) * 0.5h + 0.5h), glow = 0.10h + pow(to, 5.0h) * 0.9h;      // brightest towards the sun
                float end = min(len, _Reach), stride = end / STEPS, first = InterleavedGradientNoise(i.positionCS.xy, 0); half lit = 0;
                [loop] for (int k = 0; k < STEPS; k++) lit += MainLightRealtimeShadow(TransformWorldToShadowCoord(eye + dir * ((k + first) * stride)));
                return half4(_MainLightColor.rgb * half3(1, 0.93h, 0.78h) * (lit / STEPS * (end / _Reach) * glow * _Strength), 0);
            #else
                return 0;
            #endif
            }
            ENDHLSL
        }
    }
}
