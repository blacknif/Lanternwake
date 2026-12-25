# Lanternwake - Mistwood/sheets.py
# Third part of surfaces.py (which runs this file): picture sheets. A door, a book or a rug is not a repeating surface, so
# each one is painted as its own picture and many share a sheet. The model picks a picture (see CELLS in look.py).
#   Doors 4 x 2    Books 32 x 8 (backs, and page edges in the bottom row)    Rugs 2 x 3    Art 3 x 4    Props 4 x 4    Panes 4 x 2 (lit windows)
class Sheet:
    """Shapes laid on top of each other like cut paper. Each has a colour and a height; positions run 0 to 1 inside a cell."""
    def __init__(s, seed, cols, rows, base="8a7f78"): size(2048, seed); s.c = np.ones((N, N, 3), F) * rgb(base); s.h = np.full((N, N), .30, F); s.r = np.full((N, N), .75, F); s.n = (cols, rows); s.g = {}; s.own = np.ones((N, N), F); s.at(0)
    def at(s, k): c, r = s.n; s.x0, s.y0, s.w, s.hh = (k % c) / c, (k // c) / r, 1 / c, 1 / r; s.asp = s.w / s.hh; return s
    def grain(s, way):
        if way not in s.g: g, f = heart(np.zeros((N, N), int), (XX * 8 % 1) - .5, 14, .3, .06); s.g["v"] = g; s.g["h"] = g.T; s.g["cloth"] = (.5 + .25 * np.sin(XX * N * 1.05) * np.sin(YY * N * 1.05)).astype(F); s.g["paint"] = (cloud(40, 1.3) * .6 + cloud(120, 1.2) * .4)
        return s.g[way]
    def poly(s, p, col, up=None, soft=.8, grain=None, amt=.16, rough=None, lift=None, a=1.0):
        p = np.asarray(p, float) * (s.w, s.hh) + (s.x0, s.y0); q = p * N; pad = int(soft * 4) + 3; x0, y0 = np.maximum(np.floor(q.min(0)).astype(int) - pad, 0); x1, y1 = np.minimum(np.ceil(q.max(0)).astype(int) + pad, N); cx, cy = round(s.x0 * N), round(s.y0 * N); x0, y0, x1, y1 = max(x0, cx), max(y0, cy), min(x1, cx + round(s.w * N)), min(y1, cy + round(s.hh * N))
        if x1 <= x0 or y1 <= y0: return s
        im = Image.new("L", ((x1 - x0) * 2, (y1 - y0) * 2)); ImageDraw.Draw(im).polygon([tuple(v) for v in (q - (x0, y0)) * 2], fill=255); m = np.asarray(im, F) / 255; m = (m[::2, ::2] + m[1::2, ::2] + m[::2, 1::2] + m[1::2, 1::2]) / 4; m = gaussian_filter(m, soft, mode="nearest") if soft > .3 else m; w = np.s_[y0:y1, x0:x1]; c_ = rgb(col) * np.ones((y1 - y0, x1 - x0, 1), F)
        if grain: dx, dy = rng.integers(0, N, 2); g = s.grain(grain); c_ = c_ * (1 - amt * .6 + amt * g[np.ix_((np.arange(y0, y1) + dy) % N, (np.arange(x0, x1) + dx) % N)])[..., None]
        s.c[w] = mixc(s.c[w], c_, m * a)
        if up is not None: s.h[w] = s.h[w] * (1 - m) + up * m
        if lift is not None: s.h[w] += lift * m
        if rough is not None: s.r[w] = s.r[w] * (1 - m) + rough * m
        return s
    def rect(s, x0, y0, x1, y1, col, up=None, **k): return s.poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], col, up, **k)
    def disc(s, x, y, r, col, up=None, ry=None, n=28, **k): t = np.arange(n) * 6.2832 / n; return s.poly(np.stack([x + np.cos(t) * r, y + np.sin(t) * (ry or r * s.asp)], -1), col, up, **k)
    def line(s, pts, w, col, up=None, **k):
        p = np.asarray(pts, float) * (s.asp, 1); d = np.gradient(p, axis=0); d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-6); o = np.stack([-d[:, 1], d[:, 0]], -1) * w / 2; return s.poly(np.concatenate([p + o, (p - o)[::-1]]) / (s.asp, 1), col, up, **k)
    def leaf(s, x, y, l, turn, col, up=None, fat=.30, **k): t = np.linspace(0, 1, 8); b = np.sin(t * np.pi) ** .8 * l * fat; u, v = np.array([np.cos(turn) / s.asp, np.sin(turn)]), np.array([-np.sin(turn) / s.asp, np.cos(turn)]); return s.poly(np.concatenate([[np.array([x, y]) + u * a * l + v * q for a, q in zip(t, b)], [np.array([x, y]) + u * a * l - v * q for a, q in zip(t[::-1], b[::-1])]]), col, up, **k)
    def bloom(s, x, y, r, col, mid="f4dfae", n=6, up=None, **k): [s.leaf(x, y, r, i * 6.2832 / n + .3, col, up, .36, **k) for i in range(n)]; return s.disc(x, y, r * .28 / s.asp, mid, up)
    def star(s, x, y, r, col, n=8, inner=.42, up=None, **k): t = np.arange(n * 2) * np.pi / n - np.pi / 2; q = np.where(np.arange(n * 2) % 2, r * inner, r); return s.poly(np.stack([x + np.cos(t) * q / s.asp, y + np.sin(t) * q], -1), col, up, **k)
    def out(s, name, depth, edge=.24, crack=.8, grit=.03, soft=None): finish(name, s.c * (.955 + .09 * s.grain("paint"))[..., None], blur(s.h, soft or .9), depth, s.r, grit=grit, edge=edge, crack=crack, cool="5c5470", own=s.own)
shade = lambda c, k: "".join("%02x" % int(np.clip(v * k, 0, 1) * 255) for v in rgb(c))

def doors():
    s = Sheet(51, 4, 2)
    def planks_(col, n=5, g="v"): [s.rect(i / n, 0, (i + 1) / n, 1, shade(col, rng.uniform(.90, 1.08)), .5, grain=g, amt=.22) for i in range(n)]; [s.rect(i / n - .008, 0, i / n + .008, 1, shade(col, .45), .30, soft=.6) for i in range(1, n)]
    def slab(col): s.rect(0, 0, 1, 1, col, .5, grain="v", amt=.13)
    def panel(x0, y0, x1, y1, col, deep=.36, field=.47, tone=1.06): s.rect(x0, y0, x1, y1, shade(col, .72), deep, soft=1); s.rect(x0 + .025, y0 + .012, x1 - .025, y1 - .012, shade(col, .90), deep + .03, soft=1); s.rect(x0 + .065, y0 + .032, x1 - .065, y1 - .032, shade(col, tone), field, soft=1.6, grain="v", amt=.12)
    def glass(x0, y0, x1, y1, nx, ny, bar, warm=True):
        s.rect(x0 - .03, y0 - .015, x1 + .03, y1 + .015, bar, .56); s.rect(x0, y0, x1, y1, "3b5566", .34, rough=.12)
        for i in range(3): s.poly([(x0 + (x1 - x0) * (.1 + i * .3), y1), (x0 + (x1 - x0) * (.25 + i * .3), y1), (x0 + (x1 - x0) * (.45 + i * .3), y0), (x0 + (x1 - x0) * (.30 + i * .3), y0)], "7fa3ae", a=.42, rough=.1) if .45 + i * .3 < 1.1 else None
        [s.rect(x0 + (x1 - x0) * i / nx - .012, y0, x0 + (x1 - x0) * i / nx + .012, y1, bar, .54) for i in range(1, nx)]; [s.rect(x0, y0 + (y1 - y0) * i / ny - .006, x1, y0 + (y1 - y0) * i / ny + .006, bar, .54) for i in range(1, ny)]
    def strap(y, col="3b3d4a"): s.poly([(0, y - .020), (.60, y - .013), (.70, y), (.60, y + .013), (0, y + .020)], col, .62, rough=.5); [s.disc(x, y, .013, "6d7080", .68) for x in (.07, .24, .42, .57)]
    # 0 green, four panels and a fan of small panes   1 plank door with iron straps   2 blue Dutch door   3 red with a painted tulip
    s.at(0); G = "4b8469"; slab(G); glass(.17, .07, .83, .30, 3, 2, shade(G, 1.12)); [panel(x, y0, x + .32, y1, G) for x in (.14, .54) for y0, y1 in ((.36, .60), (.66, .93))]
    s.at(1); planks_("8a6547", 5); [strap(y) for y in (.16, .50, .84)]; s.rect(.38, .24, .62, .36, "4a3a30", .40); s.rect(.40, .25, .60, .35, "e8c27a", .34, rough=.2); [s.rect(.49, .25, .51, .35, "3b3d4a", .6), s.rect(.40, .295, .60, .305, "3b3d4a", .6)]
    s.at(2); B = "4a789b"; planks_(B, 6); s.rect(0, .475, 1, .53, shade(B, 1.10), .64); s.rect(0, .515, 1, .525, "26384a", .26); glass(.20, .09, .80, .36, 2, 2, "efe8da"); [s.line([(.08, y0), (.92, y1)], .05, shade(B, 1.10), .60, grain="v") for y0, y1 in ((.94, .60),)]; [s.rect(.04, y, .96, y + .045, shade(B, 1.10), .62) for y in (.565, .93)]
    s.at(3); R = "ad4d47"; slab(R); s.rect(.12, .06, .88, .94, shade(R, .70), .38); s.rect(.15, .075, .85, .925, "dcb98a", .44, grain="v", amt=.10); s.rect(.19, .095, .81, .905, shade(R, 1.02), .42)
    s.line([(.5, .86), (.5, .60), (.5, .34)], .022, "6d9a72", .50); [s.leaf(.5, y, .15, a, "6d9a72", .50) for y in (.78, .66, .54) for a in (-.7, -2.44)]; [s.leaf(.5, .33, .15, a, c, .54, .34) for a, c in ((-1.0, "f0b95f"), (-2.14, "f0b95f"), (-1.57, "f6dc9a"))]; [s.bloom(x, y, .055, "f3e4c6", "e0944f", up=.52) for x, y in ((.33, .50), (.67, .50), (.33, .75), (.67, .75))]; [s.disc(x, .16, .022, "f3e4c6", .5) for x in (.32, .41, .5, .59, .68)]
    # 4 mustard with a round window   5 teal with a diamond board pattern   6 weathered cream with a heart   7 dark oak, carved arch
    s.at(4); Y = "d9a24a"; planks_(Y, 4); s.disc(.5, .27, .27, shade(Y, .74), .62); s.disc(.5, .27, .22, "38505f", .34, rough=.12); s.poly([(.36, .33), (.44, .36), (.62, .19), (.54, .17)], "86a9b2", a=.45); [s.rect(.488, .16, .512, .38, shade(Y, .74), .58), s.rect(.29, .264, .71, .276, shade(Y, .74), .58)]; [s.rect(.04, y, .96, y + .05, shade(Y, 1.08), .62, grain="h") for y in (.50, .90)]; s.line([(.10, .885), (.90, .565)], .055, shade(Y, 1.05), .60)
    s.at(5); T = "3f7f86"; slab(T); s.rect(.11, .055, .89, .945, shade(T, .66), .36)
    for i in range(-2, 9):
        for m in (0, 1): y = i * .125; q = [(.14, y + .125), (.5, y), (.5, y + .115), (.14, y + .24)]; q = q if not m else [(1 - a, b) for a, b in q]; q = [(a, min(max(b, .07), .93)) for a, b in q]; s.poly(q, shade(T, rng.uniform(.96, 1.16)), .48, soft=1.0) if max(b for _, b in q) - min(b for _, b in q) > .01 else None
    s.star(.5, .33, .085, "f1dfb4", 8, .45, .60)
    s.at(6); C = "e6dcc4"; planks_(C, 5); [s.rect(.05, y, .95, y + .055, shade(C, .94), .60, grain="h") for y in (.10, .84)]; t = np.linspace(0, 6.2832, 40); s.poly(np.stack([.5 + .013 * 16 * np.sin(t) ** 3 * .72, .36 - .0058 * (13 * np.cos(t) - 5 * np.cos(2 * t) - 2 * np.cos(3 * t) - np.cos(4 * t))], -1), "7a3f42", .40)
    [s.poly(oval(rng.uniform(.05, .95), rng.uniform(.55, .97), rng.uniform(.01, .035), rng.uniform(.01, .03), 0, 9, .4), "9c8a76", .46, soft=.5) for _ in range(26)]; [s.leaf(.5 + g * .13, .52 - abs(i) * .012, .07, a, "7f9d78") for g in (1, -1) for i in range(2) for a in (.5, 2.6)]
    s.at(7); D = "6b4735"; slab(D); arch = lambda x0, x1, top, bot, k=14: [(x0, bot), (x0, top + (x1 - x0) * .5 * s.asp)] + [((x0 + x1) / 2 - math_cos(a) * (x1 - x0) / 2, top + (x1 - x0) * .5 * s.asp - math_sin(a) * (x1 - x0) / 2 * s.asp) for a in np.linspace(0, np.pi, k)] + [(x1, bot)]; s.poly(arch(.12, .88, .06, .94), shade(D, .62), .36); s.poly(arch(.17, .83, .085, .925), shade(D, 1.18), .46, grain="v", amt=.25); s.poly(arch(.25, .75, .13, .50), shade(D, .60), .34); [s.poly(arch(.27 + i * .235, .49 + i * .235, .19, .49), "d79a4a" if i else "c9813f", .30, rough=.2) for i in (0, 1)]; [s.disc(x, y, .018, "d8b26a", .56) for x in (.2, .8) for y in (.58, .75, .90)]; panel(.25, .56, .75, .90, D); s.star(.5, .73, .06, shade(D, 1.5), 6, .5, .56)
    [s.at(k).rect(0, 0, 1, .012, "4c4038", .4) for k in range(8)]; s.out("Doors", .034)
math_cos, math_sin = np.cos, np.sin

def books():
    s = Sheet(52, 32, 8, "3b3030"); P = ("a5423f", "3f6c96", "4f7f58", "c99643", "7a4a6b", "2f5a5f", "8a5a3c", "d9c6a0", "5a6076", "b86a3a", "354463", "70804a", "c77f86", "4b3a34", "8f2f3a", "6f9aa3"); foil = ("e7c56f", "f0e3bd", "d9a24a", "e9e4da")
    for k in range(224):
        s.at(k); c = P[int(rng.integers(len(P)))]; c = shade(c, rng.uniform(.85, 1.12)); f = foil[int(rng.integers(4))]; s.rect(0, 0, 1, 1, shade(c, .62), .30, soft=0); s.rect(.05, 0, .95, 1, shade(c, .86), .42, soft=1.5); s.rect(.20, 0, .80, 1, c, .52, soft=4, grain="cloth", amt=.14); s.rect(.26, 0, .40, 1, shade(c, 1.22), soft=5, a=.5); kind = int(rng.integers(6))
        if kind in (0, 1, 4): [s.rect(.02, y, .98, y + .022, shade(c, .72) if kind == 1 else f, .60, soft=.6) for y in ((.12, .30, .70, .86) if kind != 4 else (.08, .115, .86, .895))]
        if kind in (1, 2, 5): L = shade(c, .45) if kind != 5 else "efe2c4"; s.rect(.08, .20, .92, .46, L, .56, soft=.6); [s.rect(.26, y, .74, y + .016, f if kind != 5 else "6b4a3a", soft=.5) for y in (.26, .31, .38)]
        if kind == 3: s.star(.5, .24, .045, f, int(rng.integers(4, 9)), .45, .56, soft=.5); [s.rect(.30, y, .70, y + rng.uniform(.02, .06), f, soft=.5) for y in (.38, .48, .58)]; s.disc(.5, .82, .2, f, .56, soft=.5)
        if kind in (0, 4): [s.rect(.36, .40 + i * .05, .64, .425 + i * .05, f, soft=.5) for i in range(4)]
        if kind == 2: [s.line([(.5 + .2 * np.sin(t * 9 + i * 3.14), .52 + t * .34) for t in np.linspace(0, 1, 16)], .010, f, soft=.4) for i in (0, 1)]
        s.rect(0, 0, 1, .014, shade(c, 1.35), .44, soft=.8); s.rect(0, .984, 1, 1, shade(c, .5), .36, soft=.8)
    for k in range(224, 256): s.at(k); s.rect(0, 0, 1, 1, "e9dcbf", .4, soft=0); [s.rect(x, 0, x + .03, 1, "c9b793" if i % 3 else "b5a07c", .36, soft=.4) for i, x in enumerate(np.arange(.03, 1, .085))]
    s.out("Books", .020, edge=.18)

def rugs():
    s = Sheet(53, 2, 3)
    def base(a, b, border): s.rect(0, 0, 1, 1, "e8dcc2", .30, soft=0); [s.rect(x, y, x + .010, y + .05, "d8c8a6", .22, soft=.5) for x in np.arange(0, 1, .0165) for y in (0, .95)]; s.rect(.0, .035, 1, .965, border, .5, grain="cloth"); s.rect(.035, .085, .965, .915, b, .5, grain="cloth"); s.rect(.055, .115, .945, .885, a, .5, grain="cloth")
    s.at(0); base("b14a48", "efe0bf", "33506e"); [s.star(x, .5, .20, "efe0bf", 8, .5) and s.star(x, .5, .13, "33506e", 8, .5) and s.star(x, .5, .06, "e0a64c", 8, .5) for x in (.2, .5, .8)]; [s.star(x, y, .055, "efe0bf", 4, .4) for x in (.1, .35, .65, .9) for y in (.24, .76)]      # Nordic stars
    s.at(1); base("5f8a78", "f0e3c4", "2f5450"); C = ("e6cf9c", "c9715a", "f0e3c4", "3f6b63", "dba14d")
    for i, y in enumerate(np.linspace(.13, .84, 11)): s.rect(.055, y, .945, y + .042, C[i % 5], grain="cloth"); i % 2 and [s.poly([(x, y + .042), (x + .02, y), (x + .04, y + .042)], C[(i + 2) % 5], soft=.5) for x in np.arange(.06, .92, .045)]      # striped weave
    s.at(2); base("33557c", "e7cf96", "8f3f45"); s.disc(.5, .5, .24, "e7cf96"); s.disc(.5, .5, .22, "a94e4c"); s.bloom(.5, .5, .26, "f1e2c0", "e0a64c", 12); s.bloom(.5, .5, .13, "33557c", "f1e2c0", 8); [s.disc(x, y, .10, "e7cf96") and s.bloom(x, y, .10, "a94e4c", "33557c", 8) for x in (.13, .87) for y in (.24, .76)]; [s.leaf(.5 + g * .27, .5, .17, a, "9fb58a") for g in (1, -1) for a in (-.6, .6, 2.54, 3.74)]      # medallion
    s.at(3); base("e9d8b2", "c0705a", "e9d8b2"); [s.rect(.055 + i * .089, .115 + j * .11, .055 + (i + 1) * .089, .115 + (j + 1) * .11, ("d99aa0", "f3e8cf", "8fa98c")[(i + j) % 2 * (1 + i % 2)], grain="cloth") for i in range(10) for j in range(7)]; [s.bloom(.055 + (i + .5) * .089, .115 + (j + .5) * .11, .032, "b9565a", "f0cf80", 5) for i in range(10) for j in range(7) if (i + j) % 2 == 0]      # soft checks
    s.at(4); base("3e4f45", "d8b36a", "24332f"); rng2 = np.random.default_rng(8)
    for _ in range(34): x, y = rng2.uniform(.09, .91), rng2.uniform(.17, .83); a = rng2.uniform(0, 6.28); [s.leaf(x, y, .10, a + q, ("7f9d6c", "a9bd84", "5f8468")[int(rng2.integers(3))]) for q in (0, .8, -.8)]; s.bloom(x, y, .05, ("e6a08e", "f0d9a0", "d8797a", "f4ecd6")[int(rng2.integers(4))], "f5d98c", 6)      # meadow at night
    s.at(5); base("d59a45", "f0e2bd", "7a3f3a"); [s.poly([(x, .5 - h), (x + h * .62, .5), (x, .5 + h), (x - h * .62, .5)], c, grain="cloth") for x in (.2, .5, .8) for h, c in ((.36, "7a3f3a"), (.29, "f0e2bd"), (.22, "47718a"), (.13, "f0e2bd"), (.07, "7a3f3a"))]; [s.poly([(x, y), (x + .05, y + g * .10), (x - .05, y + g * .10)], "47718a") for x in (.35, .65) for y, g in ((.5, 1), (.5, -1))]      # big diamonds
    s.out("Rugs", .016, edge=.10, crack=.45, grit=.10)

def art():
    s = Sheet(54, 3, 4); sky = lambda *C: [s.rect(0, i / len(C) * .75, 1, 1, c, .4, soft=14, grain="paint", amt=.12) for i, c in enumerate(C)]; r = np.random.default_rng(5)
    def sea(y, *C): [s.poly([(0, y + i * .07)] + [(x, y + i * .07 + .010 * np.sin(x * 21 + i * 2)) for x in np.linspace(0, 1, 18)] + [(1, 1), (0, 1)], c, soft=1.6, grain="paint") for i, c in enumerate(C)]
    def hills(y, hgt, col, k): s.poly([(0, 1)] + [(x, y - hgt * abs(np.sin(x * k + k) * .6 + np.sin(x * k * 2.3) * .4)) for x in np.linspace(0, 1, 26)] + [(1, 1)], col, soft=1.2, grain="paint")
    def pine(x, y, h, c): [s.poly([(x, y - h * (1 - i * .24)), (x + h * (.12 + i * .07), y - h * (.52 - i * .2)), (x - h * (.12 + i * .07), y - h * (.52 - i * .2))], shade(c, 1.12 - i * .08), soft=.9) for i in range(3)]
    def ship(x, y, k, sail="f3e6cd"): s.poly([(x - .16 * k, y), (x + .17 * k, y), (x + .11 * k, y + .09 * k), (x - .11 * k, y + .09 * k)], "7a4433"); s.rect(x - .006, y - .34 * k, x + .006, y, "5a3a2e"); s.poly([(x + .012, y - .33 * k), (x + .15 * k, y - .03 * k), (x + .012, y - .03 * k)], sail); s.poly([(x - .012, y - .28 * k), (x - .13 * k, y - .03 * k), (x - .012, y - .03 * k)], shade(sail, .9))
    s.at(0); sky("e98f6c", "f3b27a", "f8d79a"); s.disc(.62, .50, .09, "fff1c4", soft=2); sea(.54, "c98a72", "7f8494", "56708a", "3f5a78"); [s.rect(.56 + r.uniform(-.05, .05), y, .68 + r.uniform(-.05, .05), y + .012, "fbe3ae") for y in np.arange(.57, .88, .05)]; ship(.28, .56, .8)
    s.at(1); sky("9fc6d8", "bcd9df", "dfe9dc"); [s.disc(x, y, q, "f7f3e8", ry=q * .6, soft=4) for x, y, q in ((.2, .2, .11), (.3, .23, .09), (.75, .14, .10))]; sea(.60, "7eb0b8", "5b94a6", "447c92"); s.poly([(.5, 1), (.56, .66), (.78, .56), (1, .60), (1, 1)], "7d8a62", grain="paint"); [s.rect(.745 - (i * .006), .18 + i * .1, .835 + i * .006, .28 + i * .1, "c94f48" if i % 2 else "f6eddc") for i in range(4)]; s.rect(.735, .12, .845, .185, "f4c766"); s.poly([(.725, .12), (.79, .05), (.855, .12)], "8d3f3c")
    s.at(2); sky("7da3bd", "a9c4c8", "d9ddc9"); hills(.60, .42, "8399a6", 5.1); hills(.64, .26, "64828a", 7.4); sea(.62, "8fb3b4", "6b9aa2", "4f7f8d"); [s.poly([(0, .55), (.12, .50), (.26, .64), (0, .70)], "4f6d52"), ship(.62, .68, .7, "d9705c")]
    s.at(3); sky("f0d8b0", "f3e3c5"); [(s.rect(x, y, x + .15, .74, c, grain="paint"), s.poly([(x - .01, y), (x + .075, y - .13), (x + .16, y)], "a5503d"), [s.rect(x + .03 + i * .055, y + .06 + j * .12, x + .065 + i * .055, y + .13 + j * .12, "fbf2dc") for i in range(2) for j in range(int((.70 - y) / .12))]) for x, y, c in ((.04, .34, "d98d52"), (.20, .26, "a3bfcb"), (.36, .36, "dfb968"), (.52, .24, "b45a4a"), (.68, .33, "a3b799"), (.84, .29, "ece0c4"))]; s.rect(0, .74, 1, .78, "8d8278"); sea(.79, "6f9aa0", "56838f", "476f7e")
    s.at(4); sky("4f6258", "5d7264"); s.rect(0, .74, 1, 1, "8a5f42", grain="h"); [s.leaf(.5, .50, l, a, c) for l, a, c in [(.30 + .1 * r.uniform(), r.uniform(-2.9, -.2), ("7f9f6c", "62855f", "9bb57c")[i % 3]) for i in range(16)]]; [s.bloom(x, y, q, c, "f8dd90", 7) for x, y, q, c in ((.36, .30, .13, "e58b84"), (.56, .22, .14, "f3e3c8"), (.68, .38, .12, "f0b45e"), (.46, .44, .11, "c56a7d"), (.28, .44, .09, "f3e3c8"))]; s.poly([(.40, .52), (.60, .52), (.66, .70), (.60, .86), (.40, .86), (.34, .70)], "4d7ba0"); s.rect(.39, .60, .61, .63, "e9e2cd")
    s.at(5); s.rect(0, 0, 1, 1, "e6d4a8", .4, grain="paint"); s.poly(oval(.35, .45, .24, .25, .4, 18, .22), "b9b27c"); s.poly(oval(.72, .62, .15, .18, .1, 14, .25), "c2a46f"); s.poly(oval(.70, .22, .09, .08, 0, 11, .3), "b9b27c"); [s.line([(.02 + i * .12, .02), (.02 + i * .12, .98)], .003, "b39a6a") for i in range(9)]; [s.line([(.02, .1 + i * .16), (.98, .1 + i * .16)], .003, "b39a6a") for i in range(6)]; s.star(.14, .82, .12, "8e4a3f", 8, .3); [s.rect(.40 + i * .035, .60 + i * .012, .42 + i * .035, .612 + i * .012, "a8413c") for i in range(8)]; s.line([(.55, .33), (.59, .39)], .014, "a8413c"); s.line([(.59, .33), (.55, .39)], .014, "a8413c")      # treasure chart
    s.at(6); sky("1f2f50", "2c4468", "45628a"); s.disc(.68, .24, .085, "f8efcf", soft=1.4); [s.disc(r.uniform(0, 1), r.uniform(0, .5), .004, "f3eccf") for _ in range(40)]; sea(.60, "33527a", "28446a", "1f375a"); [s.rect(.64 + r.uniform(-.05, .02), y, .73 + r.uniform(-.02, .05), y + .010, "dcd6b8") for y in np.arange(.62, .9, .05)]; s.poly([(.08, .66), (.20, .54), (.40, .52), (.52, .60), (.60, .50), (.62, .60), (.55, .68), (.30, .74)], "17263f"); s.line([(.24, .52), (.22, .42), (.17, .37)], .010, "a9bccb"); s.line([(.24, .52), (.26, .42), (.31, .38)], .010, "a9bccb")      # whale in moonlight
    s.at(7); sky("c9dccb", "e5e8cd"); [pine(x, .72 + r.uniform(-.03, .03), r.uniform(.35, .6), "88a894") for x in np.linspace(.02, .98, 9)]; [pine(x, .86 + r.uniform(-.03, .03), r.uniform(.45, .75), "4d7a5c") for x in (.05, .2, .82, .97)]; s.poly([(.44, .70), (.54, .70), (.86, 1), (.18, 1)], "d3b98a", grain="paint"); s.poly([(0, .84), (.36, .78), (.20, 1), (0, 1)], "7d9c5c"); s.poly([(1, .84), (.62, .78), (.84, 1), (1, 1)], "7d9c5c")
    s.at(8); s.rect(0, 0, 1, 1, "6f5a50", .4, grain="paint"); s.rect(0, .70, 1, 1, "a57a55", grain="h"); s.poly(oval(.5, .72, .34, .10, 0, 20, .02), "e9e4d6"); [(s.poly(oval(.5, .62 + i * .07, .24, .055, .06, 18, .03), c), s.poly([(.27, .62 + i * .07), (.17, .57 + i * .07), (.17, .68 + i * .07)], c), s.disc(.67, .615 + i * .07, .012, "2f3440")) for i, c in enumerate(("8fb0be", "7599ab"))]; [s.disc(x, y, .07, c, soft=1) for x, y, c in ((.80, .66, "e9b64e"), (.88, .70, "e2a43f"))]
    s.at(9); s.rect(0, 0, 1, 1, "49685f", .4, grain="paint"); s.poly([(.26, 1), (.30, .60), (.42, .50), (.58, .50), (.70, .60), (.74, 1)], "e2a25c"); s.disc(.5, .38, .15, "e9ae68"); [s.poly([(.5 + g * .15, .30), (.5 + g * .13, .13), (.5 + g * .04, .22)], "e2a25c") for g in (1, -1)]; [s.disc(.5 + g * .06, .36, .020, "2f3b34") for g in (1, -1)]; s.poly([(.48, .42), (.52, .42), (.5, .45)], "b8605a"); [s.rect(.40 + i * .08, .60, .44 + i * .08, .92, "c9813f", soft=2) for i in range(3)]; s.rect(.36, .52, .64, .56, "b1423f"); s.disc(.5, .57, .022, "f0cf70")      # the harbour cat
    s.at(10); s.rect(0, 0, 1, 1, "f1e8d2", .4, grain="paint"); [s.leaf(.5, .86 - i * .10, .20 - i * .015, a, ("7c9a6c", "93ad7d")[i % 2]) for i in range(6) for a in (-.6, -2.54)]; s.line([(.5, .92), (.5, .2)], .010, "6d8a5e"); s.bloom(.5, .20, .10, "7fa0c4", "f3d98a", 8)      # pressed plant
    s.at(11); sky("d9e3e0", "eef0e2"); hills(.56, .20, "b9c9c6", 4.2); s.poly([(0, .60), (1, .54), (1, 1), (0, 1)], "f3f2ea", grain="paint"); s.rect(.34, .44, .62, .64, "b4483f"); s.poly([(.30, .45), (.48, .29), (.66, .45)], "f8f6ee"); s.rect(.44, .52, .52, .64, "6a3a30"); s.rect(.545, .50, .595, .56, "f6cf77"); [pine(x, y, h, "4f7466") for x, y, h in ((.12, .72, .40), (.22, .66, .28), (.80, .70, .44), (.92, .64, .30))]      # red cabin in snow
    s.out("Art", .008, edge=.05, crack=.2, grit=.12)

def props():
    s = Sheet(55, 4, 4)
    q = ("c96a5e", "6f9ab0", "e6bf72", "8fae8a", "f1e6cf", "b98199")
    s.at(0); [s.rect(i / 6, j / 6, (i + 1) / 6, (j + 1) / 6, q[(i * 2 + j * 3 + i * j) % 6], .5, grain="cloth", soft=1.4) for i in range(6) for j in range(6)]; [s.star((i + .5) / 6, (j + .5) / 6, .05, "f7efdd", 4, .4) for i in range(6) for j in range(6) if (i + j) % 2]; [s.rect(i / 6 - .006, 0, i / 6 + .006, 1, "8a6a60", .38, soft=1.5) for i in range(1, 6)]; [s.rect(0, i / 6 - .006, 1, i / 6 + .006, "8a6a60", .38, soft=1.5) for i in range(1, 6)]
    s.at(1); s.rect(0, 0, 1, 1, "3f6485", .5, grain="cloth"); [s.star((i + .5) / 3, (j + .5) / 3, .15, "f3e8d0", 8, .46, .54) and s.star((i + .5) / 3, (j + .5) / 3, .075, "d9705c", 8, .5, .56) for i in range(3) for j in range(3)]; [s.disc(i / 3, j / 3, .025, "e8c06c", .54) for i in range(4) for j in range(4)]
    s.at(2); [s.rect(0, i / 9, 1, (i + 1) / 9, ("f0e4cc", "8a9f7a", "f0e4cc", "d98f62", "f0e4cc", "c25e57")[i % 6], .5 - .04 * (i % 2), grain="cloth", soft=1.4) for i in range(9)]; [s.star((k + .5) / 8, (i + .5) / 9, .030, "8a5a4a", 4, .4) for i in range(0, 9, 2) for k in range(8)]
    s.at(3); s.rect(0, 0, 1, 1, "f6efe2", .5, grain="cloth"); [s.rect(i / 8, 0, (i + .5) / 8, 1, "cf6259", a=.5, soft=.8) for i in range(8)]; [s.rect(0, i / 8, 1, (i + .5) / 8, "cf6259", a=.5, soft=.8) for i in range(8)]
    def cab(c, art_=None): s.rect(0, 0, 1, 1, c, .5, grain="v", amt=.12); s.rect(.09, .09, .91, .91, shade(c, .68), .36, soft=1.2); s.rect(.12, .12, .88, .88, shade(c, .92), .40, soft=1.2); s.rect(.18, .18, .82, .82, shade(c, 1.08), .50, soft=2.2, grain="v", amt=.12)
    s.at(4); cab("4f8a86"); [s.leaf(.5, .74, .22, a, "e7d9ae", .53) for a in (-.35, -.85, -2.29, -2.79)]; s.line([(.5, .76), (.5, .42)], .022, "e7d9ae", .53); [s.leaf(.5, .45, .19, a, c, .55, .36) for a, c in ((-1.05, "d9705c"), (-2.09, "d9705c"), (-1.57, "f0b95f"))]      # painted cupboard
    s.at(5); cab("b5594f"); s.bloom(.5, .5, .17, "f3e4c6", "e8b45a", 8, .54); [s.leaf(.5 + g * .02, .5 + h * .02, .27, np.arctan2(h, g), "8fae8a", .53, .16) for g in (1, -1) for h in (1, -1)]
    s.at(6); cab("d8c49a"); [s.rect(x, .30, x + .05, .70, shade("d8c49a", .8), .42, soft=1) for x in (.30, .40, .50, .60)]
    s.at(7); s.rect(0, 0, 1, 1, "a9774f", .5, grain="h", amt=.2); s.rect(.05, .12, .95, .88, shade("a9774f", .66), .38, soft=1.2); s.rect(.075, .16, .925, .84, "c08d60", .50, soft=1.6, grain="h", amt=.24); s.disc(.5, .5, .055, "d8a860", .66, rough=.35); s.disc(.5, .5, .030, "f0cb86", .72, rough=.3)      # drawer
    def crate(draw): [s.rect(0, i / 4, 1, (i + 1) / 4, shade("c39a68", rng.uniform(.9, 1.1)), .5, grain="h", amt=.25) for i in range(4)]; [s.rect(0, i / 4 - .010, 1, i / 4 + .010, "4c382b", .28, soft=.9) for i in range(1, 4)]; [s.rect(x, 0, x + .12, 1, shade("b3895a", 1.02), .62, grain="v", amt=.22) for x in (0, .88)]; [s.disc(x, (i + .5) / 4, .012, "4a4650", .66) for x in (.06, .94) for i in range(4)]; draw()
    K = "5a4236"; s.at(8); crate(lambda: (s.line([(.5, .22), (.5, .76)], .035, K, a=.85), s.line([(.37, .36), (.63, .36)], .032, K, a=.85), s.line([(.5 + .20 * np.sin(t), .56 + .20 * np.cos(t)) for t in np.linspace(-1.4, 1.4, 16)], .035, K, a=.85), s.disc(.5, .20, .045, K, a=.85)))
    s.at(9); crate(lambda: (s.poly(oval(.47, .5, .22, .12, 0, 20, 0), K, a=.85), s.poly([(.66, .5), (.80, .37), (.80, .63)], K, a=.85), s.disc(.35, .47, .018, "c39a68")))
    s.at(10); H = "efece6"; s.rect(0, 0, 1, 1, H, .5, grain="v"); [s.rect(.12, y, .88, y + .040, shade(H, 1.10), .56, soft=1) and s.rect(.12, y + .040, .88, y + .052, shade(H, .55), .38, soft=.8) for y in np.arange(.08, .92, .055)]; [s.rect(a, 0, b, 1, shade(H, .96), .62) for a, b in ((0, .11), (.89, 1))]; [s.rect(0, a, 1, b, shade(H, .96), .62) for a, b in ((0, .07), (.47, .53), (.93, 1))]; s.own[2 * N // 4:3 * N // 4, 2 * N // 4:3 * N // 4] = 0      # shutter, tinted by its house
    s.at(11); s.rect(0, 0, 1, 1, "f4ead6", .5, grain="cloth"); [s.bloom((i + .5 + .5 * (j % 2)) / 5, (j + .5) / 5, .075, ("8fa9c4", "d98f8f", "e6bf72")[(i + j) % 3], "f8e9bb", 6) and s.leaf((i + .5 + .5 * (j % 2)) / 5, (j + .5) / 5 + .06, .06, .6, "9ab08a") for i in range(-1, 5) for j in range(5)]
    def sign(c, draw): s.rect(0, 0, 1, 1, shade(c, .55), .4, soft=0); s.rect(.05, .05, .95, .95, "e3bd72", .56); s.rect(.09, .09, .91, .91, c, .50, grain="h", amt=.14); draw()
    W_ = "f5e8c8"; s.at(12); sign("7a3f3a", lambda: [s.line([(.5 + g * (.20 * np.sin(t * 2.2) + .02), .74 - .50 * t + .16 * t * t) for t in np.linspace(0, 1, 20)], .065, "e2a85a", .60) for g in (1, -1)] + [s.disc(.5 + g * .13, .30, .10, "e2a85a", .6) for g in (1, -1)] + [s.disc(.5 + g * .13, .30, .05, "7a3f3a", .5) for g in (1, -1)])      # bakery
    s.at(13); sign("33557c", lambda: [s.poly([(.5, .34), (.5 + g * .30, .28), (.5 + g * .30, .68), (.5, .75)], W_, .6) for g in (1, -1)] + [s.line([(.5 + g * .06, .43 + i * .075), (.5 + g * .25, .39 + i * .075)], .014, "8a7a66") for g in (1, -1) for i in range(4)])      # books
    s.at(14); sign("3f6b4f", lambda: [s.rect(.33, .34, .60, .74, "e2a85a", .6), s.rect(.60, .42, .70, .47, "e2a85a", .6), s.rect(.66, .42, .71, .66, "e2a85a", .6), s.rect(.60, .61, .70, .66, "e2a85a", .6)] + [s.disc(x, .33, .065, W_, .64) for x in (.36, .44, .52, .58)])      # tavern
    s.at(15); sign("2f3f52", lambda: [s.star(.5, .5, .34, "f3cf7a", 12, .72, .56), s.rect(.37, .34, .63, .70, "8a5a34", .62), s.rect(.41, .38, .59, .66, "fff0bd", .60), s.poly([(.34, .34), (.5, .20), (.66, .34)], "8a5a34", .62), s.rect(.35, .70, .65, .745, "8a5a34", .62)])      # lantern maker
    s.out("Props", .018, edge=.18, crack=.6)

def panes():
    """What you see through an upstairs window after dark: a warm room, brightest at its lamp, with somebody's things in it."""
    s = Sheet(56, 4, 2); dark = "8a4a22"
    for k in range(8):
        s.at(k); lx, ly = ((.5, .24), (.30, .52), (.62, .30), (.5, .20), (.72, .50), (.42, .28), (.5, .30), (.28, .30))[k]; s.rect(0, 0, 1, 1, "c9702f", .4, soft=0); [s.disc(lx, ly, .95 - i * .085, c, soft=16) for i, c in enumerate(("d07c36", "dc8d40", "e59d4c", "edae5b", "f3bd6c", "f8cc80", "fbd994", "fee6ae", "fff2cf"))]
        if k in (0, 3, 5): s.rect(lx - .006, 0, lx + .006, ly - .04, dark); s.poly([(lx - .16, ly + .03), (lx - .07, ly - .05), (lx + .07, ly - .05), (lx + .16, ly + .03)], "b5562c"); s.disc(lx, ly + .045, .055, "fffbe8")
        if k in (1, 4): s.poly([(lx - .15, ly + .04), (lx - .09, ly - .09), (lx + .09, ly - .09), (lx + .15, ly + .04)], "fff6d6"); s.rect(lx - .012, ly + .04, lx + .012, ly + .24, dark); s.rect(lx - .30, ly + .24, lx + .30, ly + .27, dark)
        if k in (2, 6): [s.rect(.08, y, .92, y + .016, dark, a=.8) for y in (.56, .74, .92)]; [s.rect(x, y - q, x + .045, y, ("a4532a", "b8682f", "8a3f22")[int(rng.integers(3))], a=.8) for y in (.56, .74, .92) for x in np.arange(.10, .88, .055) for q in (rng.uniform(.07, .14),)]
        if k == 7: s.poly([(.52, .96), (.54, .78), (.64, .72), (.76, .74), (.82, .84), (.82, .96)], "5f3018"); s.disc(.58, .72, .085, "5f3018"); [s.poly([(.58 + g * .08, .70), (.58 + g * .07, .64), (.58 + g * .01, .69)], "5f3018") for g in (1, -1)]; s.line([(.82, .94), (.92, .90), (.93, .80)], .018, "5f3018")      # a cat on the sill
        if k in (0, 4, 6): [s.leaf(x, .92, .16 + .08 * rng.uniform(), a, "7a4a20") for x in (.5 if k == 0 else .22,) for a in np.linspace(-2.7, -.4, 8)]; s.poly([((.5 if k == 0 else .22) + a, b) for a, b in ((-.08, .90), (.08, .90), (.06, 1), (-.06, 1))], "7d3a1e")
        if k in (0, 1, 2, 3, 5, 7): [s.poly([(.5 + g * .5, 0), (.5 + g * .16, 0), (.5 + g * .24, .30), (.5 + g * .36, .62), (.5 + g * .38, 1), (.5 + g * .5, 1)], c, soft=2.2, a=.88) for g in (1, -1) for c in (("e8935a", "f0c07a", "d9805a")[k % 3],)]; [s.line([(.5 + g * (.27 + i * .055), 0), (.5 + g * (.36 + i * .035), .55), (.5 + g * (.41 + i * .025), 1)], .010, "b5602f", soft=1.6, a=.55) for g in (1, -1) for i in range(4)]
        if k in (3, 5): s.rect(0, 0, 1, .10, "d9805a", soft=2, a=.9)
    s.out("Panes", .004, edge=.0, crack=.1)
def shades():
    """Lamp shades seen with the bulb on: rice paper on bamboo rings, pleated linen, woven cane, opal glass. Each goes round twice."""
    s = Sheet(57, 2, 2, "f2c883"); G = lambda stops: [s.rect(-.1, y0, 1.1, 1.1, c, soft=34) for y0, c in stops]
    s.at(0); s.rect(0, 0, 1, 1, "e2a55c", .4, soft=0); G(((.06, "ebb670"), (.16, "f3c885"), (.28, "f9d99f"), (.40, "fde8bd"), (.52, "fff2d2"), (.70, "fce3b2"), (.82, "f3cb8a"), (.92, "e6ae65")))
    for _ in range(170): x, y, a = rng.uniform(0, 1), rng.uniform(0, 1), rng.uniform(-.5, .5); l = rng.uniform(.03, .12); s.line([(x, y), (x + l * .5, y + a * l * .5), (x + l, y + a * l * .8)], .0035, "fff6df" if rng.random() < .6 else "e9b878", soft=1.4, a=.45)
    for i in range(12): y = (i + .5) / 12; s.rect(-.1, y - .016, 1.1, y + .024, "d99a52", soft=5, a=.35); s.rect(-.1, y - .0045, 1.1, y + .0045, "a8692f", soft=1.2, a=.85)
    s.at(1); s.rect(0, 0, 1, 1, "e8b36c", .4, soft=0); G(((.10, "f0c482"), (.24, "f8d9a2"), (.38, "fde9c2"), (.60, "fbe0b0"), (.76, "f4cb8c"), (.90, "e8b26b")))
    for i in range(26): x = i / 26; s.rect(x + .003, 0, x + .015, 1, "c98a48", soft=2.4, a=.55); s.rect(x + .017, 0, x + .028, 1, "fff3d6", soft=2.4, a=.55)
    [s.rect(-.1, y, 1.1, y + .035, "c8573f", soft=1.2) for y in (.0, .965)]; [s.rect(-.1, y, 1.1, y + .006, "f3d9a6", soft=1) for y in (.042, .952)]
    s.at(2); s.rect(0, 0, 1, 1, "ffe2a0", .3, soft=0); G(((.30, "fff0c4"), (.70, "ffe09a"), (.88, "f0bb6c"))); K, V = 15, 20
    for i in range(V): s.rect((i + .5) / V - .010, 0, (i + .5) / V + .010, 1, "8f5a2a", soft=1.4)
    for j in range(K):
        y = (j + .5) / K; x = np.linspace(-.05, 1.05, V * 6 + 1); w = np.cos(x * V * np.pi + j * np.pi) * .006; s.line(np.stack([x, y + w + .006], -1), .042, "7c4a22", soft=2.2, a=.55); s.line(np.stack([x, y + w], -1), .036, ("c58a48", "b97c3c", "cf9854")[j % 3], soft=1.4); s.line(np.stack([x, y + w - .008], -1), .008, "eec07c", soft=1.6, a=.7)
        for i in range(V):
            if (i + j) % 2: s.rect((i + .5) / V - .011, y - .024, (i + .5) / V + .011, y + .024, "a96d34", soft=1.8)
    s.at(3); s.rect(0, 0, 1, 1, "f0c688", .4, soft=0); G(((.08, "f5d49c"), (.20, "fae2b6"), (.34, "feeecd"), (.50, "fff7e2"), (.74, "fff0d0"), (.90, "f9dfae")))
    s.out("Shades", .004, edge=.0, crack=.05)
ALL.update(Shades=shades, Doors=doors, Books=books, Rugs=rugs, Art=art, Props=props, Panes=panes)
