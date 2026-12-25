# Lanternwake - Mistwood/timbers.py
# Third part of surfaces.py (which runs this file): woods that differ in more than their tint, and the cut-out sheet.
# One wood in many tints still looks like one wood, so each job gets its own: silver-grey jetties, tarred posts, varnished
# boat trim, chalk-painted furniture, knotty pine and dark walnut.
# In the cut-out sheet the mask's BLUE says where there is something and where there is a hole (MW_Cut throws the holes away).
def silver():      # boardwalks: sun-bleached grey, deep drying splits, small round lichens
    size(2048, 51); g, f = heart(one_board(), (XX * 2 % 1) - .5, 30, .06, .06); w = cloud(5, 1.8, sy=2.5); cr = polys(splits(30, .26, .0020), .7); hair = polys(splits(150, .08, .0007), .5)
    c_ = mixc(mixc(np.broadcast_to(rgb("8b8f94"), (N, N, 3)), rgb("b4b6b5"), step(g, .24, .50)), rgb("d6d4cd"), step(g, .56, .82)); c_ = mixc(c_, rgb("b59c82"), step(w, .60, .90) * .38); L = [(*rng.uniform(0, 1, 2), rng.uniform(.004, .016), int(rng.integers(3))) for _ in range(46)]
    for j, t in enumerate(("c9cfa6", "d9c27c", "a9b89a")): m = polys([oval(x, y, r, r * .9, 0, 11, .30) for x, y, r, k in L if k == j], 1.5); c_ = mixc(c_, rgb(t), m * .62)
    c_ = mixc(c_, rgb("45454c"), np.clip(cr * .62 + hair * .30, 0, 1)) * (1 - .08 * step(f, .60, .82))[..., None]; finish("Silver", c_, .5 + g * .14 - .06 * step(f, .6, .8) - cr * .20 - hair * .05, .022, .90, grit=.05, edge=.20, cool="7a7c90", crack=.6)
def tarred():      # posts, piles and black houses: brushed with pine tar, runs dried on it, old wood showing through
    size(2048, 52); g, f = heart(one_board(), (XX * 2 % 1) - .5, 18, .08, .05); run = cloud(26, 1.4, sy=9); thin = cloud(6, 1.7, sy=2); cr = polys(splits(40, .30, .0030), .7); t = np.clip(.30 + run * .5 + (g - .5) * .35, 0, 1)
    c_ = mixc(mixc(np.broadcast_to(rgb("5b463c"), (N, N, 3)), rgb("775b49"), step(t, .30, .50)), rgb("93715a"), step(t, .60, .82)); c_ = mixc(c_, rgb("a98a70"), step(thin, .66, .92) * step(g, .45, .7) * .55); c_ = mixc(c_, rgb("2c2428"), np.clip(cr, 0, 1) * .85); finish("Tarred", c_, .5 + run * .12 + g * .16 - cr * .5, .022, .60 + .2 * step(thin, .6, .9), grit=.03, edge=.30, cool="4c4664")
def varnish():      # boat trim: tight red-brown grain under a deep shine
    size(2048, 53); g, f = heart(one_board(), (XX * 2 % 1) - .5, 24, .05, .03); w = cloud(4, 1.9, sy=3); c_ = mixc(mixc(np.broadcast_to(rgb("9a552f"), (N, N, 3)), rgb("b66c3c"), step(g, .26, .54)), rgb("cc8850"), step(g, .60, .88)); c_ = c_ * (.93 + .13 * w)[..., None] * (1 - .07 * step(f, .6, .8))[..., None]; finish("Varnish", c_, .5 + g * .05, .006, .24 + .06 * w, grit=.01, edge=.12, crack=.5, cool="6a4460")
def chalk():      # painted furniture: chalky paint with brush marks, rubbed through to the wood here and there
    size(2048, 54); br = cloud(120, 1.25, sy=16); wide = cloud(9, 1.7, sy=3); rub = cloud(30, 1.15, sy=3.2) * .55 + cloud(5) * .45; ch = step(rub, .735, .760); rim = step(rub, .700, .735) * (1 - ch); c_ = np.ones((N, N, 3), F) * rgb("f0ede7") * (.915 + .10 * br + .06 * (wide - .5))[..., None]; c_ = mixc(c_, rgb("fffdf8"), rim * .5); wood_ = mixc(np.broadcast_to(rgb("a98663"), (N, N, 3)), rgb("caa67e"), cloud(60, 1.3, sy=10)); c_ = mixc(c_, wood_, ch * .85); finish("Chalk", c_, .5 + br * .05 - ch * .05, .010, .72, grit=.02, edge=.10, crack=.6, cool="857a90", own=ch * .9)
def pine():      # knotty yellow pine: tables, benches and cabins
    size(2048, 55); a, f, kn, u = wood_field(11, 9, .024); c_ = wood_colour(a, f, kn, "c69560", "ddb07a", "ecc894"); c_ = mixc(c_, rgb("8f5a38"), step(kn, .10, .5) * .6) * (.95 + .08 * cloud(5))[..., None]; finish("Pine", c_, .5 + a * .05 - step(kn, .5, 1) * .05, .008, .56, grit=.02, edge=.10, crack=.6, cool="7a5c68")
def walnut():      # the good furniture: dark, with wide lazy arches
    size(2048, 56); I, fx, al, e = lay(3, 1, .25); g, f = heart(I, fx, 9, .75, .09); w = cloud(4, 1.9, sy=2); c_ = mixc(mixc(np.broadcast_to(rgb("68473a"), (N, N, 3)), rgb("835e49"), step(g, .22, .52)), rgb("a07a5c"), step(g, .56, .86)); c_ = c_ * (.90 + .18 * w)[..., None] * (1 - .08 * step(f, .6, .8))[..., None]; m = step(e, .5, 2.5); finish("Walnut", c_ * (.88 + .12 * m)[..., None], .5 + g * .04 + m * .06, .005, .36 + .06 * g, grit=.02, edge=.14, crack=.6, cool="5c4460")

# ---- The cut-out sheet: 4 x 4 pictures. The first row repeats sideways. ----
def cuts():
    from PIL import ImageFilter
    size(2048, 57); C = N // 4; Q = C * 3; A = np.zeros((N, N), F); COL = np.ones((N, N, 3), F) * rgb("efece6"); OWN = np.zeros((N, N), F); HI = np.zeros((N, N), F)
    def cell(i, layers, own=0, grain=None):
        """layers = [(colour, draw function)], painted one over the other."""
        y, x = (i // 4) * C, (i % 4) * C; s = np.s_[y:y + C, x:x + C]; al, col, hi = np.zeros((C, C), F), np.ones((C, C, 3), F) * rgb(layers[0][0]), np.zeros((C, C), F)
        for n, (c, draw) in enumerate(layers): im = Image.new("L", (Q, Q)); draw(ImageDraw.Draw(im), Q); m = np.asarray(im.resize((C, C), Image.BOX), F) / 255; al = np.maximum(al, m); col = mixc(col, rgb(c), step(m, .3, .7)); hi = np.maximum(hi * (1 - m * .5), m * (.45 + .5 * n / max(1, len(layers) - 1)))
        A[s] = al; COL[s] = col; OWN[s] = own; HI[s] = hi
    r = random_ = np.random.default_rng(9); P = lambda *q: [tuple(v) for v in q]; circ = lambda d, x, y, a, f=255: d.ellipse((x - a, y - a, x + a, y + a), fill=f)
    def heart_(d, x, y, a, f): circ(d, x - a * .48, y, a * .52, f); circ(d, x + a * .48, y, a * .52, f); d.polygon(P((x - a * .95, y + a * .2), (x + a * .95, y + a * .2), (x, y + a * 1.25)), fill=f)
    def valance(d, q):      # hangs from a beam: scallops with a heart in each and a drop between
        d.rectangle((0, 0, q, q * .30), fill=255)
        for i in range(-1, 4): x = (i + .5) * q / 3; circ(d, x, q * .30, q * .158); heart_(d, x, q * .22, q * .060, 0)
        for i in range(4): x = i * q / 3; d.polygon(P((x - q * .035, q * .28), (x + q * .035, q * .28), (x + q * .045, q * .50), (x, q * .60), (x - q * .045, q * .50)), fill=255); circ(d, x, q * .13, q * .040, 0)
        for i in range(6): circ(d, (i + .5) * q / 6, q * .065, q * .016, 0)
    def barge(d, q):      # runs up a gable: waves with a hole in each crest
        X = np.linspace(-.1, 1.1, 97); d.polygon([(-9, -9), (q + 9, -9)] + [(x * q, q * (.40 + .13 * abs(np.sin(x * np.pi * 3)) ** .7)) for x in X[::-1]], fill=255)
        for i in range(3): x = (i + .5) * q / 3; circ(d, x, q * .33, q * .055, 0); d.polygon(P((x, q * .08), (x + q * .05, q * .17), (x, q * .26), (x - q * .05, q * .17)), fill=0); circ(d, i * q / 3, q * .20, q * .030, 0); circ(d, (i + 1) * q / 3, q * .20, q * .030, 0)
    def balusters(d, q):      # flat sawn balusters: four to a cell
        d.rectangle((0, 0, q, q * .07), fill=255); d.rectangle((0, q * .93, q, q), fill=255)
        for i in range(4):
            x = (i + .5) * q / 4; w = lambda t: q * (.050 + .045 * np.sin(np.pi * t) ** 2 * (1 - .75 * np.exp(-((t - .5) / .08) ** 2))); T = np.linspace(0, 1, 60); d.polygon([(x - w(t), q * (.03 + .94 * t)) for t in T] + [(x + w(t), q * (.03 + .94 * t)) for t in T[::-1]], fill=255); heart_(d, x, q * .27, q * .032, 0); d.polygon(P((x, q * .66), (x + q * .026, q * .73), (x, q * .80), (x - q * .026, q * .73)), fill=0)
    def lattice(d, q):
        for i in range(-6, 13):
            for g in (1, -1): x = i * q / 6; d.line(P((x, -9), (x + g * q, q + 9)), fill=255, width=int(q * .030))
    def bracket(d, q):      # sits in the corner of a post (left) and a beam (top)
        d.polygon([(0, 0), (q, 0), (q, q * .10)] + [(q * (.10 + .90 * np.cos(t) ** 1.0), q * (.10 + .90 * np.sin(t))) for t in []] + [(q * (1 - .88 * np.sin(t)), q * (1 - .90 * np.cos(t))) for t in np.linspace(0, np.pi / 2, 30)] + [(0, q)], fill=255); circ(d, q * .26, q * .26, q * .115, 0); circ(d, q * .55, q * .125, q * .055, 0); circ(d, q * .125, q * .55, q * .055, 0)
        d.polygon(P((q * .26, q * .19), (q * .30, q * .26), (q * .26, q * .33), (q * .22, q * .26)), fill=255)
    def net(d, q):
        K = 11
        for i in range(-K, 2 * K):
            for g in (1, -1): d.line([((i / K + g * t) * q + np.sin(t * 9 + i) * q * .006, t * q) for t in np.linspace(0, 1, 24)], fill=255, width=int(q * .010))
        for i in range(-1, K + 1):
            for j in range(2 * K + 1): circ(d, (i + (j % 2) * .5) * q / K, j * q / (2 * K), q * .0095)
        d.rectangle((0, 0, q, q * .022), fill=255); d.rectangle((0, q * .978, q, q), fill=255)
    def corks(d, q): [d.ellipse((q * (x - .035), -q * .01, q * (x + .035), q * .05), fill=255) for x in np.arange(.08, 1, .167)]
    def weed(seed, n, lo, hi, w0):
        def f(d, q):
            R = np.random.default_rng(seed); d.rectangle((0, 0, q, q * lo * .5), fill=255)
            for i in range(n): x, l, b = R.uniform(-.02, 1.02), R.uniform(lo, hi), R.uniform(-.05, .05); T = np.linspace(0, 1, 14); w = w0 * R.uniform(.6, 1.3); X = x + b * np.sin(T * 5 + i) * T; d.polygon([((a - w * (1 - t ** 3)) * q, t * l * q) for a, t in zip(X, T)] + [((a + w * (1 - t ** 3)) * q, t * l * q) for a, t in zip(X[::-1], T[::-1])], fill=255)
        return f
    def vine(seed, part, hang):
        def f(d, q):
            R = np.random.default_rng(seed)
            for i in range(11):
                x, l = (i + R.uniform(.1, .9)) / 11, R.uniform(.45, .98); T = np.linspace(0, l, 26); X = x + .035 * np.sin(T * 9 + i) * T * 2; S = [(min(max(a, .06), .94) * q, (t if hang else 1 - t) * q) for a, t in zip(X, T)]
                if part == 0: d.line(S, fill=255, width=int(q * .007))
                for j, (u, v) in enumerate(S[1:]):
                    for g in (1, -1):
                        a, s = R.uniform(-.5, .5) + (0 if g > 0 else np.pi), R.uniform(.026, .046) * q; k = int(R.integers(3)); e = R.uniform() < .11; b = np.array([np.cos(a), np.sin(a) + .5]); n = np.array([-b[1], b[0]]); c = np.array([u, v])
                        if part == 1 + k: d.polygon([tuple(c + b * s * p + n * s * o) for p, o in ((0, 0), (.5, .52), (1.1, .42), (1.75, 0), (1.1, -.42), (.5, -.52))], fill=255)
                        if e and part in (4, 5): [circ(d, *(c + b * s + np.array([np.cos(z), np.sin(z)]) * s * .42), s * .36) for z in np.arange(5) * 1.2566] if part == 4 else circ(d, *(c + b * s), s * .24)
        return f
    def lace(d, q):
        d.rectangle((0, 0, q, q), fill=255)
        for i in range(13):
            for j in range(12): circ(d, (i + (j % 2) * .5) * q / 12, (j + .7) * q / 14, q * .015, 0)
        for i in range(7): x = (i + .5) * q / 7; circ(d, x, q * .90, q * .030, 0); [circ(d, x + np.cos(z) * q * .048, q * .90 + np.sin(z) * q * .048, q * .010, 0) for z in np.arange(8) * .7854]
        d.rectangle((0, q * .965, q, q), fill=0); [circ(d, (i + .5) * q / 7, q * .935, q * .071) for i in range(7)]; [heart_(d, (i + .5) * q / 7, q * .885, q * .028, 0) for i in range(7)]
    def flags(k, line=False):
        def f(d, q):
            if line: d.line([(x * q, q * (.05 + .10 * (1 - (2 * x - 1) ** 2))) for x in np.linspace(0, 1, 40)], fill=255, width=int(q * .012)); return
            for i in range(6):
                if i % 3 == k: x = (i + .5) / 6; y = .05 + .10 * (1 - (2 * x - 1) ** 2); d.polygon([((x - .062) * q, (y - .008) * q), ((x + .062) * q, (y - .008) * q), (x * q, (y + .20) * q)], fill=255)
        return f
    def tuft(seed, k):
        def f(d, q):
            R = np.random.default_rng(seed)
            for i in range(46):
                x, h, b = R.uniform(.22, .78), R.uniform(.45, .97), R.uniform(-.24, .24); T = np.linspace(0, 1, 12); X = x + b * T ** 2; w = .011 * R.uniform(.7, 1.3)
                if i % 3 == k: d.polygon([((a - w * (1 - t)) * q, (1 - t * h) * q) for a, t in zip(X, T)] + [((a + w * (1 - t)) * q, (1 - t * h) * q) for a, t in zip(X[::-1], T[::-1])], fill=255)
        return f
    def fern(seed, k):
        def f(d, q):
            R = np.random.default_rng(seed)
            for i in range(9):
                a, h = -1.2 + i * .3 + R.uniform(-.08, .08), R.uniform(.62, .92); T = np.linspace(0, 1, 22); X = .5 + np.sin(a) * T * h * .62; Y = 1 - np.cos(a * .8) * T * h * (1 - .25 * T * abs(a))
                if i % 2 != k: continue
                d.line([(x * q, y * q) for x, y in zip(X, Y)], fill=255, width=int(q * .008))
                for t, x, y, x1, y1 in zip(T[2:-1], X[2:-1], Y[2:-1], X[3:], Y[3:]):
                    u = np.array([x1 - x, y1 - y]); u /= np.linalg.norm(u) + 1e-6; n = np.array([-u[1], u[0]]); l = .13 * np.sin(np.pi * min(1, t * .9 + .1)) + .015
                    for g in (1, -1): p = np.array([x, y]); e = p + n * g * l + u * l * .45; o = u * .013; d.polygon([tuple((p - o) * q), tuple(((p + e) / 2 + o * .6) * q), tuple(e * q), tuple(((p + e) / 2 - o * .9) * q)], fill=255)
        return f
    def wreath(k):
        def f(d, q):
            R = np.random.default_rng(4)
            for i in range(230):
                a = R.uniform(0, 6.283); rr = .34 + R.normal(0, .030); c = np.array([.5 + np.cos(a) * rr, .5 + np.sin(a) * rr]); b = a + 1.57 + R.uniform(-.9, .9); s = R.uniform(.035, .060); u = np.array([np.cos(b), np.sin(b)]); n = np.array([-u[1], u[0]])
                if i % 3 == k: d.polygon([tuple((c + u * s * p + n * s * o) * q) for p, o in ((-1, 0), (0, .36), (1, 0), (0, -.36))], fill=255)
                if k == 3 and i % 9 == 0: circ(d, *(c * q), q * .017)
            if k == 4: heart_(d, q * .43, q * .82, q * .055, 255); heart_(d, q * .57, q * .82, q * .055, 255); d.polygon(P((q * .47, q * .84), (q * .40, q * .98), (q * .47, q * .95), (q * .5, q * .87), (q * .53, q * .95), (q * .60, q * .98), (q * .53, q * .84)), fill=255)
        return f
    V = lambda seed, hang: [("6b5140", vine(seed, 0, hang)), ("4f7a45", vine(seed, 1, hang)), ("6c9a50", vine(seed, 2, hang)), ("93bb62", vine(seed, 3, hang)), ("f4b7bd", vine(seed, 4, hang)), ("f8e6a6", vine(seed, 5, hang))]
    cell(0, [("efece6", valance)]); cell(1, [("efece6", barge)]); cell(2, [("efece6", balusters)]); cell(3, [("efece6", lattice)]); cell(4, [("efece6", bracket)]); cell(5, [("c9b48c", net), ("a86a45", corks)], 1); cell(6, [("3e5a3a", weed(3, 60, .30, .95, .020)), ("5d7d45", weed(4, 40, .22, .80, .015)), ("88a055", weed(5, 22, .15, .55, .011))], 1); cell(7, V(21, True), 1)
    cell(8, [("fbf8f1", lace)]); cell(9, [("d8c8a4", flags(0, True)), ("cf6a58", flags(0)), ("f3e4bf", flags(1)), ("5f93a4", flags(2))], 1); cell(10, [("4c7a42", tuft(6, 0)), ("6f9f4d", tuft(6, 1)), ("9cc463", tuft(6, 2))], 1); cell(11, [("6d8a4a", weed(8, 70, .12, .52, .022)), ("93ab5c", weed(9, 50, .08, .36, .016))], 1); cell(12, V(33, False), 1); cell(13, [("3f6b42", fern(7, 0)), ("629a52", fern(7, 1))], 1); cell(14, [("44684a", wreath(0)), ("5f8a52", wreath(1)), ("88ad63", wreath(2)), ("d8544a", wreath(3)), ("d8544a", wreath(4))], 1); cell(15, [("6d8a4a", weed(12, 26, .20, .98, .010)), ("a3b673", weed(13, 18, .20, .75, .007))], 1)
    grain = cloud(90, 1.3, sy=10); COL *= (.90 + .14 * grain)[..., None]; finish("Cuts", COL, HI * .5 + grain * .02, .010, .74, edge=.16, crack=.5, cool="5c5a78", own=OWN); f_ = os.path.join(OUT, "Cuts_M.png"); m = np.asarray(Image.open(f_)).copy(); m[..., 2] = (np.clip(A, 0, 1) * 255 + .5).astype("u1"); m[..., 1] = np.maximum(m[..., 1], 150); Image.fromarray(m).save(f_)
def sawn():      # the cut ends of logs, four different ones: year rings, a dark heart, drying cracks and a rim of bark
    size(2048, 58); C = N // 2; COL, H_ = np.zeros((N, N, 3), F), np.zeros((N, N), F); wob = cloud(7, 1.9); saw = cloud(90, 1.4, sx=7)
    for i in range(4):
        s = np.s_[i // 2 * C:i // 2 * C + C, i % 2 * C:i % 2 * C + C]; y, x = (np.mgrid[0:C, 0:C] + .5) / C - .5; ox, oy = rng.uniform(-.05, .05, 2); r = np.hypot(x, y) / .476; q = np.hypot(x - ox * (1 - r), y - oy * (1 - r)) / .476; a = np.arctan2(y, x); w = wob[s] - .5; g = q * rng.uniform(9, 12) + w * 1.5; g = g - np.floor(g); late = step(g, .55, .92) * (1 - step(g, .94, 1.0))
        c_ = mixc(np.broadcast_to(rgb("efd2a2"), (C, C, 3)), rgb("d9ad77"), late * .85); c_ = mixc(c_, rgb("c98f5e"), (1 - step(q + w * .25, .20, .48)) * .55); c_ = c_ * (.95 + .10 * saw[s])[..., None]; h = .62 - late * .10 + saw[s] * .05; gap = np.zeros((C, C), F)
        for k in range(int(rng.integers(3, 6))): b = rng.uniform(-3.1, 3.1); d = (a - b - (wob[s] - .5) * .5 + np.pi) % (2 * np.pi) - np.pi; e = rng.uniform(.45, .92); gap = np.maximum(gap, (1 - step(np.abs(d) * r, .004, .020 * np.clip(r, .2, 1))) * (step(r, .10, .22) if k % 2 else step(r, 1 - e, 1.1 - e)) * (r < .93))
        c_ = mixc(c_, rgb("7a5238"), gap * .85); h = h - gap * .4; rim = step(r + w * .03, .90, .925); c_ = mixc(c_, rgb("7c6455"), rim); h = np.where(rim > .5, .72 + w * .3, h); COL[s] = c_; H_[s] = h
    finish("Sawn", COL, blur(H_.astype(F), 1.2), .016, .86, edge=.12, crack=.5, cool="6a4a48")
def straw():      # hay and thatch: thousands of stalks combed one way, a few loose ones across
    size(2048, 59); COL = np.ones((N, N, 3), F) * rgb("a98a52"); h = np.full((N, N), .15, F); T_ = ("c9a862", "dcbf78", "b8954f", "ead296", "cdb47a", "a9a262")
    for lay in range(5):
        for j, t in enumerate(T_):
            P = []
            for _ in range(170): x, y = rng.uniform(0, 1, 2); l = rng.uniform(.06, .20); a = rng.normal(0, .10 if lay < 4 else .35); w = rng.uniform(.0011, .0026); d = np.array([np.sin(a), np.cos(a)]); n_ = np.array([d[1], -d[0]]); c = np.array([x, y]); b = n_ * rng.uniform(-.008, .008); P.append(np.array([c - n_ * w, c + d * l / 2 + b - n_ * w, c + d * l, c + d * l / 2 + b + n_ * w, c + n_ * w]))
            m = polys(P, .6); COL = mixc(COL, rgb(t), m); h = np.maximum(h * (1 - .25 * m), m * (.30 + .13 * lay))
    COL = COL * (.88 + .22 * cloud(6))[..., None]; finish("Straw", COL, h, .020, .88, grit=.04, edge=.16, crack=.45, cool="7a6048")
ALL.update(Straw=straw, Sawn=sawn, Silver=silver, Tarred=tarred, Varnish=varnish, Chalk=chalk, Pine=pine, Walnut=walnut, Cuts=cuts)
