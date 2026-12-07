// Lanternwake - Radar screen
// The boat's radar, drawn entirely in this shader on one quad (no textures, no camera), How to Fish style in our
// colours: a dark screen glowing softly from the middle, a fine grid and distance rings, a sweep line turning with a
// long smooth trail behind it, and up to 24 glowing dots. RadarScreen sets the sweep angle and the dots every frame
// (_Blips: x, y in -1..1 with the bow up, size, brightness; _BlipColours: rgb). Lines are anti-aliased (sharp at any
// distance) and the whole picture is dithered, so the dark gradients don't show bands. Unlit and brighter than 1,
// so bloom makes it glow at night.
Shader "Lanternwake/Radar Screen"
{
    Properties
    {
        _BackColour ("Screen edge", Color) = (0.015, 0.035, 0.045, 1)
        _CentreColour ("Screen middle", Color) = (0.04, 0.12, 0.13, 1)
        _GridColour ("Grid", Color) = (0.31, 0.76, 0.71, 1)
        _SweepColour ("Sweep", Color) = (0.36, 0.86, 0.78, 1)
        _GridCells ("Grid cells across", Float) = 10
        _Rings ("Distance rings", Float) = 3
        _SweepTrail ("Sweep trail (radians)", Float) = 2.2
        _Glow ("Glow (above 1 blooms)", Float) = 1.6
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Radar"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_BLIPS 24
            #define TAU 6.2831853

            CBUFFER_START(UnityPerMaterial)
                half4 _BackColour, _CentreColour, _GridColour, _SweepColour;
                float _GridCells, _Rings, _SweepTrail, _Glow;
            CBUFFER_END
            float  _SweepAngle;               // radians, 0 = straight up (the bow), clockwise
            float  _BlipCount;
            float4 _Blips[MAX_BLIPS];         // x, y (-1..1, bow up), radius, brightness 0..1
            float4 _BlipColours[MAX_BLIPS];   // rgb (linear), a = shape (1 dot, 2 "?", 3 arrow)

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            // A thin line where x crosses a whole number, the same width on screen at any distance.
            float LineAt(float x, float width)
            {
                float d = abs(frac(x - 0.5) - 0.5);
                float w = fwidth(x) * width;
                return 1.0 - smoothstep(0.0, w, d);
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
                float2 p = i.uv * 2.0 - 1.0;                   // -1..1, y up = the bow
                float r = length(p);
                float inside = 1.0 - smoothstep(0.985, 1.0, r);

                // Background: a soft glow in the middle fading to dark at the edges.
                half3 c = lerp(_CentreColour.rgb, _BackColour.rgb, smoothstep(0.0, 1.25, r));

                // Sweep: how far behind the sweep line this pixel is (0 = on it), then a long smooth fade.
                float a = atan2(p.x, p.y);                      // 0 up, clockwise
                float behind = fmod(_SweepAngle - a + TAU * 4.0, TAU);
                float t = saturate(1.0 - behind / max(_SweepTrail, 0.01));
                float trail = t * t * t * inside;               // eases out: bright at the line, gone by the end
                float lead = exp(-behind * 40.0) * inside;       // the bright leading edge, soft rather than a hard cut

                // Grid and distance rings: faint, lit up where the sweep has just been.
                float grid = max(LineAt(i.uv.x * _GridCells, 1.0), LineAt(i.uv.y * _GridCells, 1.0));
                float rings = LineAt(r * _Rings, 1.3) * step(0.05, r) * inside;
                float edge = LineAt(r, 1.6) * step(0.5, r);      // the range ring at the rim
                c += _GridColour.rgb * grid * (0.06 + 0.4 * trail) * (1.0 - 0.5 * r);
                c += _GridColour.rgb * rings * (0.14 + 0.45 * trail);
                c += _GridColour.rgb * edge * 0.45;

                c += _SweepColour.rgb * (trail * 0.3 + lead * 0.9);

                // Dots: a bright core and a soft halo, as bright as RadarScreen says (they fade between sweeps).
                int count = (int)_BlipCount;
                for (int b = 0; b < MAX_BLIPS; b++)
                {
                    if (b >= count) break;
                    float4 blip = _Blips[b];
                    float d = distance(p, blip.xy);
                    float core = 1.0 - smoothstep(blip.z * 0.6, blip.z, d);
                    float halo = exp(-(d * d) / max(blip.z * blip.z * 1.2, 1e-5)) * 0.3;   // a tight glow, not a big haze
                    if (_BlipColours[b].a > 2.5)   // an arrow on the rim, pointing out (RadarScreen: the newest place)
                    {
                        float2 dir = normalize(blip.xy + 1e-5);
                        float2 o = (p - blip.xy) / blip.z;
                        float along = dot(o, dir), across = abs(dot(o, float2(dir.y, -dir.x)));
                        float tri = max(-along - 0.3, dot(float2(along - 0.5, across), float2(0.49, 0.87)));
                        float q = tri * blip.z;
                        float px = fwidth(p.x);
                        core = 1.0 - smoothstep(-px, px, q);
                        halo = exp(-max(q, 0.0) / max(blip.z * 0.12, 1e-5)) * 0.3;
                    }
                    else if (_BlipColours[b].a > 1.5)   // a "?" instead of a dot (RadarScreen: a place Bearing felt)
                    {
                        float q = QuestionMark((p - blip.xy) / blip.z) * blip.z;
                        float px = fwidth(p.x);
                        core = 1.0 - smoothstep(-px, px, q);
                        halo = exp(-max(q, 0.0) / max(blip.z * 0.12, 1e-5)) * 0.3;
                    }
                    c += _BlipColours[b].rgb * (core + halo) * blip.w;
                }

                // Darker into the corners, like an old tube screen.
                c *= lerp(1.0, 0.45, saturate((r - 0.9) / 0.5));

                // Dither: a hair of noise so the dark gradients don't show steps (8-bit banding).
                float noise = frac(sin(dot(i.uv * 1000.0, float2(12.9898, 78.233))) * 43758.5453);
                c += (noise - 0.5) / 255.0;
                return half4(c * _Glow, 1.0);
            }
            ENDHLSL
        }
    }
}
