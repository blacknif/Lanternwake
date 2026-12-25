# Lanternwake - Mistwood/mire.py
# The Mire: a drowned wood in a hollow the sea can't reach. A boardwalk leaves the road through a gate, winds over the pools past
# the herb gatherer's house to a dry islet with a lookout tower, ends in steps down into the Mire Mother's clearing (a wide sheet
# of knee-deep water round her stump), and comes back to the road along the other side. The lanterns the villages are missing
# lie sunk along the way, more and more of them towards the stump.
# Only the layout and its own models are here. villages.py calls it; paths.py decides the ground, the walk and the pools (plan["themire"]).
from landkit import *
from lamps import *
from lakeside import planks, rail
from woodland import gate, lamp, halflog, log, ring, roof
PI = math.pi; W = 1.0      # half the walk's width
paint("CottonTuft", "Smooth", 1, "fbf7ea")

def walk(L, side, bog, last=True, gone=None, ties=(None, None)):
    """One stretch of boardwalk along a line of points (one each 46 cm), built from its own first point; 0 = the top of the boards.
    Boards lie across it, posts stand in the bog, and a rope runs along one side. last = it ends here (otherwise the next stretch
    brings the post at the join); gone(p) = no post there, a landing takes over; ties = the landing's own posts that the rope's two ends are tied to."""
    k = M(); o = L[0]; n = len(L); r = random.Random(int(o.x * 9 + o.y * 5)); D = [(L[min(i + 1, n - 1)] - L[max(i - 1, 0)]).normalized() for i in range(n)]; N = [Vector((d.y, -d.x, 0)) for d in D]; P = [p - o for p in L]
    for i in range(n):
        if i == n - 1: continue
        c = (P[i] + P[i + 1]) / 2; R = Matrix.Rotation(math.atan2(D[i].y, D[i].x), 3, 'Z'); e = r.uniform(-.05, .05); k.box(c + N[i] * e + UP * (-.055 - .006 * (i % 2)), (.40, 2 * W + r.uniform(-.06, .08), .11), "DeckWood", R)
    for i in range(0, n - 1, 4):      # what carries them: two beams, and a floor under the slits so nothing falls or looks through
        j = min(i + 4, n - 1); a, b = P[i], P[j]; d = (b - a).normalized(); R = Matrix.Rotation(math.atan2(d.y, d.x), 3, 'Z'); m = (a + b) / 2; q = Vector((d.y, -d.x, 0)); l = (b - a).length; k.box(m - UP * (.139 + .003 * (i // 4 % 2)), (l + .02, 2 * W - .24, .034), "PostWood", R); [k.box(m + q * g * .66 - UP * (.262 + .003 * (i // 4 % 2)), (l + .03, .14, .20), "PostWood", R) for g in (1, -1)]
    top = []; m = max(1, round((n - 1) / 7))
    for j in range(m + 1):
        i = round((n - 1) * j / m)
        for g in (1, -1):
            c = P[i] + N[i] * g * (W + .13); hi = .98 if g == side else .10
            if gone and gone(c + o): continue
            if j < m or last: pile(k, c.x, c.y, hi + r.uniform(-.04, .04), -2.6, bog, r=.085)
            if g == side: top.append((c, j < m or last))
        if j == m and not last: continue      # the next stretch brings the cross beam too: two in one place flicker
        k.box(P[i] - UP * .42, (.13, 2 * W + .34, .13), "PostWood", Matrix.Rotation(math.atan2(D[i].y, D[i].x), 3, 'Z'))
    top = ([(ties[0] - o, True)] if ties[0] else []) + top + ([(ties[1] - o, True)] if ties[1] else [])
    for (a, _), (b, _) in zip(top, top[1:]):
        sag = .20 * min(1, (b - a).length / 3.2); at = lambda t: a.lerp(b, t) + UP * (.80 - sag * (1 - (2 * t - 1) ** 2)); [k.tube(at(j / 7), at((j + 1) / 7), .019, .019, "Rope", 6) for j in range(7)]
    for c in [c for c, here in top if here]: k.tube(c + UP * .76, c + UP * .84, .105, .105, "Rope", 8)
    return k.done("Boardwalk")
def landing(e, a, walks, near=-2.45, far=4.35, wide=2.2, q=.08):
    """The deck where both walks meet, in its own place (e = its middle on the walks' level, a = which way it looks): boards 3.5 cm above the
    walks, whose cut ends lie hidden under its edge, and rails all round with gaps where the walks and the steps come in. walks = (points,
    True if it ends here, the side of its rope). Gives back the model, each walk cut to length, the spots without posts, and what each rope is tied to."""
    R = Matrix.Rotation(a, 3, 'Z'); own = lambda p: R.transposed() @ (Vector((p.x, p.y, 0)) - e); world = lambda u, v: e + R @ Vector((u, v, 0)); inn = lambda p, m=0.0: abs(p.x) < wide + m and near - m < p.y < far + m
    X, Y0, Y1 = wide - q, near + q, far - q; C = [(-X, Y0), (X, Y0), (X, Y1), (-X, Y1)]; S_ = [0, 2 * X, 2 * X + Y1 - Y0, 4 * X + Y1 - Y0]; full = 2 * (2 * X + Y1 - Y0)
    def round_(p):      # how far round the edge a spot is, starting at the near left corner
        u, v = min(max(p.x, -X), X), min(max(p.y, Y0), Y1); d = [abs(p.y - near), abs(p.x - wide), abs(p.y - far), abs(p.x + wide)]; s = d.index(min(d)); return S_[s] + (u + X if s == 0 else v - Y0 if s == 1 else X - u if s == 2 else Y1 - v)
    def spot(t): t %= full; s = max(i for i in range(4) if t >= S_[i]); (x0, y0), (x1, y1) = C[s], C[(s + 1) % 4]; l = math.hypot(x1 - x0, y1 - y0); f = (t - S_[s]) / l; return Vector((x0 + (x1 - x0) * f, y0 + (y1 - y0) * f, 0))
    gaps = [(S_[2] + X - 1.15, S_[2] + X + 1.15, None)]; cut = []; ties = []
    for L, ends, side in walks:
        T_ = L[::-1] if ends else L; D = [(T_[min(i + 1, len(T_) - 1)] - T_[max(i - 1, 0)]).normalized() for i in range(len(T_))]; both = []
        for g in (1, -1):      # where each edge of the walk leaves the deck
            E = [own(p + Vector((d.y, -d.x, 0)) * g * (W + .30)) for p, d in zip(T_, D)]; i = next(i for i in range(len(E) - 1) if inn(E[i]) and not inn(E[i + 1])); lo, hi = 0.0, 1.0
            for _ in range(20): m = (lo + hi) / 2; lo, hi = (m, hi) if inn(E[i].lerp(E[i + 1], m)) else (lo, m)
            both.append((g, round_(E[i].lerp(E[i + 1], lo))))
        t0, t1 = both[0][1], both[1][1]; t0, t1 = (t0, t1) if (t1 - t0) % full < full / 2 else (t1, t0); gaps.append((t0, t1, None)); keep = [all(inn(own(p + Vector((d.y, -d.x, 0)) * g * (W + .06)), -.06) for g in (1, -1)) for p, d in zip(T_, D)]; j = next((i for i in range(len(keep)) if not keep[i]), 0); j = max(j - 1, 0); cut.append(T_[j:][::-1] if ends else T_[j:]); s = -side if ends else side; ties.append(world(*spot(dict(both)[s])[:2]))
    k = M(); planks(k, -wide, wide, near, far, "v"); gaps = sorted((a_ % full, a_ % full + (b_ - a_) % full) for a_, b_, _ in gaps)
    for (_, a_), (b_, _) in zip(gaps, gaps[1:] + [(gaps[0][0] + full, 0)]):
        stops = [a_] + [s + n * full for n in (0, 1) for s in S_ if a_ + .02 < s + n * full < b_ - .02] + [b_]
        for u, v in zip(sorted(stops), sorted(stops)[1:]): rail(k, tuple(spot(u + 1e-4)[:2]), tuple(spot(v - 1e-4)[:2])) if v - u > .2 else None
    return k, cut, lambda p: inn(own(p), .32), ties
def tower():
    """The lookout: two flights up the outside to a roofed floor over the treetops' mist. 0 = the ground; the first step is at (-1.9, -2.6)."""
    k = M(); rise, run, n = .20, .28, 12; H1, H2 = rise * n, rise * n * 2
    for x in (-1.75, 1.75):
        for y in (-1.75, 1.75): k.box((x, y, .02), (.6, .6, .3), "FieldStone"); k.box((x, y, (H2 + 2.2) / 2), (.22, .22, H2 + 2.2), "PostWood")
    for z in (H1 - .25, H2 - .26): [k.box((0, y, z), (3.5, .16, .22), "PostWood") for y in (-1.75, 1.75)]; [k.box((x, 0, z - .004), (.16, 3.5, .22), "PostWood") for x in (-1.75, 1.75)]
    for s in (1, -1):      # crossed braces on the two sides without stairs
        L_ = math.hypot(3.3, H1 - .5); a = math.atan2(H1 - .5, 3.3) * s; k.box((-1.75 + .06 * s, 0, H1 / 2), (.07, L_, .13), "PostWood", Matrix.Rotation(a, 3, 'X')); k.box((0, 1.75 + .06 * s, H1 / 2), (L_, .07, .13), "PostWood", Matrix.Rotation(a, 3, 'Y'))
    def flight(base, d, side):
        """Steps going up along d from base; side = which way is outwards."""
        R = Matrix((d, side, UP)).transposed(); a = math.atan2(rise, run); l = math.hypot(rise, run) * n
        for i in range(n): k.box(base + d * run * (i + .5) + UP * (rise * (i + 1) - .035), (run + .05, 1.0, .07), "DeckWood", R)
        T_ = R @ Matrix.Rotation(-a, 3, 'Y')
        for g in (1, -1): k.box(base + d * run * n / 2 + side * g * .54 + UP * (rise * n / 2 - .06), (l, .08, .30), "PostWood", T_)
        for g in (1,): k.box(base + d * run * n / 2 + side * g * .56 + UP * (rise * n / 2 + 1.02), (l, .08, .08), "PaleWood", T_); [k.box(base + d * run * (i + .5) + side * g * .56 + UP * (rise * (i + 1) + .42), (.08, .08, 1.12), "PostWood") for i in (0, 4, 8, 11)]
        k.box(base + d * run * n / 2 - side * .56 + UP * (rise * n / 2 + 1.02), (l, .07, .07), "PaleWood", T_)
    X, Y = Vector((1, 0, 0)), Vector((0, 1, 0)); flight(Vector((-1.76, -2.52, 0)), X, -Y); flight(Vector((2.52, -1.76, H1)), Y, X)
    def floor(x0, x1, y0, y1, z): m = round((x1 - x0) / .3); s = (x1 - x0) / m; [k.box((x0 + s * (i + .5), (y0 + y1) / 2, z - .05 - .004 * (i % 2)), (s - .025, y1 - y0, .10), "DeckWood") for i in range(m)]; k.box(((x0 + x1) / 2, (y0 + y1) / 2, z - .125), (x1 - x0 - .04, y1 - y0 - .04, .03), "PostWood")
    floor(1.60, 3.10, -3.08, -1.76, H1); floor(-2.0, 1.94, -2.0, 2.0, H2); floor(1.95, 3.10, 1.60, 2.75, H2)
    for x, y, z in ((3.0, -2.98, H1), (1.72, -2.98, H1), (3.0, 1.72, H2), (3.0, 2.66, H2), (2.05, 2.66, H2)): k.box((x, y, (z + 1.05) / 2), (.13, .13, z + 1.05), "PostWood")
    def bar(a, b, z):
        a, b = Vector((*a, z)), Vector((*b, z)); R = Matrix.Rotation(math.atan2(b.y - a.y, b.x - a.x), 3, 'Z'); l = (b - a).length; [k.box((a + b) / 2 + UP * q, (l, .08, .08), "PaleWood", R) for q in (.55, 1.05)]; m = max(1, round(l / 1.3)); [k.box(a.lerp(b, i / m) + UP * .52, (.08, .08, 1.0), "PostWood") for i in range(1, m)]
    for a, b, z in (((1.72, -2.98), (3.0, -2.98), H1), ((3.0, -2.98), (3.0, -1.82), H1), ((3.0, 1.72), (3.0, 2.66), H2), ((3.0, 2.66), (2.05, 2.66), H2), ((1.86, 1.94), (-1.94, 1.94), H2), ((-1.94, 1.94), (-1.94, -1.94), H2), ((-1.94, -1.94), (1.86, -1.94), H2), ((1.86, -1.94), (1.86, 1.52), H2)): bar(a, b, z)
    [k.box((x, y, H2 + 2.18), (4.1, .16, .16) if x == 0 else (.16, 4.1, .164), "PostWood") for x, y in ((0, -1.75), (0, 1.75), (-1.75, 0), (1.75, 0))]
    roof(k, 4.2, 4.2, H2 + 2.26, 1.35, "ShakeMoss", .45); halflog(k, (-1.55, -1.2, H2 + .46), (-1.55, 1.2, H2 + .46), .21); [k.box((-1.55, y, H2 + .15), (.24, .20, .30), "PostWood") for y in (-.8, .8)]; hung(k, (.9, .2, H2 + 3.0), H2 + 2.15, .9, 1); k.box((.9, .2, H2 + 3.03), (.12, 3.6, .10), "PostWood")
    return k.done("BogTower")
def shelter():
    """A lean-to for walkers caught by the rain: open towards the fire (-y), its back to the wind."""
    k = M(); w = 3.4; H, B = 2.25, .75; a = math.atan2(H - B, 2.0)
    for x in (-w / 2, w / 2):
        k.tube((x, 0, -.3), (x, 0, H), .10, .085, "LogTar", 9); k.tube((x, 2.0, -.3), (x, 2.0, B), .10, .09, "LogTar", 9); [log(k, (x, .16, .16 + i * .235), (x, 1.86, .16 + i * .235), .12, "LogTar", 9) for i in range(3 if x else 0)]
    [log(k, (-w / 2 + .1, 2.0, .14 + i * .235), (w / 2 - .1, 2.0, .14 + i * .235), .12, "LogTar", 9) for i in range(3)]; k.tube((-w / 2 - .3, 0, H + .02), (w / 2 + .3, 0, H + .02), .095, .095, "LogTar", 9); k.tube((-w / 2 - .3, 2.0, B + .02), (w / 2 + .3, 2.0, B + .02), .095, .095, "LogTar", 9)
    c = Vector((0, .92, (H + B) / 2 + .20)); R = Matrix.Rotation(-a, 3, 'X'); k.box(c, (w + .8, 3.0, .10), "Shake", R); [k.box(c + R @ Vector((0, -1.35 + i * .34, .085 + .012 * (i % 2))), (w + .86, .40, .07), "ShakeMoss", R @ Matrix.Rotation(.10, 3, 'X')) for i in range(9)]
    k.box((0, 1.10, .38), (w - .42, 1.30, .08), "PlankFresh"); [k.box((x, 1.10, .17), (.12, 1.2, .34), "PostWood") for x in (-1.2, 0, 1.2)]; k.card((-.75, 1.0, .426), (1, 0, 0), (0, 1, 0), 1.0, .82, 'Rugs', 'Rugs', 3)
    hung(k, (1.1, -.02, H - .08), 1.72, .8, 2); return k.done("BogShelter")
def fire():
    """A small ring of stones, a pot, and two split logs to sit on."""
    k = M(); r = random.Random(4); [k.box(ring(.62, i * .698, .08), (.34, .25, .26 + .06 * (i % 3)), "Kerb", Matrix.Rotation(i * .698 + r.uniform(-.2, .2), 3, 'Z')) for i in range(9)]; k.tube((0, 0, -.02), (0, 0, .05), .52, .48, "Coal", 12); [log(k, ring(.40, a, .08), ring(.04, a + .3, .38), .055, "OakDark", 7) for a in (i * 1.257 for i in range(5))]; [k.tube(ring(.08 * j, j * 2.1, .12), ring(.06 * j, j * 2.1 + .4, .46 + .16 * (j == 0)), .12, .015, "Flame", 7) for j in range(3)]
    for a in (PI, 0): R = Matrix.Rotation(a, 3, 'Z'); c = ring(1.75, a); halflog(k, c + R @ Vector((0, -.8, .42)), c + R @ Vector((0, .8, .42)), .23); [log(k, c + R @ Vector((-.22, y, .10)), c + R @ Vector((.22, y, .10)), .13, "LogTar", 9) for y in (-.5, .5)]
    return k.done("BogFire")
def fallen(seed):
    """A tree that gave up: half in the water, its broken limbs in the air, mushrooms and moss along its back. It lies along y; 0 = the water."""
    r = random.Random(seed); random.seed(seed); k = M(); l = r.uniform(5.5, 8.5); P = [Vector((0, -l / 2, .12)), Vector((r.uniform(-.2, .2), -l * .15, .22)), Vector((r.uniform(-.3, .3), l * .2, .12)), Vector((r.uniform(-.3, .3), l / 2, -.35))]; T_ = limb(k, P, (.46, .38, .30, .16), "DeadWood", 12, 6); k.sawn(P[0] - Vector((0, .01, 0)), (0, -1, 0), .45, True) if seed % 2 else None
    if seed % 2 == 0:      # torn out with its roots
        for i in range(8): a = i * .785 + r.uniform(-.2, .2); q = Vector((math.cos(a), 0, math.sin(a))); limb(k, (P[0] + Vector((0, .3, 0)) + q * .2, P[0] + q * r.uniform(.6, .8) - Vector((0, .15, 0)), P[0] + q * r.uniform(1.0, 1.6) - Vector((0, r.uniform(.1, .5), 0))), (.20, .10, .02), "DeadWood", 7, 3)
    for i in range(5):
        p, br = T_[int(len(T_) * r.uniform(.3, .85))]; a = r.uniform(.3, 2.8); q = Vector((math.cos(a), r.uniform(.1, .5), math.sin(a))); e = p + q * r.uniform(.8, 2.0); A_ = limb(k, (p, p.lerp(e, .55) + UP * .08, e), (br * .45, br * .25, .015), "DeadWood", 6, 3); [hang(k, A_, r.uniform(.3, .85), r.uniform(.25, .6), j) for j in range(3)]
    puffs(k, [(T_[j][0] + UP * T_[j][1] * .55, T_[j][1] * .85) for j in range(3, len(T_) - 5, 2)], 500, .07, "Moss")
    for i in range(6): p, br = T_[r.randrange(2, len(T_) - 5)]; s = r.choice((1, -1)); c = p + Vector((s * br * .9, 0, br * r.uniform(.0, .5))); g = r.uniform(.10, .19); [k.tube(c - UP * .02, c + UP * .035, g, g * .75, "GlowCap", 10)]
    q = k.done("FallenTree"); q["posts"] = "[]"; return q      # its mushrooms glow, but are no lamps
def lost(seed):
    """One of the villages' lanterns, sunk askew in the moss and still burning."""
    r = random.Random(seed); q = M(); lantern(q, (0, 0, 0), .40, .13, (4, 6)[seed % 2], 1.2, ("Iron", "Patina", "Gold")[seed % 3]); k = M(); k.merge(q, Matrix.Rotation(r.uniform(.25, .6), 3, 'X') @ Matrix.Rotation(r.uniform(-.3, .3), 3, 'Y'), (0, 0, -.05)); random.seed(seed); puffs(k, [(Vector((.16, .12, -.03)), .17), (Vector((-.18, .02, -.05)), .15)], 120, .06, "Moss"); return lit(k.done("LostLantern"), .10)
def lily(seed):
    """Round pads with the notch real ones have, their edges just lifted, and here and there a water lily."""
    r = random.Random(seed); k = M(); spots = []
    for _ in range(60):
        g = r.uniform(.15, .33); a, q = r.uniform(0, 6.28), 1.5 * math.sqrt(r.random()); c = Vector((math.cos(a) * q, math.sin(a) * q, .015 + .006 * (len(spots) % 3)))
        if len(spots) < 11 and all((c - o).length > (g + h_) * .96 for o, h_ in spots): spots.append((c, g))
    for i, (c, g) in enumerate(spots):
        t = r.uniform(0, 6.28); E = [c + Vector((math.cos(t + .16 + j * .597) * g, math.sin(t + .16 + j * .597) * g, .012)) for j in range(11)]; [k.face([c, a, b], "PadLeaf", [(0, 0)] * 3) for a, b in zip(E, E[1:])]
        if i % 4 == 1:
            for m, (n, l, up) in enumerate(((8, .15, .30), (7, .11, .75), (5, .07, 1.3))):
                for j in range(n): a = j * 6.283 / n + m * .4; d = Vector((math.cos(a) * math.cos(up), math.sin(a) * math.cos(up), math.sin(up))); s = Vector((-math.sin(a), math.cos(a), 0)) * l * .27; b = c + UP * .03; k.face([b, b + d * l * .6 - s, b + d * l, b + d * l * .6 + s], ("PetalB", "White")[i % 8 == 1], [(0, 0)] * 4); k.face([b, b + d * l * .6 + s, b + d * l, b + d * l * .6 - s], ("PetalB", "White")[i % 8 == 1], [(0, 0)] * 4)
            k.tube(c + UP * .03, c + UP * .085, .028, .02, "Gold", 7)
    return k.done("Lily")
def cotton(seed):
    """Bog cotton: thin stalks with white tufts that nod in the wind."""
    r = random.Random(seed); k = M()
    for i in range(7):
        p = Vector((r.uniform(-.28, .28), r.uniform(-.28, .28), 0)); h_ = r.uniform(.38, .66); e = p + Vector((r.uniform(-.09, .09), r.uniform(-.09, .09), h_)); k.tube(p, e, .007, .005, "Bush", 4); [k.tube(e + UP * a, e + UP * b, q, u, "CottonTuft", 6) for a, b, q, u in ((-.02, .035, .012, .046), (.035, .075, .046, .034), (.075, .10, .034, .004))]
    return k.done("FlowerCotton")
def petals(seed, wide=1.5, n=46):
    """Golden petals lying where they fell."""
    r = random.Random(seed); k = M()
    for i in range(n): a, q = r.uniform(0, 6.28), wide * math.sqrt(r.random()); c = Vector((math.cos(a) * q, math.sin(a) * q, .020 + .004 * (i % 4))); t = r.uniform(0, 6.28); u, v = Vector((math.cos(t), math.sin(t), 0)) * .055, Vector((-math.sin(t), math.cos(t), 0)) * .034; k.face([c - u, c - v, c + u + UP * .010, c + v], "PetalGold", [(0, 0)] * 4)
    return k.done("FlowerPetals")

def themire(PLAN, h, home, note, inside, path_at, tree):
    """Builds the Mire. Gives back the camera views."""
    P = PLAN["themire"]; BOG, DK = P["bog"], P["deck"]; put = lambda me, x, y, t=0, dz=0, s=1: stand(me, (x, y, h(x, y) + dz), t, s); r = random.Random(21); random.seed(21)
    x, y, t = P["hut"]; home((x, y, DK), t, "stiltB", 5.6, 7.4, BOG)
    # ---- The walk, cut into stretches of 13 m ----
    nx, ny, nr = P["nest"]; e = Vector((*P["walks"][1][-1], 0)); d = (Vector((nx, ny, 0)) - e).normalized(); a_ = math.atan2(d.y, d.x) - PI / 2; deck, ends_, gone, ties = landing(e, a_, [([Vector((*p, 0)) for p in L_], w == 1, -1 if w == 1 else 1) for w, L_ in enumerate(P["walks"]) if w])
    for w, L in enumerate(P["walks"]):
        L = [Vector((*p, 0)) for p in L] if w == 0 else ends_[w - 1]; s = [0]; [s.append(s[-1] + (b - a).length) for a, b in zip(L, L[1:])]; n = max(2, round(s[-1] / .46)); Q = [Vector((float(np.interp(s[-1] * i / n, s, [p.x for p in L])), float(np.interp(s[-1] * i / n, s, [p.y for p in L])), 0)) for i in range(n + 1)]
        parts = max(1, round(n / 28)); cuts = [round(n * i / parts) for i in range(parts + 1)]
        for a, b in zip(cuts, cuts[1:]): stand(walk(Q[a:b + 1], 1 if w == 2 else -1, BOG - DK, b == n, gone if w else None, (ties[1] if w == 2 and a == 0 else None, ties[0] if w == 1 and b == n else None)), (Q[a].x, Q[a].y, DK))
        for i in range(0, n - 3, 4): a, b = Q[i], Q[i + 4]; d = (b - a).normalized(); m = (a + b) / 2; note((m.x, m.y), math.atan2(d.y, d.x), (b - a).length + .5, 1.12)
    LP = lamp(); [stand(LP, (x, y, DK), t + PI / 2) for x, y, t in P["lamps"]]
    [(put(gate(i), x, y, t), [note((x + math.cos(t) * g * 2.75, y + math.sin(t) * g * 2.75), t, 1.2, .8) for g in (1, -1)]) for i, (x, y, t) in enumerate(P["gates"])]
    # ---- The islet ----
    x, y, t = P["tower"]; put(tower(), x, y, t); note((x + math.sin(t) * 3.3, y - math.cos(t) * 3.3), t, 6.6, 6.2); x, y, t = P["shelter"]; put(shelter(), x, y, t); note((x + math.sin(t) * .2, y - math.cos(t) * .2), t, 4.0, 2.7); x, y = P["fire"]; put(fire(), x, y, .1); note((x, y - 1), 0, 4.4, 2.0)
    # ---- The end of the walk: a landing with steps down into the water, and her stump across from it ----
    a = a_; k = deck
    [k.box((0, 4.35 + .17 + i * .34, -.06 - (i + 1) * .19), (2.1, .36, .12), "DeckWood") for i in range(6)]; [k.box((g * 1.0, 4.35 + 1.0, -.62), (.12, 2.3, .22), "PostWood", Matrix.Rotation(-math.atan2(.19, .34), 3, 'X')) for g in (1, -1)]; stand(k.done("Boardwalk"), (e.x, e.y, DK + .035), a); m = e - d * 2.7; note((m.x, m.y), a, 4.8, 9.8)
    sx, sy = nx + d.x * 8.5, ny + d.y * 8.5; stand(nest(), (sx, sy, .45), a); note((sx + math.sin(a) * 6, sy - math.cos(a) * 6), a, 13, 13)
    LO = [lost(i) for i in range(4)]; spots = [(sx + math.cos(q) * g, sy + math.sin(q) * g) for q, g in ((a - 1.9, 7.6), (a - 1.25, 8.4), (a - 2.4, 8.8), (a - .7, 7.9), (a - 2.9, 7.7), (a - 1.55, 10.6))] + [(221.4, -221.6), (223.6, -209.6), (236.4, -198.6), (262.2, -181.4), (269.8, -209.0), (243.6, -174.8), (262.6, -230.6)]
    [stand(LO[i % 4], (x, y, max(h(x, y), BOG - .06)), i * 1.7, 1.1) for i, (x, y) in enumerate(spots)]; [note((x, y), 0, .9, .4) for x, y in spots]
    # ---- What grows and what died ----
    DT = [dead_tree(i) for i in range(5)]; SH = [shrooms(i) for i in range(3)]; RD = [reeds(i) for i in range(3)]; LI = [lily(i) for i in range(3)]; CO = [cotton(i) for i in range(3)]; FA = [fallen(i) for i in range(4)]; B_ = [tree(31, "BirchLeaf", 4.6), tree(32, "BirchLeaf", 5.8)]; done = []; n = dict(dead=0, fallen=0, birch=0, reeds=0, lily=0, cotton=0, shrooms=0); far = lambda x, y, g: all((x - a) ** 2 + (y - b) ** 2 > g * g for a, b in done); arena = lambda x, y: math.hypot(x - nx, y - ny)
    cx, cy = 236, -172; rnd = lambda q: (cx + r.uniform(-q, q) * 1.06, cy + r.uniform(-q, q))
    for _ in range(9000):
        x, y = rnd(82); z = h(x, y)
        if n["dead"] < 120 and z < 1.25 and arena(x, y) > 17 and not inside(x, y, 2.6) and path_at(x, y) > 3 and far(x, y, 6.0): stand(DT[n["dead"] % 5], (x, y, z - .1), x, r.uniform(.75, 1.2)); done.append((x, y)); n["dead"] += 1
        elif n["fallen"] < 22 and .15 < z < .95 and arena(x, y) > 19 and not inside(x, y, 5.4) and path_at(x, y) > 6 and far(x, y, 4.6): t = r.uniform(0, 6.28); stand(FA[n["fallen"] % 4], (x, y, BOG - .02), t, r.uniform(.8, 1.1)); done.extend(((x, y), (x - math.sin(t) * 3, y + math.cos(t) * 3), (x + math.sin(t) * 3, y - math.cos(t) * 3))); note((x, y), t, 1.4, 3.6); note((x + math.sin(t) * 2.4, y - math.cos(t) * 2.4), t, 1.4, 1.0); n["fallen"] += 1
        elif n["birch"] < 90 and 1.05 < z < 2.6 and not inside(x, y, 2.4) and path_at(x, y) > 2.4 and math.hypot(x - P["islet"][0], y - P["islet"][1]) > 9 and far(x, y, 3.6): stand(B_[n["birch"] % 2], (x, y, z - .1), x, r.uniform(.6, 1.05)); done.append((x, y)); n["birch"] += 1
    for _ in range(26000):
        x, y = rnd(82); z = h(x, y); wet = BOG - z
        if inside(x, y, .5): continue
        if n["reeds"] < 620 and -.18 < wet < .45 and arena(x, y) > 15 and noise.noise(Vector((x * .11, y * .11, 3))) > -.05: stand(RD[n["reeds"] % 3], (x, y, z + .1), x, r.uniform(.75, 1.2)); n["reeds"] += 1
        elif n["lily"] < 150 and .30 < wet < 3 and arena(x, y) > 12 and not inside(x, y, 1.7) and noise.noise(Vector((x * .09, y * .09, 7))) > .05: stand(LI[n["lily"] % 3], (x, y, BOG), x, r.uniform(.8, 1.35)); n["lily"] += 1
        elif n["cotton"] < 700 and -.9 < wet < -.05 and path_at(x, y) > .3 and noise.noise(Vector((x * .13, y * .13, 1))) > .04: stand(CO[n["cotton"] % 3], (x, y, z - .01), x, r.uniform(.85, 1.4)); n["cotton"] += 1
        elif n["shrooms"] < 70 and -1.0 < wet < .02 and not inside(x, y, 1.0) and path_at(x, y) > 1 and any((x - a) ** 2 + (y - b) ** 2 < 5 for a, b in done): stand(SH[n["shrooms"] % 3], (x, y, z), x, r.uniform(.45, 1.0)); n["shrooms"] += 1
    print("MIRE", n, "stump at", round(sx, 1), round(sy, 1)); pool("Bog", "Bogwater", (cx - 86, cx + 86, cy - 84, cy + 84), BOG, h, .8, lambda x, y: math.hypot((x - 236) / 1.08, y + 172) > 84)
    b = Vector((*P["walks"][0][22], 0)); c = Vector((*P["walks"][0][60], 0)); f = e + d * 3.4; return {"front": ((f.x, f.y, DK + 1.7), (sx, sy, 3.0), 22), "walk": ((b.x, b.y, DK + 1.7), (c.x, c.y, DK + 1.6), 22), "islet": ((236.6, -188.5, DK + 1.7), (228, -179, 4.2), 22), "above": ((200, -262, 58), (238, -178, 0), 28)}
