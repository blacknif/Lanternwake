# Lanternwake - Mistwood/textures.py
# Turns free CC0 photo textures (ambientCG, Poly Haven) into Mistwood's own painted ones: real shapes underneath, but
# with the photo noise brushed into clean strokes and the colours pulled to our misty palette. Every one still tiles.
#   python textures.py <folder of downloads> <out folder> [only these, comma separated]
import sys, os
import numpy as np
from PIL import Image
from scipy.ndimage import uniform_filter, gaussian_filter
from concurrent.futures import ThreadPoolExecutor
SRC, OUT = sys.argv[1:3]; os.makedirs(OUT, exist_ok=True)
def load(n, t, size=2048): im = Image.open(f"{SRC}/{n}_{t}.jpg").convert("RGB" if t in ("col", "nrm") else "L").resize((size, size), Image.LANCZOS); return np.asarray(im, np.float32) / 255
lum = lambda c: c @ np.array([.299, .587, .114], np.float32)
def brush(c, r):
    """Kuwahara filter: each point takes the calmest of four neighbouring patches, which reads as brush strokes with crisp edges."""
    k = r + 1; best = None; g = lum(c); m = uniform_filter(g, k, mode="wrap"); v = uniform_filter(g * g, k, mode="wrap") - m * m; cm = np.stack([uniform_filter(c[..., i], k, mode="wrap") for i in range(3)], -1); h = r // 2
    for dy in (-h, h):
        for dx in (-h, h):
            vv = np.roll(v, (dy, dx), (0, 1)); cc = np.roll(cm, (dy, dx), (0, 1))
            if best is None: best, out = vv, cc.copy()
            else: s = vv < best; best = np.where(s, vv, best); out[s] = cc[s]
    return out
def ramp(t, stops): x = np.linspace(0, 1, len(stops)); s = np.array(stops, np.float32) / 255; return np.stack([np.interp(t, x, s[:, i]) for i in range(3)], -1)
def make(name, src, stops, keep=0.35, r=7, flat=0.6, relief=1.0, neutral=False, gloss=1.0):
    """stops = dark, middle and light colour; keep = how much of the photo's own colour shows; flat = how much big blotches are evened out so tiling doesn't show."""
    c = load(src, "col"); hgt = load(src, "hgt"); ao = load(src, "ao"); big = np.stack([gaussian_filter(c[..., i], 170, mode="wrap") for i in range(3)], -1); c = np.clip(c * (1 - flat + flat * c.mean((0, 1)) / np.maximum(big, .02)), 0, 1)
    c = brush(brush(c, r), max(3, r // 2)); l = lum(c); lo, hi = np.percentile(l, (2, 98)); t = np.clip((l - lo) / max(hi - lo, .02), 0, 1); hh = gaussian_filter(hgt, 2, mode="wrap"); hh = np.clip((hh - np.percentile(hh, 2)) / max(np.ptp(np.percentile(hh, (2, 98))), .02), 0, 1)
    t = np.clip(.72 * t + .28 * hh, 0, 1); p = ramp(t, stops); own = c * (np.array(stops[1]) / 255).mean() / max(lum(c).mean(), .02); out = p * (1 - keep) + own * keep; out *= (.62 + .38 * np.clip(gaussian_filter(ao, 1.5, mode="wrap") * 1.05, 0, 1))[..., None]
    if neutral: g = lum(out); out = np.repeat((g / g.mean() * .72)[..., None], 3, -1)            # paint detail only: Unity and Blender tint it any colour
    Image.fromarray((np.clip(out, 0, 1) * 255).astype("u1")).save(f"{OUT}/{name}_BaseColor.jpg", quality=94)
    n = load(src, "nrm", 1024) * 2 - 1; n = brush(n * .5 + .5, 4) * 2 - 1; n[..., :2] *= relief; n /= np.linalg.norm(n, axis=-1, keepdims=True); Image.fromarray(((n * .5 + .5) * 255).round().astype("u1")).save(f"{OUT}/{name}_Normal.png")
    q = lambda a: (np.clip(a, 0, 1) * 255).astype("u1"); s = lambda a: a[::2, ::2]; rg = load(src, "rgh", 1024); Image.fromarray(np.dstack([np.zeros((1024, 1024), "u1"), q(s(ao)), q(s(hh)), q((1 - rg) * gloss)]), "RGBA").save(f"{OUT}/{name}_Mask.png")   # metal, shade, height, smoothness
    return name
J = [("Meadow", "Grass005", ((62, 84, 52), (100, 126, 70), (152, 166, 98)), .08, 9), ("Moss", "Moss002", ((46, 68, 42), (90, 116, 54), (150, 166, 80)), .08, 7), ("ForestFloor", "forrest_ground_01", ((60, 48, 38), (104, 92, 60), (146, 148, 88)), .5, 7),
     ("Path", "Ground067", ((82, 66, 54), (134, 112, 88), (186, 164, 134)), .2, 9), ("Cliff", "Rock051", ((60, 68, 72), (116, 126, 126), (182, 188, 178)), .4, 9), ("Shore", "ganges_river_pebbles", ((62, 68, 72), (124, 130, 130), (204, 204, 192)), .35, 7),
     ("Mire", "brown_mud_03", ((32, 34, 30), (72, 68, 54), (118, 112, 88)), .2, 9), ("Moor", "Ground037", ((88, 76, 48), (140, 126, 70), (188, 170, 104)), .35, 9), ("Boulder", "mossy_rock", ((58, 66, 66), (112, 122, 116), (178, 184, 168)), .45, 9),
     ("Boards", "weathered_plank_siding", ((40, 40, 40), (128, 128, 128), (220, 220, 220)), 0, 7, .8, 1.3, True), ("Battens", "white_planks_clean", ((60, 60, 60), (150, 150, 150), (220, 220, 220)), 0, 5, .8, 1.3, True), ("OldWood", "wood_planks_grey", ((62, 58, 54), (118, 112, 104), (176, 168, 154)), .2, 7), ("Shingle", "roof_slates_02", ((40, 42, 46), (88, 92, 96), (150, 154, 152)), .2, 5),
     ("Footing", "mossy_stone_wall", ((48, 54, 40), (110, 114, 104), (178, 178, 164)), .3, 7), ("BarkSpruce", "pine_bark", ((58, 50, 44), (108, 92, 78), (160, 142, 120)), .3, 7), ("BarkBirch", "Bark007", ((84, 80, 76), (196, 192, 182), (236, 232, 220)), .1, 7)]
if __name__ == "__main__":
    with ThreadPoolExecutor(3) as ex: print(*ex.map(lambda j: make(*j), [j for j in J if len(sys.argv) < 4 or j[0] in sys.argv[3].split(",")]))
    if len(sys.argv) > 3 and "BarkBirch" not in sys.argv[3]: sys.exit()
    b = np.asarray(Image.open(f"{OUT}/BarkBirch_BaseColor.jpg"), np.float32); R = np.random.default_rng(4); N = 2048; Y, X = np.mgrid[0:N, 0:N].astype(np.float32); d = np.zeros((N, N), np.float32)   # birch: dark dashes and scars across the trunk
    for i in range(210): cx, cy = R.uniform(0, N, 2); w, h = (R.uniform(30, 190), R.uniform(3, 9)) if i > 24 else (R.uniform(90, 220), R.uniform(24, 60)); u = (X - cx + N / 2) % N - N / 2; v = (Y - cy + N / 2) % N - N / 2 + 6 * np.sin(u / 23 + i); d = np.maximum(d, np.clip(1.4 - ((u / w) ** 2 + (v / h) ** 2) * 1.4, 0, 1))
    Image.fromarray((b * (1 - d[..., None] * .82) + np.array([44, 40, 38]) * d[..., None] * .82).astype("u1")).save(f"{OUT}/BarkBirch_BaseColor.jpg", quality=94)
