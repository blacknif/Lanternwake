// Lanternwake - Sea Fog (full screen)
// Our own fog on top of COZY's (COZY's own fog is already at its maximum and still let the Fog look thin). Runs after
// the scene is drawn (URP "Full Screen Pass Renderer Feature" on PC_Renderer, ABOVE the Underwater one). Per pixel:
// how much fog lies between your eye and what you see, thickest at the water and thinning with height (exponential
// height fog), in COZY's own fog colours (CZY_FogColor4 near, CZY_FogColor5 far: they already follow the time of day
// and the areas). The sky counts as far away, so the fog climbs up from the horizon and hides the cloud dome's edges
// and the aurora out in the Fog. FogLayer sets the _LW_Fog* globals; at _LW_FogAmount 0 (harbour) it does nothing.
// Indoors (_LW_FogIndoors) the fog starts where the line of sight leaves the room's walls. Lamps light up the fog round
// them: the light a lamp throws into the air along a line of sight has an exact answer, so there is nothing to march through.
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
            float  _LW_FogBase;           // the height the fog lies on: the sea, or the ground you stand on inland (FogLayer)
            float  _LW_FogLow;            // knee-high mist on top of that, thickest in the Mire (FogLayer)
            float  _LW_FogNearClear;      // metres around you kept clear (so your own boat stays crisp)
            float  _LW_FogIndoors;        // 1 = your eyes are inside a room
            float4x4 _LW_FogWalls;        // world -> that room: -1 to 1 is between its walls
            float  _LW_FogOutside;        // COZY's own fog, which is switched off indoors: added back behind the walls
            #define FOG_LAMPS 24
            float  _LW_FogLampCount, _LW_FogLampGlow;
            float4 _LW_FogLampPlace[FOG_LAMPS];     // xyz, w = how big its ball of light is (m)
            float4 _LW_FogLampColour[FOG_LAMPS];
            float4 CZY_FogColor4;         // COZY's colours (set every frame by COZY)
            float4 CZY_FogColor5;

            // Fog between two points: the integral of density * exp(-falloff * height) along the line.
            float OpticalDepth(float3 a, float3 b, float clear)      // clear = metres from a without any
            {
                float d = distance(a, b);
                float ha = a.y - _LW_FogBase, hb = b.y - _LW_FogBase;
                float2 k = float2(_LW_FogHeightFalloff, 0.9);      // the fog itself, and the low mist, which is gone above your head
                // Below the base it is full fog all the way down (looking from a hill into a valley), above it thins out.
                float2 ga = ha < 0.0 ? ha.xx : (1.0 - exp(-k * ha)) / k, gb = hb < 0.0 ? hb.xx : (1.0 - exp(-k * hb)) / k;
                float dh = hb - ha;
                float2 avg = abs(dh) > 0.01 ? (gb - ga) / dh : exp(-k * max(ha, 0.0));
                avg = max(avg, 0.0);
                return _LW_FogDensity * max(d - clear, 0.0) * (avg.x + avg.y * _LW_FogLow);
            }

            // How far a line of sight runs before it leaves the room you are in.
            float RoomEnd(float3 eye, float3 dir)
            {
                float3 p = mul(_LW_FogWalls, float4(eye, 1)).xyz, d = mul((float3x3)_LW_FogWalls, dir);
                d = abs(d) < 1e-5 ? 1e-5 : d;
                float3 t = (sign(d) - p) / d;
                return max(min(t.x, min(t.y, t.z)), 0.0);
            }

            // The light the lamps throw into the air between start and end along this line of sight.
            float3 LampsInFog(float3 eye, float3 dir, float start, float end)
            {
                float3 sum = 0;
                int n = min((int)_LW_FogLampCount, FOG_LAMPS);
                for (int i = 0; i < n; i++)
                {
                    float3 v = eye - _LW_FogLampPlace[i].xyz; float reach = _LW_FogLampPlace[i].w;
                    float along = dot(dir, v), h2 = max(dot(v, v) - along * along, 0.0);      // h = how close the line passes by the lamp
                    if (h2 >= reach * reach) continue;
                    float edge = 1.0 - h2 / (reach * reach), h = sqrt(h2 + 0.09);                 // 0.09: a lamp is 30 cm wide, not a point
                    float air = (atan((end + along) / h) - atan((start + along) / h)) / h;
                    sum += _LW_FogLampColour[i].rgb * (max(air, 0.0) * edge * edge);
                }
                return sum;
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

                float len = max(distance(eye, hit), 0.001); float3 dir = (hit - eye) / len;
                float room = _LW_FogIndoors > 0.001 ? RoomEnd(eye, dir) : 0.0;
                float clear = lerp(_LW_FogNearClear, max(room, min(_LW_FogNearClear, 2.0)), _LW_FogIndoors);
                float seen = exp(-OpticalDepth(eye, hit, clear) * _LW_FogAmount);
                seen *= 1.0 - _LW_FogOutside * (1.0 - exp(-max(len - room, 0.0) / 180.0));
                float fog = 1.0 - seen;
                float far = saturate(len / 150.0);
                half3 fogColour = lerp(CZY_FogColor4.rgb, CZY_FogColor5.rgb, far);
                half3 result = lerp(colour.rgb, fogColour, saturate(fog));
                if (_LW_FogLampCount > 0.5) result += LampsInFog(eye, dir, room * _LW_FogIndoors, len) * (0.06 * _LW_FogLampGlow);
                return half4(result, colour.a);
            }
            ENDHLSL
        }
    }
}
