// Lanternwake - Ocean Underside
// The sea surface as seen from below. The main ocean shader (a copy of Uber's) works out its transparency from the
// viewing angle and the depth behind it, which comes out fully see-through from underneath. This pass draws only
// the faces you see from below, moved by the SAME waves (LanternwakeWaves.hlsl), so the two always line up.
// UnderwaterView adds it to the ocean only while the camera is underwater.
Shader "Lanternwake/Ocean Underside"
{
    Properties
    {
        _Colour ("Surface seen from below", Color) = (0.42, 0.76, 0.78, 1)
        _Glint ("Extra brightness looking straight up", Range(0, 2)) = 0.7
        _Opacity ("Opacity", Range(0, 1)) = 0.9
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Underside"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front          // only the side you see from below
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LanternwakeWaves.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Colour;
                half _Glint;
                half _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fog        : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posOS, nrmOS, disp;
                LanternwakeWaves_float(TransformObjectToWorld(v.positionOS.xyz), posOS, nrmOS, disp);
                o.positionWS = TransformObjectToWorld(posOS);
                o.normalWS = TransformObjectToWorldNormal(nrmOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Looking straight up you see bright light coming through; at a low angle the surface mirrors the
                // dark water below, so it fades towards the murk (the underwater fog does the rest).
                float3 toCamera = normalize(_WorldSpaceCameraPos - i.positionWS);
                half up = saturate(dot(-normalize(i.normalWS), toCamera));
                half3 colour = _Colour.rgb * (1.0 + _Glint * up * up);
                colour = MixFog(colour, i.fog);
                return half4(colour, _Opacity * lerp(0.6, 1.0, up));
            }
            ENDHLSL
        }
    }
}
