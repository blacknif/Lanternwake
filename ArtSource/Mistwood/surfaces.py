# Lanternwake - Mistwood/surfaces.py
# Paints full game-ready surfaces, all our own, no photos. Each one starts as a height picture (the real shape of the stone,
# board or tile), and everything else comes from it, so colour, bumps and shine always agree:
#   <Name>_BC  colour: few calm tones, with light edges and cool dark cracks painted in, so shapes read in any light
#   <Name>_N   normal map (OpenGL, as Blender and Unity both want)
#   <Name>_M   mask: R metal (on Metal) or "keep your own colour, ignore the tint" (everything else), G crevice shade, B height, A smoothness (Unity's layout)
# Every picture repeats without a seam.   python surfaces.py <output folder> <name> [<name> ...]
import sys, os
import numpy as np
from PIL import Image, ImageDraw
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter, zoom
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True); F = np.float32
rgb = lambda s: np.array([int(s[i:i + 2], 16) for i in (0, 2, 4)], F) / 255
def size(n, seed):
    global N, rng, YY, XX; N = n; rng = np.random.default_rng(seed); YY, XX = (np.mgrid[0:n, 0:n] / n).astype(F)
def step(a, lo, hi): t = np.clip((a - lo) / (hi - lo), 0, 1); return t * t * (3 - 2 * t)
def blur(a, s):
    if s < 5: return gaussian_filter(a, s, mode="wrap")
    f = np.fft.rfft2(a); y, x = np.fft.fftfreq(N)[:, None], np.fft.rfftfreq(N)[None]; return np.fft.irfft2(f * np.exp(-2 * (np.pi * s) ** 2 * (x * x + y * y)), (N, N)).astype(F)
def cloud(waves, slope=1.6, sx=1.0, sy=1.0):
    """Soft periodic noise from 0 to 1. waves = how many blobs fit across; sy = 3 makes streaks along y three times as long as wide."""
    f = np.fft.rfft2(rng.standard_normal((N, N))); y, x = np.fft.fftfreq(N)[:, None] * N * sy, np.fft.rfftfreq(N)[None] * N * sx; r = np.hypot(x, y); a = np.fft.irfft2(f * np.where(r > 0, (1 + (r / waves) ** 2) ** (-slope), 0), (N, N)).astype(F); lo, hi = np.percentile(a, (1, 99)); return np.clip((a - lo) / (hi - lo), 0, 1)
def spots(count, relax=5):
    p = rng.uniform(0, 1, (count, 2)); g = np.stack(np.meshgrid(np.arange(128), np.arange(128)), -1).reshape(-1, 2) / 128
    for _ in range(relax): i = cKDTree(p, boxsize=1).query(g)[1]; q = g - p[i]; q -= np.round(q); p = (p + np.stack([np.bincount(i, q[:, a], count) / np.maximum(np.bincount(i, minlength=count), 1) for a in (0, 1)], -1)) % 1; p[p >= 1] = 0
    return p
def grid(): m = N // 2; return np.stack(np.meshgrid((np.arange(m) + .5) / m, (np.arange(m) + .5) / m), -1).reshape(-1, 2), m
def up(a): return np.repeat(np.repeat(a, 2, 0), 2, 1)
def upsoft(a): return gaussian_filter(up(a.astype(F)), .9, mode="wrap")
def facets(count, tilt, sharp, warp=.0):
    """Rock broken into flat planes: at every point the highest of the nearby tilted slabs wins."""
    p = spots(count, 2); g, m = grid()
    if warp: w = np.stack([zoom(cloud(6), .5, order=1).ravel(), zoom(cloud(6), .5, order=1).ravel()], -1) - .5; g = (g + w * warp) % 1; g[g >= 1] = 0
    i = cKDTree(p, boxsize=1).query(g, 7)[1]; q = g[:, None] - p[i]; q -= np.round(q); s = count ** .5; t = rng.normal(0, tilt, (count, 2)); z = rng.uniform(0, .6, count); h = z[i] + (q * t[i]).sum(-1) * s - np.linalg.norm(q, axis=-1) * s * sharp; k = h.argmax(1); h = h.max(1).reshape(m, m); lo, hi = np.percentile(h, (.5, 99.5)); return upsoft(np.clip((h - lo) / (hi - lo), 0, 1)), up(i[np.arange(len(k)), k].reshape(m, m)), t
def cells(count, relax=6, aspect=1.0):
    """Stones side by side: distance to the joint (in stone widths), and which stone each spot belongs to."""
    p = spots(count, relax); g, m = grid(); d, i = cKDTree(p, boxsize=1).query(g, 2); a, b = p[i[:, 0]], p[i[:, 1]]; ab = b - a; ab -= np.round(ab); q = g - a; q -= np.round(q); e = (np.linalg.norm(ab, axis=1) / 2 - (q * ab).sum(1) / np.maximum(np.linalg.norm(ab, axis=1), 1e-6)) * count ** .5; return upsoft(e.reshape(m, m)), up(i[:, 0].reshape(m, m)), q.reshape(m, m, 2) * count ** .5
def polys(shapes, soft=1.0):
    im = Image.new("L", (N, N)); d = ImageDraw.Draw(im)
    for q in shapes:
        q = np.asarray(q) * N
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                p = q + (ox, oy)
                if p[:, 0].max() > 0 and p[:, 0].min() < N and p[:, 1].max() > 0 and p[:, 1].min() < N: d.polygon([tuple(v) for v in p], fill=255)
    return blur(np.asarray(im, F) / 255, soft * N / 1024)
def dabs(count, long, wide, angle, spread):
    """Brush strokes as a mask: pointed at both ends, fat in the middle."""
    P = []
    for _ in range(count): c = rng.uniform(0, 1, 2); a = angle + rng.normal(0, spread); u = np.array([np.cos(a), np.sin(a)]); v = np.array([-u[1], u[0]]); l, w = long * rng.uniform(.6, 1.4), wide * rng.uniform(.6, 1.3); P.append([c - u * l / 2, c - u * l * .15 + v * w / 2, c + u * l * .2 + v * w * .45, c + u * l / 2, c + u * l * .15 - v * w / 2, c - u * l * .2 - v * w * .45])
    return P
def oval(x, y, a, b, turn=0, n=12, rough=.12): t = np.arange(n) * 2 * np.pi / n; r = 1 + rng.uniform(-rough, rough, n); u, v = np.cos(t) * a * r, np.sin(t) * b * r; return np.stack([x + u * np.cos(turn) - v * np.sin(turn), y + u * np.sin(turn) + v * np.cos(turn)], -1)
def line1d(waves, u):      # stripes that repeat across the picture, read at a bent position
    f = np.fft.rfft(rng.standard_normal(4096)); k = np.arange(len(f)); a = np.fft.irfft(f * np.exp(-(k / waves) ** 2) * (k > 0), 4096); a = (a - a.min()) / (a.max() - a.min()); return np.interp((u % 1) * 4096, np.arange(4097), np.append(a, a[0])).astype(F)
def mixc(a, b, t): return a + (b - a) * t[..., None]
def finish(name, colour, h, depth, rough, metal=0.0, grit=0.0, crack=1.0, edge=.30, cool="5c587c", wide=1.0, own=None):
    """Turns the height into the other maps, and paints its cracks and edges into the colour."""
    h = h.astype(F); k = N / 1024; ao = sum(np.clip(blur(h, s * k) - h, 0, 1) * g for s, g in ((4, 1.5), (14 * wide, 1.5), (44 * wide, 1.1))); ao = np.clip(1 - ao * crack * 1.7, 0, 1); rim = np.clip((h - blur(h, 5 * k)) * 7, 0, 1); rim = blur(rim, 1.2 * k)
    colour = colour * (rgb(cool) * .75 + (1 - rgb(cool) * .75) * step(ao, .05, .92)[..., None]); colour = colour * (1 + rim[..., None] * edge * np.array([1.05, 1.0, .88], F))
    f = h + (cloud(260, 1.2) - .5) * grit if grit else h; d = depth * N / 2; gx = (np.roll(f, -1, 1) - np.roll(f, 1, 1)) * d; gy = (np.roll(f, -1, 0) - np.roll(f, 1, 0)) * d; n = np.stack([-gx, gy, np.ones_like(gx)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
    smooth = np.clip(1 - rough + rim * .10 - (1 - ao) * .12, 0, 1); one = np.ones((N, N), F); m = np.stack([one * metal if own is None else np.clip(own, 0, 1), ao, (h - h.min()) / max(1e-6, float(h.max() - h.min())), smooth * one], -1)
    out = lambda a, e: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).save(os.path.join(OUT, name + e + ".png")); out(colour, "_BC"); out(n * .5 + .5, "_N"); out(m, "_M"); print("painted", name, "average", (np.clip(colour, 0, 1).mean((0, 1)) * 255).astype(int), flush=True)

def rock():
    size(2048, 11); a, i, t = facets(20, .75, .62, .05); b, j, _ = facets(110, .55, .60, .04); c, _, _ = facets(700, .5, .6); h = a * .66 + b * .26 + c * .08; lit = -(np.roll(blur(h, 5), -6, 0) - np.roll(blur(h, 5), 6, 0)) * 9 - (np.roll(blur(h, 5), -6, 1) - np.roll(blur(h, 5), 6, 1)) * 5; tone = np.clip(.5 + lit * .95 + (rng.uniform(-.10, .10, 700)[i % 700]) + (rng.uniform(-.07, .07, 700)[j % 700]) + (cloud(5) - .5) * .30, 0, 1)
    c_ = mixc(mixc(np.broadcast_to(rgb("767a88"), (N, N, 3)), rgb("989a9f"), step(tone, .20, .46)), rgb("bbb8ae"), step(tone, .58, .82)); c_ = mixc(c_, rgb("9a9184"), step(cloud(4), .62, .86) * .45); crack = []
    for _ in range(9):
        p = rng.uniform(0, 1, 2); g = rng.uniform(0, 6.28); Q = [p]
        for _ in range(9): g += rng.normal(0, .5); p = p + np.array([np.cos(g), np.sin(g)]) * rng.uniform(.015, .045); Q.append(p)
        Q = np.array(Q); w = np.linspace(.0042, .0006, len(Q))[:, None]; crack.append(np.concatenate([Q + (0, 1) * w, (Q - (0, 1) * w)[::-1]]))
    h = h - polys(crack, .8) * .10; finish("Rock", c_, h, .085, .84, grit=.05, edge=.34)
def footing(name="Footing", count=44, tones=("8f8d92", "81808a", "a09b97", "8b8892", "a8a39a"), gap=.075, depth=.055, seed=12, mortar="8a858a", rough=.82):
    size(2048, seed); e, i, q = cells(count); b, _, _ = facets(count * 7, .5, .6, .03); dome = step(e + (cloud(14, 2.2) - .5) * .05, gap * .35, gap + .22); tilt = rng.normal(0, .16, (count, 2)); qq = upsoft(q[..., 0]), upsoft(q[..., 1]); h = dome * (.62 + (qq[0] * tilt[i, 0] + qq[1] * tilt[i, 1]) * .8 + rng.uniform(-.08, .10, count)[i] + b * .22) + (1 - dome) * (.20 + cloud(60) * .10); c_ = np.array([rgb(t) for t in tones])[rng.integers(0, len(tones), count)][i]; c_ = c_ * (.93 + .16 * step(b, .35, .75) + .10 * (cloud(9) - .5))[..., None] * (1 - .16 * np.clip(qq[1], -.5, .5))[..., None]; m = step(e + (cloud(14, 2.2) - .5) * .03, gap * .45, gap * 1.05); finish(name, mixc(rgb(mortar) * (.9 + .2 * cloud(40))[..., None], c_, m), h, depth, rough + (1 - m) * .1, grit=.06, edge=.30, crack=.68, cool="6a6684")
def brick():
    size(2048, 14); R, C = 14, 6; r = np.floor(YY * R).astype(int); x = XX * C + (r % 2) * .5; c = np.floor(x).astype(int) % C; fx, fy = x - np.floor(x), YY * R - r; wob = (cloud(40) - .5) * .05; e = np.minimum(np.minimum(fx, 1 - fx) * 2.35, np.minimum(fy, 1 - fy)) + wob; m = step(e, .055, .12); k = rng.integers(0, 6, (R, C))[r, c]; tone = np.array([rgb(t) for t in ("a9543f", "9c4a3a", "b8624a", "93493f", "b06a52", "a04f43")])[k]; b, _, _ = facets(500, .4, .5, .03); h = m * (.66 + rng.uniform(-.12, .12, (R, C))[r, c] + b * .2) + (1 - m) * (.12 + .1 * cloud(80)); finish("Brick", mixc(rgb("b3a79c") * (.9 + .2 * cloud(60))[..., None], tone * (.92 + .16 * step(b, .3, .7) + .12 * (cloud(6) - .5))[..., None], m), h, .030, .84, grit=.07, edge=.26)
def plaster():
    """Lime wash: near white, because each house tints it. Broad, quiet brush patches and a soft trowel feel, nothing that
    reads as a mark: the same 3 m repeats over a whole street, so one bold chip would show twenty times."""
    size(2048, 15); s1, s2, s3 = polys(dabs(70, .30, .110, .12, .45), 9), polys(dabs(70, .26, .095, .1, .5), 9), polys(dabs(50, .22, .08, .2, .6), 7); h = .52 + (s1 - .5) * .10 + (s2 - .5) * .08 + (cloud(7) - .5) * .16 + (cloud(50) - .5) * .06
    c_ = np.ones((N, N, 3), F) * rgb("ebeae8"); c_ = mixc(c_, rgb("dfdee2"), s1 * .38); c_ = mixc(c_, rgb("f6f4ef"), s2 * .45); c_ = mixc(c_, rgb("fbf8f1"), s3 * .30); finish("Plaster", c_, h, .010, .88, grit=.04, crack=.18, edge=.07, cool="8d8aa0")
def wood_field(waves=17, knots=5, wave=.020):
    """Grain that flows along y and parts round knots. Returns broad tones, fine lines and the knots."""
    u = XX + (cloud(3, 2.2, sy=2.6) - .5) * wave * 3 + (cloud(8, 2.2, sy=3) - .5) * wave * .6; kn = np.zeros((N, N), F)
    for _ in range(knots): x0, y0, r = *rng.uniform(0, 1, 2), rng.uniform(.016, .030); dx, dy = (u - x0 + .5) % 1 - .5, (YY - y0 + .5) % 1 - .5; u = u + np.tanh(dx / (r * .35)) * -r * 1.35 * np.exp(-(dx / (r * 3.4)) ** 2 - (dy / (r * 3.2)) ** 2); kn = np.maximum(kn, 1 - np.hypot(dx / r, dy / (r * 1.5)))
    fade = cloud(8, 1.8, sy=4); return line1d(waves, u) * .72 + line1d(waves * 2.4, u) * .28, line1d(waves * 6, u) * (.5 + .5 * fade), kn, u
def wood_colour(a, f, kn, dark, mid, light): c_ = mixc(np.broadcast_to(rgb(dark), (N, N, 3)), rgb(mid), step(a, .30, .43)); c_ = mixc(c_, rgb(light), step(a, .60, .70)); c_ = c_ * (1 - .13 * step(f, .60, .82))[..., None]; r = np.abs(np.sin(np.clip(kn, 0, 1) * 8)); return mixc(c_, rgb(dark) * .80 * (.8 + .3 * r)[..., None], step(kn, 0, .12))
def bark():
    """Old bark, painted: long plates that part and join again, in warm grey-brown, with soft brown furrows (never black lines)."""
    size(2048, 18); a = np.abs(cloud(16, 2.1, sy=6) - .5) * 2; b = np.abs(cloud(34, 1.9, sy=5) - .5) * 2; h = step(a, .0, .34) * .74 + step(b, .0, .40) * .26; chip = cloud(20, 1.9, sy=1.6); h = np.clip(h * (.86 + .14 * step(chip, .40, .52)), 0, 1); fine = cloud(70, 1.5, sy=7); t = cloud(6, 1.7, sy=2)
    c_ = mixc(np.broadcast_to(rgb("705a4e"), (N, N, 3)), rgb("947c6c"), step(h, .15, .50)); c_ = mixc(c_, rgb("ab9584"), step(h + (chip - .5) * .22, .62, .80)); c_ = mixc(c_, rgb("bdaa96"), step(h + (t - .5) * .5, .86, 1.05) * .8); c_ = mixc(c_, rgb("9c9a80"), step(cloud(5, 1.8), .62, .88) * .40); c_ = c_ * (.93 + .14 * fine)[..., None]
    finish("Bark", c_, blur(h, 2.2) * .9 + fine * .08, .024, .92, grit=.04, edge=.14, crack=.16, cool="6a5450")
def tiles(grey=False):
    size(2048, 19); R = C = 8; r = np.floor(YY * R).astype(int); fy = YY * R - r; jx = rng.uniform(-.05, .05, (R,))[r]; x = XX * C + jx; c = np.floor(x).astype(int) % C; fx = x - np.floor(x); drop = rng.uniform(-.05, .05, (R, C))[r, c]; roll = np.sin(np.clip(fx * 1.10, 0, 1) * np.pi) ** .75; lip = step(fy + drop * .4 + (cloud(50) - .5) * .02, .955, .985); h = (roll * .55 + fy * .30 + .10 + drop) * (1 - lip) + lip * (np.roll(roll, -N // R, 0) * .55 + .02) * .75; h = blur(h, 1.6); tone = np.array([rgb(t) for t in (("b8b8bb", "a9aab1", "c3c1bd", "9d9fa9", "b1afb0") if grey else ("c8683f", "bb5a38", "d2774b", "ad5338", "c4704a"))])[rng.integers(0, 5, (R, C))][r, c]; tone = tone * (.90 + .16 * step(roll, .35, .8) + .12 * (cloud(5) - .5) - .10 * step(.22 - fy, 0, .2))[..., None]; tone = mixc(tone, rgb("8f8f78" if not grey else "9aa39a"), step(cloud(11), .72, .9) * .35); finish("TilesGrey" if grey else "Tiles", tone, h, .050, .70, grit=.03, edge=.30, crack=.85)
def shingle():
    """Split-wood roof: rows of uneven shakes, each thicker at its lower end."""
    size(2048, 20); a, f, kn, u = wood_field(30, 0, .012); R = 7; r = np.floor(YY * R).astype(int); h = np.zeros((N, N), F); c_ = np.zeros((N, N, 3), F); T_ = [rgb(t) for t in ("a7a19a", "98928e", "b6afa4", "8d8987", "aca294")]
    for j in range(R):
        cuts = np.cumsum(rng.uniform(.6, 1.4, 9)); cuts = np.concatenate([[0], cuts / cuts[-1]]) ; sh = rng.uniform(0, 1); x = (XX + sh) % 1; k = np.clip(np.searchsorted(cuts, x, side="right") - 1, 0, 8); fx = x - cuts[k]; w = cuts[k + 1] - cuts[k]; e = np.minimum(fx, w - fx) * N; end = rng.uniform(-.10, .06, 9)[k]; fy = YY * R - j; mine = (fy >= 0) & (fy < 1 + end) if j < R - 1 else (fy >= 0); mine2 = (YY * R + R - j if j == R - 1 else fy + 99); inside = ((fy >= 0) & (fy < 1.0 + end)) | ((j == R - 1) & (YY * R + 1 < 1.0 + end)); g = np.where(fy >= 0, fy, YY * R + 1); z = (.18 + g * .52 + rng.uniform(-.06, .06, 9)[k]) * step(e, 1, 7); z = np.where(inside, z + .10 * step(a, .25, .7), -1); win = z > (h if j else -2); tone = np.array(T_)[rng.integers(0, 5, 9)][k] * (.88 + .20 * step(a, .3, .6) - .12 * step(f, .6, .85))[..., None]; win = inside & ((z > h) | (g < .5)) if j else inside; h = np.where(inside, np.maximum(z, 0) * step(e, 1, 7), h); c_ = np.where(inside[..., None], tone, c_)
    finish("Shingle", c_, blur(h, 1.2), .050, .86, grit=.05, edge=.28, crack=.9)
def cloth(): size(1024, 21); K = 120; s = lambda v: np.abs(np.sin(v * K * np.pi)); odd = ((np.floor(XX * K) + np.floor(YY * K)) % 2) > 0; h = np.where(odd, s(XX) * .6 + s(YY) * .4, s(YY) * .6 + s(XX) * .4) * .5 + .3 * cloud(5); c_ = np.ones((N, N, 3), F) * rgb("e9e7e6") * (.93 + .10 * cloud(4) + .05 * blur(h, 1))[..., None]; finish("Cloth", c_, h, .0016, .95, crack=.18, edge=.05, cool="7b7494")
def smooth(): size(1024, 22); a, b = polys(dabs(60, .25, .085, .1, .6), 3), polys(dabs(60, .22, .07, .2, .6), 3); c_ = np.ones((N, N, 3), F) * rgb("ebeaea"); c_ = mixc(c_, rgb("e2e1e4"), a * .28); c_ = mixc(c_, rgb("f4f2ef"), b * .32); finish("Smooth", c_, .5 + (a - b) * .12 + (cloud(8) - .5) * .2, .006, .62, grit=.05, crack=.4, edge=.06, cool="8a86a0")
def metal(): size(1024, 23); b, _, _ = facets(260, .35, .35, .02); w = cloud(9); c_ = np.ones((N, N, 3), F) * rgb("dddcdc") * (.86 + .16 * b + .10 * (w - .5))[..., None]; c_ = mixc(c_, rgb("b39a86"), step(cloud(7), .70, .92) * .4); finish("Metal", c_, .4 + b * .35 + (cloud(30) - .5) * .1, .010, .40 + .28 * step(w, .4, .8), metal=.75, grit=.05, crack=.6, edge=.24)
def grass():
    size(2048, 24); L = [polys(dabs(900, .085, .016, -1.57, .55), .9) for _ in range(5)]; T_ = ("7d9a56", "8fab5f", "72904f", "a2b96c", "879f58"); c_ = np.ones((N, N, 3), F) * rgb("7a9654"); h = np.zeros((N, N), F) + .25
    for q, t, z in zip(L, T_, (.35, .55, .42, .85, .65)): c_ = mixc(c_, rgb(t), q * .7); h = h * (1 - q) + q * z
    c_ = c_ * (.92 + .16 * cloud(4))[..., None]; finish("Grass", c_, blur(h, 1.5), .030, .88, grit=.05, edge=.14, cool="5f7f62", crack=.55)
def dirt():
    size(2048, 25); b = cloud(12, 1.4); s = polys(dabs(140, .20, .05, .15, .5), 2.5); h = .30 + b * .30 + s * .06 + cloud(60) * .08; c_ = mixc(np.broadcast_to(rgb("99806a"), (N, N, 3)), rgb("b39a7e"), step(b, .32, .58)); c_ = mixc(c_, rgb("c7b092"), step(b, .66, .86) * .8); c_ = mixc(c_, rgb("a68c72"), s * .35); P = [(*rng.uniform(0, 1, 2), .0045 + .017 * rng.uniform(0, 1) ** 3, rng.uniform(0, 3), int(rng.integers(4))) for _ in range(230)]
    for j, t in enumerate(("a39c96", "8f8b90", "b8ad9e", "9a9088")): m = polys([oval(x, y, r, r * .74, a, 9, .16) for x, y, r, a, k in P if k == j], .8); c_ = mixc(c_, rgb(t), m); h = np.maximum(h, m * (.55 + .35 * blur(m, 7)))
    lf = polys([oval(*rng.uniform(0, 1, 2), .011, .0042, rng.uniform(0, 6), 8, .1) for _ in range(46)], .6); c_ = mixc(c_, rgb("a8763f"), lf * .75); finish("Dirt", c_, h, .034, .92, grit=.08, edge=.22, cool="6a5a68")
def sand():
    """Pale beach sand, painted: soft wind ripples that swell and fade, three calm tones, a few pebbles and shells."""
    size(2048, 41); bend = cloud(2, 2.6) * .085 + cloud(6, 2.4) * .030; u = YY * 17 + XX * 2 + (bend - .05) * 17; f = u - np.floor(u); wave = np.where(f < .68, step(f, 0, .68), 1 - step(f, .68, 1)); here = step(cloud(4, 2.2), .30, .66); wave = blur(wave.astype(F), 3) * here
    b = cloud(7, 1.8); h = .35 + wave * .26 + b * .16 + cloud(120, 1.3) * .035; c_ = mixc(np.broadcast_to(rgb("dcc49c"), (N, N, 3)), rgb("e9d5b0"), step(b, .34, .56)); c_ = mixc(c_, rgb("f2e3c4"), step(b, .66, .82) * .7)
    c_ = mixc(c_, rgb("cdb088"), here * step(f, .70, .82) * (1 - step(f, .93, 1)) * .42); c_ = mixc(c_, rgb("f7ebd0"), here * step(f, .46, .62) * (1 - step(f, .66, .72)) * .6)      # the shaded and the sunny side of each ripple
    P = [(*rng.uniform(0, 1, 2), .0030 + .0085 * rng.uniform(0, 1) ** 3, rng.uniform(0, 3), int(rng.integers(4))) for _ in range(120)]
    for j, t in enumerate(("b7a996", "a39a94", "f6efe4", "e3b9a0")): m = polys([oval(x, y, r, r * .72, a, 10, .12) for x, y, r, a, k in P if k == j], .8); c_ = mixc(c_, rgb(t), m); h = np.maximum(h, m * (.62 + .30 * blur(m, 6)))
    finish("Sand", c_, h, .022, .90, grit=.05, edge=.14, cool="8a7480", crack=.6)
def moss():
    """Moss of its own (it was the grass picture until 25 Dec): soft round cushions grown into each other, each made of tiny star-shaped tips,
    dark and damp in the seams, yellow-green on the crowns, with a few rust-coloured spore stalks."""
    size(2048, 47); e, i, _ = cells(46, 4); e2, i2, _ = cells(210, 4); w = cloud(5, 1.8); dome = np.sqrt(np.clip(step(e + (cloud(26) - .5) * .10, -.16, .40), 0, 1)); small = np.sqrt(np.clip(step(e2, -.12, .42), 0, 1)); tips, t_id, q = cells(15000, 0); a = np.arctan2(q[..., 1], q[..., 0]); a = np.repeat(np.repeat(a, 2, 0), 2, 1); r = np.repeat(np.repeat(np.linalg.norm(q, axis=-1), 2, 0), 2, 1); turn = rng.uniform(0, 6.28, 15000)[t_id % 15000]
    star = np.clip(1 - r * 1.55 + .30 * np.cos(a * 6 + turn), 0, 1); star = blur(star.astype(F), .8); high = dome * .52 + small * .26 + w * .10; h = high + star * .16 * (.5 + .5 * dome)
    tone = rng.uniform(-.09, .09, 46)[i % 46] + rng.uniform(-.05, .05, 210)[i2 % 210]; v = high + blur(tone.astype(F), 9) + (star - .3) * .16; c_ = mixc(np.broadcast_to(rgb("3c5636"), (N, N, 3)), rgb("587a3d"), step(v, .22, .46)); c_ = mixc(c_, rgb("7d9a48"), step(v, .50, .68) * .9); c_ = mixc(c_, rgb("a9ba5c"), step(v, .72, .90) * .8); c_ = mixc(c_, rgb("cfd486"), step(star, .55, .9) * step(high, .55, .85) * .55)
    s = polys([oval(*rng.uniform(0, 1, 2), .0032, .0016, rng.uniform(0, 6), 7, .1) for _ in range(150)], .5); c_ = mixc(c_, rgb("b0703f"), s * .8 * step(dome, .3, .7)); finish("Moss", c_, blur(h.astype(F), .8), .046, .94, grit=.04, edge=.12, cool="4c6a58", crack=.34)
ALL = dict(Rock=rock, Footing=footing, Brick=brick, Plaster=plaster, Bark=bark, Tiles=tiles, TilesGrey=lambda: tiles(True), Shingle=shingle, Cloth=cloth, Smooth=smooth, Metal=metal, Grass=grass, Dirt=dirt, Sand=sand, Moss=moss)
for f_ in ("woods.py", "sheets.py", "timbers.py", "walls.py", "laid.py"):      # more surfaces, same helpers
    p_ = os.path.join(os.path.dirname(os.path.abspath(__file__)), f_)
    if os.path.exists(p_): exec(compile(open(p_, encoding="utf-8").read(), p_, "exec"))
for n in sys.argv[2:] or ALL: ALL[n]()
