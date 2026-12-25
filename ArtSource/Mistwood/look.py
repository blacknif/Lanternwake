# Lanternwake - Mistwood/look.py
# How Mistwood catches light, in one place. The world uses real materials (painted colour + bumps + shine), characters will
# use toon shading on top later. What is in here, and what it becomes in Unity:
#   paint()    surfaces: painted colour, normal, roughness, moss on top faces, rain streaks   -> one shared Lit shader
#   ground()   grass, dirt, rock and cobbles blended by their own height                      -> terrain blend shader
#   leaves()   round normals and light glowing through                                         -> foliage shader
#   water()    clear at the shore, deep further out, foam at the edge                         -> water shader with depth
#   sky, sun   warm sun, cool violet shade, light shafts in the mist                          -> sun, ambient, fog
#   post()     soft glow, faint lens colour, warm-cool grade                                  -> URP Volume
import bpy, os, math
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)); S = bpy.context.scene; MIST = bool(os.environ.get("MIST")); FAR = bool(os.environ.get("FAR"))
AIR = (420, 2200, 0, .62) if FAR else (26, 190, 0, .72) if os.environ.get('NEAR') else (10, 135, 0, .88) if MIST else (60, 620, 0, .74)
SPEC = {}; LEAF = {}; MATS = {}; UP = Vector((0, 0, 1)); SUN = Vector((-.55, -.62, .56)).normalized(); HAZE = "bccdd0" if MIST else "b9d3e2"
srgb = lambda s: tuple((c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4) for c in (int(s[i:i + 2], 16) / 255 for i in (0, 2, 4)))

class Net:
    """Small helper to wire shader nodes in one line each."""
    def __init__(s, m): m.use_nodes = True; s.t = m.node_tree; s.t.nodes.clear(); s.out = s.n("OutputMaterial")
    def n(s, k, **a): q = s.t.nodes.new("ShaderNode" + k); [setattr(q, x, v) for x, v in a.items()]; return q
    def put(s, i, v):
        if isinstance(v, bpy.types.NodeSocket): s.t.links.new(v, i)
        else: i.default_value = (*v, 1) if i.type == 'RGBA' and len(v) == 3 else v
    def mix(s, f, a, b, how='MIX'): q = s.n("MixRGB", blend_type=how); [s.put(q.inputs[i], v) for i, v in enumerate((f, a, b))]; return q.outputs[0]
    def step(s, v, lo, hi, a=0, b=1): q = s.n("MapRange", interpolation_type='SMOOTHSTEP'); [s.put(q.inputs[i], x) for i, x in enumerate((v, lo, hi, a, b))]; return q.outputs[0]
    def m(s, how, a, b=0.0): q = s.n("Math", operation=how); s.put(q.inputs[0], a); s.put(q.inputs[1], b); return q.outputs[0]
    def noise(s, p, sc, d=2, vec=False): q = s.n("TexNoise"); s.put(q.inputs["Vector"], p); q.inputs["Scale"].default_value = sc; q.inputs["Detail"].default_value = d; return q.outputs[1 if vec else 0]
    def scale(s, p, k): q = s.n("VectorMath", operation='MULTIPLY'); s.put(q.inputs[0], p); q.inputs[1].default_value = k if isinstance(k, tuple) else (k,) * 3; return q.outputs[0]
    def image(s, name, uv, box=False):
        q = s.n("TexImage", image=bpy.data.images.load(os.path.join(HERE, "Paint", name + ".png"), check_existing=True)); s.put(q.inputs[0], uv)
        if box: q.projection = 'BOX'; q.projection_blend = .35
        if not name.endswith("_BC"): q.image.colorspace_settings.name = 'Non-Color'
        return q.outputs[0]
    def split(s, c): q = s.n("SeparateColor"); s.put(q.inputs[0], c); return q.outputs[0], q.outputs[1], q.outputs[2]
    def uv(s, size, turn=False):
        v = s.scale(s.n("UVMap").outputs[0], 1 / size)
        if turn: q = s.n("SeparateXYZ"); s.put(q.inputs[0], v); c = s.n("CombineXYZ"); s.put(c.inputs[0], q.outputs[1]); s.put(c.inputs[1], q.outputs[0]); v = c.outputs[0]
        return v
    def z(s, p): q = s.n("SeparateXYZ"); s.put(q.inputs[0], p); return q.outputs[2]
    def attr(s, n): return s.n("Attribute", attribute_name=n).outputs["Fac"]
    def air(s, shader):
        """The further away, the more it melts into the mist."""
        far = s.n("CameraData").outputs["View Distance"]; e = s.n("Emission"); s.put(e.inputs[0], srgb(HAZE)); q = s.n("MixShader"); s.put(q.inputs[0], s.step(far, *AIR)); s.put(q.inputs[1], shader); s.put(q.inputs[2], e.outputs[0]); s.put(s.out.inputs[0], q.outputs[0])
    def finish(s, c, normal=None, glow=None, thin=False, rough=.8, metal=0.0, spec=.35, bump=None, size=0, smooth=0):
        if thin:      # leaves and blades: soft round shading, sunlight glowing through, never shaded by the leaf right beside them
            d, b, neg, add = s.n("BsdfDiffuse"), s.n("BsdfTranslucent"), s.n("VectorMath", operation='SCALE'), s.n("AddShader"); s.put(neg.inputs[0], normal); neg.inputs[3].default_value = -1; s.put(d.inputs[0], s.mix(1, c, (.62, .64, .66), 'MULTIPLY')); s.put(b.inputs[0], s.mix(1, c, (.74, .70, .36), 'MULTIPLY')); s.put(d.inputs["Normal"], normal); s.put(b.inputs["Normal"], neg.outputs[0]); s.put(add.inputs[0], d.outputs[0]); s.put(add.inputs[1], b.outputs[0]); lp = s.n("LightPath"); mx = s.n("MixShader"); s.put(mx.inputs[0], s.m('MULTIPLY', lp.outputs["Is Shadow Ray"], s.step(lp.outputs["Ray Length"], 2.4, 2.2))); s.put(mx.inputs[1], add.outputs[0]); s.put(mx.inputs[2], s.n("BsdfTransparent").outputs[0]); r = mx.outputs[0]
        elif glow: e = s.n("Emission"); s.put(e.inputs[0], c); e.inputs[1].default_value = glow; r = e.outputs[0]
        else:
            q = s.n("BsdfPrincipled"); s.put(q.inputs["Base Color"], c); s.put(q.inputs["Roughness"], rough); s.put(q.inputs["Metallic"], metal); q.inputs["Specular IOR Level"].default_value = spec; r = q.outputs[0]
            if bump or normal: s.put(q.inputs["Normal"], bump or normal)
        s.air(r)
def new(name): m = MATS[name] = bpy.data.materials.new(name); w = Net(m); return w, w.n("NewGeometry").outputs["Position"]

# ---- Surfaces ----
CLOTHY = ("Linen", "Cloth", "Awn", "Rope"); METALS = ("Iron", "Copper", "Gold")
SHEETS = dict(Doors=(4, 2), Books=(32, 8), Rugs=(2, 3), Art=(3, 4), Props=(4, 4), Panes=(4, 2), Shades=(2, 2), Cuts=(4, 4), Sawn=(4, 4), Posts=(4, 1))      # picture sheets: columns, rows
SWAP = {"Rope": ("Rope", .13), "Oak": ("Furniture", 1.3), "OakLight": ("Furniture", 1.3), "OakDark": ("Furniture", 1.3), "Timber": ("Wood", 1.6), "LogWood": ("LogPeel", 1.25), "Door": ("Boards", 1.1), "DoorB": ("Boards", 1.1), "Shutter": ("Boards", 1.1), "Hull": ("Hull", 1.5), "HullR": ("Hull", 1.5), "HullG": ("Hull", 1.5), "HullY": ("Hull", 1.5), "BoardRed": ("Boards", 1.9), "BoardDark": ("Boards", 1.9), "BoardHoney": ("Boards", 1.9), "Floor": ("Planks", 1.9), "Cobble": ("Cobble", 5.2),
        "WpBlue": ("PaperA", 1.6), "WpCream": ("PaperB", 1.5), "WpGreen": ("PaperA", 1.6), "WpRose": ("PaperB", 1.5), "WpPlum": ("PaperB", 1.5), "WpOchre": ("PaperA", 1.6), "WpClay": ("PaperB", 1.5), "ChurchBrick": ("Brick", 3.2), "Brickwork": ("Brick", 2.6), "Bark": ("Bark", 1.5), "Shake": ("Shingle", 2.4), "ShakeMoss": ("Shingle", 2.4), "DeadWood": ("Bark", 2.6)}
MOSSY = dict(Base=.15, Step=.15, Stone=.55, Kerb=.45, Relic=.95, RelicDark=.95, Tiles=.35, Slate=.35, ShakeMoss=.8, Shake=.35, ShakeOld=.35, ShakeGreen=.85, DeadWood=.7, FieldStone=.55, LogWood=.15, LogBark=.45, Bark=.35, BarkOld=.40, Cobble=.25, Rocky=.9, ChurchBrick=.2, Patina=.2)
def paint(name, tex, size, colour="ffffff", ground=False, vary=0, turn=False):
    """ground = an outside house wall: gets rain streaks and a damp foot."""
    if name in SWAP: tex, size = SWAP[name]
    elif name.startswith(CLOTHY): tex, size = "Cloth", 1.0
    elif name.startswith(METALS): tex, size = "Metal", 1.4
    SPEC[name] = dict(tex=tex, size=size, tint=colour, turn=turn, moss=MOSSY.get(name, 0), wall=int(ground))
    w, p = new(name); uv = w.uv(size, turn); metal, ao, high, _ = *w.split(w.image(tex + "_M", uv)), 0; im = w.t.nodes[-2] if False else next(n for n in w.t.nodes if n.type == 'TEX_IMAGE'); rough = w.m('SUBTRACT', 1, im.outputs["Alpha"]); raw = w.image(tex + "_BC", uv); c = w.mix(0 if tex == "Metal" else metal, w.mix(1, raw, srgb(colour), 'MULTIPLY'), raw); one = w.m('ADD', w.attr("Vary"), 1.0); q = w.n("CombineColor"); [w.put(q.inputs[i], one) for i in range(3)]; c = w.mix(1, c, q.outputs[0], 'MULTIPLY')      # mask R = keep your own colour; Vary = this plank is a bit lighter or darker
    nm = w.n("NormalMap"); nm.uv_map = "UVMap"; w.put(nm.inputs["Color"], w.image(tex + "_N", uv)); nm.inputs["Strength"].default_value = .8
    c = w.mix(w.step(w.noise(p, .23, 3), .38, .66, 0, .55), c, w.mix(1, c, srgb("d8dcea"), 'MULTIPLY'))      # big soft patches so the repeat never shows
    if ground:
        oz = w.z(w.n("TexCoord").outputs["Object"]); run = w.noise(w.scale(p, (1.7, 1.7, .10)), 1.0, 3); c = w.mix(w.step(run, .52, .74, 0, .34), c, w.mix(1, c, srgb("b9b0b4"), 'MULTIPLY')); c = w.mix(w.step(w.m('ADD', oz, w.m('MULTIPLY', w.noise(p, 1.4, 3), 1.8)), 3.3, 1.2, 0, .55), c, w.mix(1, c, srgb("a59fb4"), 'MULTIPLY'))
    if name in MOSSY:      # moss settles on top faces first, and in the low spots of the surface
        k = MOSSY[name] * (1 if MIST else .55); top = w.step(w.z(w.n("NewGeometry").outputs["Normal"]), .25, .8); grow = w.m('ADD', w.noise(p, .8, 4), w.m('MULTIPLY', w.m('SUBTRACT', .5, high), .30)); m_ = w.m('MULTIPLY', w.step(grow, .60 - .14 * k, .66 - .12 * k), w.m('MULTIPLY', w.m('ADD', w.m('MULTIPLY', top, .85), .15), min(1, k * 1.15))); c = w.mix(m_, c, w.mix(w.noise(p, 9, 2), srgb("55703f"), srgb("93a755"))); rough = w.m('MAXIMUM', rough, w.m('MULTIPLY', m_, .95))
    w.finish(c, rough=rough, metal=metal if name.startswith(METALS) else 0.0, bump=nm.outputs[0], spec=.5 if name.startswith(METALS) else .32)

# ---- Grass, ground and leaves ----
def field(w, p):
    """The flat, finished colour of the field at a spot (after trungduyng's anime grass guide). Ground and blades share it."""
    def bump(dx, dy): o = w.n("VectorMath", operation='MULTIPLY_ADD'); w.put(o.inputs[0], p); o.inputs[1].default_value = (1, 1, 0); o.inputs[2].default_value = (dx, dy, 0); return w.step(w.noise(o.outputs[0], .30, 2), .34, .66)
    h0 = bump(0, 0); v = w.n("CombineXYZ"); w.put(v.inputs[0], w.m('MULTIPLY', w.m('SUBTRACT', h0, bump(.25, 0)), 4.2)); w.put(v.inputs[1], w.m('MULTIPLY', w.m('SUBTRACT', h0, bump(0, .25)), 4.2)); v.inputs[2].default_value = 1; nz = w.n("VectorMath", operation='NORMALIZE'); w.put(nz.inputs[0], v.outputs[0]); d = w.n("VectorMath", operation='DOT_PRODUCT'); w.put(d.inputs[0], nz.outputs[0]); d.inputs[1].default_value = tuple(SUN)
    c = w.mix(w.step(h0, .42, .60), srgb("7fab62"), srgb("adc873")); c = w.mix(w.step(w.noise(p, .045, 2), .46, .64, 0, .6), c, w.mix(1, c, srgb("f2e2a8"), 'MULTIPLY')); c = w.mix(w.step(d.outputs["Value"], .36, .45), w.mix(1, c, srgb("7ea9a4"), 'MULTIPLY'), c)
    wv = w.n("TexWave", wave_type='BANDS', bands_direction='DIAGONAL'); w.put(wv.inputs[0], p); wv.inputs[1].default_value = .045; wv.inputs[2].default_value = 5; wv.inputs[3].default_value = 2; return w.mix(w.step(wv.outputs[1], .72, .92, 0, .30), c, w.mix(1, c, srgb("a5cfac"), 'MULTIPLY'))
def ground():
    w, p = new("Lawn"); flat = w.uv(1); lay = lambda t, s_: (w.image(t + "_BC", w.scale(flat, 1 / s_)), w.split(w.image(t + "_M", w.scale(flat, 1 / s_)))[2])
    gc, gh = lay("Grass", 3.6); c = w.mix(.80, gc, w.mix(1, field(w, p), srgb("e6eae0"), 'MULTIPLY')); h_ = w.m('MULTIPLY', gh, .5)
    def over(c, h_, c2, h2, mask, soft=.22):      # height blend: the taller of the two shows first, so edges look grown, not faded
        t = w.step(w.m('SUBTRACT', w.m('ADD', w.m('MULTIPLY', mask, 2.0), h2), w.m('ADD', h_, 1.0)), -soft, soft); q = w.n("Mix"); w.put(q.inputs[0], t); w.put(q.inputs[2], h_); w.put(q.inputs[3], h2); return w.mix(t, c, c2), q.outputs[0]
    dc, dh = lay("Dirt", 4.2); dc = w.mix(w.step(w.noise(p, .35, 3), .40, .62, 0, .6), dc, w.mix(1, dc, srgb("c9bfc4"), 'MULTIPLY')); c, h_ = over(c, h_, dc, dh, w.attr("Path"))
    r1, r2 = w.image("Rock_BC", w.scale(p, 1 / 8.5), True), w.image("Rock_BC", w.scale(p, 1 / 34), True); rh = w.split(w.image("Rock_M", w.scale(p, 1 / 8.5), True))[2]; rh2 = w.split(w.image("Rock_M", w.scale(p, 1 / 34), True))[2]; rc = w.mix(1, r1, w.mix(.5, (1.55, 1.55, 1.55), w.mix(1, r2, (2.6, 2.55, 2.5), 'MULTIPLY')), 'MULTIPLY'); rc = w.mix(1, rc, (.66, .66, .67), 'MULTIPLY'); band = w.noise(w.scale(p, (.03, .03, .42)), 1.0, 4); rc = w.mix(w.step(band, .50, .62, 0, .42), rc, w.mix(1, rc, srgb("a8a0a8"), 'MULTIPLY'))
    lip = w.m('MULTIPLY', w.step(w.z(w.n("NewGeometry").outputs["Normal"]), .55, .82), w.step(w.noise(p, .5, 4), .42, .56)); rc = w.mix(lip, rc, w.mix(w.noise(p, 6, 2), srgb("5d7a45"), srgb("93aa5c"))); c, h_ = over(c, h_, rc, w.m('ADD', w.m('MULTIPLY', rh, .5), w.m('MULTIPLY', rh2, .5)), w.attr("Crag"))
    cc, ch = lay("Cobble", 3.4); cc = w.mix(w.step(w.noise(p, .4, 3), .36, .62, 0, .7), cc, w.mix(1, cc, srgb("b9b4c0"), 'MULTIPLY')); pv = w.attr("Paved"); c, h_ = over(c, h_, cc, ch, pv); wet = w.m('MULTIPLY', pv, w.step(w.noise(p, .16, 3), .52, .62)); wet = w.m('MULTIPLY', wet, w.step(ch, .62, .34))      # a few damp hollows between the stones
    b = w.n("Bump"); b.inputs["Strength"].default_value = .85; w.put(b.inputs["Distance"], w.step(w.attr("Crag"), .3, .7, .10, .55)); w.put(b.inputs["Height"], h_); w.finish(c, bump=b.outputs[0], rough=w.step(wet, 0, 1, .86, .22))
def blade(): w, p = new("Blade"); tip = w.attr("Tip"); c = field(w, p); c = w.mix(w.step(tip, 0, .55), w.mix(1, c, srgb("9fc0a4"), 'MULTIPLY'), c); c = w.mix(w.step(tip, .45, 1, 0, .34), c, srgb("e9e79c")); up = w.n("CombineXYZ"); up.inputs[2].default_value = 1; w.finish(c, up.outputs[0], thin=True)
def leaves(n, dark, mid, light):
    """Every leaf is lit as if it were part of a soft ball (the Puff direction), so crowns read as big round shapes."""
    LEAF[n] = (dark, mid, light); w, p = new(n); g = w.n("Attribute", attribute_name="Puff").outputs["Vector"]; h_ = w.n("VectorMath", operation='DOT_PRODUCT'); w.put(h_.inputs[0], g); h_.inputs[1].default_value = tuple(SUN); v = w.m('ADD', h_.outputs["Value"], w.m('MULTIPLY', w.noise(p, 1.3, 1), .7)); c = w.mix(w.step(v, .10, .42), srgb(dark), srgb(mid)); c = w.mix(w.step(v, .74, 1.0), c, srgb(light)); one = w.n("ObjectInfo").outputs["Random"]; c = w.mix(w.step(one, 0, 1, 0, .34), c, w.mix(1, c, srgb("ffe3a8"), 'MULTIPLY')); w.finish(c, g, thin=True)

# ---- Water ----
def water(name="Water", shore="9ed0c2", mid="4f9fb0", deep="3a7486", clear=1.5, foam=True, streak=True):
    """Deep = metres of water under the surface, stored on the mesh."""
    w, p = new(name); d = w.attr("Deep"); d2 = w.m('ADD', d, w.m('MULTIPLY', w.m('SUBTRACT', w.noise(p, .5, 3), .5), .9)); c = w.mix(w.step(d2, .1, 1.7), srgb(shore), srgb(mid)); c = w.mix(w.step(d2, 1.3, 5.5), c, srgb(deep)); c = w.mix(w.step(w.noise(p, .07, 2), .44, .58, 0, .35), c, w.mix(1, c, srgb("b4dce0"), 'MULTIPLY')); st = w.scale(p, (.35, 1.5, 1)); white = 0.0
    if streak: white = w.step(w.noise(w.scale(p, (.30, 2.6, 1)), 1.1, 2), .72, .76, 0, .28)
    if foam: edge = w.step(w.m('ADD', d, w.m('MULTIPLY', w.noise(p, 2.2, 3), .34)), .36, .30); ring = w.m('SUBTRACT', 1, w.m('MULTIPLY', w.m('ABSOLUTE', w.m('SUBTRACT', w.m('ADD', d, w.m('MULTIPLY', w.noise(p, 1.1, 3), .8)), 1.02)), 16)); white = w.m('MAXIMUM', white, w.m('MAXIMUM', edge, w.m('MULTIPLY', w.step(ring, 0, .5), .55)))
    b = w.n("Bump"); b.inputs["Strength"].default_value = .30; b.inputs["Distance"].default_value = .12; w.put(b.inputs["Height"], w.m('ADD', w.noise(st, .8, 3), w.m('MULTIPLY', w.noise(p, 3.1, 2), .22))); q = w.n("BsdfPrincipled"); w.put(q.inputs["Base Color"], w.mix(white, c, srgb("f1f8f4"))); q.inputs["Specular IOR Level"].default_value = .5; w.put(q.inputs["Roughness"], w.step(white, 0, 1, .09, .7)); w.put(q.inputs["Normal"], b.outputs[0]); mx = w.n("MixShader"); w.put(mx.inputs[0], w.m('MAXIMUM', w.step(d, 0, clear, .30, .97), white)); w.put(mx.inputs[1], w.n("BsdfTransparent").outputs[0]); w.put(mx.inputs[2], q.outputs[0]); w.air(mx.outputs[0])

# ---- Sky, sun, mist, lens ----
def sky():
    W = bpy.data.worlds.new("Sky"); S.world = W; w = Net.__new__(Net); W.use_nodes = True; w.t = W.node_tree; bg = w.t.nodes["Background"]; tc = w.n("TexCoord").outputs["Generated"]; z = w.z(tc); c = w.mix(w.step(z, .06 if MIST else -.02, .9 if MIST else .6), srgb(HAZE), srgb("7ea6bb" if MIST else "4d90c6")); v = w.noise(w.scale(tc, (1, 1, 2.6)), 2.1, 6); low = w.step(z, .10, .42) if MIST else w.step(z, .0, .12); sd = w.n("VectorMath", operation='DOT_PRODUCT'); w.put(sd.inputs[0], tc); sd.inputs[1].default_value = tuple(SUN)
    cl = w.mix(w.step(v, .53, .60, 0, low), c, w.mix(.5, srgb("d3dce8"), c)); cl = w.mix(w.step(v, .58, .66, 0, low), cl, srgb("fbf6ec")); cl = w.mix(w.step(sd.outputs["Value"], .55, 1.0, 0, .26 if MIST else .42), cl, srgb("ffe9c2")); lp = w.n("LightPath"); fill = w.mix(w.step(z, -.2, .8), srgb("b3adc4"), srgb("bccdf2"))      # what you see is painted; what lights the shade is cool violet-blue
    see = w.m('MAXIMUM', lp.outputs["Is Camera Ray"], lp.outputs["Is Glossy Ray"]); w.put(bg.inputs[0], w.mix(see, fill, cl)); w.put(bg.inputs[1], w.step(see, 0, 1, 1.25, .95))
    su = bpy.data.lights.new("Sun", 'SUN'); su.energy = 5.2 if not MIST else 5.6; su.color = (1, .90, .72); su.angle = .02; o = bpy.data.objects.new("Sun", su); o.visible_glossy = False; S.collection.objects.link(o); o.rotation_euler = SUN.to_track_quat('Z', 'Y').to_euler()
def shafts(at, size=150, high=34, density=.0030):
    """A box of thin mist, so sun through the trees draws visible beams."""
    import bmesh
    me = bpy.data.meshes.new("Mist"); b = bmesh.new(); bmesh.ops.create_cube(b, size=1); b.to_mesh(me); b.free(); m = bpy.data.materials.new("Mist"); w = Net(m); q = w.n("VolumeScatter"); q.inputs["Color"].default_value = (.86, .93, 1, 1); q.inputs["Density"].default_value = density; q.inputs["Anisotropy"].default_value = .40; w.put(w.out.inputs[1], q.outputs[0]); me.materials.append(m); o = bpy.data.objects.new("Mist", me); o.location = (at[0], at[1], at[2] + high / 2 - 4); o.scale = (size, size, high); S.collection.objects.link(o); o.display_type = 'WIRE'; return o
def post():
    """Lens and grade: soft glow round bright things, a trace of colour fringe at the edge, cool shade and warm light."""
    t = bpy.data.node_groups.new("Lens", 'CompositorNodeTree'); S.compositing_node_group = t; t.interface.new_socket("Image", in_out='OUTPUT', socket_type='NodeSocketColor'); a = t.nodes.new("CompositorNodeRLayers"); g = t.nodes.new("CompositorNodeGlare"); g.inputs["Type"].default_value = 'Fog Glow'; g.inputs["Threshold"].default_value = .92; g.inputs["Smoothness"].default_value = .4; g.inputs["Strength"].default_value = .30; g.inputs["Size"].default_value = .55; l = t.nodes.new("CompositorNodeLensdist"); l.inputs["Dispersion"].default_value = .006; l.inputs["Fit"].default_value = True; c = t.nodes.new("CompositorNodeColorBalance"); c.inputs[4].default_value = (1.0, 1.0, 1.015, 1); c.inputs[6].default_value = (1.01, 1.0, 1.0, 1); c.inputs[8].default_value = (1.03, 1.005, .97, 1); o = t.nodes.new("NodeGroupOutput"); t.links.new(a.outputs[0], g.inputs[0]); t.links.new(g.outputs[0], l.inputs[0]); t.links.new(l.outputs[0], c.inputs[0]); t.links.new(c.outputs[0], o.inputs[0]); S.render.use_compositing = True; S.render.compositor_device = 'CPU'
def camera():
    cd = bpy.data.cameras.new("Cam"); cam = bpy.data.objects.new("Cam", cd); S.collection.objects.link(cam); S.camera = cam; cd.clip_end = 3500; cd.clip_start = .05
    S.render.engine = 'CYCLES'; S.cycles.device = 'CPU'; S.cycles.samples = 48; S.cycles.use_adaptive_sampling = True; S.cycles.adaptive_threshold = .03; S.cycles.use_denoising = True; S.cycles.denoising_use_gpu = False; S.cycles.max_bounces = 5; S.cycles.diffuse_bounces = 3; S.cycles.glossy_bounces = 2; S.cycles.transparent_max_bounces = 12; S.cycles.volume_bounces = 0; S.cycles.sample_clamp_indirect = 4; S.render.use_persistent_data = True
    S.view_settings.view_transform = 'Khronos PBR Neutral'; S.view_settings.exposure = .28; S.render.resolution_x, S.render.resolution_y = 1600, 900; S.render.image_settings.file_format = 'JPEG'; S.render.image_settings.quality = 92; return cam, cd
