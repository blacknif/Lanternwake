// Lanternwake - Sea Chart
// The crew's map as a hand-drawn sea chart, painted into the map table's picture (MapTable draws one full-screen
// triangle into a texture; the paper on the table shows it with ordinary lighting). Everything is drawn here, from two
// small pictures CrewMap makes: _LandTex (heights around sea level) and _ExploredTex (where the boat has been).
// Old paper with soft stains and darker edges, a double frame and a faint grid; explored sea as a teal wash, deeper
// further out, with depth lines along the coasts; land in sand with an ink coastline and brown hill lines; unexplored
// water under a cool grey wash with light hatching and a ragged edge; a compass rose (its N is a label on the table);
// docks (amber squares), crewmates (dots in their colour) and the boat (an amber arrow pointing where it's heading).
Shader "Lanternwake/Sea Chart"
{
    Properties
    {
        _Paper ("Paper", Color) = (0.96, 0.92, 0.83, 1)
        _PaperStain ("Paper stains", Color) = (0.86, 0.77, 0.62, 1)
        _Ink ("Ink", Color) = (0.06, 0.106, 0.149, 1)
        _SeaShallow ("Sea wash, shallow", Color) = (0.70, 0.90, 0.88, 1)
        _SeaDeep ("Sea wash, deep", Color) = (0.46, 0.70, 0.78, 1)
        _Land ("Land wash", Color) = (1.0, 0.93, 0.76, 1)
        _LandHigh ("Land wash, hills", Color) = (0.84, 0.88, 0.68, 1)
        _HillInk ("Hill lines", Color) = (0.45, 0.32, 0.20, 1)
        _Fog ("Unexplored wash", Color) = (0.74, 0.78, 0.82, 1)
        _Boat ("Boat", Color) = (0.96, 0.65, 0.14, 1)
        _GridMetres ("Grid every (m)", Float) = 250
        _HillMetres ("Hill line every (m)", Float) = 5
        _DepthMetres ("Depth line every (m)", Float) = 2
        _BoatSize ("Boat arrow length (share of the map)", Float) = 0.022
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Chart"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_MARKS 16
            #define LAND_MIN -24.0     // CrewMap.LandMin
            #define LAND_RANGE 56.0    // CrewMap.LandRange

            CBUFFER_START(UnityPerMaterial)
                half4 _Paper, _PaperStain, _Ink, _SeaShallow, _SeaDeep, _Land, _LandHigh, _HillInk, _Fog, _Boat;
                float _GridMetres, _HillMetres, _DepthMetres, _BoatSize;
            CBUFFER_END

            TEXTURE2D(_LandTex);      SAMPLER(sampler_LandTex);
            TEXTURE2D(_ExploredTex);  SAMPLER(sampler_ExploredTex);
            float4 _MapRect;                   // south-west corner x, z (m), size (m), 1 / size
            float4 _BoatMark;                  // map position (0..1), heading (x = east, y = north)
            float  _MarkCount;
            float4 _Marks[MAX_MARKS];          // map position, size (map units), kind (0 dot, 1 square, 2 "?")
            float4 _MarkColours[MAX_MARKS];    // rgb (linear)

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            // One triangle covering the whole picture (the texture coordinates come out the right way up on every API).
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(v.vertexID);
                o.uv = GetFullScreenTriangleTexCoord(v.vertexID);
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { s += a * Noise(p); p = p * 2.03 + 7.1; a *= 0.5; }
                return s;
            }

            // A thin line where x crosses a whole number, `width` pixels wide whatever the picture size.
            float LineAt(float x, float width)
            {
                float d = abs(frac(x - 0.5) - 0.5);
                // Never a zero-width step: on the flat open sea x doesn't change, and smoothstep(0, 0, ..) gives NaN (black).
                return 1.0 - smoothstep(0.0, max(fwidth(x) * width, 1e-5), d);
            }

            // Signed distance to a 4-corner shape (negative inside); works for the boat arrow's notched shape.
            float ShapeDistance(float2 p, float2 v0, float2 v1, float2 v2, float2 v3)
            {
                float2 v[4] = { v0, v1, v2, v3 };
                float d = dot(p - v[0], p - v[0]);
                float s = 1.0;
                for (int i = 0; i < 4; i++)
                {
                    int j = i == 0 ? 3 : i - 1;   // the corner before this one
                    float2 e = v[j] - v[i], w = p - v[i];
                    float2 b = w - e * saturate(dot(w, e) / dot(e, e));
                    d = min(d, dot(b, b));
                    bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                    if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
                }
                return s * sqrt(d);
            }

            // Ink over a colour: a filled shape (dist < 0) in `fill` with an ink rim `rim` wide.
            half3 Stamp(half3 c, float dist, half3 fill, float rim, float aa)
            {
                float inside = 1.0 - smoothstep(-aa, aa, dist);
                float core = 1.0 - smoothstep(-aa, aa, dist + rim);
                c = lerp(c, _Ink.rgb, inside);
                return lerp(c, fill, core);
            }

            // A "?" (a place Bearing felt nearby), as a distance: p in units of its height (about -0.5..0.5, y up).
            // A hook (part of a ring), a short stem below it and a dot.
            float QuestionMark(float2 p)
            {
                const float w = 0.075;
                float2 c = float2(0.0, 0.2);
                float2 q = p - c;
                float ang = atan2(q.y, q.x);
                float2 hookEnd = c + float2(0.0, -0.2);
                float2 hookStart = c + 0.2 * float2(-0.94, -0.34);
                bool onArc = ang >= -1.5708 || ang <= -2.79;   // all round but the lower left
                float arc = onArc ? abs(length(q) - 0.2) : min(length(p - hookEnd), length(p - hookStart));
                float2 s = p - hookEnd;
                float stem = length(float2(s.x, s.y - clamp(s.y, -0.13, 0.0)));
                float dotD = length(p - float2(0.0, -0.36)) - 0.02;
                return min(min(arc, stem), dotD) - w;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float2 world = _MapRect.xy + uv * _MapRect.z;   // metres
                float aa = fwidth(uv.x);                         // one pixel, in map units

                // --- Paper: soft stains, a little grain, darker towards the edges.
                float stain = Fbm(uv * 5.0);
                half3 paper = lerp(_Paper.rgb, _PaperStain.rgb, smoothstep(0.5, 0.85, stain) * 0.55);
                paper *= 1.0 - (Noise(uv * 700.0) - 0.5) * 0.035;
                float2 toEdge = min(uv, 1.0 - uv);
                float edge = min(toEdge.x, toEdge.y);
                paper *= lerp(0.78, 1.0, smoothstep(0.0, 0.07, edge + (stain - 0.5) * 0.02));

                // --- Heights (m above the sea).
                float h = SAMPLE_TEXTURE2D(_LandTex, sampler_LandTex, uv).r * LAND_RANGE + LAND_MIN;
                float hw = max(fwidth(h), 1e-4);
                float land = saturate(h / hw + 0.5);             // sharp but smooth coastline

                // --- Washes over the paper: sea by depth, land by height.
                half3 sea = lerp(_SeaShallow.rgb, _SeaDeep.rgb, smoothstep(0.0, 12.0, -h));
                half3 ground = lerp(_Land.rgb, _LandHigh.rgb, smoothstep(4.0, 18.0, h));
                half3 c = paper * lerp(sea, ground, land);

                // Depth lines hugging the coasts (only in the shallows), hill lines on the land, the coastline in ink.
                float depthLines = LineAt(h / _DepthMetres, 1.0) * (1.0 - land) * smoothstep(-8.0, -1.0, h) * step(h, -0.5);
                c = lerp(c, _SeaDeep.rgb * paper * 0.75, depthLines * 0.45);
                float hills = LineAt(h / _HillMetres, 1.0) * smoothstep(1.0, 2.5, h);
                c = lerp(c, _HillInk.rgb, hills * 0.4);
                float coast = 1.0 - smoothstep(0.7, 1.7, abs(h) / hw);
                c = lerp(c, _Ink.rgb, coast * 0.9);

                // --- Unexplored: a cool grey wash with light hatching, behind a ragged edge.
                float2 warp = (float2(Noise(uv * 45.0), Noise(uv * 45.0 + 17.3)) - 0.5) * 0.008;
                float seenRaw = SAMPLE_TEXTURE2D(_ExploredTex, sampler_ExploredTex, uv + warp).r;
                float seen = smoothstep(0.35, 0.65, seenRaw);
                half3 fog = paper * _Fog.rgb * lerp(0.92, 1.04, Fbm(uv * 9.0 + 3.0));
                float hatch = LineAt((uv.x + uv.y) * 140.0, 1.0);
                fog = lerp(fog, fog * 0.86, hatch * 0.5);
                c = lerp(fog, c, seen);
                float rim = 1.0 - smoothstep(0.0, fwidth(seenRaw) * 1.5 + 1e-4, abs(seenRaw - 0.5));   // the explored edge
                c = lerp(c, _Ink.rgb, rim * 0.25);

                // --- Grid (every _GridMetres) across the whole sheet, faint.
                float grid = max(LineAt(world.x / _GridMetres, 1.0), LineAt(world.y / _GridMetres, 1.0));
                c = lerp(c, _Ink.rgb, grid * 0.1);

                // --- Double frame just inside the edge.
                float frame = max(1.0 - smoothstep(0.0, aa * 1.2, abs(edge - 0.03)), (1.0 - smoothstep(0.0, aa * 0.8, abs(edge - 0.037))) * 0.6);
                c = lerp(c, _Ink.rgb, frame * 0.8);

                // --- Compass rose, bottom left: a ring and a star, north half of its needle in amber.
                float2 rose = uv - float2(0.11, 0.11);
                float roseR = 0.055;
                float ring = 1.0 - smoothstep(0.0, aa * 1.2, abs(length(rose) - roseR * 0.62));
                c = lerp(c, _Ink.rgb, ring * 0.7);
                float needleNS = abs(rose.x) / (roseR * 0.16) + abs(rose.y) / roseR - 1.0;
                float needleEW = abs(rose.y) / (roseR * 0.13) + abs(rose.x) / (roseR * 0.62) - 1.0;
                float star = min(needleNS * roseR * 0.16, needleEW * roseR * 0.13);
                half3 needleFill = rose.y > abs(rose.x) ? _Boat.rgb : paper;   // the north point in amber
                c = Stamp(c, star, needleFill, aa * 1.2, aa * 0.75);

                // --- Docks and crewmates.
                int count = (int)_MarkCount;
                for (int m = 0; m < MAX_MARKS; m++)
                {
                    if (m >= count) break;
                    float4 mark = _Marks[m];
                    float2 d = uv - mark.xy;
                    float dist = mark.w > 1.5 ? QuestionMark(d / mark.z) * mark.z        // a "?" (a place Bearing felt)
                               : mark.w > 0.5 ? max(abs(d.x), abs(d.y)) - mark.z * 0.5   // a square
                                              : length(d) - mark.z * 0.5;                // a dot
                    c = Stamp(c, dist, _MarkColours[m].rgb, aa * 1.3, aa * 0.75);
                }

                // --- The boat: an amber arrowhead pointing where it's heading.
                float2 fwd = normalize(_BoatMark.zw + 1e-5);
                float2 side = float2(fwd.y, -fwd.x);
                float2 q = uv - _BoatMark.xy;
                float2 b = float2(dot(q, side), dot(q, fwd));    // across, along
                float L = _BoatSize * 0.5;
                float arrow = ShapeDistance(b, float2(0.0, L), float2(-0.62 * L, -L), float2(0.0, -0.55 * L), float2(0.62 * L, -L));
                c = Stamp(c, arrow, _Boat.rgb, aa * 1.4, aa * 0.75);

                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
