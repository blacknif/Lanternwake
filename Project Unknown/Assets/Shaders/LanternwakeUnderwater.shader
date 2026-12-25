// Lanternwake - Underwater (full screen)
// Runs after the scene is drawn (URP "Full Screen Pass Renderer Feature" on PC_Renderer). For every pixel it asks:
// does the view start under the waves here? If so, tint it and fade it into the murk by how far you look through
// the water. Because it's per pixel, a camera right at the waterline gets a clean split view (no "Roblox water"),
// and the sky disappears into the murk underwater by itself. UnderwaterView sets the _LW_Underwater* globals.
Shader "Lanternwake/Underwater Fullscreen"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        Pass
        {
            Name "Underwater"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "LanternwakeWaves.hlsl"

            float  _LW_UnderwaterActive;   // 0 = camera well above the sea: skip all the work
            float4 _LW_InlandWater;        // x = height of the river or lake the camera is in, y = 1 when it is in one
            float4 _LW_UnderwaterTint;     // multiplies everything you see underwater
            float4 _LW_UnderwaterMurk;     // what far-away water fades into
            float  _LW_UnderwaterDensity;  // 0.07 = you see about 25-30 m

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 colour = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_LW_UnderwaterActive < 0.5) return colour;

                // Where this pixel's view starts (on the camera's near plane) and what it hits.
                #if UNITY_REVERSED_Z
                    float nearDepth = 1.0;
                #else
                    float nearDepth = 0.0;
                #endif
                float3 startWS = ComputeWorldSpacePosition(uv, nearDepth, UNITY_MATRIX_I_VP);
                float3 hitWS = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP);

                float underBy = (_LW_InlandWater.y > 0.5 ? _LW_InlandWater.x : LanternwakeWaveHeight(startWS.xz)) - startWS.y;   // > 0: this pixel starts underwater
                if (underBy <= 0.0) return colour;

                // Murk by distance through the water (the sky is "infinitely" far, so it becomes pure murk).
                float d = _LW_UnderwaterDensity * distance(hitWS, _WorldSpaceCameraPos);
                float murk = 1.0 - exp(-d * d);
                half3 c = lerp(colour.rgb * _LW_UnderwaterTint.rgb, _LW_UnderwaterMurk.rgb, saturate(murk));

                // A soft darker line right at the waterline, like a real camera half in the water.
                c *= lerp(0.55, 1.0, saturate(underBy / 0.025));
                return half4(c, colour.a);
            }
            ENDHLSL
        }
    }
}
