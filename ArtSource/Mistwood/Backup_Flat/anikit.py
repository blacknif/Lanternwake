# Lanternwake - Mistwood/anikit.py
# The anime look in one place: paint, grass, trees and the Copenhagen-style houses with their rooms. The test street and
# every town are built from this, so a change here changes them all. Importing it empties the open Blender scene.
import bpy, bmesh, sys, os, math, random
import numpy as np
from mathutils import Vector, Matrix, noise
HERE = os.path.dirname(os.path.abspath(__file__)); S = bpy.context.scene; sys.path.insert(0, HERE); from rooms import furnish
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
random.seed(4); AIR = (300, 1700, 0, .62) if os.environ.get('FAR') else (26, 190, 0, .72) if os.environ.get('NEAR') else (7, 120, 0, .90) if os.environ.get('MIST') else (45, 420, 0, .80); MATS = {}; UP = Vector((0, 0, 1)); SUN = Vector((-.55, -.62, .62)).normalized()
srgb = lambda s: tuple((c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4) for c in (int(s[i:i + 2], 16) / 255 for i in (0, 2, 4)))

# ---- Paint: every surface takes light in two soft steps, never a long smooth fade ----
class Net:
    def __init__(s, m): m.use_nodes = True; s.t = m.node_tree; s.t.nodes.clear(); s.out = s.n("OutputMaterial")
    def n(s, k, **a):
        q = s.t.nodes.new("ShaderNode" + k); [setattr(q, x, v) for x, v in a.items()]; return q
    def put(s, i, v):
        if isinstance(v, bpy.types.NodeSocket): s.t.links.new(v, i)
        else: i.default_value = (*v, 1) if i.type == 'RGBA' and len(v) == 3 else v
    def mix(s, f, a, b, how='MIX'): q = s.n("MixRGB", blend_type=how); [s.put(q.inputs[i], v) for i, v in enumerate((f, a, b))]; return q.outputs[0]
    def step(s, v, lo, hi, a=0, b=1): q = s.n("MapRange", interpolation_type='SMOOTHSTEP'); [s.put(q.inputs[i], x) for i, x in enumerate((v, lo, hi, a, b))]; return q.outputs[0]
    def noise(s, p, sc, d=2, vec=False): q = s.n("TexNoise"); s.put(q.inputs["Vector"], p); q.inputs["Scale"].default_value = sc; q.inputs["Detail"].default_value = d; return q.outputs[1 if vec else 0]
    def tex(s, name, size, p=None):
        q = s.n("TexImage", image=bpy.data.images.load(os.path.join(HERE, "Anime", name + ".png"), check_existing=True)); m = s.n("VectorMath", operation='SCALE'); s.put(m.inputs[0], p or s.n("UVMap").outputs[0]); m.inputs[3].default_value = 1 / size; s.put(q.inputs[0], m.outputs[0]); return q.outputs[0]
    def z(s, p): q = s.n("SeparateXYZ"); s.put(q.inputs[0], p); return q.outputs[2]
    def finish(s, c, normal=None, glow=None, size=.86, smooth=.14, thin=False):
        t = s.n("BsdfToon"); s.put(t.inputs[0], c); t.inputs[1].default_value = size; t.inputs[2].default_value = smooth
        if normal: s.put(t.inputs["Normal"], normal)
        r = t.outputs[0]
        if thin: c = s.mix(1, c, (.60, .60, .62), 'MULTIPLY')      # full sun on both sides is bright: keep the colour from washing out
        if thin:     # blades and leaves: lit the same from both sides, and never shaded by the leaf right next to them
            d, b, neg, add = s.n("BsdfDiffuse"), s.n("BsdfTranslucent"), s.n("VectorMath", operation='SCALE'), s.n("AddShader"); s.put(neg.inputs[0], normal); neg.inputs[3].default_value = -1; s.put(d.inputs[0], c); s.put(b.inputs[0], c); s.put(d.inputs["Normal"], normal); s.put(b.inputs["Normal"], neg.outputs[0]); s.put(add.inputs[0], d.outputs[0]); s.put(add.inputs[1], b.outputs[0]); lp = s.n("LightPath"); q = s.n("Math", operation='MULTIPLY'); s.put(q.inputs[0], lp.outputs["Is Shadow Ray"]); s.put(q.inputs[1], s.step(lp.outputs["Ray Length"], 3.2, 3.0)); mx = s.n("MixShader"); s.put(mx.inputs[0], q.outputs[0]); s.put(mx.inputs[1], add.outputs[0]); s.put(mx.inputs[2], s.n("BsdfTransparent").outputs[0]); r = mx.outputs[0]
        if glow: e = s.n("Emission"); s.put(e.inputs[0], c); e.inputs[1].default_value = glow; r = e.outputs[0]
        far = s.n("CameraData").outputs["View Distance"]; air = s.n("Emission"); s.put(air.inputs[0], srgb("c4d8d8" if os.environ.get("MIST") else "bfdcea")); q = s.n("MixShader"); s.put(q.inputs[0], s.step(far, *AIR)); s.put(q.inputs[1], r); s.put(q.inputs[2], air.outputs[0]); s.put(s.out.inputs[0], q.outputs[0])
def new(name): m = MATS[name] = bpy.data.materials.new(name); w = Net(m); return w, w.n("NewGeometry").outputs["Position"]
def paint(name, tex, size, colour="ffffff", ground=False, vary=0):
    w, p = new(name); c = w.mix(1, w.tex(tex, size), srgb(colour), 'MULTIPLY')
    if ground: c = w.mix(w.step(w.z(p), 0, 3.2, .55, 0), c, w.mix(1, c, srgb("a99bb5"), 'MULTIPLY'))      # walls darken gently towards the street
    w.finish(c)
WALLS = dict(Orange="e58a3c", Mustard="edbd52", Brick="c2503f", Sky="9cc4d6", Sage="9dbd94", Cream="f3e3bd", Rose="e2a39a")
for n, c in WALLS.items(): paint(n, "Plaster", 5, c, True)
for n, t, s, c in (("Floor", "Planks", 1.7, "ffffff"), ("Oak", "Wood", 1.2, "b98352"), ("OakLight", "Wood", 1.2, "d3a56f"), ("OakDark", "Wood", 1.2, "7d5238"), ("Linen", "Smooth", 2, "f6ecd8"), ("StoneIn", "Footing", 1.7, "f2e2d6"), ("StoneDark", "Rock", 2, "75707c"), ("IronIn", "Smooth", 2, "494f60"), ("Copper", "Smooth", 2, "d98a4e"), ("Clay", "Smooth", 2, "c9764a"), ("Leather", "Smooth", 2, "94583c"), ("Rope", "Smooth", 2, "cbb083"), ("Fish", "Smooth", 2, "9fb6c4"), ("Crust", "Smooth", 1, "c98443"), ("Bread", "Smooth", 1, "f0c987"), ("JarA", "Smooth", 1, "7fb8a4"), ("JarB", "Smooth", 1, "e0b050"), ("JarC", "Smooth", 1, "9a86c0"), ("PicSky", "Smooth", 2, "b5dbe6"), ("PicSea", "Smooth", 2, "5b93b0"), ("ClothRed", "Smooth", 2, "cf5a50"), ("ClothBlue", "Smooth", 2, "5583b0"), ("ClothGreen", "Smooth", 2, "659a6a"), ("ClothGold", "Smooth", 2, "e6b04f"), ("ClothPink", "Smooth", 2, "e59aa0"), ("ClothTeal", "Smooth", 2, "4f9a9a"),
                   ("WpBlue", "Smooth", 4, "c4dce4"), ("WpCream", "Smooth", 4, "f7e7c6"), ("WpGreen", "Smooth", 4, "cfe0c0"), ("WpRose", "Smooth", 4, "f3d3c6"), ("WpPlum", "Smooth", 4, "c9b7cc"), ("WpOchre", "Smooth", 4, "efcf95"), ("WpClay", "Smooth", 4, "e3b795"), ("Tiles", "Tiles", 2.2, "ffffff"), ("Slate", "TilesGrey", 2.2, "7d8ca6"), ("Stone", "Footing", 2.4, "ffffff"), ("Timber", "Wood", 2, "6b4636"), ("White", "Smooth", 3, "fbf7ec"), ("Door", "Wood", 1.6, "3f7d62"), ("DoorB", "Wood", 1.6, "3d6a8c"), ("Shutter", "Wood", 1.6, "b8586a"), ("Brickwork", "Smooth", 2, "a85343"), ("Iron", "Smooth", 2, "3c4150"), ("Bark", "Wood", 1.4, "8d6a53"), ("AwnA", "Smooth", 3, "f7efe0"), ("AwnB", "Smooth", 3, "d9604f"), ("Pot", "Smooth", 2, "b9653f"), ("PetalA", "Smooth", 2, "f39ab0"), ("PetalB", "Smooth", 2, "fff2a8"), ("Cobble", "Cobble", 3.4, "ffffff"), ("Kerb", "Rock", 3, "f0ece4"), ("Hill", "Grass", 40, "a8d0b4")): paint(n, t, s, c)
w, p = new("Glass"); w.finish(w.mix(w.step(w.noise(p, .55, 0), .44, .56), srgb("4d7894"), srgb("83b2c6")))
w, p = new("Lit"); w.finish(srgb("ffd68a"), glow=1.0)
w, p = new("Flame"); w.finish(srgb("ff9a45"), glow=1.3)
w, p = new("Pane"); e_ = w.n("Emission"); w.put(e_.inputs[0], w.mix(w.step(w.noise(p, .55, 0), .44, .56), srgb("4d7894"), srgb("9cc8d8"))); mx = w.n("MixShader"); mx.inputs[0].default_value = .30; w.put(mx.inputs[1], w.n("BsdfTransparent").outputs[0]); w.put(mx.inputs[2], e_.outputs[0]); w.put(w.out.inputs[0], mx.outputs[0])      # ground-floor glass you can look through
# Grass after trungduyng's anime grass guide: one bumpy "cloth" (soft clouds, cut to crisp edges) gives the field BOTH its
# light and its two greens; the shadow is a hard step, not a fade; a slow wave of darker green rolls across; dirt comes from a mask.
def field(w, p):
    """Returns the finished flat colour of the field at a spot. Ground and blades both use it, so they melt together."""
    def bump(dx, dy):
        o = w.n("VectorMath", operation='MULTIPLY_ADD'); w.put(o.inputs[0], p); o.inputs[1].default_value = (1, 1, 0); o.inputs[2].default_value = (dx, dy, 0); return w.step(w.noise(o.outputs[0], .30, 2), .34, .66)
    def sub(a, b, k): q = w.n("Math", operation='SUBTRACT'); w.put(q.inputs[0], a); w.put(q.inputs[1], b); m = w.n("Math", operation='MULTIPLY'); w.put(m.inputs[0], q.outputs[0]); m.inputs[1].default_value = k; return m.outputs[0]
    h0 = bump(0, 0); v = w.n("CombineXYZ"); w.put(v.inputs[0], sub(h0, bump(.25, 0), 4.2)); w.put(v.inputs[1], sub(h0, bump(0, .25), 4.2)); v.inputs[2].default_value = 1; nz = w.n("VectorMath", operation='NORMALIZE'); w.put(nz.inputs[0], v.outputs[0]); d = w.n("VectorMath", operation='DOT_PRODUCT'); w.put(d.inputs[0], nz.outputs[0]); d.inputs[1].default_value = tuple(SUN)
    c = w.mix(w.step(h0, .42, .60), srgb("7fc35a"), srgb("b9e069")); c = w.mix(w.step(d.outputs["Value"], .40, .47), w.mix(1, c, srgb("7fb79f"), 'MULTIPLY'), c)
    wv = w.n("TexWave", wave_type='BANDS', bands_direction='DIAGONAL'); w.put(wv.inputs[0], p); wv.inputs[1].default_value = .045; wv.inputs[2].default_value = 5; wv.inputs[3].default_value = 2; return w.mix(w.step(wv.outputs[1], .72, .92, 0, .30), c, w.mix(1, c, srgb("a5cf9c"), 'MULTIPLY'))
w, p = new("Lawn"); path = w.n("Attribute", attribute_name="Path").outputs["Fac"]; gr = w.mix(.18, field(w, p), w.tex("Grass", 5)); g_ = w.mix(path, gr, w.tex("Dirt", 5)); g_ = w.mix(w.n("Attribute", attribute_name="Crag").outputs["Fac"], g_, w.tex("Rock", 9)); g_ = w.mix(w.n("Attribute", attribute_name="Paved").outputs["Fac"], g_, w.tex("Cobble", 3.4)); w.finish(w.mix(1, g_, (.86, .86, .86), 'MULTIPLY'))
w, p = new("Blade"); tip = w.n("Attribute", attribute_name="Tip").outputs["Fac"]; c = field(w, p); c = w.mix(w.step(tip, .0, .75), w.mix(1, c, srgb("dcecd8"), 'MULTIPLY'), w.mix(.20, c, srgb("f0f59a"))); up = w.n("CombineXYZ"); up.inputs[2].default_value = 1; w.finish(c, up.outputs[0], thin=True)
def leaves(n, dark, mid, light):
    w, p = new(n); g = w.n("Attribute", attribute_name="Puff").outputs["Vector"]; h_ = w.n("VectorMath", operation='DOT_PRODUCT'); w.put(h_.inputs[0], g); h_.inputs[1].default_value = tuple(SUN); v = w.n("Math", operation='ADD'); w.put(v.inputs[0], h_.outputs["Value"]); k = w.n("Math", operation='MULTIPLY'); w.put(k.inputs[0], w.noise(p, 1.3, 1)); k.inputs[1].default_value = .7; w.put(v.inputs[1], k.outputs[0]); v = v.outputs[0]; c = w.mix(w.step(v, .18, .34), srgb(dark), srgb(mid)); w.finish(w.mix(w.step(v, .78, .96), c, srgb(light)), g, thin=True)
leaves("Leaf", "4c9463", "7cc05a", "c6e66c"); leaves("LeafB", "b5596f", "ee93a4", "ffcbd0"); leaves("Needle", "2f6b58", "4a9463", "86bf6a"); leaves("Bush", "37764f", "5c9c4d", "9ac653")

# ---- Shapes ----
class M:
    def __init__(s): s.v, s.f, s.u, s.m, s.names, s.tip, s.puff = [], [], [], [], [], [], []
    def face(s, pts, mat, uv, tip=None, puff=None):
        i = len(s.v); s.v += [tuple(p) for p in pts]; s.f.append(tuple(range(i, i + len(pts)))); s.u += uv; s.tip += tip or [0] * len(pts); s.puff += [tuple(puff or UP)] * len(pts)
        if mat not in s.names: s.names.append(mat)
        s.m.append(s.names.index(mat))
    def box(s, c, d, mat, R=None):
        x, y, z = (q / 2 for q in d); c = Vector(c); R = R or Matrix.Identity(3); o = (c.x * .37 + c.z * .21) if not mat.startswith("Tile") else 0
        for n in range(3):
            for g in (1, -1):
                a, b = [(1, 2), (0, 2), (0, 1)][n]; e = (x, y, z); P = []; U = []
                for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1)): q = [0, 0, 0]; q[n] = g * e[n]; q[a] = i * e[a]; q[b] = j * e[b]; P.append(c + R @ Vector(q)); U.append((q[a] + o, q[b] + (c.z if b == 2 else 0)))
                if (g > 0) == (n == 1): P.reverse(); U.reverse()
                s.face(P, mat, U)
    def tube(s, a, b, r0, r1, mat, k=8):
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = d.orthogonal().normalized(); v = d.cross(u); c = lambda i: u * math.cos(i * 6.2832 / k) + v * math.sin(i * 6.2832 / k); L = (b - a).length; [s.face([a + c(i) * r0, a + c(i + 1) * r0, b + c(i + 1) * r1, b + c(i) * r1], mat, [(i * .2, 0), (i * .2 + .2, 0), (i * .2 + .2, L), (i * .2, L)]) for i in range(k)]; s.face([b + c(i) * r1 for i in range(k)], mat, [(0, 0)] * k)
    def merge(s, o, R, at):
        """Take in another shape, turned and moved: how one wall design serves all four sides."""
        i = len(s.v); at = Vector(at); s.v += [tuple(R @ Vector(v) + at) for v in o.v]; s.f += [tuple(j + i for j in f) for f in o.f]; s.u += o.u; s.tip += o.tip; s.puff += [tuple(R @ Vector(v)) for v in o.puff]
        for n in o.names:
            if n not in s.names: s.names.append(n)
        s.m += [s.names.index(o.names[j]) for j in o.m]
    def done(s, name, at=None):
        me = bpy.data.meshes.new(name); me.from_pydata(s.v, [], s.f); me.polygons.foreach_set("material_index", s.m); me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(s.u, "f4").ravel()); me.attributes.new("Tip", 'FLOAT', 'POINT').data.foreach_set("value", np.array(s.tip, "f4")); me.attributes.new("Puff", 'FLOAT_VECTOR', 'POINT').data.foreach_set("vector", np.array(s.puff, "f4").ravel()); [me.materials.append(MATS[n]) for n in s.names]; me.update()
        return stand(me, at) if at is not None else me
def stand(me, at, turn=0, size=1, shadow=True): o = bpy.data.objects.new(me.name, me); o.location = at; o.rotation_euler.z = turn; o.scale = (size,) * 3; S.collection.objects.link(o); o.visible_shadow = shadow; return o
def window(k, x, z, w, h, y=0.0, rows=3, lit=False, shut=False, flowers=False, surround="White", clear=False):
    """A white casement: two tall leaves of small panes, set just into the wall."""
    [k.box((x + s_ * (w / 2 + .055), y + .10, z), (.11, .38, h + .22), surround) for s_ in (1, -1)] if clear else k.box((x, y - .03, z), (w + .22, .12, h + .22), surround); [k.box((x, y + .10, z + s_ * (h / 2 + .055)), (w, .38, .11), surround) for s_ in (1, -1)] if clear else None; k.box((x, y - .09, z), (w, .02 if clear else .04, h), "Pane" if clear else "Lit" if lit else "Glass"); k.box((x, y - .12, z), (.10, .07, h), "White"); [k.box((x + s_ * w / 4, y - .115, z), (.04, .05, h), "White") for s_ in (1, -1)] if w > 1.3 else None; [k.box((x, y - .115, z - h / 2 + h * i / rows), (w, .05, .045 if i != rows - 1 else .09), "White") for i in range(1, rows)]; k.box((x, y - .11, z - h / 2 - .14), (w + .36, .28, .10), "White")
    if shut: [k.box((x + s_ * (w * .5 + .32), y - .06, z), (.38, .08, h + .1), "Shutter") for s_ in (1, -1)]
    if flowers:
        k.box((x, y - .30, z - h / 2 + .02), (w + .1, .26, .24), "Pot")
        for i in range(46): q = Vector((x + random.uniform(-w / 2, w / 2), y - .30 + random.uniform(-.17, .15), z - h / 2 + random.uniform(.14, .40))); leaf(k, q, Vector((random.uniform(-1, 1), -1, random.uniform(0, 1))).normalized(), random.uniform(.07, .11), "Bush" if i % 3 else random.choice(("PetalA", "PetalB")))
def leaf(k, p, n, r, mat, puff=None):
    u = n.orthogonal().normalized(); v = n.cross(u); a = random.uniform(0, 6.28); u, v = u * math.cos(a) + v * math.sin(a), v * math.cos(a) - u * math.sin(a); k.face([p - u * r, p - u * r * .35 - v * r * .52, p + u * r * .45 - v * r * .46, p + u * r, p + u * r * .45 + v * r * .46, p - u * r * .35 + v * r * .52], mat, [(0, 0)] * 6, puff=puff or n)
def pierced(k, x0, x1, z0, z1, y, thick, holes, mat):
    """A wall with real openings: strips of wall between them."""
    xs = sorted({x0, x1, *[v for a in holes for v in a[:2]]})
    for a, b in zip(xs, xs[1:]):
        z = z0
        for h0, h1 in sorted((c, d) for p, q, c, d in holes if p < (a + b) / 2 < q) + [(z1, z1)]:
            if h0 > z + .001: k.box(((a + b) / 2, y, (z + h0) / 2), (b - a, thick, h0 - z), mat)
            z = h1
ROOMS = []; PI_ = math.pi
def house(at, turn, w, floors, wall, roof="Tiles", bays=3, d=8.5, gable=False, low=False, door="Door", timber=False, awning=False, dormers=2, shut=False, tall=2.75, theme="family", paper="WpCream", seed=1, swing=78, ends=()):
    k = M(); T = Matrix.Translation(Vector(at)) @ Matrix.Rotation(turn, 4, 'Z'); base = .75; H = base + floors * tall; top = base + tall; k.box((0, d / 2, (top + H) / 2 + .06), (w, d, H - top - .12 if floors > 1 else .10), wall); k.box((0, d / 2 - .04, base / 2), (w + .06, d + .12, base), "Stone"); gap = w / bays; mid = 0 if bays % 2 else -1; dx = (bays // 2 - (bays - 1) / 2) * gap if not low else -gap * (bays - 1) / 2; surround = "White"; ww = min(gap * .56, 1.25); wz = base + tall * .53; cut = [(dx - .56, dx + .56, base, base + 2.15)] + [(bx - ww / 2 - .03, bx + ww / 2 + .03, wz - .84, wz + .84) for bx in ((b - (bays - 1) / 2) * gap for b in range(bays)) if abs(bx - dx) > .1]
    pierced(k, -w / 2, w / 2, base, top, .13, .26, cut, wall); pierced(k, -w / 2 + .26, w / 2 - .26, base, top, .28, .05, cut, paper); [k.box((s_ * (w / 2 - .13), d / 2, base + tall / 2), (.26, d - .52, tall), wall) for s_ in (1, -1)]; k.box((0, d - .13, base + tall / 2), (w, .26, tall), wall)
    [k.box((s_ * (w / 2 - .28), d / 2, base + tall / 2), (.05, d - .52, tall), paper) for s_ in (1, -1)]; k.box((0, d - .28, base + tall / 2), (w - .52, .05, tall), paper); [k.box((s_ * (w / 2 - .32), d / 2, base + .42), (.04, d - .56, .84), "OakLight") for s_ in (1, -1)]; k.box((0, d - .32, base + .42), (w - .56, .04, .84), "OakLight"); [k.box((s_ * (w / 2 - .33), d / 2, base + .86), (.07, d - .56, .06), "OakDark") for s_ in (1, -1)]; k.box((0, d - .33, base + .86), (w - .56, .07, .06), "OakDark")
    k.box((0, d / 2, base - .01), (w - .5, d - .3, .04), "Floor"); k.box((0, d / 2, top - .03), (w - .5, d - .5, .06), "Linen"); [k.box((0, .3 + (d - .6) * (i + .5) / 5, top - .13), (w - .56, .18, .16), "OakDark") for i in range(5)]
    inner = furnish(k, leaf, theme, (0, .32, base + .01), w / 2 - .36, d - .68, tall - .22, dx, seed); ROOMS.append(dict(theme=theme, T=T, w=w, d=d, tall=tall, base=base, dx=dx, lamps=inner))
    for f in range(floors):
        z = base + f * tall + tall * .53; h = 1.62 if f < floors - 1 or floors == 1 else 1.35
        for b in range(bays):
            bx = (b - (bays - 1) / 2) * gap
            if f == 0 and abs(bx - dx) < .1: continue
            window(k, bx, z, min(gap * .56, 1.25), h, lit=f > 0 and random.random() < .12, shut=shut, clear=f == 0, flowers=f in (0, 1) and random.random() < .4)
        if f and not timber and not low: k.box((0, -.05, base + f * tall), (w, .12, .13), "White" if f == 1 else wall)
    [k.box((dx + s_ * .62, .08, base + 1.24), (.18, .44, 2.48), "White") for s_ in (1, -1)]; k.box((dx, .08, base + 2.30), (1.06, .44, .36), "White"); k.box((dx, -.15, base + 2.30), (.86, .04, .22), "Lit"); k.box((dx, -.10, base + 2.53), (1.60, .40, .10), "White"); [k.box((dx, -.20 - i * .30, (base - .02) * (3 - i) / 6), (1.7, .32, (base - .02) * (3 - i) / 3), "Kerb") for i in range(3)]
    q = M(); q.box((.53, 0, 1.05), (1.04, .08, 2.08), door); [q.box((.53 + s_ * .24, y_, z_), (.34, .04, h_), door) for y_ in (-.05, .05) for s_ in (1, -1) for z_, h_ in ((.55, .8), (1.55, .9))]; [q.box((.94, y_, 1.02), (.06, .08, .06), "PetalB") for y_ in (-.08, .08)]; stand(q.done("Door_" + theme), T @ Vector((dx - .53, .10, base + .02)), turn + math.radians(swing))      # its own piece, hinged on the left, so it can swing in the game
    if timber:      # dark frame showing through the plaster
        for f in range(floors + 1): k.box((0, -.03, base + f * tall), (w, .12, .22), "Timber")
        for b in range(bays + 1): k.box(((b - bays / 2) * gap * .985, -.03, base + (H - base) / 2), (.20, .11, H - base), "Timber")
        for f in range(1, floors):
            for b in (0, bays - 1): bx = (b - (bays - 1) / 2) * gap; [k.box((bx + s_ * gap * .36, -.025, base + f * tall + .42), (.13, .09, .86), "Timber", Matrix.Rotation(s_ * .62, 3, 'Y')) for s_ in (1, -1)]
    if awning:
        for i in range(8): k.box((dx + gap * .5 + (i - 3.5) * .42 + .3, -.78, base + 2.95 - .25), (.42, 1.6, .05), "AwnA" if i % 2 else "AwnB", Matrix.Rotation(.42, 3, 'X')); k.box((dx + gap * .5 + (i - 3.5) * .42 + .3, -1.51, base + 2.25), (.42, .04, .24), "AwnA" if i % 2 else "AwnB")
    if gable:       # a stepped front, its ridge running back from the street
        n = 5; up = w * .62; a = math.atan2(up, w / 2)
        for i in range(n): k.box((0, .22, H + up * (i + .5) / n), (w * (1 - i / n) - .1, .46, up / n + .02), wall); k.box((0, .22, H + up * (i + 1) / n + .05), (w * (1 - i / n) + .02, .58, .13), "White")
        [k.box((s_ * w / 4, d / 2 + .3, H + up / 2 - .25), (math.hypot(up, w / 2), d - .3, .2), roof, Matrix.Rotation(s_ * a, 3, 'Y')) for s_ in (1, -1)]; window(k, 0, H + up * .26, 1.1, 1.3); window(k, 0, H + up * .66, .6, .7, rows=2); k.box((0, -.05, H), (w + .06, .22, .22), "White"); cz = H + up * .6
    else:
        up = d / 2 * (.95 if not low else .85); a = math.atan2(up, d / 2); L = math.hypot(up, d / 2) + .35; k.box((0, -.12, H), (w + .06, .42, .16), "White"); k.box((0, -.05, H - .2), (w, .24, .22), "White")
        for s_ in (1, -1): R = Matrix.Rotation(0 if s_ > 0 else math.pi, 3, 'Z') @ Matrix.Rotation(a, 3, 'X'); c = Vector((0, d / 2, H + .12)) + Matrix.Rotation(0 if s_ > 0 else math.pi, 3, 'Z') @ Vector((0, -(L / 2) * math.cos(a), up - (L / 2) * math.sin(a))); k.box(c, (w + .12, L, .22), roof, R)
        [k.face([(s_ * w / 2, 0, H), (s_ * w / 2, d, H), (s_ * w / 2, d / 2, H + up)][::s_], wall, [(0, H), (d, H), (d / 2, H + up)]) for s_ in (1, -1)]; k.tube((-w / 2 - .08, d / 2, H + up + .1), (w / 2 + .08, d / 2, H + up + .1), .17, .17, "Tiles" if roof == "Tiles" else roof, 8); cz = H + up
        for i in range(dormers):
            q = (i - (dormers - 1) / 2) * w / max(dormers, 1) * .92; zb = H + .55; y = (zb - H) / math.tan(a) - .05; k.box((q, y + 1.0, zb + .75), (1.30, 2.0, 1.5), wall); window(k, q, zb + .80, .82, 1.05, y); [k.box((q + s_ * .42, y + .95, zb + 1.72), (1.12, 2.4, .13), roof, Matrix.Rotation(s_ * .72, 3, 'Y')) for s_ in (1, -1)]; k.face([(q - .65, y - .01, zb + 1.5), (q + .65, y - .01, zb + 1.5), (q, y - .01, zb + 2.05)], "White", [(0, 0), (1, 0), (.5, .5)])
    for s_ in ((1, -1) if w > 7 else (1,)): cx = s_ * (w / 2 - .7); k.box((cx, d / 2 + .5, cz + .45), (.85, .7, 2.2), "Brickwork"); k.box((cx, d / 2 + .5, cz + 1.58), (1.05, .9, .16), "Kerb"); [k.tube((cx + t, d / 2 + .5, cz + 1.6), (cx + t, d / 2 + .5, cz + 2.0), .14, .11, "Pot", 6) for t in (-.22, .22)]
    for f in range(floors):      # the garden side has windows too, just plainer
        for b in range(bays): bx = (b - (bays - 1) / 2) * gap; z = base + f * tall + tall * .55; k.box((bx, d + .02, z), (1.02, .10, 1.42), "White"); k.box((bx, d + .06, z), (.84, .06, 1.24), "Glass"); k.box((bx, d + .08, z), (.07, .07, 1.24), "White"); k.box((bx, d + .08, z + .15), (.84, .07, .06), "White")
    for s_ in ends:      # a house on a corner has windows down its side as well
        for f in range(1, floors):
            for y in (d * .24, d * .5, d * .76): z = base + f * tall + tall * .53; k.box((s_ * w / 2, y, z), (.12, 1.16, 1.66), "White"); k.box((s_ * w / 2, y, z), (.18, .96, 1.46), "Glass"); k.box((s_ * w / 2, y, z), (.24, .08, 1.46), "White"); [k.box((s_ * w / 2, y, z + q), (.23, .96, .05), "White") for q in (-.24, .28)]; k.box((s_ * (w / 2 + .05), y, z - .86), (.26, 1.3, .10), "White")
        if not gable: k.box((s_ * w / 2, d / 2, H + up * .34), (.12, .98, 1.26), "White"); k.box((s_ * w / 2, d / 2, H + up * .34), (.18, .80, 1.08), "Glass"); k.box((s_ * w / 2, d / 2, H + up * .34), (.24, .07, 1.08), "White")
    stand(k.done("House_" + theme), T.translation, turn)

# ---- Cottages: one storey, gable to the lane, in four local ways of building ----
paint("BoardRed", "Wood", 1.5, "c4513f"); paint("BoardDark", "Wood", 1.5, "4c7078"); paint("BoardHoney", "Wood", 1.5, "d9a05c"); paint("LogWood", "Wood", 1.3, "a9744a"); paint("LogEnd", "Smooth", 1, "dcb27c"); paint("Shake", "TilesGrey", 2.0, "93887c"); paint("ShakeMoss", "TilesGrey", 2.0, "86a066"); paint("TurfTop", "Grass", 3, "ffffff"); paint("Trim", "Smooth", 2, "fbf7ec")
STYLE = dict(log=("LogWood", "ShakeMoss", 3.0, .7), stilt=("BoardDark", "Shake", 3.8, .55), rorbu=("BoardRed", "Slate", 2.9, .5), turf=("Stone", "TurfTop", 3.1, 1.0))
def cottage(at, turn, style, theme, paper="WpCream", seed=1, w=6.2, d=7.6, tall=2.7, swing=0, door="Door", water=None):
    """at = middle of the doorstep. water = height of the water below, for houses standing on posts."""
    r = random.Random(seed); wall, roof, up, over = STYLE[style]; k = M(); T = Matrix.Translation(Vector(at)) @ Matrix.Rotation(turn, 4, 'Z'); base = .06 if water is not None else .40; H = base + tall; dx = r.choice((-.14, .14)) * w if w > 5.6 else 0; I = Matrix.Identity(3)
    def face(L, wins, dr=None):
        q = M(); holes = [(x - .55, x + .55, base + .72, base + 2.0) for x in wins] + ([(dr - .56, dr + .56, base, base + 2.15)] if dr is not None else []); pierced(q, -L / 2, L / 2, base, H, .13, .24 if style != "log" else .14, holes, wall); pierced(q, -L / 2 + .24, L / 2 - .24, base, H, .28, .05, holes, paper); cuts = sorted(holes)
        def gaps(z0, z1, grow=0):
            x = -L / 2 - grow
            for a, b, c, e in cuts:
                if z1 > c - .10 and z0 < e + .10: yield x, a - .10; x = b + .10
            yield x, L / 2 + grow
        if style == "log":
            for i in range(int(tall / .30)):
                z = base + .15 + i * .30
                for a, b in gaps(z - .1, z + .1, .32): q.tube((a, .06, z), (b, .06, z), .155, .155, "LogWood", 8); [q.tube((e, .06, z), (e + g * .02, .06, z), .15, .13, "LogEnd", 8) for e, g in ((-L / 2 - .32, -1), (L / 2 + .32, 1)) if abs(e - (a if g < 0 else b)) < .01]
        elif style != "turf":
            for i in range(int(L / .42) + 1):
                x = -L / 2 + .06 + i * (L - .12) / int(L / .42); hit = next((h_ for h_ in cuts if h_[0] - .12 < x < h_[1] + .12), None); [q.box((x, -.01, (a + b) / 2), (.07, .07, b - a), wall) for a, b in (((base, hit[2] - .12), (hit[3] + .12, H)) if hit else ((base, H),)) if b > a]
            [q.box((s_ * L / 2, 0, base + tall / 2), (.20, .14, tall), "Trim") for s_ in (1, -1)]
        for x in wins: window(q, x, base + 1.36, 1.02, 1.20, clear=True, flowers=r.random() < .55, rows=2)
        q.box((0, .10, base - .22 if water is None else base - .1), (L + .08, .32, .5 if water is None else .2), "Stone" if water is None else "OakDark"); return q
    bx = -dx * (1.55 if dx else 1); front = face(w, [bx] if dx else [], dx); [front.box((dx + s_ * .62, .08, base + 1.1), (.16, .42, 2.3), "Trim") for s_ in (1, -1)]; front.box((dx, .06, base + 2.30), (1.5, .46, .18), "Trim"); k.merge(front, I, (0, 0, 0)); k.merge(face(w, [-w * .24, w * .24]), Matrix.Rotation(PI_, 3, 'Z'), (0, d, 0)); k.merge(face(d, [-d * .22]), Matrix.Rotation(-PI_ / 2, 3, 'Z'), (-w / 2, d / 2, 0)); k.merge(face(d, [d * .22]), Matrix.Rotation(PI_ / 2, 3, 'Z'), (w / 2, d / 2, 0))
    k.box((0, d / 2, base - .01), (w - .3, d - .3, .05), "Floor"); k.box((0, d / 2, H + .02), (w - .1, d - .1, .10), "OakLight"); [k.box((0, .3 + (d - .6) * (i + .5) / 4, H - .10), (w - .5, .18, .16), "OakDark") for i in range(4)]
    [k.box((s_ * (w / 2 - .32), d / 2, base + .36), (.04, d - .56, .70), "OakLight") for s_ in (1, -1)]; k.box((0, d - .32, base + .36), (w - .56, .04, .70), "OakLight")
    a = math.atan2(up, w / 2); L = math.hypot(up, w / 2) + over; th = .42 if style == "turf" else .20
    for s_ in (1, -1):
        R = Matrix.Rotation(s_ * a, 3, 'Y'); c = Vector((s_ * (w / 4 + over * math.cos(a) / 2), d / 2, H + .06 + up / 2 - over * math.sin(a) / 2 + th / 2)); k.box(c, (L, d + 1.3, th), roof, R); [k.box(c + Vector((0, y, .03)), (L + .06, .14, th + .16), "Trim" if style in ("rorbu", "stilt") else "OakDark", R) for y in (-(d + 1.3) / 2 - .05, (d + 1.3) / 2 + .05)]
        if style == "turf":      # living grass on the roof, longer along the eaves
            for i in range(620):
                u = r.uniform(-L / 2, L / 2); p = c + R @ Vector((u, r.uniform(-d / 2 - .6, d / 2 + .6), th / 2 - .02)); t = r.uniform(.22, .42) * (1.35 if s_ * u > L * .36 else 1); b = r.uniform(0, 6.28); e = Vector((math.cos(b), math.sin(b), 0)) * .035; n = (R @ UP * .5 + UP * .7 + Vector((math.cos(b * 3), math.sin(b * 3), 0)) * .35).normalized()
                for j in range(3): o = Vector((r.uniform(-.12, .12), r.uniform(-.12, .12), 0)); k.face([p + o - e, p + o + e, p + o + e * .8 + n * t * .55, p + o - e * .8 + n * t * .55], "Blade", [(0, 0)] * 4, [0, 0, .55, .55]); k.face([p + o - e * .8 + n * t * .55, p + o + e * .8 + n * t * .55, p + o + n * t + Vector((e.y, -e.x, 0)) * 2], "Blade", [(0, 0)] * 3, [.55, .55, 1])
    k.tube((0, -.7, H + up + th * .9), (0, d + .7, H + up + th * .9), .13, .13, "OakDark" if style != "rorbu" else "Slate", 7)
    for y, g in ((0, 1), (d, -1)): k.face([(-w / 2, y, H), (w / 2, y, H), (0, y, H + up)][::g], wall, [(0, 0), (w, 0), (w / 2, up)][::g])
    window(k, 0, H + up * .36, .85, .95, rows=2, lit=r.random() < .5)
    if style in ("log", "stilt"): [k.box((s_ * .34, y, H + up + th + .28), (.10, .10, 1.15), "OakDark", Matrix.Rotation(s_ * .62, 3, 'Y')) for s_ in (1, -1) for y in (-.72, d + .72)]
    cx = r.choice((1, -1)) * w * .24; k.box((cx, d * .66, H + up * .75), (.8, .8, up * 1.15), "Stone"); k.box((cx, d * .66, H + up * 1.33), (.98, .98, .14), "Kerb")
    k.box((dx + .95, -.12, base + 1.95), (.10, .22, .06), "Iron"); k.box((dx + .95, -.22, base + 1.76), (.17, .17, .26), "Lit")
    if water is not None:
        lo = water - at[2]; k.box((0, d / 2 + .1, -.06), (w + 1.9, d + 3.4, .14), "Oak"); [k.tube((x, y, lo - 6.5), (x, y, 0), .17, .15, "OakDark", 8) for x in (-w / 2 - .7, 0, w / 2 + .7) for y in (-1.3, d * .33, d * .72, d + 1.5)]
        for x0, y0, x1, y1 in ((-w / 2 - .88, -1.5, -w / 2 - .88, d + 1.7), (w / 2 + .88, -1.5, w / 2 + .88, d + 1.7), (-w / 2 - .88, d + 1.7, w / 2 + .88, d + 1.7)): n = max(2, int(math.hypot(x1 - x0, y1 - y0) / 1.7)); [k.box((x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n, .52), (.10, .10, 1.05), "Trim" if style == "rorbu" else "OakDark") for i in range(n + 1)]; [k.box(((x0 + x1) / 2, (y0 + y1) / 2, z), (abs(x1 - x0) + .08, abs(y1 - y0) + .08, .07), "Trim" if style == "rorbu" else "OakDark") for z in (.55, 1.04)]
    else: k.box((dx, -.45, base * .5 - .02), (1.6, .9, base), "Kerb")
    q = M(); q.box((.53, 0, 1.05), (1.04, .08, 2.08), door); [q.box((.53 + s_ * .24, y_, z_), (.34, .04, h_), door) for y_ in (-.05, .05) for s_ in (1, -1) for z_, h_ in ((.55, .8), (1.55, .9))]; [q.box((.94, y_, 1.02), (.06, .08, .06), "PetalB") for y_ in (-.08, .08)]; stand(q.done("Door_" + theme), T @ Vector((dx - .53, .10, base + .02)), turn + math.radians(swing))
    inner = furnish(k, leaf, theme, (0, .32, base + .02), w / 2 - .36, d - .68, tall - .14, dx, seed); ROOMS.append(dict(theme=theme, T=T, w=w, d=d, tall=tall, base=base, dx=dx, lamps=inner)); return stand(k.done("Cottage_" + style), T.translation, turn)

# ---- Things that grow ----
def clump(seed, blades, reach, tall, bends=8):
    """One tuft: pointed, bent blades, wide at the root. Many of these make the field."""
    random.seed(seed); k = M()
    for _ in range(blades):
        a = random.uniform(0, 6.28); r = reach * math.sqrt(random.random()); p = Vector((math.cos(a) * r, math.sin(a) * r, -.03)); b = random.uniform(0, 6.28); s = Vector((math.cos(b), math.sin(b), 0)); l = Vector((-s.y, s.x, 0)) * random.uniform(.25, .85); t = tall * random.uniform(.6, 1.15); w = random.uniform(.021, .033); Q = [(p + UP * t * q + l * t * q * q, w * (1.25 * (1 - q) ** .6 if q > .25 else 1.0 + q * .2), q) for q in (i / bends for i in range(bends))]; e = p + UP * t * .97 + l * t
        for (c, g, q), (c2, g2, q2) in zip(Q, Q[1:]): k.face([c - s * g, c + s * g, c2 + s * g2, c2 - s * g2], "Blade", [(0, 0)] * 4, [q, q, q2, q2])
        c, g, q = Q[-1]; k.face([c - s * g, c + s * g, e], "Blade", [(0, 0)] * 3, [q, q, 1])
    return k.done("Clump%d" % seed)
def flower(mat):
    k = M(); k.tube((0, 0, 0), (.03, 0, .42), .012, .008, "Bush", 4); c = Vector((.03, 0, .43)); [k.face([c, c + Vector((math.cos(a - .5) * .06, math.sin(a - .5) * .06, .03)), c + Vector((math.cos(a) * .105, math.sin(a) * .105, .035)), c + Vector((math.cos(a + .5) * .06, math.sin(a + .5) * .06, .03))], mat, [(0, 0)] * 4) for a in (i * 1.2566 for i in range(5))]; return k.done("Flower")
def puffs(k, blobs, count, size, mat):
    """Leaves laid over soft balls and lit as if they were the balls: big readable shapes, leafy edge."""
    tot = sum(r * r for _, r in blobs)
    for c, r in blobs:
        for _ in range(int(count * r * r / tot)): d = Vector((random.gauss(0, 1), random.gauss(0, 1), random.gauss(0, 1) + .15)).normalized(); q = c + Vector((d.x, d.y, d.z * .82)) * r * random.uniform(.80, 1.06); leaf(k, q, (d + Vector((random.uniform(-.6, .6), random.uniform(-.6, .6), random.uniform(-.6, .6)))).normalized(), size * random.uniform(.7, 1.25), mat, puff=d)
def tree(seed, mat, tall=7.5):
    random.seed(seed); k = M(); P = [Vector((0, 0, -.2)), Vector((.12, .05, tall * .2)), Vector((-.10, .1, tall * .38)), Vector((.1, 0, tall * .6))]; [k.tube(a, b, r, r2, "Bark", 9) for a, b, r, r2 in zip(P, P[1:], (.42, .27, .21), (.27, .21, .12))]; B = [(Vector((0, 0, tall * .78)), tall * .24)]
    for i in range(7): a = i * .9 + random.uniform(-.2, .2); e = Vector((math.cos(a) * tall * .24, math.sin(a) * tall * .24, tall * random.uniform(.50, .74))); k.tube(P[2], e, .11, .05, "Bark", 6); B.append((e, tall * random.uniform(.145, .20)))
    puffs(k, B, 5200, .20, mat); return k.done("Tree")
def bush(seed=1): random.seed(seed); k = M(); puffs(k, [(Vector((i * .7, random.uniform(-.2, .2), .35)), random.uniform(.42, .6)) for i in range(4)], 1100, .12, "Bush"); return k.done("Bush")
def spruce(seed, tall, wide, leafs=1500):
    """A storybook spruce: skirts of soft needles, one over the next, each lit as one shape."""
    random.seed(seed); k = M(); k.tube((0, 0, -.6), (0, 0, tall * .9), .05 + tall * .018, .04, "Bark", 7); n = int(tall / 1.25)
    for t in range(n):
        q = t / (n - 1); r = wide * (1 - q) ** .85 + .22; top = tall * (.20 + .80 * q) + .5
        for _ in range(int(leafs * (r + .4) / (n * (wide * .55 + .6)))): a = random.uniform(0, 6.283); u = math.sqrt(random.uniform(.03, 1)); d = Vector((math.cos(a), math.sin(a), 0)); p = d * r * u + UP * (top - r * .62 * u - .28 * u * u + random.uniform(-.08, .08)); leaf(k, p, (d * .75 + UP * .8 + Vector((random.uniform(-.4, .4), random.uniform(-.4, .4), 0))).normalized(), random.uniform(.24, .40) * (.55 + tall * .035), "Needle", puff=(d * (.25 + u * .8) + UP * (.75 - u * .7)).normalized())
    return k.done("Spruce")
def street_lamp(): k = M(); k.tube((0, 0, 0), (0, 0, .5), .16, .10, "Iron"); k.tube((0, 0, .5), (0, 0, 3.3), .06, .045, "Iron"); k.box((0, 0, 3.55), (.30, .30, .46), "Lit"); [k.box((a * .16, b * .16, 3.55), (.04, .04, .5), "Iron") for a in (1, -1) for b in (1, -1)]; k.tube((0, 0, 3.8), (0, 0, 4.05), .30, .03, "Iron", 4); return k.done("StreetLamp")
# ---- Light and pictures ----
W = bpy.data.worlds.new("Sky"); S.world = W; w = Net.__new__(Net); W.use_nodes = True; w.t = W.node_tree; bg = w.t.nodes["Background"]; tc = w.n("TexCoord").outputs["Generated"]; z = w.z(tc); sky = w.mix(w.step(z, .10 if os.environ.get("MIST") else 0, .95 if os.environ.get("MIST") else .55), srgb("c4d8d8" if os.environ.get("MIST") else "cfe9f2"), srgb("7fb2c8" if os.environ.get("MIST") else "4f9fd8")); sq = w.n("VectorMath", operation='MULTIPLY'); w.put(sq.inputs[0], tc); sq.inputs[1].default_value = (1, 1, 2.6); v = w.noise(sq.outputs[0], 2.1, 5); low = w.step(z, .12, .45) if os.environ.get("MIST") else 1.0; c = w.mix(w.step(v, .54, .575, 0, low), sky, srgb("e3eef6")); c = w.mix(w.step(v, .60, .625), c, srgb("ffffff")); c = w.mix(low, sky, c) if os.environ.get("MIST") else c; w.put(bg.inputs[0], c); bg.inputs[1].default_value = .85
su = bpy.data.lights.new("Sun", 'SUN'); su.energy = 3.5; su.color = (1, .93, .80); su.angle = .012; o = bpy.data.objects.new("Sun", su); o.visible_glossy = False; S.collection.objects.link(o); o.rotation_euler = SUN.to_track_quat('Z', 'Y').to_euler()
def light_rooms():
    for h_ in ROOMS:
        for p_, g_ in h_["lamps"]: q = bpy.data.lights.new("RoomLamp", 'POINT'); q.energy = 75 * g_; q.color = (1, .76, .48); q.shadow_soft_size = .14; o = bpy.data.objects.new("RoomLamp", q); o.location = h_["T"] @ Vector(p_); S.collection.objects.link(o)
        q = bpy.data.lights.new("RoomFill", 'AREA'); q.shape = 'RECTANGLE'; q.size, q.size_y = h_["w"] - 1.2, h_["d"] - 1.6; q.energy = 95; q.color = (1, .90, .78); o = bpy.data.objects.new("RoomFill", q); o.matrix_world = h_["T"] @ Matrix.Translation((0, h_["d"] / 2, h_["base"] + h_["tall"] - .25)); o.visible_camera = False; S.collection.objects.link(o)
def room_view(h_): g_ = -1 if h_["dx"] > 0 or h_["dx"] < -.9 else 1; T = h_["T"]; return tuple(T @ Vector((-g_ * (h_["w"] / 2 - .55), .62, h_["base"] + 1.75))), tuple(T @ Vector((g_ * h_["w"] * .16, h_["d"] * .62, h_["base"] + .95))), 14
cd = bpy.data.cameras.new("Cam"); cam = bpy.data.objects.new("Cam", cd); S.collection.objects.link(cam); S.camera = cam; cd.clip_end = 2000; cd.clip_start = .05
S.render.engine = 'CYCLES'; S.cycles.device = 'CPU'; S.cycles.samples = 40; S.cycles.use_denoising = True; S.cycles.denoising_use_gpu = False; S.cycles.max_bounces = 3; S.render.use_simplify = True; S.view_settings.view_transform = 'Standard'; S.render.resolution_x, S.render.resolution_y = 1600, 900; S.render.resolution_percentage = 100; S.render.image_settings.file_format = 'JPEG'; S.render.image_settings.quality = 92; 

def finish(blend, folder, size, views, want=None):
    """Save the scene, then take the pictures asked for, one after another."""
    S.render.resolution_percentage = int(size * 100); os.makedirs(folder, exist_ok=True); first = views[next(iter(views))]
    def aim(v): e, l = Vector(v[0]), Vector(v[1]); cam.location = e; cam.rotation_euler = (l - e).to_track_quat('-Z', 'Y').to_euler(); cd.lens = v[2]
    S["views"] = __import__("json").dumps(views); aim(first); bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True); print("SAVED", len(S.objects), flush=True)
    for n_ in (want if want is not None else views): aim(views[n_]); S.render.filepath = os.path.join(folder, n_ + ".jpg"); bpy.ops.render.render(write_still=True); print("SHOT", n_, flush=True)
