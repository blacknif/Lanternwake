# Lanternwake - lut.py: makes three 32-step colour looks (Unity's strip layout, 1024 x 32) and shows each on game pictures.
import sys, os, numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import map_coordinates
out, pics = sys.argv[1], sys.argv[2:]
N = 32; b, g, r = np.meshgrid(*[np.linspace(0, 1, N)] * 3, indexing='ij'); C = np.stack([r, g, b], -1)      # [b][g][r]
lum = lambda c: (c * (.2126, .7152, .0722)).sum(-1, keepdims=True); mix = lambda a, b, t: a + (b - a) * t; sat = lambda c, s: lum(c) + (c - lum(c)) * s
hexa = lambda s: np.array([int(s[i:i + 2], 16) / 255 for i in (0, 2, 4)]); curve = lambda c, k: c + k * (c - .5) * c * (1 - c) * 4      # k > 0: more contrast, ends stay put
def tone(c, dark, light, a):      # shadows lean to one colour, highlights to another, brightness kept
    l = lum(c); t = dark * (1 - l) + light * l; t = t / np.maximum(lum(t), 1e-4); return mix(c, c * t, a)
def lantern(c): return tone(sat(curve(c, .22), 1.06), hexa("5f86a0"), hexa("ffe2b4"), .42)      # teal shade, lamp-gold light
def nordic(c): return mix(tone(sat(curve(c, .10), .84), hexa("6c86b0"), hexa("e8eef2"), .38), np.full(3, .52), .045)      # cool, quiet, a little faded
def story(c): c = sat(curve(c, .12), 1.20); return tone(c, hexa("8a7cb4"), hexa("fff0d2"), .30) * .965 + .030      # bright picture book, plum shade
LOOKS = dict(now=None, A_lantern=lantern, B_nordic=nordic, C_storybook=story); ims = [Image.open(p).convert("RGB").resize((640, 360), Image.LANCZOS) for p in pics]; sheet = Image.new("RGB", (640 * len(LOOKS), 360 * len(ims)))
for j, (n, f) in enumerate(LOOKS.items()):
    if f: L = np.clip(f(C), 0, 1); Image.fromarray((L.transpose(1, 0, 2, 3)[::-1].reshape(N, N * N, 3) * 255).round().astype("u1")).save(os.path.join(out, "LUT_%s.png" % n))      # green runs up, as Unity wants it
    for i, im in enumerate(ims):
        a = np.asarray(im) / 255.0
        if f: q = a.reshape(-1, 3).T[::-1] * (N - 1); a = np.stack([map_coordinates(L[..., k], q, order=1) for k in range(3)], -1).reshape(a.shape)
        im2 = Image.fromarray((a * 255).round().astype("u1")); d = ImageDraw.Draw(im2); d.rectangle((0, 0, 118, 20), fill=(20, 20, 26)); d.text((6, 4), n, fill=(255, 255, 255)); sheet.paste(im2, (j * 640, i * 360))
sheet.save(os.path.join(out, "LUT_options.jpg"), quality=88)
