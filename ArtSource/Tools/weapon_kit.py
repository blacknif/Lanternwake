# Lanternwake - weapon_kit.py
# Shared tools for the weapon build scripts (build_revolver.py ...): shapes, painted materials, baking, export, preview.
# Everything is given in the game's item space, as in the C# code: metres, x right, y up, z forward (the barrel), grip at
# 0. P() turns that into Blender's axes so the FBX lands the same way round in Unity.
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector, Matrix

def P(x, y, z): return Vector((-x, -z, y))
UP = Matrix.Rotation(math.pi / 2, 4, 'X')
MATS, CHAN, HEIGHT = {}, {}, {}      # HEIGHT: a material with real depth in it (checkering, pores), for the normal map

def start():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    try:
        prefs = bpy.context.preferences.addons['cycles'].preferences
        for kind in ('OPTIX', 'HIP', 'CUDA'):     # NVIDIA or AMD, whichever this PC has
            try: prefs.compute_device_type = kind
            except TypeError: continue
            prefs.get_devices(); cards = [d for d in prefs.devices if d.type == kind]
            if cards: break
        # Only the real graphics card: the little one inside the processor just slows it down.
        for d in prefs.devices: d.use = d in cards and not d.name.endswith("Radeon(TM) Graphics")
        print("BAKES ON", [d.name for d in prefs.devices if d.use])
        s.cycles.device = 'GPU'
    except Exception as e: print("CPU:", e)

# ============ Shapes ============
def finish(bm, mat, bevel=0.0, segs=2, angle=35):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("part"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("part", me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(MATS[mat])
    if bevel > 0:
        b = o.modifiers.new("Bevel", 'BEVEL')
        b.width, b.segments, b.limit_method, b.angle_limit, b.harden_normals = bevel, segs, 'ANGLE', math.radians(angle), True
        b.use_clamp_overlap = True
    return o

def prism(zy, width, mat, bevel=0.0008, x=0.0, segs=2):
    """A side outline [(z, y)...] given a thickness across x."""
    bm = bmesh.new()
    a = [bm.verts.new(P(x - width / 2, y, z)) for z, y in zy]
    b = [bm.verts.new(P(x + width / 2, y, z)) for z, y in zy]
    bm.faces.new(a); bm.faces.new(list(reversed(b)))
    for i in range(len(zy)):
        j = (i + 1) % len(zy); bm.faces.new([a[i], a[j], b[j], b[i]])
    return finish(bm, mat, bevel, segs)

def loft(rings, mat, bevel=0.0):
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(vs[0])
    for r in range(len(vs) - 1):
        for i in range(n):
            j = (i + 1) % n; bm.faces.new([vs[r][i], vs[r][j], vs[r + 1][j], vs[r + 1][i]])
    bm.faces.new(vs[0]); bm.faces.new(list(reversed(vs[-1])))
    return finish(bm, mat, bevel)

def turned(profile, mat, x=0.0, y=0.0, seg=32, bevel=0.0, phase=0.0, axis='z', at=0.0):
    """Turned on a lathe: [(along, radius)...] round the z axis through (x, y), or round x (axis='x') through (y, at)."""
    rings = []
    for d, r in profile:
        ring = []
        for i in range(seg):
            a = phase + i * 2 * math.pi / seg
            c, s = r * math.cos(a), r * math.sin(a)
            ring.append(P(x + c, y + s, d) if axis == 'z' else P(d, y + c, at + s))
        rings.append(ring)
    return loft(rings, mat, bevel)

def bar(points, r, mat, res=2, closed=False, smooth=True):
    cu = bpy.data.curves.new("bar", 'CURVE'); cu.dimensions = '3D'
    cu.bevel_depth, cu.bevel_resolution, cu.use_fill_caps = r, res, True
    cu.resolution_u = 5
    sp = cu.splines.new('BEZIER' if smooth else 'POLY')
    pts = sp.bezier_points if smooth else sp.points
    pts.add(len(points) - 1)
    for p, co in zip(pts, points):
        if smooth: p.co = P(*co); p.handle_left_type = p.handle_right_type = 'AUTO'
        else: p.co = (*P(*co), 1)
    sp.use_cyclic_u = closed
    me = bpy.data.meshes.new_from_object(bpy.data.objects.new("tmp", cu))
    o = bpy.data.objects.new("part", me); bpy.context.scene.collection.objects.link(o)
    me.materials.clear(); me.materials.append(MATS[mat])
    return o

def cut(o, cutters):
    for c in cutters:
        m = o.modifiers.new("Cut", 'BOOLEAN'); m.object, m.operation, m.solver = c, 'DIFFERENCE', 'EXACT'
        m.material_mode = 'TRANSFER'
    apply(o)
    for c in cutters: bpy.data.objects.remove(c)
    return o

def apply(o):
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    o.modifiers.clear(); o.data = me

def group(name, parts, pivot=(0, 0, 0), parent=None):
    """Joins the parts into one object whose pivot is at that point (item space), smooth with crisp edges."""
    for o in parts:
        apply(o)
        o.data.shade_smooth(); o.data.set_sharp_from_angle(angle=math.radians(42))
        # Big flat faces decide the shading, so they look flat and clean instead of smeared towards their rounded edges.
        w = o.modifiers.new("Flat", 'WEIGHTED_NORMAL'); w.keep_sharp, w.weight = True, 100
        apply(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts: o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1: bpy.ops.object.join()
    g = bpy.context.view_layer.objects.active
    g.name = g.data.name = name
    at = P(*pivot)
    # Each part's own axes are the game's (y up, z forward), so the FBX needs no turning and code can spin parts about
    # their own axes. (The exporter's "apply transform" option misplaces parts of parts: the rounds.)
    g.data.transform(UP.inverted() @ Matrix.Translation(-at))
    if parent is None: g.location = at; g.rotation_euler = (math.pi / 2, 0, 0)
    else: g.parent = parent; g.location = UP.inverted() @ (at - parent.matrix_world.translation)
    bpy.context.view_layer.update()
    return g

# ============ Painted materials (baked later) ============
def N(nt, kind, **kw):
    n = nt.nodes.new(kind)
    for k, v in kw.items():
        if k in n.inputs: n.inputs[k].default_value = v
        else: setattr(n, k, v)
    return n
def put(nt, val, sock):
    if isinstance(val, bpy.types.NodeSocket): nt.links.new(val, sock)
    else: sock.default_value = val
def mix(nt, a, b, f, kind='RGBA'):
    m = nt.nodes.new("ShaderNodeMix"); m.data_type = kind
    ia, ib, out = (6, 7, 2) if kind == 'RGBA' else (2, 3, 0)
    put(nt, a, m.inputs[ia]); put(nt, b, m.inputs[ib]); put(nt, f, m.inputs[0])
    return m.outputs[out]
def remap(nt, v, lo, hi, a=0.0, b=1.0):
    r = N(nt, "ShaderNodeMapRange", **{"From Min": lo, "From Max": hi, "To Min": a, "To Max": b}); put(nt, v, r.inputs["Value"]); return r.outputs[0]
def math2(nt, op, a, b):
    m = N(nt, "ShaderNodeMath", operation=op, use_clamp=True); put(nt, a, m.inputs[0]); put(nt, b, m.inputs[1]); return m.outputs[0]
def speckle(nt, scale, stretch=(1, 1, 1), detail=5, lo=0.4, hi=0.65):
    tc = N(nt, "ShaderNodeTexCoord").outputs["Object"]
    mp = N(nt, "ShaderNodeMapping"); mp.inputs["Scale"].default_value = stretch; nt.links.new(tc, mp.inputs["Vector"])
    n = N(nt, "ShaderNodeTexNoise", Scale=scale, Detail=detail); nt.links.new(mp.outputs[0], n.inputs["Vector"])
    return remap(nt, n.outputs[0], lo, hi)
def edges(nt, radius, lo=0.015, hi=0.12):
    """1 on outside and inside edges: where a rounded-off normal differs from the real one."""
    b = N(nt, "ShaderNodeBevel", samples=6, Radius=radius); g = N(nt, "ShaderNodeNewGeometry")
    d = N(nt, "ShaderNodeVectorMath", operation='DOT_PRODUCT')
    nt.links.new(b.outputs[0], d.inputs[0]); nt.links.new(g.outputs["True Normal"], d.inputs[1])
    return remap(nt, math2(nt, 'SUBTRACT', 1.0, d.outputs["Value"]), lo, hi)
def corners(nt, distance):
    ao = N(nt, "ShaderNodeAmbientOcclusion", Distance=distance, samples=6)
    return remap(nt, ao.outputs["AO"], 0.35, 0.9, 1.0, 0.0)

def paint(name, base, light, dark, metal, rough, grain=False, radius=0.0011, line=0.75, panel=None):
    """Clean and cozy (Jovan, 22 Dec: "not blurry, very clean"): one flat warm colour, a crisp light line along the
    outside edges, a gentle shade underneath and in the joins. No smudges, rust or dirt. Wood gets clear drawn grain."""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; MATS[name] = m
    col = (*base, 1)
    if grain:
        tc = N(nt, "ShaderNodeTexCoord").outputs["Object"]
        mp = N(nt, "ShaderNodeMapping"); mp.inputs["Scale"].default_value = (0.6, 0.6, 0.045) if grain == "along" else (1, 0.1, 1); nt.links.new(tc, mp.inputs["Vector"])
        n = N(nt, "ShaderNodeTexNoise", Scale=120, Detail=0.0, Distortion=0.4); nt.links.new(mp.outputs[0], n.inputs["Vector"])
        # Rings of the noise drawn as thin lines, like the contour lines on a map.
        k = N(nt, "ShaderNodeMath", operation='PINGPONG'); put(nt, n.outputs[0], k.inputs[0]); k.inputs[1].default_value = 0.055
        col = mix(nt, col, (*dark, 1), remap(nt, k.outputs[0], 0.016, 0.010, 0.0, 0.8))
    if panel:
        # Checkering: a leaf-shaped panel of fine crossed lines with a clean border. (middle z, middle y, half length, half
        # width, degrees it leans), in the part's own space.
        pz, py, hl, hw, lean = panel; c, s = math.cos(math.radians(lean)), math.sin(math.radians(lean))
        co = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(N(nt, "ShaderNodeTexCoord").outputs["Object"], co.inputs[0])
        def f(op, a, b=0.0):
            m = N(nt, "ShaderNodeMath", operation=op); put(nt, a, m.inputs[0]); put(nt, b, m.inputs[1]); return m.outputs[0]
        z, y = f('SUBTRACT', co.outputs[2], pz), f('SUBTRACT', co.outputs[1], py)
        u = f('ADD', f('MULTIPLY', z, c), f('MULTIPLY', y, s)); v = f('SUBTRACT', f('MULTIPLY', y, c), f('MULTIPLY', z, s))
        d = f('ADD', f('POWER', f('ABSOLUTE', f('DIVIDE', u, hl)), 1.7), f('ABSOLUTE', f('DIVIDE', v, hw)))     # 1 at the border
        gap = 0.0030
        cross = f('MINIMUM', f('PINGPONG', f('ADD', f('MULTIPLY', u, 0.6), v), gap / 2), f('PINGPONG', f('SUBTRACT', f('MULTIPLY', u, 0.6), v), gap / 2))
        inner = remap(nt, d, 0.93, 0.90)
        col = mix(nt, col, (base[0] * .72, base[1] * .70, base[2] * .70, 1), inner)
        col = mix(nt, col, (*dark, 1), math2(nt, 'MULTIPLY', inner, remap(nt, cross, 0.00055, 0.00030, 0.0, 0.9)))
        col = mix(nt, col, (*dark, 1), math2(nt, 'MULTIPLY', remap(nt, d, 1.0, 0.975), remap(nt, d, 0.90, 0.925)))
    geo = N(nt, "ShaderNodeNewGeometry"); sep = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], sep.inputs[0])
    col = mix(nt, col, (*dark, 1), remap(nt, sep.outputs["Z"], 0.1, -0.9, 0.0, 0.45))    # shaded from below
    inside = corners(nt, 0.005)
    col = mix(nt, col, (*dark, 1), math2(nt, 'MULTIPLY', inside, 0.6))
    edge = math2(nt, 'MULTIPLY', edges(nt, radius, 0.02, 0.045), math2(nt, 'SUBTRACT', 1.0, inside))
    col = mix(nt, col, (*light, 1), math2(nt, 'MULTIPLY', edge, line))
    CHAN[name] = (nt, col, metal, rough)
    return m

def standard_materials():
    paint("Iron", (0.075, 0.105, 0.135), (0.27, 0.35, 0.40), (0.028, 0.038, 0.055), 0.35, 0.42)      # warm sea-slate blue
    paint("Steel", (0.30, 0.335, 0.35), (0.62, 0.66, 0.66), (0.13, 0.15, 0.17), 0.45, 0.36)
    paint("Brass", (0.80, 0.43, 0.085), (1.0, 0.76, 0.33), (0.42, 0.17, 0.03), 0.45, 0.34)           # honey gold
    paint("Walnut", (0.36, 0.135, 0.045), (0.62, 0.30, 0.12), (0.17, 0.052, 0.018), 0.0, 0.5, grain=True, radius=0.0016)      # grain up a grip
    paint("WalnutLong", (0.36, 0.135, 0.045), (0.62, 0.30, 0.12), (0.17, 0.052, 0.018), 0.0, 0.5, grain="along", radius=0.0016)   # along a stock
    paint("Leather", (0.24, 0.10, 0.042), (0.45, 0.23, 0.11), (0.11, 0.04, 0.018), 0.0, 0.7)
    paint("Lead", (0.22, 0.22, 0.23), (0.42, 0.42, 0.42), (0.1, 0.1, 0.11), 0.3, 0.5)
    paint("Paper", (0.50, 0.050, 0.035), (0.80, 0.22, 0.14), (0.24, 0.016, 0.016), 0.0, 0.62)            # shotgun shells: warm red
    paint("Bore", (0.012, 0.013, 0.018), (0.03, 0.03, 0.04), (0.006, 0.006, 0.01), 0.0, 0.8, line=0.0)

# ---- True to life (Jovan, 22 Dec, for the Coach Shotgun: "accurate textures and colour/material"), from photos of real guns ----
def _new(name):
    m = bpy.data.materials.new(name); m.use_nodes = True; MATS[name] = m; return m.node_tree
def _f(nt, op, a, b=0.0):
    m = N(nt, "ShaderNodeMath", operation=op); put(nt, a, m.inputs[0]); put(nt, b, m.inputs[1]); return m.outputs[0]
def _noise(nt, scale, stretch=(1, 1, 1), detail=2.0, warp=0.0, seed=0.0, turn=(0, 0, 0)):
    mp = N(nt, "ShaderNodeMapping"); mp.inputs["Scale"].default_value = stretch; mp.inputs["Location"].default_value = (seed, seed * .7, seed * .3); mp.inputs["Rotation"].default_value = turn
    nt.links.new(N(nt, "ShaderNodeTexCoord").outputs["Object"], mp.inputs["Vector"])
    n = N(nt, "ShaderNodeTexNoise", Scale=scale, Detail=detail, Distortion=warp); nt.links.new(mp.outputs[0], n.inputs["Vector"]); return n.outputs[0]
ART = os.path.join(os.path.dirname(os.path.abspath(__file__)), "engraving")
def decal(nt, art, face, at, size, flip=False):
    """1 where the picture ArtSource/Tools/engraving/<art>.png is cut in. face 'x' = both sides, at = (z, y); 'y' = top and
    bottom, at = (z, x); size = (along z, across) in metres; in the part's own space. flip: lettering that must read the
    right way round on both sides."""
    tc = N(nt, "ShaderNodeTexCoord"); p = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Object"], p.inputs[0])
    q = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Normal"], q.inputs[0])
    x, y, z = p.outputs[0], p.outputs[1], p.outputs[2]; nrm = q.outputs[0 if face == 'x' else 1]
    u = _f(nt, 'DIVIDE', _f(nt, 'SUBTRACT', z, at[0]), size[0])
    if flip: u = _f(nt, 'MULTIPLY', u, _f(nt, 'MULTIPLY', _f(nt, 'SIGN', nrm), -1.0 if face == 'x' else 1.0))       # the part's x runs to the game's left
    v = _f(nt, 'DIVIDE', _f(nt, 'SUBTRACT', y if face == 'x' else x, at[1]), size[1])
    uv = N(nt, "ShaderNodeCombineXYZ"); put(nt, _f(nt, 'ADD', u, 0.5), uv.inputs[0]); put(nt, _f(nt, 'ADD', v, 0.5), uv.inputs[1])
    t = N(nt, "ShaderNodeTexImage", extension='CLIP', interpolation='Cubic'); t.image = bpy.data.images.load(os.path.join(ART, art + ".png"), check_existing=True); t.image.colorspace_settings.name = 'Non-Color'
    nt.links.new(uv.outputs[0], t.inputs["Vector"])
    return math2(nt, 'MULTIPLY', t.outputs[0], remap(nt, _f(nt, 'ABSOLUTE', nrm), 0.55, 0.7))
def _rings(nt, places, wide=0.0004):
    """1 in thin turned lines round a barrel at these z's."""
    z = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(N(nt, "ShaderNodeTexCoord").outputs["Object"], z.inputs[0]); out = 0.0
    for p in places: out = _f(nt, 'MAXIMUM', out, remap(nt, _f(nt, 'ABSOLUTE', _f(nt, 'SUBTRACT', z.outputs[2], p)), wide, wide * 0.5))
    return out
def _ramp(nt, v, stops):
    r = nt.nodes.new("ShaderNodeValToRGB"); e = r.color_ramp.elements
    while len(e) < len(stops): e.new(0.5)
    for k, (at, c) in zip(e, stops): k.position, k.color = at, (*c, 1)
    put(nt, v, r.inputs[0]); return r.outputs[0]
def metal(name, stops, rough, worn=(0.36, 0.35, 0.33), wear=0.35, scale=30, warp=0.0, detail=2.0, metallic=1.0, grime=0.5,
          decals=(), rings=(), matted=0.0, pits=0.0, smudge=0.10, scratch=0.5, dirt=(0.012, 0.010, 0.008), up=False, ink=0.86, inlay=None, age=1.0):
    """Bare or coloured metal. stops: its colours across a cloudy pattern; worn: what shows where edges have rubbed bright.
    Its shine is never even: fine polishing lines, fingerprints, hair scratches, grime in the joins. decals: engraving (ink: how dark), each
    (picture, face, at, size, flip); rings: turned lines (z); matted: cross-cuts every so many metres; pits: old rust spots, 0-1;
    up: polished along y (a blade, point up) instead of along z;
    inlay: the engraving is filled with this colour of metal instead of grime; age: how cloudy hands and weather have left it."""
    nt = _new(name); inv = lambda v: math2(nt, 'SUBTRACT', 1.0, v)
    col = _ramp(nt, _noise(nt, scale, detail=detail, warp=warp), stops)
    inside = corners(nt, 0.004); close = corners(nt, 0.0014)
    old = remap(nt, _noise(nt, 55, detail=4, seed=9), 0.42, 0.68)                                             # where hands and weather have dulled it
    if age != 1.0: old = math2(nt, 'MULTIPLY', old, age)
    col = mix(nt, col, (*[c * 0.62 for c in stops[0][1]], 1), math2(nt, 'MULTIPLY', old, 0.45))
    lines = _noise(nt, 700, (1, 0.03, 1) if up else (1, 1, 0.03), 1.0, 0.0, 2.0)                                                     # polished along the barrel
    # Hair scratches, lying a few ways.
    cuts = 0.0
    for k, turn in enumerate(((0.5, 0.2, 0), (-0.7, -0.4, 0.3), (0.15, 0.9, 0))):
        cuts = _f(nt, 'MAXIMUM', cuts, remap(nt, _noise(nt, 330, (1, 0.012, 1) if up else (1, 1, 0.012), 0.0, 0.0, 20.0 + k * 7, turn), 0.745, 0.79))
    cuts = math2(nt, 'MULTIPLY', cuts, scratch)
    edge = math2(nt, 'MULTIPLY', edges(nt, 0.0008, 0.02, 0.07), inv(inside))
    rub = math2(nt, 'MULTIPLY', edge, remap(nt, _noise(nt, 170, detail=3, seed=3), 0.36, 0.58, 0.15, 1.0))
    col = mix(nt, col, (*worn, 1), math2(nt, 'MAXIMUM', math2(nt, 'MULTIPLY', rub, wear), math2(nt, 'MULTIPLY', cuts, 0.35)))
    cut_in = _rings(nt, rings) if rings else 0.0
    for d in decals: cut_in = _f(nt, 'MAXIMUM', cut_in, decal(nt, *d))
    # Fingerprints: soft dull patches that only show in the shine (drawn ridges came out as zigzag ripples).
    prints = math2(nt, 'MULTIPLY', remap(nt, _noise(nt, 48, detail=2.0, seed=13), 0.52, 0.72), 0.6)
    shine = _f(nt, 'ADD', rough, _f(nt, 'MULTIPLY', _f(nt, 'SUBTRACT', lines, 0.5), 0.16))
    for amount, by in ((old, 0.13), (prints, smudge), (cuts, 0.12), (inside, 0.22), (cut_in, 0.25)): shine = _f(nt, 'ADD', shine, _f(nt, 'MULTIPLY', amount, by))
    high = _f(nt, 'ADD', _f(nt, 'MULTIPLY', cut_in, -0.00016), _f(nt, 'ADD', _f(nt, 'MULTIPLY', lines, 0.000004), _f(nt, 'MULTIPLY', cuts, -0.000012)))
    if pits:
        spot = math2(nt, 'MULTIPLY', remap(nt, _noise(nt, 620, detail=1.0, seed=17), 0.64, 0.72), remap(nt, _noise(nt, 60, detail=2, seed=23), 0.50, 0.62)); spot = math2(nt, 'MULTIPLY', spot, pits)
        col = mix(nt, col, (0.050, 0.030, 0.020, 1), math2(nt, 'MULTIPLY', spot, 0.85)); high = _f(nt, 'ADD', high, _f(nt, 'MULTIPLY', spot, -0.00008)); shine = _f(nt, 'ADD', shine, _f(nt, 'MULTIPLY', spot, 0.3))
    if matted:
        z = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(N(nt, "ShaderNodeTexCoord").outputs["Object"], z.inputs[0])
        up = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(N(nt, "ShaderNodeTexCoord").outputs["Normal"], up.inputs[0])
        m = math2(nt, 'MULTIPLY', remap(nt, _f(nt, 'PINGPONG', z.outputs[2], matted / 2), matted * 0.10, matted * 0.40), remap(nt, up.outputs[1], 0.6, 0.8)); m = math2(nt, 'MULTIPLY', m, inv(cut_in))
        high = _f(nt, 'ADD', high, _f(nt, 'MULTIPLY', m, 0.00022)); shine = _f(nt, 'ADD', shine, 0.10)
    col = mix(nt, col, (*dirt, 1), math2(nt, 'MAXIMUM', math2(nt, 'MULTIPLY', cut_in, ink), math2(nt, 'MULTIPLY', math2(nt, 'MAXIMUM', math2(nt, 'MULTIPLY', inside, 0.75), close), grime)))
    CHAN[name] = (nt, col, _f(nt, 'MULTIPLY', metallic, _f(nt, 'SUBTRACT', 1.0, _f(nt, 'MULTIPLY', close, 0.35))), _f(nt, 'MINIMUM', shine, 0.95)); HEIGHT[name] = high
    if inlay:
        n2, c2, m2, r2 = CHAN[name]; CHAN[name] = (nt, mix(nt, c2, (*inlay, 1), math2(nt, 'MULTIPLY', cut_in, 0.95)), m2, mix(nt, r2, 0.30, cut_in, 'FLOAT')); HEIGHT[name] = _f(nt, 'ADD', high, _f(nt, 'MULTIPLY', cut_in, 0.00012))
def walnut(name, panel=None, tint=(1, 1, 1), rough=0.38, decals=(), worn=0.45, up=False):   # up: grain runs up a grip instead of along a stock
    """Oiled walnut: reddish brown, darker figure flowing along it, fine fibres and pores. panel: cut checkering, as in paint()."""
    nt = _new(name); lay = lambda k: (1, k, 1) if up else (1, 1, k)
    col = _ramp(nt, _noise(nt, 42, lay(0.13), 3.0, 0.7), [(a, tuple(c * t for c, t in zip(k, tint))) for a, k in [(0.30, (0.040, 0.014, 0.008)), (0.43, (0.090, 0.029, 0.013)), (0.56, (0.135, 0.044, 0.018)), (0.72, (0.185, 0.066, 0.027))]])
    # Darker smoky streaks through it, as in good stock wood.
    smoke = remap(nt, _noise(nt, 30, lay(0.22), 4.0, 1.6, 7.0), 0.54, 0.66)
    col = mix(nt, col, (0.030 * tint[0], 0.012 * tint[1], 0.008 * tint[2], 1), math2(nt, 'MULTIPLY', smoke, 0.6))
    fibre = _noise(nt, 700, lay(0.022), 2.0)
    col = mix(nt, col, (0.036, 0.012, 0.007, 1), remap(nt, fibre, 0.50, 0.33, 0.0, 0.5))
    pore = remap(nt, _noise(nt, 950, lay(0.035), 0.0, 0.0, 5.0), 0.33, 0.19)
    col = mix(nt, col, (0.018, 0.007, 0.004, 1), math2(nt, 'MULTIPLY', pore, 0.55))
    old = remap(nt, _noise(nt, 40, detail=3, seed=4), 0.40, 0.68)                                            # oil worn dull in places, polished by hands in others
    rough = _f(nt, 'ADD', remap(nt, fibre, 0.3, 0.7, rough + 0.04, rough - 0.04), _f(nt, 'MULTIPLY', old, 0.16)); dent = remap(nt, _noise(nt, 210, detail=0.0, seed=12), 0.76, 0.84)
    cuts = 0.0
    for k, turn in enumerate(((0.9, 0.3, 0), (-0.5, 0.6, 0.2))): cuts = _f(nt, 'MAXIMUM', cuts, remap(nt, _noise(nt, 230, lay(0.02), 0.0, 0.0, 40.0 + k * 9, turn), 0.75, 0.80))
    col = mix(nt, col, (0.22 * tint[0], 0.095 * tint[1], 0.045 * tint[2], 1), math2(nt, 'MAXIMUM', math2(nt, 'MULTIPLY', cuts, 0.4), math2(nt, 'MULTIPLY', edges(nt, 0.0016, 0.02, 0.08), worn)))
    high = _f(nt, 'ADD', _f(nt, 'MULTIPLY', pore, -0.00004), _f(nt, 'ADD', _f(nt, 'MULTIPLY', dent, -0.00008), _f(nt, 'MULTIPLY', cuts, -0.00005)))
    for d in decals:
        k = decal(nt, *d); high = _f(nt, 'ADD', high, _f(nt, 'MULTIPLY', k, -0.0004)); col = mix(nt, col, (0.020, 0.009, 0.006, 1), math2(nt, 'MULTIPLY', k, 0.8))
    if panel:
        pz, py, hl, hw, lean = panel; c, s = math.cos(math.radians(lean)), math.sin(math.radians(lean))
        co = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(N(nt, "ShaderNodeTexCoord").outputs["Object"], co.inputs[0])
        z, y = _f(nt, 'SUBTRACT', co.outputs[2], pz), _f(nt, 'SUBTRACT', co.outputs[1], py)
        u = _f(nt, 'ADD', _f(nt, 'MULTIPLY', z, c), _f(nt, 'MULTIPLY', y, s)); v = _f(nt, 'SUBTRACT', _f(nt, 'MULTIPLY', y, c), _f(nt, 'MULTIPLY', z, s))
        d = _f(nt, 'ADD', _f(nt, 'POWER', _f(nt, 'ABSOLUTE', _f(nt, 'DIVIDE', u, hl)), 1.7), _f(nt, 'ABSOLUTE', _f(nt, 'DIVIDE', v, hw)))
        gap = 0.0026
        cross = _f(nt, 'MINIMUM', _f(nt, 'PINGPONG', _f(nt, 'ADD', _f(nt, 'MULTIPLY', u, 0.6), v), gap / 2), _f(nt, 'PINGPONG', _f(nt, 'SUBTRACT', _f(nt, 'MULTIPLY', u, 0.6), v), gap / 2))
        inner = remap(nt, d, 0.95, 0.92); rim = math2(nt, 'MULTIPLY', remap(nt, d, 1.01, 0.985), remap(nt, d, 0.92, 0.945))
        col = mix(nt, col, (0.062, 0.022, 0.012, 1), math2(nt, 'MULTIPLY', inner, 0.7))
        col = mix(nt, col, (0.016, 0.007, 0.004, 1), math2(nt, 'MULTIPLY', inner, remap(nt, cross, 0.00050, 0.00012, 0.0, 0.85)))
        col = mix(nt, col, (0.020, 0.008, 0.005, 1), math2(nt, 'MULTIPLY', rim, 0.8))
        rough = mix(nt, rough, 0.62, inner, 'FLOAT')
        cut_in = _f(nt, 'MULTIPLY', inner, _f(nt, 'SUBTRACT', _f(nt, 'MINIMUM', cross, 0.0009), 0.0009))      # little pyramids between the cuts
        high = _f(nt, 'ADD', _f(nt, 'ADD', high, _f(nt, 'MULTIPLY', cut_in, 0.55)), _f(nt, 'MULTIPLY', rim, -0.0004))
    inside = corners(nt, 0.004)
    col = mix(nt, col, (0.018, 0.008, 0.005, 1), math2(nt, 'MULTIPLY', inside, 0.6))
    CHAN[name] = (nt, col, 0.0, rough); HEIGHT[name] = high
def plain(name, colour, metallic, rough, grime=0.4):
    nt = _new(name); inside = corners(nt, 0.004)
    CHAN[name] = (nt, mix(nt, (*colour, 1), (0.01, 0.008, 0.007, 1), math2(nt, 'MULTIPLY', inside, grime)), metallic, remap(nt, _noise(nt, 500), 0.3, 0.7, rough - 0.04, rough + 0.04))
CASE = [(0.28, (0.100, 0.112, 0.138)), (0.40, (0.135, 0.135, 0.138)), (0.46, (0.150, 0.112, 0.082)), (0.505, (0.092, 0.068, 0.054)), (0.515, (0.175, 0.140, 0.102)), (0.58, (0.130, 0.128, 0.130)), (0.64, (0.105, 0.116, 0.140)), (0.655, (0.070, 0.074, 0.088)), (0.75, (0.120, 0.112, 0.105))]
def case_hardened(name, **kw):
    """Colour case-hardened steel: blue, brown and straw clouds."""
    metal(name, CASE, 0.31, **{**dict(wear=0.5, scale=52, warp=0.9), **kw})
def blued(name, **kw):
    """Blued steel: near black, blue in the light, rubbed grey on its edges."""
    metal(name, [(0.35, (0.030, 0.034, 0.047)), (0.65, (0.042, 0.048, 0.066))], 0.22, **{**dict(wear=0.42), **kw})
def common():
    metal("Brass", [(0.35, (0.560, 0.350, 0.120)), (0.65, (0.760, 0.520, 0.205))], 0.24, worn=(0.9, 0.7, 0.35), scale=50, grime=0.55)
    metal("Bright", [(0.35, (0.300, 0.290, 0.275)), (0.65, (0.400, 0.385, 0.360))], 0.28, worn=(0.6, 0.58, 0.55), scale=80, grime=0.6)
    metal("Lead", [(0.35, (0.170, 0.172, 0.180)), (0.65, (0.260, 0.260, 0.268))], 0.50, worn=(0.42, 0.42, 0.43), scale=90)
    plain("Bore", (0.010, 0.010, 0.012), 0.0, 0.7)
def shotgun_materials():
    blued("Iron", rings=(-0.0255, -0.0240, 0.0150, 0.0165, 0.4560)); case_hardened("Case", decals=[("scroll", 'y', (0.085, 0.0), (0.040, 0.040))])
    case_hardened("Plate", decals=[("coach_plate", 'x', (0.048, 0.043), (0.156, 0.042)), ("maker_script", 'x', (0.0635, 0.0358), (0.0340, 0.0081), True)])
    case_hardened("Ball", decals=[("scroll", 'x', (0.056, 0.062), (0.026, 0.026))])
    blued("Rib", matted=0.0013, decals=[("coach_rib", 'y', (0.060, 0.0), (0.130, 0.0050), True)])
    metal("Steel", [(0.35, (0.130, 0.125, 0.120)), (0.65, (0.200, 0.190, 0.178))], 0.33, wear=0.65, scale=60, pits=0.35)              # hammers, lever, guard, triggers: aged grey
    common()
    plain("Horn", (0.016, 0.014, 0.013), 0.0, 0.48); plain("Paper", (0.215, 0.011, 0.020), 0.0, 0.42); walnut("Walnut")
def revolver_materials():
    """After real Smith & Wesson No. 3s: nickel plate gone warm and grey with age, blued screws and latch, case-hardened
    hammer, trigger and guard, plain dark oiled grips."""
    N1 = [(0.30, (0.235, 0.215, 0.190)), (0.50, (0.335, 0.315, 0.285)), (0.70, (0.420, 0.400, 0.370))]
    kw = dict(worn=(0.56, 0.54, 0.50), wear=0.5, scale=34, detail=4.0, pits=0.8, smudge=0.07, dirt=(0.030, 0.021, 0.014))
    metal("Iron", N1, 0.27, **kw)
    metal("Frame", N1, 0.27, decals=[("revolver_frame", 'x', (0.014, 0.053), (0.076, 0.066))], **kw)
    metal("Rib", N1, 0.27, decals=[("revolver_rib", 'y', (0.082, 0.0), (0.096, 0.0040), True)], **kw)
    metal("Cyl", N1, 0.24, rings=(-0.0185, 0.0190), **kw)
    metal("Tube", N1, 0.25, rings=(0.0140, 0.0152, 0.0448, 0.0460, 0.1400), decals=[("scroll", 'x', (0.030, 0.026), (0.030, 0.030))], **kw)
    case_hardened("Case", scale=70); blued("Blue"); metal("Screw", [(0.35, (0.024, 0.033, 0.075)), (0.65, (0.038, 0.050, 0.105))], 0.22, worn=(0.35, 0.36, 0.40), wear=0.4)
    common(); walnut("Walnut", tint=(0.56, 0.64, 0.78), rough=0.33, up=True)

def rifle_materials():
    """After the brass-framed lever rifles of the 1860s-70s: gunmetal gone golden brown and rubbed bright where it's handled,
    a blued octagon barrel, colour case-hardened lever and hammer, brown oiled walnut."""
    G = [(0.30, (0.255, 0.150, 0.062)), (0.50, (0.390, 0.248, 0.105)), (0.70, (0.500, 0.340, 0.152))]
    kw = dict(worn=(0.80, 0.60, 0.29), wear=0.6, scale=30, detail=4.0, pits=0.25, grime=0.6, dirt=(0.030, 0.023, 0.010))
    metal("Gunmetal", G, 0.29, **kw)
    metal("PlateL", G, 0.28, decals=[("rifle_left", 'x', (0.0865, 0.038), (0.093, 0.052))], **kw)
    metal("PlateR", G, 0.28, decals=[("rifle_right", 'x', (0.0865, 0.038), (0.093, 0.052)), ("maker_script", 'x', (0.0930, 0.0512), (0.0340, 0.0081), True)], **kw)
    blued("Iron", decals=[("rifle_barrel", 'y', (0.300, 0.0), (0.118, 0.0050), True)]); blued("Blue")
    case_hardened("Case", scale=60); metal("Steel", [(0.35, (0.170, 0.165, 0.158)), (0.65, (0.255, 0.246, 0.232))], 0.27, wear=0.6, scale=60, pits=0.2)
    common()
    walnut("Stock", tint=(0.92, 1.10, 1.10), decals=[("compass", 'x', (-0.185, -0.018), (0.030, 0.030))]); walnut("Fore", (0.232, 0.0315, 0.0720, 0.0085, 0), tint=(0.92, 1.10, 1.10))

def stag(name):
    """Stag antler: cream ridges worn smooth by the hand, amber between them, near-black furrows running up the handle."""
    nt = _new(name)
    bark = _f(nt, 'ADD', _f(nt, 'MULTIPLY', _noise(nt, 230, (1, 0.13, 1), 2.0, 0.9, 3.0), 0.75), _f(nt, 'MULTIPLY', _noise(nt, 520, (1, 0.22, 1), 1.0, 0.4, 8.0), 0.25))
    bare = remap(nt, _noise(nt, 38, (1, 0.6, 1), 1.0, 0.0, 14.0), 0.50, 0.68)                                  # places rubbed down to the smooth bone
    bark = _f(nt, 'ADD', bark, _f(nt, 'MULTIPLY', bare, 0.07))
    col = _ramp(nt, bark, [(0.42, (0.022, 0.011, 0.007)), (0.485, (0.070, 0.031, 0.014)), (0.515, (0.260, 0.135, 0.055)), (0.555, (0.500, 0.340, 0.185)), (0.68, (0.640, 0.490, 0.310))])
    col = mix(nt, col, (0.42, 0.24, 0.105, 1), math2(nt, 'MULTIPLY', remap(nt, _noise(nt, 60, detail=3, seed=5), 0.45, 0.70), 0.45))     # tea-coloured with age
    inside = corners(nt, 0.004); col = mix(nt, col, (0.025, 0.013, 0.008, 1), math2(nt, 'MULTIPLY', inside, 0.7))
    CHAN[name] = (nt, col, 0.0, remap(nt, bark, 0.46, 0.58, 0.75, 0.33)); HEIGHT[name] = _f(nt, 'MULTIPLY', remap(nt, bark, 0.42, 0.56), 0.0011)
def knife_materials():
    """After Sheffield hunting knives of the 1850s-80s: crucible steel gone softly grey, a brighter honed edge, nickel silver
    (a faint yellow in its white), stag, and leather and brass washers."""
    B = [(0.30, (0.225, 0.222, 0.215)), (0.50, (0.315, 0.312, 0.302)), (0.70, (0.400, 0.396, 0.385))]
    kw = dict(worn=(0.60, 0.60, 0.58), scale=34, detail=4.0, up=True, dirt=(0.040, 0.034, 0.028))
    metal("Blade", B, 0.25, wear=0.35, pits=0.45, smudge=0.12, ink=0.62, decals=[("knife_etch", 'x', (0.0050, 0.1265), (0.0160, 0.0720), True), ("knife_stamp", 'x', (-0.0012, 0.0715), (0.0210, 0.0090), True)], **kw)
    metal("Edge", [(0.35, (0.52, 0.52, 0.51)), (0.65, (0.64, 0.64, 0.63))], 0.20, wear=0.2, smudge=0.05, **kw)
    metal("Nickel", [(0.30, (0.330, 0.305, 0.240)), (0.70, (0.500, 0.470, 0.385))], 0.25, worn=(0.68, 0.65, 0.56), wear=0.6, scale=60, detail=4.0, grime=0.7, dirt=(0.030, 0.024, 0.014))
    common(); stag("Stag"); plain("Leather", (0.075, 0.030, 0.014), 0.0, 0.62)

def cutlass_materials():
    """A pirate's cutlass of the 1700s: broad steel gone brown-grey with salt, a honed edge, a cast brass shell guard, a black
    leather grip bound with brass wire."""
    B = [(0.28, (0.150, 0.142, 0.132)), (0.50, (0.245, 0.236, 0.222)), (0.72, (0.340, 0.332, 0.318))]
    kw = dict(worn=(0.58, 0.57, 0.55), scale=26, detail=5.0, up=True, dirt=(0.045, 0.030, 0.020))
    metal("Blade", B, 0.29, wear=0.4, pits=1.0, smudge=0.12, ink=0.7, decals=[("cutlass_etch", 'x', (0.0040, 0.1950), (0.0200, 0.1700), True)], **kw)
    metal("Edge", [(0.35, (0.50, 0.50, 0.49)), (0.65, (0.62, 0.62, 0.61))], 0.22, wear=0.2, smudge=0.05, **kw)
    common(); metal("Shell", [(0.30, (0.330, 0.190, 0.060)), (0.50, (0.520, 0.325, 0.110)), (0.70, (0.680, 0.455, 0.175))], 0.27, worn=(0.90, 0.70, 0.35), wear=0.7, scale=40, detail=4.0, grime=0.9, dirt=(0.040, 0.026, 0.010))
    leather("Grip", (0.030, 0.020, 0.016))
def axe_materials():
    """A boarding axe: a forge-black head with its edge ground bright, brass waves let into the cheeks, a scorched ash haft."""
    F = [(0.34, (0.046, 0.047, 0.050)), (0.47, (0.062, 0.063, 0.066)), (0.50, (0.084, 0.083, 0.082)), (0.66, (0.070, 0.070, 0.073))]
    kw = dict(worn=(0.42, 0.41, 0.40), detail=5.0, dirt=(0.018, 0.013, 0.010))
    metal("Forged", F, 0.44, wear=0.7, scale=62, warp=0.6, pits=0.9, decals=[("axe_waves", 'x', (0.0720, 0.4760), (0.0560, 0.0760), False)], inlay=(0.640, 0.420, 0.155), **kw)
    metal("Iron", F, 0.42, wear=0.8, scale=62, warp=0.6, pits=0.9, **kw)
    metal("Edge", [(0.30, (0.37, 0.37, 0.365)), (0.70, (0.56, 0.56, 0.55))], 0.24, wear=0.3, scale=60, worn=(0.7, 0.7, 0.69), dirt=(0.05, 0.04, 0.03), pits=0.25)
    common(); ash("Ash"); leather("Leather", (0.078, 0.034, 0.017)); leather("Cord", (0.040, 0.026, 0.016), 900)
def leather(name, colour, grain=420):
    """Worn leather (or, with a finer grain, tarred cord): creased, dull, polished paler along its edges."""
    nt = _new(name); c = lambda k: tuple(v * k for v in colour)
    skin = _noise(nt, grain, detail=2.0, warp=0.6); col = _ramp(nt, _noise(nt, 60, detail=4.0), [(0.30, c(0.55)), (0.52, c(1.0)), (0.72, c(1.7))])
    col = mix(nt, col, (*c(0.35), 1), remap(nt, skin, 0.46, 0.34)); rub = math2(nt, 'MULTIPLY', edges(nt, 0.0010, 0.02, 0.09), 0.6)
    col = mix(nt, col, (*c(3.2), 1), rub); inside = corners(nt, 0.003); col = mix(nt, col, (*c(0.2), 1), math2(nt, 'MULTIPLY', inside, 0.8))
    CHAN[name] = (nt, col, 0.0, remap(nt, skin, 0.3, 0.7, 0.66, 0.48)); HEIGHT[name] = _f(nt, 'MULTIPLY', skin, 0.00012)
def ash(name):
    """Pale ash, scorched and waxed: honey in the middle of the haft, black where the flame ran (y = up the haft)."""
    nt = _new(name); lay = lambda k: (1, k, 1)
    rings = _noise(nt, 150, lay(0.030), 2.0, 0.5, 3.0); col = _ramp(nt, rings, [(0.36, (0.150, 0.062, 0.021)), (0.47, (0.330, 0.165, 0.062)), (0.62, (0.450, 0.255, 0.105))])
    y = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(N(nt, "ShaderNodeTexCoord").outputs["Object"], y.inputs[0])
    far = _f(nt, 'ABSOLUTE', _f(nt, 'SUBTRACT', y.outputs[1], 0.135)); lick = _f(nt, 'ADD', far, _f(nt, 'MULTIPLY', _f(nt, 'SUBTRACT', _noise(nt, 70, lay(0.16), 3.0, 1.0, 6.0), 0.5), 0.16))
    burn = remap(nt, lick, 0.022, 0.075); col = mix(nt, col, (0.120, 0.042, 0.014, 1), remap(nt, lick, 0.0, 0.040, 0.0, 0.7)); col = mix(nt, col, (0.014, 0.010, 0.008, 1), math2(nt, 'MULTIPLY', burn, 0.94))
    pore = remap(nt, _noise(nt, 800, lay(0.03), 0.0, 0.0, 5.0), 0.36, 0.22); col = mix(nt, col, (0.030, 0.014, 0.007, 1), math2(nt, 'MULTIPLY', pore, 0.6))
    mark = decal(nt, "axe_brand", 'x', (0.0, 0.1370), (0.0200, 0.0640), False); col = mix(nt, col, (0.016, 0.009, 0.006, 1), math2(nt, 'MULTIPLY', mark, 0.92))
    inside = corners(nt, 0.004); col = mix(nt, col, (0.012, 0.008, 0.006, 1), math2(nt, 'MULTIPLY', inside, 0.6))
    CHAN[name] = (nt, col, 0.0, mix(nt, 0.36, 0.52, burn, 'FLOAT')); HEIGHT[name] = _f(nt, 'ADD', _f(nt, 'MULTIPLY', pore, -0.00006), _f(nt, 'ADD', _f(nt, 'MULTIPLY', mark, -0.0003), _f(nt, 'MULTIPLY', _f(nt, 'MULTIPLY', rings, burn), 0.0004)))

def slot(x, y, z, half, turn, r=0.00042):
    """A screwdriver slot across a screw head."""
    c, d = half * math.cos(math.radians(turn)), half * math.sin(math.radians(turn)); return bar([(x, y - c, z - d), (x, y + c, z + d)], r, "Bore", 1, smooth=False)
def screw(s, b, y, z, r, mat="Bright", turn=30, high=0.0010):
    """A domed screw head on the side facing s (-1 left, 1 right), its seat at x = b."""
    return [turned([(s * (b - 0.003), r), (s * (b + high * 0.55), r), (s * (b + high), r * 0.72)], mat, y=y, at=z, axis='x', seg=20), slot(s * (b + high * 0.97), y, z, r * 0.66, turn, min(0.00042, r * 0.16))]

# ============ Bake, export, preview ============
def _line_up(o):
    """Turns each piece of the picture so the gun's length (or its height, on end faces) runs straight along the pixels: grain,
    rings and scratches at a slant came out as zigzags."""
    from bpy_extras.mesh_utils import mesh_linked_uv_islands
    me = o.data; uv = me.uv_layers.active.data
    for island in mesh_linked_uv_islands(me):
        loops = [l for f in island for l in me.polygons[f].loop_indices]
        q = np.array([uv[l].uv for l in loops]); at = np.array([me.vertices[me.loops[l].vertex_index].co for l in loops]); mid = q.mean(0)
        fit, *_ = np.linalg.lstsq(np.c_[q - mid, np.ones(len(q))], at, rcond=None)       # how x, y, z change across the picture
        pull = np.hypot(fit[0], fit[1]); k = 2 if pull[2] > 0.5 * pull.max() else int(np.argmax(pull))
        a = -math.atan2(fit[1][k], fit[0][k]); c, d = math.cos(a), math.sin(a)
        for l, (u, v) in zip(loops, q - mid): uv[l].uv = (mid[0] + u * c - v * d, mid[1] + u * d + v * c)

def unwrap(objs, size=2048, room={}):   # room: material -> how much more (or less) of the picture it gets
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
        while o.data.uv_layers: o.data.uv_layers.remove(o.data.uv_layers[0])
        o.data.uv_layers.new(name="UVMap")
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.0, scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale()
    # Insides of barrels and chambers are plain black: next to no room for them, more for what you see.
    bpy.ops.object.mode_set(mode='OBJECT')
    for o in objs:
        _line_up(o)
        dark = [i for i, m in enumerate(o.data.materials) if m.name == "Bore"]
        uv = o.data.uv_layers.active.data
        for f in o.data.polygons:
            if f.material_index in dark:
                for l in f.loop_indices: uv[l].uv = uv[l].uv * 0.1
            else:
                k = room.get(o.data.materials[f.material_index].name, 1.0)
                if k != 1.0:
                    for l in f.loop_indices: uv[l].uv = uv[l].uv * k
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(margin_method='FRACTION', margin=8 / size, rotate=True, rotate_method='CARDINAL')   # wider than the bake's own margin, or parts paint over each other
    bpy.ops.object.mode_set(mode='OBJECT')

def bake(objs, folder, name, size=2048, samples=24):
    s = bpy.context.scene
    s.render.bake.margin = 3
    others = [o for o in bpy.data.objects if o not in objs and not o.hide_render]
    for o in others: o.hide_render = True   # nothing else around to shade them
    used = {m.name for o in objs for m in o.data.materials}
    def one(channel, colour):
        s.cycles.samples = samples if colour else max(4, samples // 2)   # enough to smooth the edges of thin lines
        img = bpy.data.images.new(f"{name}_{channel}", size, size, float_buffer=False)
        img.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
        for k in used:
            nt, col, metal, rough = CHAN[k]
            val = {0: col, 1: metal, 2: rough}[channel]
            em = N(nt, "ShaderNodeEmission")
            if colour: put(nt, val, em.inputs["Color"])
            elif isinstance(val, bpy.types.NodeSocket): nt.links.new(val, em.inputs["Color"])
            else: em.inputs["Color"].default_value = (val, val, val, 1)
            out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'); nt.links.new(em.outputs[0], out.inputs["Surface"])
            t = N(nt, "ShaderNodeTexImage"); t.image = img; nt.nodes.active = t
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.bake(type='EMIT')
        return img
    base, metal, rough = one(0, True), one(1, False), one(2, False)
    bumps = None
    if any(k in HEIGHT for k in used):
        bumps = bpy.data.images.new(f"{name}_Normal", size, size); bumps.colorspace_settings.name = 'Non-Color'; s.cycles.samples = 16
        for k in used:
            nt = CHAN[k][0]; bs = N(nt, "ShaderNodeBsdfPrincipled")
            if k in HEIGHT:
                b = N(nt, "ShaderNodeBump", Strength=1.0, Distance=1.0); put(nt, HEIGHT[k], b.inputs["Height"]); nt.links.new(b.outputs[0], bs.inputs["Normal"])
            out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'); nt.links.new(bs.outputs[0], out.inputs["Surface"])
            t = N(nt, "ShaderNodeTexImage"); t.image = bumps; nt.nodes.active = t
        bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
        bumps.filepath_raw = os.path.join(folder, f"{name}_Normal.png"); bumps.file_format = 'PNG'; bumps.save()
    a, b = np.empty(size * size * 4, np.float32), np.empty(size * size * 4, np.float32)
    metal.pixels.foreach_get(a); rough.pixels.foreach_get(b); a, b = a.reshape(-1, 4), b.reshape(-1, 4)
    ms = np.stack([a[:, 0], a[:, 0], a[:, 0], 1 - b[:, 0]], 1)
    packed = bpy.data.images.new(f"{name}_MS", size, size, alpha=True); packed.colorspace_settings.name = 'Non-Color'
    packed.alpha_mode = 'CHANNEL_PACKED'; packed.pixels.foreach_set(ms.ravel().astype(np.float32))
    for img, f in ((base, "BaseColor"), (packed, "MetallicSmoothness")):
        img.filepath_raw = os.path.join(folder, f"{name}_{f}.png"); img.file_format = 'PNG'; img.save()
    for o in others: o.hide_render = False
    # From here on one plain material with the baked pictures: what Unity will show.
    m = bpy.data.materials.new(name + "_Mat"); m.use_nodes = True; nt = m.node_tree; bs = nt.nodes["Principled BSDF"]
    for img, sock in ((base, "Base Color"), (metal, "Metallic"), (rough, "Roughness")):
        t = N(nt, "ShaderNodeTexImage"); t.image = img; nt.links.new(t.outputs[0], bs.inputs[sock]); img.pack()
    if bumps:
        t = N(nt, "ShaderNodeTexImage"); t.image = bumps; bumps.pack(); n = N(nt, "ShaderNodeNormalMap"); nt.links.new(t.outputs[0], n.inputs["Color"]); nt.links.new(n.outputs[0], bs.inputs["Normal"])
    for o in objs:
        o.data.materials.clear(); o.data.materials.append(m)
        o.data.polygons.foreach_set("material_index", [0] * len(o.data.polygons))

def export(objs, path):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'EMPTY'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_anim=False,
                             mesh_smooth_type='FACE', use_triangles=True, path_mode='STRIP')
    print("TRIS", sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons))

def outdoors():
    """After studio(): a bright sky above and dark ground below for metal to reflect (a plain grey room makes it look like plastic)."""
    nt = bpy.context.scene.world.node_tree; bg = nt.nodes["Background"]
    sep = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(N(nt, "ShaderNodeTexCoord").outputs["Generated"], sep.inputs[0])
    sky = _ramp(nt, remap(nt, sep.outputs[2], -1.0, 1.0), [(0.0, (0.05, 0.04, 0.03)), (0.46, (0.16, 0.13, 0.10)), (0.52, (0.75, 0.78, 0.80)), (0.75, (0.45, 0.58, 0.75)), (1.0, (0.95, 0.97, 1.0))])
    nt.links.new(mix(nt, sky, (0.42, 0.48, 0.52, 1), N(nt, "ShaderNodeLightPath").outputs["Is Camera Ray"]), bg.inputs[0]); bg.inputs[1].default_value = 1.0

def studio():
    s = bpy.context.scene
    w = bpy.data.worlds.new("Studio"); s.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.5, 0.56, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.7
    for at, power, size, col in (((0.35, 0.6, 0.3), 9, 0.35, (1, 0.9, 0.76)), ((-0.6, 0.3, 0.1), 5, 0.5, (0.8, 0.92, 1)), ((0.1, 0.4, -0.6), 5, 0.2, (1, 1, 1))):
        l = bpy.data.lights.new("Light", 'AREA'); l.energy, l.size, l.color = power, size, col
        o = bpy.data.objects.new("Light", l); s.collection.objects.link(o); o.location = P(*at)
        o.rotation_euler = (P(0, 0.03, 0.05) - o.location).to_track_quat('-Z', 'Y').to_euler()
    s.view_settings.view_transform = 'AgX'

def shot(path, eye, target, lens=70, res=(1100, 750), samples=48):
    s = bpy.context.scene
    cam = bpy.data.objects.get("Cam")
    if cam is None: cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); s.collection.objects.link(cam)
    cam.data.lens = lens; cam.data.clip_start = 0.005
    cam.location = P(*eye); cam.rotation_euler = (P(*target) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    s.camera = cam; s.render.resolution_x, s.render.resolution_y = res; s.cycles.samples = samples; s.cycles.use_denoising = True
    s.render.filepath = path; bpy.ops.render.render(write_still=True)

# ============ Rounded wooden parts (stocks, grips, fore-ends) and the cue sheet ============
def _oval(a, b, n, e):
    r = []
    for i in range(n):
        t = i * 2 * math.pi / n; c, s = math.cos(t), math.sin(t)
        r.append((a * math.copysign(abs(c) ** (2 / e), c), b * math.copysign(abs(s) ** (2 / e), s)))
    return r
def along_z(rings, mat, n=18, e=2.4, bevel=0.0):
    """Rounded cross-sections one behind the other: [(z, middle y, half height, half width)...]."""
    return loft([[P(x, y + v, z) for v, x in _oval(h, w, n, e)] for z, y, h, w in rings], mat, bevel)
def along_y(rings, mat, n=18, e=2.4, bevel=0.0):
    """Rounded cross-sections one above the other: [(y, middle z, half depth, half width)...]."""
    return loft([[P(x, y, z + v) for v, x in _oval(d, w, n, e)] for y, z, d, w in rings], mat, bevel)

def smooth(points, steps=3):
    """A flowing curve through the points (any numbers per point), with steps pieces between each two."""
    p = [np.array(q, float) for q in points]; p = [2 * p[0] - p[1]] + p + [2 * p[-1] - p[-2]]; out = []
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1:i + 3]
        for k in range(steps):
            t = k / steps
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [p[-2]]
def limb(points, mat, n=12, e=3.0, steps=3, bevel=0.0):
    """A curved, tapering arm (hammers, triggers, levers): [(x, y, z, half depth, half width across x)...]."""
    p = smooth(points, steps); rings = []
    for i, (x, y, z, a, b) in enumerate(p):
        u, v = p[max(i - 1, 0)], p[min(i + 1, len(p) - 1)]
        d = Vector((v[1] - u[1], v[2] - u[2])).normalized()       # which way it runs, seen from the side (y, z)
        rings.append([P(x + s, y - d[1] * r, z + d[0] * r) for r, s in _oval(a, b, n, e)])
    return loft(rings, mat, bevel)
def stock(slices, mat, n=26, steps=4):
    """One flowing piece of wood: slices from its top edge to its bottom edge, fanning round a curved grip:
    [(top z, top y, bottom z, bottom y, half width, how square: 2 = oval, 4 = boxy)...]."""
    rings = []
    for tz, ty, bz, by, w, e in smooth(slices, steps):
        cz, cy, hz, hy = (tz + bz) / 2, (ty + by) / 2, (tz - bz) / 2, (ty - by) / 2
        rings.append([P(s * w, cy + hy * v, cz + hz * v) for v, s in _oval(1, 1, n, e)])
    return loft(rings, mat)

def ground_blade(ys, ring, mats):
    """A blade standing along y. ring(y) = its strips from the back to the edge on one side, each a list of (z, half thickness);
    mats: the material name of each strip. Every strip is its own piece, so the lines between them stay crisp."""
    bm = bmesh.new(); R = [ring(y) for y in ys]; names = list(dict.fromkeys(mats))
    def sheet(rows, mat):
        vs = [[bm.verts.new(p) for p in r] for r in rows]
        for a, b in zip(vs, vs[1:]):
            for i in range(len(a) - 1): bm.faces.new([a[i], a[i + 1], b[i + 1], b[i]]).material_index = names.index(mat)
    for s in (1, -1):
        for k, m in enumerate(mats): sheet([[P(s * h, y, z) for z, h in (r[k] if s > 0 else r[k][::-1])] for y, r in zip(ys, R)], m)
    sheet([[P(-r[0][0][1], y, r[0][0][0]), P(r[0][0][1], y, r[0][0][0])] for y, r in zip(ys, R)], mats[0])
    sheet([[P(r[-1][-1][1], y, r[-1][-1][0]), P(-r[-1][-1][1], y, r[-1][-1][0])] for y, r in zip(ys, R)], mats[-1])
    me = bpy.data.meshes.new("part"); bm.normal_update(); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("part", me); bpy.context.scene.collection.objects.link(o)
    for m in names: me.materials.append(MATS[m])
    return o
def follow(line, y, steps=8):
    """How far across a flowing line [(y, z)...] is at this height."""
    pts = smooth(line, steps)
    for a, b in zip(pts, pts[1:]):
        if y <= b[0]: return a[1] + (b[1] - a[1]) * max(0.0, min(1.0, (y - a[0]) / (b[0] - a[0] + 1e-9)))
    return pts[-1][1]

def cue_sheet(path, name, cues, inspect_cues, footer):
    """Every moment that has, or needs, a sound or effect: markers on this .blend's timeline, and a list in <name>_cues.md.
    cues / inspect_cues: (seconds, "SFX" or "VFX", what, when in the game, where it stands)."""
    s = bpy.context.scene
    f = lambda t: round(1 + 60 * t)
    for t, kind, what, _, _ in cues: s.timeline_markers.new(f"{kind}: {what}", frame=f(t))
    head = "| Frame | Kind | What | When in the game | Status |\n|---|---|---|---|---|\n"
    rows = lambda cs: "".join(f"| {f(t)} | {k} | {what} | {when} | {status} |\n" for t, k, what, when, status in sorted(cs))
    with open(path, "w", encoding="utf-8", newline="\n") as o:
        o.write(f"# {name}: where sounds and effects go\n\nWritten by its build script in `ArtSource/Tools` (edit CUES there). Each line is also a marker on the timeline "
                f"in `{name}.blend` (60 frames = 1 second, the game's own speed).\n\n{head}{rows(cues)}\n{footer}\n")
        o.write(f"\n## Pull-out and inspect (F)\n\nMarkers on the timeline in `{name}_Inspect.blend` (`preview_inspect.py`).\n\n{head}{rows(inspect_cues)}")
