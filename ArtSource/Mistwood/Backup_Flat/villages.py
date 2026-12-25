# Lanternwake - Mistwood/villages.py
# The four smaller villages in the anime look, each its own scene (the game streams the island in pieces the same way):
#   Kelpwick   a little Copenhagen-style fishing harbour, with red cabins standing in the water
#   Fernhollow woodcutters' log cabins in the misty forest
#   Stillmere  dark timber houses on posts in the lake
#   Turfell    stone cottages under living grass roofs
#   Lanternfall the great lighthouse and the Mossbound Warden's arena; TheMire a drowned wood; KeepersRing the first keepers' ruins
#   blender -b --factory-startup -P villages.py -- <land folder> <village> <blend file> <picture folder> [size] [views or "none"]
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
A = sys.argv[sys.argv.index("--") + 1:]; SRC, NAME = A[:2]
if NAME != "Kelpwick": os.environ["MIST"] = "1"
from landkit import *
import json
Z = np.load(os.path.join(SRC, "land.npz")); INFO = json.load(open(os.path.join(SRC, "places.json"))); H = Z["H"].astype(float); LAKE, RIVER, TRAIL = Z["lake"] > 0, Z["river"] > 0, Z["trail"]; HALF = 512; PI = math.pi; rng = np.random.default_rng(len(NAME)); PLACED = json.load(open(os.path.join(SRC, "placed.json"))); C = Vector((*INFO["places"][{"TheMire": "The Mire", "KeepersRing": "Keeper's Ring"}.get(NAME, NAME)]["at"], 0)); LAKEZ = INFO["lake"]["level"]
YY, XX = np.mgrid[0:1025, 0:1025].astype(float) - HALF
def soft(t): t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)
at = lambda f, x, y: f[int(min(max(y + HALF, 0), 1024)), int(min(max(x + HALF, 0), 1024))]
if NAME == "Kelpwick":
    LEVEL = 2.5; out = np.maximum(np.maximum(268 - XX, XX - 336), np.maximum(34 - YY, YY - 98)); w = soft(1 - out / 13); HT = H * (1 - w) + LEVEL * w; HT = np.where((XX > 336) & (YY > 36) & (YY < 97), np.minimum(H, -3.5), HT); REACH = 78; MID = Vector((318, 72, 0)); PAVE = [(326.4, 336.4, 36, 97), (296, 336, 66.5, 77.5), (296.5, 311, 48, 97)]
elif NAME == "Stillmere": HT = H; REACH = 100; MID = Vector((50, 40, 0)); PAVE = []
elif NAME == "TheMire": HT = H; REACH = 80; MID = C; PAVE = []; BOG = .72
else: LEVEL, wide = {"Fernhollow": (27.3, 54), "Turfell": (52.4, 54), "Lanternfall": (29.4, 38), "KeepersRing": (43.7, 24)}[NAME]; w = soft(1 - (np.hypot(XX - C.x, YY - C.y) - wide) / 18); HT = H * (1 - w) + LEVEL * w; REACH = 74; MID = C; PAVE = []
def h(x, y): u, v = min(max(x + HALF, 0), 1023), min(max(y + HALF, 0), 1023); i, j = int(u), int(v); u -= i; v -= j; return float(HT[j, i] * (1 - u) * (1 - v) + HT[j, i + 1] * u * (1 - v) + HT[j + 1, i] * (1 - u) * v + HT[j + 1, i + 1] * u * v)
def paved(x, y): return max([min(x - a, b - x, y - c, d - y) for a, b, c, d in PAVE] or [-99]) + .35 * noise.noise(Vector((x * .9, y * .9, 0)))
WALK = []      # extra little paths, from each door to the lane
def path_at(x, y):
    d = float(at(TRAIL, x, y)) - 1.4
    for a, b in WALK: t = max(0, min(1, (Vector((x, y)) - a).dot(b - a) / max((b - a).length_squared, .01))); d = min(d, (Vector((x, y)) - a - (b - a) * t).length - .75)
    if NAME in ("Fernhollow", "Turfell"): d = min(d, math.hypot(x - C.x, y - C.y) - 5.5)
    if NAME == "Lanternfall": d = min(d, math.hypot(x - C.x + 6, y - C.y + 4) - 15.5)
    if NAME == "KeepersRing": d = min(d, abs(math.hypot(x - C.x, y - C.y) - 7.5) - 1.0)
    return d + .55 * noise.noise(Vector((x * .6, y * .6, 0)))
FOOT = []; seedn = {"Kelpwick": 300, "Fernhollow": 400, "Stillmere": 500, "Turfell": 600}.get(NAME, 700); PAPER = ["WpBlue", "WpCream", "WpGreen", "WpRose", "WpPlum", "WpOchre", "WpClay"]; DOORS = ("Door", "DoorB", "Shutter")
LIFE = {"Kelpwick": ["fisher", "tavern", "tearoom", "captain", "family", "bakery", "fisher", "tailor", "lantern", "books", "fisher", "family", "painter", "fisher"], "Fernhollow": ["carver", "family", "tavern", "carver", "herbs", "lantern", "music", "family", "weaver", "carver", "books", "herbs", "painter", "family"], "Stillmere": ["fisher", "captain", "herbs", "family", "painter", "music", "tearoom", "fisher", "books", "family", "weaver", "herbs", "lantern", "carver"], "Turfell": ["dairy", "weaver", "family", "dairy", "herbs", "carver", "weaver", "tavern", "family", "dairy", "music", "bakery"]}.get(NAME, ["captain", "lantern"])
def note(p, t, w, d): FOOT.append((Vector(p), t, w, d))
def home(p, t, style, w=None, d=None, water=None, link=None):
    i = len(FOOT); r = random.Random(seedn + i); w = w or r.uniform(5.7, 6.9); d = d or r.uniform(7.0, 8.2); cottage(p, t, style, LIFE[i % len(LIFE)], PAPER[(i * 3 + 1) % 7], seedn + i, w, d, r.uniform(2.6, 2.85), 78 if r.random() < .4 else 0, r.choice(DOORS), water); note(p, t, w, d)
    f = Vector((math.sin(t), -math.cos(t))); q = Vector(p).xy + f * .8
    if link is not None: WALK.append((q, link(q)))
    if water is None and r.random() < .85: s_ = r.choice((1, -1)); g = Vector(p).xy + f * .55 + Vector((math.cos(t), math.sin(t))) * s_ * (w / 2 - .75); stand(heap(seedn + i, r.sample(("barrel", "crate", "plant", "plant"), 2)), (g.x, g.y, h(g.x, g.y)), t)
def inside(x, y, pad=.3):
    for p, t, w, d in FOOT:
        dx, dy = x - p.x, y - p.y; u = dx * math.cos(t) + dy * math.sin(t); v = -dx * math.sin(t) + dy * math.cos(t)
        if abs(u) < w / 2 + pad and -1.0 < v < d + pad: return True
    return False
VIEWS = {}; EXTRA = []; DK = dock(); LP = street_lamp()

# ---- Each village ----
if NAME == "Kelpwick":
    last = None
    def row(start, turn, length, tall):
        global last
        n = max(2, round(length / 6.2)); r = random.Random(int(length * 10)); W = [r.uniform(5.4, 7.2) for _ in range(n)]; W = [w * length / sum(W) for w in W]; ax = Vector((math.cos(turn), math.sin(turn), 0)); p = Vector((*start, LEVEL))
        for i_, w in enumerate(W):
            i = len(FOOT); wall = r.choice([c for c in WALLS if c != last]); last = wall; fl = r.randint(*tall); timber = r.random() < .25; bays = max(2, min(4, round(w / 2.05))); m = p + ax * w / 2; p = p + ax * w; theme = LIFE[i % len(LIFE)]
            house(m, turn, w - .02, fl, "Cream" if timber else wall, roof="Slate" if r.random() < .3 else "Tiles", bays=bays, gable=fl == 3 and not timber and r.random() < .4, timber=timber, awning=theme in ("bakery", "tearoom", "books", "tavern") and r.random() < .7, dormers=r.randint(1, 2), tall=r.uniform(2.65, 2.9), door=r.choice(DOORS), theme=theme, paper=PAPER[(i * 3) % 7], seed=seedn + i, swing=78 if r.random() < .4 else 0, ends=((-1,) if i_ == 0 else ()) + ((1,) if i_ == n - 1 else ())); note(m, turn, w, 8.5)
    row((326.6, 40.5), PI / 2, 25.5, (2, 3)); row((326.6, 78), PI / 2, 18.5, (2, 3)); row((297, 49), PI / 2, 18, (2, 2))
    for y in (101, 111, 121):      # red cabins in the water north of the quay, doors to the land
        x = next(x for x in np.arange(330, 380, .5) if h(x, y) < 1.7); home((x + 1.9, y, 1.9), -PI / 2, "rorbu", 5.8, 7.0, 0.0); k = M(); k.box((x + .2, y, 1.82), (3.6, 1.6, .12), "Oak"); k.done("Gangway", (0, 0, 0)); WALK.append((Vector((x - 1, y)), Vector((335, 95))))
    k = M(); T_ = LEVEL + .12
    def wallbox(x0, x1, y0, y1, k=k): k.box(((x0 + x1) / 2, (y0 + y1) / 2, T_ - 3.2), (x1 - x0, y1 - y0, 6.2), "Stone"); k.box(((x0 + x1) / 2, (y0 + y1) / 2, T_), (x1 - x0 + .12, y1 - y0 + .12, .24), "Kerb")
    wallbox(336, 337, 35, 98); wallbox(337, 366, 33.6, 37.4); wallbox(362, 366, 37.4, 48); [k.tube((336.5, y, LEVEL + .2), (336.5, y, LEVEL + .8), .15, .19, "Iron", 8) for y in range(42, 96, 7)]; k.done("QuayWalls", (0, 0, 0)); stand(light_tower(), (364, 46, LEVEL + .2))
    for y in (57, 73, 88): [stand(DK, (340 + i * 6, y, 0), PI / 2) for i in range(3)]
    for i, (x, y, t, s_) in enumerate(((342, 60.6, PI / 2, 1), (350, 53.6, -PI / 2, 0), (345, 69.6, PI / 2, 2), (351, 76.7, -PI / 2, 5), (343, 91, PI / 2, 4), (350, 84.6, PI / 2, 1), (339.5, 80, .05, 3), (376, 66, .7, 0), (341.5, 45, PI / 2, 3))): stand(B_[s_], (x, y, .02), t)
    CF = [cafe("ClothRed"), cafe("ClothTeal"), cafe("AwnA")]; [stand(CF[i % 3], (x, y, LEVEL), i) for i, (x, y) in enumerate(((329.6, 46), (329.5, 58.5), (329.7, 84), (329.6, 91.5)))]; [stand(LP, (x, y, LEVEL)) for x, y in ((334.8, 40), (334.8, 52), (334.8, 65), (334.8, 80), (334.8, 94), (317, 66.8), (317, 77), (301, 72))]; RK = rack(); [stand(RK, (x, y, h(x, y)), t) for x, y, t in ((322, 104, .4), (330, 108, .5), (316, 110, .4), (324, 114, .5))]; [stand(ST[i], (x, y, LEVEL), t) for i, x, y, t in ((1, 307.5, 62, -PI / 2), (3, 307.5, 83, -PI / 2))]; [stand(heap(40 + i, ("crate", "barrel", "crate")), (334.2, y, LEVEL), PI / 2) for i, y in enumerate((49, 69, 85))]
    VIEWS = {"front": ((374, 58, 4.2), (326, 74, 7), 26), "quay": ((333.0, 41.5, LEVEL + 1.7), (328.5, 80, LEVEL + 3), 20), "above": ((400, 20, 42), (322, 78, 0), 28)}
elif NAME == "Stillmere":
    st = [(x, y, t) for n, x, y, z, t, s in PLACED if n == "Stilthouse"]; dz = LAKEZ + 1.62; L0 = Vector((*INFO["lake"]["at"], 0))
    for x, y, t in st: t = math.radians(t); f = Vector((math.sin(t), -math.cos(t), 0)); p = Vector((x, y, dz)) + f * 3.5; home(p, t, "stilt", 5.6, 7.4, LAKEZ)
    for n, x, y, z, t, s in PLACED:
        if n == "Dock" and abs(z - LAKEZ - .42) < .1: stand(DK, (x, y, z), math.radians(t))
        elif n in ("House_Tar", "Cabin") and math.hypot(x - L0.x, y - L0.y) < 105 and h(x, y) > LAKEZ + .5 and len(FOOT) < 14: t = math.radians(t); f = Vector((math.sin(t), -math.cos(t), 0)); p = Vector((x, y, 0)) + f * 3.8; z_ = max(h(p.x, p.y), .5 * (h(x, y) + h(p.x, p.y))); home((p.x, p.y, z_ - .05), t, "log", 6, 7.4, link=lambda q: min((Vector((a, b)) for a in np.arange(q.x - 24, q.x + 24, 2) for b in np.arange(q.y - 24, q.y + 24, 2) if at(TRAIL, a, b) < 2), key=lambda v: (v - q).length, default=q))
    mid = st[len(st) // 2]; m = Vector((mid[0], mid[1], 0)); d = (L0 - m).normalized(); s_ = Vector((-d.y, d.x, 0))
    for i, (a, b, t, j) in enumerate(((12, 5, .4, 3), (16, -9, 1.9, 4), (27, 8, 2.6, 3), (9, 17, .9, 4))): q = m + d * a + s_ * b; stand(B_[j], (q.x, q.y, LAKEZ + .02), t)
    LILY = M(); random.seed(3)
    for _ in range(9): a = random.uniform(0, 6.28); r_ = random.uniform(0, 1.5); g = random.uniform(.18, .34); c_ = Vector((math.cos(a) * r_, math.sin(a) * r_, .03)); LILY.face([c_ + Vector((math.cos(a + .3 + j * .66) * g, math.sin(a + .3 + j * .66) * g, 0)) for j in range(9)], "Bush", [(0, 0)] * 9); LILY.tube(c_, c_ + UP * .10, .05, .10, "PetalA", 6) if _ % 3 == 0 else None
    LILY = LILY.done("Lily"); n = 0
    while n < 70:
        a, b = L0.x + rng.uniform(-76, 76), L0.y + rng.uniform(-54, 54)
        if at(LAKE, a, b) and h(a, b) > 11.6 and not inside(a, b, 2): stand(LILY, (a, b, LAKEZ), a, rng.uniform(.8, 1.5)); n += 1
    LV = M(); LV.face([(-76, -54, 0), (76, -54, 0), (76, 54, 0), (-76, 54, 0)], "Water", [(0, 0)] * 4); LV.done("Lake", (L0.x, L0.y, LAKEZ))
    e = m + d * 32 + s_ * 6; e2 = m + d * 21 - s_ * 5; VIEWS = {"front": ((e.x, e.y, LAKEZ + 2.4), (m.x, m.y, LAKEZ + 5.0), 25), "near": ((e2.x, e2.y, LAKEZ + 1.7), (m.x + s_.x * 3, m.y + s_.y * 3, LAKEZ + 4.0), 30), "above": ((L0.x + 70, L0.y + 60, LAKEZ + 46), (m.x, m.y, LAKEZ), 28)}
elif NAME == "Lanternfall":
    a0 = C + Vector((-6, -4, 0)); l0 = C + Vector((16, 28, 0)); stand(lighthouse(), (l0.x, l0.y, LEVEL - .1), -.55); note(l0, 0, 12, 7); FOOT[-1] = (l0 - Vector((0, 6, 0)), 0, 12, 12)
    home((l0.x - 17, l0.y - 2, LEVEL), .5, "rorbu", 6.2, 7.6, link=lambda q: a0.xy)
    for i in range(4): a = i * PI / 2 + .78; stand(pillar(i), (a0.x + math.cos(a) * 17, a0.y + math.sin(a) * 17, LEVEL), a - PI / 2); EXTRA.append((a0.x + math.cos(a) * 15.6, a0.y + math.sin(a) * 15.6, LEVEL + 3.6, "rune"))
    k = M(); slab(k, octo(4.2, 12), .34, "RelicDark", (0, 0, -.06), .97); slab(k, octo(3.3, 12), .16, "Relic", (0, 0, .28), .97); [k.box((math.cos(a) * 2.5, math.sin(a) * 2.5, .45), (.12, .7, .04), "Rune", Matrix.Rotation(a + q, 3, 'Z')) for a in (i * PI / 6 for i in range(12)) for q in (0, 1.2)]; slab(k, octo(.9), .8, "Relic", (0, 0, .44), .8); k.box((0, 0, 1.3), (.5, .5, .14), "Rune")
    for ring_, m_ in ((9.5, 22), (13.0, 30)): [k.box((math.cos(a) * ring_, math.sin(a) * ring_, .02), (1.5, 2.2, .14), "Relic" if (i * 7) % 3 else "RelicDark", Matrix.Rotation(a + .05 * math.sin(i * 3), 3, 'Z')) for i, a in enumerate(i * 2 * PI / m_ for i in range(m_)) if (i * 5) % 11 not in (2, 7)]
    k.done("Arena", (a0.x, a0.y, LEVEL))
    for i in range(8): a = i * PI / 4 + .39; q = a0 + Vector((math.cos(a), math.sin(a), 0)) * 21; stand(LP, (q.x, q.y, h(q.x, q.y))); EXTRA.append((q.x, q.y, LEVEL + 3.4, "lamp"))
    v = Vector((-.55, -.83, 0)); g = a0 + v * 24; stand(ruin_arch(3), (g.x, g.y, h(g.x, g.y)), math.atan2(v.y, v.x) + PI / 2); g2 = a0 + Vector((24, -9, 0)); stand(ruin_arch(8, True), (g2.x, g2.y, h(g2.x, g2.y)), 1.2); SH = [shrooms(i) for i in range(3)]; [stand(SH[i % 3], (a0.x + math.cos(a) * 19.6, a0.y + math.sin(a) * 19.6, LEVEL), a) for i, a in enumerate(i * .37 for i in range(17)) if i % 4]
    e = g + v * 7.5; VIEWS = {"front": ((e.x, e.y, h(e.x, e.y) + 1.8), (a0.x + 9, a0.y + 14, LEVEL + 9.5), 21), "arena": ((a0.x - 13.5, a0.y - 5, LEVEL + 1.8), (a0.x + 9, a0.y + 9, LEVEL + 5.5), 20), "above": ((a0.x - 52, a0.y - 58, LEVEL + 36), (a0.x + 5, a0.y + 6, LEVEL + 4), 30)}
elif NAME == "KeepersRing":
    for i in range(11):
        if i != 7: a = i * 2 * PI / 11; q = C + Vector((math.cos(a), math.sin(a), 0)) * 13; stand(standing(20 + i), (q.x, q.y, h(q.x, q.y)), a - PI / 2, random.Random(i).uniform(.85, 1.2)); EXTRA.append((C.x + math.cos(a) * 11.6, C.y + math.sin(a) * 11.6, LEVEL + 1.8, "rune")) if i % 3 == 0 else None
    k = M(); slab(k, octo(3.0), .4, "RelicDark"); slab(k, octo(2.3), .35, "Relic", (0, 0, .4)); slab(k, octo(.62), 2.6, "Relic", (0, 0, .75), .8); slab(k, octo(1.0), .3, "RelicDark", (0, 0, 3.3)); [k.box((x * .55, y * .55, 4.1), (.2, .2, 1.1), "Relic") for x in (1, -1) for y in (1, -1)]; slab(k, octo(.42), .8, "Lit", (0, 0, 3.7), .7); slab(k, octo(1.25), .3, "RelicDark", (0, 0, 4.65)); slab(k, octo(1.15), .9, "Relic", (0, 0, 4.95), .15); runes(k, 0, -.60, 1.2, 3, 4); k.done("FirstLantern", (C.x, C.y, LEVEL)); EXTRA.append((C.x - .4, C.y - 2.2, LEVEL + 4.0, "lamp"))
    random.seed(9); gold = tree(9, "LeafGold", 13); tp = C + Vector((11, 25, 0)); stand(gold, (tp.x, tp.y, h(tp.x, tp.y) - .2), 1, 1.15); EXTRA.append((tp.x - 3, tp.y - 7, h(tp.x, tp.y) + 6, "gold")); FOOT.append((tp - Vector((0, 4, 0)), 0, 8, 8))
    v = Vector((-.30, -.954, 0)); g = C + v * 19.5; stand(ruin_arch(4), (g.x, g.y, h(g.x, g.y)), math.atan2(v.y, v.x) + PI / 2); [stand(ruin_arch(12 + i, True), (C.x + x, C.y + y, h(C.x + x, C.y + y)), t) for i, (x, y, t) in enumerate(((20, -4, 1.4), (-19, 9, -1.1)))]; fireflies((C.x, C.y, LEVEL), 9, 70)
    e = g + v * 7; VIEWS = {"front": ((e.x, e.y, h(e.x, e.y) + 1.8), (C.x + 2.5, C.y + 9, LEVEL + 5.2), 21), "ring": ((C.x - 6.5, C.y - 8.6, LEVEL + 1.7), (C.x + 4, C.y + 9, LEVEL + 4.6), 20), "above": ((C.x - 38, C.y - 44, LEVEL + 30), (C.x + 3, C.y + 5, LEVEL), 30)}
elif NAME == "TheMire":
    DT = [dead_tree(i) for i in range(5)]; SH = [shrooms(i) for i in range(3)]; RD = [reeds(i) for i in range(3)]; nx = C + Vector((-6, 12, 0)); stand(nest(), (nx.x, nx.y, .5), .12); FOOT.append((nx - Vector((0, 6, 0)), 0, 13, 13)); EXTRA.append((nx.x, nx.y, 2.8, "rune")); n = 0; spots = []
    for x, y in zip(rng.uniform(C.x - 76, C.x + 76, 5000), rng.uniform(C.y - 76, C.y + 76, 5000)):
        z = h(x, y)
        if z > 3 or at(TRAIL, x, y) < 3.4 or inside(x, y, 3) or any((x - a) ** 2 + (y - b) ** 2 < 46 for a, b in spots): continue
        spots.append((x, y)); stand(DT[n % 5], (x, y, z - .1), x, rng.uniform(.8, 1.25)); n += 1
        if n > 130: break
    for x, y in zip(rng.uniform(C.x - 70, C.x + 70, 1500), rng.uniform(C.y - 70, C.y + 70, 1500)):
        z = h(x, y)
        if at(TRAIL, x, y) < 2.4 or inside(x, y, 1): continue
        if .15 < z < .8: stand(RD[int(rng.integers(3))], (x, y, z), x, rng.uniform(.8, 1.3))
        elif .85 < z < 2 and rng.random() < .30: stand(SH[int(rng.integers(3))], (x, y, z), x, rng.uniform(.8, 1.7)); EXTRA.append((x, y, z + 1.0, "cap")) if len(EXTRA) < 26 else None
    line = [(x, y) for x in np.arange(C.x - 60, C.x + 76, 1.0) for y in np.arange(C.y - 80, C.y + 20, 1.0) if at(TRAIL, x, y) < .75]; k = M(); used = []      # a plank walk over the wet
    for x, y in line:
        if any((x - a) ** 2 + (y - b) ** 2 < 1.2 for a, b in used): continue
        used.append((x, y)); gx, gy = float(at(TRAIL, x + 2, y) - at(TRAIL, x - 2, y)), float(at(TRAIL, x, y + 2) - at(TRAIL, x, y - 2)); near_ = [q for q in line if 1 < math.hypot(q[0] - x, q[1] - y) < 5]; far_ = max(near_, key=lambda q: math.hypot(q[0] - x, q[1] - y), default=(x + 1, y)); a = math.atan2(far_[1] - y, far_[0] - x); R = Matrix.Rotation(a, 3, 'Z'); [k.box(Vector((x, y, BOG + .42)) + R @ Vector((o * .40, 0, .012 * (o + len(used) % 2))), (.36, 2.1 + .15 * ((len(used) + o) % 3), .09), "Oak" if (len(used) + o) % 3 else "OakLight", R) for o in (-1, 0, 1)]; [k.tube(Vector((x, y, -1)) + R @ Vector((0, s_ * .9, 0)), Vector((x, y, BOG + .5)) + R @ Vector((0, s_ * .9, 0)), .09, .08, "OakDark", 6) for s_ in (1, -1)] if len(used) % 2 else None
    k.done("PlankWalk", (0, 0, 0)); LV = M(); LV.face([(math.cos(i * PI / 20) * 82, math.sin(i * PI / 20) * 82, 0) for i in range(40)], "Bogwater", [(0, 0)] * 40); LV.done("Bog", (C.x, C.y, BOG)); fireflies((nx.x, nx.y - 8, BOG), 14, 160); fireflies((C.x - 10, C.y - 45, BOG), 12, 90, 2)
    e = min(used, key=lambda q: math.hypot(q[0] - nx.x, q[1] - nx.y + 26)); sm = min(used, key=lambda q: math.hypot(q[0] - C.x + 10, q[1] - C.y + 50)); ah = min((q for q in used if 9 < math.hypot(q[0] - sm[0], q[1] - sm[1]) < 14), key=lambda q: math.hypot(q[0] - nx.x, q[1] - nx.y))
    VIEWS = {"front": ((e[0], e[1], BOG + 2.2), (nx.x, nx.y, 3.2), 24), "walk": ((sm[0], sm[1], BOG + 2.2), (ah[0], ah[1], BOG + 1.8), 21), "above": ((C.x - 46, C.y - 70, 34), (C.x, C.y, 0), 28)}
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
    crag = soft((steep - .62) / .22) * ~quay; path = np.array([soft(-path_at(a, b) / .5 + .5) for a, b, _ in V]) if fine else soft(1 - (np.array([at(TRAIL, a, b) for a, b, _ in V]) - 1.5)); path = np.maximum(path, soft(((1.5 if NAME != "TheMire" else .55) - P_[:, 2]) / .5) * ~quay); path = np.maximum(path, np.array([1.0 if at(LAKE, a, b) or at(RIVER, a, b) else 0 for a, b, _ in V])); pave = np.array([soft(paved(a, b) / .16 + .5) if fine else 0 for a, b, _ in V])
    for n_, v in (("Path", path), ("Crag", crag), ("Paved", pave)): me.attributes.new(n_, 'FLOAT', 'POINT').data.foreach_set("value", np.asarray(v, "f4"))
    me.materials.append(MATS["Lawn"]); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); return stand(me, (0, 0, 0))
R_ = REACH + 6; land("NearGround", np.arange(MID.x - R_, MID.x + R_ + .1, .6), np.arange(MID.y - R_, MID.y + R_ + .1, .6)); land("FarGround", np.arange(-500, 500.1, 8), np.arange(-500, 500.1, 8), lambda a, b: 9 if abs(a - MID.x) < R_ - 3 and abs(b - MID.y) < R_ - 3 else .5, False)
k = M(); k.face([(-2500, -2500, 0), (2500, -2500, 0), (2500, 2500, 0), (-2500, 2500, 0)], "Water", [(0, 0), (1, 0), (1, 1), (0, 1)]); k.done("Sea", (0, 0, 0))
SP = [spruce(1, 15, 2.9), spruce(2, 19, 3.4), spruce(3, 11, 2.4)]; SPF = [spruce(7, 17, 3.2, 340), spruce(8, 13, 2.7, 300)]; TR = [tree(1, "Leaf"), tree(5, "Leaf", 9), tree(2, "LeafB", 6.5)]; BU = [bush(1), bush(2)]; near = far = grass = 0
eyes = [Vector(v[0]).xy for v in VIEWS.values()]; looks = [Vector(v[1]).xy for v in VIEWS.values()]
def in_view(x, y):      # nothing right in front of the camera
    q = Vector((x, y))
    for e, l in zip(eyes, looks):
        t = (q - e).dot((l - e).normalized())
        if (q - e).length < 5 or (0 < t < 13 and (q - e - (l - e).normalized() * t).length < 3.4): return True
    return False
for n_, x, y, z, a_, s_ in PLACED:
    if not n_.startswith(("Spruce", "OldPine", "Alder", "Birch", "Giant")): continue
    d = math.hypot(x - MID.x, y - MID.y); g = h(x, y) - .2
    if d < 150:
        if inside(x, y, 2.0) or paved(x, y) > -1.5 or in_view(x, y) or (d < REACH and path_at(x, y) < 1.2) or g < (1.6 if NAME != "TheMire" else 2.4): continue
        stand((TR[near % 2] if n_.startswith(("Alder", "Birch")) else SP[2] if "Young" in n_ else SP[near % 2]), (x, y, g), math.radians(a_), s_ * (.62 if "Young" in n_ else .85 if n_.startswith(("Alder", "Birch")) else 1.35 if n_ == "Giant" else 1)); near += 1
    elif d < 420 and int(x * 7 + y * 3) % 2 == 0: stand(SPF[far % 2], (x, y, g - .4), math.radians(a_), s_ * 1.25); far += 1
CL = [clump(i, 60, .50, .30, 4) for i in range(3)] + [clump(9, 46, .42, .46, 4)]; F = [flower("White"), flower("PetalB"), flower("PetalA")]; ROCKS = []
for i in range(3):
    random.seed(i); k = M(); pts = [Vector((random.gauss(0, 1), random.gauss(0, 1), random.gauss(0, .7))).normalized() for _ in range(16)]; bm = bmesh.new(); [bm.verts.new((p.x * .8, p.y * .65, p.z * .6 + .2)) for p in pts]; bmesh.ops.convex_hull(bm, input=bm.verts); [k.face([v.co.copy() for v in f.verts], "Rocky", [(v.co.x + v.co.z, v.co.y + v.co.z * .5) for v in f.verts]) for f in bm.faces] if "Rocky" in MATS or not paint("Rocky", "Smooth", 2, "a6aab2") else None; ROCKS.append(k.done("Rock"))
step = .82 if REACH < 90 else 1.0
for x in np.arange(MID.x - REACH, MID.x + REACH, step):
    for y in np.arange(MID.y - REACH, MID.y + REACH, step):
        a, b = x + rng.uniform(-.4, .4), y + rng.uniform(-.4, .4); z = h(a, b); out = math.hypot(a - MID.x, b - MID.y) / REACH
        if out > 1 or rng.random() < (out - .55) * 1.4 or z < (1.7 if NAME != "TheMire" else BOG + .06) or paved(a, b) > -.12 or inside(a, b, .12) or path_at(a, b) < .12 or at(LAKE, a, b) or at(RIVER, a, b) or abs(h(a + 1, b) - h(a - 1, b)) > 1.4 or abs(h(a, b + 1) - h(a, b - 1)) > 1.4: continue
        t = noise.noise(Vector((a * .22, b * .22, 9))); stand(CL[3] if t > .22 and rng.random() < .5 else CL[grass % 3], (a, b, z - .02), rng.uniform(0, 6.28), rng.uniform(.9, 1.35) * (1 + t * .5), False); grass += 1; q = rng.random()
        if t > .05 and q < .14: stand(F[int(rng.integers(3))], (a + .2, b, z), a, rng.uniform(.9, 1.4))
        elif q > .992 and not in_view(a, b): stand(BU[int(rng.integers(2))], (a, b, z), a, rng.uniform(.7, 1.3))
        elif q > .984: stand(ROCKS[int(rng.integers(3))], (a, b, z - .1), a, rng.uniform(.5, 1.5))
print("TREES near", near, "far", far, "grass", grass); light_rooms(); seen = set()
for q in EXTRA:      # glow from runes, lamps, mushrooms and the golden tree really lands on what is near it
    if len(q) == 4: c_, e_ = {"rune": ((.35, 1, .88), 260), "lamp": ((1, .72, .40), 130), "cap": ((.4, .95, .85), 45), "gold": ((1, .74, .34), 1400)}[q[3]]; li = bpy.data.lights.new("Glow_" + q[3], 'POINT'); li.energy = e_; li.color = c_; li.shadow_soft_size = .4; o = bpy.data.objects.new("Glow_" + q[3], li); o.location = q[:3]; S.collection.objects.link(o)

for h_ in ROOMS:
    if h_["theme"] not in seen: seen.add(h_["theme"]); VIEWS["room_" + h_["theme"]] = room_view(h_)
want = None if len(A) < 6 else [] if A[5] == "none" else A[5].split(","); finish(A[2], A[3], float(A[4]) if len(A) > 4 else 1, VIEWS, want)
