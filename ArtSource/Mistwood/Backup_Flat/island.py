# Lanternwake - Mistwood/island.py
# Joins the finished places into one island to look around in: the ground, river, roads and forest between them are made here,
# and each place's own scene file is dropped in where it belongs. Close-up grass is thinned so the file stays light.
#   blender -b --factory-startup -P island.py -- <land folder> <blend folder> <blend file> <picture folder> [size] [views or "none"]
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); os.environ["FAR"] = "1"
from landkit import *
import json, re
A = sys.argv[sys.argv.index("--") + 1:]; SRC, SCENES = A[:2]; Z = np.load(os.path.join(SRC, "land.npz")); PLACED = json.load(open(os.path.join(SRC, "placed.json"))); INFO = json.load(open(os.path.join(SRC, "places.json"))); H = Z["H"].astype(float); HALF = 512; rng = np.random.default_rng(3); random.seed(3)
NAMES = ["Mossbarrow", "Kelpwick", "Fernhollow", "Stillmere", "Turfell", "Lanternfall", "TheMire", "KeepersRing"]; BOX = {n: json.load(open(os.path.join(SRC, "ground_%s.json" % n))) for n in NAMES}; HT = H.copy()
for n in NAMES: g = np.load(os.path.join(SRC, "ground_%s.npy" % n)); HT = np.where(np.abs(g - H) > .01, g, HT)
at = lambda f, x, y: f[int(min(max(y + HALF, 0), 1024)), int(min(max(x + HALF, 0), 1024))]; soft = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))
def h(x, y): u, v = min(max(x + HALF, 0), 1023), min(max(y + HALF, 0), 1023); i, j = int(u), int(v); u -= i; v -= j; return float(HT[j, i] * (1 - u) * (1 - v) + HT[j, i + 1] * u * (1 - v) + HT[j + 1, i] * (1 - u) * v + HT[j + 1, i + 1] * u * v)
near = lambda x, y, pad=0: any(a - pad < x < b + pad and c - pad < y < d + pad for a, b, c, d in BOX.values())

# ---- The nine places, from their own files ----
SKIP = ("FarGround", "Sea", "Cam", "Sun", "RoomLamp", "RoomFill"); GROUND = ("NearGround", "TownGround", "Lake", "Bog"); FIRST = dict(MATS); base = lambda n: re.sub(r"\.\d+$", "", n)
for n in NAMES:
    a, b, c, d = BOX[n]
    with bpy.data.libraries.load(os.path.join(SCENES, n + ".blend")) as (src, dst): dst.objects = [o for o in src.objects if base(o) not in SKIP and not o.startswith("Glow_") and not (o.startswith("Clump") and random.random() > .10) and not (base(o) == "Flower" and random.random() > .3)]
    group = bpy.data.collections.new(n); S.collection.children.link(group); kept = 0; gone = []
    for o in dst.objects:
        if base(o.name) not in GROUND + ("QuayWalls", "PlankWalk", "Gangway") and base(o.name).startswith(("Spruce", "Tree")) and not (a < o.location.x < b and c < o.location.y < d): gone.append(o); continue
        group.objects.link(o); kept += 1
    bpy.data.batch_remove(gone); print("PLACE", n, kept, flush=True)
for m in list(bpy.data.materials):
    f = FIRST.setdefault(base(m.name), m)
    if f is not m: m.user_remap(f); bpy.data.materials.remove(m)
bpy.data.orphans_purge(do_recursive=True)

# ---- Ground, water ----
xs = ys = np.arange(-500, 500.1, 2.0); n_ = len(xs); X, Y = np.meshgrid(xs, ys); I_ = (Y + HALF).astype(int), (X + HALF).astype(int); Q = HT[I_] - .12
for a, b, c, d in BOX.values(): Q -= 5.0 * ((X > a + 2.5) & (X < b - 2.5) & (Y > c + 2.5) & (Y < d - 2.5))
me = bpy.data.meshes.new("IslandGround"); i = np.arange(n_ * n_).reshape(n_, n_); me.from_pydata(np.stack([X, Y, Q], -1).reshape(-1, 3).tolist(), [], np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4).tolist()); u = me.uv_layers.new(name="UVMap"); idx = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", idx); u.data.foreach_set("uv", np.stack([X, Y], -1).reshape(-1, 2)[idx].astype("f4").ravel())
gy, gx = np.gradient(HT[I_], 2.0); crag = soft((np.hypot(gx, gy) - .62) / .22); path = np.maximum(soft(1.35 - Z["trail"][I_] / 1.6), soft((1.5 - HT[I_]) / .5)); path = np.maximum(path, ((Z["lake"] > 0) | (Z["river"] > 0))[I_] * 1.0)
for k_, v in (("Path", path), ("Crag", crag), ("Paved", path * 0)): me.attributes.new(k_, 'FLOAT', 'POINT').data.foreach_set("value", v.astype("f4").ravel())
me.materials.append(MATS["Lawn"]); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); stand(me, (0, 0, 0))
k = M(); k.face([(-2500, -2500, 0), (2500, -2500, 0), (2500, 2500, 0), (-2500, 2500, 0)], "Water", [(0, 0), (1, 0), (1, 1), (0, 1)]); k.done("Sea", (0, 0, 0))
k = M(); rl, bed = [Vector(p) for p in Z["river_line"]], Z["river_bed"]; e = []
for i in range(len(rl)): t = (rl[min(i + 1, len(rl) - 1)] - rl[max(i - 1, 0)]).normalized(); q = Vector((-t.y, t.x)) * (5.2 + 3.2 * i / len(rl)); z = max(float(bed[i]) - .15, .02); e.append(((*(rl[i] + q), z), (*(rl[i] - q), z)))
[k.face([a[1], b[1], b[0], a[0]], "Water", [(0, 0)] * 4) for a, b in zip(e, e[1:])]; k.done("River", (0, 0, 0))

# ---- Forest, stones, lamps and bridges between the places ----
SP = [spruce(1, 15, 2.9, 900), spruce(2, 19, 3.4, 900), spruce(3, 11, 2.4, 700)]; TR = [tree(1, "Leaf"), tree(5, "Leaf", 9), tree(2, "LeafB", 6.5)]; BU = [bush(1), bush(2)]; LP = street_lamp(); BR = bridge(); wild = bpy.data.collections.new("Wild"); S.collection.children.link(wild); ROCK = next((o.data for o in bpy.data.objects if base(o.name) == "Rock"), None); n = 0
def put(me, p, t=0, s=1): o = bpy.data.objects.new(me.name, me); o.location = p; o.rotation_euler.z = t; o.scale = (s,) * 3; wild.objects.link(o)
for m, x, y, z, a, s in PLACED:
    if near(x, y, -1) and m != "Bridge": continue
    g = h(x, y) - .2; a = math.radians(a)
    if m.startswith(("Spruce", "OldPine", "Giant")): put(SP[2] if "Young" in m else SP[n % 2], (x, y, g), a, s * (.62 if "Young" in m else 1.35 if m == "Giant" else 1))
    elif m.startswith(("Alder", "Birch")): put(TR[2] if n % 9 == 0 else TR[n % 2], (x, y, g), a, s * .85)
    elif m == "Bridge": put(BR, (x, y, z), a)
    elif m == "LampPost": put(LP, (x, y, g + .2), a)
    elif m.startswith("Rock") and n % 2: put(ROCK, (x, y, g), a, min(4, s * 1.4))
    elif m in ("Bilberry", "Fern") and n % 9 == 0: put(BU[n % 2], (x, y, g + .2), a, rng.uniform(.6, 1.1))
    n += 1
print("WILD", len(wild.objects), "ALL", len(bpy.data.objects)); C = INFO["places"]
VIEWS = {"island": ((-620, -760, 470), (10, -10, 0), 33), "harbour": ((-190, -470, 62), (-40, -200, 20), 26), "east": ((560, 250, 120), (150, 60, 20), 28), "north": ((40, 660, 190), (30, 120, 20), 28)}
want = None if len(A) < 6 else [] if A[5] == "none" else A[5].split(","); finish(A[2], A[3], float(A[4]) if len(A) > 4 else 1, VIEWS, want)
