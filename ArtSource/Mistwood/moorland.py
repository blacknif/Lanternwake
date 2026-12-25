# Lanternwake - Mistwood/moorland.py
# Turfell, the sheep farmers' village on the moor: stone cottages under living roofs, dug into the hill, round one ring lane.
# On the brow stands the windmill (its sails turn in the game: Turning.cs). East of the road lies the hay meadow behind dry-stone
# walls. Where the lanes run and the homes stand is planned in paths.py; this file builds what people made.
from anikit import *
from landkit import *
from lamps import *
from woodland import log, ring, blade, stabbur, roof, chopping
PI = math.pi
for n, t, s, c in (("WallCore", "Dirt", 2.0, "5c5148"), ("Straw", "Straw", 1.5, "ffffff"), ("StrawOld", "Straw", 1.3, "d9c3a0"), ("MillRed", "Boards", 1.9, "b8564a"), ("Soil", "Dirt", 2.0, "7a6250"), ("Cabbage", "Smooth", 2, "9dbb74"), ("CabbageDark", "Smooth", 2, "6f9c6a")): paint(n, t, s, c)

def stones(k, p, along, r, hgt, n=3, wide=.46):
    """One stretch of dry-stone wall in place: p = points on the ground, along = which way the wall runs at each. No two courses are alike:
    long and short stones, some two courses high, all a little out of true, packed with earth so no light shows through."""
    L = p[-1][0]; f0 = len(k.f); Q = [0, .37, .70, 1.0]; busy = [[] for _ in range(n + 1)]
    def spot(m): q = next((j for j in range(len(p) - 1) if p[j + 1][0] >= m), len(p) - 2); a, b = p[q], p[q + 1]; t = max(0, min(1, (m - a[0]) / max(b[0] - a[0], 1e-6))); return a[1].lerp(b[1], t), math.atan2(*(b[1] - a[1]).yx), math.atan2(b[1].z - a[1].z, (b[1] - a[1]).xy.length)
    for c in range(n):
        s = r.uniform(-.25, 0)
        while s < L - .06:
            hit = next((e for a, e in busy[c] if a - .02 <= s < e), None)
            if hit: s = hit; continue
            stop = min([a for a, _ in busy[c] if a > s] + [L + .04]); w = r.uniform(.24, .46) if r.random() < .45 else r.uniform(.46, .80); w = stop - s if stop - s - w < .16 else w; tall = c < n - 1 and .34 < w < .62 and r.random() < .22
            if tall: busy[c + 1].append((s, s + w))
            at, g, tilt = spot(s + w / 2); z0, z1 = hgt * Q[c], hgt * Q[c + 1 + tall]; low = .26 if c == 0 else 0; lean = r.uniform(-.045, .045); k.box(at + UP * ((z0 + z1 - low) / 2), (w + .012, wide * (1.14 - .09 * c) * r.uniform(.92, 1.08), z1 - z0 + low + .010), "FieldStone", Matrix.Rotation(g + r.uniform(-.05, .05), 3, 'Z') @ Matrix.Rotation(-tilt + lean, 3, 'Y')); s += w
    s = .02
    while s < L - .06:      # the top row stands on edge, as real ones do, shoulder to shoulder
        w = r.uniform(.13, .23); at, g, tilt = spot(s + w / 2); e = r.uniform(.25, .34); k.box(at + UP * (hgt + e / 2 - .035), (w + .02, wide * r.uniform(.80, 1.0), e), "FieldStone", Matrix.Rotation(g + r.uniform(-.06, .06), 3, 'Z') @ Matrix.Rotation(r.uniform(-.17, -.05), 3, 'Y')); s += w
    k.rough(f0, .050, 3.1)
    for a, b in zip(p, p[1:]): d = b[1] - a[1]; k.box((a[1] + b[1]) / 2 + UP * (hgt * .5 - .04), (d.length + .02, wide * .60, hgt * 1.02), "WallCore", Matrix.Rotation(math.atan2(d.y, d.x), 3, 'Z') @ Matrix.Rotation(-math.atan2(d.z, d.xy.length), 3, 'Y'))
def drywall(P, h, note, seed, hgt=.95, name="DryWall", piece=6.0):
    """A wall that follows the ground, cut into short pieces so the game only draws what is in sight."""
    r = random.Random(seed); P = [Vector(p) for p in P]; run = [0.0]
    for a, b in zip(P, P[1:]): run.append(run[-1] + (b - a).length)
    def at(s): j = next((i for i in range(len(P) - 1) if run[i + 1] >= s - 1e-6), len(P) - 2); q = P[j].lerp(P[j + 1], max(0, min(1, (s - run[j]) / max(run[j + 1] - run[j], 1e-6)))); return Vector((q.x, q.y, h(q.x, q.y)))
    n = max(1, round(run[-1] / piece)); L = run[-1] / n
    for i in range(n):
        m = max(2, round(L / .8)); o = at((i + .5) * L); pts = [(j * L / m, at(i * L + j * L / m) - o) for j in range(m + 1)]; k = M(); stones(k, pts, None, r, hgt); stand(k.done(name), o); a, b = pts[0][1], pts[-1][1]; t = math.atan2(b.y - a.y, b.x - a.x); note((o.x - math.sin(t) * .5, o.y + math.cos(t) * .5), t, L + .2, .05)
def strands(k, r, p, n, count, lo=.25, hi=.6, mat="Straw"):
    """Loose straw sticking out of a stack: p() gives a spot on it and which way is out."""
    for _ in range(count):
        c, o = p(); t = r.uniform(lo, hi); d = (UP * -1 + o * r.uniform(.15, .6) + Vector((r.uniform(-.3, .3), r.uniform(-.3, .3), 0))).normalized(); s = o.cross(d).normalized() * r.uniform(.018, .034); c = c + o * .012; f = [c - s, c + s, c + s * .4 + d * t, c - s * .4 + d * t]; f = f if (f[1] - f[0]).cross(f[2] - f[1]).dot(o) > 0 else f[::-1]; k.face(f, mat, [(c.x, 0), (c.x + .06, 0), (c.x + .06, t), (c.x, t)])
def haystack(seed):
    r = random.Random(seed); k = M(); P = [(1.20, -.15), (1.42, .45), (1.38, 1.05), (1.08, 1.65), (.62, 2.15), (.12, 2.45)]
    for (a, z), (b, y) in zip(P, P[1:]): k._tube(Vector((0, 0, z)), Vector((0, 0, y)), a, b, "Straw", 20)
    def spot(): z = r.uniform(.25, 2.3); a = r.uniform(0, 6.283); q = float(np.interp(z, [y for _, y in P], [x for x, _ in P])); return ring(q, a, z), ring(1, a)
    strands(k, r, spot, 0, 420); k.tube((0, 0, 2.3), (0, 0, 3.0), .045, .035, "PostWood", 7)
    for i in range(4): a = i * PI / 2 + .3; [k.tube(ring(q + .03, a, z), ring(w + .03, a, y), .018, .018, "Rope", 5) for (q, z), (w, y) in zip(P[1:], P[2:])]; k.box(ring(1.47, a, .36), (.20, .16, .24), "FieldStone", Matrix.Rotation(a, 3, 'Z'))
    return k.done("HayStack")
def hesje(seed, L=6.4):
    """A Norwegian hay rack: posts with wires between them, slanted end posts to keep it tight, and the hay hung over it to dry."""
    r = random.Random(seed); k = M(); n = 5; X = [-L / 2 + L * i / (n - 1) for i in range(n)]
    for x in X: k.tube((x, 0, -.3), (x + r.uniform(-.04, .04), 0, 2.35), .055, .045, "PostWood", 8)
    for g in (1, -1): k.tube((g * (L / 2 + 1.0), 0, -.2), (g * L / 2, 0, 1.9), .05, .045, "PostWood", 7); [k.tube((g * L / 2, 0, z), (g * (L / 2 + .95), 0, .05 + z * .1), .010, .010, "Iron", 4) for z in (.9, 1.5, 2.1)]
    S = [(.30, .52), (.36, .95), (.30, 1.45), (.24, 1.85), (.10, 2.16)]; x0, x1 = -L / 2 + .12, L / 2 - .12 - r.uniform(0, 1.3); m = 10; wob = lambda i, j, g: .05 * math.sin(i * 1.7 + j * 2.1 + g + seed)
    for g in (1, -1):
        G = [[Vector((x0 + (x1 - x0) * i / m, g * (w + wob(i, j, g)), z + (.10 * math.sin(i * 1.3 + g) if j == 0 else 0))) for i in range(m + 1)] for j, (w, z) in enumerate(S)]
        for j in range(len(S) - 1): [k.face([G[j][i], G[j][i + 1], G[j + 1][i + 1], G[j + 1][i]][::-g], "Straw" if j else "StrawOld", [(G[j][i].x, S[j][1]), (G[j][i + 1].x, S[j][1]), (G[j + 1][i + 1].x, S[j + 1][1]), (G[j + 1][i].x, S[j + 1][1])][::-g]) for i in range(m)]
        def spot(g=g): z = r.uniform(.72, 2.1); return Vector((r.uniform(x0, x1), g * (float(np.interp(z, [b for _, b in S], [a for a, _ in S])) + .03), z)), Vector((0, g, .12)).normalized()
        strands(k, r, spot, 0, 260, .2, .5)
    for x, g in ((x0, -1), (x1, 1)): e = [Vector((x, w, z)) for w, z in S] + [Vector((x, -w, z)) for w, z in S[::-1]]; k.face(e if g > 0 else e[::-1], "Straw", [(p.y, p.z) for p in (e if g > 0 else e[::-1])])
    T_ = [(x0 + (x1 - x0) * i / m) for i in range(m + 1)]; [k.face([(a, -.10, 2.15), (b, -.10, 2.15), (b, .10, 2.15), (a, .10, 2.15)], "Straw", [(a, 0), (b, 0), (b, .2), (a, .2)]) for a, b in zip(T_, T_[1:])]; return k.done("Hesje")
def bank(w, d, seed):
    """Earth heaped against both side walls and grown over: it keeps the wind out. The windows stay clear above it."""
    r = random.Random(seed); k = M()
    for s in (1, -1):
        a, b, y0, y1, H = w / 2 + .12, w / 2 + 1.35, .55, d - .1, .90; p = lambda x, y, z: Vector((s * x, y, z)); A = [p(a, y0 + .35, H), p(a, y1 - .35, H)]; B = [p(b, y0, -.25), p(b, y1, -.25)]; A0, A1 = p(a, y0 - .25, -.25), p(a, y1 + .25, -.25)
        for q in ([B[0], B[1], A[1], A[0]], [A0, B[0], A[0]], [B[1], A1, A[1]]):
            n = (q[1] - q[0]).cross(q[2] - q[1]); q = q if n.z > 0 else q[::-1]; n = n.normalized() * (1 if n.z > 0 else -1); k.face(q, "TurfTop", [(v.x, v.y) for v in q])
            for t in ([(q[0], q[1], q[2]), (q[0], q[2], q[3])] if len(q) == 4 else [tuple(q)]):
                area = (t[1] - t[0]).cross(t[2] - t[0]).length / 2
                for _ in range(int(area * 62)):
                    u, v = r.random(), r.random(); u, v = (1 - u, 1 - v) if u + v > 1 else (u, v); c = t[0] + (t[1] - t[0]) * u + (t[2] - t[0]) * v
                    if abs(c.x) > a + .10: blade(k, c, (n * .5 + UP * .7 + Vector((r.uniform(-.3, .3), r.uniform(-.3, .3), 0))).normalized(), r, .18, .38)
    return k.done("TurfBank")
HUB = 7.15
def mill():
    """The windmill: a red timber house on a stone foot. It can be swung into the wind with the long pole at its back."""
    k = M(); r = random.Random(8); w, d, z0, H = 3.3, 3.9, 3.15, 4.3
    for i in range(6):
        a, b = 2.75 - i * .10, 2.75 - i * .10 - .06; m = 15
        for j in range(m): t = (j + (i % 2) * .5) * 2 * PI / m; k.box(ring(a - .28, t, i * .46 + .10), (.56, 2 * PI * a / m - .02, .45 + r.uniform(-.02, .01)), "FieldStone", Matrix.Rotation(t + r.uniform(-.03, .03), 3, 'Z'))
    k.tube((0, 0, -.2), (0, 0, 2.70), 2.4, 2.0, "StoneDark", 16); k.tube((0, 0, 2.6), (0, 0, z0), .34, .34, "Oak", 12); [k.box((0, 0, 2.84), (4.2 if i else .34, .34 if i else 4.2, .30), "Oak") for i in (0, 1)]; [k.tube(ring(1.9, a, 2.72), ring(.5, a, z0 - .02), .13, .12, "Oak", 8) for a in (PI / 4 + i * PI / 2 for i in range(4))]
    k.box((0, 0, z0 + .10), (w + .22, d + .22, .24), "PostWood"); k.box((0, 0, z0 + H / 2 + .1), (w, d, H), "MillRed")
    for x in (-1, 1):
        for y in (-1, 1): k.box((x * w / 2, y * d / 2, z0 + H / 2 + .12), (.22, .22, H), "RailWhite")
    up = 1.75; a = math.atan2(up, w / 2); zt = z0 + H + .1
    for y, g in ((-d / 2, 1), (d / 2, -1)): k.face([(-w / 2, y, zt), (w / 2, y, zt), (0, y, zt + up)][::g], "MillRed", [(0, 0), (w, 0), (w / 2, up)][::g]); [k.box((s * w / 4, y - g * .06, zt + up / 2 + .12), (math.hypot(up, w / 2) + .55, .10, .20), "RailWhite", Matrix.Rotation(s * a, 3, 'Y')) for s in (1, -1)]
    roof(k, w, d + .7, zt, up, "Shake", .5)
    for x, y, t in ((w / 2 + .02, -.5, PI / 2), (-w / 2 - .02, .5, -PI / 2)): c = Vector((x, y, z0 + 2.55)); g = 1 if x > 0 else -1; k.box(c, (.10, .86, 1.0), "RailWhite"); k.card(c + Vector((g * .06, 0, 0)), (0, g, 0), UP, .66, .80, "LitP", "Panes", 3); k.box(c + Vector((g * .06, 0, 0)), (.05, .05, .80), "RailWhite")
    y = d / 2 + .05; k.box((0, y, z0 + 1.20), (1.12, .12, 2.05), "RailWhite"); k.box((0, y + .05, z0 + 1.18), (.90, .08, 1.90), "Door"); k.tube((.30, y + .10, z0 + 1.15), (.30, y + .15, z0 + 1.15), .05, .05, "Iron", 8); doorlamp(k, .86, d / 2, z0 + 2.02, 1)
    k.box((0, y + .60, z0 + .06), (1.8, 1.15, .10), "DeckWood"); n = 13; top, foot = Vector((0, y + 1.15, z0 + .02)), Vector((0, y + 4.15, -.10))
    for i in range(1, n): p = top.lerp(foot, i / n); k.box(p, (1.15, .30, .06), "DeckWood")
    for s in (1, -1): k.tube(top + Vector((s * .62, 0, -.06)), foot + Vector((s * .62, 0, -.06)), .07, .07, "PostWood", 7); k.tube(top + Vector((s * .66, -.05, .95)), foot + Vector((s * .66, 0, .95)), .035, .035, "PaleWood", 6); [k.tube(top.lerp(foot, q) + Vector((s * .66, 0, 0)), top.lerp(foot, q) + Vector((s * .66, 0, .95)), .035, .035, "PostWood", 6) for q in (0, .33, .66, .99)]; k.tube((s * .86, y + .05, z0 + .1), (s * .86, y + .05, z0 + 1.05), .04, .04, "PostWood", 6); k.tube((s * .86, y + .05, z0 + 1.0), (s * .66, y + 1.10, z0 + .97), .035, .035, "PaleWood", 6)
    k.tube((1.25, d / 2, z0 + .1), (1.55, d / 2 + 5.4, .75), .11, .08, "Oak", 8); [k.tube((1.55 + g * .5, d / 2 + 5.2, -.1), (1.55, d / 2 + 5.3, .86), .05, .05, "PostWood", 6) for g in (1, -1)]
    k.tube((0, -d / 2 + .3, HUB), (0, -d / 2 - .42, HUB), .21, .19, "OakDark", 12); k.box((0, -d / 2 - .06, HUB), (.75, .12, .75), "RailWhite"); return k.done("Windmill")
def sails():
    """Four lattice sails with their cloths half set. The model's middle is the axle, so the game can simply turn it."""
    k = M(); k.tube((0, .14, 0), (0, -.34, 0), .27, .24, "OakDark", 12); k.tube((0, -.34, 0), (0, -.40, 0), .16, .10, "Iron", 10); L = 4.65
    for i in range(4):
        R = Matrix.Rotation(i * PI / 2, 3, 'Y'); y = -.12 if i % 2 else -.24; put_ = lambda c, d, m: k.box(R @ Vector(c), d, m, R); put_((0, y, L / 2), (.17, .13, L), "Oak"); [put_((x, y - .01, 2.75), (.06, .05, 3.6), "PaleWood") for x in (.46, .94)]; [put_((.47, y + .02, .98 + j * .32), (1.0, .045, .055), "PaleWood") for j in range(12)]
        a, b, z0, z1 = .10, .92, 1.0, 3.55; c = lambda x, z, o: R @ Vector((x, y - .055 - o, z)); m = 5; O = lambda q: .10 * math.sin(PI * q)
        for j in range(m): u, v = j / m, (j + 1) / m; q = [c(a, z0 + (z1 - z0) * u, 0), c(b, z0 + (z1 - z0) * u, O(u)), c(b, z0 + (z1 - z0) * v, O(v)), c(a, z0 + (z1 - z0) * v, 0)]; U = [(a, u * 2.5), (b, u * 2.5), (b, v * 2.5), (a, v * 2.5)]; k.face(q, "Linen", U); k.face([p + Vector((0, .008, 0)) for p in q[::-1]], "Linen", U[::-1])
    return k.done("MillSails")
def kale():
    k = M(); r = random.Random(5)
    for j in range(5):
        x = -2.8 + j * 1.4; k.box((x, 0, .04), (.86, 6.0, .30), "Soil")
        for i in range(8):
            c = Vector((x + r.uniform(-.06, .06), -2.6 + i * .74, .19)); s = r.uniform(.8, 1.15); m = "CabbageDark" if j % 2 else "Cabbage"
            if j == 4: [cutout(k, c + UP * .22, (math.cos(q), math.sin(q), 0), UP, .5, .5, FERN) for q in (.3, 1.35, 2.4)]; continue
            k.tube(c, c + UP * .16 * s, .10 * s, .11 * s, m, 8)
            for q in range(9): a = q * 2.4; o = ring(1, a); e = Vector((-o.y, o.x, 0)) * .10 * s; f = .5 + .5 * (q % 3) / 2; p = c + o * .07 * s + UP * .05; g = [p - e * .6, p + o * .13 * s * f - e + UP * .10 * s, p + o * .25 * s * f + UP * (.12 + .05 * (q % 2)) * s, p + o * .13 * s * f + e + UP * .10 * s, p + e * .6]; k.face(g[::-1], m, [(0, 0)] * 5); k.face([v - UP * .006 for v in g], m, [(0, 0)] * 5)
    return k.done("KalePatch")
def skeps():
    k = M(); k.box((0, 0, .52), (3.2, .62, .07), "PaleWood"); [k.box((x, 0, .24), (.10, .50, .52), "PostWood") for x in (-1.35, 0, 1.35)]
    for i, x in enumerate((-1.15, -.38, .40, 1.17)):
        for j in range(8): z = .56 + j * .072; q = .27 * math.cos(min(1.45, (j / 7.6) ** 1.7 * 1.5)) + .02; k.tube((x, 0, z), (x, 0, z + .070), q, q * .98, "Straw" if (i + j) % 2 else "StrawOld", 13)
        k.box((x, -.27, .60), (.10, .05, .055), "Coal")
    k.box((0, 0, 1.52), (3.5, 1.05, .06), "Shake", Matrix.Rotation(.18, 3, 'X')); [k.tube((x, y, 0), (x, y, 1.5 + y * .15), .05, .045, "PostWood", 7) for x in (-1.6, 1.6) for y in (-.40, .40)]; shakes(k, Vector((0, 0, 1.52)), Matrix.Rotation(.18, 3, 'X') @ Matrix.Rotation(PI / 2, 3, 'Z'), 1.05, 3.5, .06, -1, 3, pitch=.26); return k.done("Skeps")
def woolline():
    """Freshly dyed wool hung up to dry."""
    k = M(); [k.tube((x, 0, -.2), (x, 0, 2.1), .06, .05, "PostWood", 8) for x in (-2.4, 0, 2.4)]
    for s in (-1, 1):
        z = lambda x: 1.95 - .14 * math.sin(PI * abs(x) / 2.4); X = [s * 2.4 * i / 8 for i in range(9)]; [k.tube((a, 0, z(a)), (b, 0, z(b)), .014, .014, "Rope", 5) for a, b in zip(X, X[1:])]
        for i in range(5): x = s * (.42 + i * .39); m = ("ClothRed", "ClothGold", "ClothTeal", "ClothCream", "ClothMint")[(i + (s > 0) * 2) % 5]; [k.tube((x + g * .05, 0, z(x) + .02), (x + g * .075, 0, z(x) - .62), .040, .055, m, 7) for g in (1, -1)]; k.tube((x, 0, z(x) - .70), (x, 0, z(x) - .58), .05, .13, m, 9); k.tube((x, 0, z(x) - .20), (x, 0, z(x) - .14), .105, .105, "Linen", 8)
    k.tube((1.2, .8, 0), (1.2, .8, .52), .36, .42, "OakLight", 13); k.tube((1.2, .8, .44), (1.2, .8, .47), .37, .37, "ClothRed", 13); [k.tube((1.2, .8, z), (1.2, .8, z + .05), .40 + z * .08, .40 + z * .08, "Iron", 13) for z in (.10, .36)]; return k.done("WoolLine")
def dairy():
    """The cheese bench outside the dairy: wheels to turn, a churn, and milk cans in the shade."""
    k = M(); k.box((0, 0, .78), (2.2, .75, .07), "Honey"); [k.box((x, y, .38), (.10, .10, .74), "PostWood") for x in (-.95, .95) for y in (-.27, .27)]; k.box((0, 0, .25), (1.9, .60, .05), "PaleWood")
    for x, y, z, q, t in ((-.75, 0, .82, .25, .15), (-.75, 0, .98, .23, .14), (-.18, .08, .82, .24, .16), (.35, -.05, .82, .20, .13), (.35, -.05, .96, .17, .12), (-.5, 0, .28, .24, .15), (.15, 0, .28, .25, .16)): k.tube((x, y, z), (x, y, z + t), q, q, "ClothGold" if z != .96 else "ClothCream", 16)
    k.tube((1.65, 0, 0), (1.65, 0, .80), .24, .17, "OakLight", 13); [k.tube((1.65, 0, z), (1.65, 0, z + .05), .245 - z * .085, .245 - z * .085, "Iron", 13) for z in (.10, .60)]; k.tube((1.65, 0, .80), (1.65, 0, .84), .19, .17, "Oak", 13); k.tube((1.65, 0, .84), (1.65, 0, 1.45), .022, .022, "OakDark", 7)
    for x in (-1.5, -1.95): k.tube((x, .1, 0), (x, .1, .46), .17, .17, "Iron", 13); k.tube((x, .1, .46), (x, .1, .58), .17, .10, "Iron", 13); k.tube((x, .1, .58), (x, .1, .68), .11, .12, "Iron", 13)
    return k.done("DairyBench")
def cairn():
    """Turfell's lamps: flat stones piled up, with a lantern in the top."""
    k = M(); r = random.Random(2); z = -.15
    for i in range(8): q = .46 - i * .030; t = r.uniform(.17, .23); a = [(math.cos(j * PI / 3.5) * q * r.uniform(.88, 1.1), math.sin(j * PI / 3.5) * q * r.uniform(.88, 1.1)) for j in range(7)]; slab(k, a, t - .012, "FieldStone", (r.uniform(-.02, .02), r.uniform(-.02, .02), z), .95); z += t
    lantern(k, (0, 0, z), .40, .15, 4, 1.05, "Iron", "Patina"); return lit(k.done("StreetLampCairn"), .20)
def gate():
    """Two stout stone posts at the edge of the village, a lantern on each, the wooden gate standing open."""
    k = M(); r = random.Random(4)
    for s in (1, -1):
        x = s * 2.55; z = -.2
        for i in range(5): t = r.uniform(.36, .44); k.box((x + r.uniform(-.02, .02), 0, z + t / 2), (.86 - i * .02, .86 - i * .02, t - .015), "FieldStone", Matrix.Rotation(r.uniform(-.05, .05), 3, 'Z')); z += t
        k.box((x, 0, z + .07), (1.02, 1.02, .16), "Kerb"); lantern(k, (x, 0, z + .15), .46, .18, 4, 1.05, "Iron", "Patina")
        [k.box((x - s * .10, .48 + 1.0, .25 + j * .26), (.06, 1.9, .11), "DeckWood") for j in range(4)]; [k.box((x - s * .10, y, .66), (.10, .11, 1.15), "PostWood") for y in (.56, 2.38)]; k.box((x - s * .15, 1.48, .64), (.05, 2.05, .10), "DeckWood", Matrix.Rotation(.40, 3, 'X'))
    return k.done("StoneGate")
def hurdle(): k = M(); [k.tube((0, y, 0), (0, y, 1.15), .05, .045, "PostWood", 7) for y in (-.85, .85)]; [k.tube((.05 * (j % 2 * 2 - 1), -.95, .22 + j * .15), (.05 * (j % 2 * 2 - 1), .95, .22 + j * .15), .035, .035, "PaleWood", 6) for j in range(6)]; return k.done("Hurdle")
def trough(): k = M(); k.box((0, 0, .10), (2.1, .66, .16), "FieldStone"); [k.box((x, y, .34), (a, b, .36), "FieldStone") for x, y, a, b in ((0, .27, 2.1, .13), (0, -.27, 2.1, .13), (.98, 0, .14, .41), (-.98, 0, .14, .41))]; k.face([(-.91, -.205, .44), (.91, -.205, .44), (.91, .205, .44), (-.91, .205, .44)], "BasinWater", [(0, 0)] * 4); return k.done("Trough")
def heather(seed):
    """Low cushions of heather: many tiny blooms, seen as one soft purple shape."""
    random.seed(seed); k = M(); r = random.Random(seed); B = [(Vector((r.uniform(-.38, .38), r.uniform(-.38, .38), .14)), r.uniform(.24, .36)) for _ in range(4)]; puffs(k, B, 230, .062, "Bush"); puffs(k, [(c + UP * .06, q * 1.05) for c, q in B], 420, .055, "Heather"); return k.done("Heather")

def turfell(PLAN, h, home, note, path_at, inside, steep, edge):
    P = PLAN["turfell"]; put = lambda me, x, y, t=0, dz=0, s=1: stand(me, (x, y, h(x, y) + dz), t, s); round_ = lambda x, y, r: note((x, y - r + .6), 0, 2 * r, 2 * r - .6)
    for i, (x, y, z, t) in enumerate(P["homes"]):
        w, d = (6.3, 7.4) if i % 2 else (6.0, 7.8); home((x, y, z - .02), t, "turf", w, d); stand(bank(w, d, i), (x, y, z - .02), t)
        for s in (1, -1): note((x + math.cos(t) * s * (w / 2 + .7) - math.sin(t) * .8, y + math.sin(t) * s * (w / 2 + .7) + math.cos(t) * .8), t, 1.5, d - .8)
    mx, my, mt = P["mill"]; put(mill(), mx, my, mt); front = Vector((math.sin(mt), -math.cos(mt), 0)) * 2.52; stand(sails(), (mx + front.x, my + front.y, h(mx, my) + HUB), mt); round_(mx, my, 3.0); note((mx - math.sin(mt) * 2.6, my + math.cos(mt) * 2.6), mt, 2.4, 5.0)
    fx, fy, fr = P["fold"]; g = P["fold_gap"]; drywall([(fx + math.cos(a) * fr, fy + math.sin(a) * fr) for a in np.linspace(g + .24, g + 2 * PI - .24, 40)], h, note, 1, 1.05, "SheepFold", 5.5); a = g + .30; put(hurdle(), fx + math.cos(a) * (fr + .3) + math.cos(g) * 1.35, fy + math.sin(a) * (fr + .3) + math.sin(g) * 1.35, g + PI / 2 + .5); put(trough(), fx - math.cos(g) * 2.6, fy - math.sin(g) * 2.6, g + PI / 2); note((fx - math.cos(g) * 2.6, fy - math.sin(g) * 2.6), g + PI / 2, 2.4, .6)
    HS = [haystack(i) for i in range(2)]; [(put(HS[i % 2], x, y, i, 0, s), round_(x, y, 1.7)) for i, (x, y, s) in enumerate(P["stacks"])]; HJ = [hesje(i) for i in range(3)]; [(put(HJ[i % 3], x, y, t), note((x - math.sin(t) * -.1, y + math.cos(t) * .1), t, 8.2, .3)) for i, (x, y, t) in enumerate(P["racks"])]
    for i, (x, y, t) in enumerate(P["stores"]): put(stabbur(i + 1), x, y, t); note((x + math.sin(t) * 2.6, y - math.cos(t) * 2.6), t, 4.4, 5.2)
    for i, W in enumerate(P["walls"]): drywall(W, h, note, 20 + i)
    for f, k_, w, d in ((kale, "kale", 7.2, 6.4), (skeps, "skeps", 3.6, 1.0), (woolline, "wool", 5.2, 1.2), (dairy, "dairy", 4.4, .9)): x, y, t = P[k_]; put(f(), x, y, t); note((x + math.sin(t) * (d / 2 - .5), y - math.cos(t) * (d / 2 - .5)), t, w, d - .5)
    put(well(), *P["well"], .5); round_(*P["well"], 1.5); G_ = gate(); [put(G_, x, y, t) for x, y, t in P["gates"]]; [note((x + math.cos(t) * s * 2.55 - math.sin(t) * .5, y + math.sin(t) * s * 2.55 + math.cos(t) * .5), t, 1.1, 2.0) for x, y, t in P["gates"] for s in (1, -1)]
    LC = cairn(); [put(LC, x, y, i) for i, (x, y) in enumerate(P["lamps"])]; HE = [heather(i) for i in range(3)]; r = random.Random(31); n = tries = 0; x0, y0 = P["middle"]
    while n < 900 and tries < 60000:      # heather grows in drifts, thickest away from the yards
        tries += 1; x, y = x0 + r.uniform(-68, 68), y0 + r.uniform(-68, 68); far = min(1, math.hypot(x - P["ring"][0], y - P["ring"][1]) / 40); drift = noise.noise(Vector((x * .055, y * .055, 7))) + .22 * far + .10 * noise.noise(Vector((x * .4, y * .4, 2)))
        if drift < .20 or path_at(x, y) < .8 or inside(x, y, .5) or steep(x, y) > .62 or edge("crag", x, y) < .3 or (-103 < x < -73 and 203 < y < 229): continue
        stand(HE[n % 3], (x, y, h(x, y) - .04), r.uniform(0, 6.28), r.uniform(.8, 1.6)); n += 1
    print("TURFELL homes", len(P["homes"]), "heather", n); e = lambda x, y, z: (x, y, h(x, y) + z); return {"front": (e(-119, 176, 1.7), e(-124, 215, 4), 24), "mill": (e(-108, 224, 1.7), e(mx, my, 6), 24), "above": ((-60, 140, 100), (x0, y0, 52), 30)}
