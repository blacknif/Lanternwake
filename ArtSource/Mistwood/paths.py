# Lanternwake - Mistwood/paths.py
# Plans where people walk, before a village is built: the island's roads (one width everywhere), the paved streets, the bare
# rock and the beach. Roads go round homes and stop at the paving instead of running through the village.
# Each kind is stored as "how many metres to its edge" for every half metre of the island. The game's ground shader reads that
# picture, so an edge is a clean line up close and far away, and no longer depends on how fine the ground model is.
# One plan for the whole island: every village that is ready for the game has its part below, and all of them share the result.
#   python paths.py <land folder> <out picture>     (plain Python: needs numpy, scipy, Pillow. Run before villages.py)
import sys, os, json, math
import numpy as np
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter, gaussian_filter1d, distance_transform_edt, label, zoom, map_coordinates, maximum_filter, binary_dilation
from PIL import Image
SRC, OUT = sys.argv[1:3]; HALF = 512; Z = np.load(os.path.join(SRC, "land.npz")); INFO = json.load(open(os.path.join(SRC, "places.json"))); H = Z["H"].astype(float)
YY, XX = np.mgrid[0:1025, 0:1025].astype(float) - HALF
soft = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))
def bends(F): return np.maximum.reduce([np.abs(np.roll(F, s, (0, 1)) + np.roll(F, (-s[0], -s[1]), (0, 1)) - 2 * F) / (1 if 0 in s else 1.6) for s in ((0, 1), (1, 0), (1, 1), (1, -1))])
def round_off(F, least, guard=0, wide=2.0, times=4):
    """Rounds every hard edge in the ground and leaves gentle land alone. least = how sharp a bend must be (m) to count."""
    for _ in range(times): w = gaussian_filter(maximum_filter(soft((bends(F) - least) / .5), 5), 1.4) * (1 - guard); F = F * (1 - w) + gaussian_filter(F, wide) * w
    return F
RAW, inlake, lk = H, Z["lake"] > 0, INFO["lake"]["level"]; H = round_off(H, .30)
H = np.where(inlake, np.minimum(H, lk - .08), np.where((RAW >= lk) & binary_dilation(inlake, iterations=8), np.maximum(H, lk + .06), H))      # the shore stays where it was, so the lake can't leak
PI = math.pi
def curve(P, step=.4):
    """A smooth line through the points, one point every 40 cm."""
    P = np.array(P, float); s = np.r_[0, np.cumsum(np.hypot(*np.diff(P[:, :2], axis=0).T))]; t = np.arange(0, s[-1], step); L = np.stack([np.interp(t, s, P[:, 0]), np.interp(t, s, P[:, 1])], 1); a, b = L[0].copy(), L[-1].copy(); q = np.stack([gaussian_filter1d(L[:, i], 1.6 / step, mode="nearest") for i in (0, 1)], 1); k = np.clip(np.minimum(np.arange(len(L)), np.arange(len(L))[::-1]) * step / 3, 0, 1)[:, None]; return L * (1 - k) + q * k
ROAD, LANE = 1.5, 1.1       # half the width of a road and of a small lane (m)

# ---- What each village wants: its level ground, its paving, and how the island's roads come in ----
G = H.copy(); PAVE, SPLICE, LANES, SPURS, BRIDGES = [], [], [], [], []; WALLED = np.zeros(G.shape, bool)       # WALLED: harbour walls stand here, so no rock or beach
# SPLICE = (road from, road to, which part is new: its "start", its "end" or a stretch in the "mid"dle, the new points)

# Kelpwick
LEVEL = 2.5; out = np.maximum(np.maximum(268 - XX, XX - 336), np.maximum(34 - YY, YY - 98)); w = soft(1 - out / 13); G = G * (1 - w) + LEVEL * w; G = np.where((XX > 336) & (YY > 36) & (YY < 97), np.minimum(H, -3.5), G)
PAVE += [(325.2, 336.6, 36, 97), (295.6, 336, 66.5, 77.5), (295.6, 311, 48, 97)]      # quay, street, square. They run on under the house fronts, so no grass shows at a wall
WALLED |= (XX > 334.5) & (XX < 368) & (YY > 32) & (YY < 98)
at = lambda x, y: float(map_coordinates(G, [[y + HALF], [x + HALF]], order=1)[0]); cabins = [[float(next(x for x in np.arange(330, 380, .5) if at(x, y) < 1.7)), y] for y in (101, 111, 121)]
south = [(340.1, 16), (335.8, 21.5), (332.8, 28), (331.4, 36.6)]; SPLICE += [("Stillmere", "Kelpwick", "end", south), ("The Mire", "Kelpwick", "end", south), ("Kelpwick", "Lanternfall", "start", [(331.4, 96.4), (331.8, 102), (333.6, 109), (336.4, 117), (339.6, 124)])]
LANES += [[(331.5, 98.6), (336.5, 99.2), (342, 100.2), *[p for x, y in cabins for p in ((x - 2.2, y), (x - 1.9, y + 5))][:-1]]]       # past the red cabins' gangways, swinging clear of each cabin's corner
SPURS += [[(x - 2.4, y), (x - .9, y)] for x, y in cabins]      # a step of earth up to each gangway

# Mossbarrow: canal, harbour front, square, and the street past the church
CANAL = (-85.5, -72.5, -345, -294); QUAY = -338.6; LEVEL = 2.4
east = -24 + 3 * soft((-300 - YY) / 12); out = np.maximum(np.maximum(-150 - XX, XX - east), np.maximum(-352 - YY, YY + 206)); w = soft(1 - out / 17); w = np.where((Z["river"] > 0) & (XX > east), 0, w); G = G * (1 - w) + LEVEL * w      # stops short of the river, so the river keeps its bank
G = np.where((YY < QUAY) & (XX > -151) & (XX < -20), np.minimum(H, -3.5), G); G = np.where((XX > CANAL[0]) & (XX < CANAL[1]) & (YY <= CANAL[3]), np.where(YY < CANAL[2], np.minimum(H, -3.5), -3.5), G)
PAVE += [(-94, -85.9, QUAY, -286), (-72.1, -64, QUAY, -286), (-148.5, -20.5, QUAY, -325.5), (-107, -51, -287, -248.6), (-109, -49, -293.6, -286), (-73.2, -64.6, -250, -204)]
WALLED |= ((YY < -335) & (YY > -364) & (XX > -153) & (XX < -18)) | ((XX > -88) & (XX < -70) & (YY < -292)) | ((XX > -24) & (XX < -18) & (YY < -316))
BRIDGES += [(3.22, -218.69, 5.06, math.radians(245.2))]      # middle, height of the bank, turn
over = [(-36, -208.8), (-25, -209), (-14, -211), (-4.9, -214.9), (3.22, -218.69), (11.4, -222.5), (15.6, -227.4), (18.9, -234)]
SPLICE += [("Mossbarrow", "Stillmere", "start", [(-68.8, -204.6), (-66.5, -198), (-62, -191), (-57.1, -183.4)]), ("Mossbarrow", "Fernhollow", "start", [(-108.4, -290), (-120, -290.8), (-135, -291.8), (-150, -292), (-164, -292)]),
    ("Mossbarrow", "The Mire", "start", [(-68.8, -204.6), (-64, -202.4), (-56, -203), (-46, -206)] + over), ("Stillmere", "Kelpwick", "mid", [(-49.2, -197.4), (-43, -204)] + over)]

# Stillmere: a landing on the lake's shore, where the boardwalk starts, a lane down to it and level spots for the log homes
SHORE = (8.5, 17.0); TURN = -math.radians(30.6); REACH_ = 29.0; DECK = INFO["lake"]["level"] + 1.15; PIER = (SHORE[0] - math.sin(TURN) * REACH_, SHORE[1] + math.cos(TURN) * REACH_)
down = [(-21.6, -13.2), (-16.5, -9), (-10.5, -4.2), (-4, 2.2), (1.8, 9.2), (5.6, 13.6), (7.9, 16.6)]; LANES += [down]; HOMES = []; spots_ = [(DECK - .05, np.maximum(np.hypot(XX - SHORE[0] + 1.5, YY - SHORE[1] + 2.5) - 5, 0), 7)]
for x, y, fx, fy, dig in ((-14.0, 2.5, .64, -.77, .45), (-4.6, 11.2, .74, -.67, 1.5), (4.8, .8, -.75, .66, 0), (-6.2, -10.4, -.62, .78, 0), (-28.6, -22.0, .97, .24, 0)):      # middle of the doorstep, which way the door looks, and how far it is dug into the slope
    n = math.hypot(fx, fy); fx, fy = fx / n, fy / n; u, v = (XX - x) * -fy + (YY - y) * fx, -(XX - x) * fx - (YY - y) * fy; near_ = (np.abs(u) < 3) & (v > -4.5) & (v < 4); z = float(G[near_].mean()) - dig; out = np.hypot(np.maximum(np.abs(u) - 3.9, 0), np.maximum(np.maximum(-4.6 - v, v - 8.6), 0)); spots_.append((z, out, 8)); HOMES.append([x, y, z, math.atan2(fx, -fy)])
share = [1 / (o + .08) ** 2.5 for _, o, _ in spots_]; w = np.max([soft(1 - o / r) for _, o, r in spots_], 0) * ~inlake; G = G * (1 - w) + sum(q * z for q, (z, _, _) in zip(share, spots_)) / sum(share) * w      # all levelled in one go, so no neighbour drags another's doorstep up or down

# Fernhollow: two ring lanes beside the road, homes round the outside of each, the Great Tree in one and the fire green in the other
WEST, RW, EAST, RE = (-311.5, -32.0), 17.5, (-272.0, -36.5), 18.0; F_HOMES = []; spots_ = []; pol = lambda c, r, a: (c[0] + r * math.cos(math.radians(a)), c[1] + r * math.sin(math.radians(a)))
LANES += [[(-292.2, -14.5)] + [pol(WEST, RW, a) for a in range(46, 316, 9)] + [(-294.0, -49.6)], [(-292.6, -51.6)] + [pol(EAST, RE, a) for a in range(-140, 141, 9)] + [(-291.9, -20.5)], [pol(EAST, RE, 50), (-255.6, -14.6), (-250.6, -8.0), (-247.6, -3.4)], [pol(WEST, RW, 186), (-334, -34.6), (-339.4, -36.4)]]
for c, r, angles in ((WEST, RW, (93, 125, 157, 214, 247, 280)), (EAST, RE, (-110, -79, -47, -15, 17, 90))):
    for a in angles:
        x, y = pol(c, r + 3.3, a); q = math.radians(a + ((a * 7) % 11 - 5)); fx, fy = -math.cos(q), -math.sin(q); u, v = (XX - x) * -fy + (YY - y) * fx, -(XX - x) * fx - (YY - y) * fy; near_ = (np.abs(u) < 3) & (v > -4.5) & (v < 6); z = float(G[near_].mean()); out = np.hypot(np.maximum(np.abs(u) - 3.9, 0), np.maximum(np.maximum(-4.6 - v, v - 8.6), 0)); spots_.append((z, out, 6)); F_HOMES.append([x, y, z, math.atan2(fx, -fy)])
SAW, KILN = (-243.5, 3.0, -.62), (-345.0, -38.0); STORES = [(-300.6, -22.6, 1.9), (-301.5, -42.0, 1.25), (-262.5, -27.0, -2.4)]
for x, y, r in ((SAW[0], SAW[1], 9), (KILN[0], KILN[1], 5.5), (KILN[0] + 1, KILN[1] + 8.2, 2.5), (*WEST, 6), (*EAST, 5)) + tuple((x, y, 3.0) for x, y, _ in STORES): d = np.hypot(XX - x, YY - y); spots_.append((float(G[d < r].mean()), np.maximum(d - r, 0), 7))
share = [1 / (o + .08) ** 2.5 for _, o, _ in spots_]; w = np.max([soft(1 - o / r) for _, o, r in spots_], 0); G = G * (1 - w) + sum(q * z for q, (z, _, _) in zip(share, spots_)) / sum(share) * w
def over_road(a, b, y):
    """Where a road crosses this latitude, and which way it runs there: a gate stands square to its road."""
    L = np.array(next(r["line"] for r in INFO["roads"] if (r["a"], r["b"]) == (a, b)))[:, :2]; i = min((i for i in range(2, len(L) - 2) if L[i, 0] < -270), key=lambda i: abs(L[i, 1] - y)); d = L[i + 2] - L[i - 2]; d = d if d[1] > 0 else -d; return float(L[i, 0]), float(L[i, 1]), math.atan2(-d[0], d[1])
FERN = dict(homes=F_HOMES, west=WEST, east=EAST, well=(-281.5, -42.5), stores=STORES, saw=SAW, kiln=KILN, middle=(-294, -28), greens=[[*WEST, RW - 1], [*EAST, RE - 1], [SAW[0], SAW[1], 11], [KILN[0], KILN[1] + 2, 9]],
    giants=[(-333.5, -58, .3, 1.0), (-252.0, -64.5, 1.9, 1.12), (-337.5, -10.5, 3.1, 1.1), (-262.0, 6.5, 4.4, .95), (-283.0, -73.0, 5.2, 1.05), (-303.8, 14.5, .9, .9)], gates=[over_road("Mossbarrow", "Fernhollow", -68), over_road("Fernhollow", "Keeper's Ring", 9)],
    lamps=[(*pol(c, r - 1.75, a), math.radians(a)) for c, r, L in ((WEST, RW, (70, 110, 141, 200, 231, 264, 300)), (EAST, RE, (-125, -95, -63, -31, 1, 34, 72, 110))) for a in L] + [(-290.0, -4.5, PI), (-290.0, -34.0, PI), (-250.4, -13.0, 2.2), (-333.6, -32.4, -1.5)])

# Turfell: one ring lane west of the road with the farms round it, dug into the hill; the mill on the northern brow, the hay meadow in the east
RING, RT = (-138.0, 212.0), 17.5; T_HOMES = []; spots_ = []; MILL = (-117.5, 247.0, .10); T_STORES = [(-106.0, 233.5, .72), (-133.0, 188.6, 2.9)]
LANES += [[(-120.2, 189.5), (-121.4, 195.0)] + [pol(RING, RT, a) for a in range(318, 41, -9)] + [(-118.0, 222.6), (-111.0, 219.4)], [(-111.6, 220.0), (-113.6, 226.0), (-115.6, 233.0), (-116.8, 239.6)]]
for x, y, q in [(*pol(RING, RT + 3.3, a), math.radians(a + ((a * 7) % 11 - 5))) for a in (80, 113, 147, 181, 215, 248)] + [(-115.3, 197.0, -.04), (-115.0, 181.0, .05), (-88.6, 239.4, 1.42), (-73.6, 241.2, 1.60)]:
    fx, fy = -math.cos(q), -math.sin(q); u, v = (XX - x) * -fy + (YY - y) * fx, -(XX - x) * fx - (YY - y) * fy; near_ = (np.abs(u) < 3) & (v > -4.5) & (v < 5); z = float(G[near_].mean()); out = np.hypot(np.maximum(np.abs(u) - 4.9, 0), np.maximum(np.maximum(-4.6 - v, v - 8.8), 0)); spots_.append((z, out, 6)); T_HOMES.append([x, y, z, math.atan2(fx, -fy)])
FOLD, KALE = (-142.5, 214.5, 5.4), (-98.6, 193.6, .06)
for x, y, r in ((MILL[0], MILL[1], 5.5), (FOLD[0], FOLD[1], 6.5), (KALE[0], KALE[1], 5)) + tuple((x, y, 3.0) for x, y, _ in T_STORES): d = np.hypot(XX - x, YY - y); spots_.append((float(G[d < r].mean()), np.maximum(d - r, 0), 7))
share = [1 / (o + .08) ** 2.5 for _, o, _ in spots_]; w = np.max([soft(1 - o / r) for _, o, r in spots_], 0); G = G * (1 - w) + sum(q * z for q, (z, _, _) in zip(share, spots_)) / sum(share) * w
def by_road(a, b, x, y, side=0.0):
    """The spot on a road nearest to a point, how the road runs there, and a step to its right (side, in metres)."""
    L = np.array(next(r["line"] for r in INFO["roads"] if (r["a"], r["b"]) == (a, b)))[:, :2]; i = int(np.clip(np.argmin(np.hypot(L[:, 0] - x, L[:, 1] - y)), 2, len(L) - 3)); d = L[i + 2] - L[i - 2]; d = d / np.hypot(*d); d = d if d[1] > 0 else -d; return float(L[i, 0] + d[1] * side), float(L[i, 1] - d[0] * side), math.atan2(-d[0], d[1])
TURF = dict(homes=T_HOMES, ring=RING, mill=MILL, fold=FOLD, fold_gap=-.5, stores=T_STORES, kale=KALE, skeps=(-92.4, 196.6, -.35), wool=(-131.0, 221.6, .55), dairy=(-127.0, 206.6, .9), well=(-131.6, 203.6), middle=(-120, 212),
    stacks=[(-133.8, 216.6, 1.0), (-79.0, 226.0, 1.12), (-83.4, 228.4, .9), (-147.0, 204.6, .9)], racks=[(-93.5, 221.0, .55), (-90.0, 214.6, .55), (-86.6, 208.2, .55), (-83.0, 219.8, .55), (-79.4, 213.2, .55)],
    walls=[[by_road("Fernhollow", "Turfell", -118, y, s * 3.6)[:2] for y in (152, 156, 160, 164, 167.6)] for s in (1, -1)] + [[(-97.4, 226.6), (-91.0, 230.6), (-84.0, 232.2), (-76.0, 232.4)], [(-76.0, 232.4), (-72.0, 224.0), (-71.6, 214.0), (-75.6, 205.6), (-84.0, 201.8), (-93.0, 201.4), (-102.0, 203.4), (-106.6, 209.4)], [(-104.2, 189.0), (-93.6, 188.4), (-93.0, 192.4)], [(-104.2, 189.0), (-104.4, 198.4), (-99.0, 198.8)]],
    gates=[by_road("Fernhollow", "Turfell", -118, 170), by_road("Turfell", "Lanternfall", -63, 236)], greens=[[-122, 214, 46], [-85, 215, 24]],
    lamps=[pol(RING, RT - 2.2, a) for a in (62, 97, 130, 164, 198, 232, 265, 298)] + [(-117.6, 188.6), (-117.6, 205.2), (-105.2, 220.0), (-81.4, 238.6), (-118.6, 237.0)])

# Lanternfall: the light on the north-east cliff, the keepers' two homes on the lane to it, the lantern tree where the roads meet, and the Warden's round floor on the west cliff
LIGHT, ARENA, L_TREE = (177.0, 402.0, math.radians(-49)), (116.0, 396.0, -43.0), (142.5, 389.0); L_HOMES = []; spots_ = []; run_ = pol(LIGHT, 6.4, -139); L_STORE = (165.4, 397.4, math.atan2(.585, .81))
LANES += [[(148.0, 380.0), (154.0, 383.4), (160.4, 388.0), (166.5, 392.6), run_], [(133.6, 378.6), (131.6, 381.4), pol(ARENA, 17.0, ARENA[2])]]
for x, y, fx, fy in ((163.9, 386.0, -.585, .81), (157.2, 390.4, .585, -.81)):
    u, v = (XX - x) * -fy + (YY - y) * fx, -(XX - x) * fx - (YY - y) * fy; near_ = (np.abs(u) < 3) & (v > -4.5) & (v < 5); z = float(G[near_].mean()); out = np.hypot(np.maximum(np.abs(u) - 4.0, 0), np.maximum(np.maximum(-4.6 - v, v - 8.6), 0)); spots_.append((z, out, 6)); L_HOMES.append([x, y, z, math.atan2(fx, -fy)])
for x, y, r in ((LIGHT[0], LIGHT[1], 7.5), (ARENA[0], ARENA[1], 21.5), (*L_TREE, 4), (L_STORE[0] - .8, L_STORE[1] + 1.2, 3), (177.5, 385.0, 5)): d = np.hypot(XX - x, YY - y); spots_.append((float(np.median(G[d < r * .8])), np.maximum(d - r, 0), 7))
share = [1 / (o + .08) ** 2.5 for _, o, _ in spots_]; w = np.max([soft(1 - o / r) for _, o, r in spots_], 0); G = G * (1 - w) + sum(q * z for q, (z, _, _) in zip(share, spots_)) / sum(share) * w
KEEP = dict(homes=L_HOMES, light=LIGHT, arena=ARENA, tree=L_TREE, store=L_STORE, bell=(172.5, 413.5, .3), flag=(187.0, 396.5, -1.27), kale=(177.5, 385.0, .62), glass=(186.2, 388.6, 1.9), benches=[(184.2, 390.6, 1.75), (110.0, 418.6, 3.1), (166.5, 409.5, 2.9)],
    walls=[[(166.0, 416.4), (172.0, 418.0), (179.0, 415.5), (186.0, 410.0), (190.0, 403.0), (190.6, 395.0), (189.6, 388.0), (188.0, 381.0)]], gates=[by_road("Turfell", "Lanternfall", 108, 356), by_road("Kelpwick", "Lanternfall", 176, 352)],
    greens=[[116, 396, 25], [177, 402, 15], [142.5, 389, 9], [162, 388, 12], [180, 386, 9]], lamps=[(150.6, 384.6), (160.2, 384.4), (164.0, 394.6), (170.6, 392.6), (137.0, 382.4), (146.2, 376.6)])
# The Mire: a drowned wood in a hollow the sea can't reach. A boardwalk goes from the road over the pools to a dry islet with a lookout, on to
# the Mire Mother's clearing (a wide sheet of shallow water), and back to the road along the other side.
BOG, DECK_M = .72, 1.34; ISLET, NEST = (231.2, -180.0, 10.0), (250.0, -145.0, 23.0); basin = (np.hypot((XX - 236) / 1.08, YY + 172) < 84) & (YY > -252)
M_WALKS = [curve(w) for w in ([(212.6, -240.6), (214.2, -234.4), (219, -229), (225.5, -224.6), (228.6, -217), (226.2, -208), (228, -199.6), (232.6, -193), (233.6, -186.4)], [(238.2, -174.8), (241.4, -171), (246, -168.6), (250, -167.4)], [(250, -167.4), (254.6, -171), (257.2, -178), (259.4, -187.6), (264.4, -197), (266.6, -206.6), (263.6, -216.4), (258.8, -226), (254.4, -235.4), (251.4, -244.8)])]
M_WALKS[1] = curve([(238.2, -174.8), (241.4, -171), (245.6, -168.9), (251.0, -168.2)]); M_WALKS[2] = curve([(251.0, -168.2), (255.4, -171.6), (257.6, -178.4), (259.4, -187.6), (264.4, -197), (266.6, -206.6), (263.6, -216.4), (258.8, -226), (254.4, -235.4), (251.4, -244.8)])
d = np.hypot(XX - NEST[0], YY - NEST[1]); w = soft(1 - (d - NEST[2] + 5) / 8); G = G * (1 - w) + (BOG - .34 + 1.1 * gaussian_filter(np.random.default_rng(8).normal(0, 1, G.shape), 3.2)) * w      # knee-deep and nearly flat: room for a fight
d = np.hypot(XX - 231.5, YY + 206); w = soft(1 - (d - 4) / 6); G = G * (1 - w) + np.minimum(G, -.55) * w      # a pool under the herb gatherer's house
d = np.hypot(XX - ISLET[0], YY - ISLET[1]); w = soft(1 - (d - ISLET[2]) / 6); G = G * (1 - w) + (DECK_M - .02) * w
for L in M_WALKS: d = cKDTree(L).query(np.stack([XX, YY], -1).reshape(-1, 2), distance_upper_bound=12)[0].reshape(G.shape); G = np.where(np.minimum(d, 12) < 6, np.minimum(G, .90 + np.maximum(d - 1.6, 0) * .45), G)
M_ENDS = [M_WALKS[0][0], M_WALKS[0][-1], M_WALKS[1][0], M_WALKS[2][-1]]
for x, y in M_ENDS: w = soft(1 - (np.hypot(XX - x, YY - y) - 1.6) / 4); G = G * (1 - w) + (DECK_M - .03) * w      # the boards start level with the soil
SPLICE += [("Mossbarrow", "The Mire", "end", [(228, -258), (221.6, -253.4), (216, -248), (213.2, -243), (212.6, -240.6)]), ("The Mire", "Kelpwick", "start", [(212.6, -240.6), (213.2, -243), (216, -248), (221.6, -253.4), (228, -258)])]
LANES += [[(251.4, -244.8), (250.6, -249), (249.6, -254), (249, -260.6)], [(233.6, -186.4), (234.4, -183), (236.4, -178.6), (238.2, -174.8)], [(233.9, -184.4), (231.4, -184.8), (229.2, -184.2)]]
def beside(L, x, y, side):
    """A spot on a boardwalk near a point, stepped sideways off it, and which way it looks back at the boards."""
    i = int(np.clip(np.argmin(np.hypot(L[:, 0] - x, L[:, 1] - y)), 2, len(L) - 3)); d = L[i + 2] - L[i - 2]; d = d / np.hypot(*d); n = np.array([d[1], -d[0]]) * side; return float(L[i, 0] + n[0]), float(L[i, 1] + n[1]), math.atan2(-n[0], n[1])
MIRE = dict(bog=BOG, deck=DECK_M, islet=ISLET, nest=NEST, walks=[L[::1].round(3).tolist() for L in M_WALKS], hut=beside(M_WALKS[0], 226.6, -206.5, 2.62), tower=(225.4, -181.6, PI / 2), shelter=(231.0, -172.8, 0.0), fire=(231.0, -176.6), gates=[(213.0, -242.4, -.30), (251.0, -247.0, .16)], greens=[[*ISLET], [NEST[0], NEST[1], NEST[2] + 1]],
    lamps=[beside(L, x, y, s * .80) for L, x, y, s in ((M_WALKS[0], 217, -231, 1), (M_WALKS[0], 228.6, -217, 1), (M_WALKS[0], 228, -199.6, -1), (M_WALKS[1], 245, -169, 1), (M_WALKS[2], 257.5, -178, -1), (M_WALKS[2], 264.4, -197, 1), (M_WALKS[2], 263.6, -216.4, -1), (M_WALKS[2], 254.4, -235.4, 1))])

# Keeper's Ring: an arch on the road, then a round mirror pool with the first lantern in its middle, old stones round it, and the golden tree behind, all in one line
K_AT, K_UP = (-331.0, 171.0), 43.62; u_ = np.array([-331.0 + 324.2, 171.0 - 151.6]); u_ = u_ / np.hypot(*u_); k_ = lambda a, b=0.0: (float(K_AT[0] + u_[0] * a + u_[1] * b), float(K_AT[1] + u_[1] * a - u_[0] * b)); K_POOL = 7.6; K_TREE = k_(25.5)
d = np.hypot(XX - K_AT[0], YY - K_AT[1]); w = soft(1 - (d - 19.5) / 14); G = G * (1 - w) + K_UP * w
d2 = np.hypot(XX - K_TREE[0], YY - K_TREE[1]); w = soft(1 - (d2 - 4) / 7) * np.clip((d - 19.5) / 4, 0, 1); G = G * (1 - w) + (K_UP + .15) * w; K_VIEW = (-352.2, 176.4)
SPLICE += [("Fernhollow", "Keeper's Ring", "end", [k_(-27), k_(-20), k_(-13.0), k_(-10.6)])]; K_RING = [(K_AT[0] + 10.6 * math.cos(a), K_AT[1] + 10.6 * math.sin(a)) for a in (math.atan2(-u_[1], -u_[0]) + i * PI / 18 for i in range(37))]; LANES += [K_RING, [min(K_RING, key=lambda p: math.hypot(p[0] - K_VIEW[0], p[1] - K_VIEW[1])), (-346.0, 175.2), K_VIEW], [min(K_RING, key=lambda p: math.hypot(p[0] - K_TREE[0], p[1] - K_TREE[1])), k_(20.5)]]
RINGS = dict(at=K_AT, up=K_UP, pool=K_POOL, axis=math.atan2(u_[1], u_[0]), tree=K_TREE, arch=(*k_(-19.0), math.atan2(u_[1], u_[0]) - PI / 2), view=(*K_VIEW, PI / 2 + .1), greens=[[*K_AT, 20.5], [*K_TREE, 7.5], [*K_VIEW, 7], [*k_(-24), 5]], lamps=[k_(-15.4, 2.5), k_(-15.4, -2.5), k_(13.2, 6.2), k_(13.2, -6.2), (-349.0, 173.6)])
VILLAGES = ["Kelpwick", "Mossbarrow", "Stillmere", "Fernhollow", "Turfell", "Lanternfall", "TheMire", "KeepersRing"]

# ---- The river and the lake ----
LAKE = INFO["lake"]["level"]; line = Z["river_line"].astype(float); mid = np.array(INFO["lake"]["at"], float); a = line[0]; to_lake = (mid - a) / np.hypot(*(mid - a)); q = 0.0
while not Z["lake"][int(round(a[1] + to_lake[1] * q)) + HALF, int(round(a[0] + to_lake[0] * q)) + HALF] and q < 30: q += .5
line = np.concatenate([[a + to_lake * v for v in np.arange(q + 5, 0, -2.0)], line]); run = np.r_[0, np.cumsum(np.hypot(*np.diff(line, axis=0).T))]; t = np.arange(0, run[-1], .5); line = np.stack([np.interp(t, run, line[:, 0]), np.interp(t, run, line[:, 1])], 1)
pick = lambda p: map_coordinates(G, [p[:, 1] + HALF, p[:, 0] + HALF], order=1, mode="nearest"); bed = pick(line); bed[t < q + 12] = np.minimum(bed[t < q + 12], 16.1)       # the lake runs out over a low sill
i0, i1, i2 = [int(np.argmin(np.hypot(line[:, 0] - x, line[:, 1] - y))) for x, y in ((14.5, -204.1), (6.5, -213.0), (1.3, -228))]; bed[i0:i1] = np.interp(np.arange(i0, i1), [i0, i1], [bed[i0], 3.75]); bed[i1:i2] = np.linspace(3.75, 3.38, i2 - i1)      # the falls sit just above the road bridge
bed = np.minimum.accumulate(gaussian_filter1d(bed, 3, mode="nearest")); level = np.minimum(np.minimum.accumulate(bed + .85), LAKE); level[t < q + 6] = LAKE; level = np.minimum.accumulate(gaussian_filter1d(level, 4, mode="nearest")); end = int(np.argmax(bed < -.9)); line, bed, level = line[:end], bed[:end], np.maximum(level[:end], -.12)
box = np.s_[line[:, 1].min().astype(int) + HALF - 12:line[:, 1].max().astype(int) + HALF + 13, line[:, 0].min().astype(int) + HALF - 12:line[:, 0].max().astype(int) + HALF + 13]; d, i = cKDTree(line).query(np.stack([XX[box], YY[box]], -1).reshape(-1, 2)); d = d.reshape(XX[box].shape); i = i.reshape(d.shape)
G[box] = np.where(d < 9, np.minimum(G[box], bed[i] + np.maximum(d - 3.2, 0) * .72), G[box])

roads = []
for r in INFO["roads"]:
    L = [tuple(p[:2]) for p in r["line"]]; near = lambda p: int(np.argmin([math.hypot(x - p[0], y - p[1]) for x, y in L]))
    for a, b, part, new in SPLICE:
        if (a, b) != (r["a"], r["b"]): continue
        L = new + L[near(new[-1]) + 1:] if part == "start" else L[:near(new[0])] + new if part == "end" else L[:near(new[0])] + new + L[near(new[-1]) + 1:]
    roads.append(curve(L))
SPURS = [curve(l) for l in SPURS]; lanes = [curve(l) for l in LANES]

# ---- Level the ground under our own new stretches, so a road never tilts sideways or climbs a bank ----
street = np.zeros(G.shape, bool)
for a, b, c, d in PAVE: street |= (XX > a) & (XX < b) & (YY > c) & (YY < d)
for L, half in [(curve(v[3]), ROAD) for v in SPLICE] + [(l, LANE) for l in lanes]:
    z = gaussian_filter1d(map_coordinates(G, [L[:, 1] + HALF, L[:, 0] + HALF], order=1), 9, mode="nearest"); z = np.where(np.hypot((L[:, 0] - 236) / 1.08, L[:, 1] + 172) < 84, np.maximum(z, DECK_M - .02), np.maximum(z, 1.95)); under = np.zeros(len(L), bool); s = np.s_[max(0, int(L[:, 1].min()) + HALF - 12):int(L[:, 1].max()) + HALF + 13, int(L[:, 0].min()) + HALF - 12:int(L[:, 0].max()) + HALF + 13]
    for x, y, bank, t in BRIDGES:      # the road climbs to the bridge's deck and leaves the river bed alone
        u, v = L[:, 0] - x, L[:, 1] - y; along = np.abs(-u * math.sin(t) + v * math.cos(t)); by = np.hypot(u, v); k = 1 - soft((by - 10.5) / 15); z = z * (1 - k) + (bank + .06) * k; under |= (by < 8.4) & (along < 8.4)
    d, i = cKDTree(L).query(np.stack([XX[s], YY[s]], -1).reshape(-1, 2)); d = d.reshape(XX[s].shape); keep = (1 - soft((d - half - .5) / 5)) * ~WALLED[s] * ~street[s] * ~under[i].reshape(d.shape); G[s] = G[s] * (1 - keep) + z[i].reshape(d.shape) * keep

for x, y in cabins: d = np.hypot(np.maximum(np.maximum(x + .6 - XX, XX - (x + 11)), 0), np.maximum(np.abs(YY - y) - 3.6, 0)); G = np.minimum(G, 1.05 + d * .62)      # Kelpwick's cabins stand over the water on posts: the ground stays well below their floors (1.9 m)

# ---- Round off what the digging left: harbour ends, river banks, terraces. Real walls, paving and roads keep their edges ----
open_end = (YY < QUAY - 1.5) & ((XX > -30) | (XX < -143)) | (XX > 337.5) & ((YY < 41) | (YY > 92)); allroads = np.concatenate(roads + lanes + SPURS); near_road = cKDTree(allroads).query(np.stack([XX, YY], -1).reshape(-1, 2), distance_upper_bound=9, workers=4)[0].reshape(G.shape)
past = QUAY - YY; k = np.argmin(np.abs(line[:, 1][None] - YY[:, :1]), 1); bank = XX - line[k, 0][:, None] - 3.5; G = np.where((past > 0) & (XX > -21) & (XX < 12) & (YY > -365), np.minimum(G, np.maximum(-.9 - past * .45, -3.5) + np.maximum(bank, 0) * .6), G)      # no shelf left between the harbour and the river: it opens straight into the sea
keep = np.maximum((binary_dilation(street, iterations=2) | WALLED) & ~open_end, 1 - soft((np.minimum(near_road, 9) - 2.5) / 3)); G = round_off(G, .45, keep, 2.4, 6)
d, i = cKDTree(line).query(np.stack([XX[box], YY[box]], -1).reshape(-1, 2)); d = d.reshape(XX[box].shape); i = i.reshape(d.shape); G[box] = np.where(d < 3.4, np.minimum(G[box], bed[i]), G[box]); G = np.where(inlake, np.minimum(G, lk - .08), G)

for L in M_WALKS: d = np.minimum(cKDTree(L).query(np.stack([XX, YY], -1).reshape(-1, 2), distance_upper_bound=8)[0].reshape(G.shape), 8); e = np.min([np.hypot(XX - x, YY - y) for x, y in M_ENDS], 0); G = np.where((d < 1.6) & (e > 1), np.minimum(G, np.maximum(1.0, DECK_M - .06 - (e - 1) * .12)), G)      # soil never comes up through the boards
d = np.hypot(XX - K_AT[0], YY - K_AT[1]); G = np.where(d < K_POOL - .6, K_UP - .62, G)      # the mirror pool; its stone rim hides the step
bog = basin & (G < BOG); marsh = distance_transform_edt(~bog)
# ---- Distances to every edge, each half metre. Below 0 = inside ----
N = 2048; ax = (np.arange(N) + .5) / 2 - HALF; X, Y = np.meshgrid(ax, ax); spots = np.stack([X, Y], -1).reshape(-1, 2)
def to(lines): return np.minimum(cKDTree(np.concatenate(lines)).query(spots, distance_upper_bound=14, workers=4)[0], 14).reshape(N, N)
road = to(roads); lane = to(lanes + SPURS); path = np.minimum(road - ROAD, lane - LANE)
paved = np.full((N, N), 14.0)
for a, b, c, d in PAVE:
    u, v = np.maximum(a - X, X - b), np.maximum(c - Y, Y - d); paved = np.minimum(paved, np.hypot(np.maximum(u, 0), np.maximum(v, 0)) + np.minimum(np.maximum(u, v), 0))
fine = lambda f, order=1: map_coordinates(f, [(Y + HALF).ravel(), (X + HALF).ravel()], order=order, mode="nearest").reshape(N, N)
def clean(m, least):
    """No crumbs: patches smaller than so many square metres go, and so do holes of that size."""
    for want in (True, False):
        l, n = label(m == want); size = np.bincount(l.ravel()); drop = (size < least * 4)[l] & (l > 0); m = np.where(drop, not want, m)
    return m
def edge(m): d = np.where(m, .25 - distance_transform_edt(m) / 2, distance_transform_edt(~m) / 2 - .25); return gaussian_filter(d, 1.2)
gy, gx = np.gradient(gaussian_filter(G, .9)); steep = np.hypot(gx, gy) * ~WALLED
crag = edge(clean(gaussian_filter(fine(steep), 1.5) > .66, 90)); crag = np.maximum(crag, np.maximum(.9 - path, .6 - paved))            # rock keeps off roads and paving
dr, ir = cKDTree(line).query(spots, distance_upper_bound=8, workers=4); lvl = np.append(level, -99)[ir].reshape(N, N); wet = (fine(inlake.astype(float)) > .5) | (fine(G) < lvl + .10) | ((fine(G) < -.15) & (fine(basin.astype(float)) < .5))      # every bed under water (the Mire's is peat, not sand)
big, _ = label(G < -2); size = np.bincount(big.ravel()); size[0] = 0; coast = distance_transform_edt(big != size.argmax())      # dry sand only within 30 m of the open sea: low ground further in is marsh (the Mire), not beach
beach = edge(clean(((gaussian_filter(fine(np.where(WALLED, 3, G)), 2.5) < 1.45) & (fine(coast) < 30)) | wet, 90)); beach = np.maximum(beach, .3 - paved); crag = np.maximum(crag, .5 - edge(clean(wet, 30)))      # under water it is sand: no grass, no bare rock
kinds = dict(path=path, paved=paved, crag=crag, beach=beach)
np.savez_compressed(os.path.join(SRC, "paths_Island.npz"), bog=np.where(basin, BOG, -99).astype("f4"), mirror=np.array([*K_AT, K_POOL, K_UP - .14], "f4"), river=np.c_[line, level].astype("f4"), ground=G.astype("f4"), road=np.minimum(road, lane)[1::2, 1::2].astype("f4"), **{k: v.astype("f4") for k, v in kinds.items()}); json.dump(dict(villages=VILLAGES, cabins=cabins, bridges=BRIDGES, canal=CANAL, quay=QUAY, stillmere=dict(pier=PIER, turn=TURN, reach=REACH_, deck=DECK, homes=HOMES), fernhollow=FERN, turfell=TURF, lanternfall=KEEP, themire=MIRE, keepersring=RINGS, start=dict(Kelpwick=[331, 60], Mossbarrow=[-79, -290], Stillmere=[-10, -4], Fernhollow=[-292, -30], Turfell=[-120, 200], Lanternfall=[148, 380], TheMire=[214, -238], KeepersRing=[-324, 152])), open(os.path.join(SRC, "plan_Island.json"), "w"))
Image.fromarray(np.stack([np.clip(127.5 - kinds[k] / 8 * 255, 0, 255) for k in ("path", "paved", "crag", "beach")], -1).round().astype("u1")[::-1], "RGBA").save(OUT)      # top row = north, as pictures are; 0.5 = the edge, brighter = inside, 8 m from black to white
print("PATHS", "roads", len(roads), "lanes", len(lanes), "cabins", cabins, "share of land:", {k: round(float(((v < 0) & (fine(G) > 0)).sum() / (fine(G) > 0).sum()), 3) for k, v in kinds.items()})
