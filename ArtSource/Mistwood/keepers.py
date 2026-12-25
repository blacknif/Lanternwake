# Lanternwake - Mistwood/keepers.py
# Lanternfall, the headland of the old light: a real tower you can climb (door, stair, windows, gallery, great lens), the keepers'
# yard beside it, a gold tree hung with the villagers' lanterns, and on the west cliff the round stone floor where the Mossbound
# Warden will wait. The light is dark until the crew relights it. Where everything stands is planned in paths.py.
from anikit import *
from landkit import *
from lamps import *
from woodland import ring, roof
from moorland import drywall, kale
import anikit
PI = math.pi; rad = math.radians; paint("Limewash", "Smooth", 2, "f4e2c6")
N_, RI, RC, F0, DECK_, STEPS, TURN_, A0 = 24, 2.95, .80, 1.2, 21.2, 100, 8.0, -30.0      # wall pieces round, inner wall, middle column, ground floor, gallery, steps, degrees per step, where the stair starts
outer = lambda z: 4.30 - .85 * max(0, min(1, (z - F0) / (DECK_ - F0)))

def quad(k, P, mat, U, out):
    """One flat piece that faces the way 'out' points."""
    P = [Vector(p) for p in P]; k.face(P, mat, U) if (P[1] - P[0]).cross(P[2] - P[1]).dot(Vector(out)) > 0 else k.face(P[::-1], mat, U[::-1])
def wedge(k, a, b, r0, r1, z0, z1, mat, sides=True):
    """A stone cut to a ring: from angle a to b (degrees), r0 to r1 out from the middle."""
    k.one(lambda: wedge_(k, a, b, r0, r1, z0, z1, mat, sides), mat)
def wedge_(k, a, b, r0, r1, z0, z1, mat, sides):
    a, b = rad(a), rad(b); m = (a + b) / 2; p = lambda r, t, z: ring(r, t, z); U = [(r0, 0), (r1, 0), (r1, (b - a) * r1), (r0, (b - a) * r1)]
    quad(k, [p(r0, a, z1), p(r1, a, z1), p(r1, b, z1), p(r0, b, z1)], mat, U, (0, 0, 1)); quad(k, [p(r0, a, z0), p(r1, a, z0), p(r1, b, z0), p(r0, b, z0)], mat, U, (0, 0, -1)); V = [(r0, z0), (r1, z0), (r1, z1), (r0, z1)]
    quad(k, [p(r0, a, z0), p(r1, a, z0), p(r1, a, z1), p(r0, a, z1)], mat, V, (math.sin(a), -math.cos(a), 0)); quad(k, [p(r0, b, z0), p(r1, b, z0), p(r1, b, z1), p(r0, b, z1)], mat, V, (-math.sin(b), math.cos(b), 0))
    if sides:
        for r, g in ((r0, -1), (r1, 1)): w = (b - a) * r; quad(k, [p(r, a, z0), p(r, b, z0), p(r, b, z1), p(r, a, z1)], mat, [(m * r, z0), (m * r + w, z0), (m * r + w, z1), (m * r, z1)], ring(g, m))
def rail(k, a, b, r, z, n, mat="Iron", h_=.98):
    """An iron railing along a ring."""
    for i in range(n + 1): t = rad(a + (b - a) * i / n); k.tube(ring(r, t, z), ring(r, t, z + h_), .030, .030, mat, 6)
    for q in (.34, .66, 1.0):
        for i in range(n): k.tube(ring(r, rad(a + (b - a) * i / n), z + h_ * q), ring(r, rad(a + (b - a) * (i + 1) / n), z + h_ * q), .022 + .014 * (q == 1), .022 + .014 * (q == 1), mat, 6)

def tower():
    """The shell: thick walls with real openings, bands of white and red, the gallery and the lantern house on top."""
    k = M(); W = []; seg = 360 / N_
    for i in (17, 41, 64, 84): a = (A0 + TURN_ * i + 4) % 360; z = F0 + .2 * i + 1.55; W.append((int(a // seg), z - .60, z + .60))      # a window beside the stair at eye height, four times on the way up
    door = {int((270 - seg) // seg), int(270 // seg)}; Z = sorted({-.3, F0, 3.62, 7.4, 13.6, 17.6, DECK_ - .25} | {round(v, 3) for _, a, b in W for v in (a, b)})
    for z0, z1 in zip(Z, Z[1:]):
        m = (z0 + z1) / 2; skin = "Stone" if m < 3.62 else "ClothRed" if 7.4 < m < 13.6 else "White"
        for j in range(N_):
            a, b = rad(j * seg), rad((j + 1) * seg); o0, o1 = outer(z0) + (.12 if m < 3.62 else 0), outer(z1) + (.12 if m < 3.62 else 0); hole = any(j == q and u - .01 <= z0 and z1 <= v + .01 for q, u, v in W) or (j in door and F0 - .01 <= z0 and z1 <= 3.63); mid = ring(1, (a + b) / 2)
            if hole:
                for t, g, end in ((a, 1, not (j in door and j - 1 in door)), (b, -1, not (j in door and j + 1 in door))):
                    if end: quad(k, [ring(RI, t, z0), ring(o0, t, z0), ring(o1, t, z1), ring(RI, t, z1)], "White", [(0, z0), (o0 - RI, z0), (o1 - RI, z1), (0, z1)], (-math.sin(t) * g, math.cos(t) * g, 0))
                for z, o, g in ((z0, o0, 1), (z1, o1, -1)): quad(k, [ring(RI, a, z), ring(o, a, z), ring(o, b, z), ring(RI, b, z)], "Kerb", [(RI, 0), (o, 0), (o, 1), (RI, 1)], (0, 0, g))
                if j not in door:      # a small casement in the opening
                    c, r_ = ring(1, (a + b) / 2), (RI + o0) / 2 + .25; w = 2 * r_ * math.tan(rad(seg) / 2); R = Matrix.Rotation((a + b) / 2 + PI / 2, 3, 'Z'); at = c * r_ + UP * m; k.box(at, (w, .03, z1 - z0), "Pane", R); [k.box(at + R @ Vector((x, 0, z)), (d, .09, e), "RailWhite", R) for x, z, d, e in ((0, 0, .06, z1 - z0), (0, .12, w, .05), (w / 2 - .04, 0, .09, z1 - z0), (-w / 2 + .04, 0, .09, z1 - z0), (0, (z1 - z0) / 2 - .04, w, .09), (0, -(z1 - z0) / 2 + .04, w, .09))]
                continue
            quad(k, [ring(o0, a, z0), ring(o0, b, z0), ring(o1, b, z1), ring(o1, a, z1)], skin, [(a * 4, z0), (b * 4, z0), (b * 4, z1), (a * 4, z1)], mid)
            if z1 > F0 + .01: quad(k, [ring(RI, a, z0), ring(RI, b, z0), ring(RI, b, z1), ring(RI, a, z1)], "Limewash", [(a * 3, z0), (b * 3, z0), (b * 3, z1), (a * 3, z1)], -mid)
    for z, d in ((3.62, .24), (7.4, .13), (13.6, .13)): [wedge(k, j * seg, (j + 1) * seg, outer(z) - .1, outer(z) + d, z - .09, z + .09, "Kerb") for j in range(N_)]
    # the doorway: stone posts and a lintel, a lamp, steps down to the lane
    for s in (1, -1): k.box((s * .86, -3.72, F0 + 1.18), (.60, 1.62, 2.40), "Kerb")
    k.box((0, -3.76, F0 + 2.44), (2.4, 1.72, .36), "Kerb"); k.box((0, -4.66, F0 + 2.44), (.95, .08, .20), "Gold"); doorlamp(k, .96, -4.53, F0 + 2.02, -1); k.box((0, -3.75, F0 - .13), (1.7, 1.7, .26), "Kerb")
    [k.box((0, -4.75 - i * .34, (F0 - .24 * (i + 1)) / 2 - .15), (2.5, .36, F0 - .24 * (i + 1) + .3), "Kerb") for i in range(4)]
    # the gallery, on stone brackets
    for j in range(N_): wedge(k, j * seg, (j + 1) * seg, RI + .02, 4.75, DECK_ - .25, DECK_, "Kerb"); wedge(k, j * seg, (j + 1) * seg, RI + .3, 4.05, DECK_ - .62, DECK_ - .25, "White")
    for j in range(12): a = rad(j * 30 + 15); k.box(ring(4.2, a, DECK_ - .44), (.70, .22, .36), "Kerb", Matrix.Rotation(a, 3, 'Z'))
    rail(k, 0, 360, 4.58, DECK_, 24)
    # the lantern house: a low wall, tall panes, one open doorway (at 135 degrees), a copper roof
    for j in range(12):
        a, b = j * 30, j * 30 + 30; t = rad(a); k.tube(ring(2.86, t, DECK_), ring(2.86, t, DECK_ + 3.5), .065, .065, "ClothRed", 8)
        if a == 120: wedge(k, a, b, 2.74, 2.98, DECK_ + 2.45, DECK_ + 2.62, "ClothRed"); continue
        wedge(k, a, b, 2.70, 3.0, DECK_ - .02, DECK_ + .80, "ClothRed"); wedge(k, a, b, 2.66, 3.06, DECK_ + .80, DECK_ + .88, "RailWhite"); wedge(k, a, b, 2.84, 2.88, DECK_ + .88, DECK_ + 3.42, "Pane"); wedge(k, a, b, 2.80, 2.92, DECK_ + 2.10, DECK_ + 2.16, "ClothRed")
    z = DECK_ + 3.42; [wedge(k, j * 15, j * 15 + 15, 2.6, 3.35, z, z + .22, "ClothRed") for j in range(24)]; P = [(3.40, .20), (3.05, .80), (2.30, 1.50), (1.25, 2.05), (.42, 2.30)]
    for (r0, y0), (r1, y1) in zip(P, P[1:]):
        for j in range(24): a, b = rad(j * 15), rad(j * 15 + 15); quad(k, [ring(r0, a, z + y0), ring(r0, b, z + y0), ring(r1, b, z + y1), ring(r1, a, z + y1)], "Patina", [(a * 2.5, y0), (b * 2.5, y0), (b * 2.5, y1), (a * 2.5, y1)], ring(1, (a + b) / 2, .8)); quad(k, [ring(r0 - .10, a, z + y0 - .04), ring(r0 - .10, b, z + y0 - .04), ring(max(r1 - .10, .05), b, z + y1 - .06), ring(max(r1 - .10, .05), a, z + y1 - .06)], "WainD", [(a * 2.5, y0), (b * 2.5, y0), (b * 2.5, y1), (a * 2.5, y1)], ring(-1, (a + b) / 2, -.8))
    k.tube((0, 0, z + 2.26), (0, 0, z + 2.75), .44, .36, "Patina", 14); k.tube((0, 0, z + 2.75), (0, 0, z + 3.0), .40, .06, "Gold", 14); k.tube((0, 0, z + 3.0), (0, 0, z + 4.3), .035, .02, "Iron", 6); return k.done("LightTower")
def stairs():
    """Four short pieces, so the game keeps every step exact when you walk on it."""
    out = []; per = STEPS // 4
    for q in range(4):
        k = M()
        for i in range(q * per, (q + 1) * per): z = F0 + .2 * (i + 1); a = A0 + TURN_ * i; wedge(k, a, a + TURN_ + .6, RC - .05, RI + .04, z - .36, z, "Oak" if i % 2 else "OakLight", False)
        out.append(k.done("LightStair"))
    return out
def inside_parts():
    """The middle column, the floors, the great lens (dark for now) and wall lamps."""
    k = M(); n = 14
    for j in range(8): z0, z1 = F0 - .3 + j * (DECK_ - F0 + .3) / 8, F0 - .3 + (j + 1) * (DECK_ - F0 + .3) / 8; [wedge(k, i * 360 / n, (i + 1) * 360 / n, .2, RC, z0, z1, "Stone" if j < 1 else "Limewash") for i in range(n)]
    [wedge(k, i * 15, i * 15 + 15, RC - .02, RI + .05, F0 - .3, F0, "StoneDark" if i % 2 else "Kerb", False) for i in range(24)]; end = (A0 + STEPS * TURN_) % 360
    for i in range(12): wedge(k, end + i * 20, end + i * 20 + 20, RC - .05, RI + .04, DECK_ - .30, DECK_ + .012, "DeckWood")
    t = rad(end + 240); [k.tube(ring(r, t, DECK_), ring(r, t, DECK_ + .98), .03, .03, "Gold", 7) for r in (.95, 1.55, 2.15, 2.62)]; [k.tube(ring(.86, t, DECK_ + z), ring(2.68, t, DECK_ + z), .024, .024, "Gold", 7) for z in (.5, .98)]
    for i in range(9): a = rad(A0 + TURN_ * (6 + i * 10.5)); z = F0 + .2 * (6 + i * 10.5) + 1.95; c = ring(RC + .14, a, z); R = Matrix.Rotation(a, 3, 'Z'); lantern(k, c + ring(.03, a) - UP * .16, .24, .078, 4, 1.26, turn=a); k.box(c - UP * .17 - ring(.05, a), (.24, .10, .03), "Iron", R)
    H_ = [ring(RI - .09, rad(A0 + TURN_ * i), F0 + .2 * i + 1.12) for i in range(3, 92, 2)]; [k.tube(p, q, .026, .026, "Gold", 6) for p, q in zip(H_, H_[1:])]; [k.tube(p, p + ring(.11, rad(A0 + TURN_ * (3 + i * 2)), -.05), .016, .016, "Iron", 5) for i, p in enumerate(H_) if i % 4 == 0]      # a brass handrail all the way up
    # the lens: rings of cut glass round a cold lamp, in a brass cage
    k.tube((0, 0, DECK_), (0, 0, DECK_ + .62), .80, .66, "OakDark", 16); k.tube((0, 0, DECK_ + .62), (0, 0, DECK_ + .72), .82, .82, "Gold", 16); k.tube((0, 0, DECK_ + .72), (0, 0, DECK_ + 1.5), .10, .08, "Gold", 10); k.tube((0, 0, DECK_ + 1.5), (0, 0, DECK_ + 1.95), .16, .11, "Linen", 12); L = 11
    for j in range(L): u = (j + .5) / L * 2 - 1; r = .76 - .30 * abs(u) ** 2.2; z = DECK_ + .74 + j * .195; k.tube((0, 0, z), (0, 0, z + .165), r + (.05 if u < 0 else -.02), r + (-.02 if u < 0 else .05), "Pane", 18)
    for j in range(6): a = j * PI / 3 + .2; P = [ring(.80 - .30 * abs(q / 3 - 1) ** 2.2 + .05, a, DECK_ + .72 + q * .364) for q in range(7)]; [k.tube(p, q, .022, .022, "Gold", 6) for p, q in zip(P, P[1:])]
    k.tube((0, 0, DECK_ + 2.88), (0, 0, DECK_ + 3.0), .56, .40, "Gold", 16); k.tube((0, 0, DECK_ + 3.0), (0, 0, DECK_ + 4.6), .05, .05, "Iron", 8); return k.done("LightInside")
def lantern_tree():
    """People from every village hang a lantern here for someone at sea."""
    r = random.Random(12); random.seed(12); k = M(); T_ = 12.5; P = [Vector((0, 0, -.3)), Vector((.2, .1, T_ * .18)), Vector((-.2, .15, T_ * .36)), Vector((.1, 0, T_ * .60))]; trunk(k, P, (.66, .50, .38, .20), "BarkOld", [(i * 1.047, .62, .85) for i in range(6)], .75, 20, .55, 1.05); B = [(Vector((0, 0, T_ * .80)), T_ * .20)]
    for i in range(9):
        a = i * .698 + r.uniform(-.12, .12); e = ring(T_ * r.uniform(.24, .33), a, T_ * r.uniform(.50, .70)); m_ = P[2].lerp(e, .5) + UP * .35; G = limb(k, (P[2] + UP * (i % 3) * .45, m_, e), (.20, .13, .05), "BarkOld", 8, 5); q = T_ * r.uniform(.125, .165); B.append((e + UP * .3, q))
        for j, t in enumerate((.52, .74, .96)):      # three lanterns to a bough, each on a twig of its own, its rope tied round the wood
            p, br = G[int((len(G) - 1) * t)]; w = p + ring((.95, 1.15, .55)[j] * r.uniform(.85, 1.15), a + (1 if (i + j) % 2 else -1) * r.uniform(.9, 1.3)) - UP * r.uniform(.02, .18); T2 = limb(k, (p, p.lerp(w, .5) + UP * .10, w), (min(br * .7, .06), .036, .020), "BarkOld", 6, 3); b_, tr = T2[-2]; d = (T2[-1][0] - T2[-3][0]).normalized(); g = r.uniform(.9, 1.15)
            [k.tube(b_ + d * (o - .012), b_ + d * (o + .012), tr + .012, tr + .012, "Rope", 8) for o in (-.016, .016)]; k.tube(b_ - UP * (tr + .055), b_ - UP * (tr - .004), .020, .024, "Rope", 6); z = max(2.35, b_.z - r.uniform(1.1, 2.4)); hung(k, b_ - UP * (tr + .05), z, g, (i * 3 + j) % 4)
    puffs(k, B, 7000, .22, "LeafGold")
    for i in range(16): a = rad(i * 22.5); wedge(k, i * 22.5 + .6, i * 22.5 + 21.9, 2.2, 2.75, -.2, .46 + .02 * (i % 3), "FieldStone")
    for i in range(7): c = ring(2.47, i * .9 + .2, .64); lantern(k, c - UP * .19, .26, .085, 4, 1.24, "Iron", ("Iron", "Patina", "EnamelRed")[i % 3], i)
    return k.done("LanternTree")
def arena():
    """The Warden's floor: rings of old flagstones, some lost to the moss, round the stone where the first lantern stood."""
    k = M(); r = random.Random(44); [wedge(k, i * 11.25, i * 11.25 + 11.25, 0.01, 17.3, -.5, .035, "MossCap", True) for i in range(32)]; q = 3.5; j = 0
    while q < 16.6:
        d = 1.62; n = max(10, round(2 * PI * (q + d / 2) / 1.95)); s = 360 / n; g = math.degrees(.035 / q)
        for i in range(n):
            if r.random() < (.05 if q < 12 else .13): continue
            wedge(k, i * s + j * 7 + g, (i + 1) * s + j * 7 - g, q + .035, q + d - .035, -.3, .075 + r.uniform(-.022, .022), "Relic" if r.random() < .62 else "RelicDark")
        q += d; j += 1
    [wedge(k, i * 9 + .3, i * 9 + 8.7, 16.70, 17.55, -.4, .20 + r.uniform(-.03, .03), "RelicDark") for i in range(40) if not (300 < i * 9 + 4 < 334) and r.random() > .08]
    for a, b, z0, z1, m in ((0, 3.3, -.2, .24, "RelicDark"), (0, 2.5, .2, .46, "Relic"), (0, 1.0, .4, 1.25, "RelicDark")): slab(k, [(math.cos(i * PI / 8) * b, math.sin(i * PI / 8) * b) for i in range(16)], z1 - z0, m, (0, 0, z0), .97)
    for i in range(12): a = i * PI / 6; k.box(ring(1.75, a, .47), (.62, .10, .04), "Rune", Matrix.Rotation(a, 3, 'Z')); k.box(ring(2.12, a + .20, .47), (.10, .34, .04), "Rune", Matrix.Rotation(a + .5, 3, 'Z'))
    k.box((0, 0, 1.27), (.62, .62, .08), "Rune"); return k.done("Arena")
def ruin(seed, a, b, R0):
    """One stretch of the broken wall round the arena, built standing in its own place (0 = the arena's middle)."""
    k = M(); r = random.Random(seed); n = max(2, round((b - a) / 5.2)); s = (b - a) / n; H = [max(.5, 1.5 + 1.25 * math.sin(i * .9 + seed * 2.1) + r.uniform(-.4, .4)) for i in range(n + 1)]
    for c in range(6):
        z = c * .52
        for i in range(n):
            if z < (H[i] + H[i + 1]) / 2 - .1: o = .5 * (c % 2); x0, x1 = a + s * max(0, i - o), a + s * min(n, i + 1 - o + (o if i == n - 1 else 0)); wedge(k, x0 + .12, x1 - .12, R0 + r.uniform(-.04, .04), R0 + .95 + r.uniform(-.04, .04), z - (.5 if c == 0 else 0), z + .505, "Relic" if r.random() < .65 else "RelicDark")
    return k.done("RuinWall")
def bell():
    """The fog bell: rung by hand when the light can't be seen."""
    k = M(); slab(k, octo(1.7, 10), .30, "FieldStone", (0, 0, -.1), .97); [k.tube((x, y, .1), (x * .82, y * .82, 3.0), .10, .08, "PostWood", 8) for x in (-1.05, 1.05) for y in (-.8, .8)]; k.box((0, 0, 2.86), (2.3, .20, .22), "Oak"); [k.box((x * .86, 0, 2.86), (.18, 1.7, .18), "PostWood") for x in (-1.05, 1.05)]; roof(k, 2.2, 2.2, 3.0, .85, "Shake", .35)
    P = [(.62, 1.55), (.56, 1.66), (.44, 1.95), (.36, 2.30), (.30, 2.48), (.10, 2.58)]; [k.tube((0, 0, z), (0, 0, y), a, b, "Gold", 18) for (a, z), (b, y) in zip(P, P[1:])]; k.tube((0, 0, 2.55), (0, 0, 2.78), .06, .06, "Iron", 8); k.tube((0, 0, 1.45), (0, 0, 2.1), .05, .03, "Iron", 8); k.tube((0, 0, 1.36), (0, 0, 1.48), .10, .10, "Iron", 10); k.tube((0, 0, .75), (0, 0, 1.40), .014, .014, "Rope", 5); return k.done("FogBell")
def flagstaff():
    k = M(); slab(k, octo(.8), .35, "FieldStone", (0, 0, -.1), .92); k.tube((0, 0, .2), (0, 0, 9.4), .11, .05, "RailWhite", 10); k.tube((0, 0, 9.4), (0, 0, 9.56), .10, .03, "Gold", 10); k.tube((-1.9, 0, 6.6), (1.9, 0, 6.6), .05, .05, "RailWhite", 8)
    for x, g in ((-1.85, 1), (1.85, -1)):
        k.tube((x, 0, 6.6), (g * -.3, 0, .9), .010, .010, "Rope", 4)
        for i, m in enumerate(("ClothRed", "ClothCream", "ClothTeal", "ClothGold")): t = .10 + i * .17; p = Vector((x, 0, 6.55)).lerp(Vector((g * -.3, 0, .9)), t); f = [p, p + Vector((g * .62, .02, -.06)), p + Vector((g * .58, .05, -.52)), p + Vector((g * .06, 0, -.52))]; [k.face(q, m, [(0, 0), (.6, 0), (.6, .5), (0, .5)]) for q in (f, [v + Vector((0, .006 * (1 if g > 0 else -1), 0)) for v in f[::-1]])]
    [k.tube(ring(2.4, a, .0), (0, 0, 5.8), .012, .012, "Iron", 4) for a in (.6, 2.7, 4.8)]; [k.box(ring(2.4, a, .05), (.16, .16, .28), "PostWood") for a in (.6, 2.7, 4.8)]; return k.done("Flagstaff")
def store():
    """The oil store: thick stone, one iron-bound door, no windows, so nothing can catch fire."""
    k = M(); w, d, H = 3.2, 2.9, 2.2; k.box((0, d / 2, H / 2 - .1), (w, d, H + .2), "Stone"); [k.face([(-w / 2, y, H), (w / 2, y, H), (0, y, H + 1.25)][::g], "Stone", [(0, 0), (w, 0), (w / 2, 1.25)][::g]) for y, g in ((0, 1), (d, -1))]; q = M(); roof(q, w, d, H, 1.25, "Shake", .4); k.merge(q, Matrix.Identity(3), (0, d / 2, 0))
    k.box((0, -.04, 1.0), (1.32, .16, 2.1), "Kerb"); k.box((0, -.10, .98), (1.02, .10, 1.92), "ClothRed"); [k.box((0, -.17, z), (1.0, .03, .09), "Iron") for z in (.42, 1.5)]; k.tube((.34, -.16, 1.0), (.34, -.22, 1.0), .05, .05, "Iron", 8)
    for x, y, s in ((-1.15, -.45, 1), (-1.75, -.10, .9), (1.25, -.42, 1)): [k.tube((x, y, a * s), (x, y, b * s), p * s, q_ * s, "ClothTeal", 14) for a, b, p, q_ in ((0, .42, .27, .33), (.42, .84, .33, .27))]; [k.tube((x, y, z * s), (x, y, (z + .05) * s), .335 * s, .335 * s, "Iron", 14) for z in (.18, .62)]
    return k.done("OilStore")
def spyglass():
    k = M(); [k.tube(ring(.5, a, 0), (0, 0, 1.25), .035, .03, "OakDark", 7) for a in (.4, 2.5, 4.6)]; d = Vector((0, -1, .10)).normalized(); c = Vector((0, 0, 1.36)); [k.tube(c + d * a, c + d * b, r, r, m, 12) for a, b, r, m in ((-.55, -.05, .050, "Gold"), (-.05, .40, .064, "OakDark"), (.40, .75, .078, "Gold"))]; k.tube((0, 0, 1.22), (0, 0, 1.32), .05, .04, "Gold", 8); return k.done("Spyglass")
def bench(): k = M(); k.box((0, 0, .46), (2.0, .52, .11), "Honey"); [k.box((x, 0, .18), (.34, .44, .46), "FieldStone") for x in (-.7, .7)]; k.box((0, .27, .88), (2.0, .07, .34), "Honey", Matrix.Rotation(-.16, 3, 'X')); [k.box((x, .25, .70), (.09, .07, .62), "PostWood", Matrix.Rotation(-.16, 3, 'X')) for x in (-.7, .7)]; return k.done("SeaBench")

def lanternfall(PLAN, h, home, note, LP):
    P = PLAN["lanternfall"]; put = lambda me, x, y, t=0, dz=0, s=1: stand(me, (x, y, h(x, y) + dz), t, s)
    def disc(x, y, r): [note((x + math.sin(t) * r * .924, y - math.cos(t) * r * .924), t, 2 * r * .383, 2 * r * .924) for t in (i * PI / 4 for i in range(4))]
    for (x, y, z, t), style in zip(P["homes"], ("rorbu", "stiltC")): home((x, y, z - .02), t, style, 6.2, 7.6)
    lx, ly, lt = P["light"]; lz = h(lx, ly) - .02; T = Matrix.Translation((lx, ly, lz)) @ Matrix.Rotation(lt, 4, 'Z'); stand(tower(), (lx, ly, lz), lt); stand(inside_parts(), (lx, ly, lz), lt); [stand(s, (lx, ly, lz), lt) for s in stairs()]; disc(lx, ly, 5.0); note((lx + math.sin(lt) * 6.3, ly - math.cos(lt) * 6.3), lt, 2.7, 2.5)
    q = anikit.the_door(); stand(q.done("Door_light"), T @ Vector((-anikit.HINGE, -4.195, F0 + .035)), lt); [stand(heap(s, k_), T @ ring(2.25, rad(a), F0 + .01), lt + rad(a) - PI / 2, .8) for s, k_, a in ((5, ("barrel", "crate"), 150), (6, ("crate", "barrel"), 205))]
    ax, ay, ga = P["arena"]; az = h(ax, ay); stand(arena(), (ax, ay, az)); disc(ax, ay, 17.6)
    for i in range(4): a = rad(ga) + PI / 4 + i * PI / 2; stand(pillar(i), (ax + math.cos(a) * 14.1, ay + math.sin(a) * 14.1, az), a - PI / 2)
    for i, (a, b) in enumerate(((ga + 11, ga + 50), (ga + 58, ga + 96), (ga + 104, ga + 128), (ga + 160, ga + 200), (ga + 207, ga + 250), (ga + 262, ga + 300), (ga + 309, ga + 349))): stand(ruin(i, a, b, 19.6), (ax, ay, az - .05)); [note((ax + math.cos(rad(m)) * 20.1 + math.cos(rad(m)) * .7, ay + math.sin(rad(m)) * 20.1 + math.sin(rad(m)) * .7), rad(m) + PI / 2, (b - a) / 4 * .36 + .5, 1.4) for m in (a + (b - a) * (j + .5) / 4 for j in range(4))]
    for a, broken, s in ((ga, False, 3), (ga + 144, True, 8)): x, y = ax + math.cos(rad(a)) * 20.1, ay + math.sin(rad(a)) * 20.1; put(ruin_arch(s, broken), x, y, rad(a) + PI / 2); [note((x - math.sin(rad(a)) * g * 2.5 + math.cos(rad(a)) * .8, y + math.cos(rad(a)) * g * 2.5 + math.sin(rad(a)) * .8), rad(a) + PI / 2, 1.7, 1.6) for g in (1, -1)]
    tx, ty = P["tree"]; put(lantern_tree(), tx, ty); disc(tx, ty, 2.9); D = {}
    for f, n, w, d in ((store, "store", 3.4, 3.2), (bell, "bell", 2.6, 2.6), (flagstaff, "flag", 1.4, 1.4), (kale, "kale", 7.2, 6.4)): x, y, t = P[n]; put(f(), x, y, t); o = 0 if n == "store" else d / 2; note((x + math.sin(t) * o, y - math.cos(t) * o), t, w, d)
    SG, BE = spyglass(), bench(); put(SG, *P["glass"]); [(put(BE, x, y, t), note((x + math.sin(t) * .3, y - math.cos(t) * .3), t, 2.1, .7)) for x, y, t in P["benches"]]
    for i, W in enumerate(P["walls"]): drywall(W, h, note, 60 + i)
    for i, (x, y, t) in enumerate(P["gates"]): put(ruin_arch(20 + i), x, y, t); [note((x + math.cos(t) * g * 2.5 + math.sin(t) * .8, y + math.sin(t) * g * 2.5 - math.cos(t) * .8), t, 1.7, 1.6) for g in (1, -1)]
    LP = iron("Patina"); [put(LP, x, y) for x, y in P["lamps"]]; e = lambda x, y, z: (x, y, h(x, y) + z); print("LANTERNFALL homes", len(P["homes"]), "tower at", round(lz, 2), "arena at", round(az, 2))
    return {"front": (e(150, 377, 1.7), e(lx, ly, 10), 21), "arena": (e(ax + 12, ay - 11, 1.8), e(ax - 4, ay + 6, 2), 20), "above": ((205, 330, 66), (150, 392, 32), 30)}

# ---- Keeper's Ring: where the first light on the island burned ----
def first_lantern():
    """The first lantern: a stone lamp house on three steps, standing in the mirror pool. 0 = the pool's rim."""
    k = M(); slab(k, octo(2.9), .62, "RelicDark", (0, 0, -.66), .98); slab(k, octo(2.2), .26, "Relic", (0, 0, -.04), .97); slab(k, octo(1.55), .26, "RelicDark", (0, 0, .22), .97); slab(k, octo(.62), 2.5, "Relic", (0, 0, .48), .80); slab(k, octo(.74), .16, "RelicDark", (0, 0, 1.20), .98); slab(k, octo(.62), .22, "RelicDark", (0, 0, 2.98), 1.7); slab(k, octo(1.05), .16, "Relic", (0, 0, 3.20))
    for i in range(8): a = i * PI / 4 + PI / 8; k.box(ring(.80, a, 3.86), (.15, .15, 1.0), "Relic", Matrix.Rotation(a, 3, 'Z'))
    k.tube((0, 0, 3.36), (0, 0, 3.44), .40, .40, "Gold", 14); [k.tube((0, 0, a), (0, 0, b), p, q, "Lit", 14) for a, b, p, q in ((3.44, 3.62, .30, .42), (3.62, 3.95, .42, .36), (3.95, 4.18, .36, .10))]; [k.tube(ring(.46, a, 3.44), ring(.30, a + .5, 4.24), .018, .018, "Gold", 5) for a in (i * PI / 4 for i in range(8))]
    slab(k, octo(1.16), .18, "RelicDark", (0, 0, 4.34)); slab(k, octo(1.26), .92, "Relic", (0, 0, 4.52), .14); k.tube((0, 0, 5.40), (0, 0, 5.66), .10, .13, "Gold", 8); k.tube((0, 0, 5.66), (0, 0, 5.92), .13, .01, "Gold", 8)
    for i in range(4): runes(k, 0, -.635, 1.62, 3 + i, 3, Matrix.Rotation(i * PI / 2 + PI / 8, 3, 'Z'))
    puffs(k, [(ring(2.0, .7, .02), .34), (ring(1.4, 3.6, .30), .26), (Vector((.6, .5, 4.9)), .30)], 420, .08, "MossLeaf"); return lit(k.done("FirstLantern"), .55)
def rim(r1):
    """The pool's edge: two rounds of worn stone, one lower and wet, and stepping slabs across the water to the lantern (towards -x)."""
    k = M(); r = random.Random(8); n = 32; s = 360 / n
    for i in range(n): wedge(k, i * s + .35, (i + 1) * s - .35, r1 - .62, r1 + .02, -.8, -.02 + r.uniform(-.015, .015), "RelicDark"); wedge(k, i * s + s / 2 + .35, (i + 1) * s + s / 2 - .35, r1 + .05, r1 + .92, -.5, .07 + r.uniform(-.02, .02), "Relic" if r.random() < .75 else "RelicDark")
    for i in range(4): x = -(r1 - 1.25) + i * 1.02; slab(k, [(a * r.uniform(.92, 1.06), b * r.uniform(.92, 1.06)) for a, b in octo(.47, 9, i)], .72, "Relic", (x, .06 * (-1) ** i, -.70), .97)
    return k.done("MirrorRim")
def keepersring(PLAN, h, note, tree):
    """An arch on the road, the lantern in its pool, twelve old stones round it and the golden tree behind, all in one line."""
    from mire import petals; from landkit import standing
    P = PLAN["keepersring"]; (cx, cy), up, a0 = P["at"], P["up"], P["axis"]; put = lambda me, x, y, t=0, dz=0, s=1: stand(me, (x, y, h(x, y) + dz), t, s); r = random.Random(5); d = Vector((math.cos(a0), math.sin(a0), 0)); on = lambda q, g, side=0.0: (cx + math.cos(q) * g - math.sin(q) * side, cy + math.sin(q) * g + math.cos(q) * side)
    def disc(x, y, g): [note((x + math.sin(t) * g * .924, y - math.cos(t) * g * .924), t, 2 * g * .383, 2 * g * .924) for t in (i * PI / 4 for i in range(4))]
    stand(first_lantern(), (cx, cy, up), a0); stand(rim(P["pool"]), (cx, cy, up), a0); disc(cx, cy, P["pool"] + .95)
    ST_ = [standing(20 + i) for i in range(6)]; n = 0
    for i in range(14):      # tallest at the two ends of the line, as the old builders did; gaps for the road and the view of the tree
        q = a0 + PI + (i + .5) * PI / 7; off = abs((q - a0 + PI) % (2 * PI) - PI)
        if off < .30: continue
        x, y = on(q, 15.4); s = .74 + .34 * abs(math.cos(q - a0)) ** 2 + r.uniform(-.05, .05); lies = i in (4, 10); k = ST_[n % 6]; n += 1
        if lies: o = put(k, x, y, q + 1.0, .42, s * .9); o.rotation_euler = (PI / 2 - .05, 0, q + 1.0); note((x + math.sin(q + 1.0) * -.6, y + math.cos(q + 1.0) * .6), q + 1.0, 2.3, 4.6)
        else: put(k, x, y, q - PI / 2, 0, s); note((x + math.cos(q) * -.6, y + math.sin(q) * -.6), q + PI / 2, 2.2, 1.3)
    x, y, t = P["arch"]; put(ruin_arch(4), x, y, t); [note((x + math.cos(t) * g * 2.5 + math.sin(t) * .8, y + math.sin(t) * g * 2.5 - math.cos(t) * .8), t, 1.7, 1.6) for g in (1, -1)]
    for q, g, seed in ((a0 + 1.05, 19.6, 12), (a0 - 1.15, 19.8, 13)): x, y = on(q, g); put(ruin_arch(seed, True), x, y, q - PI / 2); note((x + math.cos(q) * -2.4, y + math.sin(q) * -2.4), q + PI / 2, 7.6, 3.6)
    random.seed(9); tx, ty = P["tree"]; put(tree(9, "LeafGold", 13), tx, ty, 1, -.2, 1.12); PT = [petals(i) for i in range(3)]; done = 0
    for _ in range(400):
        q, g = r.uniform(0, 6.283), 8.5 * math.sqrt(r.random()); x, y = tx + math.cos(q) * g, ty + math.sin(q) * g
        if done < 46 and math.hypot(x - cx, y - cy) > 9.5: put(PT[done % 3], x, y, q, .015, r.uniform(.8, 1.3)); done += 1
    for i in range(11): q = a0 + r.uniform(-1.7, 1.7); g = r.uniform(4.2, 6.2); x, y = on(q, g); stand(PT[i % 3], (x, y, up - .145), q, r.uniform(.5, .8))      # and some drifted onto the water
    BE = bench(); x, y, t = P["view"]; put(BE, x, y, t); note((x + math.sin(t) * .3, y - math.cos(t) * .3), t, 2.1, .7); CA = iron("Patina"); [put(CA, x, y) for x, y in P["lamps"]]
    pool("Bog", "Bogwater", (cx - 8, cx + 8, cy - 8, cy + 8), up - .14, h, .5, lambda x, y: math.hypot(x - cx, y - cy) > P["pool"]); e = lambda q, side, z: (cx + d.x * q - d.y * side, cy + d.y * q + d.x * side, up + z); print("RING stones", n, "petal patches", done)
    return {"front": (e(-25.5, .4, 1.7), e(6, 0, 3.4), 20), "ring": (e(-9.4, 5.2, 1.7), e(8, -2, 2.6), 20), "above": (e(-40, 30, 34), e(2, 0, 0), 30)}
