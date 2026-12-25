# Lanternwake - Mistwood/plants.py
# Mistwood's plants and stones, after Norway's coastal spruce rainforest: drooping spruces hung with lichen, birches in
# the clearings, bilberry, fern and heather underfoot, and ice-split boulders under moss.
from kit import *
from kit import model
UP = Vector((0, 0, 1)); out = lambda a: Vector((math.cos(a), math.sin(a), 0))
def lichen(k, p, wide, tall, a): w = out(a) * wide / 2; k.card("Hanging", "Lichen", [Vector(p) - UP * tall, Vector(p)], [w, w], along="v", puff=out(a + 1.57) + UP * .4, tips=(1, .3))
def bough(k, a, z, r, droop, mat, cell, two=True):
    """One flat bough: out from the trunk, sagging under its own weight, then lifting at the tip."""
    d, s = out(a), out(a + 1.5708); P = [d * r * .03 + UP * z, d * r * .55 + UP * (z - droop * .62), d * r + UP * (z - droop * .74)]; P = P if two else [P[0], P[2]]; w = r * .29; k.card(mat, cell, P, [s * w] * len(P), fold=(0, 0, -r * .10), puff=lambda p: (p - Vector((0, 0, p.z))).normalized() * .75 + UP * .75, tips=(.2, 1))
def spruce(k, tall, wide, bare, mat="Needles", gap=.62, moss=8, twigs=9, lean=.25):
    lx = random.uniform(-lean, lean); T = lambda z: Vector((lx * (z / tall) ** 2, 0, z)); r0 = .06 + tall * .0165; k.pole([T(-.8), T(.15), T(1.2), T(tall * .4), T(tall * .75), T(tall * .97)], [r0 * 1.9, r0 * 1.35, r0, r0 * .78, r0 * .42, .03], "MossBark", 9, .05)
    for i in range(4): a = i * 1.57 + random.uniform(-.4, .4); d = out(a); k.tube(d * r0 * 3.0 - UP * .35, d * r0 * .55 + UP * r0 * 2.4, r0 * .34, r0 * .42, "MossBark", 5)
    for i in range(twigs): a = random.uniform(0, 6.28); z = bare * random.uniform(.35, 1.15); l = random.uniform(.5, 1.3); e = out(a) * l + UP * (z - l * .12); k.tube(UP * z, e, .035, .012, "DeadWood", 4); lichen(k, UP * (z - .02) + out(a) * l * .6, l * .8, random.uniform(.35, .8), a) if i % 2 else None
    z = bare; a = random.uniform(0, 6)
    while z < tall * .955:
        q = (z - bare) / (tall - bare); r = (wide * (1 - q) ** .82 + .35) * min(1, .72 + q * 3); n = 6 if q < .55 else 5 if q < .85 else 4
        for i in range(n): rr = r * random.uniform(.80, 1.10); bough(k, a + i * 6.283 / n + random.uniform(-.22, .22), z + random.uniform(-.16, .16), rr, rr * (.50 - .85 * q), mat, random.choice(("Bough1", "Bough2")))
        a += 2.4; z += gap * (1.12 - .5 * q)
    for i in range(3): s = out(i * 1.047) * .34; k.card(mat, "Bough1", [T(tall * .92), T(tall * 1.035)], [s, s * .8], puff=UP, tips=(.6, 1))
    for i in range(moss): a = random.uniform(0, 6.28); q = random.uniform(0, .45); z = bare + (tall - bare) * q; r = wide * (1 - q) * random.uniform(.35, .75); lichen(k, out(a) * r + UP * (z - r * .28), random.uniform(.5, .9), random.uniform(.8, 1.7), a + 1.57)
@model
def Spruce_A(k): spruce(k, 21, 3.7, 3.4, moss=12)
@model
def Spruce_B(k): spruce(k, 16, 3.3, 2.0, moss=8)
@model
def Spruce_C(k): spruce(k, 27, 4.2, 6.5, gap=.72, moss=14, twigs=14)
@model
def Spruce_Young(k): spruce(k, 6.2, 1.75, .45, "NeedlesPale", gap=.42, moss=0, twigs=0, lean=.1)
@model
def Giant(k):   # the oldest trees: a trunk you could live in
    k.hull([[Vector((math.cos(a) * r * (1 + .20 * math.cos(a * 5) * q), math.sin(a) * r * (1 + .20 * math.cos(a * 5) * q), z)) for a in (i * 2 * math.pi / 20 for i in range(20))] for z, r, q in ((-1, 3.3, 1), (.8, 2.3, .9), (3, 1.65, .5), (9, 1.35, .2), (20, 1.0, .1), (33, .35, 0), (37, .05, 0))], "MossBark", smooth=True, wrap=9); z = 9.5; a = 0
    while z < 36:
        q = (z - 9.5) / 27
        for i in range(6): rr = (6.6 * (1 - q) ** .8 + .6) * random.uniform(.75, 1.1); bough(k, a + i * 1.047 + random.uniform(-.25, .25), z + random.uniform(-.3, .3), rr, rr * (.5 - .8 * q), "Needles", random.choice(("Bough1", "Bough2")))
        a += 2.4; z += 1.05 - .4 * q
    for i in range(22): a = random.uniform(0, 6.28); r = random.uniform(1.6, 4.5); lichen(k, out(a) * r + UP * random.uniform(8, 17), random.uniform(.8, 1.5), random.uniform(1.5, 3.2), a + 1.57)
def birch(k, tall, seed):
    """A birch: white trunk forking high, with a loose, airy crown."""
    random.seed(seed); bend = lambda z: Vector((.5 * math.sin(z / tall * 2.2), .25 * math.sin(z / tall * 3 + seed), z)); k.pole([bend(z) for z in (-.6, .2, 1.4, 3.4, 5.6, tall * .86)], [.30, .21, .165, .135, .09, .02], "BirchBark", 8, .03); mid = Vector((.3, 0, tall * .66))
    for i in range(23):
        q = i / 22; z = tall * (.34 + .56 * q); a = i * 2.4 + random.uniform(-.3, .3); l = tall * .30 * math.sin(math.pi * (.24 + .66 * q)) * random.uniform(.75, 1.1); b = bend(z); e = b + out(a) * l + UP * l * (.62 - .2 * q); k.tube(b, e, .045, .012, "BirchBark" if i < 8 else "Bark", 4); h = random.uniform(1.0, 1.35)
        for j in range(2): s = out(a + j * 1.57 + .4) * h * .95; d = (out(a) * .45 + UP * .9).normalized(); p = b + (e - b) * .45 - UP * .25; k.card("Leaves", random.choice(("Birch1", "Birch2")), [p, p + d * h * .9, p + d * h * 1.75], [s, s, s], fold=tuple(-UP * h * .16), along="v", puff=lambda p: (p - mid).normalized() + UP * .35, tips=(.2, 1))
@model
def Alder(k): birch(k, 9.5, 3)
@model
def Birch_Tall(k): birch(k, 12.5, 8)
@model
def Dead(k):    # a drowned tree in the Mire, bearded with lichen
    k.pole([(0, 0, -.6), (.05, 0, .4), (.2, .1, 2.6), (.1, .2, 5.0), (.5, .1, 7.6)], [.52, .34, .26, .17, .03], "DeadWood", 8, .07)
    for i in range(10):
        a = i * 2.3; z = 2.0 + i * .52; l = 2.3 - i * .13; b = Vector((.15, .12, z)); m = b + out(a) * l * .55 + UP * l * .10; e = b + out(a + .3) * l + UP * l * .42; k.tube(b, m, .075, .045, "DeadWood", 5); k.tube(m, e, .045, .012, "DeadWood", 4)
        for j in range(2): lichen(k, b + (m - b) * (.45 + j * .5), random.uniform(.45, .8), random.uniform(.7, 1.6), a)
@model
def Fern(k):
    for i in range(9): a = i * .698 + random.uniform(-.2, .2); d, s = out(a), out(a + 1.57); l = random.uniform(.75, 1.05); k.card("Leaves", "Fern", [d * .03 + UP * .02, d * l * .42 + UP * l * .50, d * l * .85 + UP * l * .50, d * l * 1.12 + UP * l * .30], [s * l * .23] * 4, fold=(0, 0, .035), puff=d * .4 + UP, tips=(.1, 1))
def tuft(k, mat, cell, n, spread, wide, tall):
    for i in range(n): a = random.uniform(0, 3.14); p = out(random.uniform(0, 6.28)) * spread * math.sqrt(random.random()); s = out(a) * wide * random.uniform(.8, 1.2) / 2; t = tall * random.uniform(.7, 1.2); c = cell if isinstance(cell, str) else random.choice(cell); k.card(mat, c, [p - UP * .04, p + UP * t + out(a + 1.57) * t * random.uniform(-.25, .25)], [s, s], along="v", puff=UP + out(a) * .1, tips=(0, 1))
@model
def Grass(k): tuft(k, "Grassy", "Grass", 15, 1.1, .85, .42)
@model
def Lawn(k): tuft(k, "Grassy", ("Grass", "Grass", "Grass", "Flowers"), 34, 1.7, .62, .21)      # a short carpet, for greens people walk on
@model
def Pebbles(k): [k.boulder((math.cos(i * 2.4) * .28 * i ** .7, math.sin(i * 2.4) * .28 * i ** .7, .02), (r, r * .8, r * .6), "Rock", 30 + i) for i, r in enumerate((.20, .11, .15, .08, .12))]
@model
def Grass_Tall(k): tuft(k, "Grassy", ("Tall", "Tall", "Grass"), 13, 1.0, .85, .78)
@model
def Meadow_Flowers(k): tuft(k, "Grassy", ("Flowers", "Grass", "Flowers"), 13, 1.1, .75, .46)
@model
def Sedge(k): tuft(k, "Grassy", "Sedge", 13, .9, .85, .50)
@model
def Bilberry(k): tuft(k, "Leaves", "Bilberry", 11, .75, .72, .55)
@model
def Heather(k): tuft(k, "Leaves", "Heather", 11, .75, .72, .48)
def bough_at(k, at, a, r): d, s = out(a), out(a + 1.57); at = Vector(at); k.card("NeedlesPale", "Bough1", [at, at + d * r + UP * r * .1], [s * r * .3] * 2, puff=UP + d * .5, tips=(.3, 1))
@model
def Log(k):     # a fallen giant with seedlings growing along it
    k.pole([(-5, 0, .5), (-1.5, .15, .62), (2, .2, .5), (5, .4, .4)], [.72, .66, .56, .44], "MossBark", 10, .04); k.blob((-1, .1, .95), (3.4, .55, .36), "Moss", 3, sub=3)
    for x in (-3, -1.2, .8, 2.6):
        for i in range(9): z = 1.1 + i * .13; bough_at(k, (x, .1, z), i * 2.4, .42 * (1 - i / 10))
    for i in range(12): p = Vector((random.uniform(-4.5, 4.5), random.choice((-1, 1)) * random.uniform(.5, .9), 0)); s = out(random.uniform(0, 3)) * .4; k.card("Leaves", "Bilberry", [p, p + UP * .5], [s, s], along="v", puff=UP)
@model
def Rock_A(k): k.boulder((0, 0, .45), (1.9, 1.5, 1.25), "Rock", 3)
@model
def Rock_B(k): k.boulder((0, 0, 1.5), (1.7, 2.0, 2.9), "Rock", 9, 16)
@model
def Rock_C(k): k.boulder((0, 0, .3), (2.6, 1.7, .95), "Rock", 14); k.boulder((1.9, 1.1, .2), (1.0, .9, .7), "Rock", 15); k.boulder((-1.6, 1.4, .1), (.7, .6, .5), "Rock", 16)
@model
def Shrooms(k):
    for x, y, z, r in ((0, 0, .42, .17), (.24, .10, .27, .12), (-.16, .20, .22, .10), (.1, -.22, .32, .13)): k.tube((x, y, -.1), (x + .02, y, z), .028, .02, "White", 5); k.hull([[Vector((x + math.cos(t) * r * q, y + math.sin(t) * r * q, z + r * h)) for t in (i * .628 for i in range(10))] for q, h in ((.96, -.12), (1, 0), (.82, .34), (.45, .60), (.05, .70))], "GlowCap", smooth=True)
