# Lanternwake - Mistwood/woodland.py
# Fernhollow, the woodcutters' village: two rings of log homes off the road. In the middle of one stands the Great Tree, with a
# stair round its trunk up to a lookout; round the other lies the fire green. East is the saw yard, west the charcoal burner.
# Where the lanes run and the homes stand is planned in paths.py; this file builds what people made.
from anikit import *
from landkit import *
from landkit import shrooms
from lamps import *
PI = math.pi
for n, t, s, c in (("EarthDark", "Dirt", 2.6, "6a5a52"), ("Sawdust", "Smooth", 2, "e8c58c"), ("PlankFresh", "Pine", 1.4, "ffeccb"), ("Coal", "Smooth", 2, "3a3840"), ("BlueTrim", "Chalk", 1.3, "7f9fb0"), ("CutFresh", "Cuts", 1, "e9c08a")): paint(n, t, s, c)
GRAINY.append("PlankFresh"); ring = lambda r, a, z=0.0: Vector((math.cos(a) * r, math.sin(a) * r, z))

def log(k, a, b, r, mat="LogWood", sides=12):
    """A sawn log: bark-brown round its length, pale at both ends."""
    a, b = Vector(a), Vector(b); d = (b - a).normalized(); k.tube(a, b, r, r * .96, mat, sides); k.tube(a, a - d * .02, r, r * .95, mat, sides); k.tube(b, b + d * .02, r * .96, r * .91, mat, sides); k.sawn(a - d * .026, -d, r * .945); k.sawn(b + d * .026, d, r * .905)
def halflog(k, a, b, r, mat="LogTar", top="PlankFresh"):
    """A log split down the middle, flat side up: a bench."""
    a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = d.cross(UP).normalized(); n = 9; L = (b - a).length; p = lambda c, i: c + u * math.cos(PI + PI * i / n) * r + UP * math.sin(PI + PI * i / n) * r * .92; k.part(lambda: [k.face([p(a, i), p(a, i + 1), p(b, i + 1), p(b, i)][::-1], mat, [(i * .1, 0), (i * .1 + .1, 0), (i * .1 + .1, L), (i * .1, L)][::-1]) for i in range(n)], mat); c = (a + b) / 2; R = Matrix.Rotation(math.atan2(d.y, d.x) - PI / 2, 3, "Z"); k.box(c + UP * .022, (r * 2 + .02, L + .02, .045), top, R); k.sawn(a - d * .012, -d, r * .99, True); k.sawn(b + d * .012, d, r * .99, True)

def giant(seed, tall=31, base=1.7, leaves=6500, stair=False):
    """A tree old enough to have a name. 0 = the ground. Branches start high, so there is air and light beneath."""
    r = random.Random(seed); random.seed(seed); k = M(); lean = r.uniform(0, 6.28); L_ = ring(1, lean)
    P_ = [Vector((0, 0, -1.0)), Vector((0, 0, 1.2)), L_ * .10 + UP * tall * .28, L_ * -.15 + UP * tall * .55, L_ * .30 + UP * tall * .80, L_ * .2 + UP * tall * .97]; roots = []
    for i in range(9):
        a = i * .698 + r.uniform(-.12, .12); q = base * r.uniform(1.9, 2.5)
        if stair and i in (6, 7): continue      # the stair begins here: roots would block its first steps
        roots.append((a, q - base * .8, r.uniform(.17, .24)))
    P_.pop(1); T_ = trunk(k, P_, (base, base * .80, base * .58, base * .32, .10), "BarkOld", roots, 2.7, 54, 1.0)
    B = []
    for i in range(15):
        f = .50 + .47 * i / 14; b, rad = T_[int((len(T_) - 1) * f)]; a = i * 2.4 + r.uniform(-.3, .3); l = tall * (.30 - .21 * (i / 14) ** 1.3) * r.uniform(.88, 1.1); m_ = b + ring(l * .5, a) + UP * l * .06; e = b + ring(l, a + .15) + UP * l * .24; limb(k, (b, m_, e), (max(rad * .42, .10), max(rad * .28, .07), .04), "BarkOld", 9, 4)
        for q, s in ((.62, .20), (.98, .26)): c = b.lerp(e, q) + UP * .5; B.append((c, l * s + .7))
        if i < 8: [cutout(k, b.lerp(m_, q) * .4 + m_.lerp(e, q) * .6 - UP * (1.0 + q * .3), ring(1, a + .6 * j), UP, 1.5, 2.2, STRANDS) for j, q in enumerate((.25, .65))]
    B.append((T_[-1][0], tall * .075)); puffs(k, B, leaves, .40, "Needle"); return k

STEP_A, STEP_R, UP_TO = .13, .21, 8.4; N_STEPS = 40; A0 = -PI / 2 - .25; A1 = A0 + N_STEPS * STEP_A      # a stair of 40 steps, a little under once round
def wedge(k, r0, r1, a0, a1, z, th, mat):
    q = [ring(r0, a0), ring(r1, a0), ring(r1, a1), ring(r0, a1)]; k.hold += 1; k.n += 1; up = lambda p, z_: (p.x, p.y, z_); w = (a1 - a0) * r1; o = (k.n * .618) % 1 * 2; U = [(o, r0), (o, r1), (o + w, r1), (o + w, r0)]
    k.face([up(p, z) for p in q], mat, U); k.face([up(p, z - th) for p in q[::-1]], mat, U[::-1])
    for i in range(4): a, b = q[i], q[(i + 1) % 4]; l = (b - a).length; k.face([up(a, z - th), up(b, z - th), up(b, z), up(a, z)], mat, [(o, 0), (o, l), (o + th, l), (o + th, 0)])
    k.hold -= 1
def great_tree():
    k = giant(3, 36, 1.75, 12000, True); zt = lambda a: (a - A0) / STEP_A * STEP_R
    for i in range(N_STEPS):
        a = A0 + i * STEP_A; z = (i + 1) * STEP_R; wedge(k, 1.15, 3.42, a - .012, a + STEP_A + .012, z, .10, "PaleWood"); k.tube(ring(1.2, a + .065, z - .75), ring(3.15, a + .065, z - .12), .055, .045, "PostWood", 6) if i > 3 and i % 2 == 0 else None
    rail_ = [(ring(3.33, A0 + i * STEP_A + .065), (i + 1) * STEP_R) for i in range(0, N_STEPS, 2)]; [k.box(p + UP * (z + .47), (.08, .08, .98), "PostWood", Matrix.Rotation(math.atan2(p.y, p.x), 3, 'Z')) for p, z in rail_]; [k.tube(p + UP * (z + h_), q + UP * (y + h_), t, t, "PaleWood", 6) for (p, z), (q, y) in zip(rail_, rail_[1:]) for h_, t in ((.95, .045), (.52, .03))]
    hole = 1.80; n = 44; w = 2 * PI / n      # the lookout: a deck all round, open only where the stair comes up
    for i in range(n): a = A1 + i * w; wedge(k, 3.52, 5.5, a, a + w - .004, UP_TO, .11, "DeckWood"); wedge(k, 1.0, 3.52, a, a + w - .004, UP_TO, .11, "DeckWood") if a + w < A1 + 2 * PI - hole else None
    rim = [ring(5.38, i * PI / 11) for i in range(22)]; [k.box(p + UP * (UP_TO + .5), (.10, .10, 1.06), "PostWood", Matrix.Rotation(i * PI / 11, 3, 'Z')) for i, p in enumerate(rim)]; [k.tube(p + UP * (UP_TO + z), q + UP * (UP_TO + z), t, t, "PaleWood", 6) for p, q in zip(rim, rim[1:] + rim[:1]) for z, t in ((1.03, .055), (.70, .028), (.36, .028))]; [k.tube(p * .985 + UP * (UP_TO - .19), q * .985 + UP * (UP_TO - .19), .10, .10, "PostWood", 6) for p, q in zip(rim, rim[1:] + rim[:1])]
    m = 7; well_ = [ring(3.60, A1 - hole + .05 + (hole - .05) * i / m) for i in range(m + 1)]; [k.box(p + UP * (UP_TO + .5), (.08, .08, 1.0), "PostWood", Matrix.Rotation(math.atan2(p.y, p.x), 3, 'Z')) for p in well_]; [k.tube(p + UP * (UP_TO + z), q + UP * (UP_TO + z), .035, .035, "PaleWood", 6) for p, q in zip(well_, well_[1:]) for z in (.97, .5)]; a = A1 - hole + .05; [k.tube(ring(1.35, a, UP_TO + z), ring(3.6, a, UP_TO + z), .035, .035, "PaleWood", 6) for z in (.97, .5)]
    for i in range(5): a = A1 + .55 + i * (2.9 / 4) ; low = zt(a - 2 * PI) if a > A0 + 2 * PI else 99; k.tube(ring(1.2, a, 5.5), ring(4.9, a, UP_TO - .16), .15, .12, "PostWood", 8) if a < A0 + 2 * PI or low < 3.0 else None
    for i in range(9): a = i * .698 + .2; k.tube(ring(1.15, a, 13.6), ring(5.38, a, UP_TO + 1.03), .022, .022, "Rope", 5); p = ring(1.15, a, 13.6).lerp(ring(5.38, a, UP_TO + 1.03), .60); k.tube(p - UP * .03, p + UP * .03, .034, .034, "Rope", 7); hung(k, p - UP * .02, p.z - .72, .95, i % 4)
    k.tube((0, 0, 13.4), (0, 0, 13.75), 1.42, 1.38, "Rope", 16)
    for a in (A1 + 1.0, A1 + 2.3, A1 + 3.5):      # benches that look out over the wood
        R = Matrix.Rotation(a, 3, 'Z'); c = ring(4.75, a, UP_TO); [k.box(c + R @ Vector((x, 0, .46)), (.13, 1.5, .05), "Bench", R) for x in (-.15, 0, .15)]; [k.box(c + R @ Vector((0, y, .22)), (.36, .08, .43), "PostWood", R) for y in (-.6, .6)]
    s = ring(5.0, A1 + 2.9, UP_TO); d = ring(1, A1 + 2.9); [k.tube(s + UP * 1.12, s + ring(.32, A1 + 2.9 + g * 2.1), .025, .03, "PostWood", 5) for g in (0, 1, 2)]; k.tube(s + UP * 1.10 - d * .35, s + UP * 1.30 + d * .28, .05, .065, "Brass", 10); k.tube(s + UP * 1.30 + d * .28, s + UP * 1.36 + d * .46, .075, .08, "Leather", 10)
    [k.tube(ring(3.33, A0 - .13, 0) , ring(3.33, A0 - .13, 1.9), .06, .05, "PostWood", 7)]; p = ring(3.33, A0 - .13, 1.89); lantern(k, p, .34, .12, 6, 1.1); return k.done("GreatTree")

def stilt(k, x, y, top, seed=0):
    """One leg of a storehouse: a boulder dug into the ground, a stout post, a flat stone no mouse can climb round. top = the beam it carries;
    every part runs a little into the next, so nothing floats."""
    r = random.Random(int(seed * 10)); o = lambda q, n: [(math.cos(i * 2 * PI / n) * q * r.uniform(.92, 1.07), math.sin(i * 2 * PI / n) * q * r.uniform(.92, 1.07)) for i in range(n)]
    slab(k, o(.40, 9), .42, "FieldStone", (x, y, -.32), .93); slab(k, o(.35, 9), .10, "FieldStone", (x, y, .09), .84); k.tube((x, y, .15), (x, y, top - .10), .185, .150, "LogTar", 12); k.tube((x, y, .19), (x, y, .24), .200, .197, "Iron", 12)
    slab(k, o(.27, 10), .05, "FieldStone", (x, y, top - .15), 1.28); slab(k, o(.355, 10), .10, "FieldStone", (x, y, top - .105), .96)
def portal(k, x, y, z0, z1):
    """A carved door post, painted all round from the Posts sheet."""
    f = len(k.f); turned(k, (x, y, 0), [(.115, z0), (.115, z0 + .10), (.088, z0 + .16), (.098, (z0 + z1) / 2), (.084, z1 - .14), (.112, z1 - .08), (.112, z1)], "LampPost", 12); wrap(k, f, 3, z0, z1, (0, .70), lambda z: (x, y))
def stabbur(seed):
    """A storehouse on legs, so no mouse gets at the flour. The top floor hangs out over the lower one; the door is the show piece."""
    r = random.Random(seed); k = M(); w, d, z0, H = 3.3, 3.9, .95, 2.05; wall = ("LogTar", "LogWood", "LogGrey")[seed % 3]; trim = ("CutTan", "CutWhite", "CutGreen")[seed % 3]
    for x in (-1, 0, 1):
        for y in (-1, 1): stilt(k, x * (w / 2 - .25), y * (d / 2 - .25), z0 - .15, seed * 9 + x * 2 + y)
    [k.box((x, 0, z0 - .04), (.24, l, .22), "PostWood") for x, l in ((-w / 2 + .25, d + .5), (0, d - .12), (w / 2 - .25, d + .5))]; k.box((0, 0, z0 + H / 2), (w - .16, d - .16, H), wall)
    for i in range(7):
        z = z0 + .17 + i * .29
        for s in (1, -1): log(k, (s * (w / 2 - .05), -d / 2 - .28, z), (s * (w / 2 - .05), d / 2 + .28, z), .155, wall); [log(k, (a, s * (d / 2 - .05), z + .145), (b, s * (d / 2 - .05), z + .145), .15, wall) for a, b in (((-w / 2 - .28, -.60), (.60, w / 2 + .28)) if s < 0 and i < 6 else ((-w / 2 - .28, w / 2 + .28),))]
    f = -d / 2 - .16; k.box((0, f + .03, z0 + .93), (.98, .10, 1.78), "Door"); [k.box((x, f - .03, z0 + .93), (.20, .16, 1.9), "PostWood") for x in (-.58, .58)]; k.box((0, f - .02, z0 + .025), (1.42, .34, .05), "OakDark"); [portal(k, x, f - .13, z0 + .05, z0 + 1.88) for x in (-.58, .58)]; k.box((0, f - .08, z0 + 1.96), (1.62, .30, .18), "OakDark"); [k.box((0, f - .03, z0 + z), (.86, .02, .07), "Iron") for z in (.45, 1.4)]; k.tube((.32, f - .05, z0 + .95), (.32, f - .08, z0 + .95), .06, .06, "Iron", 9)
    doorstep(k, 0, -d / 2, z0, 1.66, .98)      # from under the wall to the ground, in line with the door
    W, D, z1, H1 = w + 1.0, d + 1.0, z0 + H + .14, 1.55; k.box((0, 0, z1 - .05), (W, D, .16), "PostWood"); [k.box((x, y, z1 - .20), (.18, .6, .20), "PostWood") for x in (-w / 2 + .1, 0, w / 2 - .1) for y in (-D / 2 + .3, D / 2 - .3)]; k.box((0, 0, z1 + H1 / 2), (W - .12, D - .12, H1), "PaleWood")
    for i in range(int(W / .30) + 1): x = -W / 2 + .05 + i * (W - .1) / int(W / .30); [k.box((x, s * (D / 2 - .03), z1 + H1 / 2), (.09, .07, H1), "PostWood") for s in (1, -1)]
    for i in range(int(D / .30) + 1): y = -D / 2 + .05 + i * (D - .1) / int(D / .30); [k.box((s * (W / 2 - .03), y, z1 + H1 / 2), (.07, .09, H1), "PostWood") for s in (1, -1)]
    k.box((0, -D / 2 - .02, z1 + .85), (.80, .10, .80), "PostWood"); k.box((0, -D / 2 - .05, z1 + .85), (.62, .10, .62), "Coal"); [k.box((x, -D / 2 - .09, z1 + .85), (.05, .05, .64), "OakLight") for x in (-.16, .16)]
    up = 1.75; a = math.atan2(up, W / 2); L = math.hypot(up, W / 2) + .65; zt = z1 + H1
    for y, g in ((-D / 2 + .06, 1), (D / 2 - .06, -1)): k.face([(-W / 2, y, zt), (W / 2, y, zt), (0, y, zt + up)][::g], "PaleWood", [(0, 0), (W, 0), (W / 2, up)][::g])
    for s in (1, -1):
        R = Matrix.Rotation(s * a, 3, 'Y'); c = Vector((s * (W / 4 + .325 * math.cos(a)), 0, zt + up / 2 - .325 * math.sin(a) + .16)); sod(k, c, R, L, D + 1.0, .24, s, seed * 3 + s); k.box(c - R @ UP * .16, (L - .04, D + .9, .07), "PostWood", R); [k.box(c + Vector((0, y, -.02)), (L + .06, .10, .34), "PostWood", R) for y in (-(D + 1.0) / 2 - .04, (D + 1.0) / 2 + .04)]
        for y in (-D / 2 - .57, D / 2 + .57): frieze(k, (s * (W / 2 + .5), y, zt - .45), (s * .10, y, zt + up - .02), .42, BARGE, trim, (0, 0, -1), .56)
        for _ in range(230):
            u = r.uniform(-L / 2, L / 2); p = c + R @ Vector((u, r.uniform(-D / 2 - .45, D / 2 + .45), .10)); t = r.uniform(.20, .40); b = r.uniform(0, 6.28); e = ring(.035, b); n = (R @ UP * .5 + UP * .7 + ring(.35, b * 3)).normalized(); k.face([p - e, p + e, p + e * .8 + n * t * .55, p - e * .8 + n * t * .55], "Blade", [(0, 0)] * 4, [0, 0, .55, .55]); k.face([p - e * .8 + n * t * .55, p + e * .8 + n * t * .55, p + n * t + Vector((e.y, -e.x, 0)) * 2], "Blade", [(0, 0)] * 3, [.55, .55, 1])
    [k.box((g * .30, y, zt + up + .52), (.09, .09, .95), "PostWood", Matrix.Rotation(g * .62, 3, 'Y')) for g in (1, -1) for y in (-D / 2 - .5, D / 2 + .5)]; doorlamp(k, 1.05, f + .06, z0 + 1.92, -1); cutout(k, (0, f - .035, z0 + 1.38), (1, 0, 0), (0, 0, 1), .46, .46, WREATH); return k.done("Stabbur")

def roof(k, W, D, z, up, mat, over=.7):
    a = math.atan2(up, W / 2); L = math.hypot(up, W / 2) + over
    for s in (1, -1): R = Matrix.Rotation(s * a, 3, 'Y'); c = Vector((s * (W / 4 + over * math.cos(a) / 2), 0, z + up / 2 - over * math.sin(a) / 2 + .14)); k.box(c, (L, D, .13), mat, R); shakes(k, c, R, L, D, .13, s, 40 + s); [k.box(c + Vector((0, y, -.13)), (L - .05, .13, .15), "Rafter", R) for y in np.linspace(-D / 2 + .15, D / 2 - .15, 6)]
    k.tube((0, -D / 2 - .1, z + up + .20), (0, D / 2 + .1, z + up + .20), .12, .12, "Rafter", 8)
def sawshed():
    """Open on all sides: a log on its carriage, the tall blade in its frame, fresh boards behind it. The logs come in along y."""
    k = M(); W, D = 5.4, 9.0
    for x in (-W / 2, W / 2):
        for y in (-D / 2 + .2, -1.4, 1.4, D / 2 - .2): k.box((x, y, .06), (.5, .5, .30), "Kerb"); k.box((x, y, 1.65), (.22, .22, 3.1), "PostWood"); [k.box((x, y + g * .42, 2.78), (.11, .11, 1.0), "PostWood", Matrix.Rotation(g * -.78, 3, 'X')) for g in (1, -1) if abs(y + g * .5) < D / 2]
        k.box((x, 0, 3.22), (.22, D, .20), "Rafter")
    [k.box((0, y, 3.24), (W + .2, .20, .18), "Rafter") for y in (-D / 2 + .2, -1.4, 1.4, D / 2 - .2)]; roof(k, W, D + 1.0, 3.32, 1.9, "Shake")
    [k.box((x, 0, .20), (.16, D - .8, .16), "PostWood") for x in (-.55, .55)]; [k.box((0, y, .10), (1.6, .16, .18), "PostWood") for y in np.linspace(-3.8, 3.8, 7)]; [k.tube((-.72, y, .36), (.72, y, .36), .08, .08, "Iron", 9) for y in (-3.0, -2.0, -1.0, 1.0, 2.0, 3.0)]
    log(k, (0, -3.7, .80), (0, .10, .80), .36, "LogWood", 12); [k.box((x, 1.75, .66 + abs(x) * 0), (.055, 3.3, .46), "PlankFresh") for x in (-.24, -.12, 0, .12, .24)]; [k.box((g * .43, y, .58), (.09, .16, .34), "Iron") for g in (1, -1) for y in (-3.0, -1.0)]
    [k.box((x, .10, 1.62), (.17, .22, 3.0), "Oak") for x in (-.92, .92)]; [k.box((0, .10, z), (1.68, .16, .16), "OakLight") for z in (.36, 2.15)]; k.box((0, .10, 3.02), (2.1, .26, .20), "Oak"); [k.box((x, .10, 1.25), (.012, .15, 1.75), "Iron") for x in (-.18, -.06, .06, .18)]; [k.box((x, .10, 1.25), (.09, .12, 1.7), "OakLight") for x in (-.76, .76)]
    k.tube((1.35, .10, 2.55), (1.75, .10, 2.55), .10, .10, "Iron", 9); c = Vector((1.62, .10, 2.05 - .5)); [k.tube(c + Vector((0, math.cos(i * PI / 8) * .95, math.sin(i * PI / 8) * .95)), c + Vector((0, math.cos((i + 1) * PI / 8) * .95, math.sin((i + 1) * PI / 8) * .95)), .06, .06, "OakDark", 6) for i in range(16)]; [k.tube(c - ring(1, PI / 2) * 0 + Vector((0, math.cos(q) * .93, math.sin(q) * .93)), c - Vector((0, math.cos(q) * .93, math.sin(q) * .93)), .04, .04, "Oak", 6) for q in (0, PI / 3, 2 * PI / 3)]; k.tube((1.0, .10, 1.55), (1.85, .10, 1.55), .06, .06, "Iron", 8); k.box((2.02, .10, 1.55), (.22, .30, 1.0), "PostWood"); k.box((2.02, .10, .52), (.30, 1.0, 1.05), "PostWood")
    for x, y, q in ((.0, .9, .85), (-1.4, .4, .6), (1.0, 1.4, .5)): k.tube((x, y, .0), (x, y, .20 * q), q, q * .55, "Sawdust", 11); k.tube((x, y, .20 * q), (x, y, .34 * q), q * .55, .04, "Sawdust", 11)
    planks_(k, -1.95, 2.3, 6); [k.box((-1.95, y, .872), (.05, 1.3, .035), "Iron") for y in (2.3,)]; [k.box((-1.95, 2.3 + g * .68, .925), (.10, .10, .16), "Oak") for g in (1, -1)]
    for x, y in ((0, -2.9), (0, 2.9)): hung(k, (x, y, 3.17), 2.36, 1.1, 0)
    return k.done("SawShed")
def planks_(k, x, y, layers, L=3.2):
    for i in range(layers):
        z = .20 + i * .125; [k.box((x + (j - 1.5) * .27, y, z), (.24, L - (i * 7 + j * 3) % 4 * .06, .055), "PlankFresh") for j in range(4)]; [k.box((x, y + g, z - .055), (1.12, .07, .055), "PostWood") for g in (-L * .38, 0, L * .38)]
def plankstack(layers): k = M(); planks_(k, 0, 0, layers); k.box((0, 0, .20 + layers * .125 - .045), (1.35, 3.6, .05), "PaleWood", Matrix.Rotation(.06, 3, 'Y')); return k.done("PlankStack")
def logdeck(seed):
    r = random.Random(seed); k = M(); n = 6; q = .31
    for row in range(4):
        for i in range(n - row): a = r.uniform(-.25, .25); log(k, ((i - (n - row - 1) / 2) * q * 2.04, -2.1 + a, q + .06 + row * q * 1.76), ((i - (n - row - 1) / 2) * q * 2.04, 2.1 + a, q + .06 + row * q * 1.76), q * r.uniform(.90, 1.0), "LogBark" if (row * 2 + i) % 4 else "LogWood", 12)
    D = [((i - (n - row - 1) / 2) * q * 2.04, q + .06 + row * q * 1.76, q) for row in range(4) for i in range(n - row)]; [lash(k, D, y, "y", .026, 3) for y in (-.95, .95)]
    [k.box((s * (n * q + .14), y, .62), (.13, .13, 1.4), "PostWood") for s in (1, -1) for y in (-1.3, 1.3)]; [k.box((0, y, .02), (n * q * 2 + .5, .16, .12), "PostWood") for y in (-1.3, 1.3)]; return k.done("LogDeck")
def cart():
    k = M()
    for s in (1, -1):
        c = Vector((s * .72, 0, .55)); [k.tube(c + Vector((0, math.cos(i * PI / 8) * .52, math.sin(i * PI / 8) * .52)), c + Vector((0, math.cos((i + 1) * PI / 8) * .52, math.sin((i + 1) * PI / 8) * .52)), .05, .05, "OakDark", 6) for i in range(16)]; [k.tube(c, c + Vector((0, math.cos(q) * .50, math.sin(q) * .50)), .03, .025, "Oak", 6) for q in (i * PI / 4 for i in range(8))]; k.tube(c - Vector((.10, 0, 0)), c + Vector((.10, 0, 0)), .10, .10, "Iron", 9); k.box((s * .42, -.55, .70), (.09, 4.0, .10), "Oak")
    k.tube((-.72, 0, .55), (.72, 0, .55), .05, .05, "Iron", 8); [k.box((0, y, .77), (1.05, .20, .05), "OakLight") for y in np.linspace(-1.0, 1.3, 9)]; [log(k, (x, -1.0, z), (x + .02, 1.6, z), .17) for x, z in ((-.34, .97), (0, .97), (.34, .97), (-.17, 1.26), (.17, 1.26))]; [k.box((s * .57, y, 1.05), (.07, .07, .60), "PostWood") for s in (1, -1) for y in (-.8, 1.1)]; k.tube((0, -2.2, 0), (0, -2.2, .66), .05, .05, "PostWood", 6); k.box((0, -2.2, .70), (.95, .08, .08), "Oak"); return k.done("LogCart")
def chopping(seed):
    r = random.Random(seed); k = M(); k.tube((0, 0, -.1), (0, 0, .50), .36, .33, "Bark", 11); k.tube((0, 0, .50), (0, 0, .52), .32, .30, "LogEnd", 11); k.sawn((0, 0, .526), UP, .295); R = Matrix.Rotation(.75, 3, 'Y'); k.box(Vector((.02, 0, .57)) + R @ Vector((0, 0, .36)), (.045, .035, .80), "OakLight", R); k.box(Vector((.0, 0, .56)) + R @ Vector((.05, 0, .02)), (.22, .035, .13), "Iron", R)
    for i in range(9): a = r.uniform(0, 6.28); q = r.uniform(.6, 1.25); p = ring(q, a, .08); d = ring(.20, r.uniform(0, 6.28)); k.tube(p - d, p + d, .08, .075, "SplitWood" if i % 3 else "LogBark", 5)
    return k.done("ChoppingBlock")
def firegreen():
    """Where the village sits in the evening."""
    k = M(); r = random.Random(3); [k.box(ring(1.05, i * .483, .12), (.42, .30, .34 + .08 * (i % 3)), "Kerb", Matrix.Rotation(i * .483 + r.uniform(-.2, .2), 3, 'Z')) for i in range(13)]; k.tube((0, 0, -.02), (0, 0, .06), .92, .85, "Coal", 14); [log(k, ring(.62, a, .10), ring(.05, a + .3, .52), .075, "OakDark", 7) for a in (i * 1.05 for i in range(6))]; [k.tube(ring(.12 * j, j * 2.1, .16), ring(.10 * j, j * 2.1 + .4, .62 + .24 * (j == 0)), .17, .02, "Flame", 7) for j in range(4)]
    [k.tube(ring(1.45, a, 0), Vector((0, 0, 2.05)), .045, .035, "PostWood", 6) for a in (.5, .5 + 2.094, .5 + 4.189)]; k.tube((0, 0, 1.28), (0, 0, 2.0), .012, .012, "Iron", 4); k.tube((0, 0, .92), (0, 0, 1.22), .20, .25, "Iron", 11); k.tube((0, 0, 1.20), (0, 0, 1.25), .27, .27, "Iron", 11)
    for i in range(5):      # split-log benches, with gaps to walk in
        a = .35 + i * 1.2566; R = Matrix.Rotation(a, 3, 'Z'); c = ring(3.3, a); halflog(k, c + R @ Vector((0, -1.1, .44)), c + R @ Vector((0, 1.1, .44)), .27, ("LogTar", "LogWood")[i % 2]); [log(k, c + R @ Vector((-.24, y, .10)), c + R @ Vector((.24, y, .10)), .15, "LogTar", 10) for y in (-.68, .68)]
        if i % 2 == 0: y = R @ Vector((0, 1, 0)); x = R @ Vector((1, 0, 0)); o = y * .45; k.card(c + o + UP * .494, y, -x, .74, .58, 'Rugs', 'Rugs', i); [k.card(c + o + x * g * .296 + UP * .36, y * g, UP, .74, .27, 'Rugs', 'Rugs', i) for g in (1, -1)]; [k.card(c + o + x * g * .290 + UP * .36, y * -g, UP, .74, .27, 'Rugs', 'Rugs', i) for g in (1, -1)]      # a woven blanket, folded over the seat
    return k.done("FireGreen")
def lamp():
    """Fernhollow's lamps: a crooked pole with a lantern on a peg, not the towns' iron posts."""
    k = M(); mid = lambda z: (float(__import__("numpy").interp(z, (-.3, 1.2, 2.4, 3.1), (0, .05, -.03, .12))), 0); limb(k, ((0, 0, -.3), (.05, 0, 1.2), (-.03, .02, 2.4), (.12, 0, 3.1)), (.11, .085, .075, .05), "LampPost", 10, 4); wrap(k, 0, 3, -.10, 3.1, at=mid); f = len(k.f); limb(k, ((-.02, 0, 2.35), (.32, 0, 2.72), (.62, 0, 2.74)), (.05, .042, .03), "LampPost", 6, 4); wrap(k, f, 3, 2.2, 2.9, (.655, .715), at=lambda z: (.3, 0)); k.tube((.58, 0, 2.50), (.58, 0, 2.74), .010, .010, "Iron", 4); lantern(k, (.58, 0, 2.02), .36, .125, 4, 1.12, "OakDark", "ShakeWood"); return lit(k.done("StreetLampWood"), .20)
def gate(seed):
    """The way in: two carved trunks and a shingled beam over the road (which runs along y)."""
    k = M()
    for s in (1, -1):
        x = s * 2.75; k.box((x, 0, .10), (.85, .85, .40), "Kerb"); k.tube((x, 0, .2), (x, 0, 4.0), .27, .22, "LogTar", 12); [k.tube((x, 0, z), (x, 0, z + .10), .31, .31, "OakLight", 12) for z in (.62, 1.95, 3.1)]; [k.tube((x + math.cos(i * .785) * .27, math.sin(i * .785) * .27, .75), (x + math.cos(i * .785 + 1.2) * .25, math.sin(i * .785 + 1.2) * .25, 1.92), .035, .035, "OakLight", 5) for i in range(8)]; [cutout(k, (x - s * .62, y, 3.32), (-s, 0, 0), UP, .85, .85, BRACKET, "CutFresh") for y in (0,)]
        k.tube((x - s * .95, 0, 2.95), (x - s * .95, 0, 3.68), .012, .012, "Iron", 4); lantern(k, (x - s * .95, 0, 2.50), .40, .13, 6, 1.2); [cutout(k, (x + math.cos(q) * .33, math.sin(q) * .33, 1.35), (-math.sin(q), math.cos(q), 0), UP, .8, 2.5, CLIMB) for q in ((.4, 2.4) if s * (seed % 2 * 2 - 1) > 0 else ())]
    k.box((0, 0, 3.86), (6.6, .32, .32), "LogTar"); frieze(k, (-2.4, -.18, 3.72), (2.4, -.18, 3.72), .40, VALANCE, "CutFresh", step=.60); [(k.box((0, s * .42, 4.24), (6.9, 1.05, .10), "Shake", Matrix.Rotation(-s * .62, 3, 'X')), shakes(k, Vector((0, s * .42, 4.24)), Matrix.Rotation(-s * .62, 3, 'X') @ Matrix.Rotation(PI / 2, 3, 'Z'), 1.05, 6.9, .10, s, seed * 9 + s, pitch=.27)) for s in (1, -1)]; k.tube((-3.5, 0, 4.55), (3.5, 0, 4.55), .09, .09, "Rafter", 8); [cutout(k, (x, 0, 4.98), (1, 0, 0), UP, .7, .8, FERN, "CutFresh") for x in (-3.3, 3.3)]; return k.done("WoodGate")
def kiln():
    """Charcoal: wood stacked, covered with earth, and left to smoulder for a week."""
    k = M(); R_ = [(3.05, 0), (2.95, .55), (2.55, 1.3), (1.85, 1.95), (.95, 2.35), (.30, 2.45)]
    for i, ((a, z), (b, y)) in enumerate(zip(R_, R_[1:])): k.tube((0, 0, z - (.3 if i == 0 else 0)), (0, 0, y), a, b, "TurfTop" if i == 0 else "EarthDark", 22)
    k.tube((0, 0, 2.40), (0, 0, 2.62), .34, .30, "Coal", 10); [k.box(ring(3.0, i * .5236 + .2, .22), (.10, .34, .30), "Coal", Matrix.Rotation(i * .5236 + .2, 3, 'Z')) for i in range(12)]; [k.box(ring(3.02, i * 1.571 + .2, .20), (.10, .20, .16), "Flame", Matrix.Rotation(i * 1.571 + .2, 3, 'Z')) for i in range(4)]
    [k.tube((s * .24, -3.35, 0), (s * .22, -.75, 2.62), .05, .045, "PaleWood", 6) for s in (1, -1)]; [k.tube((-.24, -3.35 + 2.6 * t, 2.62 * t), (.24, -3.35 + 2.6 * t, 2.62 * t), .03, .03, "PaleWood", 5) for t in np.linspace(.12, .92, 8)]
    for i in range(14): a = 1.0 + i * .33; log(k, ring(3.45, a, .13), ring(3.45, a + .28, .13), .12, "LogWood", 7)
    return k.done("CharcoalKiln")
def hut():
    """The burner's hut: poles leaned together and covered with turf, open to the front so he can watch the kiln."""
    k = M(); n = 16; H = 3.5
    for i in range(n):
        a = -PI / 2 + (i + .5) * 2 * PI / n
        if i in (0, n - 1): continue
        p, q = ring(2.15, a - PI / n), ring(2.15, a + PI / n); t = Vector((0, 0, H)); i0, i1 = p * .93, q * .93; l = (q - p).length; g = (q - p).cross(t - q).normalized(); r_ = random.Random(i); [blade(k, p + (q - p) * u * (1 - v) + (t - p) * v, (g * .6 + UP * .6 + Vector((r_.uniform(-.3, .3), r_.uniform(-.3, .3), 0))).normalized(), r_, .16, .32) for u, v in ((r_.random(), 1 - math.sqrt(1 - r_.random() * .96)) for _ in range(170))]; k.face([p, q, t], "TurfTop", [(0, 0), (l, 0), (l / 2, 4)]); k.face([i1, i0, t - UP * .22], "PaleWood", [(0, 0), (l, 0), (l / 2, 4)]); k.tube(p * 1.02, t + ring(.25, a + PI), .055, .04, "PostWood", 6)
    for s in (1, -1): e = ring(2.15, -PI / 2 + s * 2 * PI / n); k.tube(e, Vector((0, 0, H)) + ring(.3, PI / 2 - s * .4), .085, .06, "PostWood", 7); 
    k.box((0, .55, .28), (1.5, .75, .10), "OakLight"); [k.box((x, .55, .12), (.10, .65, .26), "PostWood") for x in (-.6, .6)]; k.box((0, .55, .37), (1.45, .70, .10), "ClothTeal"); k.box((-.50, .55, .46), (.34, .5, .12), "ClothCream"); hung(k, (0, -.25, 2.8), 1.62, .85, 2); return k.done("BurnersHut")
def sacks(): k = M(); [k.tube((x, y, z), (x, y, z + .34), .24, .27, "Leather", 9) or k.tube((x, y, z + .34), (x, y, z + .56), .27, .07, "Leather", 9) or k.tube((x, y, z + .53), (x, y, z + .57), .085, .085, "Rope", 7) for x, y, z in ((0, 0, 0), (.56, .08, 0), (.24, .50, 0))]; [k.box((-.5 + .11 * i, .5 + .07 * (i % 3), .05), (.10, .08, .09), "Coal", Matrix.Rotation(i, 3, 'Z')) for i in range(6)]; return k.done("CharcoalSacks")
def fern(seed):
    """Six fronds leaning out from one root, each a cut-out."""
    r = random.Random(seed); k = M()
    for i in range(6): a = i * 1.047 + r.uniform(-.25, .25); h_ = r.uniform(.55, .80); o = ring(1, a); cutout(k, o * .20 + UP * h_ * .42, Vector((-o.y, o.x, 0)), o * .55 + UP * .85, h_ * 1.1, h_, FERN)
    return k.done("Fern")

def fernhollow(PLAN, h, home, note, path_at, inside, steep):
    P = PLAN["fernhollow"]; put = lambda me, x, y, t=0, dz=0, s=1: stand(me, (x, y, h(x, y) + dz), t, s); round_ = lambda x, y, r: note((x, y - r + .6), 0, 2 * r, 2 * r - .6)
    for i, (x, y, z, t) in enumerate(P["homes"]): home((x, y, z - .02), t, ("log", "logT", "logS")[i % 3], 6.4 if i % 2 else 6.2, 7.4)
    (wx, wy), (ex, ey) = P["west"], P["east"]
    put(great_tree(), wx, wy, -.35); round_(wx, wy, 3.6); G_ = [giant(i, 27 + i % 3 * 3, 1.25, 4200).done("GiantTree") for i in (11, 12)]
    for j, (x, y, t, s) in enumerate(P["giants"]): put(G_[j % 2], x, y, t, -.1, s); round_(x, y, 2.6)
    put(firegreen(), ex, ey); round_(ex, ey, 4.0); put(well(), *P["well"], .5); round_(*P["well"], 1.5)
    for i, (x, y, t) in enumerate(P["stores"]): put(stabbur(i), x, y, t); note((x + math.sin(t) * 2.6, y - math.cos(t) * 2.6), t, 4.4, 5.2)
    sx, sy, st = P["saw"]; Rz = Matrix.Rotation(st, 3, 'Z'); at = lambda u, v: (lambda q: (sx + q.x, sy + q.y))(Rz @ Vector((u, v, 0))); put(sawshed(), sx, sy, st); note(at(0, -4.6), st, 6.4, 9.6)
    for me, u, v, t in ((logdeck(1), -6.2, -2.6, 0), (logdeck(2), -6.4, 3.0, .06), (plankstack(8), 4.9, 2.2, .04), (plankstack(5), 6.7, 1.8, -.06), (cart(), 5.2, -3.4, .5)): put(me, *at(u, v), st + t); note(at(u, v - 2.0), st + t, 4.0 if u < 0 else 1.6, 4.0)
    kx, ky = P["kiln"]; put(kiln(), kx, ky, 1.2); round_(kx, ky, 3.7); put(hut(), kx + 1.0, ky + 8.2, 0); round_(kx + 1.0, ky + 8.2, 2.3); put(sacks(), kx + 5.0, ky - 2.6, .4); put(logdeck(3), kx + 1.2, ky - 7.4, PI / 2 + .1); round_(kx + 1.2, ky - 7.4, 2.6)
    for i, (x, y, t) in enumerate(P["gates"]): put(gate(i), x, y, t)
    LW = lamp(); [put(LW, x, y, t) for x, y, t in P["lamps"]]; CB = [chopping(i) for i in range(2)]; WP = woodpile()
    for i, (x, y, z, t) in enumerate(P["homes"]):      # firewood along one wall, a chopping block by every other home
        s = Vector((math.cos(t), math.sin(t))); b = Vector((-math.sin(t), math.cos(t))); q = Vector((x, y)) + s * 4.25 + b * 3.6
        if not inside(q.x, q.y, .5) and path_at(q.x, q.y) > 1.2: put(WP, q.x, q.y, t); note((q.x + b.x * -.8, q.y + b.y * -.8), t, 1.3, 2)
        q = Vector((x, y)) - s * 4.6 + b * 1.6
        if i % 2 == 0 and not inside(q.x, q.y, 1.0) and path_at(q.x, q.y) > 1.6: put(CB[i // 2 % 2], q.x, q.y, i)
    FE = [fern(i) for i in range(3)]; r = random.Random(21); n = tries = 0; x0, y0 = P["middle"]
    while n < 620 and tries < 30000:      # ferns grow in drifts, thickest under the big trees
        tries += 1; x, y = x0 + r.uniform(-68, 68), y0 + r.uniform(-68, 68); drift = noise.noise(Vector((x * .09, y * .09, 3))) + .45 * max(0, 1 - min(math.hypot(x - a, y - b) for a, b, *_ in P["giants"] + [[wx, wy]]) / 9)
        if drift < .16 or path_at(x, y) < .9 or inside(x, y, .5) or steep(x, y) > .6 or math.hypot(x - ex, y - ey) < 9: continue
        stand(FE[n % 3], (x, y, h(x, y) - .03), r.uniform(0, 6.28), r.uniform(.75, 1.5)); n += 1
    print("FERNHOLLOW homes", len(P["homes"]), "stores", len(P["stores"]), "ferns", n)
    e = lambda x, y, z: (x, y, h(x, y) + z); return {"front": (e(-300, -66, 2), e(-290, -40, 4), 24), "tree": (e(wx + 13, wy - 11, 1.7), e(wx, wy, 8), 20), "above": ((x0 - 60, y0 - 74, 80), (x0, y0, 27), 30)}
