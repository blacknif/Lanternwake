# Lanternwake - make_effect_art.py
# Paints the pictures and models the weapon effects use, in the game's look: chunky painted shapes, three or four clear tones,
# clean edges. Everything is worked out here (our own art). White/grey pictures get their colour in the effect itself.
#   python make_effect_art.py <out folder>
#   FX_Smoke   6 x 6 frames: one puff swelling, breaking up and thinning away
#   FX_Flash   2 x 2 stars of flame, seen along the barrel        FX_Flame  2 x 2 tongues of flame, seen from the side
#   FX_Spark   a hot streak        FX_Splash  4 x 4 frames: a crown of water       FX_Ring  a ripple
#   FX_Marks   2 x 2 bullet marks: wood, wood, stone, stone (+ _Normal)
#   FX_Splinter, FX_Chip, FX_Leaf .obj
import sys, os
import numpy as np
from PIL import Image
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True)

def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def noise(x, y, seed):      # smooth hills of chance, 0 to 1
    def h(i, j): v = np.sin(i * 127.1 + j * 311.7 + seed * 74.7) * 43758.5453; return v - np.floor(v)
    i, j = np.floor(x), np.floor(y); f, g = x - i, y - j; f, g = f * f * (3 - 2 * f), g * g * (3 - 2 * g)
    return (h(i, j) * (1 - f) + h(i + 1, j) * f) * (1 - g) + (h(i, j + 1) * (1 - f) + h(i + 1, j + 1) * f) * g
def fbm(x, y, seed, n=4): return sum(noise(x * 2 ** k, y * 2 ** k, seed + k) * .5 ** k for k in range(n)) / sum(.5 ** k for k in range(n))
def grid(n): a = (np.arange(n) + .5) / n * 2 - 1; return np.meshgrid(a, -a)      # x right, y up
def tones(v, cuts, soft=.035): return sum(step(c - soft, c + soft, v) for c in cuts) / len(cuts)      # painted: flat tones with a soft brush edge
def save(name, rgb, a=None):
    im = np.dstack([np.clip(rgb, 0, 1)] + ([np.clip(a, 0, 1)] if a is not None else [])); Image.fromarray((im * 255 + .5).astype("u1")).save(os.path.join(OUT, name + ".png"))
def sheet(cells, cols): return np.vstack([np.hstack(cells[i:i + cols]) for i in range(0, len(cells), cols)])
def ss(f, n, k=2):      # drawn bigger, then shrunk: clean edges. Works on picture * alpha so no dark rims appear
    c, a = f(n * k); c = c if c.ndim == 3 else np.dstack([c] * 3); d = lambda m: m.reshape(n, k, n, k, -1).mean((1, 3)); A = d(a[..., None]); return np.where(A > 1e-4, d(c * a[..., None]) / np.maximum(A, 1e-4), d(c)), A[..., 0]

def smoke():
    r = np.random.default_rng(12); N = 20; ang = np.arange(N) * 2.399 + r.uniform(-.3, .3, N); out = np.sqrt(np.arange(N) / N); big = r.uniform(.55, 1.05, N); cells, alph = [], []
    for k in range(36):
        t = k / 35
        def f(n):
            x, y = grid(n); m = .07 + .13 * t; x2, y2 = x + (fbm(x * 1.5 + 5, y * 1.5 - t * .9, 3, 2) - .5) * m * 2, y + (fbm(x * 1.5 - 9, y * 1.5 - t * .9, 11, 2) - .5) * m * 2
            grow = .34 + .66 * (1 - (1 - t) ** 2.6); S = np.zeros_like(x)
            for i in range(N): R = .36 * big[i] * grow; d = .56 * out[i] * grow; S += np.exp(7 * np.sqrt(np.maximum(0, 1 - ((x2 - np.cos(ang[i]) * d) ** 2 + (y2 - np.sin(ang[i]) * d * .92) ** 2) / R ** 2))) - 1      # round lobes melted into each other
            H = np.log1p(S) / 7; gone = step(.28, 1.18, t); hole = fbm(x * 2.0 + 2, y * 2.0 - t * .8, 23, 3); left = (hole - .5) * 1.5 + .5 + .30 * H
            a = step(.06, .50 + .25 * t, H) * step(gone * 1.25 - .26, gone * 1.25 + .20, left) * (1 - .25 * t) * (1 - step(.86, 1.0, t)) * (1 - step(.88, .99, np.hypot(x, y))); g = 2 / n; dy, dx = np.gradient(H * .42 * grow, g); nx, ny = -dx, dy; nz = 1 / np.sqrt(nx * nx + ny * ny + 1); lit = (nx * -.45 + ny * .80 + .50) * nz
            return .70 + .30 * tones(lit, (.02, .36, .70), .19), a
        c, a = ss(f, 256); cells.append(c); alph.append(a)
    save("FX_Smoke", sheet(cells, 6), sheet(alph, 6))

HOT = [(0, (.78, .20, .05)), (.34, (.98, .48, .10)), (.62, (1, .80, .32)), (.86, (1, .97, .80))]
def fire(v):      # heat 0..1 -> painted flame colours, four flat tones
    c = np.zeros(v.shape + (3,)) + HOT[0][1]
    for at, col in HOT[1:]: s = step(at - .03, at + .03, v)[..., None]; c = c * (1 - s) + np.array(col) * s
    return c
def flash():
    cells, alph = [], []
    for k in range(4):
        r = np.random.default_rng(40 + k); n_ = 5 + k % 2 + 1; A = np.arange(n_) * 6.283 / n_ + r.uniform(-.25, .25, n_); L = r.uniform(.55, .95, n_); W = r.uniform(.15, .24, n_)
        def f(n):
            x, y = grid(n); w = (fbm(x * 3, y * 3, k * 9 + 1) - .5) * .22; x2, y2 = x + w, y + (fbm(x * 3 + 7, y * 3, k * 9 + 2) - .5) * .22; v = np.maximum(0, 1 - np.hypot(x2, y2) / .40)
            for a, l, wd in zip(A, L, W):
                u = x2 * np.cos(a) + y2 * np.sin(a); s = -x2 * np.sin(a) + y2 * np.cos(a); p = np.clip(u / l, 0, 1); fat = wd * (1 - p) ** .8 * (.55 + 1.6 * p * (1 - p)); v = np.maximum(v, (1 - np.abs(s) / np.maximum(fat, 1e-3)) * (1 - p * .75) * (u > -.02))
            return fire(np.clip(v * 1.35, 0, 1)), step(.03, .09, v) * (1 - step(.93, .99, np.hypot(x, y)))
        c, a = ss(f, 512); cells.append(c); alph.append(a)
    save("FX_Flash", sheet(cells, 2), sheet(alph, 2))
def flame():      # leaves the barrel at the bottom of the frame and shoots up
    cells, alph = [], []
    for k in range(4):
        def f(n):
            x, y = grid(n); u = (y + .97) / 1.9; side = x + (fbm(u * 2.4 + k * 3.7, x * 1.5, k + 5) - .5) * .55 * u; v = np.zeros_like(x)
            for off, l, wd in ((0, .96, .34), (-.42, .62, .15), (.40, .55 + .06 * k, .15), (.16, .80, .13)):
                p = np.clip(u / l, 0, 1); mid = off * p ** .8; fat = wd * (.30 + 2.4 * p * (1 - p) ** 1.1) * (1 - p ** 6); lick = 1 + .5 * (fbm(x * 4 + k, u * 5 - 3, k + 60) - .5); v = np.maximum(v, (1 - np.abs(side - mid) / np.maximum(fat * lick, 1e-3)) * (1 - p * .62) * (u > 0) * (p < 1))
            return fire(np.clip(v * 1.30, 0, 1)), step(.03, .10, v)
        c, a = ss(f, 512); cells.append(c); alph.append(a)
    save("FX_Flame", sheet(cells, 2), sheet(alph, 2))
def spark():
    def f(n): x, y = grid(n); v = np.maximum(0, 1 - np.abs(x) / np.maximum(.42 * (1 - np.abs(y)) ** .7, 1e-3)); return fire(np.clip(.45 + v, 0, 1)), step(0, .35, v)
    c, a = ss(f, 128); save("FX_Spark", c, a)
def splash():      # a sheet of water torn into fingers: up, open, then down in drops
    r = np.random.default_rng(3); J = 13; X = np.linspace(-.66, .66, J) + r.uniform(-.06, .06, J); T = r.uniform(.30, 1, J) ** .8 * (1 - .30 * np.abs(X)); F = r.uniform(.45, 1.35, J); cells, alph = [], []
    for k in range(16):
        t = (k + .8) / 16
        def f(n):
            x, y = grid(n); y0 = y + .95; v = np.zeros_like(x) - 1; open_ = .45 + .75 * t; rise = 4 * t * (1 - t)
            for i in range(J):
                top = T[i] * 1.75 * rise; p = np.clip(y0 / max(top, .04), 0, 1); cx = X[i] * open_ * (.55 + .45 * p ** 1.5) + (noise(p * 3 + i * 5, p * 0 + 2, 6) - .5) * .09 * p * (1 - p) * 4; wide = (.16 - .14 * p ** .55) * (1.25 - .80 * t) * F[i]; foot = max(0, (t - .42) * 2.2) * top
                v = np.maximum(v, np.where((y0 < top) & (y0 > foot), 1 - np.abs(x - cx) / wide, -1)); q = X[i] * open_; br = .040 * (1.25 - .6 * t) * (.4 + 1.1 * noise(np.array(i * 3.3), np.array(1.), 2)); v = np.maximum(v, 1 - np.hypot(x - q, (y0 - top) * .72) / br)
                if t > .35: v = np.maximum(v, 1 - np.hypot(x - q * 1.25 - .05, (y0 - top * .66) * .8) / (br * .62))
            hump = .34 * (1 - t) ** 1.3 * (1 - (x / (.34 + .55 * t)) ** 2); v = np.maximum(v, np.where(hump > .015, (hump - y0) / .14, -1)); return .66 + .34 * tones(v + .45 * (fbm(x * 5, y * 2.2 - t * 2, 9, 2) - .5), (.20, .55), .07), step(0, .10, v) * (y0 > .01)
        c, a = ss(f, 256); cells.append(c); alph.append(a)
    save("FX_Splash", sheet(cells, 4), sheet(alph, 4))
def ring():
    def f(n): x, y = grid(n); a = np.arctan2(y, x); d = np.hypot(x, y) + (noise(np.cos(a) * 3 + 9, np.sin(a) * 3 + 9, 4) - .5) * .07; v = 1 - np.abs(d - .80) / .10; w = (1 - np.abs(d - .52) / .045) * (noise(np.cos(a) * 2 + 3, np.sin(a) * 2 + 3, 8) > .42); v = np.maximum(v, w); return np.ones_like(x), step(0, .3, v)
    c, a = ss(f, 256); save("FX_Ring", c, a)
def marks():
    cells, alph, hs = [], [], []
    for k in range(4):
        wood = k < 2
        def H(n):
            x, y = grid(n); a = np.arctan2(y, x); d = np.hypot(x, y); w = noise(np.cos(a) * 2.6 + k * 7, np.sin(a) * 2.6 + 5, k); hole = d / (.20 + .05 * w)
            if wood:      # torn along the grain (up and down)
                s = noise(x * 13 + k * 5, y * .7, k + 20); edge = np.hypot(x / (.30 + .10 * w), y / (.42 + .42 * s)); crack = 0 * x
            else:
                edge = d / (.42 + .24 * w); q = np.stack([np.abs(np.angle(np.exp(1j * (a - b)))) * d / (.028 * (1 - d / l).clip(0)).clip(1e-4) for b, l in zip(np.random.default_rng(k).uniform(0, 6.28, 5), np.random.default_rng(k + 9).uniform(.6, .95, 5))]); crack = np.clip(1.4 - q.min(0), 0, 1) * (d > .2)
            return x, y, hole, edge, crack
        def f(n):
            x, y, hole, edge, crack = H(n); grain = fbm(x * (14 if wood else 6), y * (1.2 if wood else 6), k + 3, 3); pale, mid = ((.80, .62, .40), (.60, .42, .25)) if wood else ((.74, .73, .70), (.56, .55, .53)); s = tones(grain + (1 - edge) * .15, (.45, .62), .05)[..., None]; c = np.array(mid) * (1 - s) + np.array(pale) * s
            rim = step(1.75, 1.15, hole)[..., None]; c = c * (1 - .62 * rim); core = step(1.08, .92, hole)[..., None]; c = c * (1 - core) + np.array((.055, .045, .04)) * core; cr = crack[..., None]; c = c * (1 - .7 * cr * (hole > 1)[..., None]); return c, np.maximum(step(1.03, .95, edge), crack * .85)
        c, a = ss(f, 512); cells.append(c); alph.append(a); x, y, hole, edge, crack = H(512); hs.append(-.10 * step(1.1, .5, hole) - .035 * step(1.05, .75, edge) - .03 * crack)
    save("FX_Marks", sheet(cells, 2), sheet(alph, 2)); h = sheet(hs, 2); gy, gx = np.gradient(h, 2 / 512); n = np.dstack([-gx, gy, np.ones_like(h) * .8]); save("FX_Marks_Normal", n / np.linalg.norm(n, axis=2, keepdims=True) * .5 + .5)
def obj(name, V, F):
    with open(os.path.join(OUT, name + ".obj"), "w") as o: o.write("# Lanternwake effect model (make_effect_art.py), metres\n" + "".join("v %.5f %.5f %.5f\n" % tuple(v) for v in V) + "".join("f " + " ".join(str(i + 1) for i in f) + "\n" for f in F))
def models():      # flat sides: every face has its own corners when Unity works out the normals (angle 0)
    r = np.random.default_rng(2); V = []; P = ((-.5, .3, .25), (-.15, 1, .8), (.2, .85, 1), (.5, .12, .1))      # 1 m long along z, the effect sizes it
    for z, a, b in P: V += [(-.09 * a, -.05 * b, z), (.10 * a, -.04 * b, z + .04), (.05 * a, .06 * b, z - .03), (-.07 * a, .05 * b, z + .02)]
    obj("FX_Splinter", V, [(i * 4 + j, i * 4 + (j + 1) % 4, i * 4 + 4 + (j + 1) % 4, i * 4 + 4 + j) for i in range(3) for j in range(4)] + [(3, 2, 1, 0), (12, 13, 14, 15)])
    G = [(0, -.42, 0)] + [(np.cos(a) * .5 * k, -.12 + .1 * s, np.sin(a) * .42 * k) for a, k, s in zip(np.arange(5) * 1.257, r.uniform(.75, 1.05, 5), r.uniform(-1, 1, 5))] + [(np.cos(a + .6) * .36 * k, .22 + .1 * s, np.sin(a + .6) * .34 * k) for a, k, s in zip(np.arange(5) * 1.257, r.uniform(.75, 1.1, 5), r.uniform(-1, 1, 5))] + [(.05, .38, -.04)]
    F = [(0, 1 + i, 1 + (i + 1) % 5) for i in range(5)] + [t for i in range(5) for t in ((1 + i, 6 + i, 1 + (i + 1) % 5), (1 + (i + 1) % 5, 6 + i, 6 + (i + 1) % 5))] + [(6 + i, 11, 6 + (i + 1) % 5) for i in range(5)]; obj("FX_Chip", G, F)
    obj("FX_Leaf", [(0, 0, -.5), (-.09, .02, -.1), (.09, .02, -.1), (-.07, .07, .2), (.07, .07, .2), (0, .16, .5)], [(0, 1, 2), (1, 3, 4, 2), (3, 5, 4)])
jobs = dict(smoke=smoke, flash=flash, flame=flame, spark=spark, splash=splash, ring=ring, marks=marks, models=models)
for n in sys.argv[2:] or jobs: jobs[n](); print("made", n)
