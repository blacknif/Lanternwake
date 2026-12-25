# Lanternwake - Mistwood/villages.py
# The villages in the anime look, each its own scene (the game streams the island in pieces the same way):
#   Mossbarrow the main town, with a canal and a church square (its layout is in town.py)
#   Kelpwick   a little Copenhagen-style fishing harbour, with red cabins standing in the water
#   Fernhollow woodcutters' log cabins in the misty forest
#   Stillmere  dark timber houses on posts in the lake (its layout is in lakeside.py)
#   Turfell    stone cottages under living grass roofs
#   Lanternfall the great lighthouse and the Mossbound Warden's arena; TheMire a drowned wood; KeepersRing the first keepers' ruins
#   blender -b --factory-startup -P villages.py -- <land folder> <village> <blend file> <picture folder> [size] [views or "none"]
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
A = sys.argv[sys.argv.index("--") + 1:]; SRC, NAME = A[:2]
if NAME not in ("Kelpwick", "Mossbarrow", "Stillmere", "Fernhollow", "Turfell", "Lanternfall", "TheMire", "KeepersRing"): os.environ["MIST"] = "1"
from landkit import *
from lamps import *
import json
Z = np.load(os.path.join(SRC, "land.npz")); INFO = json.load(open(os.path.join(SRC, "places.json"))); H = Z["H"].astype(float); LAKE, RIVER, TRAIL = Z["lake"] > 0, Z["river"] > 0, Z["trail"]; HALF = 512; PI = math.pi; rng = np.random.default_rng(len(NAME)); PLACED = json.load(open(os.path.join(SRC, "placed.json"))); C = Vector((*INFO["places"][{"TheMire": "The Mire", "KeepersRing": "Keeper's Ring"}.get(NAME, NAME)]["at"], 0)); LAKEZ = INFO["lake"]["level"]
YY, XX = np.mgrid[0:1025, 0:1025].astype(float) - HALF
def soft(t): t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)
at = lambda f, x, y: f[int(min(max(y + HALF, 0), 1024)), int(min(max(x + HALF, 0), 1024))]
if NAME == "Kelpwick":
    LEVEL = 2.5; out = np.maximum(np.maximum(268 - XX, XX - 336), np.maximum(34 - YY, YY - 98)); w = soft(1 - out / 13); HT = H * (1 - w) + LEVEL * w; HT = np.where((XX > 336) & (YY > 36) & (YY < 97), np.minimum(H, -3.5), HT); REACH = 78; MID = Vector((318, 72, 0)); PAVE = [(326.4, 336.4, 36, 97), (296, 336, 66.5, 77.5), (296.5, 311, 48, 97)]
elif NAME == "Mossbarrow": LEVEL = 2.4; HT = H; REACH = 96; MID = Vector((-80, -272, 0)); PAVE = []
elif NAME == "Stillmere": HT = H; REACH = 80; MID = Vector((20, 32, 0)); PAVE = []
elif NAME == "Fernhollow": HT = H; REACH = 66; MID = Vector((-294, -28, 0)); PAVE = []
elif NAME == "Turfell": HT = H; REACH = 66; MID = Vector((-120, 212, 0)); PAVE = []
elif NAME == "Lanternfall": HT = H; REACH = 66; MID = Vector((146, 386, 0)); PAVE = []
elif NAME == "TheMire": HT = H; REACH = 80; MID = Vector((236, -176, 0)); PAVE = []; BOG = .72
elif NAME == "KeepersRing": HT = H; REACH = 44; MID = Vector((-331, 173, 0)); PAVE = []
else: LEVEL, wide = {"Fernhollow": (27.3, 54), "Turfell": (52.4, 54), "Lanternfall": (29.4, 38), "KeepersRing": (43.7, 24)}[NAME]; w = soft(1 - (np.hypot(XX - C.x, YY - C.y) - wide) / 18); HT = H * (1 - w) + LEVEL * w; REACH = 74; MID = C; PAVE = []
PLACES = os.path.join(SRC, "plan_Island.json"); PLACES = json.load(open(PLACES)) if os.path.exists(PLACES) else dict(villages=[]); PLAN = dict(np.load(os.path.join(SRC, "paths_Island.npz"))) if NAME in PLACES["villages"] else None      # where the roads, paving, rock and beach are (paths.py)
if PLAN: HT = PLAN["ground"].astype(float); TRAIL = np.pad(PLAN["road"], ((0, 1), (0, 1)), mode="edge")
def edge(k, x, y):
    """Metres to the nearest edge of the path, paving, rock or beach. Below 0 = standing on it."""
    f = PLAN[k]; u, v = min(max((x + HALF) * 2 - .5, 0), 2046.9), min(max((y + HALF) * 2 - .5, 0), 2046.9); i, j = int(u), int(v); u -= i; v -= j; return float((f[j, i] * (1 - u) + f[j, i + 1] * u) * (1 - v) + (f[j + 1, i] * (1 - u) + f[j + 1, i + 1] * u) * v)
def h(x, y): u, v = min(max(x + HALF, 0), 1023), min(max(y + HALF, 0), 1023); i, j = int(u), int(v); u -= i; v -= j; return float(HT[j, i] * (1 - u) * (1 - v) + HT[j, i + 1] * u * (1 - v) + HT[j + 1, i] * (1 - u) * v + HT[j + 1, i + 1] * u * v)
def paved(x, y): return -edge("paved", x, y) if PLAN else max([min(x - a, b - x, y - c, d - y) for a, b, c, d in PAVE] or [-99]) + .35 * noise.noise(Vector((x * .9, y * .9, 0)))
WALK = []      # extra little paths, from each door to the lane
def path_at(x, y):
    if PLAN: return edge("path", x, y)
    d = float(at(TRAIL, x, y)) - 1.4
    for a, b in WALK: t = max(0, min(1, (Vector((x, y)) - a).dot(b - a) / max((b - a).length_squared, .01))); d = min(d, (Vector((x, y)) - a - (b - a) * t).length - .75)
    if NAME in ("Fernhollow", "Turfell"): d = min(d, math.hypot(x - C.x, y - C.y) - 5.5)
    if NAME == "Lanternfall": d = min(d, math.hypot(x - C.x + 6, y - C.y + 4) - 15.5)
    if NAME == "KeepersRing": d = min(d, abs(math.hypot(x - C.x, y - C.y) - 7.5) - 1.0)
    return d + .55 * noise.noise(Vector((x * .6, y * .6, 0)))
FOOT = []; seedn = {"Kelpwick": 300, "Fernhollow": 400, "Stillmere": 500, "Turfell": 600}.get(NAME, 700); PAPER = ["WpBlue", "WpCream", "WpGreen", "WpRose", "WpPlum", "WpOchre", "WpClay"]; DOORS = ("Door", "DoorB", "Shutter")
LIFE = {"Kelpwick": ["fisher", "tavern", "tearoom", "captain", "family", "bakery", "fisher", "tailor", "lantern", "books", "fisher", "family", "painter", "fisher"], "Fernhollow": ["carver", "family", "tavern", "carver", "herbs", "lantern", "music", "family", "weaver", "carver", "books", "herbs", "painter", "family"], "Stillmere": ["fisher", "captain", "herbs", "family", "painter", "music", "tearoom", "fisher", "books", "family", "weaver", "herbs", "lantern", "carver"], "Turfell": ["dairy", "weaver", "family", "dairy", "herbs", "carver", "weaver", "tavern", "family", "dairy", "music", "bakery"]}.get(NAME, ["herbs"] if NAME == "TheMire" else ["captain", "lantern"])
def note(p, t, w, d): FOOT.append((Vector(p), t, w, d))
def home(p, t, style, w=None, d=None, water=None, link=None):
    i = len(FOOT); r = random.Random(seedn + i); w = w or r.uniform(5.7, 6.9); d = d or r.uniform(7.0, 8.2); cottage(p, t, style, LIFE[i % len(LIFE)], PAPER[(i * 3 + 1) % 7], seedn + i, w, d, r.uniform(2.6, 2.85), 0 * r.random(), r.choice(DOORS), water); note(p, t, w, d)
    f = Vector((math.sin(t), -math.cos(t))); q = Vector(p).xy + f * .8
    if link is not None: WALK.append((q, link(q)))
    if water is None and r.random() < .85: s_ = r.choice((1, -1)); g = Vector(p).xy + f * (1.0 if NAME == "Fernhollow" else .98 if NAME in ("Turfell", "Lanternfall") else .55) + Vector((math.cos(t), math.sin(t))) * s_ * (w / 2 - (.35 if NAME in ("Fernhollow", "Lanternfall") else .75)); stand(heap(seedn + i, r.sample(("barrel", "crate", "plant", "plant"), 2)), (g.x, g.y, h(g.x, g.y)), t)
def inside(x, y, pad=.3):
    for p, t, w, d in FOOT:
        dx, dy = x - p.x, y - p.y; u = dx * math.cos(t) + dy * math.sin(t); v = -dx * math.sin(t) + dy * math.cos(t)
        if abs(u) < w / 2 + pad and -1.0 - max(0, pad - 1) < v < d + pad: return True
    return False
VIEWS = {}; EXTRA = []; OPEN = []; DK = dock(); LP = crook()

# ---- Each village ----
if NAME == "Kelpwick":
    last = None
    def row(start, turn, length, tall):
        global last
        n = max(2, round(length / 6.2)); r = random.Random(int(length * 10)); W = [r.uniform(5.4, 7.2) for _ in range(n)]; W = [w * length / sum(W) for w in W]; ax = Vector((math.cos(turn), math.sin(turn), 0)); p = Vector((*start, LEVEL))
        for i_, w in enumerate(W):
            i = len(FOOT); wall = r.choice([c for c in WALLS if c != last]); last = wall; fl = r.randint(*tall); timber = r.random() < .25; bays = max(2, min(4, round(w / 2.05))); m = p + ax * w / 2; p = p + ax * w; theme = LIFE[i % len(LIFE)]
            house(m, turn, w - .02, fl, "Cream" if timber else wall, roof="Slate" if r.random() < .3 else "Tiles", bays=bays, gable=fl == 3 and not timber and r.random() < .4, timber=timber, awning=theme in ("bakery", "tearoom", "books", "tavern") and r.random() < .7, dormers=r.randint(1, 2), tall=r.uniform(3.2, 3.4), door=r.choice(DOORS), theme=theme, paper=PAPER[(i * 3) % 7], seed=seedn + i, swing=0 * r.random(), ends=((-1,) if i_ == 0 else ()) + ((1,) if i_ == n - 1 else ())); note(m, turn, w, 8.5)
    row((326.6, 40.5), PI / 2, 25.5, (2, 3)); row((326.6, 78), PI / 2, 18.5, (2, 3)); row((297, 49), PI / 2, 18, (2, 2))
    for y in (101, 111, 121):      # red cabins in the water north of the quay, doors to the land
        x = next(a for a, b in PLACES["cabins"] if b == y); home((x + 1.9, y, 1.9), -PI / 2, "rorbu", 5.8, 7.0, 0.0); k = M(); k.box((x + .2, y, 1.835), (3.6, 2.7, .12), "DeckWood"); k.done("Gangway", (0, 0, 0))
    k = M(); T_ = LEVEL + .12
    def wallbox(x0, x1, y0, y1, k=k): k.box(((x0 + x1) / 2, (y0 + y1) / 2, T_ - 3.2), (x1 - x0, y1 - y0, 6.2), "Stone"); k.box(((x0 + x1) / 2, (y0 + y1) / 2, T_), (x1 - x0 + .12, y1 - y0 + .12, .24), "Kerb")
    wallbox(336, 337, 35, 98); wallbox(337, 366, 33.6, 37.4); wallbox(362, 366, 37.4, 48); [k.tube((336.5, y, LEVEL + .2), (336.5, y, LEVEL + .8), .15, .19, "Iron", 8) for y in range(42, 96, 7)]; k.done("QuayWalls", (0, 0, 0)); stand(light_tower(), (364, 46, LEVEL + .2))
    for y in (57, 73, 88): [stand(DK, (340 + i * 6, y, 0), PI / 2) for i in range(3)]
    for i, (x, y, t, s_) in enumerate(((342, 60.6, PI / 2, 1), (350, 53.6, -PI / 2, 0), (345, 69.6, PI / 2, 2), (351, 76.7, -PI / 2, 5), (343, 91, PI / 2, 4), (350, 84.6, PI / 2, 1), (339.5, 80, .05, 3), (376, 66, .7, 0), (341.5, 45, PI / 2, 3))): stand(B_[s_], (x, y, .02), t)
    CF = [cafe("ClothRed"), cafe("ClothTeal"), cafe("AwnA")]; [stand(CF[i % 3], (x, y, LEVEL), i) for i, (x, y) in enumerate(((329.6, 46), (329.5, 58.5), (329.7, 84), (329.6, 91.5)))]; [stand(LP, (x, y, LEVEL)) for x, y in ((334.8, 40), (334.8, 52), (334.8, 65), (334.8, 80), (334.8, 94), (317, 67.3), (317, 76.7), (297.6, 72), (310.2, 95.8))]; RK = rack(); [stand(RK, (x, y, h(x, y)), t) for x, y, t in ((317.5, 103, .35), (324.5, 105.5, .35), (315.8, 109.5, .35), (322.8, 112, .35))]      # in two rows on the grass, well off the road; [stand(ST[i], (x, y, LEVEL), t) for i, x, y, t in ((1, 307.5, 62, -PI / 2), (3, 307.5, 83, -PI / 2))]; [stand(heap(40 + i, ("crate", "barrel", "crate")), (334.2, y, LEVEL), PI / 2) for i, y in enumerate((49, 69, 85))]
    VIEWS = {"front": ((374, 58, 4.2), (326, 74, 7), 26), "quay": ((333.0, 41.5, LEVEL + 1.7), (328.5, 80, LEVEL + 3), 20), "above": ((400, 20, 42), (322, 78, 0), 28)}
elif NAME == "Mossbarrow": from town import mossbarrow; VIEWS = mossbarrow(LEVEL, PLACES, note)
elif NAME == "Stillmere": from lakeside import stillmere; VIEWS = stillmere(LAKEZ, PLACES, h, home, lambda x, y: at(LAKE, x, y))
elif NAME == "Fernhollow":
    from woodland import fernhollow
    steep_ = lambda x, y: math.hypot(h(x + 1, y) - h(x - 1, y), h(x, y + 1) - h(x, y - 1)) / 2; VIEWS = fernhollow(PLACES, h, home, note, path_at, inside, steep_); OPEN = PLACES["fernhollow"]["greens"]
elif NAME == "Turfell":
    from moorland import turfell
    steep_ = lambda x, y: math.hypot(h(x + 1, y) - h(x - 1, y), h(x, y + 1) - h(x, y - 1)) / 2; VIEWS = turfell(PLACES, h, home, note, path_at, inside, steep_, edge); OPEN = PLACES["turfell"]["greens"]
elif NAME == "Lanternfall": from keepers import lanternfall; VIEWS = lanternfall(PLACES, h, home, note, LP); OPEN = PLACES["lanternfall"]["greens"]
elif NAME == "TheMire": from mire import themire; VIEWS = themire(PLACES, h, home, note, inside, path_at, tree); OPEN = PLACES["themire"]["greens"]
elif NAME == "KeepersRing": from keepers import keepersring; VIEWS = keepersring(PLACES, h, note, tree); OPEN = PLACES["keepersring"]["greens"]
else:
    kinds = ("Cabin", "Stabbur", "House_Tar") if NAME == "Fernhollow" else ("Turfhouse", "Stabbur"); style = "log" if NAME == "Fernhollow" else "turf"
    for n, x, y, z, t, s in PLACED:
        if n in kinds and math.hypot(x - C.x, y - C.y) < 58: t = math.radians(t); f = Vector((math.sin(t), -math.cos(t), 0)); p = Vector((x, y, 0)) + f * 3.8; home((p.x, p.y, h(p.x, p.y) - .02), t, style, link=lambda q: min([C.xy] + [Vector((a, b)) for a in np.arange(q.x - 20, q.x + 20, 1.5) for b in np.arange(q.y - 20, q.y + 20, 1.5) if at(TRAIL, a, b) < 2], key=lambda v: (v - q).length))
    stand(well(), (C.x, C.y, LEVEL), .5); lamps = 0
    for a in range(-60, 61, 2):
        for b in range(-60, 61, 2):
            x, y = C.x + a, C.y + b
            if 1.7 < at(TRAIL, x, y) - .8 < 2.7 and not inside(x, y, .8) and all((x - p.x) ** 2 + (y - p.y) ** 2 > 210 for p in EXTRA): EXTRA.append(Vector((x, y))); stand(LP, (x, y, h(x, y)))
    WP = woodpile(); FN = fence(); r = random.Random(7)
    for p, t, w, d in FOOT:
        side = Vector((math.cos(t), math.sin(t), 0)); back = Vector((-math.sin(t), math.cos(t), 0)); q = p + side * (w / 2 + 1.0) + back * 3.2
        if NAME == "Fernhollow" and not inside(q.x, q.y, .2): stand(WP, (q.x, q.y, h(q.x, q.y)), t + PI / 2 * 0)
        for i in range(4):
            q = p - side * (w / 2 + 2.2) + back * (-1 + i * 3.0)
            if NAME == "Turfell" and not inside(q.x, q.y, .8) and path_at(q.x, q.y) > 1: stand(FN, (q.x, q.y, h(q.x, q.y)), t + PI / 2)
    b_ = min(FOOT, key=lambda f_: abs((f_[0] - C).length - 17)); v = (b_[0] - C); v.z = 0; v.normalize(); s_ = Vector((-v.y, v.x, 0)); e = C - v * 11 + s_ * 4; e2 = b_[0] + Vector((math.sin(b_[1]), -math.cos(b_[1]), 0)) * 9 + s_ * 4
    VIEWS = {"front": ((e.x, e.y, LEVEL + 1.75), (C.x + v.x * 14, C.y + v.y * 14, LEVEL + 3.6), 20), "near": ((e2.x, e2.y, LEVEL + 1.7), (b_[0].x, b_[0].y, LEVEL + 2.6), 22), "above": ((C.x - v.x * 62 + 20, C.y - v.y * 62, LEVEL + 40), (C.x, C.y, LEVEL), 28)}
np.save(os.path.join(SRC, "ground_%s.npy" % NAME), HT.astype("f4")); json.dump([MID.x - REACH - 6, MID.x + REACH + 6, MID.y - REACH - 6, MID.y + REACH + 6], open(os.path.join(SRC, "ground_%s.json" % NAME), "w")); print("HOMES", NAME, len(FOOT))

# ---- Ground, trees, grass ----
def land(name, xs, ys, drop=None, fine=True):
    nx, ny = len(xs), len(ys); V = [(float(a), float(b), h(a, b) - (drop(a, b) if drop else 0)) for b in ys for a in xs]; me = bpy.data.meshes.new(name); i = np.arange(nx * ny).reshape(ny, nx); me.from_pydata(V, [], np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4).tolist())
    u = me.uv_layers.new(name="UVMap"); idx = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", idx); P_ = np.array(V); u.data.foreach_set("uv", P_[idx, :2].astype("f4").ravel()); gy, gx = np.gradient(P_[:, 2].reshape(ny, nx), ys, xs); steep = np.hypot(gx, gy).ravel(); quay = (P_[:, 0] > 334.5) & (P_[:, 1] > 35) & (P_[:, 1] < 98) if NAME == "Kelpwick" else np.zeros(len(P_), bool)
    if PLAN: pick = lambda k: np.array([soft(-edge(k, a, b) / .5 + .5) for a, b, _ in V]); crag, path, pave = pick("crag"), np.maximum(pick("path"), pick("beach")), pick("paved")
    else: crag = soft((steep - .62) / .22) * ~quay; path = np.array([soft(-path_at(a, b) / .5 + .5) for a, b, _ in V]) if fine else soft(1 - (np.array([at(TRAIL, a, b) for a, b, _ in V]) - 1.5)); path = np.maximum(path, soft(((1.5 if NAME != "TheMire" else .55) - P_[:, 2]) / .5) * (~quay | (P_[:, 2] < .8))); path = np.maximum(path, np.array([1.0 if at(LAKE, a, b) or at(RIVER, a, b) else 0 for a, b, _ in V])); pave = np.array([soft(paved(a, b) / .16 + .5) if fine else 0 for a, b, _ in V])
    for n_, v in (("Path", path), ("Crag", crag), ("Paved", pave)): me.attributes.new(n_, 'FLOAT', 'POINT').data.foreach_set("value", np.asarray(v, "f4"))
    me.materials.append(MATS["Lawn"]); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); return stand(me, (0, 0, 0))
R_ = REACH + 6; FINE = .6 if NAME == "Kelpwick" else 1.0; land("NearGround", np.arange(MID.x - R_, MID.x + R_ + .1, FINE), np.arange(MID.y - R_, MID.y + R_ + .1, FINE)); land("FarGround", np.arange(-500, 500.1, 8), np.arange(-500, 500.1, 8), lambda a, b: 9 if abs(a - MID.x) < R_ - 3 and abs(b - MID.y) < R_ - 3 else .5, False)
sea((MID.x - R_, MID.x + R_, MID.y - R_, MID.y + R_), h, .8)
if MIST: shafts((MID.x, MID.y, h(MID.x, MID.y)), R_ * 2.2)
SP = [spruce(1, 15, 2.9), spruce(2, 19, 3.4), spruce(3, 11, 2.4)]; SPF = [spruce(7, 17, 3.2, 340), spruce(8, 13, 2.7, 300)]; TR = [tree(1, "Leaf"), tree(5, "Leaf", 9), tree(2, "LeafB", 6.5)]; BU = [bush(i) for i in range(4)]; near = far = grass = 0
eyes = [Vector(v[0]).xy for v in VIEWS.values()]; looks = [Vector(v[1]).xy for v in VIEWS.values()]
def in_view(x, y):      # nothing right in front of the camera
    q = Vector((x, y))
    for e, l in zip(eyes, looks):
        t = (q - e).dot((l - e).normalized())
        if (q - e).length < 5 or (0 < t < 13 and (q - e - (l - e).normalized() * t).length < 3.4): return True
    return False
def steep(x, y): return max(math.hypot(h(x + q, y) - h(x - q, y), h(x, y + q) - h(x, y - q)) / (2 * q) for q in (1.0, 2.6))
def soil(x, y):
    """Trees need earth: a tree that would stand on bare rock moves to the nearest gentle spot, or goes."""
    if steep(x, y) < .48: return x, y
    for q in (2, 4, 6, 9):
        for i in range(12):
            a, b = x + q * math.cos(i * .5236), y + q * math.sin(i * .5236)
            if steep(a, b) < .45 and h(a, b) > 1.9 and path_at(a, b) > 1.6 and not at(LAKE, a, b) and not at(RIVER, a, b): return a, b
    return None
for n_, x, y, z, a_, s_ in PLACED:
    if not n_.startswith(("Spruce", "OldPine", "Alder", "Birch", "Giant")): continue
    spot = soil(x, y)
    if spot is None: continue
    if NAME == "Mossbarrow" and -153 < x < -9 and y < -203: continue      # the town plants its own trees, below
    x, y = spot; d = math.hypot(x - MID.x, y - MID.y); g = h(x, y) - .2
    if d < 150:
        if inside(x, y, 3.6 if n_.startswith(("Alder", "Birch")) else 2.6 if NAME == "Fernhollow" else 2.0) or any(math.hypot(x - a, y - b) < r_ for a, b, r_ in OPEN) or paved(x, y) > -1.5 or in_view(x, y) or (d < REACH and path_at(x, y) < 1.6) or (PLAN and min(edge("crag", x, y), edge("beach", x, y)) < .8) or g < (1.6 if NAME != "TheMire" else 2.4): continue
        stand((TR[near % 2] if n_.startswith(("Alder", "Birch")) else SP[2] if "Young" in n_ else SP[near % 2]), (x, y, g), math.radians(a_), s_ * (.62 if "Young" in n_ else .85 if n_.startswith(("Alder", "Birch")) else 1.35 if n_ == "Giant" else 1)); near += 1
    elif d < 420 and int(x * 7 + y * 3) % 2 == 0: stand(SPF[far % 2], (x, y, g - .4), math.radians(a_), s_ * 1.25); far += 1
if NAME == "Mossbarrow":      # four trees on the square, and gardens behind the houses
    [stand(TR[i % 3], (x, y, LEVEL - .05), i, .85) for i, (x, y) in enumerate(((-86, -262), (-72, -262), (-86, -275), (-72, -275)))]; GARDEN = []
    clear = lambda x, y, pad: h(x, y) > 1.9 and min(-paved(x, y), path_at(x, y), edge("beach", x, y), edge("crag", x, y)) > pad and not inside(x, y, pad)
    for x, y in zip(rng.uniform(-148, -26, 800), rng.uniform(-322, -207, 800)):
        if clear(x, y, 2.6) and all((x - a) ** 2 + (y - b) ** 2 > 30 for a, b in GARDEN): GARDEN.append((x, y)); stand(TR[int(rng.integers(3))] if rng.random() < .8 else SP[2], (x, y, h(x, y) - .05), x, rng.uniform(.65, 1.05))
    for x, y in zip(rng.uniform(-148, -26, 420), rng.uniform(-322, -207, 420)):
        if clear(x, y, 2.6): stand(BU[int(rng.integers(2)) + 2 * (int(abs(x) * 7) % 2)], (x, y, h(x, y)), x, rng.uniform(.8, 1.3))
CL = [clump(i, 60, .50, .30, 4) for i in range(3)] + [clump(9, 46, .42, .46, 4)]; F = [flower("White"), flower("PetalB"), flower("PetalA"), clover(1), clover(2), bluebell(), seedheads(1), seedheads(2)]; ROCKS = []
for i in range(3):
    random.seed(i); k = M(); pts = [Vector((random.gauss(0, 1), random.gauss(0, 1), random.gauss(0, .7))).normalized() for _ in range(16)]; bm = bmesh.new(); [bm.verts.new((p.x * .8, p.y * .65, p.z * .6 + .2)) for p in pts]; bmesh.ops.convex_hull(bm, input=bm.verts); [k.face([v.co.copy() for v in f.verts], "Rocky", [(v.co.x + v.co.z, v.co.y + v.co.z * .5) for v in f.verts]) for f in bm.faces] if "Rocky" in MATS or not paint("Rocky", "Smooth", 2, "a6aab2") else None; ROCKS.append(k.done("Rock"))
step = .82
far_ = REACH + 6 if PLAN else REACH      # planned villages fill their whole square, and the island's own grass goes on from there (unity_pack.py)
for x in np.arange(MID.x - far_, MID.x + far_, step):
    for y in np.arange(MID.y - far_, MID.y + far_, step):
        a, b = x + rng.uniform(-.4, .4), y + rng.uniform(-.4, .4); z = h(a, b); out = math.hypot(a - MID.x, b - MID.y) / REACH
        if (not PLAN and (out > 1 or rng.random() < (out - .55) * 1.4)) or z < (1.7 if NAME != "TheMire" else BOG + .06) or paved(a, b) > -.12 or inside(a, b, .12) or path_at(a, b) < .30 or (PLAN and min(edge("crag", a, b), edge("beach", a, b)) < .15) or at(LAKE, a, b) or at(RIVER, a, b) or abs(h(a + 1, b) - h(a - 1, b)) > 1.4 or abs(h(a, b + 1) - h(a, b - 1)) > 1.4: continue
        t = noise.noise(Vector((a * .22, b * .22, 9))); stand(CL[3] if t > .22 and rng.random() < .5 else CL[grass % 3], (a, b, z - .02), rng.uniform(0, 6.28), rng.uniform(.9, 1.35) * (1 + t * .5), False); grass += 1; q = rng.random()
        if q < (.20 if t > .05 else .05): stand(F[int(rng.integers(len(F)))], (a + .2, b, z), a, rng.uniform(.9, 1.4))
        elif q > .984 and min(path_at(a, b), -paved(a, b)) < (3.3 if q > .992 else 1.7): continue      # bushes and boulders stay clear of where people walk
        elif q > .992 and not in_view(a, b): stand(BU[int(rng.integers(2)) + 2 * (int(abs(a) * 7) % 2)], (a, b, z), a, rng.uniform(.7, 1.3))
        elif q > .984: stand(ROCKS[int(rng.integers(3))], (a, b, z - .1), a, rng.uniform(.5, 1.5))
print("TREES near", near, "far", far, "grass", grass); light_rooms(); seen = set()
for q in EXTRA:      # glow from runes, lamps, mushrooms and the golden tree really lands on what is near it
    if len(q) == 4: c_, e_ = {"rune": ((.35, 1, .88), 260), "lamp": ((1, .72, .40), 130), "cap": ((.4, .95, .85), 45), "gold": ((1, .74, .34), 1400)}[q[3]]; li = bpy.data.lights.new("Glow_" + q[3], 'POINT'); li.energy = e_; li.color = c_; li.shadow_soft_size = .4; o = bpy.data.objects.new("Glow_" + q[3], li); o.location = q[:3]; S.collection.objects.link(o)

for h_ in ROOMS:
    if h_["theme"] not in seen: seen.add(h_["theme"]); VIEWS["room_" + h_["theme"]] = room_view(h_)
def tidy():
    """No rock or tree inside a house, no tree growing out of a boulder or out of another tree's trunk."""
    bpy.context.view_layer.update(); W = [o for o in S.objects if o.type == 'MESH']; gone = 0; stem = {}; corners = lambda o: [o.matrix_world @ Vector(c) for c in o.bound_box]
    homes = [([min(c[a] for c in corners(o)) for a in (0, 1)], [max(c[a] for c in corners(o)) for a in (0, 1)]) for o in W if o.name.startswith(("House_", "Cottage_", "Cafe", "Stall", "HarbourLight", "FishRack", "StreetLamp", "Well", "Church", "Fountain", "Bridge", "Stabbur", "SawShed", "CharcoalKiln", "BurnersHut", "FireGreen", "LogDeck", "PlankStack", "LogCart", "WoodGate", "Woodpile", "Windmill", "DryWall", "SheepFold", "HayStack", "Hesje", "KalePatch", "Skeps", "WoolLine", "DairyBench", "TurfBank", "StoneGate", "Trough", "LightTower", "Arena", "RuinWall", "RuinArch", "Pillar", "LanternTree", "OilStore", "FogBell", "Flagstaff", "SeaBench", "Spyglass", "BogTower", "BogShelter", "BogFire", "MireNest", "FallenTree", "StandingStone", "FirstLantern", "MirrorRim", "LostLantern"))]      # (the trees on the square stand in their own Planters)
    for o in sorted((o for o in W if o.name.startswith(("Rock", "Spruce", "Tree", "Bush"))), key=lambda o: o.name.startswith("Rock") + 2 * o.name.startswith("Bush")):      # trees first, then the rocks give way
        p = o.matrix_world.translation.copy(); rock = o.name.startswith(("Rock", "Bush")); r = max(o.dimensions.x, o.dimensions.y) * .5 if rock else .45; cell = (int(p.x // 8), int(p.y // 8))
        near = any(math.hypot(p.x - q.x, p.y - q.y) < r + e for i in (-1, 0, 1) for j in (-1, 0, 1) for q, e in stem.get((cell[0] + i, cell[1] + j), ()))
        if near or any(a[0] - r < p.x < b[0] + r and a[1] - r < p.y < b[1] + r for a, b in homes): bpy.data.objects.remove(o); gone += 1
        else: stem.setdefault(cell, []).append((p, r))
    print("TIDY took away", gone, "of", sum(map(len, stem.values())) + gone)
tidy()
want = None if len(A) < 6 else [] if A[5] == "none" else A[5].split(","); finish(A[2], A[3], float(A[4]) if len(A) > 4 else 1, VIEWS, want)
