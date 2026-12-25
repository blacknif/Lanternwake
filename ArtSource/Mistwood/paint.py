# Lanternwake - Mistwood/paint.py
# Paints our own soft, few-colour ground and house textures for the anime look: brush dabs and clean shapes, no photos and
# nothing taken from another game. Every texture repeats without a seam.
#   python paint.py <output folder>
import sys, os
import numpy as np
from PIL import Image, ImageDraw
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter
OUT = sys.argv[1]; N = 1024; os.makedirs(OUT, exist_ok=True); rng = np.random.default_rng(7)
hexa = lambda s: np.array([int(s[i:i + 2], 16) for i in (0, 2, 4)], float)
def save(n, a): Image.fromarray(np.clip(a, 0, 255).astype("u1")).save(os.path.join(OUT, n + ".png")); print("painted", n)
def cloud(sg): a = gaussian_filter(rng.standard_normal((N, N)), sg, mode="wrap"); return (a - a.min()) / (a.max() - a.min())
def dabs(base, tones, count, long, wide, angle, spread, soft=1.2, see=.55):
    """Layers of brush dabs, drawn again over each edge so the picture repeats."""
    im = np.ones((N, N, 3)) * hexa(base)
    for t in tones:
        m = Image.new("L", (N, N)); d = ImageDraw.Draw(m)
        for _ in range(count):
            x, y = rng.uniform(0, N, 2); a = angle + rng.normal(0, spread); l = long * rng.uniform(.6, 1.4); w = wide * rng.uniform(.6, 1.3); u = np.array([np.cos(a), np.sin(a)]); v = np.array([-u[1], u[0]]); p = np.array([x, y]); s = [p - u * l * .5, p + v * w * .5 - u * l * .1, p + u * l * .5, p - v * w * .5 - u * l * .1]
            for ox in (-N, 0, N):
                for oy in (-N, 0, N):
                    if -l < x + ox < N + l and -l < y + oy < N + l: d.polygon([(q[0] + ox, q[1] + oy) for q in s], fill=255)
        k = gaussian_filter(np.asarray(m, float) / 255, soft, mode="wrap")[..., None] * see; im = im * (1 - k) + hexa(t) * k
    return im
def stones(count, tones, grout, gap, relax=6, stretch=1.0):
    """Rounded stones: each one flat colour, a light upper edge and a dark lower one."""
    p = rng.uniform(0, 1, (count, 2)); g = np.stack(np.meshgrid(np.arange(N), np.arange(N)), -1).reshape(-1, 2) / N
    for _ in range(relax):
        i = cKDTree(p, boxsize=1).query(g[::7])[1]; q = g[::7] - p[i]; q -= np.round(q); p = (p + np.stack([np.bincount(i, q[:, a], count) / np.maximum(np.bincount(i, minlength=count), 1) for a in (0, 1)], -1)) % 1; p[p >= 1] = 0
    d, i = cKDTree(p, boxsize=1).query(g, 2); edge = gaussian_filter((d[:, 1] - d[:, 0]).reshape(N, N) * N, 2.5, mode="wrap"); s = np.clip((edge - gap) / 5, 0, 1); rise = gaussian_filter(np.clip(edge / 34, 0, 1), 3, mode="wrap"); gy, gx = (np.roll(rise, -3, a) - np.roll(rise, 3, a) for a in (0, 1)); light = np.clip((gx + gy) * 1.4, -.30, .26)
    c = np.array([hexa(t) for t in tones])[rng.integers(0, len(tones), count)][i[:, 0]].reshape(N, N, 3) * (1 + light[..., None]) * (.95 + .10 * cloud(14))[..., None]; return hexa(grout) * (1 - s[..., None]) + c * s[..., None]
def wrap_draw(shapes, soft=1.0):
    """Mask of filled polygons, repeated over the edges so nothing is cut."""
    m = Image.new("L", (N, N)); d = ImageDraw.Draw(m)
    for q in shapes:
        q = np.asarray(q)
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                p = q + (ox, oy)
                if p[:, 0].max() > 0 and p[:, 0].min() < N and p[:, 1].max() > 0 and p[:, 1].min() < N: d.polygon([tuple(v) for v in p], fill=255)
    return gaussian_filter(np.asarray(m, float) / 255, soft, mode="wrap")[..., None]
def over(im, mask, tone, see=1.0): return im * (1 - mask * see) + hexa(tone) * mask * see
def oval(x, y, a, b, turn=0, n=14, rough=.0): t = np.arange(n) * 2 * np.pi / n; r = 1 + rng.uniform(-rough, rough, n); u, v = np.cos(t) * a * r, np.sin(t) * b * r; return np.stack([x + u * np.cos(turn) - v * np.sin(turn), y + u * np.sin(turn) + v * np.cos(turn)], -1)
def pebbled(im, count, lo, hi, tones, dark, light):
    """Little painted stones: a shadow below, a flat body, a lit cap."""
    P = [(*rng.uniform(0, N, 2), rng.uniform(lo, hi), rng.uniform(0, 3), i % len(tones)) for i in range(count)]; im = over(im, wrap_draw([oval(x + r * .16, y + r * .24, r * 1.12, r * .86, 0) for x, y, r, a, k in P], 2), dark, .65)
    for j, t in enumerate(tones): im = over(im, wrap_draw([oval(x, y, r, r * .74, a, 11, .10) for x, y, r, a, k in P if k == j]), t)
    return over(im, wrap_draw([oval(x - r * .20, y - r * .22, r * .55, r * .30, a * .2, 10) for x, y, r, a, k in P], 1.5), light, .55)
def grain(base, dark, light, lines, knots):
    """Bold painted wood: long wavering strokes that part round a few knots."""
    K = [(rng.uniform(0, N), rng.uniform(0, N), rng.uniform(20, 34)) for _ in range(knots)]; y = np.linspace(0, N, 90)
    def bend(x):
        o = x + 7 * np.sin(y / N * 2 * np.pi + x * .02) + 4 * np.sin(y / N * 4 * np.pi + x * .05)
        for kx, ky, r in K: dy = (y - ky + N / 2) % N - N / 2; dx = (o - kx + N / 2) % N - N / 2; o = o + np.sign(dx + .01) * r * 1.5 * np.exp(-(dx / (r * 2.6)) ** 2 - (dy / (r * 2.4)) ** 2)
        return o
    im = np.ones((N, N, 3)) * hexa(base)
    for tone, n, w_, see in ((light, lines, 13, .75), (dark, lines, 8, .85), (dark, lines // 2, 4, 1.0)):
        S_ = []
        for x in np.linspace(0, N, n, endpoint=False) + rng.uniform(-9, 9, n):
            a = rng.integers(0, 60); b = min(89, a + rng.integers(25, 80)); o = bend(x); t = np.linspace(0, 1, b - a); w = w_ * np.sin(np.pi * np.clip(t, .02, .98)) ** .6 * rng.uniform(.5, 1.1) / 2; S_.append(np.concatenate([np.stack([o[a:b] - w, y[a:b]], -1), np.stack([o[a:b] + w, y[a:b]], -1)[::-1]]))
        im = over(im, wrap_draw(S_, .9), tone, see)
    for q, t in ((1.0, dark), (.72, base), (.42, dark)): im = over(im, wrap_draw([oval(x, z, r * .62 * q, r * q) for x, z, r in K]), t)
    return im
save("Grass", dabs("7fae4a", ("6d9f42", "8fbf52", "76a645", "9ecb5e"), 260, 104, 26, -1.57, .45, 1.6, .62))
save("Dirt", pebbled(dabs("c9a574", ("b98f61", "d8b788", "b58a5c", "dfc194"), 120, 190, 52, .2, .5, 2.2, .55), 46, 9, 24, ("b3a594", "9c9290", "c7b69c"), "95714b", "ece0c6"))
save("Cobble", stones(150, ("b7aea2", "a89f97", "c4b9a8", "9c979a", "b3a48f"), "77706c", 5))
save("Footing", stones(46, ("8b8890", "7c7a86", "98939a", "84808a"), "5b5965", 6))
save("Rock", stones(26, ("9b9da4", "8a8e99", "abaaa9", "7f8593", "b7b4ae"), "6c7180", -9))
wall = dabs("ececec", ("dcdce0", "fbfbf8", "e2e2e4", "ffffff"), 60, 240, 84, .12, .35, 2.4, .60)      # near white: each house tints it, so bricks here are drawn as shade only
B = [(x, y, i) for x, y, c in ((210, 300, 9), (770, 820, 7)) for i, (dx, dy) in enumerate(((0, 0), (76, 0), (38, 36), (-38, 36), (114, 36), (0, 72), (76, 72), (38, -36), (112, -36))[:c]) for x, y in ((x + dx, y + dy),)]
wall = over(wall, wrap_draw([[(x - 34, y - 14), (x + 32, y - 15), (x + 34, y + 13), (x - 33, y + 14)] for x, y, i in B], 1.2), "bcb2ae", .95); wall = over(wall, wrap_draw([[(x - 30, y - 11), (x + 26, y - 12), (x + 24, y - 5), (x - 29, y - 4)] for x, y, i in B], 1.2), "dcd2cc", .8); save("Plaster", wall)
save("Smooth", dabs("efefef", ("e2e2e6", "fbfbf9"), 50, 260, 90, .1, .5, 3, .5))
save("Wood", grain("d9d9d9", "aaa6a4", "f0efec", 26, 4))
row, cl = 8, 8; yy, xx = np.mgrid[0:N, 0:N] / N; r = np.floor(yy * row); fy = yy * row - r; f = xx * cl; c = np.floor(f); fx = f - c; tone = np.array([hexa(t) for t in ("d9713f", "cf6338", "e07f49", "c65a35", "d56a3d")])[rng.integers(0, 5, (row, cl))][r.astype(int), c.astype(int)]
wave = .80 + .32 * np.sin(np.clip(fx * 1.12, 0, 1) * np.pi) ** .7; lip = 1 - .38 * np.clip((fy - .86) / .06, 0, 1); shade = 1 - .22 * np.clip((.20 - fy) / .2, 0, 1); save("Tiles", gaussian_filter(tone * (wave * lip * shade)[..., None], (1.2, 1.2, 0), mode="wrap") * (.96 + .08 * cloud(20))[..., None])
g = np.asarray(Image.open(os.path.join(OUT, "Wood.png")).convert("RGB"), float) / 217; bd = 6; n_ = np.floor(xx * bd).astype(int); fx = xx * bd - n_; off = rng.uniform(0, 1, bd)[n_]; fy = (yy * 1.0 + off) % 1; end = np.minimum(fy, 1 - fy) * N; seam = np.minimum(fx, 1 - fx) * N / bd; t = rng.uniform(.86, 1.10, (bd, 2))[n_, ((yy + off) >= 1).astype(int)]; k = np.clip((np.minimum(seam, end) - 2) / 4, 0, 1); save("Planks", hexa("c08d5c") * (g * .5 + .5) * t[..., None] * (.52 + .48 * k)[..., None])
g = np.asarray(Image.open(os.path.join(OUT, "Tiles.png")).convert("L"), float); save("TilesGrey", np.repeat((g / g.mean() * 205)[..., None], 3, -1))      # the same tiles without colour, for slate and copper roofs
