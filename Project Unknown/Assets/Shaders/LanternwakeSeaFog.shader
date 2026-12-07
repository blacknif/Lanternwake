// Lanternwake - Sea Fog (full screen)
// Our own fog on top of COZY's (COZY's own fog is already at its maximum and still let the Fog look thin). Runs after
// the scene is drawn (URP "Full Screen Pass Renderer Feature" on PC_Renderer, ABOVE the Underwater one). Per pixel:
// how much fog lies between your eye and what you see, thickest at the water and thinning with height (exponential
// height fog), in COZY's own fog colours (CZY_FogColor4 near, CZY_FogColor5 far: they already follow the time of day
// and the areas). The sky counts as far away, so the fog climbs up from the horizon and hides the cloud dome's edges
// and the aurora out in the Fog. FogLayer sets the _LW_Fog* globals; at _LW_FogAmount 0 (harbour) it does nothing.
// World stickers (name tags, price tags) write no depth, so this pass would fog them as if they were the sky behind
// them: they mark stencil bit 64 (WorldSticker.FogStencilBit) and are skipped here. Needs "Bind Depth-Stencil" ticked
// on this pass's Full Screen Pass Renderer Feature (PC_Renderer); without it the stencil test just passes everywhere.
Shader "Lanternwake/Sea Fog Fullscreen"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        Pass
        {
            Name "SeaFog"
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }   // skip world stickers (see the top)

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "LanternwakeWaves.hlsl"

            float  _LW_FogAmount;         // 0 = no extra fog here (skip), 1 = the full open-sea Fog
            float  _LW_FogDensity;        // fog per metre at the water (0.05 ≈ mostly hidden by ~60 m)
            float  _LW_FogHeightFalloff;  // how fast it thins going up (per metre): bigger = a lower fog bank
            float  _LW_FogSeaLevel;       // the water's resting height
            float  _LW_FogNearClear;      // metres around you kept clear (so your own boat stays crisp)
            float4 CZY_FogColor4;         // COZY's colours (set every frame by COZY)
            float4 CZY_FogColor5;

            // Fog between two points: the integral of density * exp(-falloff * height) along the line.
            float OpticalDepth(float3 a, float3 b)
            {
                float d = distance(a, b);
                float ha = a.y - _LW_FogSeaLevel, hb = b.y - _LW_FogSeaLevel;
                float k = _LW_FogHeightFalloff;
                float dh = hb - ha;
                float ea = exp(-k * max(ha, 0.0));
                float avg = abs(dh) > 0.01 ? (ea - exp(-k * max(hb, 0.0))) / (k * dh) : ea;
                return _LW_FogDensity * max(d - _LW_FogNearClear, 0.0) * max(avg, 0.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 colour = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_LW_FogAmount <= 0.001) return colour;

                float3 eye = _WorldSpaceCameraPos;
                if (LanternwakeWaveHeight(eye.xz) > eye.y) return colour;   // underwater: the Underwater pass takes over

                float3 hit = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP);
                // The see-through sea doesn't write depth, so a pixel of water "hits" the seabed far below. Stop the
                // line at the water surface instead, or the sea right next to the boat would fog up.
                if (hit.y < _LW_FogSeaLevel && eye.y > _LW_FogSeaLevel)
                {
                    float t = (eye.y - _LW_FogSeaLevel) / max(eye.y - hit.y, 0.001);
                    hit = lerp(eye, hit, saturate(t));
                }

                float fog = 1.0 - exp(-OpticalDepth(eye, hit) * _LW_FogAmount);
                float far = saturate(distance(eye, hit) / 150.0);
                half3 fogColour = lerp(CZY_FogColor4.rgb, CZY_FogColor5.rgb, far);
                return half4(lerp(colour.rgb, fogColour, saturate(fog)), colour.a);
            }
            ENDHLSL
        }
    }
}
