# Lanternwake - Mistwood/town.py
# Mossbarrow in the anime look, planned like old Copenhagen: a canal running in from the sea with tall house rows on both
# sides (Nyhavn), a harbour front, and a cobbled square with a brick church. 41 houses, each with its own room.
# Uses the real island ground from land.py; the town shelf is levelled to one height so doors and cobbles meet.
#   blender -b --factory-startup -P town.py -- <land folder> <blend file> <picture folder> [size] [views or "none"]
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from landkit import *
import json
A = sys.argv[sys.argv.index("--") + 1:]; SRC = A[0]; Z = np.load(os.path.join(SRC, "land.npz")); H = Z["H"].astype(float); RIVER, TRAIL = Z["river"] > 0, Z["trail"]; HALF = 512; rng = np.random.default_rng(11); LEVEL = 2.4
PI = math.pi; CAN = (-85.5, -72.5, -345, -294); QUAY = -338.6      # canal: west, east, mouth, head

# ---- Ground: level the shelf, dig the canal ----
YY, XX = np.mgrid[0:1025, 0:1025].astype(float) - HALF
def soft(t): t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)
def shape(x, y, h_):
    out = np.maximum(np.maximum(-150 - x, x + 12), np.maximum(-352 - y, y + 206)); w = soft(1 - out / 17); g = h_ * (1 - w) + LEVEL * w
    sea = (y < QUAY) & (x > -151) & (x < -11); g = np.where(sea, np.minimum(h_, -3.5), g); return np.where((x > CAN[0]) & (x < CAN[1]) & (y <= CAN[3]), -3.5, g)
HT = shape(XX, YY, H); HT = np.where(RIVER & (XX > -13), H, HT)
def h(x, y, f=None): f = HT if f is None else f; u, v = min(max(x + HALF, 0), 1023), min(max(y + HALF, 0), 1023); i, j = int(u), int(v); u -= i; v -= j; return float(f[j, i] * (1 - u) * (1 - v) + f[j, i + 1] * u * (1 - v) + f[j + 1, i] * (1 - u) * v + f[j + 1, i + 1] * u * v)
PAVE = [(-93.6, -85, QUAY, -286), (-73, -64.4, QUAY, -286), (-149, -13, QUAY, -326.4), (-106.6, -51.4, -287, -249.4), (-149, -13, -294.4, -286.5), (-73, -66, -250, -204)]
def paved(x, y): return max(min(x - a, b - x, y - c, d - y) for a, b, c, d in PAVE) + .35 * noise.noise(Vector((x * .9, y * .9, 0)))

# ---- Rows of houses ----
KINDS = list(__import__("rooms").THEMES); order = []; pickr = random.Random(21)
while len(order) < 60:
    k = KINDS[:]; pickr.shuffle(k)
    if order and k[0] == order[-1]: k.reverse()
    order += k
SHOP = {"bakery", "books", "tavern", "tailor", "tearoom", "herbs", "painter", "music"}; PAPER = ["WpBlue", "WpCream", "WpGreen", "WpRose", "WpPlum", "WpOchre", "WpClay"]; FOOT = []; COUNT = 0; last = None
def row(start, turn, length, tall=(2, 4), low=False):
    """Fill a street side from its left end with joined houses: every width, height and colour different from its neighbour."""
    global COUNT, last
    n = max(2, round(length / 6.3)); W = [pickr.uniform(5.4, 7.6) for _ in range(n)]; W = [w * length / sum(W) for w in W]; ax = Vector((math.cos(turn), math.sin(turn), 0)); at = Vector((*start, LEVEL)); run = 0
    for i_, w in enumerate(W):
        theme = order[COUNT]; seed = 100 + COUNT; r = random.Random(seed); wall = r.choice([c for c in WALLS if c != last]); last = wall; fl = r.randint(*tall); p = at + ax * (run + w / 2); run += w; gable = fl >= 3 and r.random() < .28; timber = not gable and r.random() < .24
        house(p, turn, w - .02, fl, "Cream" if timber else wall, roof="Slate" if r.random() < .22 else "Tiles", bays=max(2, min(4, round(w / 2.05))), gable=gable, timber=timber, awning=theme in SHOP and r.random() < .55, dormers=r.randint(1, 2), shut=fl <= 2 and not timber and r.random() < .5 and w / max(2, min(4, round(w / 2.05))) > 2.25, tall=r.uniform(2.65, 2.95), door=r.choice(("Door", "DoorB", "Shutter")), theme=theme, paper=PAPER[(COUNT * 3 + COUNT // 7) % 7], seed=seed, swing=78 if r.random() < .35 else 0, ends=((-1,) if i_ == 0 else ()) + ((1,) if i_ == n - 1 else ())); FOOT.append((p, turn, w)); COUNT += 1
row((-93, -334), PI / 2, 40, (3, 4)); row((-65, -294), -PI / 2, 40, (3, 4)); row((-146.5, -326.5), 0, 43, (2, 3)); row((-55, -326.5), 0, 39, (2, 3))
row((-106, -285), PI / 2, 31); row((-52, -254), -PI / 2, 31); row((-104.5, -249.5), 0, 15.5, (2, 3)); row((-65.5, -249.5), 0, 13, (2, 3))
def inside(x, y, pad=.3):
    for p, t, w in FOOT:
        dx, dy = x - p.x, y - p.y; u = dx * math.cos(t) + dy * math.sin(t); v = -dx * math.sin(t) + dy * math.cos(t)
        if abs(u) < w / 2 + pad and -1.3 < v < 8.6 + pad: return True
    return -87 < x < -71 and -251 < y < -222
print("HOMES", COUNT, "kinds", len(KINDS))

# ---- The ground itself ----
def land(name, xs, ys, drop=None, fine=True):
    nx, ny = len(xs), len(ys); V = [(float(a), float(b), h(a, b) - (drop(a, b) if drop else 0)) for b in ys for a in xs]; me = bpy.data.meshes.new(name); i = np.arange(nx * ny).reshape(ny, nx); me.from_pydata(V, [], np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4).tolist())
    u = me.uv_layers.new(name="UVMap"); idx = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", idx); C = np.array(V); u.data.foreach_set("uv", C[idx, :2].astype("f4").ravel()); gy, gx = np.gradient(C[:, 2].reshape(ny, nx), ys, xs); steep = np.hypot(gx, gy).ravel(); shelf = (C[:, 0] > -150) & (C[:, 0] < -12) & (C[:, 1] > -340) & (C[:, 1] < -206)
    crag = soft((steep - .62) / .22) * ~shelf; path = np.maximum([soft(1 - (float(TRAIL[int(min(max(b + HALF, 0), 1024)), int(min(max(a + HALF, 0), 1024))]) - 1.6 + .8 * noise.noise(Vector((a * .5, b * .5, 0)))) / .8) for a, b, _ in V], soft((1.6 - C[:, 2]) / .5) * ~shelf); pave = np.array([soft(paved(a, b) / .16 + .5) if fine else 0 for a, b, _ in V])
    for n_, v in (("Path", path), ("Crag", crag), ("Paved", pave)): me.attributes.new(n_, 'FLOAT', 'POINT').data.foreach_set("value", np.asarray(v, "f4"))
    me.materials.append(MATS["Lawn"]); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); return stand(me, (0, 0, 0))
np.save(os.path.join(SRC, "ground_Mossbarrow.npy"), HT.astype("f4")); json.dump([-180, 20, -352, -180], open(os.path.join(SRC, "ground_Mossbarrow.json"), "w")); land("TownGround", np.arange(-180, 20.1, .5), np.arange(-352, -179.9, .5)); land("FarGround", np.arange(-500, 500.1, 8), np.arange(-500, 500.1, 8), lambda a, b: 9 if -178 < a < 18 and -350 < b < -182 else .5, False)
k = M(); k.face([(-2500, -2500, 0), (2500, -2500, 0), (2500, 2500, 0), (-2500, 2500, 0)], "Water", [(0, 0), (1, 0), (1, 1), (0, 1)]); k.done("Sea", (0, 0, .0))
k = M(); T_ = LEVEL + .12
def wallbox(x0, x1, y0, y1): k.box(((x0 + x1) / 2, (y0 + y1) / 2, T_ - 3.2), (x1 - x0, y1 - y0, 6.2), "Stone"); k.box(((x0 + x1) / 2, (y0 + y1) / 2, T_), (x1 - x0 + .12, y1 - y0 + .12, .24), "Kerb")
wallbox(CAN[0] - .8, CAN[0] + .1, QUAY, CAN[3] + .8); wallbox(CAN[1] - .1, CAN[1] + .8, QUAY, CAN[3] + .8); wallbox(CAN[0] + .1, CAN[1] - .1, CAN[3] - .1, CAN[3] + .8); wallbox(-151, CAN[0] - .8, QUAY - .5, QUAY + .5); wallbox(CAN[1] + .8, -11, QUAY - .5, QUAY + .5)
for y in np.arange(-334, -296, 6.2): [k.tube((x, y, LEVEL + .2), (x, y, LEVEL + .8), .15, .19, "Iron", 8) for x in (CAN[0] - .4, CAN[1] + .4)]; [k.box((x, y + 3, 1.0), (.10, .6, 2.6), "OakDark") for x in (CAN[0] + .16, CAN[1] - .16)]
for x in np.arange(-145, -14, 7.4): k.tube((x, QUAY, LEVEL + .2), (x, QUAY, LEVEL + .8), .15, .19, "Iron", 8) if not CAN[0] - 1 < x < CAN[1] + 1 else None
k.done("QuayWalls", (0, 0, 0))
k = M(); n = 22; bx = lambda i: CAN[0] - 1.6 + (CAN[1] - CAN[0] + 3.2) * i / n; bz = lambda i: LEVEL + .10 + 1.55 * math.sin(PI * i / n)       # a humped timber footbridge over the canal
for i in range(n): d = Vector((bx(i + 1) - bx(i), 0, bz(i + 1) - bz(i))); k.box(((bx(i) + bx(i + 1)) / 2, -301, (bz(i) + bz(i + 1)) / 2), (d.length + .02, 3.0, .14), "Oak", Matrix.Rotation(-math.atan2(d.z, d.x), 3, 'Y')); [k.box(((bx(i) + bx(i + 1)) / 2, -301 + s_ * 1.42, (bz(i) + bz(i + 1)) / 2 + z_), (d.length + .03, .12, b_), "White", Matrix.Rotation(-math.atan2(d.z, d.x), 3, 'Y')) for s_ in (1, -1) for z_, b_ in ((-.14, .34), (1.05, .10), (.6, .06))]; [k.box((bx(i), -301 + s_ * 1.42, bz(i) + .52), (.10, .10, 1.1), "White") for s_ in (1, -1)] if i % 2 == 0 else None
k.done("Footbridge", (0, 0, 0))

# ---- The church: brick, a copper roof gone green, and a tall stepped spire ----
k = M(); cx, cy = -79, -249; z0 = LEVEL
def ch(x, y, z, a, b, c, m, R=None): k.box((cx + x, cy + y, z0 + z + c / 2), (a, b, c), m, R)
ch(0, 16, 0, 12.4, 20, 1.0, "Stone"); ch(0, 16, 1, 12, 19.6, 8.4, "ChurchBrick"); a = math.atan2(7, 6); [k.box((cx + s_ * 3.15, cy + 16, z0 + 12.9), (math.hypot(7, 6) + .5, 20.2, .24), "Patina", Matrix.Rotation(s_ * a, 3, 'Y')) for s_ in (1, -1)]; [k.face([(cx - 6, y, z0 + 9.4), (cx + 6, y, z0 + 9.4), (cx, y, z0 + 16.3)], "ChurchBrick", [(0, 0), (12, 0), (6, 7)]) for y in (cy + 6.2, cy + 25.8)]
ch(0, 3.2, 0, 7.0, 7.0, 1.0, "Stone"); ch(0, 3.2, 1, 6.6, 6.6, 17, "ChurchBrick"); [ch(0, 3.2, z, 7.0, 7.0, .3, "White") for z in (6.6, 12.2, 17.8)]; [k.box((cx + sx * 3.2, cy + 3.2 + sy * 3.2, z0 + 9.5), (.7, .7, 17), "White") for sx in (1, -1) for sy in (1, -1)]
r0, z = 4.6, z0 + 18.1
for r1, up in ((3.1, 1.6), (2.7, 2.4), (3.2, .3), (1.9, 1.5), (1.6, 2.4), (2.0, .3), (.95, 1.8), (.8, 2.0), (.12, 6.5)): k.tube((cx, cy + 3.2, z), (cx, cy + 3.2, z + up), r0, r1, "Patina", 8); r0 = r1; z += up
k.tube((cx, cy + 3.2, z - .3), (cx, cy + 3.2, z + .4), .42, .42, "Gold", 10); k.box((cx, cy + 3.2, z + 1.2), (.1, .1, 1.8), "Gold"); k.box((cx, cy + 3.2, z + 1.4), (.8, .1, .1), "Gold")
for y_, t_ in ((-.12, 0),): k.tube((cx, cy - .10, z0 + 14.9), (cx, cy - .22, z0 + 14.9), 1.55, 1.55, "Gold", 24); k.tube((cx, cy - .16, z0 + 14.9), (cx, cy - .28, z0 + 14.9), 1.36, 1.36, "White", 24); k.box((cx, cy - .32, z0 + 15.4), (.12, .05, 1.1), "Iron"); k.box((cx + .36, cy - .32, z0 + 14.9), (.8, .05, .12), "Iron")
def arch(x, y, z, a, b, side=False, m="Lit"):
    for g, mt, q in ((.18, "White", 0), (0, m, .05)): e = q + .06; k.box((x, y, z + b / 2), ((.12 + 2 * e, a + g * 2, b) if side else (a + g * 2, .12 + 2 * e, b)), mt); k.tube((x - .06 - e, y, z + b), (x + .06 + e, y, z + b), a / 2 + g, a / 2 + g, mt, 18) if side else (k.tube((x, y + .06 + e, z + b), (x, y - .06 - e, z + b), a / 2 + g, a / 2 + g, mt, 18), k.tube((x, y - .06 - e, z + b), (x, y + .06 + e, z + b), a / 2 + g, a / 2 + g, mt, 18))
arch(cx, cy - .12, z0 + .9, 1.9, 2.5, m="Door"); arch(cx, cy - .12, z0 + 8.2, 1.3, 2.4); [arch(cx + s_ * 6.02, cy + 9.5 + i * 4.2, z0 + 3, 1.4, 3.2, True) for s_ in (1, -1) for i in range(4)]; [ch(0, -.45 - i * .36, 0, 3.4 + i * .5, .5, .9 - i * .28, "Kerb") for i in range(3)]; k.done("Church", (0, 0, 0))

# ---- Boats, stalls, café tables, lamps ----
for i, (x, y, t, s_) in enumerate(((-83.4, -330, .02, 0), (-74.5, -326, PI + .03, 1), (-83.5, -319.5, .03, 2), (-74.4, -315.5, .02, 5), (-83.8, -311, 0, 3), (-74.3, -306.5, PI, 4), (-83.3, -304.8, .05, 4), (-120, -341.6, PI / 2 + .05, 1), (-108, -341.4, -PI / 2, 2), (-134, -341.3, PI / 2, 3), (-44, -341.7, PI / 2, 5), (-30, -341.4, PI / 2, 0), (-58, -341.2, -PI / 2, 4), (-96, -372, .8, 5), (-40, -384, -.9, 1))): stand(B_[s_], (x, y, .02), t)
for i, (x, y, t) in enumerate(((-96, -262, .9), (-97, -271, 1.35), (-90.5, -256.5, .3), (-62, -262, -.9), (-61, -272, -1.4), (-91, -279.5, 2.6))): stand(ST[i % 4], (x, y, LEVEL), t)
CF = [cafe("ClothRed"), cafe("AwnA"), cafe("ClothTeal")]; LP = street_lamp(); spots = [(-90.2, y) for y in (-329, -325.6, -316, -312.6)] + [(-67.8, y) for y in (-331, -321, -317.4, -308)] + [(-102.4, y) for y in (-279, -263)] + [(-55.7, y) for y in (-277, -266, -262.6)] + [(-112, -330.6), (-108.5, -330.4), (-36, -330.5)]
[stand(CF[i % 3], (x, y, LEVEL), i * 1.3) for i, (x, y) in enumerate(spots)]
for x, y in [(-87.3, y) for y in (-333, -321.5, -309, -297.5)] + [(-70.6, y) for y in (-333, -321.5, -309, -297.5)] + [(x, -336.6) for x in (-143, -129, -115, -101, -57, -43, -29, -16)] + [(-100, -283), (-58, -283), (-100, -254), (-59, -254), (-64.9, -240), (-64.9, -226), (-120, -287), (-136, -287), (-38, -287), (-24, -287)]: stand(LP, (x, y, LEVEL))
k = M(); [k.tube((0, 0, a), (0, 0, b), r, q, m, 20) for a, b, r, q, m in ((0, .55, 2.5, 2.4, "Stone"), (.55, .68, 2.55, 2.55, "Kerb"), (.66, .70, 2.2, 2.2, "PicSea"), (.6, 2.0, .35, .25, "Kerb"), (2.0, 2.2, .3, 1.05, "Kerb"), (2.2, 2.25, .95, .95, "PicSea"), (2.2, 3.0, .16, .12, "Kerb"), (3.0, 3.5, .12, .30, "Gold"))]; k.done("Fountain", (-79, -268, LEVEL))

# ---- Trees, bushes, grass ----
SP = [spruce(1, 15, 2.9), spruce(2, 19, 3.4), spruce(3, 11, 2.4)]; SPF = [spruce(7, 17, 3.2, 340), spruce(8, 13, 2.7, 300)]; TR = [tree(1, "Leaf"), tree(5, "Leaf", 9), tree(2, "LeafB", 6.5)]; BU = [bush(1), bush(2)]; near = far = 0
for n_, x, y, z, a_, s_ in json.load(open(os.path.join(SRC, "placed.json"))):
    if not n_.startswith(("Spruce", "OldPine", "Alder", "Birch", "Giant")) or (-153 < x < -9 and y < -203) or (x > -152 and x < -8 and y < -200): continue
    d = math.hypot(x + 78, y + 290); g = h(x, y) - .2
    if d < 175: stand((TR[int(near) % 2] if n_.startswith(("Alder", "Birch")) else SP[2] if "Young" in n_ else SP[near % 2]), (x, y, g), math.radians(a_), s_ * (.6 if "Young" in n_ else 1.35 if n_ == "Giant" else 1)); near += 1
    elif d < 520 and (int(x * 7 + y * 3) % 2 == 0): stand(SPF[far % 2], (x, y, g - .4), math.radians(a_), s_ * 1.25); far += 1
clear = lambda x, y, pad: paved(x, y) < -pad and not inside(x, y, pad) and not (CAN[0] - 1 < x < CAN[1] + 1 and y < CAN[3] + 1)
[stand(TR[i % 3], (x, y, LEVEL - .05), i, .85) for i, (x, y) in enumerate(((-86, -262), (-72, -262), (-86, -275), (-72, -275)))]; garden = 0; GARDEN = []
for x, y in zip(rng.uniform(-148, -14, 900), rng.uniform(-322, -207, 900)):
    if clear(x, y, 2.6) and all((x - a) ** 2 + (y - b) ** 2 > 30 for a, b in GARDEN): GARDEN.append((x, y)); stand(TR[int(rng.integers(3))] if rng.random() < .8 else SP[2], (x, y, h(x, y) - .05), x, rng.uniform(.65, 1.05)); garden += 1
for x, y in zip(rng.uniform(-148, -14, 500), rng.uniform(-322, -207, 500)):
    if clear(x, y, .7): stand(BU[int(rng.integers(2))], (x, y, h(x, y)), x, rng.uniform(.8, 1.3))
CL = [clump(i, 60, .50, .30, 4) for i in range(3)] + [clump(9, 46, .42, .46, 4)]; F = [flower("White"), flower("PetalB"), flower("PetalA")]; grass = 0
for x in np.arange(-176, 14, .80):
    for y in np.arange(-336, -184, .80):
        a, b = x + rng.uniform(-.4, .4), y + rng.uniform(-.4, .4); shelf = -151 < a < -11 and b < -205
        if h(a, b) < 2.0 or not clear(a, b, .12) or (not shelf and (TRAIL[int(b + HALF), int(a + HALF)] < 2.4 or rng.random() < .35 or abs(h(a + 1, b) - h(a - 1, b)) > 1.3 or abs(h(a, b + 1) - h(a, b - 1)) > 1.3)): continue
        t = noise.noise(Vector((a * .22, b * .22, 9))); o = stand(CL[3] if t > .22 and rng.random() < .5 else CL[grass % 3], (a, b, h(a, b) - .02), rng.uniform(0, 6.28), rng.uniform(.9, 1.35) * (1 + t * .5), False); grass += 1
        if t > .05 and rng.random() < .16: stand(F[int(rng.integers(3))], (a + .2, b, h(a, b)), a, rng.uniform(.9, 1.4))
print("TREES near", near, "far", far, "garden", garden, "grass", grass)
light_rooms()
VIEWS = {"canal": ((-79.4, -352, 3.4), (-78.6, -292, 8.6), 24), "walk": ((-88.2, -331.4, LEVEL + 1.7), (-90.0, -296, LEVEL + 4.6), 20), "square": ((-97, -285.5, LEVEL + 1.8), (-75, -250, LEVEL + 8.5), 19), "above": ((-172, -402, 62), (-78, -285, 2), 28), "harbour": ((-44, -376, 5), (-96, -318, 9), 24)}
seen = set()
for h_ in ROOMS:
    if h_["theme"] not in seen: seen.add(h_["theme"]); VIEWS["room_" + h_["theme"]] = room_view(h_)
want = None if len(A) < 5 else [] if A[4] == "none" else A[4].split(","); finish(A[1], A[2], float(A[3]) if len(A) > 3 else 1, VIEWS, want)
