# Lanternwake - Mistwood/scene.py
# Mistwood in Blender: the ground, sea, forest, town and villages, lit through its fog, and pictures of it all.
# Reads what land.py wrote. Trees and houses are light, low-poly models of our own, placed by rule (never on a road, in
# water or on a cliff) and written to placed.json so the Unity island can put the very same things in the same spots.
#   blender -b --factory-startup -P scene.py -- <land folder> <blend file>
import bpy, bmesh, sys, os, json, math, random
import numpy as np
from mathutils import Vector, Matrix, noise
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
A = sys.argv[sys.argv.index("--") + 1:]; SRC, BLEND = A[:2]
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
Z = np.load(os.path.join(SRC, "land.npz")); INFO = json.load(open(os.path.join(SRC, "places.json"))); H, SLOPE, LAKE, RIVER, TRAIL = Z["H"], Z["slope"], Z["lake"], Z["river"], Z["trail"]; N, HALF = H.shape[0], 512
random.seed(5); rng = np.random.default_rng(5)
def h(x, y):
    u, v = min(max(x + HALF, 0), N - 1.001), min(max(y + HALF, 0), N - 1.001); i, j = int(u), int(v); u -= i; v -= j
    return float(H[j, i] * (1 - u) * (1 - v) + H[j, i + 1] * u * (1 - v) + H[j + 1, i] * (1 - u) * v + H[j + 1, i + 1] * u * v)
pick = lambda f, x, y: f[int(min(max(y + HALF, 0), N - 1)), int(min(max(x + HALF, 0), N - 1))]
S = bpy.context.scene

# ---- Colours of the land, as pictures: what each patch of ground is made of ----
from kit import *
import kit
RAW = lambda n, a, data=True: (lambda i: (i.pixels.foreach_set(np.concatenate([a, np.ones((*a.shape[:2], 1))], 2).ravel().astype("f4") if a.shape[2] == 3 else a.ravel().astype("f4")), i.update(), i.pack(), i)[3])(bpy.data.images.new(n, a.shape[1], a.shape[0], alpha=True, float_buffer=True, is_data=data))
def gaussian_filter(a, sg, mode=None):      # Blender has no SciPy, so these three are done by hand
    a = np.asarray(a, float); sg = sg if isinstance(sg, tuple) else (sg,) * a.ndim
    for ax, g_ in enumerate(sg):
        if g_: r_ = int(g_ * 3) + 1; k_ = np.exp(-.5 * (np.arange(-r_, r_ + 1) / g_) ** 2); k_ /= k_.sum(); pad = np.pad(a, [(r_, r_) if i == ax else (0, 0) for i in range(a.ndim)], mode="edge"); a = sum(k * np.take(pad, range(i, i + a.shape[ax]), axis=ax) for i, k in enumerate(k_))
    return a
def away(mask, far=34):
    """Rough distance in metres to the nearest marked spot, up to far."""
    d = np.where(mask, 0.0, 1e6)
    for _ in range(far):
        for ax in (0, 1):
            for s_ in (1, -1): d = np.minimum(d, np.roll(d, s_, ax) + 1)
        for s_ in (1, -1):
            for t_ in (1, -1): d = np.minimum(d, np.roll(np.roll(d, s_, 0), t_, 1) + 1.414)
    return d
def zoom(a, k, order=1): n_ = a.shape[0]; t_ = np.linspace(0, n_ - 1, N); i_ = np.minimum(t_.astype(int), n_ - 2); f_ = t_ - i_; b_ = a[i_] * (1 - f_)[:, None] + a[i_ + 1] * f_[:, None]; return b_[:, i_] * (1 - f_) + b_[:, i_ + 1] * f_
soft = lambda v, lo, hi: (lambda t: t * t * (3 - 2 * t))(np.clip((v - lo) / (hi - lo), 0, 1)); NOISE = lambda sc, seed: zoom(np.array([[noise.noise(Vector((x / sc, y / sc, seed))) for x in np.linspace(-HALF, HALF, 257)] for y in np.linspace(-HALF, HALF, 257)]), 1025 / 257, order=1)[:N, :N]
P = {n: Vector(p["at"]) for n, p in INFO["places"].items()}; YY, XX = np.mgrid[0:N, 0:N].astype(float) - HALF; WOOD = 0.5 + 0.9 * NOISE(85, 3) + 0.35 * NOISE(27, 8); FINE = NOISE(9, 5); BROAD = NOISE(38, 6); near = lambda n: np.hypot(XX - P[n].x, YY - P[n].y); HOME = np.min([near(n) for n in ("Mossbarrow", "Fernhollow", "Stillmere", "Kelpwick", "Turfell")], 0)
wet = away((RIVER > 0) | (LAKE > 0)); q = lambda *a: np.clip(np.prod(a, 0), 0, 1); shade = soft(WOOD, 0.18, 0.5) * (1 - soft(H, 46, 62))
LAYERS = ["Meadow", "Moss", "ForestFloor", "Path", "Cliff", "Shore", "Mire", "Moor"]; WT = {"Meadow": np.ones_like(H) * .6, "ForestFloor": shade * soft(BROAD + FINE * .4, -.15, .25) * 2.0, "Moss": shade * soft(-BROAD + FINE * .4, -.2, .2) * 2.2 + soft(9 - wet, 0, 5) * 1.0, "Moor": soft(H, 36, 56) * soft(BROAD + FINE, -.5, .3) * 1.5}
WT["Mire"] = soft(100 - near("The Mire"), 0, 26) * soft(3.2 - H + FINE, 0, 1.6) * 6; WT["Path"] = np.maximum(soft(2.5 - TRAIL + FINE * 1.1, 0, 1.3), soft(9.0 - np.hypot(XX - P["Mossbarrow"].x - 2, YY - P["Mossbarrow"].y - 8) + FINE * 5, 0, 3) * .8) * 9; WT["Cliff"] = soft(SLOPE + FINE * .16 + BROAD * .30, .62, .92) * 14; WT["Shore"] = np.maximum(soft(2.1 - H + FINE * .5, 0, .7) * (near("The Mire") > 110), soft(2.0 - wet, 0, 1.5)) * 12
TOT = np.stack([WT[n] for n in LAYERS], -1); TOT /= TOT.sum(-1, keepdims=True); np.savez_compressed(os.path.join(SRC, "splat.npz"), w=(TOT * 255).round().astype("u1")); SPLAT = [RAW("Splat" + str(i), TOT[..., i * 4:i * 4 + 4]) for i in (0, 1)]; MACRO = RAW("Macro", (gaussian_filter(Z["col"].astype(float), (1.2, 1.2, 0)) / 255) ** 2.2); DEEP = RAW("Deep", np.repeat(np.clip(H, -30, 60)[..., None], 3, -1))
leafy("Needles", (.92, .98, .90), .28); leafy("NeedlesPale", (1.25, 1.22, 1.0), .22); leafy("Leaves", (.80, .90, .74), .25); leafy("Hanging", (.95, 1.0, .85), .15); leafy("Turfy", (1.0, 1.0, .85), .15); leafy("Grassy", (1.0, 1.0, .92), .22, MACRO)
import plants, houses; MODELS = kit.MODELS
OURS = os.path.join(HERE, "..", "..", "Project Unknown", "Packages", "com.distantlands.cozy.core", "Content", "Demo"); old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(OURS, "Mesh", "Trees.fbx")); m = MATS["OldNeedles"] = MATS["Needles"].copy(); t = next(n for n in m.node_tree.nodes if n.type == 'TEX_IMAGE'); t.image = bpy.data.images.load(os.path.join(OURS, "Textures", "Fir Tree Needles.png")); mu = next(n for n in m.node_tree.nodes if n.type == 'MIX_RGB'); [m.node_tree.links.remove(l) for l in list(mu.inputs[1].links)]; mu.inputs[1].default_value = (.045, .105, .062, 1)
for o in [o for o in bpy.data.objects if o not in old]:
    if o.type == 'MESH' and o.name.startswith("Old Pine") and o.name.endswith("LOD 0"):
        me = o.data.copy(); me.transform(o.matrix_world.to_3x3().to_4x4()); [me.materials.__setitem__(i, MATS["OldNeedles" if "Lea" in x.name else "MossBark"]) for i, x in enumerate(list(me.materials))]; at = me.attributes.new("Puff", 'FLOAT_VECTOR', 'POINT'); [setattr(at.data[v.index], "vector", (v.co.x * .3, v.co.y * .3, 1)) for v in me.vertices]; me.uv_layers[0].name = "UVMap"; MODELS["OldPine_" + o.name.split()[2]] = me
[bpy.data.objects.remove(o) for o in [o for o in bpy.data.objects if o not in old]]

# ---- Putting it all down ----
PLACED = []; COLS = {}
def col(n):
    if n not in COLS: COLS[n] = bpy.data.collections.new(n); S.collection.children.link(COLS[n])
    return COLS[n]
def put(name, x, y, z=None, turn=0.0, size=1.0, tilt=(0, 0), group="Village"):
    z = h(x, y) if z is None else z; o = bpy.data.objects.new(name, MODELS[name]); o.location = (x, y, z); o.rotation_euler = (tilt[0], tilt[1], turn); o.scale = (size,) * 3; col(group).objects.link(o)
    PLACED.append([name, round(x, 2), round(y, 2), round(z, 2), round(math.degrees(turn) % 360, 1), round(size, 3)]); return o
TAKEN = []        # (x, y, radius) nothing else may stand on
free = lambda x, y, r: all((x - a) ** 2 + (y - b) ** 2 > (r + c) ** 2 for a, b, c in TAKEN)
def dry(x, y, r, low=1.4, steep=0.42): return all(pick(H, x + math.cos(a) * r, y + math.sin(a) * r) > low and not pick(LAKE, x + math.cos(a) * r, y + math.sin(a) * r) and not pick(RIVER, x + math.cos(a) * r, y + math.sin(a) * r) for a in (i * math.pi / 4 for i in range(8))) and pick(SLOPE, x, y) < steep
def footing(x, y, r): return min(h(x + math.cos(a) * r, y + math.sin(a) * r) for a in (i * math.pi / 4 for i in range(8))) * 0.5 + h(x, y) * 0.5
ROADS = [(r["a"], r["b"], [Vector(p) for p in r["line"]]) for r in INFO["roads"]]
def build(kind, x, y, turn, r=5.2, group="Village"):
    put(kind, x, y, footing(x, y, 3.4), turn, group=group); TAKEN.append((x, y, r)); YARDS.append((kind, x, y, turn))
YARDS = []
def village(name, kinds, count, reach, middle=9.0, gap=1.5, r=5.4, face_middle=0.45):
    """Houses along the roads first, then rings round the green, each turned to face the road or the green."""
    c = P[name]; done = 0; TAKEN.append((c.x, c.y, middle)); spots = []
    for a, b, line in ROADS:
        if name not in (a, b): continue
        for i in range(0, len(line) - 1, 3):
            p = line[i]; q = (line[min(i + 2, len(line) - 1)] - line[max(i - 2, 0)]).xy
            if (p.xy - c).length > reach or q.length < 0.1: continue
            q.normalize()
            for s in (1, -1): n = Vector((-q.y, q.x)) * s; at = p.xy + n * (r + 3.0); spots.append((at, math.atan2(n.x, -n.y) if False else math.atan2(-n.y, -n.x) + math.pi / 2, (p.xy - c).length))
    spots.sort(key=lambda s: s[2])
    for ring in range(1, 7):
        for i in range(ring * 7): a = i * 2 * math.pi / (ring * 7) + ring * 0.7; at = c + Vector((math.cos(a), math.sin(a))) * (middle + r + (ring - 1) * 12.5) ; d = c - at; spots.append((at, math.atan2(d.y, d.x) + math.pi / 2, 999))
    for at, turn, _ in spots:
        if done >= count: break
        if (at - c).length > reach or not free(at.x, at.y, r + gap * 0.5) or not dry(at.x, at.y, r) or pick(TRAIL, at.x, at.y) < r + 1.2: continue
        build(kinds[done % len(kinds)], at.x, at.y, turn + rng.uniform(-0.09, 0.09), r); done += 1
    return done
count = {}
# Mossbarrow: the hall on the green, the harbour street, the mill on the river
m = P["Mossbarrow"]; build("Hall", m.x + 2, m.y + 30, 0, 14); TAKEN.append((m.x + 2, m.y + 8, 11))
rl, bed = Z["river_line"], Z["river_bed"]
i = min(range(len(rl)), key=lambda i: abs(rl[i][1] + 285)); mx, my = rl[i]; put("Mill", mx - 8.6, my, 2.6, 0.12); TAKEN.append((mx - 8.6, my, 6.5))
shore = []   # the waterfront: where the ground reaches the sea along the bay
for x in range(-150, -20, 4):
    y = next((y for y in np.arange(-300, -440, -1.0) if pick(H, x, y) < 0.3), None)
    if y: shore.append(Vector((x, y)))
wx = np.array([p.x for p in shore]); wy = gaussian_filter(np.array([p.y for p in shore]), 2.2, mode="nearest"); line = [Vector((x, np.interp(x, wx, wy))) for x in np.arange(wx[0], wx[-1], .25)]; run = 0; row = 0; WHARF = ("Wharf_Red", "Wharf_Ochre", "Wharf_Cream", "Wharf_Rust", "Wharf_Sage", "Wharf_Red", "Wharf_Cream", "Wharf_Ochre")
for a_, b_ in zip(line, line[1:]):        # tall gables shoulder to shoulder on one long timber quay, with an alley every few houses
    run += (b_ - a_).length
    if run < (5.95 if row % 5 else 8.2): continue
    i = line.index(a_); t_ = (line[min(i + 14, len(line) - 1)] - line[max(i - 14, 0)]).normalized(); sea = Vector((t_.y, -t_.x)); sea = sea if sea.y < 0 else -sea; turn = math.atan2(sea.x, -sea.y); at = a_ - sea * 10.6; q_ = a_ - sea * 2.2; run = 0; row += 1
    if row > 17: break
    put(WHARF[row % 8], at.x, at.y, 1.22, turn); TAKEN.append((at.x, at.y, 5.4)); put("Quay", q_.x, q_.y, 0, turn)
docks = []
for p in (shore[6], shore[15], shore[24]) if len(shore) > 25 else shore[3:4]:
    for k in range(5): put("Dock", p.x, p.y - 4.4 - k * 6, 0)
    docks.append(p); TAKEN.append((p.x, p.y + 6, 4)); put("LampPost", p.x + 1.3, p.y - 30.6, 1.1, -1.57); put("LampPost", p.x - 1.9, p.y - 1.0, 1.15, 1.57)
    for s, k in ((1, 2), (-1, 3.2), (1, 4)): put("Boat", p.x + s * 3.1, p.y - k * 6 - 5, 0.05, rng.uniform(-0.12, 0.12) + (0 if s > 0 else math.pi))
count["Mossbarrow"] = village("Mossbarrow", ["House_Tar", "House_Red", "House_Sage", "House_Tar", "House_Ochre", "House_Red", "Stabbur"], 24, 88, middle=13)
for a in (0.5, 1.4, 2.6, 3.5, 5.7): put("Stall", m.x + 2 + math.cos(a) * 8.5, m.y + 8 + math.sin(a) * 7, None, a + math.pi / 2)
count["Fernhollow"] = village("Fernhollow", ["Cabin", "Cabin", "Stabbur", "House_Tar"], 13, 58, middle=10, gap=5)
count["Turfell"] = village("Turfell", ["Turfhouse", "Turfhouse", "Stabbur"], 11, 60, middle=12, gap=7, r=5.8)
count["Kelpwick"] = village("Kelpwick", ["Fishhut", "House_Ochre", "Fishhut", "House_Tar", "House_Red"], 10, 62, middle=8, gap=1.5, r=4.8)
ry = 38
while ry < 116:      # red cabins on posts along Kelpwick's shore, looking out to sea
    e = lambda y: next((x for x in np.arange(290, 420, .5) if pick(H, x, y) < 0.1 and pick(H, x + 3, y) < 0), None); x0, x1, x2 = e(ry), e(ry - 4), e(ry + 4)
    if None not in (x0, x1, x2) and abs(ry - 72) > 6: d_ = Vector((8.0, -(x2 - x1))).normalized(); put("Rorbu", x0 + .5, ry, 0, math.atan2(d_.x, -d_.y)); TAKEN.append((x0 - 3, ry, 6))
    ry += 9.5
for x, y, t in ((318, 118, .5), (311, 124, .5), (332, 47, 1.9), (324, 42, 1.9)):
    if dry(x, y, 3): put("Fishrack", x, y, None, t); TAKEN.append((x, y, 4.5))
kx = next(x for x in np.arange(330, 420, 1.0) if pick(H, x, 72) < 0.3)
for k in range(5): put("Dock", kx - 3 + k * 6, 72, 0, math.pi / 2)
for k, s in ((1, 1), (2.4, -1), (3.6, 1)): put("Boat", kx + k * 6, 72 + s * 3.1, 0.05, math.pi / 2)
put("LampPost", kx + 21, 73.3, 1.1, 0)
# Stillmere: houses standing in the lake, joined by boardwalks
c = Vector(INFO["lake"]["at"]); L = INFO["lake"]["level"]; n = 0; last = None; still = []
edge = [(a, next((r for r in np.arange(95, 5, -1.0) if pick(LAKE, c.x + math.cos(a) * r, c.y + math.sin(a) * r)), None)) for a in np.linspace(math.pi * 0.86, math.pi * 1.50, 9)]
for a, r in edge:
    if r is None: continue
    q = c + Vector((math.cos(a), math.sin(a))) * (r - 12); put("Stilthouse", q.x, q.y, L, a - math.pi / 2 + math.pi, group="Village"); TAKEN.append((q.x, q.y, 6)); still.append(q); n += 1
for a, b in zip(still, still[1:]):
    u = Vector((math.cos(math.atan2(*(a - c).yx)), math.sin(math.atan2(*(a - c).yx)))) * 6.3; v = (b - c).normalized() * 6.3; s, e = a + u, b + v; d = e - s; k = max(1, round(d.length / 5.6))
    for j in range(k): w = s + d * ((j + 0.5) / k); put("Dock", w.x, w.y, L + 0.42, math.atan2(d.y, d.x) - math.pi / 2)
if still:
    a = still[len(still) // 2]; d = (a - c).normalized()
    for j in range(2): w = a + d * (8.5 + j * 5.8); put("Dock", w.x, w.y, L + 0.42, math.atan2(d.y, d.x) - math.pi / 2)
count["Stillmere"] = n + village("Stillmere", ["House_Tar", "Cabin"], 5, 40, middle=6, gap=3)
# Lanternfall: the lighthouse, and the ring of four pillars where the Mossbound Warden sleeps
l = P["Lanternfall"]; put("Lighthouse", l.x + 14, l.y + 26, None, 0.4); TAKEN += [(l.x + 14, l.y + 26, 9), (l.x - 6, l.y - 4, 24)]
for i in range(8): a = i * math.pi / 4 + .39; put("WatchPost", l.x - 6 + math.cos(a) * 22.5, l.y - 4 + math.sin(a) * 22.5, None, a - math.pi / 2)      # the arena is lit all the way round, so the fight can be seen
for i in range(26): a = i * .2417 + rng.uniform(-.06, .06); put("Shrooms", l.x - 6 + math.cos(a) * rng.uniform(20, 24), l.y - 4 + math.sin(a) * rng.uniform(20, 24), None, a, rng.uniform(1.2, 2.4), group="Undergrowth")
for i in range(4): a = i * math.pi / 2 + 0.78; put("Pillar", l.x - 6 + math.cos(a) * 17, l.y - 4 + math.sin(a) * 17, None, a - math.pi / 2)
KR = k = P["Keeper's Ring"]; TAKEN.append((k.x, k.y, 17))
for i in range(11):
    if i != 3: a = i * 2 * math.pi / 11; put("Stand", k.x + math.cos(a) * 12, k.y + math.sin(a) * 12, None, a + math.pi / 2, rng.uniform(0.8, 1.15), (rng.uniform(-.08, .08), rng.uniform(-.12, .12)))
put("OldPost", k.x, k.y, None, 0.3, 1.4)
# Lamps along the roads: tended ones near homes, the old keepers' stone ones between; bridges where roads meet the river
homes = [P[n] for n in ("Mossbarrow", "Fernhollow", "Stillmere", "Kelpwick", "Turfell")]; bridged = []
for a, b, line in ROADS:
    run = 0
    for i in range(1, len(line) - 1):
        run += (line[i] - line[i - 1]).length; q = (line[i + 1] - line[i - 1]).xy
        if q.length < 0.05: continue
        q.normalize(); p = line[i]
        if pick(RIVER, p.x, p.y) and all((p.xy - o).length > 25 for o in bridged):
            j = min(range(len(rl)), key=lambda j: (rl[j][0] - p.x) ** 2 + (rl[j][1] - p.y) ** 2); w = Vector(rl[min(j + 2, len(rl) - 1)]) - Vector(rl[max(j - 2, 0)]); bridged.append(p.xy.copy()); put("Bridge", rl[j][0], rl[j][1], max(h(p.x + s * q.x * 9, p.y + s * q.y * 9) for s in (1, -1)) - 1.55, math.atan2(w.y, w.x))
        near = min((p.xy - o).length for o in homes); need = 17 if near < 75 else 46
        if run > need:
            run = 0; s = 1 if (i // 3) % 2 else -1; at = p.xy + Vector((-q.y, q.x)) * 2.6 * s
            if dry(at.x, at.y, 0.6, 0.8, 0.9) and free(at.x, at.y, 0.3): put("LampPost" if near < 75 else "OldPost", at.x, at.y, None, math.atan2(q.x * s, -q.y * s) + math.pi / 2)
# A yard for each home: something leaning on the wall, a bit of fence, washing out
put("Well", m.x - 8, m.y + 13, None, 0.4); TAKEN.append((m.x - 8, m.y + 13, 2)); f_ = P["Fernhollow"]; put("Well", f_.x, f_.y + 1, None, 1.0)
for kind, x, y, t in YARDS:
    if kind == "Hall": continue
    at = lambda a, b: (x + math.cos(t) * a - math.sin(t) * b, y + math.sin(t) * a + math.cos(t) * b); s = 1 if rng.random() < 0.5 else -1
    for n, a, b, q in ((("Woodpile", "Barrels")[int(rng.integers(2))], s * 4.5, 0.6, 0), ("Barrels", -s * 2.5, -4.9, rng.uniform(0, 6)), ("Washing", s * 1.0, 7.4, rng.uniform(-.2, .2))):
        u, v = at(a, b)
        if rng.random() < (0.45 if n == "Washing" else 0.75) and dry(u, v, 1, 1.2) and pick(TRAIL, u, v) > 2.4 and all((u - i) ** 2 + (v - j) ** 2 > 36 for _, i, j, _ in YARDS if (i, j) != (x, y)): put(n, u, v, None, t + q)
    if rng.random() < 0.6:
        for i in (-1, 0, 1):
            u, v = at(i * 3 - s * 0.8, -8.0)
            if dry(u, v, 1, 1.2) and pick(TRAIL, u, v) > 2.0 and all((u - i_) ** 2 + (v - j) ** 2 > 30 for _, i_, j, _ in YARDS): put("Fence", u, v, None, t)
print("HOMES", count, "bridges", len(bridged))

# Trees: thick in the hollows, thin on the moor, none on roads, roofs, rock or water
def clear(x, y, r): return pick(H, x, y) > 2.0 and not pick(LAKE, x, y) and not pick(RIVER, x, y) and pick(TRAIL, x, y) > r and free(x, y, r * 0.6)
GRID = {}
def spaced(x, y, r):
    g = 6; i, j = int(x // g), int(y // g)
    for a in range(i - 2, i + 3):
        for b in range(j - 2, j + 3):
            for u, v, w in GRID.get((a, b), ()):
                if (u - x) ** 2 + (v - y) ** 2 < (max(r, w)) ** 2: return False
    GRID.setdefault((i, j), []).append((x, y, r)); return True
mire = P["The Mire"]; trees = 0
def wood(x, y): return 0.5 + 0.9 * noise.noise(Vector((x / 85, y / 85, 3))) + 0.35 * noise.noise(Vector((x / 27, y / 27, 8)))
for x, y in rng.uniform(-470, 470, (60000, 2)):
    z = pick(H, x, y); s = pick(SLOPE, x, y); w = wood(x, y); bog = (Vector((x, y)) - mire).length < 88
    if z < 0.6 or s > 0.95 or w < 0.12 + max(0, (z - 42) / 40) + (0.25 if z < 4 else 0) - (0.2 if bog else 0): continue
    home = min((Vector((x, y)) - o).length for o in homes); t = rng.random()
    if bog: n, r = ("Dead", 5) if t < 0.62 else ("Alder", 5.5)
    elif home < 30 and t > 0.35: continue
    elif home < 62: n, r = (("Alder", "Birch_Tall")[int(rng.integers(2))], 6.5) if t < 0.62 else ("Spruce_Young", 6)
    elif t < 0.035 and w > 0.5 and s < 0.45 and z < 42: n, r = "Giant", 9.5
    elif t < 0.36: n, r = "Spruce_A", 4.6
    elif t < 0.62: n, r = "Spruce_B", 4.2
    elif t < 0.72 and z < 45: n, r = "Spruce_C", 5.4
    elif t < 0.80 and z > 8: n, r = ("OldPine_1", "OldPine_2", "OldPine_3")[int(rng.integers(3))], 4.8
    elif t < 0.88: n, r = "Spruce_Young", 2.7
    elif t < 0.97 and z < 40: n, r = ("Alder", "Birch_Tall")[int(rng.integers(2))], 5
    else: n, r = "Dead", 5
    if (z < 2.0 and not bog) or pick(TRAIL, x, y) < (3.2 if n != "Giant" else 6.5) or pick(LAKE, x, y) or pick(RIVER, x, y) or not free(x, y, 2.6 if n != "Giant" else 5) or not spaced(x, y, r): continue
    put(n, x, y, float(z) - 0.1, rng.uniform(0, 6.28), rng.uniform(0.78, 1.18), (rng.uniform(-.035, .035), rng.uniform(-.035, .035)), "Forest"); trees += 1
small = 0
for x, y in rng.uniform(-470, 470, (42000, 2)):
    s = pick(SLOPE, x, y); w = wood(x, y); t = rng.random()
    if not clear(x, y, 2.1) or s > 1.1: continue
    if t < 0.62: n, z = ("Fern" if t < .27 else "Bilberry", rng.uniform(0.8, 1.5)); ok = w > 0.2 and s < 0.7
    elif t < 0.80: n, z = ("Rock_A", "Rock_C")[int(rng.integers(2))], rng.uniform(0.35, 1.35); ok = s > 0.18 or w < 0.2
    elif t < 0.86: n, z = "Rock_B", rng.uniform(0.5, 1.2); ok = s > 0.4 or w < 0.1
    elif t < 0.90: n, z = "Log", rng.uniform(0.75, 1.15); ok = w > 0.45 and s < 0.35 and spaced(x, y, 5)
    else: n, z = "Shrooms", rng.uniform(1.0, 2.2); ok = w > 0.5 and s < 0.6
    if ok: put(n, x, y, None, rng.uniform(0, 6.28), z, group="Undergrowth"); small += 1
# Grass where the light gets in: thick round the villages and along the roads, tall and yellow on the moor, sedge by water
SP = TOT; spot = [rng.normal((o.x, o.y), 30, (2600, 2)) for o in homes] + [rng.normal((o.x, o.y), 17, (900, 2)) for o in (P["Lanternfall"], P["Keeper's Ring"])] + [np.array([(p.x, p.y) for _, _, l_ in ROADS for p in l_])[rng.integers(0, sum(len(l_) for _, _, l_ in ROADS), 9000)] + rng.normal(0, 4.5, (9000, 2)), rng.uniform(-450, 450, (30000, 2))]
for x, y in np.concatenate(spot):
    w_ = pick(SP, x, y); t = rng.random(); hh = pick(H, x, y)
    if not clear(x, y, 1.7) or pick(SLOPE, x, y) > .75 or w_[3] + w_[4] + w_[5] > .45: continue
    n = "Sedge" if w_[6] > .3 or pick(wet, x, y) < 5 else ("Heather" if t < .5 else "Grass_Tall" if t < .8 else "Sedge") if w_[7] > .35 else ("Grass" if t < .62 else "Grass_Tall" if t < .82 else "Meadow_Flowers") if w_[0] > .3 else ("Grass" if t < .5 else "Bilberry") if t < .7 else None
    if n: put(n, x, y, None, rng.uniform(0, 6.28), rng.uniform(.8, 1.35), group="Undergrowth"); small += 1
# A short carpet on every green, and along the paths: these spots are kept clear of trees and houses, not of grass
GREENS = {(round(a, 2), round(b, 2)) for a, b in [(P[n].x, P[n].y) for n in P] + [(m.x + 2, m.y + 8), (l.x - 6, l.y - 4), (KR.x, KR.y)]}; WALLS = [t_ for t_ in TAKEN if (round(t_[0], 2), round(t_[1], 2)) not in GREENS]
heart = [(o.x, o.y, 44) for o in homes] + [(l.x - 6, l.y - 4, 34), (KR.x, KR.y, 26)]; lawn = 0
for gx in np.arange(-450, 450, 2.1):
    for gy in np.arange(-450, 450, 2.1):
        x, y = gx + rng.uniform(-.8, .8), gy + rng.uniform(-.8, .8); road = pick(TRAIL, x, y); green = any((x - a) ** 2 + (y - b) ** 2 < r * r for a, b, r in heart)
        if not (green or road < 7.5) or road < 1.5 or pick(H, x, y) < 1.9 or pick(LAKE, x, y) or pick(RIVER, x, y) or pick(SLOPE, x, y) > .7: continue
        w_ = pick(SP, x, y)
        if w_[3] + w_[4] + w_[5] > .5 or any((x - a) ** 2 + (y - b) ** 2 < (r - .4) ** 2 for a, b, r in WALLS): continue
        t = rng.random(); n = "Pebbles" if t < .05 else "Fern" if t < .20 and not green and w_[0] < .5 else "Lawn"; put(n, x, y, None, rng.uniform(0, 6.28), rng.uniform(.8, 1.25), group="Undergrowth"); lawn += 1
print("TREES lawn", lawn)
print("TREES", trees, "small", small, "all", len(PLACED))
json.dump(PLACED, open(os.path.join(SRC, "placed.json"), "w"))

# ---- Ground, sea, lake and river ----
def sheet(name, xs, ys, zs, m, colours=None):
    r, c = zs.shape; me = bpy.data.meshes.new(name); co = np.stack([np.broadcast_to(xs, zs.shape), np.broadcast_to(ys[:, None], zs.shape), zs], -1).reshape(-1, 3); i = np.arange(r * c).reshape(r, c); f = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4)
    me.vertices.add(len(co)); me.vertices.foreach_set("co", co.ravel().astype("f4")); me.loops.add(f.size); me.loops.foreach_set("vertex_index", f.ravel()); me.polygons.add(len(f)); me.polygons.foreach_set("loop_start", np.arange(0, f.size, 4)); me.update(); me.validate()
    if colours is not None: a = me.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT'); a.data.foreach_set("color", np.concatenate([(colours.reshape(-1, 3) / 255.0) ** 2.2, np.ones((r * c, 1))], 1).ravel().astype("f4"))
    me.materials.append(m); o = bpy.data.objects.new(name, me); col("Land").objects.link(o); return o
def ground():
    """Eight painted grounds, blended by height so stones stand clear of moss instead of fading into it, then shaded by the island's own broad colours."""
    m = MATS["Ground"] = bpy.data.materials.new("Ground"); m.use_nodes = True; w = Net(m.node_tree); b = m.node_tree.nodes["Principled BSDF"]; geo = w.n("NewGeometry"); pos = geo.outputs["Position"]; uv = w.vec('ADD', w.vec('SCALE', pos, 1 / 1025), (.5, .5, 0)); S_ = []
    for i in SPLAT: t = w.tex(i, uv, wrap='EXTEND'); q = w.n("SeparateColor"); w.put(q.inputs[0], t.outputs[0]); S_ += [*q.outputs[:3], t.outputs[1]]
    C, Nm, T = [], [], []
    for n, size, s_ in zip(LAYERS, (3.2, 3.0, 3.4, 3.6, 9.0, 3.4, 4.0, 4.2), S_): box = n == "Cliff"; p = w.vec('SCALE', pos, 1 / size); C.append(w.tex(n + "_BaseColor.jpg", p, box=box).outputs[0]); Nm.append(w.tex(n + "_Normal.png", p, True, box=box).outputs[0]); h_ = w.n("SeparateColor"); w.put(h_.inputs[0], w.tex(n + "_Mask.png", p, True, box=box).outputs[0]); T.append(w.math('POWER', w.math('MULTIPLY', s_, w.math('ADD', h_.outputs[2], .35)), 3.0))
    r = LAYERS.index("Cliff"); far = w.vec('SCALE', pos, 1 / 25.0); patch = w.step(w.noise(pos, .06, 4), .40, .60); C[r] = w.mix(patch, C[r], w.tex("Cliff_BaseColor.jpg", far, box=True).outputs[0]); Nm[r] = w.mix(patch, Nm[r], w.tex("Cliff_Normal.png", far, True, box=True).outputs[0])      # the rock at two sizes in patches, so no pattern repeats down a cliff
    tot = T[0]; c = C[0]; nn = Nm[0]
    for t, a, d in zip(T[1:], C[1:], Nm[1:]): tot = w.math('ADD', tot, t); f = w.math('DIVIDE', t, w.math('MAXIMUM', tot, 1e-6)); c = w.mix(f, c, a); nn = w.mix(f, nn, d)
    big = w.noise(pos, .035, 3); c = w.mix(1.0, c, w.mix(big, (.80, .84, .86, 1), (1.16, 1.12, 1.0, 1)), 'MULTIPLY'); c = w.mix(.30, c, w.mix(1.0, w.tex(MACRO, uv, wrap='EXTEND').outputs[0], (1.1, 1.1, 1.0, 1), 'MULTIPLY')); wetness = w.step(w.math('SUBTRACT', w.n("SeparateXYZ").outputs[2], 0.0), .75, .15); z_ = w.n("SeparateXYZ"); w.put(z_.inputs[0], pos); wetness = w.step(w.math('MULTIPLY', z_.outputs[2], -1.0), -.75, -.12); w.put(b.inputs["Base Color"], w.mix(w.math('MULTIPLY', wetness, .5), c, (.03, .035, .035, 1))); w.put(b.inputs["Roughness"], w.math('SUBTRACT', .92, w.math('MULTIPLY', wetness, .6))); nm = w.n("NormalMap"); nm.inputs[0].default_value = .65; w.put(nm.inputs[1], nn); w.put(b.inputs["Normal"], nm.outputs[0]); finish(w, m, b.outputs[0]); return m
g = ground()
axis = np.linspace(-HALF, HALF, N); o_ = sheet("Ground", axis, axis, H.astype(float), g); o_.data.polygons.foreach_set("use_smooth", np.ones(len(o_.data.polygons), bool)); u_ = o_.data.uv_layers.new(name="UVMap"); li = np.empty(len(o_.data.loops), int); o_.data.loops.foreach_get("vertex_index", li); co = np.empty(len(o_.data.vertices) * 3); o_.data.vertices.foreach_get("co", co); u_.data.foreach_set("uv", co.reshape(-1, 3)[li, :2].ravel().astype("f4"))
def water(name, lake=False):
    """Dark peaty water, clearer and greener in the shallows, with a thin broken line of foam where it meets the shore."""
    m = MATS[name] = bpy.data.materials.new(name); m.use_nodes = True; w = Net(m.node_tree); b = m.node_tree.nodes["Principled BSDF"]; pos = w.n("NewGeometry").outputs["Position"]; z_ = w.n("SeparateXYZ"); w.put(z_.inputs[0], pos); q = w.n("SeparateColor"); w.put(q.inputs[0], w.tex(DEEP, w.vec('ADD', w.vec('SCALE', pos, 1 / 1025), (.5, .5, 0)), wrap='EXTEND').outputs[0]); d = w.math('SUBTRACT', z_.outputs[2], q.outputs[0]); c = w.mix(w.step(d, 0.0, 5.0), (.060, .115, .095, 1), (.010, .034, .040, 1)); n1 = w.noise(pos, 1.6, 4)
    foam = w.math('MULTIPLY', w.step(w.math('ADD', w.math('MULTIPLY', d, -1.0), w.math('MULTIPLY', w.math('SUBTRACT', n1, .5), .9)), -.30, -.08), 0.0 if lake else .75); w.put(b.inputs["Base Color"], w.mix(foam, c, (.62, .68, .66, 1))); w.put(b.inputs["Roughness"], w.math('ADD', .06, w.math('MULTIPLY', foam, .6))); bu = w.n("Bump"); bu.inputs["Strength"].default_value = .12 if lake else .28; bu.inputs["Distance"].default_value = .4; w.put(bu.inputs["Height"], w.math('ADD', w.noise(pos, .35, 4), w.math('MULTIPLY', w.noise(pos, 1.7, 3), .3))); w.put(b.inputs["Normal"], bu.outputs[0]); finish(w, m, b.outputs[0]); return m
w = water("Sea_Water"); still_water = water("Still_Water", True)
big = np.array([-4000.0, 4000.0]); sheet("Sea", big, big, np.zeros((2, 2)), w); sheet("Lake", np.array([c.x - 105, c.x + 105]), np.array([c.y - 80, c.y + 80]), np.full((2, 2), L), still_water)
me = bpy.data.meshes.new("River"); v = []; f = []
for i in range(len(rl) - 1):
    d = Vector(rl[i + 1]) - Vector(rl[i]); n_ = Vector((-d.y, d.x)).normalized() * (5.2 + 3.2 * i / len(rl)); zz = max(float(bed[i]) - 0.15, 0.02); v += [(rl[i][0] + n_.x, rl[i][1] + n_.y, zz), (rl[i][0] - n_.x, rl[i][1] - n_.y, zz)]
    if i: f.append((2 * i - 2, 2 * i - 1, 2 * i + 1, 2 * i))
me.from_pydata(v, [], f); me.materials.append(still_water); col("Land").objects.link(bpy.data.objects.new("River", me))

# ---- Light: a low, pale sun behind mist ----
W = bpy.data.worlds.new("Sky"); S.world = W; W.use_nodes = True; w = Net(W.node_tree); bg = W.node_tree.nodes["Background"]; tc = w.n("TexCoord").outputs["Generated"]; sp = w.n("SeparateXYZ"); w.put(sp.inputs[0], tc); rp = w.n("ValToRGB"); rp.name = "Ramp"; w.put(rp.inputs[0], sp.outputs[2]); RAMP = rp.color_ramp; RAMP.elements[0].position = 0.02; RAMP.elements[1].position = 0.6
flat = w.n("CombineXYZ"); hz = w.math('ADD', w.math('MAXIMUM', sp.outputs[2], 0.0), .22); w.put(flat.inputs[0], w.math('DIVIDE', sp.outputs[0], hz)); w.put(flat.inputs[1], w.math('DIVIDE', sp.outputs[1], hz)); cloud = w.math('MULTIPLY', w.step(w.noise(flat.outputs[0], .75, 6), .46, .70), w.step(sp.outputs[2], .04, .30)); lit = w.n("RGB"); lit.name = "Lit"; glow = w.n("RGB"); glow.name = "Glow"; to = w.math('MAXIMUM', w.vec('DOT_PRODUCT', tc, tuple(kit.SUN)), 0.0); c_ = w.mix(w.math('MULTIPLY', cloud, .8), rp.outputs[0], lit.outputs[0]); c_ = w.mix(w.math('MULTIPLY', w.math('POWER', to, 6.0), .65), c_, glow.outputs[0]); w.put(bg.inputs[0], c_)
su = bpy.data.lights.new("Sun", 'SUN'); su.angle = 0.03; sun = bpy.data.objects.new("Sun", su); S.collection.objects.link(sun); sun.rotation_euler = kit.SUN.to_track_quat('Z', 'Y').to_euler()
cd = bpy.data.cameras.new("Cam"); cam = bpy.data.objects.new("Cam", cd); S.collection.objects.link(cam); S.camera = cam; cd.clip_end = 6000; cd.clip_start = 0.1
SHOTS = {}
def shot(name, eye, look, lens, m, above=False):
    """Only notes the view: shoot.py takes the picture, because the pictures only need the saved file."""
    e = Vector(eye); l = Vector(look)
    if above: e.z += max(h(e.x, e.y), 0); l.z += max(h(l.x, l.y), 0)
    SHOTS[name] = dict(eye=list(e), look=list(l), lens=lens, mood=m)
shot("island", (-400, -900, 420), (0, -40, 10), 36, "map"); hx = docks[1] if len(docks) > 1 else shore[0]
shot("harbour", (hx.x + 34, hx.y - 82, 9), (m.x + 4, m.y, 9), 30, "day"); shot("harbour_dusk", (hx.x - 4, hx.y - 60, 4.5), (m.x + 3, m.y + 10, 10), 28, "dusk")
shot("street", (m.x - 7, m.y - 9, 1.7), (m.x + 3, m.y + 24, 6.0), 21, "day", True); f_ = P["Fernhollow"]; shot("fernhollow", (f_.x + 8, f_.y - 9, 1.8), (f_.x - 4, f_.y + 10, 3.4), 20, "dusk", True)
s_ = still[len(still) // 2]; q = c + (s_ - c) * 0.1; shot("stillmere", (q.x, q.y, L + 3.0), (s_.x, s_.y, L + 4.2), 24, "day"); t_ = P["Turfell"]; tf = [Vector((x, y)) for n, x, y, *_ in PLACED if n == "Turfhouse"]; best = max(tf, key=lambda q: sum(1 / (1 + (q - o).length) for o in tf)); d_ = (t_ - best).normalized(); e_ = t_ + d_ * 9 + Vector((-d_.y, d_.x)) * 5; shot("turfell", (e_.x, e_.y, 2.2), (best.x, best.y, 2.2), 19, "day", True)
k_ = P["Kelpwick"]; shot("kelpwick", (kx + 48, 44, 6), (k_.x + 6, k_.y - 4, 8), 30, "day"); shot("lanternfall", (l.x - 16, l.y - 27, 2.0), (l.x + 6, l.y + 14, 9), 19, "dusk", True); shot("mire", (mire.x + 26, mire.y - 30, 2.0), (mire.x - 14, mire.y + 18, 3.5), 24, "dusk", True); shot("ring", (KR.x + 1.5, KR.y - 8.5, 1.8), (KR.x - 1, KR.y + 6, 3.2), 17, "mist", True)
line = next(r[2] for r in ROADS if r[0] == "Fernhollow" and r[1] == "Turfell"); i = int(len(line) * 0.20); shot("forest", tuple(line[i] + Vector((0, 0, 1.7))), tuple(line[i + 9] + Vector((0, 0, 3.4))), 22, "mist")
S["shots"] = json.dumps(SHOTS); S["placed"] = json.dumps(PLACED)
S.render.engine = "CYCLES"; bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True); print("SAVED")
