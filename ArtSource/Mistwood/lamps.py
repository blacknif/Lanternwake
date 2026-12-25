# Lanternwake - Mistwood/lamps.py
# Every lamp in Mistwood. They were plain yellow boxes on sticks until Jovan asked for real ones (24 Dec). Our own designs, built the way
# old gas lamps were: a stone foot, a cast base, a fluted shaft with a bar for the lamplighter's ladder, a cradle, and a glazed
# lantern that is wider at the top, with a vented roof and a real flame in clear glass.
#   iron()   the towns' lamp          twin()     the same with two arms, for squares
#   crook()  harbours and jetties     doorlamp() hangs from a scrolled bracket beside a front door
from anikit import *
import json, math
from mathutils import Vector
TAU = 2 * math.pi; paint("LampPost", "Posts", 1, "ffffff")
def wrap(k, f0, cell, z0, z1, y=(0, 1), at=lambda z: (0, 0)):
    """Wraps one picture of the Posts sheet once round everything added since face f0. at = where the post's middle is at a height."""
    o = sum(len(f) for f in k.f[:f0]); turn = lambda p: (lambda c: math.atan2(p.y - c[1], p.x - c[0]) / TAU)(at(p.z)); seam = turn(Vector(k.v[k.f[f0][0]]))
    for f in k.f[f0:]:
        A = [turn(Vector(k.v[j])) for j in f]; A = [A[0] + (a - A[0] + .5) % 1 - .5 for a in A]; m = sum(A) / len(A); d = (m - seam) % 1 - m
        for j, a in zip(f, A): t = min(max((z1 - k.v[j][2]) / (z1 - z0), 0), 1); k.u[o] = ((cell + min(max(a + d, .003), .997)) / 4, 1 - (y[0] + (y[1] - y[0]) * min(max(t, .002), .998))); o += 1
def lit(me, power):
    """How strong the real light at this lamp is in the game (halos() would guess it from the small flame)."""
    me["posts"] = json.dumps([[*p[:3], power] for p in json.loads(me["posts"])]); return me
def turned(k, c, prof, mat, n=8, turn=0.0):
    """A cast part: rings of (radius, height) joined up, closed at both ends."""
    c = Vector(c); P = lambda r, z, i: c + Vector((math.cos(turn + (i + .5) * TAU / n) * r, math.sin(turn + (i + .5) * TAU / n) * r, z))
    def make():
        for (r0, z0), (r1, z1) in zip(prof, prof[1:]): w = TAU * max(r0, r1) / n; [k.face([P(r0, z0, i), P(r0, z0, i + 1), P(r1, z1, i + 1), P(r1, z1, i)], mat, [(i * w, z0), (i * w + w, z0), (i * w + w, z1 + abs(r1 - r0)), (i * w, z1 + abs(r1 - r0))]) for i in range(n)]
        for (r, z), q in ((prof[0], range(n - 1, -1, -1)), (prof[-1], range(n))):
            if r > .004: k.face([P(r, z, i) for i in q], mat, [(math.cos(i * TAU / n) * r, math.sin(i * TAU / n) * r) for i in q])
    k.part(make, mat)
def wire(k, pts, r, mat="Iron", n=5): [k.tube(a, b, r, r, mat, n) for a, b in zip(pts, pts[1:])]
def bent(P, n=3):
    """The same bend with more points in it, so a bar of iron curves instead of kinking."""
    Q = [P[0]] + list(P) + [P[-1]]; return [((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) * .5 for a, b, c, d in zip(Q, Q[1:], Q[2:], Q[3:]) for t in [i / n for i in range(n)]] + [P[-1]]
def scroll(k, c, out, r, w=.011, mat="Iron", turns=1.35, flip=1):
    """A curl of wrought iron, in the plane of out and up."""
    c, o = Vector(c), Vector(out).normalized(); wire(k, [c + (o * math.cos(t) + UP * math.sin(t) * flip) * r * (1 - .72 * i / 11) for i in range(12) for t in (i / 11 * turns * TAU,)], w, mat)
def lantern(k, c, h=.46, r=.15, n=4, flare=1.32, metal="Iron", roof=None, turn=0.0):
    """Stands on c. r = across the foot (centre to corner), flare = how much wider the top is."""
    c = Vector(c); roof = roof or metal; R = r * flare; P = lambda q, z, i: c + Vector((math.cos(turn + (i + .5) * TAU / n) * q, math.sin(turn + (i + .5) * TAU / n) * q, z)); b = r * .085
    turned(k, c, [(r * .70, -.005), (r * 1.12, .015), (r * 1.12, .045), (r * .95, .055)], metal, n, turn); z0, z1 = .05, h
    for i in range(n):
        k.tube(P(r, z0, i), P(R, z1, i), b, b, metal, 4); k.face([P(r * .97, z0, i), P(r * .97, z0, i + 1), P(R * .97, z1, i + 1), P(R * .97, z1, i)], "Pane", [(0, 0), (.3, 0), (.3, .4), (0, .4)])
        t = .70; q = r + (R - r) * t; k.tube(P(q, z0 + (z1 - z0) * t, i), P(q, z0 + (z1 - z0) * t, i + 1), b * .6, b * .6, metal, 4)
    turned(k, c, [(R * 1.02, h - .012), (R * 1.20, h + .006), (R * 1.20, h + .030), (R * .66, h + R * .62), (R * .50, h + R * .70)], roof, n, turn); y = h + R * .70
    turned(k, c, [(R * .36, y - .01), (R * .36, y + R * .24)], metal, 8); turned(k, c, [(R * .56, y + R * .22), (R * .50, y + R * .30), (R * .16, y + R * .50), (R * .07, y + R * .56)], roof, 8); turned(k, c, [(R * .05, y + R * .54), (R * .14, y + R * .66), (R * .13, y + R * .76), (R * .02, y + R * .92)], "Gold", 6)
    s = h / .46; turned(k, c, [(.060 * s, .05), (.060 * s, .085 * s), (.026 * s, .105 * s)], "Gold", 8); turned(k, c, [(.014 * s, .10 * s), (.046 * s, .175 * s), (.040 * s, .225 * s), (.018 * s, .30 * s), (.002, .37 * s)], "Lit", 8); return c + UP * (y + R * .92)
def paper(k, c, h, r, cell=0):
    """A round paper lantern, bottom at c: the Shades sheet wrapped twice round it, wooden rings at both ends."""
    c = Vector(c); n = 12; Z = [(.42, 0), (.80, .14), (.98, .36), (1.0, .55), (.86, .80), (.42, 1.0)]; x = cell * .5
    def make():
        for (a, z0), (b, z1) in zip(Z, Z[1:]):
            for i in range(n): p = lambda q, z, j: c + Vector((math.cos(j * TAU / n) * q * r, math.sin(j * TAU / n) * q * r, z * h)); u = (i % 6) / 6; k.face([p(a, z0, i), p(a, z0, i + 1), p(b, z1, i + 1), p(b, z1, i)], "LampP", [(x + .004 + (u + g) * .492, .504 + z * .492) for g, z in ((0, z0), (1 / 6, z0), (1 / 6, z1), (0, z1))])
    k.part(make, "LampP"); [turned(k, c, [(r * .46, z - .012), (r * .46, z + .012)], "OakDark", 10) for z in (0, h)]; return c + UP * (h + .012)
def hung(k, top, z, g=1.0, style=0):
    """A lantern on a rope: top = where the rope is tied on, z = height of the lantern's foot, g = how big, style = which of the four."""
    c = Vector((top[0], top[1], z)); e = paper(k, c, .34 * g, .17 * g, style // 2) if style in (1, 3) else lantern(k, c, .30 * g, .098 * g, 4 if style else 6, 1.28, "Iron", "EnamelRed" if style else "Patina")
    k.tube(e - UP * .012, e + UP * .035, .013, .013, "Iron", 5); k.tube(e + UP * .02, top, .011, .011, "Rope", 5); k.tube(e + UP * .05, e + UP * .09, .019, .015, "Rope", 6)
def shaft_(k, foot="Kerb"):
    turned(k, (0, 0, 0), [(.33, -.30), (.33, .09), (.29, .13)], foot, 8); f = len(k.f); turned(k, (0, 0, 0), [(.245, .12), (.245, .19), (.205, .23), (.185, .60), (.215, .64), (.215, .70), (.15, .75), (.115, .84)], "LampPost", 8); wrap(k, f, 1, .12, .84, (0, .5))
    for i in range(8):      # a collar of leaves
        a = i * TAU / 8; d = Vector((math.cos(a), math.sin(a), 0)); u = Vector((-d.y, d.x, 0)); A = d * .108 + UP * .82; B = d * .128 + UP * .96; T = d * .165 + UP * 1.08; k.face([A - u * .030, A + u * .030, B + u * .040, T, B - u * .040], "Iron", [(0, 0), (.06, 0), (.07, .1), (.03, .2), (0, .1)])
    f = len(k.f); turned(k, (0, 0, 0), [(.092, .82), (.078, 1.6), (.060, 2.92)], "LampPost", 16); wrap(k, f, 0, .82, 2.92)
    for z, r in ((.875, .125), (2.90, .088)): turned(k, (0, 0, z), [(r * .72, -.035), (r, -.012), (r, .012), (r * .72, .035)], "Iron", 10)
def iron(roof=None):
    """The towns' street lamp, 4 m."""
    k = M(); shaft_(k); wire(k, [(-.34, 0, 2.74), (.34, 0, 2.74)], .016); [turned(k, (s * .355, 0, 2.74), [(.004, -.034), (.030, -.012), (.030, .012), (.004, .034)], "Gold", 6) for s in (1, -1)]; [scroll(k, (s * .12, 0, 2.665), (s, 0, 0), .058, .008, flip=-1) for s in (1, -1)]
    turned(k, (0, 0, 0), [(.056, 2.90), (.105, 3.00), (.105, 3.03), (.045, 3.07), (.045, 3.12)], "Iron", 10); z = 3.30
    for i in range(4): a = (i + .5) * TAU / 4; d = Vector((math.cos(a), math.sin(a), 0)); wire(k, [d * .04 + UP * 3.09, d * .115 + UP * 3.12, d * .165 + UP * 3.19, d * .150 + UP * (z + .01)], .013)      # the cradle
    wire(k, [(0, 0, 3.10), (0, 0, z)], .020); lantern(k, (0, 0, z), .50, .155, 4, 1.36, "Iron", roof); return lit(k.done("StreetLamp"), .24)
def twin():
    """For the square: two lanterns hanging from scrolled arms, a gold ball on top."""
    k = M(); shaft_(k); turned(k, (0, 0, 0), [(.056, 2.90), (.085, 3.0), (.060, 3.06), (.048, 3.62), (.085, 3.68), (.05, 3.74)], "Iron", 10); turned(k, (0, 0, 3.72), [(.02, 0), (.075, .05), (.085, .10), (.06, .16), (.012, .20), (.004, .34)], "Gold", 8)
    for s in (1, -1):
        o = Vector((s, 0, 0)); wire(k, [o * .04 + UP * 3.10, o * .20 + UP * 3.24, o * .36 + UP * 3.44, o * .54 + UP * 3.56, o * .72 + UP * 3.55, o * .80 + UP * 3.46], .018, n=6); wire(k, [o * .04 + UP * 3.50, o * .40 + UP * 3.53, o * .62 + UP * 3.57], .012); scroll(k, o * .23 + UP * 3.40, o, .085, .011); scroll(k, o * .86 + UP * 3.46, -o, .06, .012, flip=-1); wire(k, [o * .72 + UP * 3.55, o * .72 + UP * 3.36], .010); lantern(k, o * .72 + UP * 2.70, .40, .125, 6, 1.30)
    return lit(k.done("StreetLampTwin"), .22)
def crook():
    """Harbour and jetty lamp: a tarred post with an iron crook, a round ship's lantern, a coil of rope on its peg."""
    k = M(); turned(k, (0, 0, 0), [(.128, -.30), (.128, .30), (.116, 2.94)], "LampPost", 4); wrap(k, 0, 2, -.05, 2.94); turned(k, (0, 0, 2.94), [(.155, -.02), (.155, .03), (.02, .15)], "Iron", 4); [turned(k, (0, 0, z), [(.135, -.045), (.135, .045)], "Iron", 4) for z in (.16, 2.30, 2.76)]; [k.box((s * .10, 0, .30), (.07, .15, .62), "LogTar", Matrix.Rotation(-s * .16, 3, 'Y')) for s in (1, -1)]
    A = [Vector((.09, 0, 2.30)), Vector((.17, 0, 2.62)), Vector((.26, 0, 2.90)), Vector((.40, 0, 3.08)), Vector((.56, 0, 3.10)), Vector((.66, 0, 2.99)), Vector((.62, 0, 2.88))]; wire(k, bent(A), .020, n=6); wire(k, [(.09, 0, 2.76), (.30, 0, 2.95)], .013); scroll(k, (.22, 0, 2.55), (1, 0, 0), .075, .010); wire(k, [(.62, 0, 2.89), (.62, 0, 2.80)], .010)
    lantern(k, (.62, 0, 2.16), .40, .145, 8, 1.06); [turned(k, (.62, 0, 2.16 + z), [(.150 + .012 * (z > .2), -.012), (.168, 0), (.150, .012)], "Iron", 8) for z in (.16, .30)]
    k.tube((-.08, 0, 1.52), (-.20, 0, 1.55), .016, .016, "PaleWood", 6); [wire(k, [Vector((-.115 - .022 * j, math.sin(t) * (.10 + .012 * j), 1.36 - math.cos(t) * -(.17 + .015 * j))) for t in [i * TAU / 12 for i in range(13)]], .012, "Rope", 5) for j in range(3)]; return lit(k.done("StreetLampCrook"), .22)
def doorlamp(k, x, y, z, out=-1):
    """Beside a front door: y = the wall, out = which way is outside, z = top of the bracket."""
    o = Vector((0, out, 0)); c = Vector((x, y, z)); k.box(c + o * .012 - UP * .10, (.085, .030, .30), "Iron"); wire(k, [c + o * .02, c + o * .24, c + o * .30 - UP * .03], .011); wire(k, [c + o * .02 - UP * .20, c + o * .10 - UP * .15, c + o * .19 - UP * .012], .009); scroll(k, c + o * .095 - UP * .062, o, .040, .007); wire(k, [c + o * .23, c + o * .23 - UP * .05], .006); lantern(k, c + o * .23 - UP * .395, .24, .078, 4, 1.26)
