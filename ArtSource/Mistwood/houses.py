# Lanternwake - Mistwood/houses.py
# Mistwood's buildings, after Norway and Sweden: Bergen's wharf row (narrow gables shoulder to shoulder), red fishermen's
# cabins on posts over the water, log storehouses on legs, turf roofs, and a tarred stave hall with dragon heads.
# Our own designs, not copies of real buildings. The front of every building faces y-.
from kit import *
import numpy as np
from mathutils import noise
from kit import model
UP = Vector((0, 0, 1))
def tufts(k, p, n, spread):
    for i in range(n): a = random.uniform(0, 3.14); q = Vector(p) + Vector((random.uniform(-1, 1) * spread[0], random.uniform(-1, 1) * spread[1], 0)); s = Vector((math.cos(a), math.sin(a), 0)) * .34; k.card("Turfy", random.choice(("Grass", "Grass", "Flowers", "Tall")), [q - UP * .05, q + UP * random.uniform(.24, .42)], [s, s], along="v", puff=UP)
def roof(k, w, d, z, up, over, n, edge="White", ridge=True, thick=0.22, y0=0.0):
    """A steep gabled roof along y. Turf ones grow grass, held in by a log along the eaves."""
    a = math.atan2(up, w / 2); l = math.hypot(up, w / 2) + over; turf = n == "Turf"; thick = .30 if turf else thick
    for s in (1, -1):
        c = Vector((s * (w / 4 + over * math.cos(a) / 2), y0, z + up / 2 - over * math.sin(a) / 2 + thick / 2)); k.box(c, (l, d + over * 1.6, thick), n, roll=s * a)
        for y in (-1, 1): k.box(c + Vector((0, y * (d / 2 + over * .8 + .05), .02)), (l + .12, .09, thick + .16), edge, roll=s * a)
        if turf:
            e = Vector((s * (w / 2 + over * math.cos(a)), y0, z - over * math.sin(a) + thick * .75)); k.tube(e + Vector((0, -d / 2 - over * .8, 0)), e + Vector((0, d / 2 + over * .8, 0)), .11, .11, "OldWood", 6)
            for i in range(int(d * 2.2)): t = random.uniform(.05, .97); p = Vector((s * t * (w / 2 + over * .7), y0 + random.uniform(-d / 2, d / 2), z + up - t * (up + over * math.sin(a) * .7) + thick * 1.15)); tufts(k, p, 1, (0, 0))
    if ridge and not turf: k.box((0, y0, z + up + thick * .9), (.30, d + over * 1.6, .16), edge)
    if turf: tufts(k, (0, y0, z + up + thick), int(d * 1.3), (.12, d / 2))
def gable(k, w, y0, y1, z, up, n): k.hull([[Vector((-w / 2, y, z)), Vector((w / 2, y, z)), Vector((0, y, z + up))] for y in (y0, y1)], n)
def window(k, x, y, z, side, w=.78, t=1.15, frame="White", glow="Glass"):
    """Small panes in a wide painted frame: two across, three down."""
    dx, dy = side; B = lambda a, b, h, r, n: k.box((x + dx * .02 + (a if dy else 0), y + dy * .02 + (0 if dy else a), z + b), ((h[0], r, h[1]) if dy else (r, h[0], h[1])), n); B(0, 0, (w, t), .10, glow)
    for s in (1, -1): B(s * (w / 2 + .06), 0, (.13, t + .24), .17, frame); B(0, s * (t / 2 + .06), (w + .24, .13), .17, frame)
    B(0, 0, (.05, t), .14, frame); B(0, t / 6, (w, .045), .14, frame); B(0, -t / 6, (w, .045), .14, frame); B(0, t / 2 + .15, (w + .36, .06), .26, frame); B(0, -t / 2 - .13, (w + .30, .05), .24, frame)
def door(k, x, y, z, n="Plank", lamp=True):
    k.box((x, y, z + 1.0), (1.28, .14, 2.24), "White"); k.box((x, y - .03, z + .98), (1.0, .16, 2.0), n); k.box((x, y - .10, z + 1.55), (.42, .08, .42), "Glass"); k.box((x + .36, y - .13, z + .95), (.06, .10, .16), "Iron"); k.box((x, y - .12, z + 2.18), (1.5, .34, .08), "White"); k.box((x, y - .55, z - .14), (1.6, .95, .3), "Carved")
    if lamp: k.box((x + .95, y - .22, z + 1.78), (.17, .17, .28), "Lamp"); k.box((x + .95, y - .14, z + 1.98), (.24, .34, .05), "Iron"); k.box((x + .95, y - .22, z + 1.61), (.21, .21, .05), "Iron")
def chimney(k, x, y, z, t): k.box((x, y, z + t / 2), (.74, .74, t), "Stone"); k.box((x, y, z + t), (.92, .92, .16), "Carved"); k.box((x, y, z + t + .22), (.5, .5, .3), "Iron")
def dragon(k, y, z, s, n="Tarred", r=.13):
    """A carved dragon head rearing from a gable peak."""
    P = [(0, y - s * .3, z - .2), (0, y + s * .55, z + .35), (0, y + s * .80, z + 1.0), (0, y + s * 1.25, z + 1.42)]; k.pole(P[:2] + [(0, y + s * .74, z + .68)] + P[2:], [r, r, r * .9, r * .8, r * .62], n, 6); k.tube(P[3], (0, y + s * 1.78, z + 1.30), r * .95, r * .35, n, 6); k.tube((0, y + s * 1.2, z + 1.46), (0, y + s * .92, z + 1.85), r * .4, .01, n, 4)
def house(k, w, d, tall, up, wall, top, floors=1, porch=False, trim="White", logs=False):
    k.box((0, 0, -.65), (w + .30, d + .30, 2.5), "Stone"); b = .6; k.box((0, 0, b + tall / 2), (w, d, tall), wall); gable(k, w, -d / 2, d / 2, b + tall, up, wall); roof(k, w, d, b + tall, up, .55, top, trim if not logs else "OldWood")
    if logs:
        for z in range(int(tall / .42)):
            h = .82 + z * .42; [k.tube((s * w / 2, -d / 2 - .38, h), (s * w / 2, d / 2 + .38, h), .21, .21, "Logs", 7) for s in (1, -1)]; [k.tube((-w / 2 - .38, s * d / 2, h + .2), (w / 2 + .38, s * d / 2, h + .2), .21, .21, "Logs", 7) for s in (1, -1)] if h + .4 < b + tall else None
    else:
        [k.box((sx * w / 2, sy * d / 2, b + tall / 2), (.22, .22, tall), trim) for sx in (1, -1) for sy in (1, -1)]; k.box((0, 0, b + .06), (w + .12, d + .12, .14), trim); [k.box((0, sy * (d / 2 + .02), b + tall), (w, .10, .16), trim) for sy in (1, -1)]
    o = .26 if logs else .03; door(k, 0, -d / 2 - .05 - (.2 if logs else 0), b, "Plank" if wall != "Tar" else "Red")
    for f in range(floors):
        z = b + 1.45 + f * 2.5; [window(k, 0, -d / 2 - o, z, (0, -1)) for _ in range(1) if f]
        for sx in (1, -1):
            if w > 5: window(k, sx * w * .32, -d / 2 - o, z, (0, -1))
            window(k, sx * w * .25, d / 2 + o, z, (0, 1)); [window(k, sx * (w / 2 + o), y, z, (sx, 0)) for y in ((-d * .27, d * .27) if d > 6 else (0,))]
    window(k, 0, -d / 2 - .03, b + tall + up * .36, (0, -1), .62, .85); chimney(k, w * .2, d * .22, b + tall + up * .45, up * .85)
    if porch: k.box((0, -d / 2 - 1.0, b + 2.80), (3.0, 2.1, .14), top, tilt=.22); k.box((0, -d / 2 - 1.05, b - .12), (2.9, 2.0, .16), "Plank"); [k.box((s * 1.3, -d / 2 - 1.85, b + 1.15), (.14, .14, 2.7), trim) for s in (1, -1)]; [k.box((s * 1.3, -d / 2 - 1.0, b + .85), (.08, 1.7, .08), trim) for s in (1, -1)]; [k.box((s * 1.3, -d / 2 - .45 - i * .28, b + .42), (.06, .06, .85), trim) for s in (1, -1) for i in range(6)]
@model
def House_Tar(k): house(k, 6.2, 8.4, 2.8, 3.5, "Tar", "Turf")
@model
def House_Red(k): house(k, 6.0, 7.6, 2.7, 3.3, "Red", "Shingle", porch=True)
@model
def House_Ochre(k): house(k, 6.6, 8.0, 5.1, 3.2, "Ochre", "Shingle", floors=2)
@model
def House_Sage(k): house(k, 5.6, 7.2, 4.9, 3.6, "Sage", "Turf", floors=2, porch=True)
def wharf(k, w, wall, tall, up, hoist, trim="White"):
    """One house of the wharf row: tall and narrow, gable to the water, with a hoist to swing cargo up to the loft."""
    d = 11.0; F = -d / 2; k.box((0, 0, -1.0), (w - .1, d, 2.1), "Stone"); k.box((0, 0, tall / 2), (w - .06, d, tall), wall); gable(k, w - .06, F, -F, tall, up, wall); roof(k, w - .1, d, tall, up, .30, "Shingle", trim); [k.box((s * (w / 2 - .12), F - .02, tall / 2), (.20, .10, tall), trim) for s in (1, -1)]
    for z in (2.75, 5.25): k.box((0, F - .03, z), (w - .1, .14, .18), trim) if z < tall + .3 else None
    s = 1 if hoist else -1; door(k, -s * w * .24, F - .05, .05, "Green" if wall != "Sage" else "Red"); window(k, s * w * .20, F - .03, 1.5, (0, -1), 1.35, 1.25)
    for f in range(1, int(tall / 2.4)): [window(k, x * w * .29, F - .03, 1.45 + f * 2.5, (0, -1), .74, 1.2) for x in (-1, 0, 1)]
    z = tall + up * .20; [window(k, x * w * .17, F - .03, z + .45, (0, -1), .62, 1.0) for x in (1, -1)] if not hoist else (k.box((0, F - .05, z + .5), (1.15, .12, 1.7), trim), k.box((0, F - .08, z + .5), (.92, .14, 1.5), "Plank"), k.box((0, F - .7, tall + up * .74), (.16, 1.7, .18), "OldWood"), k.tube((0, F - 1.35, tall + up * .72), (0, F - 1.35, tall * .55), .02, .02, "Rope", 4), k.box((0, F - 1.35, tall * .55 - .3), (.55, .55, .5), "Plank"))
    [window(k, x * w * .25, -F + .03, 1.5 + f * 2.5, (0, 1)) for x in (1, -1) for f in range(int(tall / 2.4))]; chimney(k, w * .18, 2.6, tall + up * .5, up * .8)
@model
def Wharf_Red(k): wharf(k, 5.9, "Red", 5.3, 4.1, True)
@model
def Wharf_Ochre(k): wharf(k, 5.9, "Ochre", 5.6, 3.7, False)
@model
def Wharf_Cream(k): wharf(k, 5.9, "Cream", 5.2, 4.3, True, "Sage")
@model
def Wharf_Rust(k): wharf(k, 5.9, "Rust", 7.5, 3.6, False)
@model
def Wharf_Sage(k): wharf(k, 5.9, "Sage", 5.4, 4.0, True)
@model
def Quay(k):    # the timber front the wharf row stands on: one house wide (0 = the water)
    [k.box((-2.95 + (i + .5) * .59, 0, 1.12), (.55, 7.0, .14), "OldWood") for i in range(10)]; [k.box((0, y, .95), (5.9, .24, .24), "Tarred") for y in (-3.2, 0, 3.0)]; k.box((0, -3.45, 1.02), (5.9, .16, .5), "Tarred"); [k.tube((x, y, -5), (x, y, 1.0 if y > -3 else 1.9), .19, .17, "Tarred", 7) for x in (-2.4, .5) for y in (-3.4, -.6)]; [k.box((s, -3.6, .2), (.09, .12, 2.4), "OldWood") for s in (1.6, 2.1)]; [k.box((1.85, -3.62, -.6 + i * .4), (.5, .07, .07), "OldWood") for i in range(5)]
@model
def Rorbu(k):   # Kelpwick: a red fisherman's cabin on posts, back on the land, front over the water (0 = the water)
    [k.tube((x, y, -5), (x, y, 1.45), .17, .15, "OldWood", 6) for x in (-2.7, 0, 2.7) for y in (-6.0, -3.4, -.4, 2.6)]; [k.tube((-2.7, y, -.4), (2.7, y, 1.3), .07, .07, "OldWood", 5) for y in (-6.0, -.4)]; k.box((0, -1.6, 1.45), (6.4, 9.6, .22), "Plank"); b, w, d, tall, up = 1.56, 5.0, 6.4, 2.6, 2.9; k.box((0, 0, b + tall / 2), (w, d, tall), "Red"); gable(k, w, -d / 2, d / 2, b + tall, up, "Red"); roof(k, w, d, b + tall, up, .5, "Turf")
    [k.box((sx * w / 2, sy * d / 2, b + tall / 2), (.2, .2, tall), "White") for sx in (1, -1) for sy in (1, -1)]; door(k, -.9, -d / 2 - .05, b, "White"); window(k, 1.15, -d / 2 - .03, b + 1.45, (0, -1), 1.0, 1.1); window(k, 0, -d / 2 - .03, b + tall + .9, (0, -1), .6, .8); [window(k, s * (w / 2 + .03), y, b + 1.45, (s, 0)) for s in (1, -1) for y in (-1.5, 1.5)]; window(k, 0, d / 2 + .03, b + 1.45, (0, 1)); chimney(k, .9, 1.5, b + tall + up * .5, 1.9)
    [k.box((x, -6.3 if x else -6.3, b + .5), (.1, .1, 1.0), "White") for x in (-3.1, -1.5, 0, 1.5, 3.1)]; k.box((0, -6.3, b + 1.0), (6.3, .09, .09), "White"); [k.box((s * 3.1, -4.75, b + 1.0), (.09, 3.1, .09), "White") for s in (1, -1)]; [k.blob((2.4, -5.4 + i * .5, b + .25), (.24, .24, .24), ("Ochre", "Red", "White")[i], i) for i in range(3)]; k.tube((-2.6, -3.35, b + .2), (-2.6, -3.35, b + 2.2), .03, .03, "OldWood", 4)
@model
def Fishrack(k):    # cod drying in the wind
    for y in (-3, 0, 3): k.tube((-1.9, y, -.2), (.25, y, 3.7), .08, .06, "OldWood", 5); k.tube((1.9, y, -.2), (-.25, y, 3.7), .08, .06, "OldWood", 5)
    for z, x in ((3.35, 0), (2.5, .55), (2.5, -.55), (1.7, 1.0), (1.7, -1.0)):
        k.tube((x, -3.6, z), (x, 3.6, z), .055, .05, "OldWood", 5)
        for i in range(17): y = -3.3 + i * .41 + random.uniform(-.06, .06); l = random.uniform(.5, .75); k.hull([[Vector((x + sx * .035, y + sy * q, z - t)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for q, t in ((.03, .02), (.11, l * .45), (.09, l * .8), (.03, l))], "Fish")
@model
def Stabbur(k):     # a log storehouse on legs, the upper floor jutting out over a carved gallery
    for x in (-1.6, 1.6):
        for y in (-1.9, 1.9): k.box((x, y, -.1), (.8, .8, .8), "Stone"); k.hull([[Vector((x + math.cos(t) * r, y + math.sin(t) * r, z)) for t in (i * math.pi / 4 for i in range(8))] for z, r in ((.3, .20), (.75, .24), (.95, .42), (1.05, .42))], "Tarred")
    b = 1.05; k.box((0, 0, b + 1.05), (3.6, 4.2, 2.1), "Logs"); [k.tube((s * 1.8, -2.45, b + .2 + i * .38), (s * 1.8, 2.45, b + .2 + i * .38), .19, .19, "Logs", 7) for s in (1, -1) for i in range(6)]; [k.tube((-2.15, s * 2.1, b + .38 + i * .38), (2.15, s * 2.1, b + .38 + i * .38), .19, .19, "Logs", 7) for s in (1, -1) for i in range(5)]
    z = b + 2.2; k.box((0, 0, z), (5.0, 5.8, .22), "Tarred"); k.box((0, .35, z + 1.05), (4.4, 4.5, 2.0), "Tar"); gable(k, 4.4, -1.9, 2.6, z + 2.05, 2.0, "Tar"); roof(k, 4.9, 5.6, z + 2.05, 2.3, .55, "Turf", "Tarred"); k.box((0, -2.8, z + .95), (5.0, .12, .12), "Ochre"); k.box((0, -2.8, z + .2), (5.0, .12, .12), "Ochre")
    for i in range(13): x = -2.35 + i * .392; k.hull([[Vector((x + sx * r, -2.8 + sy * .035, z + h)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for h, r in ((.22, .13), (.42, .05), (.58, .15), (.74, .05), (.94, .13))], "Ochre")
    [k.box((s * 2.35, -2.8, z + 1.1), (.18, .18, 2.0), "Tarred") for s in (1, -1)]; k.box((0, -2.14, b + .95), (1.1, .12, 1.7), "Ochre"); k.box((0, -2.18, b + .95), (.85, .12, 1.55), "Tarred"); [k.box((0, -2.75 - i * .32, .75 - i * .3), (1.2, .42, .24), "Carved") for i in range(2)]; dragon(k, -3.1, z + 4.4, -.6, "Tarred", .09)
@model
def Cabin(k): house(k, 5.4, 6.4, 2.5, 3.0, "Logs", "Turf", porch=True, trim="OldWood", logs=True)       # Fernhollow
@model
def Turfhouse(k):   # Turfell: sunk in the hill, only its front showing
    size = lambda y: float(np.interp(y, (-3.3, -1, 2.5, 4.4, 5.6), (1, 1.03, 1, .82, .5))); lump = lambda a, y: 1 + .13 * noise.noise(Vector((math.cos(a) * 1.7, y * .42, math.sin(a) * 1.7))) * min(1, (y + 3.3) / 1.5)
    top = lambda a, y: Vector((math.cos(a) * 4.6 * size(y) * lump(a, y), y, max(-.8, math.sin(a) * 4.0 * size(y) * lump(a, y)))); k.hull([[top(i * math.pi / 22, y) for i in range(23)] + [Vector((-4.7 * size(y), y, -1.3)), Vector((4.7 * size(y), y, -1.3))] for y in (-3.3, -2.5, -1.7, -.9, 0, .9, 1.7, 2.5, 3.4, 4.4, 5.1, 5.6)], "Turf", smooth=True)
    for i in range(300):      # shaggy: long grass all over, and a fringe hanging over the front
        fringe = i < 60; a = random.uniform(.10, 3.04); y = -3.34 if fringe else random.uniform(-3.2, 5.2); n = Vector((math.cos(a), 0, math.sin(a))); d = (n * .35 + Vector((0, -.8, -.25)) if fringe else n * .6 + UP * .7).normalized(); p = top(a, y); t = random.uniform(.30, .60); s = Vector((-math.sin(a), 0, math.cos(a))) if fringe else Vector((math.cos(i), math.sin(i), 0)); s = s * random.uniform(.28, .44); k.card("Turfy", random.choice(("Grass", "Tall", "Tall", "Grass", "Flowers")), [p - n * .06, p + d * t], [s, s], along="v", puff=n + UP * .4, tips=(0, 1))
    k.box((0, -3.45, .8), (6.2, .5, 3.4), "Stone"); k.box((0, -3.62, 1.35), (4.4, .34, 2.7), "Tar"); gable(k, 4.6, -3.79, -3.1, 2.7, 1.55, "Tar"); a = math.atan2(1.55, 2.3); [k.box((s * 1.25, -3.6, 3.56), (3.1, .7, .14), "OldWood", roll=s * a) for s in (1, -1)]; door(k, 0, -3.84, .1, "Red"); [window(k, s * 1.45, -3.80, 1.55, (0, -1), .66, .95) for s in (1, -1)]; window(k, 0, -3.80, 3.25, (0, -1), .5, .5); chimney(k, .8, 1.5, 3.4, 1.4); dragon(k, -3.7, 4.2, -.55, "OldWood", .08)
@model
def Stilthouse(k):  # Stillmere: on legs over the lake (0 = the water)
    [k.tube((x, y, -7), (x, y, 1.5), .19, .16, "OldWood", 6) for x in (-3, 0, 3) for y in (-4.4, 0, 3.6)]; k.box((0, -.6, 1.5), (7.4, 9.8, .24), "Plank"); b, w, d, tall, up = 1.6, 5.2, 6.4, 2.6, 3.4; k.box((0, .5, b + tall / 2), (w, d, tall), "Tar"); gable(k, w, -d / 2 + .5, d / 2 + .5, b + tall, up, "Tar"); roof(k, w, d, b + tall, up, .7, "Shingle", "OldWood", y0=.5); [k.box((sx * w / 2, .5 + sy * d / 2, b + tall / 2), (.2, .2, tall), "OldWood") for sx in (1, -1) for sy in (1, -1)]
    door(k, 0, -2.75, b, "Blue"); [window(k, s * 1.75, -2.73, b + 1.5, (0, -1), .7, 1.0) for s in (1, -1)]; [window(k, s * 2.63, y, b + 1.45, (s, 0)) for s in (1, -1) for y in (-1.1, 2.1)]; [window(k, s * 1.2, 3.73, b + 1.45, (0, 1)) for s in (1, -1)]; window(k, 0, 3.73, b + tall + 1.1, (0, 1), .6, .8); window(k, 0, -2.73, b + tall + 1.1, (0, -1), .6, .8); chimney(k, 1.0, 1.8, b + tall + up * .4, 2.6); dragon(k, -3.2, b + tall + up + .1, -.6, "OldWood", .09)
    for x in (-3.6, 3.6): k.box((x, -.6, 2.5), (.1, 9.6, .1), "OldWood"); k.box((x, -.6, 2.1), (.06, 9.6, .06), "OldWood"); [k.box((x, y, 2.05), (.12, .12, 1.0), "OldWood") for y in (-5.3, -2.6, 0, 2.6, 4.2)]
@model
def Fishhut(k):     # small, with a net drying beside
    house(k, 4.4, 5.6, 2.4, 2.6, "Red", "Shingle"); [k.box((3.6, y, 1.2), (.12, .12, 2.8), "OldWood") for y in (-2, 2)]; [k.box((3.6, 0, z), (.05, 4.2, .05), "Rope") for z in (1.0, 1.4, 1.8, 2.2, 2.5)]; [k.box((3.6, -1.9 + i * .38, 1.75), (.03, .03, 1.5), "Rope") for i in range(11)]
@model
def Hall(k):        # Mossbarrow's stave hall: roof upon roof, tarred black, dragons on the gables
    rect = lambda w, d, z: [Vector((x * w / 2, y * d / 2, z)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; b = .7; k.box((0, 0, -.7), (16.0, 21.6, 2.7), "Stone"); k.box((0, 0, b + 1.05), (15.0, 20.6, 1.0), "Tar"); [k.box((sx * 7.4, y, b + 1.7), (.26, .26, 2.6), "Tarred") for sx in (1, -1) for y in (-10.2, -6.8, -3.4, 0, 3.4, 6.8, 10.2)]; [k.box((x, sy * 10.2, b + 1.7), (.26, .26, 2.6), "Tarred") for sy in (1, -1) for x in (-5, -2.4, 2.4, 5)]
    k.hull([rect(16.6, 22.2, b + 2.75), rect(16.6, 22.2, b + 2.95), rect(11.4, 17.0, b + 4.7)], "Shingle"); k.box((0, 0, b + 3.6), (11.0, 16.6, 5.0), "Tar"); k.hull([rect(12.6, 18.2, b + 6.0), rect(12.6, 18.2, b + 6.2), rect(7.6, 13.2, b + 8.6)], "Shingle"); k.box((0, 0, b + 9.0), (7.2, 12.8, 3.4), "Tar"); gable(k, 7.2, -6.4, 6.4, b + 10.7, 4.6, "Tar"); roof(k, 7.2, 12.8, b + 10.7, 4.6, .75, "Shingle", "Tarred")
    k.box((0, 0, b + 15.2), (3.4, 3.4, 3.6), "Tar"); k.hull([rect(4.6, 4.6, b + 16.8), rect(4.6, 4.6, b + 17.0), rect(2.3, 2.3, b + 18.6)], "Shingle"); k.box((0, 0, b + 19.2), (2.0, 2.0, 1.6), "Tar"); k.cone((0, 0, b + 19.9), 1.9, 6.0, "Shingle", 4); k.box((0, 0, b + 26.2), (.12, .12, 1.4), "Iron"); k.box((0, 0, b + 26.6), (.7, .06, .4), "Ochre")
    [dragon(k, s * 7.2, b + 15.4, s * 1.5, "Tarred", .20) for s in (1, -1)]
    gable(k, 4.4, -13.4, -8, b + 3.2, 3.2, "Tar"); roof(k, 4.4, 5.0, b + 3.2, 3.2, .5, "Shingle", "Tarred", y0=-10.9); dragon(k, -13.4, b + 6.5, -1.1, "Tarred", .15); [k.pole([(s * 1.95, -13.1, b - .5), (s * 1.95, -13.1, b + 1.6), (s * 1.95, -13.1, b + 3.3)], [.24, .19, .24], "Tarred", 8) for s in (1, -1)]; k.box((0, -10.5, b + 1.55), (3.6, .3, 3.5), "Tar"); door(k, 0, -10.7, b, "Red"); k.box((0, -10.72, b + 2.75), (1.5, .16, .5), "Glass"); [k.box((0, -13.2 - i * .4, b - .15 - i * .22), (4.6, .5, .3), "Carved") for i in range(3)]
    [window(k, s * 5.53, y, b + 5.2, (s, 0), .6, .9, "Ochre") for s in (1, -1) for y in (-6, -3, 0, 3, 6)]; [window(k, s * 3.63, y, b + 9.4, (s, 0), .6, .9, "Ochre") for s in (1, -1) for y in (-4, 0, 4)]; [window(k, x, -8.33, b + 5.2, (0, -1), .6, .9, "Ochre") for x in (-4, 4)]; window(k, 0, -6.43, b + 10.8, (0, -1), 1.3, 1.9, "Ochre"); [window(k, x, -6.43, b + 9.5, (0, -1), .6, .9, "Ochre") for x in (-2.2, 2.2)]
@model
def Mill(k):        # a watermill by the river: the wheel hangs on its +x side
    house(k, 6.4, 8.0, 4.8, 3.4, "Red", "Turf", floors=2)
    for i in range(12): a = i * math.pi / 6; k.box((3.95, math.cos(a) * 2.35, .4 + math.sin(a) * 2.35), (1.0, .10, .85), "Plank", tilt=a); k.tube((3.95, 0, .4), (3.95, math.cos(a) * 2.5, .4 + math.sin(a) * 2.5), .06, .06, "OldWood", 4)
    k.tube((3.0, 0, .4), (4.7, 0, .4), .2, .2, "Iron", 8)
    for x in (3.55, 4.35): [k.tube((x, math.cos(i * math.pi / 9) * 2.4, .4 + math.sin(i * math.pi / 9) * 2.4), (x, math.cos((i + 1) * math.pi / 9) * 2.4, .4 + math.sin((i + 1) * math.pi / 9) * 2.4), .08, .08, "OldWood", 4) for i in range(18)]
@model
def Woodpile(k): [k.tube((-.9, -.95 + j * .27 + (i % 2) * .13, .14 + i * .23), (.9, -.95 + j * .27 + (i % 2) * .13, .14 + i * .23), .13, .13, "BirchBark" if (i + j) % 3 else "Bark", 7) for i in range(5) for j in range(8 - i % 2)]; k.box((0, 0, 1.45), (2.3, 2.5, .09), "Shingle", tilt=.10)
@model
def Barrels(k):
    for x, y, t in ((0, 0, 1), (.75, .2, .9), (.3, .75, .8)): q = lambda r, z: [Vector((x + math.cos(i * math.pi / 6) * r, y + math.sin(i * math.pi / 6) * r, z)) for i in range(12)]; k.hull([q(.28, 0), q(.36, .45 * t), q(.28, .95 * t)], "Plank"); [k.hull([q(.345, z * t), q(.350, (z + .07) * t)], "Iron") for z in (.22, .62)]
    k.box((-.8, .3, .32), (.75, .75, .7), "OldWood", turn=.3)
@model
def Fence(k):       # a slanted-pole fence (skigard), one 3 m length along x
    for x in (-1.5, 0): [k.tube((x, y, -.3), (x + .02, y, 1.45), .045, .035, "OldWood", 5) for y in (-.09, .09)]
    for i in range(9): x = -2.35 + i * .36; k.tube((x, random.uniform(-.03, .03), -.05), (x + 1.95, random.uniform(-.03, .03), 1.22 + random.uniform(-.08, .10)), .042, .03, "OldWood", 5)
@model
def Washing(k):
    [k.tube((x, 0, -.2), (x, 0, 2.3), .06, .05, "OldWood", 5) for x in (-2.4, 2.4)]; k.tube((-2.4, 0, 2.2), (2.4, 0, 2.2), .015, .015, "Rope", 4)
    for i, (n, w, t) in enumerate((("White", .9, 1.1), ("Red", .6, .8), ("Blue", .75, 1.0), ("Ochre", .6, .7), ("White", .7, 1.2))): c = -1.9 + i * .93; k.hull([[Vector((c + sx * w / 2, sy * .015 + b, z)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for z, b in ((2.19 - t, .16), (2.19 - t * .5, .05), (2.19, 0))], n)
@model
def Well(k):
    q = lambda r, z: [Vector((math.cos(i * math.pi / 7) * r, math.sin(i * math.pi / 7) * r, z)) for i in range(14)]; k.hull([q(1.15, -.4), q(1.1, .85)], "Stone"); k.hull([q(1.2, .85), q(1.2, 1.0)], "Carved"); k.hull([q(.85, 1.001), q(.85, 1.004)], "Iron"); [k.box((s * 1.0, 0, 1.7), (.15, .15, 1.7), "OldWood") for s in (1, -1)]; k.tube((-1.05, 0, 2.1), (1.05, 0, 2.1), .09, .09, "Plank", 6); roof(k, 1.8, 2.0, 2.4, .9, .3, "Turf", "OldWood"); k.tube((0, 0, 2.1), (0, 0, 1.45), .015, .015, "Rope", 4); k.hull([q(.16, 1.15)[::2], q(.2, 1.45)[::2]], "Plank")
@model
def LampPost(k): k.box((0, 0, .1), (.5, .5, .6), "Stone"); k.tube((0, 0, 0), (.04, 0, 3.1), .09, .07, "Tarred", 7); k.box((.36, 0, 3.0), (.78, .08, .08), "Tarred"); k.tube((.05, 0, 2.55), (.5, 0, 2.97), .035, .035, "Tarred", 5); k.box((.64, 0, 2.60), (.22, .22, .34), "Lamp"); [k.box((.64 + x * .12, y * .12, 2.6), (.025, .025, .36), "Iron") for x in (1, -1) for y in (1, -1)]; k.cone((.64, 0, 2.77), .24, .2, "Iron", 6); k.box((.64, 0, 2.41), (.28, .28, .04), "Iron")
@model
def OldPost(k): k.boulder((0, 0, .1), (.75, .75, .55), "Rock", 5); k.hull([[Vector((x * r, y * r, z)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for z, r in ((.2, .32), (2.6, .23))], "Carved"); k.box((0, 0, 2.7), (.74, .74, .18), "Carved", turn=.1); [k.box((x * .27, y * .27, 3.05), (.11, .11, .6), "Carved", turn=.1) for x in (1, -1) for y in (1, -1)]; k.hull([[Vector((x * r, y * r, z)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for z, r in ((3.33, .46), (3.43, .46), (3.75, .10))], "Carved"); k.box((0, 0, 2.95), (.16, .16, .22), "Iron")
@model
def WatchPost(k): OldPost(k); k.box((0, 0, 3.0), (.30, .30, .36), "Lamp")      # the same stone lantern, still burning
@model
def Stand(k): k.hull([[Vector((x * w + z * .03, y * t, z)) for x, y in ((-1, -.7), (-.4, -1), (.8, -1), (1, -.2), (.9, .8), (-.2, 1), (-1, .6))] for z, w, t in ((-1, .95, .5), (1.2, .92, .46), (2.8, .78, .40), (4.1, .58, .33), (4.6, .30, .22))], "Carved"); k.boulder((.7, .3, 0), (.7, .5, .4), "Rock", 7)
@model
def Stall(k):
    k.box((0, 0, .9), (2.8, 1.2, .1), "Plank"); k.box((0, -.5, .45), (2.7, .08, .85), "Plank"); [k.box((sx * 1.35, sy * .6, 1.2), (.1, .1, 2.5), "OldWood") for sx in (1, -1) for sy in (1, -1)]; [k.box((-1.24 + i * .62, 0, 2.5), (.62, 1.9, .06), "Red" if i % 2 else "White", tilt=.2) for i in range(5)]; [k.box((-1.24 + i * .62, -.96, 2.21), (.62, .04, .22), "Red" if i % 2 else "White") for i in range(5)]
    for i in range(5): x = -1.05 + i * .52; k.box((x, 0, 1.03), (.46, .8, .16), "OldWood"); [k.blob((x + random.uniform(-.14, .14), random.uniform(-.28, .28), 1.15), (.085, .085, .08), ("Ochre", "Cap", "Green", "White", "Red")[i], j, sub=1) for j in range(9)]
@model
def Dock(k):        # one 6 m length, along y (0 = the water)
    [k.box((random.uniform(-.05, .05), -2.75 + i * .5, 1.15), (3.0, .44, .12), "OldWood", turn=random.uniform(-.02, .02)) for i in range(12)]
    for y in (-2.4, 2.4): [k.tube((s * 1.35, y, -6), (s * 1.35, y, 1.75), .17, .15, "Tarred", 7) for s in (1, -1)]; k.box((0, y, .98), (2.9, .2, .2), "Tarred")
@model
def Boat(k):        # a northern double-ender: sharp and high at both ends
    Y = (-2.9, -2.3, -1.2, 0, 1.2, 2.3, 2.9); W = (.03, .42, .78, .88, .78, .42, .03); lift = lambda y: .30 * (abs(y) / 2.9) ** 3; ring = lambda s, z, q=1: [Vector((w * s, y * q, z + lift(y) * 1.6)) for y, w in zip(Y, W)] + [Vector((-w * s, y * q, z + lift(y) * 1.6)) for y, w in zip(Y[::-1], W[::-1])]
    k.hull([ring(.30, -.30, .80), ring(.80, .08, .95), ring(.97, .34)], "Tarred"); k.hull([ring(.97, .34), ring(1.04, .54), ring(.93, .54), ring(.60, .02, .8)], "Green"); [k.box((0, y, .38), (1.45, .26, .05), "Plank") for y in (-1.3, 0, 1.3)]
    for s in (1, -1): k.pole([(0, s * 2.6, -.05), (0, s * 2.95, .45), (0, s * 3.02, 1.02), (0, s * 2.92, 1.32)], [.06, .07, .06, .05], "Tarred", 5); k.tube((s * .62, -1.6, .56), (s * .42, 1.7, .62), .03, .03, "Plank", 5)
@model
def Bridge(k):      # over the river, along y
    f = lambda y: 1.6 + .9 * math.cos(y / 8.2 * math.pi / 2); [k.box((0, y, f(y)), (3.2, .56, .12), "Plank", tilt=-.17 * math.sin(y / 8.2 * math.pi / 2)) for y in (-7.8 + i * .62 for i in range(26))]
    for s in (1, -1):
        [k.box((s * 1.55, y, f(y) + .5), (.15, .15, 1.2), "Tarred") for y in (-7.5 + i * 2.5 for i in range(7))]; [k.tube((s * 1.55, y, f(y) + 1.05), (s * 1.55, y + 2.5, f(y + 2.5) + 1.05), .07, .07, "Tarred", 5) for y in (-7.5 + i * 2.5 for i in range(6))]; [k.tube((s * 1.55, y, f(y) + .1), (s * 1.55, y + 2.5, f(y + 2.5) + .95), .045, .045, "Tarred", 5) for y in (-7.5 + i * 2.5 for i in range(6))]; k.box((s * 1.2, 0, 1.2), (.3, 16.6, .35), "Tarred"); [k.box((s * 1.2, y, -1), (.9, 1.0, 5), "Stone") for y in (-7.8, 7.8)]
@model
def Lighthouse(k):
    ring = lambda r, z, c=18: [Vector((math.cos(i * 2 * math.pi / c) * r, math.sin(i * 2 * math.pi / c) * r, z)) for i in range(c)]; H = lambda rs, n: k.hull(rs, n, smooth=False, wrap=24)
    H([ring(6.2, -3), ring(5.8, 1.2)], "Stone"); H([ring(4.4, 1.2), ring(3.9, 8), ring(3.5, 15), ring(3.2, 22)], "Cream"); H([ring(3.98, 7.6), ring(3.74, 11.4)], "Rust"); H([ring(3.63, 14), ring(3.42, 17.8)], "Rust"); k.hull([ring(4.4, 22), ring(4.5, 22.4)], "Iron"); k.hull([ring(2.2, 22.5), ring(2.2, 26)], "Iron"); k.hull([ring(3.1, 26), ring(3.1, 26.2), ring(1.5, 28.2), ring(.2, 29.6)], "Shingle"); k.box((0, 0, 30.2), (.1, .1, 1.5), "Iron"); door(k, 0, -4.38, 1.2, "Red")
    for a in range(18): t = a * math.pi / 9; u = t + math.pi / 9; k.tube((math.cos(t) * 4.25, math.sin(t) * 4.25, 22.4), (math.cos(t) * 4.25, math.sin(t) * 4.25, 23.5), .04, .04, "Iron", 4); [k.tube((math.cos(t) * 4.25, math.sin(t) * 4.25, z), (math.cos(u) * 4.25, math.sin(u) * 4.25, z), .03, .03, "Iron", 4) for z in (23.5, 23.0)]; k.box((math.cos(t) * 2.2, math.sin(t) * 2.2, 24.2), (.12, .12, 3.4), "OldWood", turn=t)
    for z, r in ((6, 4.02), (12.6, 3.62), (19.6, 3.3)): k.box((0, -r, z), (.9, .35, 1.3), "White"); k.box((0, -r - .05, z), (.62, .35, 1.0), "Iron")
@model
def Pillar(k):
    q = lambda r, z: [Vector((math.cos(i * math.pi / 5 + .3) * r, math.sin(i * math.pi / 5 + .3) * r, z)) for i in range(10)]; k.hull([q(1.6, -1), q(1.5, .4), q(1.15, .55)], "Carved"); k.hull([q(1.0, .5), q(.92, 3), q(.98, 5.2)], "Carved"); k.hull([q(1.15, 5.2), q(1.45, 5.5), q(1.45, 5.9), q(.7, 6.3)], "Carved"); k.box((0, -.86, 3.5), (.95, .30, 1.15), "Carved"); k.box((0, -.95, 3.5), (.62, .26, .82), "GlowCap"); [k.box((0, -.9, z), (.5, .16, .10), "GlowCap") for z in (2.3, 2.0, 4.7)]
