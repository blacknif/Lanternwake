# Lanternwake - make_harpoon_rope.py
# The Harpoon Gun's shot rope: a tileable colour + normal texture drawn with the same recipe (and colours) as the hemp line
# on its reel (hemp() in build_harpoongun.py). Across = along the rope, 4 turns of its twist (7.6 cm); up = once round it.
#   python make_harpoon_rope.py "<Unity project>/Assets/Art/Items/Weapons"
import sys, os
import numpy as np
from PIL import Image
out = sys.argv[1]
W, H, LAY, TURNS, R = 1024, 256, 0.0190, 4, 0.0030
u, v = np.meshgrid((np.arange(W) + 0.5) / W, 1 - (np.arange(H) + 0.5) / H)       # image rows run down, the texture's v runs up
rng = np.random.default_rng(7)

def noise(fu, fv, skew):
    """Smooth noise that repeats in both directions: fu / fv lumps along and round, leaning by skew whole turns so it follows the strands."""
    g = rng.random((fv, fu)); x = u * fu; y = ((v + skew * u) % 1) * fv
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int); s = lambda t: t * t * (3 - 2 * t); fx, fy = s(x - x0), s(y - y0)
    c = lambda i, j: g[(y0 + j) % fv, (x0 + i) % fu]
    return (c(0, 0) * (1 - fx) + c(1, 0) * fx) * (1 - fy) + (c(0, 1) * (1 - fx) + c(1, 1) * fx) * fy

turn = v * 3 + u * TURNS * 3                                                       # counts strands
dome = np.sin((turn % 1) * np.pi)                                                   # 0 in the groove, 1 on a strand's back
yarn = 0.5 + 0.62 * (0.65 * noise(32, 27, TURNS) + 0.35 * noise(70, 54, TURNS) - 0.5)
stops = np.array([(0.270, 0.165, 0.074), (0.430, 0.292, 0.142), (0.590, 0.440, 0.245)])
col = np.stack([np.interp(yarn, (0.30, 0.50, 0.70), stops[:, i]) for i in range(3)], -1)
dark = np.clip((0.52 - dome) / 0.42, 0, 1)[..., None] * 0.85
col = col * (1 - dark) + np.array((0.105, 0.056, 0.024)) * dark
srgb = np.where(col <= 0.0031308, col * 12.92, 1.055 * col ** (1 / 2.4) - 0.055)
Image.fromarray((srgb * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, "HarpoonRope_BaseColor.png"))
high = np.clip(dome / 0.95, 0, 1) * 0.00050 + yarn * 0.00018                         # metres
du = (np.roll(high, -1, 1) - np.roll(high, 1, 1)) / (2 * LAY * TURNS / W)
dv = (np.roll(high, 1, 0) - np.roll(high, -1, 0)) / (2 * 2 * np.pi * R / H)
n = np.stack([-du, -dv, np.ones_like(du)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
Image.fromarray(((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, "HarpoonRope_Normal.png"))
