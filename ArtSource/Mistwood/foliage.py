# Lanternwake - Mistwood/foliage.py
# Paints one sheet with every leaf and blade in Mistwood: spruce boughs, birch sprays, hanging lichen, ferns, bilberry,
# heather and grasses. Few, broad strokes, dark at the root and pale at the tip, so they read clean from far away.
#   python foliage.py <out folder>     -> Foliage_BaseColor.png (with cut-out) and foliage.json (where each plant is)
import sys, json, math, random
from PIL import Image, ImageDraw, ImageFilter
OUT = sys.argv[1]; Q = 2; SIZE = 2048; random.seed(11)
CELLS = {"Bough1": (0, 0, 1024, 512), "Bough2": (1024, 0, 2048, 512), "Birch1": (0, 512, 768, 1280), "Birch2": (768, 512, 1536, 1280), "Lichen": (1536, 512, 2048, 1280), "Fern": (0, 1280, 1024, 1664), "Bilberry": (1024, 1280, 1536, 1792), "Heather": (1536, 1280, 2048, 1792), "Grass": (0, 1664, 512, 2048), "Tall": (512, 1664, 1024, 2048), "Flowers": (1024, 1792, 1536, 2048), "Sedge": (1536, 1792, 2048, 2048)}
col = Image.new("RGB", (SIZE * Q, SIZE * Q), (66, 88, 56)); alp = Image.new("L", col.size, 0); C, A = ImageDraw.Draw(col), ImageDraw.Draw(alp)
mix = lambda a, b, t: tuple(int(x + (y - x) * max(0, min(1, t))) for x, y in zip(a, b)); jit = lambda c, k=9: tuple(max(0, min(255, int(v + d))) for d in [random.uniform(-k, k)] for v in c)
class Cell:
    def __init__(s, n): s.x0, s.y0, s.x1, s.y1 = (v * Q for v in CELLS[n]); s.w, s.h = s.x1 - s.x0, s.y1 - s.y0; C.rectangle((s.x0, s.y0, s.x1, s.y1), fill=BACK.get(n, (66, 88, 56)))
    def at(s, u, v): return s.x0 + u * s.w, s.y0 + (1 - v) * s.h                   # u along, v up, both 0 to 1
    def poly(s, p, c): p = [(max(s.x0 + 6, min(s.x1 - 6, x)), max(s.y0 + 6, min(s.y1 - 6, y))) for x, y in p]; C.polygon(p, fill=c); A.polygon(p, fill=255)
    def blade(s, a, b, w, c, c2=None, bend=0.0, n=5):
        """A tapering stroke from a to b, changing from colour c to c2."""
        dx, dy = b[0] - a[0], b[1] - a[1]; l = math.hypot(dx, dy) or 1; nx, ny = -dy / l, dx / l; P = [(a[0] + dx * t + nx * bend * l * math.sin(t * math.pi / 2) ** 2, a[1] + dy * t + ny * bend * l * math.sin(t * math.pi / 2) ** 2) for t in (i / n for i in range(n + 1))]
        for i in range(n):
            w0, w1 = (w * (1 - (i + j) / n) ** 0.7 / 2 for j in (0, 1)); p, q = P[i], P[i + 1]; s.poly([(p[0] - nx * w0, p[1] - ny * w0), (p[0] + nx * w0, p[1] + ny * w0), (q[0] + nx * w1, q[1] + ny * w1), (q[0] - nx * w1, q[1] - ny * w1)], mix(c, c2 or c, i / n))
        return P[-1]
    def leaf(s, x, y, a, l, w, c): d, n = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a)); q = lambda t, k: (x + d[0] * l * t + n[0] * w * k, y + d[1] * l * t + n[1] * w * k); s.poly([q(0, 0), q(.3, .5), q(.62, .42), q(1, 0), q(.62, -.42), q(.3, -.5)], c); s.poly([q(0, 0), q(.3, .5), q(.62, .42), q(1, 0)], mix(c, (225, 230, 160), .13))
BACK = {"Birch1": (98, 118, 58), "Birch2": (98, 118, 58), "Lichen": (150, 164, 128), "Heather": (120, 78, 104), "Fern": (88, 116, 56), "Tall": (128, 128, 76), "Sedge": (120, 116, 66)}
DEEP, MID, TIP = (30, 52, 42), (56, 88, 62), (128, 156, 96)
for name, seed in (("Bough1", 1), ("Bough2", 2)):      # a drooping spruce bough: the stem on the left, twigs hanging off both sides
    random.seed(seed); k = Cell(name); stem = lambda t: k.at(.01 + .95 * t, .53 + .06 * math.sin(t * 2.6 + seed)); twigs = []
    for i in range(27):
        for s in (1, -1): t = .03 + .93 * (i + random.uniform(0, .5)) / 27; l = k.h * (.47 * min(1, .5 + t * 2.4) * (1 - t) ** .62 + .055) * random.uniform(.82, 1.08); twigs.append((t, s, l))
    twigs.sort(key=lambda w: -w[2])
    for t, s, l in twigs:
        a = s * math.radians(random.uniform(46, 62) - 26 * t); o = stem(t); d = (math.cos(a), math.sin(a)); m = max(4, int(l / (Q * 6.5))); C.line([o, (o[0] + d[0] * l * .9, o[1] + d[1] * l * .9)], fill=(74, 62, 48), width=Q * 4); A.line([o, (o[0] + d[0] * l * .9, o[1] + d[1] * l * .9)], fill=255, width=Q * 4)
        for j in range(m + 1):
            f = j / m; p = (o[0] + d[0] * l * f * .92, o[1] + d[1] * l * f * .92)
            for z in (1, -1, 0) if j == m else (1, -1): b = a + z * math.radians(random.uniform(30, 44)); r = Q * random.uniform(25, 34) * (1 - .3 * f); c = mix(DEEP, MID, .25 + .6 * f + .2 * t); k.blade(p, (p[0] + math.cos(b) * r, p[1] + math.sin(b) * r), Q * 8.5, jit(c, 8), jit(mix(MID, TIP, .1 + .75 * f * (.5 + .5 * t)), 10), n=2)
    for i in range(70):
        t = i / 69; p = stem(t)
        for z in (1, -1): b = z * math.radians(random.uniform(24, 40)); r = Q * random.uniform(20, 28); k.blade(p, (p[0] + math.cos(b) * r, p[1] + math.sin(b) * r), Q * 8, jit(MID, 8), jit(mix(MID, TIP, .3 + .5 * t), 9), n=2)
for name, seed in (("Birch1", 5), ("Birch2", 6)):      # a leafy spray, round and airy
    random.seed(seed); k = Cell(name); o = k.at(.5, .02); L = []
    for i in range(17):
        a = math.radians(-90 + (i - 8) * 10.5 + random.uniform(-4, 4)); r = k.h * random.uniform(.55, .93) * (1 - abs(i - 8) * .035); e = (o[0] + math.cos(a) * r * .8, o[1] + math.sin(a) * r); k.blade(o, e, Q * 8, (92, 74, 56), (112, 92, 66), random.uniform(-.1, .1))
        for j in range(24): f = random.uniform(.22, 1.0); L.append((o[0] + (e[0] - o[0]) * f + random.uniform(-26, 26) * Q, o[1] + (e[1] - o[1]) * f + random.uniform(-22, 22) * Q, a + random.uniform(-1.3, 1.3)))
    L.sort(key=lambda p: -p[1])
    for i, (x, y, a) in enumerate(L): f = i / len(L); k.leaf(x, y, a, Q * random.uniform(34, 50), Q * random.uniform(26, 36), jit(mix((70, 92, 50), (164, 172, 82), f * .75 + random.uniform(-.1, .22)), 8))
random.seed(7); k = Cell("Lichen")                     # old man's beard, hanging from the top edge
for i in range(120): u = min(.94, max(.06, random.gauss(.5, .2))); l = (.95 - abs(u - .5) * 1.3) * random.uniform(.4, 1); k.blade(k.at(u, .985), k.at(u + random.uniform(-.05, .05), .985 - l), Q * random.uniform(7, 14), jit((112, 128, 96), 8), jit((186, 196, 156), 10), random.uniform(-.05, .05), 7)
random.seed(8); k = Cell("Fern"); mid = lambda t: k.at(.01 + .97 * t, .5 + .05 * math.sin(t * 3))
for i in range(40):
    t = .06 + .93 * i / 40; p = mid(t); l = k.h * .47 * math.sin(math.pi * min(1, .22 + .78 * t)) ** .8 * (1.05 - .25 * t)
    for s in (1, -1): a = s * math.radians(74 - 34 * t); e = (p[0] + math.cos(a) * l, p[1] + math.sin(a) * l); k.blade(p, e, Q * 21 * (1.05 - .55 * t), jit((66, 94, 48), 7), jit((142, 168, 78), 9), -s * .12)
k.blade(mid(0), mid(1), Q * 8, (92, 88, 52), (130, 150, 74))
random.seed(9); k = Cell("Bilberry")
for i in range(15):
    a = math.radians(-90 + random.uniform(-52, 52)); o = k.at(.5 + random.uniform(-.14, .14), .02); r = k.h * random.uniform(.5, .92); e = k.blade(o, (o[0] + math.cos(a) * r * .8, o[1] + math.sin(a) * r), Q * 6, (88, 84, 50), (112, 124, 62), random.uniform(-.12, .12))
    for j in range(17): f = random.uniform(.2, 1); k.leaf(o[0] + (e[0] - o[0]) * f, o[1] + (e[1] - o[1]) * f, a + random.choice((1, -1)) * random.uniform(.5, 1.2), Q * random.uniform(30, 42), Q * random.uniform(20, 27), jit(mix((62, 90, 54), (138, 160, 80), f * .8 + random.uniform(-.1, .2)), 8))
    if i % 2 == 0: f = random.uniform(.4, .8); x, y = o[0] + (e[0] - o[0]) * f, o[1] + (e[1] - o[1]) * f; r = Q * 9; [(C.ellipse((x - r * q, y - r * q, x + r * q, y + r * q), fill=c), A.ellipse((x - r * q, y - r * q, x + r * q, y + r * q), fill=255)) for q, c in ((1, (52, 58, 96)), (.45, (110, 122, 164)))]
random.seed(10); k = Cell("Heather")
for i in range(34):
    a = math.radians(-90 + random.uniform(-36, 36)); o = k.at(.5 + random.uniform(-.17, .17), .02); r = k.h * random.uniform(.5, .93); e = k.blade(o, (o[0] + math.cos(a) * r * .8, o[1] + math.sin(a) * r), Q * 7, (74, 78, 50), (104, 108, 66), random.uniform(-.1, .1))
    for j in range(26): f = .32 + .68 * j / 26; x, y = o[0] + (e[0] - o[0]) * f + random.uniform(-9, 9) * Q, o[1] + (e[1] - o[1]) * f; r2 = Q * random.uniform(5, 9) * (1.2 - .5 * f); c = jit(mix((112, 66, 100), (196, 140, 174), f * .8 + random.uniform(-.2, .2)), 8) if f > .42 else jit((92, 104, 60), 8); C.ellipse((x - r2, y - r2, x + r2, y + r2), fill=c); A.ellipse((x - r2, y - r2, x + r2, y + r2), fill=255)
def tuft(name, seed, n, root, tip, wide, spread, seeds=None, bloom=None, low=.45):
    random.seed(seed); k = Cell(name); B = sorted([(random.uniform(low, .96), random.gauss(0, 1)) for i in range(n)], key=lambda b: -b[0])
    for l, g in B:
        o = k.at(.5 + max(-.3, min(.3, g * .13)), .015); e = k.at(max(.03, min(.97, .5 + g * spread * l)), l); c2 = jit(tip, 14); q = k.blade(o, e, Q * wide * random.uniform(.8, 1.2), jit(root, 6), c2, g * .10, 6)
        if seeds and random.random() < .4: [k.leaf(q[0] + random.uniform(-3, 3) * Q, q[1] + j * Q * 7, -1.57 + random.uniform(-.7, .7), Q * 14, Q * 7, jit(seeds, 10)) for j in range(8)]
        if bloom and random.random() < .55: c = random.choice(bloom); r = Q * 8; [(C.ellipse((q[0] + math.cos(t) * r - r * .72, q[1] + math.sin(t) * r - r * .72, q[0] + math.cos(t) * r + r * .72, q[1] + math.sin(t) * r + r * .72), fill=c), A.ellipse((q[0] + math.cos(t) * r - r * .72, q[1] + math.sin(t) * r - r * .72, q[0] + math.cos(t) * r + r * .72, q[1] + math.sin(t) * r + r * .72), fill=255)) for t in (z * 1.2566 for z in range(5))]; C.ellipse((q[0] - r * .5, q[1] - r * .5, q[0] + r * .5, q[1] + r * .5), fill=(226, 178, 70))
tuft("Grass", 21, 46, (62, 84, 50), (146, 168, 92), 17, .20); tuft("Tall", 22, 34, (84, 94, 56), (178, 174, 108), 12, .15, seeds=(190, 170, 112)); tuft("Flowers", 23, 30, (62, 86, 50), (138, 162, 88), 11, .16, bloom=((232, 230, 216), (228, 200, 96), (150, 128, 190))); tuft("Sedge", 24, 40, (74, 76, 44), (168, 148, 84), 11, .24, low=.3)
col = col.resize((SIZE, SIZE), Image.LANCZOS); alp = alp.resize((SIZE, SIZE), Image.LANCZOS)
soft = col                                              # bleed each plant's colour outwards, so no dark edge shows when it's seen small
for r in (24, 10, 4): m = alp.filter(ImageFilter.GaussianBlur(r)); w = Image.composite(col, soft, alp); soft = Image.blend(w.filter(ImageFilter.GaussianBlur(r)), soft, .5)
col = Image.composite(col, soft, alp.point(lambda v: 255 if v > 128 else int(v * 2))); col.putalpha(alp); col.save(f"{OUT}/Foliage_BaseColor.png")
json.dump({n: [x0 / SIZE, 1 - y1 / SIZE, x1 / SIZE, 1 - y0 / SIZE] for n, (x0, y0, x1, y1) in CELLS.items()}, open(f"{OUT}/foliage.json", "w")); b = Image.new("RGB", col.size, (150, 166, 164)); b.paste(col, mask=alp); b.save(f"{OUT}/../foliage_look.jpg", quality=90)
