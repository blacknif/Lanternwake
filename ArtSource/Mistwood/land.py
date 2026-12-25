# Lanternwake - Mistwood/land.py
# The shape of Mistwood: a 1 km square of numbers (a height every metre) with its mountain, lake, river, coves, flat
# ground for a town and villages, and roads that find their own easiest way between them. Everything later (the Blender
# scene, the Unity island) reads the files this writes, so change the PLACES here and run it all again.
#   python land.py <out folder>
import sys, os, json, math, heapq
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True)
N = 1025; HALF = 512.0                                   # metres either side of the middle
rng = np.random.default_rng(7)
ax = np.linspace(-HALF, HALF, N); X, Y = np.meshgrid(ax, ax)        # x east, y north
sm = lambda x: np.clip(x, 0, 1) ** 2 * (3 - 2 * np.clip(x, 0, 1))
def blur(a, r):
    """A soft average r metres wide (three box passes)."""
    k = max(1, int(r)); 
    for _ in range(3):
        for axis in (0, 1):
            p = np.pad(a, [(k + 1, k) if i == axis else (0, 0) for i in (0, 1)], mode='edge'); c = np.cumsum(p, axis=axis)
            a = (np.take(c, range(2 * k + 1, c.shape[axis]), axis) - np.take(c, range(0, c.shape[axis] - 2 * k - 1), axis)) / (2 * k + 1)
    return a
def noise(size, seed, x=None, y=None):
    """Smooth random hills, `size` metres apart, -1..1."""
    x, y = (X if x is None else x) / size + 100, (Y if y is None else y) / size + 100; g = np.random.default_rng(seed).uniform(0, 2 * np.pi, (256, 256))
    i, j = np.floor(x).astype(int), np.floor(y).astype(int); u, v = x - i, y - j; q = lambda t: t * t * t * (t * (t * 6 - 15) + 10)
    d = lambda a, b: np.cos(g[(j + b) % 256, (i + a) % 256]) * (u - a) + np.sin(g[(j + b) % 256, (i + a) % 256]) * (v - b)
    return 1.5 * ((d(0, 0) * (1 - q(u)) + d(1, 0) * q(u)) * (1 - q(v)) + (d(0, 1) * (1 - q(u)) + d(1, 1) * q(u)) * q(v))
fbm = lambda size, seed, octaves=5: sum(noise(size / 2 ** k, seed + k) * 0.5 ** k for k in range(octaves))
ridged = lambda size, seed, octaves=5: sum((1 - np.abs(noise(size / 2 ** k, seed + k))) ** 2 * 0.5 ** k for k in range(octaves)) / 1.9

# ---- The places. at: (east, north); r: flat ground; h: its height above the sea ----
PLACES = {
    "Mossbarrow":  dict(at=(-75, -290), r=92, h=4.5, kind="town",    note="the main town, round its harbour"),
    "Fernhollow":  dict(at=(-290, -40), r=52, h=27,  kind="forest",  note="woodcutters, under the biggest trees"),
    "Stillmere":   dict(at=(20, 10),    r=46, h=19,  kind="lake",    note="stilt houses on the lake"),
    "Kelpwick":    dict(at=(312, 88),   r=48, h=4.0, kind="cove",    note="a fishing village in the east cove"),
    "Turfell":     dict(at=(-120, 215), r=44, h=52,  kind="hill",    note="turf-roofed farms up on the moor"),
    "Lanternfall": dict(at=(150, 380),  r=46, h=30,  kind="light",   note="the lighthouse, and the Mossbound Warden"),
    "The Mire":    dict(at=(235, -170), r=70, h=1.1, kind="mire",    note="a drowned wood: the Mire Mother's"),
    "Keeper's Ring": dict(at=(-330, 170), r=24, h=44, kind="ruin",   note="ruins of the first keepers"),
}
LAKE = dict(at=(60, 48), r=(74, 50), level=17.6)

# ---- Coast: a rough outline, pushed about by noise, with bays bitten out of it ----
wx, wy = X + 46 * fbm(210, 11, 4), Y + 46 * fbm(210, 31, 4)
SHAPE = [(0, 405), (25, 420), (50, 405), (68, 455), (90, 395), (115, 385), (140, 430), (165, 425), (190, 410), (215, 415), (240, 400), (262, 385), (285, 390), (310, 415), (335, 400), (360, 405)]
a = np.degrees(np.arctan2(wy, wx)) % 360; R = np.interp(a, [s[0] for s in SHAPE], [s[1] for s in SHAPE]); land = R - np.hypot(wx, wy)      # metres in from the shore, more or less
def bite(px, py, r, soft=30):
    global land
    d = np.hypot(X - px + 12 * noise(60, 5), Y - py + 12 * noise(60, 6)) - r; k = np.clip(0.5 + 0.5 * (d - land) / soft, 0, 1); land = land * k + d * (1 - k) - soft * k * (1 - k)
bite(-75, -412, 66); bite(-52, -372, 40); bite(-105, -365, 26); bite(415, 45, 58); bite(372, 62, 40); bite(330, -330, 60); bite(-450, 60, 48); bite(20, 480, 60); bite(-250, 400, 45); bite(-330, -330, 45)

# ---- Height ----
steep = sm((Y + 120) / 260 + 0.45 * fbm(160, 51, 3)) * 0.85                                   # the north and west shores are cliffs, the south is beaches
shore = np.where(land < 0, land * 0.22 - 0.35 * np.clip(-land, 0, 10) , (1 - steep) * 5.5 * sm(land / 60) + steep * 17 * sm(land / 22))
inland = sm(land / 170)
hill = lambda px, py, rx, ry, ang=0: np.exp(-(((X - px) * math.cos(ang) + (Y - py) * math.sin(ang)) / rx) ** 2 - ((-(X - px) * math.sin(ang) + (Y - py) * math.cos(ang)) / ry) ** 2)
rock = ridged(190, 71, 6)
H = shore + inland * (13 + 11 * fbm(150, 61, 5)) + sm(land / 90) * (
    hill(170, 215, 120, 92, 0.5) * (62 + 74 * rock) + hill(-190, 205, 170, 105, -0.25) * (32 + 20 * rock) + hill(-300, -20, 120, 150) * (12 + 14 * rock) + hill(280, -20, 95, 60, 0.4) * (10 + 26 * rock) + hill(-190, -165, 90, 60, 0.3) * (8 + 18 * rock) + hill(110, -190, 80, 60, 0.2) * (6 + 16 * rock))
H = np.where(land < 0, np.maximum(shore, -22), H)

# ---- Rain: thousands of drops run downhill, cutting gullies and filling hollows ----
def rain(H, drops, steps=70):
    H = H.copy(); px, py = rng.uniform(5, N - 6, drops), rng.uniform(5, N - 6, drops); vx = np.zeros(drops); vy = np.zeros(drops); sed = np.zeros(drops); speed = np.ones(drops); water = np.ones(drops)
    for _ in range(steps):
        i, j = px.astype(int), py.astype(int); u, v = px - i, py - j
        a, b, c, d = H[j, i], H[j, i + 1], H[j + 1, i], H[j + 1, i + 1]; gx, gy = (b - a) * (1 - v) + (d - c) * v, (c - a) * (1 - u) + (d - b) * u; h0 = a * (1 - u) * (1 - v) + b * u * (1 - v) + c * (1 - u) * v + d * u * v
        vx, vy = vx * 0.55 - gx * 0.45, vy * 0.55 - gy * 0.45; l = np.hypot(vx, vy) + 1e-9; vx, vy = vx / l, vy / l; nx, ny = np.clip(px + vx, 2, N - 4), np.clip(py + vy, 2, N - 4)
        i2, j2 = nx.astype(int), ny.astype(int); u2, v2 = nx - i2, ny - j2; h1 = H[j2, i2] * (1 - u2) * (1 - v2) + H[j2, i2 + 1] * u2 * (1 - v2) + H[j2 + 1, i2] * (1 - u2) * v2 + H[j2 + 1, i2 + 1] * u2 * v2
        fall = h1 - h0; carry = np.maximum(-fall, 0.01) * speed * water * 5; more = np.where(fall > 0, np.minimum(fall, sed), np.where(sed > carry, (sed - carry) * 0.25, -np.minimum((carry - sed) * 0.28, np.maximum(-fall, 0)))); alive = h0 > 0.3; more = more * alive
        for (q, w) in ((0, (1 - u) * (1 - v)), (1, u * (1 - v)), (N, (1 - u) * v), (N + 1, u * v)): np.add.at(H.reshape(-1), j * N + i + q, more * w)
        sed -= more; speed = np.sqrt(np.clip(speed ** 2 - fall * 3, 0.01, 9)); water *= 0.985; px, py = nx, ny
    return H
for k in range(6): H = rain(H, 26000)
H = np.where(H > 0.5, blur(H, 1) * 0.6 + H * 0.4, blur(H, 2))

# ---- Lake, then level ground for the places ----
def level(px, py, r, h, soft, strength=1.0):
    global H
    d = np.hypot(X - px, Y - py) + 20 * noise(64, 91) + 6 * noise(24, 92); k = sm(1 - (d - r) / soft) * strength; H = H * (1 - k) + (h + 0.35 * noise(26, 93) + (H - h) * 0.05) * k
lx, ly = LAKE["at"]; e = np.hypot((X - lx) / LAKE["r"][0], (Y - ly) / LAKE["r"][1]) + 0.30 * noise(62, 95) + 0.10 * noise(21, 96)
k = sm((2.1 - e) / 0.95); H = H * (1 - k) + np.maximum(np.minimum(H, LAKE["level"] + 3 + (e - 1) * 11), LAKE["level"] + 0.9) * k; H = np.where(e < 1.08, np.minimum(H, LAKE["level"] + 1.0 - sm((1.08 - e) / 0.5) * 7.5), H)
lake = (e < 1.12) & (H < LAKE["level"])
for name, p in PLACES.items():
    if p["kind"] == "lake": continue
    level(*p["at"], p["r"], p["h"], 46 if p["h"] > 10 else 34)
    if p["kind"] in ("town", "cove"):    # the harbour itself stays water
        H = np.where(land < 6, np.minimum(H, np.maximum(land * 0.35, -9) + 0.6), H)
mire = PLACES["The Mire"]; MD = np.hypot((X - mire["at"][0]) / 1.12, (Y - mire["at"][1]) * 1.08) + 26 * noise(70, 94) + 8 * noise(24, 90); d = MD; H = np.where(d < 95, H * (1 - sm((95 - d) / 48)) + (0.5 + 1.25 * noise(17, 97) + 0.6 * noise(7, 98)) * sm((95 - d) / 48), H)

# ---- River: from the lake down to the town's bay ----
def curve(pts, step=2.0):
    p = np.array(pts, float); p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); o = []
    for a, b, c, d in zip(p, p[1:], p[2:], p[3:]):
        n = max(2, int(np.linalg.norm(c - b) / step))
        for t in np.linspace(0, 1, n, endpoint=False): o.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(o + [p[-2]])
at = lambda f, x, y: f[np.clip(np.round(np.asarray(y) + HALF).astype(int), 0, N - 1), np.clip(np.round(np.asarray(x) + HALF).astype(int), 0, N - 1)]
RIVER = curve([(40, 2), (28, -40), (52, -88), (18, -130), (34, -178), (2, -222), (10, -268), (-8, -318), (-20, -360), (-40, -405)])
def near(line, reach):
    """How far every metre is from a line, and which point of it is nearest (only looked at within reach)."""
    best = np.full(H.shape, 1e9); who = np.zeros(H.shape, int); r = int(reach) + 1
    for n, (x, y) in enumerate(line):
        i, j = int(x + HALF), int(y + HALF); a, b, c, d = max(0, i - r), min(N, i + r), max(0, j - r), min(N, j + r)
        q = np.hypot(X[c:d, a:b] - x, Y[c:d, a:b] - y); m = q < best[c:d, a:b]; best[c:d, a:b][m] = q[m]; who[c:d, a:b][m] = n
    return best, who
bed = np.linspace(0, 1, len(RIVER)); bed = np.interp(bed, [0, 0.12, 0.5, 0.8, 1], [LAKE["level"] - 0.2, LAKE["level"] - 1.2, 8.5, 1.0, -0.4]); bed = np.minimum.accumulate(np.minimum(bed, at(blur(H, 5), RIVER[:, 0], RIVER[:, 1]) - 0.4))
rd, rw = near(RIVER, 40); wide = 4.2 + 3.2 * rw / len(RIVER); wet = bed[rw]
H = np.where(rd < 40, np.minimum(H, wet - 1.3 + np.maximum(0, rd - wide * 0.6) ** 1.25 * 0.42), H); river = (rd < wide + 0.6)

# ---- Roads: each finds the gentlest way over the ground ----
G = 4; h4 = H[::G, ::G]; M = h4.shape[0]; wet4 = (h4 < 1.0) | lake[::G, ::G]; riv4 = river[::G, ::G]
ruts = np.zeros((M, M), bool)
def road(a, b):
    s, t = [(int((p[1] + HALF) / G), int((p[0] + HALF) / G)) for p in (a, b)]; cost = {s: 0}; came = {}; q = [(0, s)]
    while q:
        _, u = heapq.heappop(q)
        if u == t: break
        for dj in (-1, 0, 1):
            for di in (-1, 0, 1):
                v = (u[0] + dj, u[1] + di)
                if v == u or not (0 <= v[0] < M and 0 <= v[1] < M): continue
                l = math.hypot(di, dj) * G; g = abs(h4[v] - h4[u]) / l; c = l * (1 + (g / 0.09) ** 2) * (0.55 if ruts[v] else 1) + (260 if wet4[v] and v != t else 0) + (22 if riv4[v] else 0); n = cost[u] + c
                if n < cost.get(v, 1e18): cost[v] = n; came[v] = u; heapq.heappush(q, (n + G * 0.55 * math.hypot(v[0] - t[0], v[1] - t[1]), v))
    path = [t]
    while path[-1] != s: path.append(came[path[-1]])
    for p in path: ruts[p] = True
    p = np.array([(i * G - HALF, j * G - HALF) for j, i in path[::-1]], float)
    for _ in range(3): p[1:-1] = (p[:-2] + p[1:-1] * 2 + p[2:]) / 4
    return curve(p[::3] if len(p) > 9 else p)
P_ = lambda n: PLACES[n]["at"]; LAKESIDE = (-22, -6); PLACES["Stillmere"]["at"] = LAKESIDE
LINKS = [("Mossbarrow", "Stillmere"), ("Mossbarrow", "Fernhollow"), ("Fernhollow", "Keeper's Ring"), ("Fernhollow", "Turfell"), ("Stillmere", "Turfell"), ("Stillmere", "Kelpwick"), ("Turfell", "Lanternfall"), ("Kelpwick", "Lanternfall"), ("Mossbarrow", "The Mire"), ("The Mire", "Kelpwick")]
ROADS = [dict(a=a, b=b, line=road(P_(a), P_(b))) for a, b in LINKS]
trail = np.full(H.shape, 1e9)
for r in ROADS:
    z = blur(H, 3); z = at(z, r["line"][:, 0], r["line"][:, 1]); k = 9; z = np.convolve(np.pad(z, k, mode='edge'), np.ones(2 * k + 1) / (2 * k + 1), 'valid'); r["z"] = np.maximum(z, 1.2)
    d, w = near(r["line"], 12); keep = 1 - sm((d - 2.2) / 6.5); keep = np.where(river | lake, 0, keep); H = H * (1 - keep) + (r["z"][w] - 0.12) * keep; trail = np.minimum(trail, d)
gy, gx = np.gradient(blur(H, 1)); slope = np.hypot(gx, gy)

# ---- What grows where: colours for the map and the ground ----
C = lambda *c: np.array(c, float); col = np.zeros(H.shape + (3,)); lay = lambda m, c: np.where(m[..., None] if m.ndim == 2 else m, c, col)
def tint(m, c): global col; m = np.clip(m, 0, 1)[..., None]; col = col * (1 - m) + np.asarray(c, float) * m
n1, n2 = fbm(70, 101, 4), fbm(22, 111, 3)
tint(np.ones(H.shape), C(66, 88, 52)); tint(sm(n1 + 0.4), C(50, 74, 50)); tint(sm(n2 * 1.2) * 0.6, C(92, 108, 58))              # moss and fern
tint(sm((H - 46) / 22 + n1 * 0.5), C(112, 112, 72)); tint(sm((H - 40) / 25) * sm(n2 + 0.2) * 0.5, C(122, 92, 92))                         # moor grass, heather
tint(sm((slope - 0.62) / 0.35 + n2 * 0.25), C(98, 102, 98)); tint(sm((slope - 1.2) / 0.6), C(76, 80, 80))                                       # rock where it's steep
tint(sm((2.6 - H + n2 * 0.9) / 1.2) * (slope < 0.5), C(150, 142, 118)); tint(sm((0.2 - H) / 1.5), C(96, 104, 92))                              # grey sand
tint(sm((92 - MD) / 25), C(58, 62, 40)); tint(1 - sm((trail - 1.6) / 1.4), C(122, 100, 72))
for n, p in PLACES.items():
    if p["kind"] in ("town", "forest", "cove", "hill"): tint(sm(1 - (np.hypot(X - p["at"][0], Y - p["at"][1]) - p["r"] * 0.5) / (p["r"] * 0.5)) * 0.55 * (H > 1.5), C(108, 104, 70))
np.savez_compressed(os.path.join(OUT, "land.npz"), H=H.astype("f4"), slope=slope.astype("f4"), lake=lake, river=river, trail=np.minimum(trail, 99).astype("f4"), col=np.clip(col, 0, 255).astype("u1"), river_line=RIVER, river_bed=bed, land=land.astype("f4"))
json.dump(dict(places=PLACES, lake=LAKE, roads=[dict(a=r["a"], b=r["b"], line=[[round(float(x), 1), round(float(y), 1), round(float(z), 2)] for (x, y), z in zip(r["line"], r["z"])]) for r in ROADS]), open(os.path.join(OUT, "places.json"), "w"), indent=1)

# ---- The map ----
img = np.clip(col, 0, 255); light = np.clip(0.80 + (gx * 0.55 - gy * 0.55) * 0.9, 0.35, 1.45); img = img * light[..., None]
sea = H < 0; dep = sm(-H / 14)[..., None]; img = np.where(sea[..., None], np.array([92, 138, 132]) * (1 - dep) + np.array([34, 62, 74]) * dep, img); img = np.where((lake | (river & (H < wet) & (H > -0.2)))[..., None], np.array([52, 92, 98]), img)
im = Image.fromarray(np.clip(img[::-1], 0, 255).astype("u1")).resize((1640, 1640), Image.LANCZOS); g = ImageDraw.Draw(im); S = 1640 / 1025; f = lambda s: ImageFont.truetype("C:/Windows/Fonts/BOOKOSB.TTF", s)
for n, p in PLACES.items():
    x, y = (p["at"][0] + HALF) * S, (HALF - p["at"][1]) * S; g.ellipse([x - 8, y - 8, x + 8, y + 8], fill=(245, 196, 92), outline=(20, 24, 24), width=3); g.text((x, y - 34), n, font=f(34 if p["kind"] == "town" else 27), fill=(250, 244, 228), anchor="mm", stroke_width=4, stroke_fill=(22, 32, 32))
x0 = 60; g.line([(x0, 1590), (x0 + 200 * S, 1590)], fill=(250, 244, 228), width=5); g.text((x0 + 100 * S, 1566), "200 m", font=f(24), fill=(250, 244, 228), anchor="mm", stroke_width=3, stroke_fill=(22, 32, 32))
im.save(os.path.join(OUT, "map.png"))
print("land", round(float((H > 0).sum()) / 1e4, 1), "ha | top", round(float(H.max()), 1), "m |", {f"{r['a']}-{r['b']}": f"{int(np.linalg.norm(np.diff(r['line'], axis=0), axis=1).sum())} m, steepest {np.max(np.abs(np.diff(r['z'])) / np.linalg.norm(np.diff(r['line'], axis=0), axis=1)):.2f}" for r in ROADS})
