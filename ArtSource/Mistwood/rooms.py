# Lanternwake - Mistwood/rooms.py
# Furnished rooms for the town houses. Each theme is somebody's life (baker, fisher, bookseller...), and the seed moves,
# recolours and swaps things, so no two houses match. Room space: x from -w to w, y from 0 (street) to d, z from the floor.
import math, random
from mathutils import Vector, Matrix
from furniture import Pieces
CLOTH = ("ClothRed", "ClothBlue", "ClothGreen", "ClothGold", "ClothPink", "ClothTeal")
SOFT = ("Bush", "PetalA", "PetalB", "Fire", "Halo", "HaloIn")
HARD = ("Hearth", "HearthDark", "StoneDark", "Step", "Flame", "Lit", "IronIn")
class Room(Pieces):
    def __init__(s, k, leaf, org, w, d, h, door, seed, theme=""): s.k, s.leaf, s.o, s.w, s.d, s.h, s.door, s.lamps = k, leaf, Vector(org), w, d, h, door, []; s.r = random.Random(seed); s.q = random.Random(seed + 99); s.cab = s.q.choice((4, 5, 6)); s.flip = s.r.choice((1, -1)); k.ceil = getattr(k, "ceil", (5, 0, 0)); s.top = h + k.ceil[1] + .02; s.hung = 0; s.start = len(k.f); k.marks = list(k.marks); s.theme = theme; s.skin(theme); s.at(0, 0)
    def at(s, x, y, turn=0, z=0): s.k.marks.append((len(s.k.f), x, y, turn)); s.p = s.o + Vector((x, y, z)); s.t = math.radians(turn); s.R = Matrix.Rotation(s.t, 3, 'Z'); return s
    def new(s): s.k.marks.append((len(s.k.f), *s.k.marks[-1][1:])); return s      # what follows is checked for clipping against what came before
    def one(s, since): del s.k.marks[since:]; return s                              # everything since then is one piece
    def b(s, x, y, z, a, b, c, mat, tilt=0, roll=0):
        """A plain block. Anything thick enough to touch gets soft edges."""
        if mat not in HARD and min(a, b, c) >= .03: return s.soft(x, y, z, a, b, c, mat, min(.014, min(a, b) * .22), min(.012, min(a, b, c) * .22), 1, tilt, roll)
        s.k.box(s.p + s.R @ Vector((x, y, z + c / 2)), (a, b, c), s.m(mat), s.R @ Matrix.Rotation(tilt, 3, 'X') @ Matrix.Rotation(roll, 3, 'Y')); return s
    def c(s, x, y, z, r, h, mat, r2=None, n=10): s.k.tube(s.p + s.R @ Vector((x, y, z)), s.p + s.R @ Vector((x, y, z + h)), r, r if r2 is None else r2, s.m(mat), max(n, 5 if r < .02 else 10)); return s
    def ball(s, x, y, z, r, mat, spots=None):
        A_ = [-math.pi / 2 + math.pi * i / 8 for i in range(9)]
        for a, b in zip(A_, A_[1:]): s.c(x, y, z + math.sin(a) * r, max(.004, math.cos(a) * r), (math.sin(b) - math.sin(a)) * r, mat, max(.004, math.cos(b) * r), 14)
        if spots:
            for i in range(9): d = Vector((s.r.gauss(0, 1), s.r.gauss(0, 1), s.r.gauss(0, .6))).normalized(); s.leaf(s.k, s.p + s.R @ Vector((x, y, z)) + d * r * 1.02, d, s.r.uniform(.07, .14), spots)
        return s
    def pick(s, *a): return s.r.choice(a)
    def pic(s, x, y, z, a, c, sheet, cell, way="front", turn=False, roll=0):
        """A painted picture from a sheet: on a front, a back or a top. x, y, z = middle of its lower edge (or of the top)."""
        R = s.R @ Matrix.Rotation(roll, 3, 'Y'); X, Y, Z_ = (R @ Vector(v) for v in ((1, 0, 0), (0, 1, 0), (0, 0, 1))); p = s.p + s.R @ Vector((x, y, z + (0 if way == "top" else c / 2))); s.k.card(p, X if way != "back" else -X, Y if way == "top" else Z_, a, c, sheet, sheet, cell, turn=turn); return s
    def book(s, x, y, z, t, q, roll=0):
        """A standing book: its own painted back, page edges on top, cloth sides."""
        o = s.p + s.R @ Vector((x, y, z + q / 2)); R = s.R @ Matrix.Rotation(roll, 3, 'Y'); X, Y, Z_ = (R @ Vector(v) for v in ((1, 0, 0), (0, 1, 0), (0, 0, 1))); k = s.k; k.n += 1; k.hold += 1; k.card(o - Y * .11, X, Z_, t * .94, q, "Books", "Books", s.q.randrange(224)); k.card(o + Z_ * q * .485, X, Y, t * .86, .21, "Books", "Books", s.q.randrange(224, 256)); m = s.q.choice(("Leather", "ClothRed", "ClothBlue", "ClothGreen")); k.card(o + X * t * .46, Y, Z_, .22, q * .985, m); k.card(o - X * t * .46, -Y, Z_, .22, q * .985, m); k.hold -= 1
    # -- pieces: each stands with its back towards +y --
    def rug(s, a=2.4, b=1.6, c=None): c = c or s.pick(*CLOTH); return s.b(0, 0, .002, a, b, .016, "Linen").pic(0, 0, .024, a, b, "Rugs", s.q.randrange(6), "top", turn=b > a).new()
    def green(s, x, y, z, r, n=60, mat="Bush", flowers=None):
        for i in range(n): d = Vector((s.r.gauss(0, 1), s.r.gauss(0, 1), s.r.gauss(.35, .8))).normalized(); s.leaf(s.k, s.p + s.R @ Vector((x, y, z)) + d * r * s.r.uniform(.5, 1.05), d, s.r.uniform(.05, .085), flowers if flowers and i % 3 == 0 else mat, puff=d)
        return s
    def barrel(s, lid=None): return s.c(0, 0, 0, .24, .38, "Oak", .30, 12).c(0, 0, .38, .30, .38, "Oak", .24, 12).c(0, 0, .12, .275, .05, "IronIn", .28, 12).c(0, 0, .60, .28, .05, "IronIn", .275, 12).c(0, 0, .76, .22, .015, lid or "OakDark", n=12)
    def crate(s, fill=None):
        s.b(0, 0, 0, .56, .42, .32, "Oak"); [s.b(0, 0, z, .59, .45, .05, "OakDark") for z in (.02, .27)]; n = s.q.choice((8, 9)); s.pic(0, -.232, .015, .59, .31, "Props", n).pic(0, .232, .015, .59, .31, "Props", n, "back")
        if fill: [s.c(s.r.uniform(-.2, .2), s.r.uniform(-.14, .14), .30, .055, .07, fill, .035, 7) for _ in range(12)]
        return s
    def turned(s, x, y, z, prof, mat, cell=None, n=24):
        """Something round made from its outline, listed from the bottom up (from the top down for the inside of a shade)."""
        k = s.k; mat = s.m(mat); k.n += 1; k.hold += 1; at = s.p + s.R @ Vector((x, y, z)); on = lambda i, r, h: at + s.R @ Vector((math.cos(i * 6.2832 / n) * r, math.sin(i * 6.2832 / n) * r, h)); up = [0.0]
        for (a, b), (c, d) in zip(prof, prof[1:]): up.append(up[-1] + math.hypot(c - a, d - b))
        wide = max(r for r, _ in prof)
        for i in range(n):
            if cell is None: u0, u1, v = i * 6.2832 * wide / n, (i + 1) * 6.2832 * wide / n, up
            else: j = i % (n // 2); u0, u1 = ((cell % 2) + .004 + .992 * j / (n // 2)) / 2, ((cell % 2) + .004 + .992 * (j + 1) / (n // 2)) / 2; v = [1 - (cell // 2 + .996 - .992 * h / up[-1]) / 2 for h in up]
            for ((a, b), (c, d)), v0, v1 in zip(zip(prof, prof[1:]), v, v[1:]): k.face([on(i, a, b), on(i + 1, a, b), on(i + 1, c, d), on(i, c, d)], mat, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
        k.hold -= 1; return s
    def shade(s, x, y, z, kind, q=1.0, colour="EnamelCream"):
        """Five lamp shades of our own: enamel dome, opal globe, paper lantern, pleated drum, woven bell. z = where the cord meets it, less 20 cm."""
        T = lambda z_, P, m, c=None: s.turned(x, y, z + z_ * q, [(r * q, h * q) for r, h in P], m, c); ball = lambda z_, r: T(z_, [(max(.002, math.cos(a) * r), math.sin(a) * r) for a in (-1.57 + .3925 * i for i in range(9))], "Lit"); arc = lambda r, h, a, b, n=12: [(math.cos(a + (b - a) * i / n) * r, math.sin(a + (b - a) * i / n) * h) for i in range(n + 1)]; ring = lambda z_, r, m, t=.006: T(z_, [(r - t, 0), (r, -t), (r + t, 0), (r, t)], m)
        if kind == "globe": T(.03, arc(.155, .155, -1.56, 1.19), "LampP", 3); T(.03, [(.060, .138), (.066, .148), (.056, .166), (.024, .176), (.014, .20)], "Copper")
        elif kind == "paper": T(.02, arc(.27, .19, -1.25, 1.25, 14), "LampP", 0); T(.02, arc(.262, .183, 1.25, -1.25, 8), "ShadeIn"); ball(.02, .05); [ring(.02 + g * .180, .086, "OakDark", .007) for g in (1, -1)]; s.b(x, y, z + .198 * q, .17 * q, .012, .008, "OakDark")
        elif kind == "drum": T(-.07, [(.215, 0), (.172, .215)], "LampP", 1); T(-.07, [(.165, .213), (.208, .002)], "ShadeIn"); ball(.03, .048); ring(-.07, .2115, "Copper"); ring(.145, .1685, "Copper"); s.b(x, y, z + .13 * q, .32 * q, .010, .008, "Copper").b(x, y, z + .131 * q, .010, .32 * q, .008, "Copper"); T(0, [(.020, .10), (.022, .16), (.012, .20)], "Copper")
        elif kind == "bell": P = [(.225, 0), (.223, .05), (.204, .115), (.160, .175), (.100, .220), (.046, .245)]; T(-.08, P, "LampP", 2); T(-.08, [(r - .008, h - .004 if i else h + .002) for i, (r, h) in enumerate(P)][::-1], "ShadeIn"); ball(-.01, .05); ring(-.08, .221, "Oak", .009); T(-.08, [(.050, .238), (.048, .256), (.012, .28)], "OakDark")
        else: P = [(.236, .012), (.230, .036), (.208, .084), (.165, .128), (.108, .160), (.056, .178), (.040, .190)]; T(-.06, P, colour); T(-.06, [(r - .008, h - .007) for r, h in P][::-1], "ShadeIn"); T(-.06, [(.226, .006), (.233, -.003), (.241, .004), (.237, .015)], "Copper"); T(-.06, [(.042, .184), (.044, .214), (.030, .236), (.012, .26)], "Copper"); ball(-.012, .052)
        return s
    def lamp(s, x, y, drop=.75, glow=1.0, kind=None):
        """Hangs from the ceiling, or from a beam if one is right above."""
        z = s.h - min(drop, .72); n, gap, sink = s.k.ceil; D = s.d + .68; beam = any(abs(.3 + (D - .6) * (i + .5) / n - .32 - y) < .13 for i in range(n)); top = s.h + (sink if beam else gap); kinds = ("dome", "globe", "paper", "drum", "bell"); s.hung += 1; kind = kind or LAMPS.get(s.theme) or kinds[s.hung % 5]
        s.at(x, y); colour = dict(Copper="EnamelCream", ClothGreen="EnamelGreen", ClothRed="EnamelRed")[s.pick("Copper", "ClothGreen", "ClothRed")]; s.c(0, 0, z + .195, .007, top - z - .195, "IronIn", n=6).turned(0, 0, top, [(.010, -.060), (.040, -.046), (.056, -.022), (.058, .004)], "Copper"); s.shade(0, 0, z, kind, 1.0, colour); s.lamps.append((tuple(s.p + Vector((0, 0, z - .22))), glow)); return s
    def picture(s, x, y, z, a=.6, b=.45, turn=0): s.at(x, y, turn).board(0, 0, z, a + .07, .034, b + .07, "OakDark").board(0, -.018, z + .014, a + .042, .004, b + .042, "Linen").pic(0, -.0225, z + .055, a - .04, b - .04, "Art", s.q.randrange(12)); return s
    def blaze(s, x, y, z, size):
        """Living flames, drawn by the MistwoodGlow shader. z = where they start."""
        s.k.card(s.p + s.R @ Vector((x, y, z + size)), (1, 0, 0), (0, 0, 1), 2 * size, 2 * size, "Fire"); return s
    def fire(s, a=1.5):
        s.b(-a * .4, 0, 0, a * .2, .6, 1.15, "Hearth").b(a * .4, 0, 0, a * .2, .6, 1.15, "Hearth").b(0, .24, 0, a, .12, 1.2, "HearthDark").b(0, 0, 1.12, a + .2, .7, .12, "Oak").b(0, .08, 1.24, a * .72, .44, s.top - 1.24, "Hearth").b(0, -.1, 0, a + .1, .9, .06, "StoneDark"); [s.b(x, -.02, .08 + q, .5, .1, .1, "OakDark", roll=g) for x, q, g in ((0, 0, .1), (.05, .10, -.25))]
        s.b(0, -.02, .062, .62, .26, .035, "Flame").b(-.16, -.10, .09, .13, .11, .06, "OakDark", roll=.5).b(.19, -.09, .09, .15, .10, .05, "OakDark", roll=-.4).blaze(0, -.05, .09, .46)
        s.lamps.append((tuple(s.p + s.R @ Vector((0, -.45, .5))), .9)); [s.c(x, -.1, 1.24, .035, .16, "Linen", n=6).c(x, -.1, 1.40, .014, .05, "Lit", .002, 5) for x in (-a * .42, a * .42)]; return s
    def stove(s): s.b(0, 0, .12, .8, .6, .72, "IronIn").b(0, 0, .84, .88, .68, .05, "StoneDark").b(-.12, -.305, .26, .42, .03, .38, "IronIn").b(-.12, -.32, .29, .34, .02, .32, "Flame").blaze(-.12, -.345, .29, .15).c(.22, .12, .88, .08, s.top - .88, "IronIn").c(-.18, -.05, .89, .15, .18, "Copper", .16, 12).c(-.18, -.05, 1.07, .16, .03, "Copper", .03, 12); [s.b(x * .33, y * .22, 0, .07, .07, .12, "IronIn") for x in (1, -1) for y in (1, -1)]; s.lamps.append((tuple(s.p + s.R @ Vector((-.1, -.7, .5))), .35)); return s
    panel = "ClothTeal"
    def ladder(s, h=2.0): [s.b(x * .2, 0, 0, .05, .05, h, "Oak", tilt=-.20) for x in (1, -1)]; [s.b(0, (z - h / 2) * .2 * 1.0, z, .38, .04, .04, "OakLight") for z in (i * .3 + .25 for i in range(6))]; return s
    def hang(s, x, y, n, mat): # bunches or fish on a beam line
        s.at(x, y).b(0, 0, s.h - .42, n * .30 + .2, .04, .04, "OakDark")
        for i in range(n):
            q = (i - (n - 1) / 2) * .30
            if mat == "fish": s.b(q, 0, s.h - .84, .11, .05, .34, "Fish").b(q, 0, s.h - .92, .15, .03, .09, "Fish")
            else: s.c(q, 0, s.h - .62, .015, .2, "Rope", n=4); s.green(q, 0, s.h - .72, .12, 26, s.pick("Bush", "Leaf"), s.pick(None, "PetalA", "PetalB"))
        return s
    def clear(s, x, half): return not any(turn == 0 and abs(x - wx) < half + w / 2 + .22 for wx, wy, turn, z0, z1, w in getattr(s.k, "wins", ()))      # no window behind it in the back wall?
    def busy(s, x, y, r):
        """Is there already something standing within r of this spot on the floor?"""
        o = s.o; return any(abs(v.x - x) < r and abs(v.y - y) < r and v.z > .06 for f in s.k.f[s.start:] for v in (Vector(s.k.v[i]) - o for i in f))
    def side(s): return s.flip if abs(s.door) < .3 else 1 if s.door <= 0 else -1      # the wall furthest from the door

def fisher(s):
    q = s.side(); s.at(0, s.d * .5).rug(2.2, 1.5, "ClothBlue"); s.table(1.3, .8).mugs(3, .9, .76); [s.at(x, y, t).chair("ClothBlue") for x, y, t in ((0, s.d * .5 + .72, 0), (0, s.d * .5 - .72, 180))]; s.at(q * (s.w - .66), s.d - 1.15).bed("ClothTeal"); s.at(-q * (s.w - .5), s.d - .5).stove(); s.hang(-q * s.w * .3, s.d - .9, 6, "fish"); s.at(q * (s.w - .4), 1.2).barrel(); s.at(q * (s.w - .4), 1.85).barrel("Fish"); s.at(-q * (s.w - .22), s.d * .5, 90 if q > 0 else -90).shelf(1.5, 1.7, 4, "tools"); s.picture(0, s.d - .04, 1.35, .8, .5)
    x = q * (s.w - .06); s.at(x, 3.0); net = len(s.k.marks); [s.at(x, 3.0 + i * .16).b(0, 0, .9, .02, .02, 1.3, "Rope") for i in range(9)]; [s.at(x, 3.64).b(0, 0, .95 + i * .16, .02, 1.3, .02, "Rope") for i in range(8)]; [s.at(x - q * .05, 3.1 + i * .5).c(0, 0, 1.2 + .3 * (i % 2), .07, .12, "ClothRed", n=8) for i in range(3)]; s.one(net); s.lamp(0, s.d * .5)
def bakery(s):
    q = s.side(); s.panel = "ClothRed"; s.at(q * s.w * .25, s.d * .52).counter(s.w * 1.25, "Step"); [s.k_loaf(-1.2 + i * .34, 0, .99, .26) for i in range(5)]; s.b(1.1, 0, .99, .5, .4, .03, "Copper"); [s.c(.95 + (i % 3) * .15, -.1 + (i // 3) * .2, 1.02, .055, .07, ("PetalA", "Linen", "Crust")[i % 3], .03, 8) for i in range(6)]
    s.at(-q * s.w * .42, s.d - .26).shelf(1.8, 2.1, 5, "bread"); s.at(q * s.w * .30, s.d - .5).b(0, 0, 0, 1.9, .9, 1.0, "Hearth").b(0, 0, 1.0, 1.7, .85, .55, "Hearth").b(0, 0, 1.55, .8, .6, s.top - 1.55, "Hearth").b(0, -.44, .70, .84, .06, .52, "StoneDark").b(0, -.46, .74, .66, .05, .40, "Flame").blaze(-.15, -.50, .74, .18).blaze(.14, -.50, .74, .20); s.lamps.append((tuple(s.p + Vector((0, -.95, 1.0))), .6)); s.at(q * (s.w - .4), s.d * .52 + 1.2).c(0, 0, 0, .24, .5, "Linen", .20).c(0, 0, .5, .20, .1, "Linen", .08)
    for x, y in ((q * (s.w - .74), 1.55), (-q * (s.w - .74) if abs(s.door) < .8 else q * (s.w - 2.35), 1.75)): s.at(x, y).round().mugs(2, .3, .74); s.at(x, y + .74, 0).chair("ClothRed"); s.at(x, y - .74, 180).chair("ClothGold")
    s.at(-q * (s.w - .42), s.d * .52 + .3).plant(1, "PetalA"); s.lamp(q * s.w * .5, 1.4, .7); s.lamp(0, s.d * .52, .65)
def books(s):
    q = s.side(); [s.at(x, s.d - .2).shelf(s.w * .90, 2.35, 6, "books") for x in (-s.w * .48, s.w * .48)]; [s.at(g * (s.w - .2), y, -90 * g).shelf(1.9, 2.35, 6, "books") for g in (1, -1) for y in (s.d - 1.7, s.d - 3.75)]; s.at(-.4, s.d - .75).ladder(); s.at(0, s.d * .50).rug(2.3, 2.6, "ClothRed"); s.at(q * .35, s.d * .52).table(1.5, .8, .78); s.b(-.35, 0, .78, .3, .22, .06, "Leather").b(-.33, .01, .84, .26, .2, .05, "ClothBlue").b(.2, -.1, .78, .36, .26, .015, "Linen").turned(.6, .2, .78, [(.085, 0), (.085, .012), (.030, .030), (.016, .06), (.022, .11), (.012, .15), (.012, .22)], "Copper").shade(.6, .2, 1.02, "drum", .62); s.at(q * .35, s.d * .52 + .75, 0).chair("ClothGreen"); s.at(q * (s.w - .68), 1.2, 180 - q * 40).armchair("ClothGreen", "ClothButter"); [s.at(q * (s.w - 1.45), 1.0).b(0, 0, i * .06, .28 - i * .01, .2, .055, CLOTH[i % 6]) for i in range(5)]; s.lamp(0, s.d * .52, .8); s.lamp(q * (s.w - 1), 1.3, .7, .7)
def tavern(s):
    q = s.side(); s.panel = "OakDark"; s.at(q * (s.w - .35), s.d * .60, -90 * q).fire(1.5); s.at(-q * s.w * .35, s.d - 1.45).counter(s.w * 1.15, "Oak").mugs(6, 1.8, .99); s.at(-q * s.w * .35, s.d - .22).shelf(s.w * 1.1, 1.9, 4, "jars"); [s.at(-q * s.w * .35 + (i - 1) * .65, s.d - 2.15).stool() for i in range(3)]; [s.at(q * (s.w - .4 - .62 * i), s.d - .42).barrel() for i in range(2)]; s.at(q * .4, 2.3).table(2.2, .8).mugs(5, 1.8, .76, keep=.30, at=.3); s.b(.3, 0, .76, .4, .26, .02, "OakLight").k_loaf(.3, 0, .78, .28); s.at(q * .4, 2.98).bench(2.0); s.at(q * .4, 1.62).bench(2.0); s.picture(-q * (s.w - .04), s.d * .45, 1.3, .8, .55, 90 * q); s.lamp(q * .4, 2.3, .7); s.lamp(-q * s.w * .35, s.d - 1.9, .7)
def lantern(s):
    q = s.side(); s.at(-q * .2, s.d - .5).table(s.w * 1.5, .75, .88, "Oak"); [s.b(x, -.05, .88, .2, .2, .04, "IronIn").b(x, -.05, .92, .15, .15, .22, "Lit").b(x, -.05, 1.14, .2, .2, .05, "IronIn").c(x, -.05, 1.19, .1, .1, "IronIn", .01, 6) for x in (-1.2, .3)]; s.b(-.5, 0, .88, .4, .3, .05, "Leather").b(1.0, .05, .88, .3, .3, .16, "IronIn"); s.at(-q * .2, s.d - .06).b(0, 0, 1.35, s.w * 1.5, .05, .85, "OakLight"); [s.b((i - 4) * .38, -.05, 1.5 + .2 * (i % 2), .05, .03, .4, "OakDark").b((i - 4) * .38, -.06, 1.9 + .2 * (i % 2), .15, .05, .09, "IronIn") for i in range(9) if abs(i - 4) * .38 < s.w * .7]
    s.at(q * (s.w - .22), s.d * .5, -90 * q).shelf(2.0, 2.0, 4, "tools"); s.at(-q * (s.w - .5), s.d * .52, 90 * q).b(0, 0, 0, .9, .8, .8, "Hearth").b(0, 0, .8, .7, .6, .06, "Flame").blaze(0, 0, .85, .34).b(0, .1, 1.7, .9, .8, .3, "IronIn").c(0, .1, 2.0, .16, s.top - 2.0, "IronIn"); s.lamps.append((tuple(s.p + Vector((0, 0, 1.25))), .7)); s.at(0, s.d * .45).c(0, 0, 0, .2, .5, "Oak").b(0, 0, .5, .24, .20, .14, "IronIn").b(0, 0, .64, .55, .20, .13, "IronIn"); s.at(q * (s.w - .5), 1.0).crate("Copper"); s.at(q * (s.w - .5), 1.0, 0, .375).crate(); s.at(q * (s.w - 1.2), .9, 15).crate("JarA")
    for i, (x, y, z) in enumerate(((-.9, 2.2, .7), (-.1, 1.7, .95), (.8, 2.4, .6), (.2, 3.3, .8), (-.7, 4.6, .65), (.9, 4.4, .9))): s.lamp(x, y, z, .30)
def family(s):
    q = s.side(); s.at(q * (s.w - .75), s.d - 1.15).bed("ClothRed"); s.at(q * (s.w - 2.36), s.d - 1.15).bed("ClothGold"); s.at(q * (s.w - 1.555), s.d - .32).nightstand().turned(0, 0, .521, [(.055, 0), (.055, .010), (.016, .030), (.022, .07), (.010, .11), (.010, .16)], "Copper").shade(0, 0, .693, "drum", .5); s.at(-q * (s.w - .88), s.d - .4).fire(1.5) if s.w > 3 else s.at(-q * (s.w - .5), s.d - .5).stove(); s.at(q * .1, s.d * .42).rug(2.9, 2.1, "ClothPink"); s.table(1.7, .9).b(0, 0, .761, 1.2, .94, .007, "Linen").pic(0, 0, .776, 1.2, .93, "Props", s.q.choice((3, 11)), "top").mugs(4, 1.3, .777, keep=.17); s.c(0, 0, .776, .08, .16, "ClothBlue", .06).green(0, 0, 1.02, .14, 40, "Bush", "PetalA"); [s.at(q * .1 + x, s.d * .42 + y, t).chair() for x, y, t in ((-.4, .78, 0), (.4, .78, 0), (-.4, -.78, 180), (.4, -.78, 180))]; s.at(q * (s.w - .28), s.d * .40, -90 * q).dresser(); s.load("plates", 1.1, .91, .3); s.at(q * (s.w - .4), .9).board(0, 0, .02, .5, .36, .32, "OakDark").board(0, 0, .34, .52, .38, .020, "Oak").board(0, -.182, .04, .488, .008, .28, "OakDark"); [s.b(-.1 + i * .16, 0, .36, .12, .12, .12, CLOTH[i]) for i in range(2)]; s.picture(0, s.d - .04, 1.4, .9, .55); s.picture(q * (s.w - .04), s.d * .40, 1.5, .6, .45, -90 * q); s.lamp(q * .1, s.d * .42, .8); s.lamp(q * (s.w - 1.555), s.d - 1.4, .5, .5)
def herbs(s):
    q = s.side(); s.panel = "ClothGreen"; s.at(0, s.d * .60).counter(s.w * 1.05); s.c(-.6, 0, .99, .11, .13, "Step", .14).c(-.55, 0, 1.05, .02, .22, "Oak").b(.1, 0, .99, .34, .24, .04, "Leather").c(.7, .05, .99, .08, .2, "JarA", .05).c(.95, -.05, .99, .07, .15, "JarB", .05); [s.at(x, s.d - .22).shelf(s.w * .84, 2.1, 5, l) for x, l in ((-s.w * .47, "jars"), (s.w * .47, "jars"))]; s.at(q * (s.w - .22), s.d * .42, -90 * q).shelf(2.2, 1.5, 3, "pots", .4); s.hang(0, s.d * .60, 7, "herb"); s.hang(-q * .2, s.d * .36, 6, "herb"); [s.at(x, y).plant(z, f) for x, y, z, f in ((q * (s.w - .45), .8, 1.25, "PetalA"), (q * (s.w - 1.2), .6, .9, "PetalB"), (-q * (s.w - .4), 3.3, 1.5, None), (-q * (s.w - .45), s.d - .9, 1.1, "PetalA"))]; s.at(0, s.d * .34).rug(1.9, 1.3, "ClothGreen"); s.lamp(0, s.d * .60 - .7, .7); s.lamp(q * (s.w - 1), 1.4, .6, .6)
def tailor(s):
    q = s.side(); s.panel = "ClothPink"; s.at(0, s.d * .50).table(2.0, 1.0, .84); s.b(-.4, 0, .84, .9, .7, .03, s.pick(*CLOTH)).b(.5, .1, .84, .4, .3, .10, s.pick(*CLOTH)).b(.7, -.25, .84, .3, .08, .02, "IronIn"); s.at(-q * s.w * .4, s.d - .24).pine(2.0, 2.1, [.06 + i * .40 for i in range(6)]); [s.b(-.76 + (i % 5) * .38, -.03, .083 + (i // 5) * .40, .36, .30, .15 + .1 * (i % 3), CLOTH[(i * 5 + i // 5) % 6]) for i in range(25)]
    for i in range(3): s.at(q * (s.w - .6 - .1 * i), 1.3 + i * 1.15, -70 * q).dummy(CLOTH[(i * 2 + (q > 0)) % 6])
    s.at(q * s.w * .45, s.d - .5).table(1.1, .55, .74).b(-.1, 0, .74, .42, .16, .06, "IronIn").b(.06, 0, .80, .07, .10, .22, "IronIn").b(-.08, 0, .99, .34, .10, .08, "IronIn"); s.at(q * s.w * .45, s.d - 1.15, 180).chair(); s.at(-q * (s.w - .06), s.d * .42, 90 * q).board(0, 0, .3, .66, .030, 1.60, "OakDark").b(0, -.017, .325, .61, .006, 1.55, "PicSky"); s.lamp(0, s.d * .5, .7); s.lamp(q * s.w * .5, s.d - 1.4, .7, .5)
def painter(s):
    q = s.side(); s.at(q * .3, s.d * .55, 25 * q); [s.b(x, .1, 0, .05, .05, 1.9, "Oak", tilt=-.10, roll=g) for x, g in ((-.35, .12), (.35, -.12))]; s.b(0, .02, .75, .9, .06, .05, "Oak").b(0, 0, .8, 1.1, .05, .8, "Linen").pic(0, -.034, .84, 1.02, .72, "Art", s.q.randrange(12)); s.at(q * .3 - .9 * q, s.d * .55 - .5).stool(); s.at(q * .3 + .9 * q, s.d * .5).round(.32, .7); [s.c(math.cos(i) * .2, math.sin(i) * .2, .7, .04, .09, CLOTH[i % 6], n=7) for i in range(6)]
    for i in range(7):
        z = .05 if i < 4 else 1.25; a = s.r.uniform(.5, .8); xx = -s.w * .8 + (i if i < 4 else i - 3.6) * s.w * .48
        if i > 3 and not s.clear(xx, a / 2): continue
        s.at(-s.w * .8 + (i if i < 4 else i - 3.6) * s.w * .48, s.d - .12, 0).b(0, 0, z, a, .06, a * .8, "OakLight").pic(0, -.038, z + .05, a - .1, a * .8 - .1, "Art", (i * 5 + s.q.randrange(3)) % 12)
    for i in range(9): s.at(q * (s.w - .9) + s.r.uniform(-.6, .6), 1.5 + s.r.uniform(-.7, .7)).c(0, 0, .002 * i, s.r.uniform(.07, .19), .008, CLOTH[i % 6], n=9)
    s.at(-q * (s.w - .65), s.d * .42, 90 * q).sofa("ClothTeal"); s.at(q * (s.w - .22), s.d * .72, -90 * q).shelf(1.2, 1.6, 4, "jars"); s.lamp(q * .3, s.d * .5, .7, 1.2)
def captain(s):
    q = s.side(); s.at(0, s.d * .52).rug(2.6, 2.0, "ClothBlue"); s.table(1.9, 1.05, .78).b(-.2, 0, .78, 1.1, .75, .010, "Linen").pic(-.2, 0, .796, 1.08, .73, "Art", 5, "top").c(.7, .2, .78, .10, .03, "Copper").c(.7, -.3, .78, .04, .15, "Linen").c(.7, -.3, .93, .014, .05, "Lit", .002, 5); s.at(0, s.d * .52 + .85).chair("Leather"); s.at(q * (s.w - .7), 1.4).c(0, 0, 0, .24, .06, "OakDark").c(0, 0, 0, .04, .7, "OakDark").ball(0, 0, 1.02, .31, "PicSea", "ClothGreen")
    s.at(-q * (s.w - .22), s.d * .55, 90 * q).shelf(2.1, 2.2, 5, "books"); s.at(-q * s.w * .4, s.d - .06).b(0, 0, .95, 1.9, .05, 1.15, "OakDark").pic(0, -.034, 1.0, 1.78, 1.05, "Art", 5); s.at(q * (s.w - .7), s.d - .45).board(0, 0, .03, 1.0, .52, .42, "OakDark").board(0, 0, .455, 1.02, .55, .022, "Oak").board(0, 0, 0, .92, .44, .03, "OakDark"); [s.board(x * .249, -.268, .045, .490, .016, .39, "OakDark").handle(x * .06, -.276, .24, .14, True) for x in (1, -1)]
    s.at(q * (s.w - .35), s.d * .62, -90 * q).b(0, 0, .85, 1.1, .3, .05, "Oak").b(0, 0, .95, .72, .16, .13, "OakDark").b(0, 0, 1.08, .5, .1, .05, "ClothRed"); [s.c(x, 0, 1.0, .012, .5, "OakDark", n=4).b(x, 0, 1.18, .02, .24, .28, "Linen") for x in (-.16, .14)]; s.lamp(0, s.d * .5, .75); s.lamp(q * (s.w - .9), 1.5, .8, .4)
def tearoom(s):
    q = s.side(); s.panel = "ClothPink"; s.at(-q * s.w * .4, s.d - 1.3).counter(s.w * 1.0, "Linen"); s.c(-.5, 0, .99, .12, .15, "Copper", .09, 12).c(-.5, 0, 1.14, .09, .04, "Copper", .02, 12); [s.c(.1 + i * .30, 0, .99, .11, .03, "Linen", n=12).c(.1 + i * .30, 0, 1.02, .09, .09, ("ClothPink", "Crust", "ClothGold")[i], n=12) for i in range(3)]; s.at(-q * s.w * .4, s.d - .22).shelf(s.w * .95, 1.9, 5, "plates")
    for i, (x, y) in enumerate(((q * (s.w - 1.0), 1.5), (q * (s.w - 1.0), 3.7), (-q * .5, 2.9))): s.at(x, y).round(.42).c(0, 0, .74, .43, .012, CLOTH[(i * 2) % 6], n=16).mugs(2, .5, .753, keep=.13).c(0, 0, .75, .05, .12, "ClothBlue", .035).green(0, 0, .93, .08, 18, "Bush", "PetalA"); [s.at(x, y + g * .72, 0 if g > 0 else 180).chair(CLOTH[(i * 2) % 6]) for g in (1, -1)]
    s.at(q * (s.w - .5), s.d - .5).stove(); s.picture(q * (s.w - .04), 2.6, 1.35, .6, .5, -90 * q); s.picture(-q * (s.w - .04), s.d * .4, 1.35, .7, .5, 90 * q); s.at(-q * (s.w - .4), .7).plant(1.1, "PetalB"); s.lamp(q * (s.w - 1.0), 2.6, .7); s.lamp(-q * .5, 2.9, .8, .6)
def music(s):
    q = s.side(); s.at(0, s.d * .5).rug(2.8, 2.4, "ClothGold"); s.at(q * s.w * .30, s.d - .45).b(0, 0, 0, 1.55, .5, 1.25, "OakDark").b(0, -.38, .66, 1.45, .34, .08, "OakDark").b(0, -.40, .74, 1.36, .22, .03, "Linen"); [s.b(-.62 + i * .092, -.36, .765, .045, .13, .02, "IronIn") for i in range(14) if i % 7 not in (2, 6)]; [s.b(x, -.42, 0, .08, .1, .66, "OakDark") for x in (-.66, .66)]; s.b(0, -.27, .95, .5, .03, .28, "Linen").at(q * s.w * .30, s.d - 1.45).stool()
    for i in range(3): s.at(-q * (s.w - .5), s.d - .7 - i * 1.0, 90 * q).c(0, 0, .12, .2, .1, "Oak"); s.b(0, .05, .1, .44, .12, .42, ("Crust", "Leather", "Copper")[i], tilt=-.12).b(0, .08, .5, .32, .12, .34, ("Crust", "Leather", "Copper")[i], tilt=-.12).b(0, .11, .8, .06, .06, .62, "OakDark", tilt=-.12).b(0, -.03, .42, .12, .02, .12, "OakDark", tilt=-.12)
    [s.at(x, s.d * .42 + y, t).chair("ClothRed") for x, y, t in ((-.8, 0, 200), (.1, -.3, 180), (.9, 0, 160))]; [s.at(x, s.d * .42 + .75).c(0, 0, 0, .15, .03, "IronIn").c(0, 0, 0, .015, 1.05, "IronIn", n=5).b(0, 0, 1.02, .42, .03, .3, "Linen", tilt=.3) for x in (-.7, .7)]; s.at(q * (s.w - .4), 1.4).c(0, 0, 0, .30, .55, "ClothRed", n=14).c(0, 0, .55, .31, .03, "Linen", n=14).c(0, 0, .04, .315, .05, "Copper", n=14).c(0, 0, .47, .315, .05, "Copper", n=14); s.at(q * (s.w - .22), s.d * .5, -90 * q).shelf(1.3, 1.5, 4, "books"); s.picture(-q * s.w * .4, s.d - .04, 1.4, .8, .5); s.lamp(0, s.d * .5, .8); s.lamp(q * s.w * .3, s.d - 1.3, .8, .5)
def carver(s):
    q = s.side(); s.at(q * (s.w - .5), s.d * .55, -90 * q).table(2.4, .8, .88); s.b(-.7, 0, .88, .5, .3, .16, "OakLight").b(.1, .1, .88, .16, .16, .34, "Oak").ball(.1, .1, 1.28, .11, "Oak").b(.7, -.1, .88, .4, .07, .06, "IronIn").b(.7, .1, .88, .3, .06, .05, "IronIn"); s.at(q * (s.w - .05), s.d * .55, -90 * q).b(0, 0, 1.3, 2.4, .04, .8, "OakLight"); [s.b(-1 + i * .33, -.05, 1.45, .05, .03, .42, "IronIn" if i % 2 else "OakDark") for i in range(7)]
    s.at(-q * (s.w - .5), s.d - .5).stove(); [s.at(-q * (s.w - .75), s.d * .34 + (i % 4) * .28 + (.14 if i > 3 else 0), 90).b(0, 0, .02 + (i // 4) * .24, .24, 1.1, .22, ("Oak", "OakLight", "OakDark")[i % 3]) for i in range(7)]
    for i, (x, z) in enumerate(((-.6, .5), (.1, .75), (.75, .42))): s.at(x * s.w * .8, s.d - .55).c(0, 0, 0, .20, z * .4, "OakDark").b(0, 0, z * .4, .24, .34, z * .5, "Oak").ball(0, -.08, z * 1.0 + .06, .14, "OakLight").b(-.08, -.05, z * 1.0 + .16, .05, .05, .10, "Oak").b(.08, -.05, z * 1.0 + .16, .05, .05, .10, "Oak")
    [s.at(s.r.uniform(-.5, 1.6) * q, s.d * .55 + s.r.uniform(-1, 1), s.r.uniform(0, 90)).b(0, 0, 0, .10, .04, .012, s.pick("OakLight", "Bread")) for _ in range(26)]; s.at(0, s.d * .5).stool(); s.lamp(q * (s.w - .9), s.d * .55, .7); s.lamp(-q * .8, s.d * .5, .8, .7)
def weaver(s):
    q = s.side(); s.at(q * s.w * .25, s.d - 1.3); [s.b(x, y, 0, .10, .10, 1.9, "OakDark") for x in (-.8, .8) for y in (-.6, .6)]; [s.b(0, y, z, 1.7, .10, .10, "Oak") for y, z in ((-.6, .7), (.6, .7), (-.6, 1.8), (.6, 1.8), (0, 1.35))]; [s.b(x, 0, z, .08, 1.3, .08, "Oak") for x in (-.8, .8) for z in (.72, 1.82)]; [s.b(0, -.55 + i * .16, .80, 1.44, .15, .02, CLOTH[(i * 2) % 6]) for i in range(5)]; [s.b(-.7 + i * .1, .42, .80, .012, .35, .9, "Linen", tilt=.5) for i in range(15)]; s.at(q * s.w * .25, s.d - 2.35).bench(1.2)
    s.at(-q * (s.w - .24), s.d * .55, 90 * q).pine(1.8, 1.92, [.06 + i * .45 for i in range(5)]); [s.ball(-.7 + (i % 5) * .35, -.02, .213 + (i // 5) * .45, .13, CLOTH[(i * 5 + i // 5) % 6]) for i in range(20)]; s.at(q * (s.w - .06), s.d * .38, -90 * q).b(0, 0, .8, 1.3, .03, 1.3, "Linen"); [s.b(0, -.02, .86 + i * .2, 1.3, .03, .10, CLOTH[i]) for i in range(6)]; s.at(0, s.d * .42).rug(2.2, 1.6); s.at(-q * .4, s.d * .42).c(0, 0, 0, .22, .24, "Crust", .27); [s.ball(x, y, .28, .12, CLOTH[i]) for i, (x, y) in enumerate(((-.08, 0), (.1, .06), (.02, -.1)))]; s.at(q * .5, s.d * .42 + .1, 160).chair(); s.lamp(0, s.d * .45, .75); s.lamp(q * s.w * .25, s.d - 2.2, .55, .6)
def dairy(s):
    q = s.side(); s.panel = "ClothGold"; [s.at(g * (s.w - .22), s.d * .66, -90 * g).shelf(2.4, 1.9, 4, "tools" if g != q else "jars") for g in (-q,)]; s.at(q * (s.w - .24), s.d * .60, -90 * q).pine(2.62, 1.75, [.10 + i * .48 for i in range(4)], .42); [s.c(-1.02 + (i % 5) * .5, 0, .13 + (i // 5) * .48, .19, .15, ("ClothGold", "Bread", "ClothRed")[(i + i // 5) % 3], n=16) for i in range(20)]
    s.at(0, s.d - .55).table(1.9, .8, .82).c(-.5, 0, .82, .22, .16, "ClothGold", n=16).b(.1, 0, .82, .5, .3, .03, "OakLight").c(.12, 0, .85, .14, .10, "Bread", n=14).c(.68, .1, .82, .09, .24, "Linen", .06).c(.68, -.15, .82, .09, .24, "Linen", .06); s.at(q * .9, s.d * .36).c(0, 0, 0, .24, .75, "Oak", .17, 12).c(0, 0, .75, .19, .04, "OakDark", n=12).c(0, 0, .79, .025, .6, "OakLight", n=6).c(0, 0, .2, .235, .05, "IronIn", n=12); [s.at(-q * (s.w - .45) , .9 + i * .55).c(0, 0, 0, .19, .5, "Copper", n=12).c(0, 0, .5, .19, .12, "Copper", .11, 12).c(0, 0, .62, .13, .05, "Copper", n=12) for i in range(3)]; s.at(-q * .3, s.d * .40).stool(); s.lamp(0, s.d * .5, .7); s.lamp(0, s.d - 1.2, .7, .5)
def extras(s):   # odds and ends by the door, different in every house
    q = s.side(); y = .55
    for what in s.r.sample(("plant", "crate", "barrel", "coat", "umbrella", "basket", "trolley", "steps", "trolley", "steps"), 3):
        r = dict(plant=.40, coat=.30, umbrella=.20, crate=.34, barrel=.34, basket=.30, trolley=.26, steps=.28)[what]; g = -q if what in ("coat", "umbrella") else q; spot = None
        for side in (g, -g):
            for y in (.52, .95, 1.4, 1.9, 2.5, 3.1, 3.8, 4.5):
                x = side * (s.w - r - .05)
                if spot is None and y < s.d - .6 and not (abs(x - s.door) < .5 + r and y < 1.5) and not (y < .8 and any(turn and abs(x - wx) < r + w / 2 for wx, _, turn, _, _, w in getattr(s.k, "wins", ())) and what in ("coat", "umbrella", "plant")) and not s.busy(x, y, r): spot = (x, y, side)
        if spot is None: continue
        x, y, side = spot; s.at(x, y, -90 * side)
        if what == "plant": s.plant(s.r.uniform(.8, 1.2), s.pick(None, "PetalA", "PetalB"))
        elif what == "crate": s.crate(s.pick("JarA", "Crust", "ClothRed", "ClothGreen"))
        elif what == "barrel": s.barrel()
        elif what == "trolley": s.trolley()
        elif what == "steps": s.steps()
        elif what == "coat": s.hatstand(*s.r.sample(CLOTH, 2))
        elif what == "umbrella": s.c(0, 0, 0, .13, .45, "Copper", .15).c(.03, 0, .1, .04, .75, s.pick(*CLOTH), .015)
        else: s.turned(0, 0, 0, [(.17, 0), (.20, .03), (.235, .16), (.225, .26), (.24, .275), (.225, .29), (.205, .27)], "Crust").green(0, 0, .3, .16, 30, s.pick("PetalA", "PetalB", "Bush"))
THEMES = dict(carver=carver, weaver=weaver, dairy=dairy, tailor=tailor, painter=painter, captain=captain, tearoom=tearoom, music=music, fisher=fisher, bakery=bakery, books=books, tavern=tavern, lantern=lantern, family=family, herbs=herbs)
LAMPS = dict(bakery="dome", carver="dome", tavern="bell", herbs="bell", fisher="bell", books="globe", captain="globe", painter="globe", dairy="globe", tearoom="paper", music="paper", weaver="paper", family="drum", tailor="drum")      # the lantern maker hangs one of each
def free(s, start, wall, z0, z1, deep):
    """Stretches of a wall with nothing in front of them between two heights: wall 1 and -1 are the sides, 0 the back."""
    k, taken = s.k, set()
    for f in k.f[start:]:
        P = [k.v[i] for i in f]; L = [Vector(p) - s.o for p in P]; lo = [min(p[a] for p in L) for a in range(3)]; hi = [max(p[a] for p in L) for a in range(3)]
        if hi[2] < z0 or lo[2] > z1 or (hi[1] < s.d - deep if wall == 0 else wall * (hi[0] if wall > 0 else lo[0]) < s.w - deep): continue
        a = 0 if wall == 0 else 1; taken.update(range(int((lo[a] + 20) * 10 - 1), int((hi[a] + 20) * 10 + 2)))
    if wall == 0 and z1 > .8: [taken.update(range(int((x - w / 2 - .28 + 20) * 10), int((x + w / 2 + .28 + 20) * 10 + 1))) for x, y, turn, _, _, w in getattr(k, "wins", ()) if turn == 0]
    a, b = (-s.w + .25, s.w - .25) if wall == 0 else (.75, s.d - .25); out, x0 = [], None
    for i in range(int((a + 20) * 10), int((b + 20) * 10) + 1):
        if i in taken: out += [(x0, i / 10 - 20)] if x0 is not None else []; x0 = None
        elif x0 is None: x0 = i / 10 - 20
    return out + ([(x0, b)] if x0 is not None else [])
def dress(s, start):
    """Nobody leaves a wall bare: seats and side tables where there is room for them, then shelves, clocks, pegs and plates above."""
    wall = lambda w, t: s.at(t, s.d - .035, 0) if w == 0 else s.at(w * (s.w - .035), t, -90 * w)
    low = [(b - a, w, a, b) for w in (1, -1) for a, b in free(s, start, w, .05, 1.1, .75) if b - a > 1.5]; s.q.shuffle(low)
    for i, (l, w, a, b) in enumerate(low[:3]):
        t = (a + b) / 2 + s.q.uniform(-.15, .15) * (l - 1.4); wall(w, t); s.settle(min(1.5, l - .3)) if i % 2 == 0 else s.side_table(min(1.0, l - .4))
    todo = s.q.sample(("clock", "pegs", "ledge", "plates"), 4); n = 0
    for w in (1, -1, 0):
        for a, b in free(s, start, w, 1.0, 2.25, .45):
            m = max(1, int((b - a) / 1.55))
            for j in range(m):
                l = (b - a) / m; t = a + (j + .5) * l + s.q.uniform(-.06, .06)
                if l < .65: continue
                what = todo[n % 4]; n += 1; wall(w, t)
                if what == "clock" or l < .95: s.clock(1.92) if what == "clock" else s.picture(s.p.x - s.o.x, s.p.y - s.o.y, 1.5, .42, .54, 0 if w == 0 else -90 * w)
                elif what == "pegs": s.pegs(min(1.1, l - .15), 1.72)
                elif what == "plates": s.plates(1.80)
                else: s.ledge(min(1.15, l - .15), 1.60)
def clipping(s, start):
    """Does any piece of furniture cut into another one, into the walls, or stand in the door or a window? Prints what it finds."""
    from mathutils.bvhtree import BVHTree
    k = s.k; M = [m for m in k.marks if m[0] >= start] + [(len(k.f), 0, 0, 0)]; part, G = "theme", []
    for a, b in zip(M, M[1:]):
        if isinstance(a[3], str): part = a[3]
        if b[0] - a[0] < 1: continue
        F = [f for f, m in zip(k.f[a[0]:b[0]], k.m[a[0]:b[0]]) if k.names[m] not in SOFT]
        if not F: continue
        ids = sorted({i for f in F for i in f}); at = {j: n for n, j in enumerate(ids)}; V = [Vector(k.v[i]) - s.o for i in ids]; lo = [min(v[c] for v in V) for c in range(3)]; hi = [max(v[c] for v in V) for c in range(3)]
        if hi[2] < .05: continue        # a rug: everything may stand on it
        names = {}; [names.__setitem__(k.names[m], names.get(k.names[m], 0) + 1) for m in k.m[a[0]:b[0]]]; G.append((f"{part}@{a[1]:.2f},{a[2]:.2f} [{hi[0] - lo[0]:.1f}x{hi[1] - lo[1]:.1f}x{hi[2]:.1f} {max(names, key=names.get)}]", V, BVHTree.FromPolygons(V, [[at[i] for i in f] for f in F]), lo, hi, [[at[i] for i in f] for f in F]))
    own = [f for f, m in zip(k.f[:start], k.m[:start]) if k.names[m].startswith(("Rafter", "Ceiling", "Wp", "Wain", "PaintWhite", "White", "Floor"))]; ids = sorted({i for f in own for i in f}); at = {j: n for n, j in enumerate(ids)}; HV = [Vector(k.v[i]) - s.o for i in ids]; HF = [[at[i] for i in f] for f in own]; HT = BVHTree.FromPolygons(HV, HF) if own else None
    say = lambda *a: print("CLIP", s.theme, *a)
    for i, (n, V, T, lo, hi, F) in enumerate(G):
        out = max(-s.w - lo[0], hi[0] - s.w, hi[1] - s.d, -.02 - lo[1])
        if out > .03: say(f"{out * 100:.0f} cm into a wall:", n)
        if lo[0] < s.door + .5 and hi[0] > s.door - .5 and lo[1] < 1.05 and lo[2] < 1.9: say("in the doorway:", n)
        for x, y, turn, z0, z1, w in getattr(k, "wins", ()):
            if "comforts" not in n and hi[2] > z0 + .12 and lo[0] < x + w / 2 and hi[0] > x - w / 2 and (lo[1] < .30 if turn else hi[1] > y - .30): say("in front of a window:", n); k.blocked = getattr(k, "blocked", set()) | {(x, y)}
        hits = T.overlap(HT) if HT else []
        if hits:
            A = [V[q] for a, _ in hits for q in F[a]]; B = [HV[q] for _, b in hits for q in HF[b]]; deep = min(min(max(p[c] for p in A), max(p[c] for p in B)) - max(min(p[c] for p in A), min(p[c] for p in B)) for c in range(3))
            if deep > .012 and hi[2] < s.top - .1 and not (hi[2] > s.h - .1 and hi[0] - lo[0] < .7): say(f"{deep * 100:.0f} cm into the house ({len(hits)} faces, z {min(p[2] for p in A):.2f}-{max(p[2] for p in A):.2f}):", n)
        for n2, V2, T2, lo2, hi2, F2 in G[i + 1:]:
            box = [min(hi[c], hi2[c]) - max(lo[c], lo2[c]) for c in range(3)]
            if min(box) < .004: continue
            hits = T.overlap(T2)
            if not hits: continue
            # how deep: the smallest side of the space their crossing faces share
            A = [V[q] for a, _ in hits for q in F[a]]; B = [V2[q] for _, b in hits for q in F2[b]]; deep = min(min(max(p[c] for p in A), max(p[c] for p in B)) - max(min(p[c] for p in A), min(p[c] for p in B)) for c in range(3))
            if deep > .012: say(f"{deep * 100:.0f} cm, {len(hits)} faces:", n, "<>", n2)
def comforts(s):
    """What makes it a home: curtains at the street windows, and here and there a string of lights or a soft chair."""
    for x, y, turn, z0, z1, w in getattr(s.k, "wins", ()): e = [max(.02, min(.17, s.w - .06 - w / 2 - g * x)) for g in (-1, 1)]; s.at(x, y, turn).drapes(w, z0, z1, ends=e if turn == 0 else e[::-1])
    n = s.k.ceil[0]; D = s.d + .68; y = .3 + (D - .6) * 1.5 / n - .32
    if s.theme in ("family", "tearoom", "books", "painter", "weaver", "music", "tailor"): s.at(0, 0).fairy(-s.w + .1, 0, y + .11, s.h + .06).fairy(0, s.w - .1, y + .11, s.h + .06)
def furnish(k, leaf, theme, org, w, d, h, door, seed): s = Room(k, leaf, org, w, d, h, door, seed, theme); start = s.start = len(k.f); THEMES[theme](s); s.at(max(-s.w + .6, min(s.w - .6, s.door)), .95).rug(1.0, 1.3); s.k.marks.append((len(k.f), 0, 0, "extras")); extras(s); s.k.marks.append((len(k.f), 0, 0, "dress")); dress(s, start); s.k.marks.append((len(k.f), 0, 0, "comforts")); comforts(s); clipping(s, start); return s.lamps
