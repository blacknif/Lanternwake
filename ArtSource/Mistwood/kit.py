# Lanternwake - Mistwood/kit.py
# The shared tools behind Mistwood's models: painted materials (all seen through one fog), and small shape helpers that
# lay the textures on at true size, so a plank is as wide on a shed as on the hall.
import bpy, bmesh, math, os, random, json
from mathutils import Vector, Matrix, noise
HERE = os.path.dirname(os.path.abspath(__file__)); TEX = os.path.join(HERE, "Unity", "Textures"); CELL = json.load(open(os.path.join(TEX, "foliage.json")))
SUN = Vector((-0.62, -0.50, 0.42)).normalized()                                                         # where the sun stands
def image(n, data=False):
    i = bpy.data.images.load(os.path.join(TEX, n), check_existing=True)
    if data: i.colorspace_settings.name = 'Non-Color'
    return i
class Net:
    """Shorter names for wiring shader nodes."""
    def __init__(s, tree): s.t = tree
    def n(s, kind, **k):
        q = s.t.nodes.new("ShaderNode" + kind)
        for a, v in k.items(): setattr(q, a, v)
        return q
    def put(s, sock, v):
        if isinstance(v, bpy.types.NodeSocket): s.t.links.new(v, sock)
        else: sock.default_value = v
    def math(s, op, *a, clamp=False):
        q = s.n("Math", operation=op, use_clamp=clamp); [s.put(q.inputs[i], v) for i, v in enumerate(a)]; return q.outputs[0]
    def vec(s, op, *a): q = s.n("VectorMath", operation=op); [s.put(q.inputs[3] if op == 'SCALE' and i == 1 else q.inputs[i], v) for i, v in enumerate(a)]; return q.outputs["Value" if op in ('DOT_PRODUCT', 'LENGTH') else "Vector"]
    def mix(s, f, a, b, how='MIX'): q = s.n("MixRGB", blend_type=how); [s.put(q.inputs[i], v) for i, v in enumerate((f, a, b))]; return q.outputs[0]
    def step(s, v, lo, hi): q = s.n("MapRange", interpolation_type='SMOOTHSTEP'); s.put(q.inputs[0], v); q.inputs[1].default_value = lo; q.inputs[2].default_value = hi; return q.outputs[0]
    def tex(s, name, uv, data=False, box=False, wrap='REPEAT'): q = s.n("TexImage", image=image(name, data) if isinstance(name, str) else name, extension=wrap); q.projection = 'BOX' if box else 'FLAT'; q.projection_blend = 0.3 if box else 0; s.put(q.inputs[0], uv); return q
    def noise(s, uv, scale, detail=3): q = s.n("TexNoise"); q.inputs["Scale"].default_value = scale; q.inputs["Detail"].default_value = detail; s.put(q.inputs["Vector"], uv); return q.outputs[0]

FOG = (0.40, 0.50, 0.47)
def fog_group():
    """Mixes any surface into the mist: thicker with distance and low down in the hollows, and warmer towards the sun."""
    g = bpy.data.node_groups.new("Fog", "ShaderNodeTree"); g.interface.new_socket("In", in_out='INPUT', socket_type='NodeSocketShader'); g.interface.new_socket("Out", in_out='OUTPUT', socket_type='NodeSocketShader'); w = Net(g); i, o = g.nodes.new("NodeGroupInput"), g.nodes.new("NodeGroupOutput"); geo = w.n("NewGeometry"); sep = w.n("SeparateXYZ"); w.put(sep.inputs[0], geo.outputs["Position"])
    low = w.math('EXPONENT', w.math('MULTIPLY', w.math('MAXIMUM', sep.outputs[2], 0.0), -1 / 30)); dens = w.n("Value"); dens.name = "Density"; dens.outputs[0].default_value = 0.0022
    d = w.math('MULTIPLY', w.n("CameraData").outputs["View Distance"], w.math('MULTIPLY', dens.outputs[0], w.math('ADD', 0.35, low))); f = w.math('MINIMUM', w.math('SUBTRACT', 1.0, w.math('EXPONENT', w.math('MULTIPLY', d, -1.0))), 0.97)
    to = w.math('POWER', w.math('MAXIMUM', w.vec('DOT_PRODUCT', geo.outputs["Incoming"], tuple(-SUN)), 0.0), 7.0); col = w.n("RGB"); col.name = "Colour"; col.outputs[0].default_value = (*FOG, 1); warm = w.n("RGB"); warm.name = "Warm"; warm.outputs[0].default_value = (0.95, 0.74, 0.50, 1)
    e = w.n("Emission"); w.put(e.inputs[0], w.mix(w.math('MULTIPLY', to, 0.6), col.outputs[0], warm.outputs[0])); mx = w.n("MixShader"); w.put(mx.inputs[0], w.math('MULTIPLY', f, w.n("LightPath").outputs["Is Camera Ray"])); w.put(mx.inputs[1], i.outputs[0]); w.put(mx.inputs[2], e.outputs[0]); w.put(o.inputs[0], mx.outputs[0]); return g
GROUP = fog_group(); MATS = {}; GRAIN = {"Plank", "OldWood", "Tarred"}
def finish(w, m, shader, alpha=None):
    f = w.n("Group", node_tree=GROUP); w.put(f.inputs[0], shader); out = f.outputs[0]
    if alpha is not None: q = w.n("MixShader"); w.put(q.inputs[0], alpha); w.put(q.inputs[1], w.n("BsdfTransparent").outputs[0]); w.put(q.inputs[2], out); out = q.outputs[0]
    w.put(m.node_tree.nodes["Material Output"].inputs[0], out)
def mat(name, colour, rough=0.85, glow=0, vary=0.0, metal=0, tex=None, size=2.0, tint=True, moss=0.0, climb=0.0, bump=0.9):
    """tex = painted texture, size = metres it covers, tint = colour it (paint) or keep its own colour; moss = how much gathers on top; climb = how high it climbs from the ground."""
    m = MATS[name] = bpy.data.materials.new(name); m.use_nodes = True; w = Net(m.node_tree); b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal; c = (*colour, 1); m["tex"], m["size"], m["tint"], m["colour"], m["moss"], m["climb"], m["vary"], m["glow"] = tex or "", size, int(tint), list(colour), moss, climb, vary, float(glow)
    if tex:
        uv = w.vec('SCALE', w.n("UVMap").outputs[0], 1 / size); t = w.tex(tex + "_BaseColor.jpg", uv).outputs[0]; k = 1 / 0.668 if tint else 1.0
        if tint: g = w.n("Gamma"); g.inputs[1].default_value = .55; w.put(g.inputs[0], t); t = g.outputs[0]       # paint evens the wood out
        c = w.mix(1.0, t, tuple(v * k for v in colour) + (1,), 'MULTIPLY'); nm = w.n("NormalMap"); nm.inputs[0].default_value = bump; w.put(nm.inputs[1], w.tex(tex + "_Normal.png", uv, True).outputs[0]); w.put(b.inputs["Normal"], nm.outputs[0])
    if vary: r = w.n("MapRange"); w.put(r.inputs[0], w.n("ObjectInfo").outputs["Random"]); r.inputs[3].default_value = 1 - vary; r.inputs[4].default_value = 1 + vary; q = w.n("HueSaturation"); w.put(q.inputs["Color"], c); w.put(q.inputs["Value"], r.outputs[0]); c = q.outputs[0]
    if moss or climb:
        geo = w.n("NewGeometry"); sep = w.n("SeparateXYZ"); w.put(sep.inputs[0], geo.outputs["Normal"]); oz = w.n("SeparateXYZ"); w.put(oz.inputs[0], w.n("TexCoord").outputs["Object"]); nz = w.noise(geo.outputs["Position"], 1.3, 4); a = w.math('ADD', w.math('MULTIPLY', sep.outputs[2], moss), w.math('MULTIPLY', w.math('SUBTRACT', nz, 0.5), 1.5))
        if climb: a = w.math('ADD', a, w.math('MULTIPLY', w.math('SUBTRACT', 1.0, w.math('DIVIDE', oz.outputs[2], climb), clamp=True), 0.75))
        c = w.mix(w.step(a, 0.36, 0.62), c, w.mix(1.0, w.tex("Moss_BaseColor.jpg", w.vec('SCALE', w.n("UVMap").outputs[0], 0.5)).outputs[0], (1.05, 1.0, 0.85, 1), 'MULTIPLY'))
    w.put(b.inputs["Base Color"], c)
    if glow: b.inputs["Emission Color"].default_value = (*colour, 1); b.inputs["Emission Strength"].default_value = glow
    finish(w, m, b.outputs[0]); return m
def leafy(name, tint, vary, ground=None):
    """Cut-out plants from the foliage sheet. They glow a little with the light behind them, and grasses take the ground's colour at the root so they melt into it."""
    m = MATS[name] = bpy.data.materials.new(name); m.use_nodes = True; w = Net(m.node_tree); m.node_tree.nodes.remove(m.node_tree.nodes["Principled BSDF"]); t = w.tex("Foliage_BaseColor.png", w.n("UVMap").outputs[0]); c = w.mix(1.0, t.outputs[0], (*tint, 1), 'MULTIPLY'); m["tex"], m["tint"], m["colour"], m["vary"] = "Foliage", 1, list(tint), vary
    r = w.n("ObjectInfo").outputs["Random"]; v = w.n("MapRange"); w.put(v.inputs[0], r); v.inputs[3].default_value = 1 - vary; v.inputs[4].default_value = 1 + vary; hu = w.n("MapRange"); w.put(hu.inputs[0], w.math('FRACT', w.math('MULTIPLY', r, 7.3))); hu.inputs[3].default_value = 0.485; hu.inputs[4].default_value = 0.512; q = w.n("HueSaturation"); w.put(q.inputs["Hue"], hu.outputs[0]); w.put(q.inputs["Value"], v.outputs[0]); w.put(q.inputs["Color"], c); c = q.outputs[0]; tip = w.n("Attribute", attribute_name="Tip").outputs["Fac"]
    if ground: p = w.vec('ADD', w.vec('SCALE', w.n("NewGeometry").outputs["Position"], 1 / 1024), (0.5, 0.5, 0)); c = w.mix(w.step(tip, 0.0, 0.8), w.mix(1.0, w.tex(ground, p, wrap='EXTEND').outputs[0], (0.9, 0.9, 0.9, 1), 'MULTIPLY'), c)
    n = w.n("VectorTransform", vector_type='NORMAL', convert_from='OBJECT', convert_to='WORLD'); w.put(n.inputs[0], w.n("Attribute", attribute_name="Puff").outputs["Vector"]); d, tr, mx = w.n("BsdfDiffuse"), w.n("BsdfTranslucent"), w.n("MixShader"); w.put(d.inputs[0], c); w.put(tr.inputs[0], w.mix(1.0, c, (1.25, 1.2, 0.7, 1), 'MULTIPLY')); [w.put(x.inputs["Normal"], n.outputs[0]) for x in (d, tr)]; mx.inputs[0].default_value = 0.32; w.put(mx.inputs[1], d.outputs[0]); w.put(mx.inputs[2], tr.outputs[0])
    finish(w, m, mx.outputs[0], w.math('GREATER_THAN', t.outputs[1], 0.45)); return m
W1 = (1.0, 1.0, 1.0)
for n, c, k in (("Bark", W1, dict(tex="BarkSpruce", size=1.8, tint=False, vary=.15)), ("MossBark", (.95, .97, .92), dict(tex="BarkSpruce", size=1.8, tint=False, climb=7.0, moss=.5, vary=.15)), ("BirchBark", W1, dict(tex="BarkBirch", size=1.6, tint=False, climb=1.6, vary=.08)), ("DeadWood", (1.05, 1.0, .92), dict(tex="OldWood", size=1.6, tint=False, climb=4.0, moss=.7, vary=.12)),
                ("Rock", W1, dict(tex="Boulder", size=2.6, tint=False, moss=.85, vary=.12)), ("Moss", W1, dict(tex="Moss", size=2.0, tint=False, vary=.15)), ("Stone", W1, dict(tex="Footing", size=2.2, tint=False, moss=.35, vary=.08)), ("Carved", (.92, .95, .93), dict(tex="Cliff", size=3.0, tint=False, moss=.6, climb=1.6, vary=.08)),
                ("Tar", (.052, .043, .037), dict(tex="Boards", size=2.6, vary=.25)), ("Tarred", (.60, .50, .42), dict(tex="OldWood", size=1.8, tint=False, vary=.15)), ("Plank", (1.05, .84, .62), dict(tex="OldWood", size=1.8, tint=False, vary=.15)), ("OldWood", (1.0, .97, .92), dict(tex="OldWood", size=1.8, tint=False, moss=.25, vary=.12)), ("Logs", (.155, .098, .060), dict(tex="Boards", size=2.6, vary=.2)),
                ("Red", (.270, .052, .034), dict(tex="Battens", size=3.2, vary=.12)), ("Ochre", (.480, .285, .090), dict(tex="Boards", size=2.4, vary=.12)), ("Sage", (.190, .265, .205), dict(tex="Boards", size=2.4, vary=.12)), ("Cream", (.560, .520, .420), dict(tex="Boards", size=2.4, vary=.06)), ("Rust", (.330, .110, .050), dict(tex="Boards", size=2.4, vary=.12)), ("White", (.600, .585, .520), dict(vary=.05)),
                ("Turf", (.95, 1.0, .80), dict(tex="Meadow", size=2.2, tint=False, vary=.15)), ("Shingle", (1.15, 1.10, 1.05), dict(tex="Shingle", size=2.4, tint=False, moss=.42, vary=.15)), ("Thatch", (.95, .88, .74), dict(tex="Moor", size=1.6, tint=False, vary=.1)),
                ("Glass", (1.0, .56, .17), dict(glow=3.0)), ("Lamp", (1.0, .52, .14), dict(glow=26)), ("Iron", (.030, .032, .035), dict(rough=.5)), ("Cap", (.330, .085, .045), {}), ("GlowCap", (.20, .85, .72), dict(glow=3.0)), ("Rope", (.260, .205, .130), {}), ("Fish", (.300, .270, .215), dict(vary=.1)), ("Blue", (.060, .120, .170), dict(vary=.1)), ("Green", (.045, .130, .085), dict(vary=.1))): mat(n, c, **k)

class Kit:
    """One model being built. Every shape keeps its material by name; textures are laid on in metres."""
    def __init__(s, name): s.name, s.bm, s.mats = name, bmesh.new(), []; s.uv = s.bm.loops.layers.uv.new("UVMap"); s.tip = s.bm.loops.layers.float.new("Tip"); s.puff = s.bm.verts.layers.float_vector.new("Puff"); s.own = s.bm.faces.layers.int.new("own")
    def m(s, n):
        if n not in s.mats: s.mats.append(n)
        return s.mats.index(n)
    def hull(s, rings, n, cap=True, smooth=False, wrap=None):
        """Skin over rings of points. wrap = metres round it: lays the texture round the shape without breaks (trunks)."""
        k = s.m(n); v = [[s.bm.verts.new(p) for p in r] for r in rings]; c = len(v[0]); up = 0
        for a, b in zip(v, v[1:]):
            step = (sum((q.co for q in b), Vector()) / c - sum((q.co for q in a), Vector()) / c).length
            for i in range(c):
                f = s.bm.faces.new([a[i], a[(i + 1) % c], b[(i + 1) % c], b[i]]); f.material_index = k; f.smooth = smooth
                if wrap: f[s.own] = 1; [setattr(l[s.uv], "uv", (q[0] * wrap / c, q[1])) for l, q in zip(f.loops, ((i, up), (i + 1, up), (i + 1, up + step), (i, up + step)))]
            up += step
        if cap: s.bm.faces.new(v[0][::-1]).material_index = k; s.bm.faces.new(v[-1]).material_index = k
    def box(s, c, d, n, turn=0, tilt=0, roll=0):
        R = Matrix.Rotation(turn, 3, 'Z') @ Matrix.Rotation(tilt, 3, 'X') @ Matrix.Rotation(roll, 3, 'Y'); c = Vector(c); q = [(-1, -1), (1, -1), (1, 1), (-1, 1)]; s.hull([[c + R @ Vector((x * d[0] / 2, y * d[1] / 2, z * d[2] / 2)) for x, y in q] for z in (-1, 1)], n)
    def ring(s, p, d, r, k, wob=0): u = d.orthogonal().normalized(); w = d.cross(u); return [p + (u * math.cos(t) + w * math.sin(t)) * r * (1 + random.uniform(-wob, wob)) for t in (i * 2 * math.pi / k for i in range(k))]
    def tube(s, a, b, r0, r1, n, k=6, wob=0): a, b = Vector(a), Vector(b); d = (b - a).normalized(); s.hull([s.ring(a, d, r0, k, wob), s.ring(b, d, r1, k, wob)], n, wrap=max(1, round(6.28 * r0 / .9)) * .9)
    def pole(s, pts, radii, n, k=8, wob=0.0):
        """A bending trunk or beam through several points."""
        P = [Vector(p) for p in pts]; s.hull([s.ring(p, ((P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized() * .001 + Vector((0, 0, 1))).normalized() if abs((P[-1] - P[0]).normalized().z) > .6 else (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized(), r, k, wob) for i, (p, r) in enumerate(zip(P, radii))], n, smooth=True, wrap=max(1, round(6.28 * radii[0] / 1.8)) * 1.8)
    def cone(s, at, r, tall, n, k=8, wob=0.0): at = Vector(at); s.hull([[at + Vector((math.cos(a) * r * q, math.sin(a) * r * q, z)) for a in (i * 2 * math.pi / k for i in range(k))] for q, z in ((1, 0), (.03, tall))], n)
    def blob(s, at, r, n, seed=0, flat=1.0, rough=0.28, sub=2):
        k = s.m(n); t = bmesh.ops.create_icosphere(s.bm, subdivisions=sub, radius=1)["verts"]
        for v in t: p = v.co.copy(); q = 1 + rough * noise.noise(p * 1.6 + Vector((seed * 7.3, seed, 0))); v.co = Vector(at) + Vector((p.x * r[0] * q, p.y * r[1] * q, p.z * r[2] * q * (flat if p.z < 0 else 1)))
        for f in {f for v in t for f in v.link_faces}: f.material_index = k; f.smooth = True
    def boulder(s, at, r, n, seed, cuts=13):
        """A stone broken along flat planes, like ice-split granite."""
        R = random.Random(seed); k = s.m(n); t = bmesh.ops.create_icosphere(s.bm, subdivisions=3, radius=1)["verts"]; C = [(Vector((R.gauss(0, 1), R.gauss(0, 1), R.gauss(0, .8))).normalized(), R.uniform(.62, .88)) for i in range(cuts)]
        for v in t:
            p = v.co * (1 + .10 * noise.noise(v.co * 2.2 + Vector((seed, 0, 0))))
            for c, d in C: p -= c * max(0, p.dot(c) - d)
            v.co = Vector(at) + Vector((p.x * r[0], p.y * r[1], p.z * r[2]))
        for f in {f for v in t for f in v.link_faces}: f.material_index = k
    def card(s, n, cell, spine, sides, fold=None, along="u", puff=None, tips=(0, 1), trim=(0, 1)):
        """A painted leaf from the foliage sheet: spine = points down its middle, sides = half its width at each, fold = how the edges bend away."""
        k = s.m(n); x0, y0, x1, y1 = CELL[cell]; F = Vector(fold or (0, 0, 0)); N = len(spine); cols = (-1, 0, 1) if fold else (-1, 1); V = [[s.bm.verts.new(Vector(p) + Vector(w) * c + (F if c else Vector())) for c in cols] for p, w in zip(spine, sides)]; T = [trim[0] + (trim[1] - trim[0]) * i / (N - 1) for i in range(N)]
        for i, r in enumerate(V):
            for v in r: v[s.puff] = Vector(puff(v.co) if callable(puff) else (puff or (0, 0, 1))).normalized()
        for i in range(N - 1):
            for j in range(len(cols) - 1):
                f = s.bm.faces.new([V[i][j], V[i][j + 1], V[i + 1][j + 1], V[i + 1][j]]); f.material_index = k; f[s.own] = 2; f.smooth = True
                for l, (a, b) in zip(f.loops, ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))): e = (cols[b] + 1) / 2; t = T[a]; l[s.uv].uv = (x0 + (x1 - x0) * t, y0 + (y1 - y0) * e) if along == "u" else (x0 + (x1 - x0) * e, y0 + (y1 - y0) * t); l[s.tip] = tips[0] + (tips[1] - tips[0]) * a / (N - 1)
    def done(s):
        solid = [f for f in s.bm.faces if f[s.own] != 2]; bmesh.ops.recalc_face_normals(s.bm, faces=solid); s.bm.normal_update()
        for f in solid:
            if f[s.own]: continue
            n = f.normal; u = Vector((1, 0, 0)) if abs(n.z) > .92 else Vector((0, 0, 1)).cross(n).normalized(); v = n.cross(u); P = [(l.vert.co.dot(u), l.vert.co.dot(v)) for l in f.loops]
            if s.mats[f.material_index] in GRAIN and max(p[0] for p in P) - min(p[0] for p in P) > max(p[1] for p in P) - min(p[1] for p in P): P = [(b, a) for a, b in P]      # wood grain runs the long way
            for l, p in zip(f.loops, P): l[s.uv].uv = p
        me = bpy.data.meshes.new(s.name); s.bm.verts.index_update(); s.bm.to_mesh(me); s.bm.free(); [me.materials.append(MATS[n]) for n in s.mats]; pf = [Vector(a.vector) for a in me.attributes["Puff"].data]
        if any(p.length > .5 for p in pf): N = [me.vertices[l.vertex_index].normal if p.use_smooth else p.normal for p in me.polygons for l in (me.loops[i] for i in p.loop_indices)]; me.normals_split_custom_set([pf[l.vertex_index] if pf[l.vertex_index].length > .5 else q for l, q in zip(me.loops, N)])    # puffed-out leaf normals: soft shading, for Unity too
        return me
MODELS = {}
def model(f): random.seed(f.__name__); k = Kit(f.__name__); f(k); MODELS[f.__name__] = k.done(); return f
