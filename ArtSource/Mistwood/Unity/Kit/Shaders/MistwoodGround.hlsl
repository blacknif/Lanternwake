// Lanternwake - MistwoodGround (code for MistwoodGround.shader)
#ifndef LW_MISTWOOD_GROUND
#define LW_MISTWOOD_GROUND
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
    half _Bump, _Toon, _Ink, _Puddles;
CBUFFER_END
#include "Assets/Shaders/Mistwood/MistwoodCommon.hlsl"

Varyings Vert(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uv.xy = v.uv;         // metres on the island, so moving the island never slides the paint
    o.normalWS = half4(TransformObjectToWorldNormal(v.normalOS), ComputeFogFactor(o.positionCS.z));
    o.colour = v.colour;
    return o;
}

struct Layer { half3 colour; half3 bump; half4 mask; };
Layer Flat(float2 at, float metres, float slice)
{
    Layer l; float2 uv = at / metres;
    l.colour = SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, uv, slice).rgb;
    l.bump = UnpackNormalScale(SAMPLE_TEXTURE2D_ARRAY(_Normals, sampler_Normals, uv, slice), _Bump);
    l.mask = SAMPLE_TEXTURE2D_ARRAY(_Masks, sampler_Masks, uv, slice);
    return l;
}
// Paint for ground that can be steep: laid flat from above, and from the sides where it stands up, so stones never stretch.
Layer Steep(float3 p, half3 n0, float metres, float slice)
{
    Layer l = Flat(p.xz, metres, slice);
    half side = smoothstep(0.86h, 0.62h, n0.y);
    if (side < 0.01h) return l;
    half x = smoothstep(0.35h, 0.65h, abs(n0.x) / (abs(n0.x) + abs(n0.z) + 0.001h));
    Layer a = Flat(p.xy, metres, slice), b = Flat(p.zy, metres, slice);
    l.colour = lerp(l.colour, lerp(a.colour, b.colour, x), side); l.mask = lerp(l.mask, lerp(a.mask, b.mask, x), side);
    l.bump = lerp(l.bump, lerp(half3(a.bump.x, 0, 1), half3(0, b.bump.x, 1), x), side);
    return l;
}
void Over(inout Layer a, Layer b, half amount)      // the taller of the two shows first
{
    half t = smoothstep(-0.22h, 0.22h, amount * 2.0h + b.mask.b - (a.mask.b + 1.0h));
    a.colour = lerp(a.colour, b.colour, t); a.bump = lerp(a.bump, b.bump, t); a.mask = lerp(a.mask, b.mask, t);
}

TEXTURE2D(_Paths); SAMPLER(sampler_Paths);
#define ISLAND 1024.0           // metres across the picture
half4 Inside(float2 at) { return (SAMPLE_TEXTURE2D(_Paths, sampler_Paths, at / ISLAND + 0.5) - 0.5h) * 8.0h; }     // metres inside each kind's edge
half Rim(half inside, half wobble) { return smoothstep(-0.20h, 0.20h, inside + wobble); }

half4 Frag(Varyings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    float2 at = i.uv.xy; float3 p = float3(at.x, i.positionWS.y, at.y); half3 n0 = normalize(i.normalWS.xyz);
    half4 in_ = Inside(at); half rough = Noise(at, 7.0).a - 0.5h;       // edges of earth and rock wander a few centimetres; paving is straight
    half path = Rim(in_.r, rough * 0.30h), paved = Rim(in_.g, 0), crag = Rim(in_.b, rough * 0.9h), beach = Rim(in_.a, rough * 0.9h) * (1 - paved);
    Layer g = Steep(p, n0, 3.6, 14);
    half3 flat = FieldColour(at, FieldShapes(at)) * 0.80h;
    flat = Afar(flat / 0.80h, i.positionWS) * 0.80h;
    half bog = Boggy(at, p.y); g.colour = lerp(g.colour, flat, 0.80h); g.mask.b *= 0.5h; g.mask.a *= 0.5h;
    if (bog > 0.01h)      // cushions of peat moss instead of meadow
    {
        Layer m = Steep(p, n0, 1.9, MOSS_SLICE), big = Flat(at + 3.7, 6.1, MOSS_SLICE); half3 tint = BogColour(at) * 0.80h / MOSS_MEAN;
        half3 painted = lerp(m.colour, big.colour, 0.35h) * tint; half far = saturate(distance(i.positionWS, _WorldSpaceCameraPos) / 55.0 - 0.2h); painted = lerp(painted, BogColour(at) * 0.80h, far);
        g.colour = lerp(g.colour, painted, bog); g.bump = lerp(g.bump, m.bump, bog); g.mask = lerp(g.mask, half4(0, m.mask.g, m.mask.b * 0.6h, 0.05h), bog);
    }
    half earth = max(path, beach);
    if (earth > 0.01h)
    {
        // Trodden earth on the paths, a little paler down the middle.
        Layer d = Steep(p, n0, 4.2, 15); half trod = smoothstep(0.0h, 1.0h, in_.r);
        d.colour *= lerp(0.86h, 1.10h, trod); d.bump *= lerp(1.0h, 0.65h, trod);
        half shore = beach * (1 - path);
        if (shore > 0.01h)
        {
            // Beaches, river banks and every bed under water are sand. Two sizes laid over each other hide the repeat; just above the sea it is damp.
            Layer s = Steep(p, n0, 5.0, 35), wide = Steep(p.zyx + 17.0, n0.zyx, 13.0, 35);
            half swap = smoothstep(0.42h, 0.58h, Noise(at + 9.0, 23.0).g); s.colour = lerp(s.colour, wide.colour, swap * 0.65h); s.bump = lerp(s.bump, half3(wide.bump.y, wide.bump.x, wide.bump.z), swap * 0.6h); s.colour *= half3(0.80h, 0.76h, 0.70h);     // the sun is strong here: full-strength sand burns out to white
            float aboveSea = i.positionWS.y - TransformObjectToWorld(float3(0, 0, 0)).y;
            half damp = smoothstep(0.75h, 0.30h, aboveSea + rough * 0.4h) * smoothstep(-0.9h, -0.2h, aboveSea); s.colour *= lerp(1.0h, half3(0.74h, 0.70h, 0.68h), damp); s.mask.a = lerp(s.mask.a, 0.55h, damp);
            Over(d, s, shore);
        }
        Over(g, d, earth);
    }
    if (bog > 0.01h)
    {
        // The peat itself: nearly black and wet along the water, and all of the bed below it.
        half wet = bog * smoothstep(0.30h, -0.06h, i.positionWS.y - _MistBog.w + rough * 0.22h); Layer d = Steep(p, n0, 3.1, 15);
        g.colour = lerp(g.colour, d.colour * Hex(112, 84, 66), wet); g.bump = lerp(g.bump, d.bump, wet); g.mask = lerp(g.mask, half4(0, d.mask.g, d.mask.b, 0.62h), wet);
    }
    half3 rockTilt = 0; half onRock = 0;
    if (crag > 0.01h)
    {
        half3 w = pow(abs(n0), 6.0h); w /= w.x + w.y + w.z; Layer r = (Layer)0; half3 far = 0; half3 lean = 0;
        if (w.x > 0.02h) { Layer s = Flat(p.zy, 8.5, 0); r.colour += s.colour * w.x; r.mask += s.mask * w.x; lean += half3(0, s.bump.y, s.bump.x) * w.x; far += SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, p.zy / 34, 0).rgb * w.x; }
        if (w.y > 0.02h) { Layer s = Flat(p.xz, 8.5, 0); r.colour += s.colour * w.y; r.mask += s.mask * w.y; lean += half3(s.bump.x, 0, s.bump.y) * w.y; far += SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, p.xz / 34, 0).rgb * w.y; }
        if (w.z > 0.02h) { Layer s = Flat(p.xy, 8.5, 0); r.colour += s.colour * w.z; r.mask += s.mask * w.z; lean += half3(s.bump.x, s.bump.y, 0) * w.z; far += SAMPLE_TEXTURE2D_ARRAY(_Colours, sampler_Colours, p.xy / 34, 0).rgb * w.z; }
        r.colour *= lerp(1.0h, far * 2.6h, 0.55h);
        r.colour *= lerp(1.0h, half3(0.39h, 0.35h, 0.39h), 0.42h * smoothstep(0.50h, 0.62h, Noise(float2(p.y * 1.4, (p.x + p.z) * 0.1), 14.0).g));     // broad bands across the cliff
        half lip = smoothstep(0.55h, 0.82h, n0.y) * smoothstep(0.42h, 0.56h, Noise(at, 20.0).b);
        if (lip > 0.01h) { Layer m = Flat(at, 2.3, MOSS_SLICE); r.colour = lerp(r.colour, m.colour * lerp(0.9h, 1.15h, Noise(at, 4.0).a), lip); lean = lerp(lean, half3(m.bump.x, 0, m.bump.y), lip); r.mask.a *= 1 - lip; }
        onRock = smoothstep(-0.22h, 0.22h, crag * 2.0h + r.mask.b - (g.mask.b + 1.0h)); rockTilt = lean;
        g.colour = lerp(g.colour, r.colour, onRock); g.mask = lerp(g.mask, r.mask, onRock);
    }
    if (paved > 0.01h)
    {
        // Cobbles, worn a little unevenly, with a row of flat kerb stones all round. Grass only gets into the joints right beside the kerb.
        Layer c = Flat(at, 5.2, 2); half4 big = Noise(at, 26.0), mid = Noise(at + 11.0, 9.0);
        c.colour *= lerp(1.0h, half3(0.78h, 0.75h, 0.78h), 0.5h * smoothstep(0.30h, 0.70h, big.g)) * lerp(0.95h, 1.06h, mid.r);
        half grown = smoothstep(1.5h, 0.45h, in_.g) * smoothstep(0.50h, 0.64h, mid.g) * smoothstep(0.55h, 0.30h, c.mask.b) * 0.8h; if (grown > 0.01h) c.colour = lerp(c.colour, Flat(at, 1.1, MOSS_SLICE).colour, grown);
        if (in_.g < 0.45h)
        {
            float2 e = 0.5; half2 out_ = half2(Inside(at + float2(e.x, 0)).g - Inside(at - float2(e.x, 0)).g, Inside(at + float2(0, e.y)).g - Inside(at - float2(0, e.y)).g);
            float along = abs(out_.x) > abs(out_.y) ? at.y : at.x; half joint = smoothstep(0.0h, 0.022h, abs(frac(along / 0.95) - 0.5h) * -0.95h + 0.475h); Layer k = Flat(at, 2.6, 32);
            half stone = smoothstep(0.36h, 0.33h, in_.g); joint *= smoothstep(0.0h, 0.03h, abs(in_.g - 0.345h)); half tone = frac(sin(floor(along / 0.95 + 0.5) * 12.9898) * 43758.5453);
            k.colour *= lerp(0.92h, 1.08h, tone) * lerp(0.42h, 1.0h, joint); k.mask.b = 0.75h; c.colour = lerp(c.colour, k.colour, stone); c.bump = lerp(c.bump, k.bump, stone); c.mask = lerp(c.mask, k.mask, stone);
        }
        half t = smoothstep(-0.03h, 0.03h, in_.g); g.colour = lerp(g.colour, c.colour, t); g.bump = lerp(g.bump, c.bump, t); g.mask = lerp(g.mask, c.mask, t); onRock *= 1 - t;
    }
    // Puddles: a few still, clean-edged pools in the dips of roads and cobbles. They lie flat, so they mirror the sky.
    half onWay = max(path * smoothstep(0.25h, 0.6h, in_.r), smoothstep(0.7h, 1.1h, in_.g)) * step(0.985h, n0.y);
    if (_Puddles * onWay > 0.01h)
    {
        half dip = Noise(at + 31.0, 38.0).g * 0.75h + Noise(at + 5.0, 21.0).g * 0.25h, lie = 0.69h - 0.13h * _Puddles;
        half damp = smoothstep(lie - 0.045h, lie, dip) * onWay, pool = smoothstep(lie, lie + 0.012h, dip) * onWay;
        g.colour *= lerp(1.0h, 0.72h, damp); g.colour = lerp(g.colour, g.colour * half3(0.50h, 0.58h, 0.64h), pool);
        g.bump *= 1 - pool; g.mask.a = lerp(max(g.mask.a, 0.35h * damp), 0.96h, pool); g.mask.g = lerp(g.mask.g, 1.0h, pool);
    }
    half3 n = normalize(n0 + lerp(half3(g.bump.x, 0, g.bump.y), rockTilt, onRock));
    return LightIt(i, n, g.colour, 0, g.mask.a, lerp(1.0h, g.mask.g, 0.8h), 0);
}
#endif
