# Lanternwake - Mistwood/anikit.py
# The anime look in one place: paint, grass, trees and the Copenhagen-style houses with their rooms. The test street and
# every town are built from this, so a change here changes them all. Importing it empties the open Blender scene.
import bpy, bmesh, sys, os, math, random
import numpy as np
from mathutils import Vector, Matrix, noise
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from rooms import furnish; from furniture import awning as striped_blind; from look import *; from look import S, HERE
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
random.seed(4)

WALLS = dict(Orange="d98d52", Mustard="dfb968", Brick="b45a4a", Sky="a3bfcb", Sage="a3b799", Cream="ece0c4", Rose="d6a498")
for n, c in WALLS.items(): paint(n, "Plaster", 5, c, True)
for n, t, s, c in (("Floor", "Planks", 1.7, "ffffff"), ("Oak", "Wood", 1.2, "b98352"), ("OakLight", "Wood", 1.2, "d3a56f"), ("OakDark", "Wood", 1.2, "7d5238"), ("Linen", "Smooth", 2, "f6ecd8"), ("Hearth", "Hearth", 1.5, "ffffff"), ("HearthDark", "Hearth", 1.5, "6f625f"), ("StoneDark", "Granite", 1.6, "8a8388"), ("Ceiling", "Plaster", 3.4, "f4e9d6"), ("Birch", "Furniture", 1.4, "efd8b0"), ("Honey", "Pine", 1.4, "fbeedd"), ("Walnut", "Walnut", 1.4, "ffffff"), ("PaintWhite", "Smooth", 1.3, "fbf6ec"), ("PaintSage", "Smooth", 1.3, "adc3a6"), ("PaintBlue", "Smooth", 1.3, "a3bfd0"), ("PaintRose", "Smooth", 1.3, "e6bcb2"), ("PaintButter", "Smooth", 1.3, "f0dfac"), ("ClothCream", "Smooth", 2, "f7ecd6"), ("ClothRose", "Smooth", 2, "f0c8c2"), ("ClothSky", "Smooth", 2, "c0d9e4"), ("ClothMint", "Smooth", 2, "c8dec6"), ("ClothButter", "Smooth", 2, "f4e2ac"), ("ClothLilac", "Smooth", 2, "d6c7e2"), ("EnamelCream", "Smooth", 2, "f3e8d0"), ("EnamelGreen", "Smooth", 2, "55816c"), ("EnamelRed", "Smooth", 2, "b9503f"), ("EnamelBlue", "Smooth", 2, "4f7494"), ("IronIn", "Smooth", 2, "494f60"), ("Copper", "Smooth", 2, "d98a4e"), ("Clay", "Smooth", 2, "c9764a"), ("Leather", "Smooth", 2, "94583c"), ("Rope", "Smooth", 2, "f4ead6"), ("Fish", "Smooth", 2, "9fb6c4"), ("Crust", "Smooth", 1, "c98443"), ("Bread", "Smooth", 1, "f0c987"), ("JarA", "Smooth", 1, "7fb8a4"), ("JarB", "Smooth", 1, "e0b050"), ("JarC", "Smooth", 1, "9a86c0"), ("PicSky", "Smooth", 2, "b5dbe6"), ("PicSea", "Smooth", 2, "5b93b0"), ("ClothRed", "Smooth", 2, "cf5a50"), ("ClothBlue", "Smooth", 2, "5583b0"), ("ClothGreen", "Smooth", 2, "659a6a"), ("ClothGold", "Smooth", 2, "e6b04f"), ("ClothPink", "Smooth", 2, "e59aa0"), ("ClothTeal", "Smooth", 2, "4f9a9a"),
                   ("WpBlue", "Smooth", 4, "c4dce4"), ("WpCream", "Smooth", 4, "f7e7c6"), ("WpGreen", "Smooth", 4, "cfe0c0"), ("WpRose", "Smooth", 4, "f3d3c6"), ("WpPlum", "Smooth", 4, "c9b7cc"), ("WpOchre", "Smooth", 4, "efcf95"), ("WpClay", "Smooth", 4, "e3b795"), ("Tiles", "Tiles", 2.2, "ffffff"), ("Slate", "TilesGrey", 2.2, "7d8ca6"), ("Stone", "Footing", 2.4, "fff2e0"), ("Base", "Ashlar", 3, "ffffff"), ("Step", "Granite", 1.6, "fff0dc"), ("Timber", "Wood", 2, "6b4636"), ("White", "Smooth", 3, "fbf7ec"), ("Door", "Wood", 1.6, "3f7d62"), ("DoorB", "Wood", 1.6, "3d6a8c"), ("Shutter", "Wood", 1.6, "b8586a"), ("Brickwork", "Smooth", 2, "a85343"), ("Iron", "Smooth", 2, "3c4150"), ("Bark", "Wood", 1.4, "d6bda8"), ("AwnA", "Smooth", 3, "f7efe0"), ("AwnB", "Smooth", 3, "d9604f"), ("Pot", "Smooth", 2, "b9653f"), ("PetalA", "Smooth", 2, "f39ab0"), ("PetalB", "Smooth", 2, "fff2a8"), ("Cobble", "Cobble", 3.4, "ffffff"), ("Kerb", "Rock", 3, "fbeedb"), ("Hill", "Grass", 40, "a8d0b4")): paint(n, t, s, c)
for n, t, s, c in (("FloorB", "Parquet", 2.4, "ffffff"), ("FloorC", "FloorTile", 2.4, "ffffff"), ("Rafter", "Furniture", 1.6, "a87f60"), ("DeckWood", "Silver", 1.5, "f7f1e6"), ("PostWood", "Tarred", 1.4, "fff2e4"), ("PaleWood", "Weathered", 1.5, "f3e2c6"), ("WainA", "Panel", 1.9, "efe5cf"), ("WainB", "Panel", 1.9, "a3b79c"), ("WainC", "Panel", 1.9, "9fb5c2"), ("WainD", "Panel", 1.9, "cfa273"), ("ShutterP", "Props", 1, "b8586a"), *((q, q, 1, "ffffff") for q in ("Doors", "Books", "Rugs", "Art", "Props"))): paint(n, t, s, c)
GRAINY = ["Oak", "OakLight", "OakDark", "Rafter", "DeckWood", "PostWood", "PaleWood", "Timber", "LogWood", "RailWhite", "RailGreen", "Bench", "LogBark"]; FLOORS = dict(bakery="FloorC", dairy="FloorC", herbs="FloorC", tearoom="FloorB", captain="FloorB", music="FloorB", books="FloorB", painter="FloorB"); WAIN = ("WainA", "WainB", "WainC", "WainD"); SIGNS = dict(bakery=12, books=13, tavern=14, lantern=15); DOOR_NO = __import__("itertools").count()
w, p = new("LitP"); e_ = w.n("Emission"); w.put(e_.inputs[0], w.image("Panes_BC", w.uv(1))); e_.inputs[1].default_value = 1.5; w.put(w.out.inputs[0], e_.outputs[0])
w, p = new("LampP"); e_ = w.n("Emission"); w.put(e_.inputs[0], w.image("Shades_BC", w.uv(1))); e_.inputs[1].default_value = 1.4; w.put(w.out.inputs[0], e_.outputs[0])
w, p = new("ShadeIn"); w.finish(srgb("ffd79a"), glow=1.1)
w, p = new("GlassP"); w.finish(w.mix(.12, w.mix(w.step(w.noise(p, .55, 0), .44, .56), srgb("34566e"), srgb("5f8ba0")), w.image("Panes_BC", w.uv(1))), rough=.07, spec=.8)
for n in ("Halo", "HaloIn", "HaloWin", "Shaft", "Fire"): w, p = new(n); w.put(w.out.inputs[0], w.n("BsdfTransparent").outputs[0])      # light glows: drawn by Unity only (MistwoodGlow)
w, p = new("Glass"); w.finish(w.mix(w.step(w.noise(p, .55, 0), .44, .56), srgb("34566e"), srgb("5f8ba0")), rough=.07, spec=.8)
w, p = new("Lit"); w.finish(srgb("ffcf7d"), glow=1.7)
w, p = new("Flame"); w.finish(srgb("ff9a45"), glow=2.4)
w, p = new("Pane"); e_ = w.n("BsdfGlossy"); w.put(e_.inputs[0], srgb("c9e2ec")); e_.inputs["Roughness"].default_value = .05; fr = w.n("LayerWeight"); mx = w.n("MixShader"); w.put(mx.inputs[0], w.step(fr.outputs[1], .05, .9, .10, .7)); w.put(mx.inputs[1], w.n("BsdfTransparent").outputs[0]); w.put(mx.inputs[2], e_.outputs[0]); w.put(w.out.inputs[0], mx.outputs[0])      # ground-floor glass you can look through
ground(); blade()
leaves("Leaf", "3b7a5c", "6ea655", "bcd468"); leaves("LeafB", "9c5470", "db8a9c", "f8c6c6"); leaves("Needle", "285c50", "44805a", "84ac66"); leaves("Bush", "33694c", "56904c", "98b854")

# ---- Shapes ----
LAID = ("FieldStone", "Step", "Kerb", "Relic", "RelicDark")      # laid stone by stone: each takes its own cut of the picture, so no mark comes back on its neighbour
WORN = ("Relic", "RelicDark", "Stone", "Base", "Step", "Kerb", "Oak", "OakLight", "OakDark", "Hearth", "HearthDark", "Rafter", "DeckWood", "PostWood", "PaleWood", "RailWhite", "RailGreen", "Bench", "FieldStone")
def clip(a, b):
    """Shared area of two flat shapes (corners in order)."""
    if sum(p[0] * q[1] - p[1] * q[0] for p, q in zip(b, b[1:] + b[:1])) < 0: b = b[::-1]
    for i in range(len(b)):
        p, q = b[i], b[(i + 1) % len(b)]; ex, ey = q[0] - p[0], q[1] - p[1]; out = []; s = [ex * (v[1] - p[1]) - ey * (v[0] - p[0]) for v in a]
        for j in range(len(a)):
            u, w, su, sw = a[j], a[(j + 1) % len(a)], s[j], s[(j + 1) % len(a)]
            if su >= 0: out.append(u)
            if su * sw < 0: t = su / (su - sw); out.append((u[0] + (w[0] - u[0]) * t, u[1] + (w[1] - u[1]) * t))
        a = out
        if len(a) < 3: return 0
    return .5 * abs(sum(p[0] * q[1] - p[1] * q[0] for p, q in zip(a, a[1:] + a[:1])))
class M:
    def __init__(s): s.v, s.f, s.u, s.m, s.names, s.tip, s.puff = [], [], [], [], [], [], []; s.q, s.vary, s.n, s.hold, s.va = [], [], 0, 0, 0.0      # q = which part each face belongs to
    marks = ((0, 0, 0, 0),)
    def part(s, make, mat, *a):
        """One plank, stone or post. Every plank gets its own cut of the grain and is a touch lighter or darker than the next."""
        s.n += 1; s.hold += 1; old = s.va; s.va = s.shade_(mat, old); make(*a); s.va = old; s.hold -= 1
    def shade_(s, mat, old=0.0): return ((s.n * .41421) % 1 - .5) * (.30 if mat in GRAINY else .20) if mat in GRAINY or mat in LAID else old
    def one(s, make, mat):
        """Several faces that are one stone or board (for shapes that call face() themselves)."""
        s.n += 1; s.hold += 1; old = s.va; s.va = s.shade_(mat, old); make(); s.va = old; s.hold -= 1
    def rough(s, f0, amt, wave=2.6):
        """Pushes everything added since face f0 a little out of true. Corners that touch move together, so it stays closed."""
        for j in {j for f in s.f[f0:] for j in f}: p = Vector(s.v[j]); s.v[j] = tuple(p + noise.noise_vector(p * wave + Vector((7.3, 1.9, 4.1))) * amt)
    def box(s, c, d, mat, R=None): s.part(s._box, mat, c, d, mat, R)
    def tube(s, a, b, r0, r1, mat, k=8): s.part(s._tube, mat, a, b, r0, r1, mat, k)
    def cut(s, q, a, b, c, d, mat, o):
        """Where a corner sits in the texture. Wood grain always runs along the longest side of its plank."""
        if mat[:2] == "Wp" or mat[:4] == "Wain": return (q[a] + c[a], q[b] + (c.z if b == 2 else 0))      # one pattern right across the wall, round its windows too
        if mat not in GRAINY: return (q[a] + o, q[b] + (c.z if b == 2 else 0))
        u, v = (q[b], q[a]) if d[a] > d[b] and d[a] >= max(d) - 1e-6 else (q[a], q[b]); return (u + (s.n * .61803) % 1 * 3.1, v + (s.n * .75488) % 1 * 3.1)
    def card(s, c, right, up, w, h, mat, sheet=None, cell=0, vary=0.0, turn=False):
        """A flat picture from a sheet (a door, a book back, a rug). It faces right x up."""
        c, r, u = Vector(c), Vector(right) * w / 2, Vector(up) * h / 2; n, m = SHEETS[sheet] if sheet else (1, 1); x0, x1, y1, y0 = (cell % n + .004) / n, (cell % n + .996) / n, 1 - (cell // n + .004) / m, 1 - (cell // n + .996) / m; U = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]; old, s.va = s.va, vary; s.face([c - r - u, c + r - u, c + r + u, c - r + u], mat, U[1:] + U[:1] if turn else U); s.va = old
    def shaft(s, x, y, z, w, h):
        """Sunlight falling in through a window: thin sheets that MistwoodGlow swings along the real sun."""
        for i in range(5): q = Vector((x + (i - 2) * w / 5.2, y, z)); f = q + Vector((0, 2.2, -1.6)); a = Vector((0, 0, h / 2)); s.face([q - a, q + a, f + a, f - a], "Shaft", [(0, 1), (1, 1), (1, 0), (0, 0)], puff=(0, 1, 0))
    def apart(s, gap=.006):
        """No two surfaces may lie in the same plane, or they flicker in the game (z-fighting). Where parts overlap, the smaller
        one is moved out by 6 mm, as if it were nailed on top."""
        skip = [n in LEAF or n in ("Blade", "Halo", "HaloIn", "HaloWin", "Shaft", "Water", "Bogwater") for n in s.names]; G = {}
        for i, f in enumerate(s.f):
            if skip[s.m[i]] or len(f) > 30: continue
            P = [Vector(s.v[j]) for j in f]; n = sum((p.cross(q) for p, q in zip(P, P[1:] + P[:1])), Vector()); a = n.length / 2
            if a < 3e-4: continue
            n.normalize(); G.setdefault(tuple(round(c * 40) for c in n), []).append((i, a, n, n.dot(P[0]), P))
        level, move = {}, {}
        for L in G.values():
            if len(L) < 2: continue
            L.sort(key=lambda t: t[3]); n = L[0][2]; u = n.orthogonal().normalized(); v = n.cross(u); D = np.array([t[3] for t in L]); Q = [[(p.dot(u), p.dot(v)) for p in t[4]] for t in L]; lo, hi = np.array([np.min(q, 0) for q in Q]), np.array([np.max(q, 0) for q in Q]); end = np.searchsorted(D, D + .0045, side="right"); near = {}
            for i in range(len(L)):
                J = np.arange(i + 1, end[i]); J = J[(np.minimum(hi[i], hi[J]) - np.maximum(lo[i], lo[J])).min(1) > .003] if len(J) else J
                for j in J:
                    if s.q[L[i][0]] != s.q[L[j][0]] and clip(Q[i], Q[j]) > 2e-4: near.setdefault(i, []).append(j); near.setdefault(j, []).append(i)
            lv = {}
            for i in sorted(near, key=lambda i: (-L[i][1], L[i][0])): lv[i] = 1 + max((lv[j] for j in near[i] if j in lv), default=-1)
            for i, k in lv.items():
                if k: key = (s.q[L[i][0]], tuple(round(c * 40) for c in n), round(L[i][3] * 400)); move[key] = max(move.get(key, (0,))[0], k), L[i][2], L[i][3]
        if not move: return False
        own = {}
        for i, f in enumerate(s.f): own.setdefault(s.q[i], set()).update(f)
        for (p, _, _), (k, n, d) in move.items():
            for j in own[p]:
                if abs(n.dot(Vector(s.v[j])) - d) < .0015: s.v[j] = tuple(Vector(s.v[j]) + n * gap * k)
        return True      # moved something: look again, in case it now lies level with a third part
    def halos(s):
        """A soft glow round every lamp, flame and lit window, so light looks like it comes out of them."""
        room = getattr(s, "room", None) or [0, 0]; P = {}
        for i, f in enumerate(s.f):
            n = s.names[s.m[i]]
            if n in ("Lit", "LampP", "Flame", "LitP", "GlassP", "Rune", "GlowCap"): P.setdefault((s.q[i], n, room[0] <= i < room[1], s.vary[i]), []).extend(f)
        C = []; s.posts = []
        for (_, n, inside, v), f in P.items():
            q = np.array([s.v[j] for j in f]); a, b = q.min(0), q.max(0); c, r = (a + b) / 2, float((b - a).max()) / (4 if n == "LampP" else 2); win = n in ("LitP", "GlassP"); c = c + np.array(s.wall_of(f)) * .12 if win else c
            for o in C:
                if not win and not o[2] and np.linalg.norm(o[0] - c) < .45: o[1] = max(o[1], r + float(np.linalg.norm(o[0] - c)) * .5); break
            else: C.append([c, r, win, inside, v])
        s.posts = [[*map(float, c), max(float(r), .13)] for c, r, win, inside, _ in C if not win and not inside]; s.posts = [s.posts[round(i * (len(s.posts) - 1) / 5)] for i in range(6)] if len(s.posts) > 6 else s.posts
        for c, r, win, inside, v in C[:60]: r = r * 1.55 if win else min((.30 if inside else .62) + r * 2.6, 6.0); s.card(c, (1, 0, 0), (0, 0, 1), 2 * r, 2 * r, "HaloWin" if win else "HaloIn" if inside else "Halo", vary=v)
    def wall_of(s, f): a, b, c = (Vector(s.v[j]) for j in f[:3]); return (b - a).cross(c - b).normalized()
    def face(s, pts, mat, uv, tip=None, puff=None):
        s.n += not s.hold
        if mat in LAID: a, b, g = (s.n * .61803) % 1 * 3.1, (s.n * .75488) % 1 * 3.1, 1 if s.n % 2 else -1; uv = [(u * g + a, v + b) for u, v in uv]
        s.q.append(s.n); s.vary.append(s.va); i = len(s.v); s.v += [tuple(p) for p in pts]; s.f.append(tuple(range(i, i + len(pts)))); s.u += uv; s.tip += tip or [0] * len(pts); s.puff += [tuple(puff or UP)] * len(pts)
        if mat not in s.names: s.names.append(mat)
        s.m.append(s.names.index(mat))
    def _box(s, c, d, mat, R=None):
        x, y, z = (q / 2 for q in d); c = Vector(c); R = R or Matrix.Identity(3)
        if mat in WORN and min(d) >= .11: return s.block(c, (x, y, z), mat, R, min(.022 if mat in GRAINY else .05 if mat[:5] == "Relic" else .03, min(d) * .16))
        o = (c.x * .37 + c.z * .21) if not mat.startswith("Tile") else 0
        for n in range(3):
            for g in (1, -1):
                a, b = [(1, 2), (0, 2), (0, 1)][n]; e = (x, y, z); P = []; U = []
                for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1)): q = [0, 0, 0]; q[n] = g * e[n]; q[a] = i * e[a]; q[b] = j * e[b]; P.append(c + R @ Vector(q)); U.append(s.cut(q, a, b, c, d, mat, o))
                if (g > 0) == (n == 1): P.reverse(); U.reverse()
                s.face(P, mat, U)
    def block(s, c, e, mat, R, b):
        """A box with its edges cut back, so they catch the light like worn stone and wood."""
        o = c.x * .37 + c.z * .21; X = [[(-e[n], -1), (e[n], 1)] for n in range(3)]; P = lambda n, g, i, j: [(g * e[n] if q == n else (i * (e[q] - b) if q == A[n][0] else j * (e[q] - b))) for q in range(3)]; A = ((1, 2), (0, 2), (0, 1)); C3 = lambda q: c + R @ Vector(q)
        def add(ps, n):
            a, d = A[n]; m = sum((Vector(p) for p in ps), Vector()) / len(ps); q = (Vector(ps[1]) - Vector(ps[0])).cross(Vector(ps[2]) - Vector(ps[1])); ps = ps if q.dot(m) > 0 else ps[::-1]; s.face([C3(p) for p in ps], mat, [s.cut(p, a, d, c, [2 * v for v in e], mat, o) for p in ps])
        for n in range(3):
            for g in (1, -1): add([P(n, g, *ij) for ij in ((-1, -1), (1, -1), (1, 1), (-1, 1))], n)
        for n, m_, k_ in ((0, 1, 2), (0, 2, 1), (1, 2, 0)):      # the twelve cut edges
            for g in (1, -1):
                for h_ in (1, -1):
                    def pt(face, t): q = [0, 0, 0]; q[n] = g * (e[n] - (0 if face == n else b)); q[m_] = h_ * (e[m_] - (0 if face == m_ else b)); q[k_] = t * (e[k_] - b); return q
                    add([pt(n, -1), pt(n, 1), pt(m_, 1), pt(m_, -1)], n)
        for g in (1, -1):
            for h_ in (1, -1):
                for t in (1, -1): add([[g * (e[0] - (0 if f == 0 else b)), h_ * (e[1] - (0 if f == 1 else b)), t * (e[2] - (0 if f == 2 else b))] for f in range(3)], 0)
    def _tube(s, a, b, r0, r1, mat, k=8):
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = d.orthogonal().normalized(); v = d.cross(u); c = lambda i: u * math.cos(i * 6.2832 / k) + v * math.sin(i * 6.2832 / k); L = (b - a).length; x_, y_ = ((s.n * .61803) % 1 * 3.1, (s.n * .75488) % 1 * 3.1) if mat in GRAINY else (0, 0); w_ = max(.02, 6.2832 * max(r0, r1) / k); [s.face([a + c(i) * r0, a + c(i + 1) * r0, b + c(i + 1) * r1, b + c(i) * r1], mat, [(i * w_ + x_, y_), (i * w_ + w_ + x_, y_), (i * w_ + w_ + x_, L + y_), (i * w_ + x_, L + y_)]) for i in range(k)]; s.face([b + c(i) * r1 for i in range(k)], mat, [(math.cos(i * 6.2832 / k) * r1, math.sin(i * 6.2832 / k) * r1) for i in range(k)])
    def sawn(s, c, d, r, half=False):
        """The cut end of a log: year rings, cracks and a rim of bark. Sixteen pictures, taken in turn. half = only the lower half (a split log)."""
        c, d = Vector(c), Vector(d).normalized(); u = d.cross(UP) if abs(d.z) < .9 else Vector((1, 0, 0)); u = -u.normalized(); v = d.cross(u); j = int(s.n * 2.618) % 16; x, y = j % 4 * .25 + .125, j // 4 * .25 + .125; t = 0 if half else s.n * 1.7; n = 14; A = [math.pi * (1 + i / n) for i in range(n + 1)] if half else [i * 2 * math.pi / n for i in range(n)]
        s.face([c + (u * math.cos(a) + v * math.sin(a)) * r for a in A], "Sawn", [(x + .1185 * math.cos(a + t), y + .1185 * math.sin(a + t)) for a in A])
    def merge(s, o, R, at):
        """Take in another shape, turned and moved: how one wall design serves all four sides."""
        i = len(s.v); at = Vector(at); s.v += [tuple(R @ Vector(v) + at) for v in o.v]; s.f += [tuple(j + i for j in f) for f in o.f]; s.u += o.u; s.tip += o.tip; s.puff += [tuple(R @ Vector(v)) for v in o.puff]
        for n in o.names:
            if n not in s.names: s.names.append(n)
        s.m += [s.names.index(o.names[j]) for j in o.m]; s.q += [j + s.n + 1 for j in o.q]; s.n += o.n + 1; s.vary += o.vary
    def done(s, name, at=None):
        any(not s.apart() for _ in range(4)); s.halos(); me = bpy.data.meshes.new(name); me.from_pydata(s.v, [], s.f); me.polygons.foreach_set("material_index", s.m); me.attributes.new("Vary", 'FLOAT', 'FACE').data.foreach_set("value", np.array(s.vary, "f4")); me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(s.u, "f4").ravel()); me.attributes.new("Tip", 'FLOAT', 'POINT').data.foreach_set("value", np.array(s.tip, "f4")); me.attributes.new("Puff", 'FLOAT_VECTOR', 'POINT').data.foreach_set("vector", np.array(s.puff, "f4").ravel()); me.attributes.new("Deep", 'FLOAT', 'POINT').data.foreach_set("value", np.full(len(s.v), 20, "f4")) if {"Water", "Bogwater"} & set(s.names) else None; [me.materials.append(MATS[n]) for n in s.names]; me.update()
        if s.posts: me["posts"] = __import__("json").dumps(s.posts)      # lamps outside get a real light in the game
        if getattr(s, "room", None): me["room"] = s.room; me["lamps"] = __import__("json").dumps([[*map(float, p), float(g)] for p, g in s.lamps]); me["inner"] = [float(v) for v in s.box_]      # which part is furniture, for loading rooms only up close
        return stand(me, at) if at is not None else me
def stand(me, at, turn=0, size=1, shadow=True): o = bpy.data.objects.new(me.name, me); o.location = at; o.rotation_euler.z = turn; o.scale = (size,) * 3; S.collection.objects.link(o); o.visible_shadow = shadow; return o
def window(k, x, z, w, h, y=0.0, rows=3, lit=False, shut=False, flowers=False, surround="White", clear=False):
    """A white casement: two tall leaves of small panes, set just into the wall."""
    [k.box((x + s_ * (w / 2 + .055), y + .10, z), (.11, .38, h + .22), surround) for s_ in (1, -1)] if clear else k.box((x, y - .03, z), (w + .22, .12, h + .22), surround); [k.box((x, y + .10, z + s_ * (h / 2 + .055)), (w, .38, .11), surround) for s_ in (1, -1)] if clear else None; (k.box((x, y - .09, z), (w, .02, h), "Pane"), k.shaft(x, y + .16, z, w, h)) if clear else k.card((x, y - .110, z), (1, 0, 0), (0, 0, 1), w, h, "LitP" if lit else "GlassP", "Panes", int(k.n * 7.31) % 8, 0 if lit else .03 + (k.n * .61803) % 1 * .97); k.box((x, y - .12, z), (.10, .07, h), "White"); [k.box((x + s_ * w / 4, y - .115, z), (.04, .05, h), "White") for s_ in (1, -1)] if w > 1.3 else None; [k.box((x, y - .115, z - h / 2 + h * i / rows), (w, .05, .045 if i != rows - 1 else .09), "White") for i in range(1, rows)]; k.box((x, y - .11, z - h / 2 - .14), (w + .36, .28, .10), "White")
    if shut: [(k.box((x + s_ * (w * .5 + .32), y - .06, z), (.38, .08, h + .1), "Shutter"), k.card((x + s_ * (w * .5 + .32), y - .107, z), (1, 0, 0), (0, 0, 1), .38, h + .1, "ShutterP", "Props", 10)) for s_ in (1, -1)]
    if flowers:
        k.box((x, y - .30, z - h / 2 + .02), (w + .1, .26, .24), "Pot")
        k.box((x, y - .30, z - h / 2 + .125), (w + .04, .20, .03), "Leather"); c_ = random.choice(("PetalA", "PetalB"))
        for i in range(int(54 * w)): q = Vector((x + random.uniform(-w / 2, w / 2), y - .30 + random.uniform(-.15, .11), z - h / 2 + random.uniform(.15, .36))); leaf(k, q, Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(.1, 1))).normalized(), random.uniform(.06, .095), "Bush")
        for i in range(int(8 * w)): blossom(k, Vector((x - w / 2 + w * (i + random.uniform(.25, .75)) / int(8 * w), y - .30 + random.uniform(-.13, .08), z - h / 2 + random.uniform(.31, .44))), random.uniform(.055, .075), c_ if random.random() < .7 else "White")
def blossom(k, p, r, mat):
    """A small round flower with a yellow heart, seen the same from the street and from inside the room."""
    for g in (1, -1):
        t = random.uniform(0, 1.2); [k.face([p + Vector((math.cos(a) * d, g * o, math.sin(a) * d)) for a, d, o in ((t + i * 1.2566, 0, .004), (t + i * 1.2566 - .5 * g, r * .72, .012), (t + i * 1.2566 - .22 * g, r, .016), (t + i * 1.2566 + .22 * g, r, .016), (t + i * 1.2566 + .5 * g, r * .72, .012))][::-1], mat, [(0, 0)] * 5) for i in range(5)]; k.face([p + Vector((math.cos(i * g * -1.0472) * r * .3, g * .022, math.sin(i * g * -1.0472) * r * .3)) for i in range(6)], "ClothGold", [(0, 0)] * 6)
def leaf(k, p, n, r, mat, puff=None):
    u = n.orthogonal().normalized(); v = n.cross(u); a = random.uniform(0, 6.28); u, v = u * math.cos(a) + v * math.sin(a), v * math.cos(a) - u * math.sin(a); P = [p - u * r, p - u * r * .35 - v * r * .52, p + u * r * .45 - v * r * .46, p + u * r, p + u * r * .45 + v * r * .46, p - u * r * .35 + v * r * .52]; k.face(P, mat, [(0, 0)] * 6, puff=puff or n)
    if mat not in LEAF: k.face([q - n * .003 for q in P[::-1]], mat, [(0, 0)] * 6, puff=puff or n)      # petals are painted like walls, which only have a front: give them a back too, or they vanish from behind
def doorstep(k, x, y, top, wide, deep, low=-.38):
    """Stone steps up to a door, all in one piece with the house: a landing that starts at the wall (y) and is as high as the sill (top),
    then a step every 19 cm down to the ground. Each is one worn slab lying on rough stones, exactly in line with the door (x)."""
    n = max(1, round(top / .19)); r = random.Random(int(abs(x) * 100) + n)
    for i in range(n):
        z = top * (n - i) / n; b = 0 if i == 0 else deep + (i - 1) * .32; e = deep + i * .32; w = wide + i * .10; f0 = len(k.f)
        k.box((x, y - (b - .10 * (i > 0) + e) / 2, z - .06), (w, e - b + .10 * (i > 0), .12), "Step"); m = 3 + i % 2; c = [-w / 2 + .05 + (w - .10) * (j + (r.uniform(-.14, .14) if 0 < j < m else 0)) / m for j in range(m + 1)]
        [k.box((x + (p + q) / 2, y - (b + e) / 2 + .035, (z - .12 + low) / 2 + .005), (q - p + .006 * (1 + j % 2), e - b + .03 - .012 * (j % 2), z - .12 - low), "FieldStone") for j, (p, q) in enumerate(zip(c, c[1:]))]; k.rough(f0, .010) if i else None
def pierced(k, x0, x1, z0, z1, y, thick, holes, mat):
    """A wall with real openings, made as one sheet: neighbouring pieces share their corners exactly, so no light or dark line shows
    between them. (Planks keep being separate boards.)"""
    if mat not in GRAINY: return k.part(lambda: sheet_wall(k, x0, x1, z0, z1, y, thick, holes, mat), mat)
    xs = sorted({x0, x1, *[v for a in holes for v in a[:2]]})
    for a, b in zip(xs, xs[1:]):
        z = z0
        for h0, h1 in sorted((c, d) for p, q, c, d in holes if p < (a + b) / 2 < q) + [(z1, z1)]:
            if h0 > z + .001: k.box(((a + b) / 2, y, (z + h0) / 2), (b - a, thick, h0 - z), mat)
            z = h1
def sheet_wall(k, x0, x1, z0, z1, y, thick, holes, mat):
    X = sorted({round(v, 5) for v in (x0, x1, *[v for a in holes for v in a[:2]]) if x0 - 1e-6 <= v <= x1 + 1e-6}); Z_ = sorted({round(v, 5) for v in (z0, z1, *[v for a in holes for v in a[2:]]) if z0 - 1e-6 <= v <= z1 + 1e-6}); Y = (round(y - thick / 2, 5), round(y + thick / 2, 5)); O = Vector()
    solid = lambda i, j: 0 <= i < len(X) - 1 and 0 <= j < len(Z_) - 1 and not any(p < (X[i] + X[i + 1]) / 2 < q and c < (Z_[j] + Z_[j + 1]) / 2 < d for p, q, c, d in holes)
    def quad(P, n, a, b):
        m = (Vector(P[1]) - Vector(P[0])).cross(Vector(P[2]) - Vector(P[1])); P = P if m.dot(Vector(n)) > 0 else P[::-1]; k.face(P, mat, [k.cut(p, a, b, O, (x1 - x0, thick, z1 - z0), mat, 0) for p in P])
    for i in range(len(X) - 1):
        for j in range(len(Z_) - 1):
            if not solid(i, j): continue
            a, b, c, d = X[i], X[i + 1], Z_[j], Z_[j + 1]
            for g in (0, 1): quad([(a, Y[g], c), (b, Y[g], c), (b, Y[g], d), (a, Y[g], d)], (0, 2 * g - 1, 0), 0, 2)
            for v, n, u in ((a, -1, i - 1), (b, 1, i + 1)): quad([(v, Y[0], c), (v, Y[1], c), (v, Y[1], d), (v, Y[0], d)], (n, 0, 0), 1, 2) if not solid(u, j) else None
            for v, n, u in ((c, -1, j - 1), (d, 1, j + 1)): quad([(a, Y[0], v), (b, Y[0], v), (b, Y[1], v), (a, Y[1], v)], (0, 0, n), 0, 1) if not solid(i, u) else None
ROOMS = []; PI_ = math.pi
for n in ("WellWater", "BasinWater", "FountWater"): paint(n, "Smooth", 2, "4f8f9c")      # real water in the game (MistwoodStill): deep and dark, shallow and clear, and with rings running out from the middle
def basin(k, z0, z1, ro0, ro1, ri, bed, mat, n=16):
    """A round vessel you can look into: an outer wall (ro0 at the foot, ro1 at the top), a rim, an inner wall and a floor at height bed."""
    P = lambda r, z, i: Vector((math.cos(i * 2 * PI_ / n) * r, math.sin(i * 2 * PI_ / n) * r, z)); g = 2 * PI_ / n
    def make():
        for i in range(n):
            for (ra, za), (rb, zb) in (((ro0, z0), (ro1, z1)), ((ro1, z1), (ri, z1)), ((ri, z1), (ri, bed))): v0, v1 = (za, zb) if abs(zb - za) > .01 else (ra, rb); k.face([P(ra, za, i), P(ra, za, i + 1), P(rb, zb, i + 1), P(rb, zb, i)], mat, [(i * g * ro1, v0), (i * g * ro1 + g * ro1, v0), (i * g * ro1 + g * ro1, v1), (i * g * ro1, v1)])
        k.face([P(ri, bed, i) for i in range(n)], mat, [tuple(P(ri, bed, i)[:2]) for i in range(n)])
    k.one(make, mat)
def rimstone(k, i, n, r0, r1, z0, z1, mat):
    """One stone of a round rim, with a fine joint to the next."""
    g = 2 * PI_ / n; a, b = i * g + .004 / r1, (i + 1) * g - .004 / r1; C = [Vector((math.cos(t) * r, math.sin(t) * r, z)) for z in (z0, z1) for r, t in ((r0, a), (r1, a), (r1, b), (r0, b))]; w = g * r1
    k.one(lambda: [k.face([C[j] for j in f], mat, [(0, 0), (u, 0), (u, v), (0, v)]) for f, u, v in (((4, 5, 6, 7), r1 - r0, w), ((1, 2, 6, 5), w, z1 - z0), ((3, 0, 4, 7), w, z1 - z0), ((0, 1, 5, 4), r1 - r0, z1 - z0), ((2, 3, 7, 6), r1 - r0, z1 - z0), ((3, 2, 1, 0), w, r1 - r0))], mat)
def surface(k, r, z, mat, n=16): k.face([(math.cos(i * 2 * PI_ / n) * r, math.sin(i * 2 * PI_ / n) * r, z) for i in range(n)], mat, [(0, 0)] * n)
for n, t, s, c in (("LogTar", "LogPeel", 1.25, "a5806a"), ("LogGrey", "LogPeel", 1.35, "d2cfca"), ("LogBark", "LogBark", 1.1, "f6e8da")): paint(n, t, s, c)
GRAINY.extend(("LogTar", "LogGrey"))
# ---- Cut-outs: flat pictures with holes (timbers.py, "Cuts"). Fretwork takes the colour of its name; plants and nets keep their own ----
for n, c in (("CutWhite", "fbf6ea"), ("CutGreen", "7fa58c"), ("CutTeal", "8fb3b4"), ("CutTan", "caa27c"), ("CutOwn", "ffffff")): paint(n, "Cuts", 1, c)
for n, t, s, c in (("RailWhite", "Smooth", 1.3, "f3ecdc"), ("RailGreen", "Smooth", 1.3, "7f9f88"), ("Bench", "Varnish", 1.3, "f0dcc8"), ("TarWall", "Tarred", 1.5, "c9b3a8"), ("GreyWall", "Silver", 1.7, "cfc6ba")): paint(n, t, s, c)
VALANCE, BARGE, BALUSTER, LATTICE, BRACKET, NET, WEED, VINE, LACE, FLAGS, TUFT, FRINGE, CLIMB, FERN, WREATH, STRANDS = range(16)
def cutout(k, c, right, up, w, h, cell, mat="CutOwn"):
    """A cut-out you can see from both sides. right and up are its directions; it faces right x up."""
    r = Vector(right).normalized(); u = Vector(up).normalized(); n = r.cross(u).normalized() * .004; k.card(Vector(c) + n, r, u, w, h, mat, "Cuts", cell); k.card(Vector(c) - n, r, u, w, h, mat, "Cuts", cell); f = k.f[-1]; i = f[0]; k.v[i:i + 4] = k.v[i:i + 4][::-1]; k.u[-4:] = k.u[-4:][::-1]
def frieze(k, a, b, h, cell, mat, down=(0, 0, -1), step=None):
    """A row of the same cut-out from a to b, hanging from that line."""
    a, b, d = Vector(a), Vector(b), Vector(down).normalized(); L = (b - a).length; n = max(1, round(L / (step or h))); r = (b - a) / L; [cutout(k, a + r * L * (i + .5) / n + d * h / 2, r, -d, L / n, h, cell, mat) for i in range(n)]
def pile(k, x, y, top, bottom, water=None, r=.17, rope=False):
    """A post driven into the bed: weed where the water moves, sometimes a mooring rope, and a cap of lead."""
    k.tube((x, y, bottom), (x, y, top), r, r * .88, "PostWood", 9)
    if water is not None: k.tube((x, y, water - .30), (x, y, water + .10), r + .018, r + .012, "ShakeMoss", 9); [cutout(k, (x + math.cos(a) * (r + .021), y + math.sin(a) * (r + .021), water - .16), (-math.sin(a), math.cos(a), 0), (0, 0, 1), r * 1.15, .54, WEED) for a in (i * 1.0472 + x for i in range(6))]      # flat against the post: tilted outwards they hung in the air (Jovan, 25 Dec)
    if rope: [k.tube((x, y, top - .42 + i * .048), (x, y, top - .42 + i * .048 + .044), r + .022, r + .022, "Rope", 9) for i in range(4)]

HINGE = .47      # from the middle of the doorway to where the door turns
def the_door():
    """Eight painted doors take turns down the street, so neighbours never share one. Both sides show the picture."""
    q = M(); n = next(DOOR_NO) * 3 % 8; q.box((.47, 0, 1.03), (1.03, .08, 2.04), ("DoorB", "OakDark", "DoorB", "Shutter", "OakLight", "DoorB", "WainA", "OakDark")[n]); [q.card((.47, g * .047, 1.03), (-g, 0, 0), (0, 0, 1), 1.03, 2.04, "Doors", "Doors", n) for g in (1, -1)]
    [(q.tube((.875, g * .04, 1.02), (.875, g * .085, 1.02), .016, .016, "Copper", 8), q.tube((.875, g * .085, 1.02), (.875, g * .118, 1.02), .034, .026, "Copper", 10)) for g in (1, -1)]; return q      # it turns round its own middle, 4.5 cm in from its edge, so it clears the frame whichever way it opens (at most 88 degrees, MistwoodBuilder.AddDoor)
def house(at, turn, w, floors, wall, roof="Tiles", bays=3, d=8.5, gable=False, low=False, door="Door", timber=False, awning=False, dormers=2, shut=False, tall=3.3, theme="family", paper="WpCream", seed=1, swing=0, ends=()):
    k = M(); wain = WAIN[(seed * 3 + len(theme)) % 4]; T = Matrix.Translation(Vector(at)) @ Matrix.Rotation(turn, 4, 'Z'); base = .75; H = base + floors * tall; top = base + tall; k.box((0, d / 2, (top + H) / 2 + (0 if floors > 1 else .05)), (w, d, H - top if floors > 1 else .10), wall); k.box((0, d / 2 - .04, base / 2), (w + .06, d + .12, base), "Base"); gap = w / bays; mid = 0 if bays % 2 else -1; dx = (bays // 2 - (bays - 1) / 2) * gap if not low else -gap * (bays - 1) / 2; surround = "White"; ww = min(gap * .56, 1.25); wz = base + tall * .53; cut = [(dx - .56, dx + .56, base, base + 2.15)] + [(bx - ww / 2 - .03, bx + ww / 2 + .03, wz - .84, wz + .84) for bx in ((b - (bays - 1) / 2) * gap for b in range(bays)) if abs(bx - dx) > .1]
    pierced(k, -w / 2, w / 2, base, top, .13, .26, cut, wall); pierced(k, -w / 2 + .26, w / 2 - .26, base, top, .28, .05, cut, paper); [k.box((s_ * (w / 2 - .13), d / 2, base + tall / 2), (.26, d - .52, tall), wall) for s_ in (1, -1)]; k.box((0, d - .13, base + tall / 2), (w, .26, tall), wall)
    [k.box((s_ * (w / 2 - .28), d / 2, base + tall / 2), (.05, d - .52, tall), paper) for s_ in (1, -1)]; k.box((0, d - .28, base + tall / 2), (w - .52, .05, tall), paper); [k.box((s_ * (w / 2 - .32), d / 2, base + .42), (.04, d - .56, .84), wain) for s_ in (1, -1)]; k.box((0, d - .32, base + .42), (w - .56, .04, .84), wain); [k.box((s_ * (w / 2 - .33), d / 2, base + .86), (.07, d - .56, .06), "PaintWhite") for s_ in (1, -1)]; k.box((0, d - .33, base + .86), (w - .56, .07, .06), "PaintWhite")
    k.box((0, d / 2, base - .01), (w - .5, d - .3, .04), FLOORS.get(theme, "Floor")); k.box((0, d / 2, top - .03), (w - .5, d - .5, .06), "Ceiling"); [k.box((0, .3 + (d - .6) * (i + .5) / 5, top - .13), (w - .56, .18, .16), "Rafter") for i in range(5)]
    k.ceil = (5, .15, 0); k.wins = [(bx, -.015, 180, wz - base - .80, wz - base + .80, ww) for bx in ((b - (bays - 1) / 2) * gap for b in range(bays)) if abs(bx - dx) > .1]; k.room = [len(k.f)]; inner = furnish(k, leaf, theme, (0, .32, base + .01), w / 2 - .36, d - .68, tall - .22, dx, seed); k.room.append(len(k.f)); k.lamps = inner; k.box_ = (w, d, base, tall); ROOMS.append(dict(theme=theme, T=T, w=w, d=d, tall=tall, base=base, dx=dx, lamps=inner))
    for f in range(floors):
        z = base + f * tall + tall * .53; h = 1.62 if f == 0 else 1.80 if f < floors - 1 else 1.45
        for b in range(bays):
            bx = (b - (bays - 1) / 2) * gap
            if f == 0 and abs(bx - dx) < .1: continue
            window(k, bx, z, min(gap * .56, 1.25), h, lit=f > 0 and random.random() < .12, shut=shut, clear=f == 0, flowers=f in (0, 1) and random.random() < .4)
        if f and not timber and not low: k.box((0, -.05, base + f * tall), (w, .12, .13), "White" if f == 1 else wall)
    [k.box((dx + s_ * .62, .08, base + 1.24), (.18, .44, 2.48), "White") for s_ in (1, -1)]; k.box((dx, .08, base + 2.30), (1.06, .44, .36), "White"); k.box((dx, -.15, base + 2.30), (.86, .04, .22), "Lit"); k.box((dx, -.10, base + 2.53), (1.60, .40, .10), "White"); [k.box((dx, -.20 - i * .30, (base - .02) * (3 - i) / 6), (1.7, .32, (base - .02) * (3 - i) / 3), "Step") for i in range(3)]
    q = the_door(); stand(q.done("Door_" + theme), T @ Vector((dx - HINGE, .10, base + .035)), turn + math.radians(swing))      # its own piece, hinged on the left, so it can swing in the game
    if theme in SIGNS and not low:      # a painted sign over the street says what the shop is
        sx = dx - .95; z = base + 2.86; k.tube((sx, .02, z + .50), (sx, -1.06, z + .50), .022, .022, "Iron", 6); k.tube((sx, .0, z + .12), (sx, -.55, z + .49), .016, .016, "Iron", 5); [k.tube((sx, -.62 + g * .24, z + .34), (sx, -.62 + g * .24, z + .50), .010, .010, "Iron", 4) for g in (1, -1)]; k.box((sx, -.62, z), (.05, .70, .70), "Rafter"); [k.card((sx + g * .032, -.62, z), (0, g, 0), (0, 0, 1), .70, .70, "Props", "Props", SIGNS[theme]) for g in (1, -1)]
    if timber:      # dark frame showing through the plaster
        for f in range(1, floors + 1): k.box((0, -.03, base + f * tall), (w, .12, .22), "Timber")
        for x0, x1 in ((-w / 2, dx - .6), (dx + .6, w / 2)): k.box(((x0 + x1) / 2, -.03, base), (x1 - x0, .12, .22), "Timber")      # the lowest beam stops at the door frame: it lay across the doorway and the door swung into it
        for b in range(bays + 1): k.box(((b - bays / 2) * gap * .985, -.03, base + (H - base) / 2), (.20, .11, H - base), "Timber")
        for f in range(1, floors):
            for b in (0, bays - 1): bx = (b - (bays - 1) / 2) * gap; [k.box((bx + s_ * gap * .36, -.025, base + f * tall + .42), (.13, .09, .86), "Timber", Matrix.Rotation(s_ * .62, 3, 'Y')) for s_ in (1, -1)]
    if awning: striped_blind(k, dx + gap * .5 + .3, 3.36, -.05, base + 3.02, -1.50, base + 2.38, ("AwnB", "AwnA"))
    if gable:       # a stepped front, its ridge running back from the street
        n = 5; up = w * .62; a = math.atan2(up, w / 2)
        for i in range(n): k.box((0, .22, H + up * (i + .5) / n), (w * (1 - i / n) - .1, .46, up / n + .02), wall); k.box((0, .22, H + up * (i + 1) / n + .05), (w * (1 - i / n) + .02, .58, .13), "White")
        [k.box((s_ * w / 4, d / 2 + .3, H + up / 2 - .25), (math.hypot(up, w / 2), d - .3, .2), roof, Matrix.Rotation(s_ * a, 3, 'Y')) for s_ in (1, -1)]; window(k, 0, H + up * .26, 1.1, 1.3); window(k, 0, H + up * .66, .6, .7, rows=2); k.box((0, -.05, H), (w + .06, .22, .22), "White"); cz = H + up * .6
    else:
        up = d / 2 * (.95 if not low else .85); a = math.atan2(up, d / 2); L = math.hypot(up, d / 2) + .35; k.box((0, -.12, H), (w + .06, .42, .16), "White"); k.box((0, -.05, H - .2), (w, .24, .22), "White")
        for s_ in (1, -1): R = Matrix.Rotation(0 if s_ > 0 else math.pi, 3, 'Z') @ Matrix.Rotation(a, 3, 'X'); c = Vector((0, d / 2, H + .12)) + Matrix.Rotation(0 if s_ > 0 else math.pi, 3, 'Z') @ Vector((0, -(L / 2) * math.cos(a), up - (L / 2) * math.sin(a))); k.box(c, (w + .12, L, .22), roof, R)
        [k.face([(s_ * w / 2, 0, H), (s_ * w / 2, d, H), (s_ * w / 2, d / 2, H + up)][::s_], wall, [(0, H), (d, H), (d / 2, H + up)]) for s_ in (1, -1)]; k.tube((-w / 2 - .08, d / 2, H + up + .1), (w / 2 + .08, d / 2, H + up + .1), .17, .17, "Tiles" if roof == "Tiles" else roof, 8); cz = H + up
        for i in range(dormers):
            q = (i - (dormers - 1) / 2) * w / max(dormers, 1) * .92; zb = H + .55; y = (zb - H) / math.tan(a) - .05; k.box((q, y + 1.0, zb + .75), (1.30, 2.0, 1.5), wall); window(k, q, zb + .80, .82, 1.05, y); [k.box((q + s_ * .42, y + .95, zb + 1.72), (1.12, 2.4, .13), roof, Matrix.Rotation(s_ * .72, 3, 'Y')) for s_ in (1, -1)]; k.face([(q - .65, y - .01, zb + 1.5), (q + .65, y - .01, zb + 1.5), (q, y - .01, zb + 2.05)], "White", [(0, 0), (1, 0), (.5, .5)])
    for s_ in ((1, -1) if w > 7 else (1,)): cx = s_ * (w / 2 - .7); k.box((cx, d / 2 + .5, cz + .45), (.85, .7, 2.2), "Brickwork"); k.box((cx, d / 2 + .5, cz + 1.58), (1.05, .9, .16), "Kerb"); [k.tube((cx + t, d / 2 + .5, cz + 1.6), (cx + t, d / 2 + .5, cz + 2.0), .14, .11, "Pot", 6) for t in (-.22, .22)]
    for f in range(floors):      # the garden side has windows too, just plainer
        for b in range(bays): bx = (b - (bays - 1) / 2) * gap; z = base + f * tall + tall * .55; k.box((bx, d + .02, z), (1.02, .10, 1.42), "White"); k.card((bx, d + .085, z), (-1, 0, 0), (0, 0, 1), .84, 1.24, "GlassP", "Panes", int(k.n * 7.31) % 8, .03 + (k.n * .61803) % 1 * .97); k.box((bx, d + .08, z), (.07, .07, 1.24), "White"); k.box((bx, d + .08, z + .15), (.84, .07, .06), "White")
    for s_ in ends:      # a house on a corner has windows down its side as well
        for f in range(1, floors):
            for y in (d * .24, d * .5, d * .76): z = base + f * tall + tall * .53; k.box((s_ * w / 2, y, z), (.12, 1.16, 1.66), "White"); k.card((s_ * (w / 2 + .09), y, z), (0, s_, 0), (0, 0, 1), .96, 1.46, "GlassP", "Panes", int(k.n * 7.31) % 8, .03 + (k.n * .61803) % 1 * .97); k.box((s_ * w / 2, y, z), (.24, .08, 1.46), "White"); [k.box((s_ * w / 2, y, z + q), (.23, .96, .05), "White") for q in (-.24, .28)]; k.box((s_ * (w / 2 + .05), y, z - .86), (.26, 1.3, .10), "White")
        if not gable: k.box((s_ * w / 2, d / 2, H + up * .34), (.12, .98, 1.26), "White"); k.card((s_ * (w / 2 + .09), d / 2, H + up * .34), (0, s_, 0), (0, 0, 1), .80, 1.08, "GlassP", "Panes", int(k.n * 7.31) % 8, .03 + (k.n * .61803) % 1 * .97); k.box((s_ * w / 2, d / 2, H + up * .34), (.24, .07, 1.08), "White")
    stand(k.done("House_" + theme), T.translation, turn)

# ---- Real roofs, trunks and sawn logs (shapes, not pictures of shapes) ----
paint("ShakeWood", "Weathered", 1.2, "b39a80"); paint("ShakeOld", "Silver", 1.2, "b5a898"); paint("ShakeGreen", "Weathered", 1.2, "94906a"); paint("Sod", "Dirt", 2.6, "7a6655"); paint("Sawn", "Sawn", 1, "ffffff"); paint("BarkOld", "Bark", 2.4, "f0dccb"); paint("PetalBell", "Smooth", 1, "8f8ee6"); paint("SeedHead", "Smooth", 1, "e3c98a"); leaves("Heather", "6d4a78", "a56fa6", "dba6cc"); GRAINY.extend(("ShakeWood", "ShakeOld", "ShakeGreen"))
def shakes(k, c, R, L, W, th, down, seed, mats=("ShakeWood", "ShakeOld"), pitch=.36):
    """Split-wood shakes laid one by one on a sloping slab: L along the slope (local x, +-1 = which way is down), W along the ridge."""
    r = random.Random(seed); n = max(2, round(L / pitch)); p = L / n
    for i in range(n):
        y = -W / 2 - r.uniform(0, .15)
        while y < W / 2 - .05:
            w = r.uniform(.17, .36); a, b = max(y, -W / 2), min(y + w - .010, W / 2); y += w
            if b - a < .06: continue
            x0 = down * (L / 2 - i * p + .05 + r.uniform(-.035, .035)); x1 = max(-L / 2, min(L / 2, x0 - down * p * 1.42)); z0 = th / 2 + .058 + r.uniform(-.008, .010); z1 = th / 2 + .014; lo = th / 2 - .01
            def board(x0=x0, x1=x1, z0=z0, z1=z1, a=a, b=b, m=mats[0] if r.random() < .68 else mats[1]):
                o, q = (k.n * .618) % 1 * 2.3, (k.n * .755) % 1 * 2.3; P = lambda x, y, z: c + R @ Vector((x, y, z)); l = abs(x1 - x0)
                def side(pts, uv, out):
                    if (pts[1] - pts[0]).cross(pts[2] - pts[1]).dot(R @ Vector(out)) < 0: pts, uv = pts[::-1], uv[::-1]
                    k.face(pts, m, uv)
                side([P(x0, a, z0), P(x0, b, z0), P(x1, b, z1), P(x1, a, z1)], [(o, q), (o + b - a, q), (o + b - a, q + l), (o, q + l)], (0, 0, 1)); side([P(x0, a, lo), P(x0, b, lo), P(x0, b, z0), P(x0, a, z0)], [(o, q), (o + b - a, q), (o + b - a, q + .06), (o, q + .06)], (down, 0, 0))
                for e, g in ((a, -1), (b, 1)):      # (the outermost edges lie behind the roof trim, so they are left out)
                    if abs(e) < W / 2 - .001: side([P(x0, e, lo), P(x1, e, lo), P(x1, e, z1), P(x0, e, z0)], [(o, q), (o, q + l), (o + .05, q + l), (o + .05, q)], (0, g, 0))
            k.part(board, mats[0])
def blade(k, p, n, r, lo=.20, hi=.40):
    """One blade of grass growing out of a roof at p. n = which way it grows."""
    t = r.uniform(lo, hi); b = r.uniform(0, 6.283); e = Vector((math.cos(b), math.sin(b), 0)) * r.uniform(.020, .032); f = Vector((-e.y, e.x, 0)) * 34 * t * r.uniform(.2, .6) * .35; m = p + n * t * .55 + f * .35
    k.face([p - e, p + e, m + e * .85, m - e * .85], "Blade", [(0, 0)] * 4, [0, 0, .55, .55]); k.face([m - e * .85, m + e * .85, p + n * t + f], "Blade", [(0, 0)] * 3, [.55, .55, 1])
def daisy(k, p, r, s=.055): a0 = r.uniform(0, 6); m = r.choice(("White", "PetalA", "White")); [k.face([p + Vector((math.cos(a) * d * s, math.sin(a) * d * s, z)) for a, d, z in ((a0 + i * 1.2566, .1, 0), (a0 + i * 1.2566 - .45, .8, .01), (a0 + i * 1.2566, 1.1, .015), (a0 + i * 1.2566 + .45, .8, .01))], m, [(0, 0)] * 4) for i in range(5)]
def sod(k, c, R, L, W, th, down, seed, thick=78):
    """A living roof: earth, a thick coat of real grass that hangs over the eaves, a few flowers, and a log that holds it all up."""
    r = random.Random(seed); k.box(c, (L, W, th), "Sod", R); k.box(c + R @ UP * (th / 2 + .012), (L - .02, W - .02, .05), "TurfTop", R); fall = R @ Vector((down, 0, 0)); g = R @ UP
    for _ in range(int(L * W * thick)):
        u = r.random(); x = down * (L * (u - .5)); q = c + R @ Vector((x, r.uniform(-W / 2 + .02, W / 2 - .02), th / 2 + .02)); edge = max(0, (u - .90) * 10); blade(k, q, (g * .5 + UP * (.75 - edge * .55) + fall * (.12 + edge * .75) + Vector((r.uniform(-.3, .3), r.uniform(-.3, .3), 0))).normalized(), r, .20 + .06 * edge, .40 + .12 * edge)
    for _ in range(int(L * W * .5)): daisy(k, c + R @ Vector((r.uniform(-L / 2 + .2, L / 2 - .2), r.uniform(-W / 2 + .2, W / 2 - .2), th / 2 + r.uniform(.24, .34))), r)
    q = c + R @ Vector((down * (L / 2 + .085), 0, -th / 2 + .12)); y = R @ Vector((0, W / 2 + .12, 0)); k.tube(q - y, q + y, .10, .09, "LogGrey", 10); [k.sawn(q + g_ * y * 1.004, y * g_, .088) for g_ in (1, -1)]
def trunk(k, P, R, mat, roots=(), top=2.2, sides=16, step_=1.1, skin=None):
    """A trunk and its roots in ONE skin, so nothing looks stuck on or cut off. P, R = middle and thickness from the ground up;
    roots = (direction, how far it runs out, how wide). The bark's picture fits a whole number of times round, so it has no seam."""
    P = [Vector(p) for p in P]; Q = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]; pts = []
    for i in range(1, len(Q) - 2):
        a, b, c, d = Q[i - 1:i + 3]
        for j in range(12): t = j / 12; pts.append((.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3), R[i - 1] + (R[i] - R[i - 1]) * t))
    pts.append((P[-1], R[-1])); Zs = np.maximum.accumulate([p.z for p, _ in pts]); at = lambda z: (Vector((np.interp(z, Zs, [p.x for p, _ in pts]), np.interp(z, Zs, [p.y for p, _ in pts]), z)), float(np.interp(z, Zs, [q for _, q in pts])))
    low = [top * t for t in (0, .06, .14, .24, .36, .50, .68, .86, 1.0)] if roots else [0]; n = max(2, round((P[-1].z - low[-1]) / step_)); H_ = [P[0].z] + low + [low[-1] + (P[-1].z - low[-1]) * i / n for i in range(1, n + 1)]; size = skin or SPEC[mat]["size"]; r1 = at(P[-1].z * .15)[1]; turns = max(1, round(2 * math.pi * r1 / size)); run = [0.0] * (sides + 1); old = None; run0 = None; walk = []
    for z in H_:
        c, r0 = at(z); f = max(0, 1 - max(z, -.04) / top) ** 2.5; ring_ = []
        for i in range(sides + 1):
            a = (i % sides) * 2 * math.pi / sides; far = sum(o * f * math.exp(-(((a - q - .10 * math.sin(q * 5) * f + math.pi) % (2 * math.pi) - math.pi) / w) ** 2) for q, o, w in roots); ring_.append(c + Vector((math.cos(a), math.sin(a), 0)) * (r0 * (1 + .045 * math.sin(a * 3 + z * .7) + .03 * math.sin(a * 5 - z * .4)) + far))
        if old:
            now = [v + (p - o).length for v, p, o in zip(run, ring_, old)]
            for i in range(sides): k.face([old[i], old[i + 1], ring_[i + 1], ring_[i]], mat, [(u * turns * size / sides, v) for u, v in ((i, run[i]), (i + 1, run[i + 1]), (i + 1, now[i + 1]), (i, now[i]))])
            run = now
        old = ring_; walk.append((c, r0))
    return walk

# ---- Cottages: one storey, gable to the lane, in four local ways of building ----
paint("BoardRed", "Wood", 1.5, "c4513f"); paint("BoardDark", "Wood", 1.5, "4c7078"); paint("BoardHoney", "Wood", 1.5, "d9a05c"); paint("LogWood", "LogPeel", 1.25, "ecd3b0"); paint("LogEnd", "Smooth", 1, "dcb27c"); paint("Shake", "TilesGrey", 2.0, "93887c"); paint("ShakeMoss", "TilesGrey", 2.0, "86a066"); paint("TurfTop", "Grass", 3, "ffffff"); paint("Trim", "Smooth", 2, "fbf7ec")
paint("BoardPlum", "Wood", 1.5, "75606a"); paint("BoardUmber", "Wood", 1.5, "8a7455")
STYLE = dict(stiltB=("TarWall", "ShakeMoss", 3.6, .55), stiltC=("GreyWall", "Shake", 3.8, .55), log=("LogWood", "ShakeMoss", 3.0, .7), logT=("LogTar", "TurfTop", 2.8, .8), logS=("LogGrey", "Shake", 3.4, .7), stilt=("BoardDark", "Shake", 3.8, .55), rorbu=("BoardRed", "Slate", 2.9, .5), turf=("Stone", "TurfTop", 3.1, 1.0))
RAILS = dict(stilt="RailWhite", stiltB="PostWood", stiltC="RailGreen"); LACES = dict(stilt="CutWhite", stiltB="CutTan", stiltC="CutGreen")
def dress_stilt(k, r, style, w, d, H, up, over, a, dx, base):
    """What makes one lake house differ from the next: carved lace up the gable, roses on the wall, a net, a wreath, flags."""
    lace = LACES.get(style)
    if not lace: return
    for y in (-.79, d + .79):
        for s_ in (1, -1): foot = Vector((s_ * (w / 2 + over * math.cos(a) * .92), y, H + .02 - over * math.sin(a) * .92)); top = Vector((s_ * .10, y, H + up - .08)); frieze(k, foot, top, .46, BARGE, lace, (0, 0, -1), .62)
    side = r.choice((1, -1)); y0 = d * r.choice((.30, .72)); x = side * (w / 2 + .17); what = r.random()
    if what < .55: [cutout(k, (x + side * o, y0 + q, base + h_ / 2 + .02), (0, side, 0), (0, 0, 1), 1.5, h_, CLIMB) for o, q, h_ in ((0, -.55, 2.5), (.05, .45, 2.1))]
    elif what < .85: cutout(k, (x + side * .08, y0, base + 1.55), (0, side, 0), (side * -.05, 0, 1), 2.1, 1.35, NET); [k.tube((x - side * .2, y0 + g, base + 2.24), (x + side * .14, y0 + g, base + 2.24), .025, .025, "Iron", 6) for g in (-1, 1)]
    if r.random() < .6: px = (-1 if dx >= 0 else 1) * 1.55; [k.tube((px + g * .19, -.42, .02), (px + g * .19, -.42, .30), .13, .17, "Clay", 9) for g in (1, -1)]; [cutout(k, (px, -.42, .56), (math.cos(q), math.sin(q), 0), (0, 0, 1), .62, .56, FERN) for q in (.3, 1.35, 2.4)]      # pots beside the door, never in front of it
def open_windows(theme, w, d, base, tall, dx, bx, seed):
    """Furnishes the room once to try, and says which back and side windows are still free: nobody puts a window behind a bookcase."""
    import io, contextlib
    back = [w * .24, -w * .24]
    for _ in range(2):      # once more without the blocked ones, in case something moved into the gap
        t = M(); t.ceil = (4, .09, -.06); t.wins = ([(bx, -.015, 180, .76, 1.94, 1.02)] if dx else []) + [(x, d - .625, 0, .76, 1.94, 1.02) for x in back]
        with contextlib.redirect_stdout(io.StringIO()): furnish(t, leaf, theme, (0, .32, base + .02), w / 2 - .36, d - .68, tall - .14, dx, seed)
        gone = {x for x, y in getattr(t, "blocked", ()) if y > 1}; back = [x for x in back if x not in gone]
        if not gone: break
    v = np.array(t.v, float); sides = {-1, 1}; y0 = d * .72
    for f in t.f:
        q = v[list(f)]; a, b = q.min(0), q.max(0)
        if b[2] > base + 1.0 and a[2] < base + 1.80 and b[1] > y0 - .40 and a[1] < y0 + .40 and max(abs(a[0]), abs(b[0])) > w / 2 - .75 and b[0] - a[0] < w * .8: sides.discard(1 if a[0] + b[0] > 0 else -1)
    return back, sides
def cottage(at, turn, style, theme, paper="WpCream", seed=1, w=6.2, d=7.6, tall=3.15, swing=0, door="Door", water=None):
    """at = middle of the doorstep. water = height of the water below, for houses standing on posts."""
    r = random.Random(seed); wall, roof, up, over = STYLE[style]; k = M(); wain = WAIN[(seed * 3 + len(theme)) % 4]; T = Matrix.Translation(Vector(at)) @ Matrix.Rotation(turn, 4, 'Z'); base = .06 if water is not None else .40; H = base + tall; dx = r.choice((-.14, .14)) * w if w > 5.6 else 0; I = Matrix.Identity(3)
    def face(L, wins, dr=None):
        q = M(); holes = [(x - .55, x + .55, base + .72, base + 2.0) for x in wins] + ([(dr - .56, dr + .56, base, base + 2.15)] if dr is not None else []); pierced(q, -L / 2, L / 2, base, H, .13, .24 if not style.startswith("log") else .14, holes, wall); pierced(q, -L / 2 + .24, L / 2 - .24, base, H, .28, .05, holes, paper); cuts = sorted(holes)
        def gaps(z0, z1, grow=0):
            x = -L / 2 - grow
            for a, b, c, e in cuts:
                if z1 > c - .10 and z0 < e + .10: yield x, a - .10; x = b + .10
            yield x, L / 2 + grow
        if style.startswith("log"):
            for i in range(int(tall / .30)):
                z = base + .15 + i * .30
                for a, b in gaps(z - .1, z + .1, .32): q.tube((a, .045, z), (b, .045, z), .155, .155, wall, 10); [q.tube((e, .045, z), (e + g * .02, .045, z), .15, .14, wall, 10) or q.sawn((e + g * .026, .045, z), (g, 0, 0), .139) for e, g in ((-L / 2 - .32, -1), (L / 2 + .32, 1)) if abs(e - (a if g < 0 else b)) < .01]
        elif style != "turf":
            for i in range(int(L / .42) + 1):
                x = -L / 2 + .06 + i * (L - .12) / int(L / .42); hit = next((h_ for h_ in cuts if h_[0] - .12 < x < h_[1] + .12), None); [q.box((x, -.01, (a + b) / 2), (.07, .07, b - a), wall) for a, b in (((base, hit[2] - .12), (hit[3] + .12, H)) if hit else ((base, H),)) if b > a]
            [q.box((s_ * L / 2, 0, base + tall / 2), (.20, .14, tall), "Trim") for s_ in (1, -1)]
        for x in wins: window(q, x, base + 1.36, 1.02, 1.20, clear=True, flowers=r.random() < .55, rows=2)
        q.box((0, .10, base - .52 if water is None else base - .1), (L + .08, .32, 1.1 if water is None else .2), "Base" if water is None else "PostWood"); return q
    bx = -dx * (1.55 if dx else 1); back, sides = open_windows(theme, w, d, base, tall, dx, bx, seed); front = face(w, [bx] if dx else [], dx); [front.box((dx + s_ * .62, .08, base + 1.1), (.16, .42, 2.3), "Trim") for s_ in (1, -1)]; front.box((dx, .06, base + 2.30), (1.5, .46, .18), "Trim"); k.merge(front, I, (0, 0, 0)); k.merge(face(w, [-x for x in back]), Matrix.Rotation(PI_, 3, 'Z'), (0, d, 0)); k.merge(face(d, [-d * .22] if -1 in sides else []), Matrix.Rotation(-PI_ / 2, 3, 'Z'), (-w / 2, d / 2, 0)); k.merge(face(d, [d * .22] if 1 in sides else []), Matrix.Rotation(PI_ / 2, 3, 'Z'), (w / 2, d / 2, 0))
    k.box((0, d / 2, base - .01), (w - .3, d - .3, .05), FLOORS.get(theme, "Floor")); k.box((0, d / 2, H + .02), (w - .1, d - .1, .10), "WainD"); [k.box((0, .3 + (d - .6) * (i + .5) / 4, H - .10), (w - .5, .18, .16), "Rafter") for i in range(4)]
    [k.box((s_ * (w / 2 - .32), d / 2, base + .36), (.04, d - .56, .70), wain) for s_ in (1, -1)]; k.box((0, d - .32, base + .36), (w - .56, .04, .70), wain)
    a = math.atan2(up, w / 2); L = math.hypot(up, w / 2) + over; th = .42 if roof == "TurfTop" else .20
    for s_ in (1, -1):
        R = Matrix.Rotation(s_ * a, 3, 'Y'); c = Vector((s_ * (w / 4 + over * math.cos(a) / 2), d / 2, H + .06 + up / 2 - over * math.sin(a) / 2 + th / 2)); k.box(c, (L, d + 1.3, th), roof, R) if roof != "TurfTop" else sod(k, c, R, L, d + 1.3, th, s_, seed * 7 + s_); roof in ("Shake", "ShakeMoss") and shakes(k, c, R, L, d + 1.3, th, s_, seed * 5 + s_, ("ShakeWood", "ShakeOld") if roof == "Shake" else ("ShakeOld", "ShakeGreen")); [k.box(c + Vector((0, y, .03)), (L + .06, .14, th + .19), "Trim" if style.startswith(("rorbu", "stilt")) else "Rafter", R) for y in (-(d + 1.3) / 2 - .05, (d + 1.3) / 2 + .05)]
    k.tube((0, -.7, H + up + th * .9), (0, d + .7, H + up + th * .9), .13, .13, "Rafter" if style != "rorbu" else "Slate", 7)
    for y, g in ((0, 1), (d, -1)): k.face([(-w / 2, y, H), (w / 2, y, H), (0, y, H + up)][::g], wall, [(0, 0), (w, 0), (w / 2, up)][::g])
    window(k, 0, H + up * .36, .85, .95, rows=2, lit=r.random() < .5)
    if style.startswith(("log", "stilt")): [k.box((s_ * .34, y, H + up + th + .28), (.10, .10, 1.15), "Rafter", Matrix.Rotation(s_ * .62, 3, 'Y')) for s_ in (1, -1) for y in (-.72, d + .72)]
    cx = r.choice((1, -1)) * w * .24; k.box((cx, d * .66, H + up * .75), (.8, .8, up * 1.15), "Stone"); k.box((cx, d * .66, H + up * 1.33), (.98, .98, .14), "Kerb")
    __import__("lamps").doorlamp(k, dx + .95, 0, base + 2.02, -1)
    if water is not None:
        lo = water - at[2]; n_ = round((d + 3.4) / .42); [k.box((r.uniform(-.03, .03), d / 2 + .1 + (i + .5 - n_ / 2) * (d + 3.4) / n_, -.06), (w + 1.86, (d + 3.4) / n_ - .03, .14), "DeckWood") for i in range(n_)]; k.box((0, d / 2 + .1, -.15), (w + 1.7, d + 3.2, .05), "PostWood"); [pile(k, x, y, -.02, lo - 6.5, lo, rope=r.random() < .2) for x in (-w / 2 - .7, 0, w / 2 + .7) for y in (-1.3, d * .33, d * .72, d + 1.5)]
        for x0, y0, x1, y1 in ((-w / 2 - .88, -1.5, -w / 2 - .88, d + 1.7), (w / 2 + .88, -1.5, w / 2 + .88, d + 1.7), (-w / 2 - .88, d + 1.7, w / 2 + .88, d + 1.7)): n = max(2, int(math.hypot(x1 - x0, y1 - y0) / 1.7)); [k.box((x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n, .52), (.10, .10, 1.05), "Trim" if style == "rorbu" else RAILS[style]) for i in range(n + 1)]; [k.box(((x0 + x1) / 2, (y0 + y1) / 2, z), (abs(x1 - x0) + .08, abs(y1 - y0) + .08, .07), "Trim" if style == "rorbu" else RAILS[style]) for z in (.55, 1.04)]
        dress_stilt(k, r, style, w, d, H, up, over, a, dx, base)
    else: doorstep(k, dx, -.02, base - .02, 1.4, .60)
    q = the_door()
    if style in LACES and seed % 2: cutout(q, (.47, -.055, 1.55), (1, 0, 0), (0, 0, 1), .44, .44, WREATH)      # on the door itself, so it swings with it
    stand(q.done("Door_" + theme), T @ Vector((dx - HINGE, .10, base + .035)), turn + math.radians(swing))
    k.ceil = (4, .09, -.06); k.wins = ([(bx, -.015, 180, .76, 1.94, 1.02)] if dx else []) + [(x, d - .625, 0, .76, 1.94, 1.02) for x in back]; k.room = [len(k.f)]; inner = furnish(k, leaf, theme, (0, .32, base + .02), w / 2 - .36, d - .68, tall - .14, dx, seed); k.room.append(len(k.f)); k.lamps = inner; k.box_ = (w, d, base, tall); ROOMS.append(dict(theme=theme, T=T, w=w, d=d, tall=tall, base=base, dx=dx, lamps=inner)); return stand(k.done("Cottage_" + style), T.translation, turn)

# ---- Things that grow ----
def clump(seed, blades, reach, tall, bends=8):
    """One tuft: pointed, bent blades, wide at the root. Many of these make the field."""
    random.seed(seed); k = M()
    for _ in range(blades):
        a = random.uniform(0, 6.28); r = reach * math.sqrt(random.random()); p = Vector((math.cos(a) * r, math.sin(a) * r, -.03)); b = random.uniform(0, 6.28); s = Vector((math.cos(b), math.sin(b), 0)); l = Vector((-s.y, s.x, 0)) * random.uniform(.25, .85); t = tall * random.uniform(.6, 1.15); w = random.uniform(.021, .033); Q = [(p + UP * t * q + l * t * q * q, w * (1.25 * (1 - q) ** .6 if q > .25 else 1.0 + q * .2), q) for q in (i / bends for i in range(bends))]; e = p + UP * t * .97 + l * t
        for (c, g, q), (c2, g2, q2) in zip(Q, Q[1:]): k.face([c - s * g, c + s * g, c2 + s * g2, c2 - s * g2], "Blade", [(0, 0)] * 4, [q, q, q2, q2])
        c, g, q = Q[-1]; k.face([c - s * g, c + s * g, e], "Blade", [(0, 0)] * 3, [q, q, 1])
    return k.done("Clump%d" % seed)
def flower(mat):
    k = M(); k.tube((0, 0, 0), (.03, 0, .42), .012, .008, "Bush", 4); c = Vector((.03, 0, .43)); [k.face([c, c + Vector((math.cos(a - .5) * .06, math.sin(a - .5) * .06, .03)), c + Vector((math.cos(a) * .105, math.sin(a) * .105, .035)), c + Vector((math.cos(a + .5) * .06, math.sin(a + .5) * .06, .03))], mat, [(0, 0)] * 4) for a in (i * 1.2566 for i in range(5))]; return k.done("Flower")
def clover(seed):
    """Low three-leaved plants between the tufts, a white or pink ball here and there."""
    r = random.Random(seed); k = M()
    for i in range(13):
        a, q = r.uniform(0, 6.28), .34 * math.sqrt(r.random()); c = Vector((math.cos(a) * q, math.sin(a) * q, r.uniform(.05, .12))); g = r.uniform(.035, .055); t = r.uniform(0, 6.28)
        for j in range(3): b = t + j * 2.094; d, s = Vector((math.cos(b), math.sin(b), .12)), Vector((-math.sin(b), math.cos(b), 0)); k.face([c, c + d * g * .8 - s * g * .62, c + d * g * 1.7 - s * g * .35, c + d * g * 1.7 + s * g * .35, c + d * g * .8 + s * g * .62], "Bush", [(0, 0)] * 5)
        if i % 6 == 0: k.tube(c, c + UP * .11, .005, .004, "Bush", 4); k.tube(c + UP * .10, c + UP * .145, .026, .020, ("White", "PetalB")[seed % 2], 6)
    return k.done("FlowerClover")
def bluebell():
    """A bent stalk with bells down one side."""
    k = M(); P = [Vector((0, 0, 0)), Vector((.01, 0, .20)), Vector((.05, 0, .34)), Vector((.12, 0, .41))]; [k.tube(a, b, .008, .006, "Bush", 4) for a, b in zip(P, P[1:])]
    for t in (.28, .33, .375, .405): x = .02 + max(0, t - .28) * .75; c = Vector((x + .03, .012 * (-1) ** int(t * 100), t - .02)); k.tube(c, c - UP * .045, .010, .026, "PetalBell", 6)
    for a in (.6, 2.7, 4.6): d = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-d.y, d.x, 0)) * .012; k.face([-s, s, d * .13 + UP * .13 + s, d * .22 + UP * .11, d * .13 + UP * .13 - s], "Bush", [(0, 0)] * 5)
    return k.done("FlowerBell")
def seedheads(seed):
    """Tall grass gone to seed: thin stalks with feathery golden heads above the field."""
    r = random.Random(seed); k = M()
    for i in range(6):
        p = Vector((r.uniform(-.14, .14), r.uniform(-.14, .14), 0)); a = r.uniform(0, 6.28); d = Vector((math.cos(a), math.sin(a), 0)); h_ = r.uniform(.52, .80); m = p + UP * h_ * .7 + d * .04; e = p + UP * h_ + d * .13; k.tube(p, m, .006, .005, "SeedHead", 3); k.tube(m, e, .005, .004, "SeedHead", 3); [k.tube(m.lerp(e, t), m.lerp(e, t) + d * .025 + UP * .035, .013, .002, "SeedHead", 4) for t in (.25, .45, .65, .85, 1.0)]
    return k.done("FlowerSeed")
def puffs(k, blobs, count, size, mat):
    """Leaves laid over soft balls and lit as if they were the balls: big readable shapes, leafy edge."""
    tot = sum(r * r for _, r in blobs)
    for c, r in blobs:
        for _ in range(int(count * r * r / tot)): d = Vector((random.gauss(0, 1), random.gauss(0, 1), random.gauss(0, 1) + .15)).normalized(); q = c + Vector((d.x, d.y, d.z * .82)) * r * random.uniform(.80, 1.06); leaf(k, q, (d + Vector((random.uniform(-.6, .6), random.uniform(-.6, .6), random.uniform(-.6, .6)))).normalized(), size * random.uniform(.7, 1.25), mat, puff=d)
def tree(seed, mat, tall=7.5):
    random.seed(seed); k = M(); P = [Vector((0, 0, -.2)), Vector((.12, .05, tall * .2)), Vector((-.10, .1, tall * .38)), Vector((.1, 0, tall * .6))]; trunk(k, P, (.34, .27, .21, .12), "Bark", [(i * 1.2566 + seed, .34, .42) for i in range(5)], .75, 14, .55); B = [(Vector((0, 0, tall * .78)), tall * .24)]
    for i in range(7): a = i * .9 + random.uniform(-.2, .2); e = Vector((math.cos(a) * tall * .24, math.sin(a) * tall * .24, tall * random.uniform(.50, .74))); k.tube(P[2], e, .11, .05, "Bark", 6); B.append((e, tall * random.uniform(.145, .20)))
    puffs(k, B, 5200, .20, mat); return k.done("Tree")
def bush(seed=1):
    """A mound of leaves, not a row of balls: one crown, smaller cushions round its foot, and a skirt that goes 40 cm into the soil, so no underside
    shows on a slope. Each cushion is lit as its own ball, darker in the folds between them and at the foot; big dark leaves inside close every gap."""
    random.seed(seed * 7 + 3); k = M(); wide, tall = ((.82, .86), (.98, .68), (.70, 1.02), (.90, .80))[seed % 4]; B = [(Vector((random.uniform(-.10, .10), random.uniform(-.10, .10), tall * .42)), tall * .60)]; n = 5 + seed % 3
    for i in range(n): a = (i + random.uniform(-.22, .22)) * 6.283 / n; r = random.uniform(.32, .44); B.append((Vector((math.cos(a) * (wide - r), math.sin(a) * (wide - r), random.uniform(.10, .24) * tall / .8)), r))
    for i in range(3): a = i * 2.09 + random.uniform(-.5, .5); u = random.uniform(.08, .24); B.append((Vector((math.cos(a) * u, math.sin(a) * u, tall * random.uniform(.80, .88) - u * .75)), tall * random.uniform(.24, .31)))
    tot = sum(r * r for _, r in B); heart = Vector((0, 0, tall * .1)); L = []
    for c, r in B:
        for _ in range(int(2300 * r * r / tot)):
            d = Vector((random.gauss(0, 1), random.gauss(0, 1), random.gauss(0, 1))).normalized(); q = c + Vector((d.x, d.y, d.z * .9)) * r * random.uniform(.86, 1.06)
            if q.z < 0: q = Vector((q.x, q.y, random.uniform(-.40, .02))); q.xy = q.xy.normalized() * max(q.xy.length, wide * .72)
            near = min(((q - e).length / s for e, s in B if e is not c), default=9)
            if near < .84: continue      # hidden inside its neighbour
            dark = max(0, min(1, (1.16 - near) / .32)) * .75 + max(0, min(1, (.26 - q.z) / .5)) * .55; L.append((q, (d + Vector([random.uniform(-.55, .55) for _ in "xyz"])).normalized(), .135 * random.uniform(.7, 1.25), (d * .80 + (q - heart).normalized() * .35 + Vector([random.uniform(-.16, .16) for _ in "xyz"]) - UP * dark).normalized()))
        for i in range(15):
            d = Vector((random.gauss(0, 1), random.gauss(0, 1), random.gauss(0, 1) + .3)).normalized(); q = c + d * r * .68
            if q.z > -.30 and all((q - e).length > s * .62 for e, s in B if e is not c): leaf(k, q, d, r * .44, "Bush", puff=(d * .7 - UP * .5).normalized())
    [leaf(k, q, m, s, "Bush", puff=p) for q, m, s, p in random.sample(L, min(len(L), 1400))]
    return k.done("Bush")
def spruce(seed, tall, wide, leafs=1500):
    """A storybook spruce: skirts of soft needles, one over the next, each lit as one shape."""
    random.seed(seed); k = M(); trunk(k, ((0, 0, -.6), (0, 0, tall * .4), (0, 0, tall * .9)), (.05 + tall * .018, .05 + tall * .011, .04), "Bark", [(i * 1.5708 + seed, .05 + tall * .022, .5) for i in range(4)], .7, 10, 2.2); n = int(tall / 1.25)
    for t in range(n):
        q = t / (n - 1); r = wide * (1 - q) ** .85 + .22; top = tall * (.20 + .80 * q) + .5
        for _ in range(int(leafs * (r + .4) / (n * (wide * .55 + .6)))): a = random.uniform(0, 6.283); u = math.sqrt(random.uniform(.03, 1)); d = Vector((math.cos(a), math.sin(a), 0)); p = d * r * u + UP * (top - r * .62 * u - .28 * u * u + random.uniform(-.08, .08)); leaf(k, p, (d * .75 + UP * .8 + Vector((random.uniform(-.4, .4), random.uniform(-.4, .4), 0))).normalized(), random.uniform(.24, .40) * (.55 + tall * .035), "Needle", puff=(d * (.25 + u * .8) + UP * (.75 - u * .7)).normalized())
    return k.done("Spruce")
def street_lamp(): k = M(); k.tube((0, 0, 0), (0, 0, .5), .16, .10, "Iron"); k.tube((0, 0, .5), (0, 0, 3.3), .06, .045, "Iron"); k.box((0, 0, 3.55), (.30, .30, .46), "Lit"); [k.box((a * .16, b * .16, 3.55), (.04, .04, .5), "Iron") for a in (1, -1) for b in (1, -1)]; k.tube((0, 0, 3.8), (0, 0, 4.05), .30, .03, "Iron", 4); return k.done("StreetLamp")
# ---- Light and pictures ----
sky()
def light_rooms():
    for h_ in ROOMS:
        for p_, g_ in h_["lamps"]: q = bpy.data.lights.new("RoomLamp", 'POINT'); q.energy = 75 * g_; q.color = (1, .76, .48); q.shadow_soft_size = .14; o = bpy.data.objects.new("RoomLamp", q); o.location = h_["T"] @ Vector(p_); S.collection.objects.link(o)
        q = bpy.data.lights.new("RoomFill", 'AREA'); q.shape = 'RECTANGLE'; q.size, q.size_y = h_["w"] - 1.2, h_["d"] - 1.6; q.energy = 95; q.color = (1, .90, .78); o = bpy.data.objects.new("RoomFill", q); o.matrix_world = h_["T"] @ Matrix.Translation((0, h_["d"] / 2, h_["base"] + h_["tall"] - .25)); o.visible_camera = False; S.collection.objects.link(o)
def room_view(h_): g_ = -1 if h_["dx"] > 0 or h_["dx"] < -.9 else 1; T = h_["T"]; return tuple(T @ Vector((-g_ * (h_["w"] / 2 - .55), .62, h_["base"] + 1.75))), tuple(T @ Vector((g_ * h_["w"] * .16, h_["d"] * .62, h_["base"] + .95))), 14
cam, cd = camera(); post()

def finish(blend, folder, size, views, want=None):
    """Save the scene, then take the pictures asked for, one after another."""
    S.render.resolution_percentage = int(size * 100); os.makedirs(folder, exist_ok=True); first = views[next(iter(views))]
    def aim(v): e, l = Vector(v[0]), Vector(v[1]); cam.location = e; cam.rotation_euler = (l - e).to_track_quat('-Z', 'Y').to_euler(); cd.lens = v[2]
    S["views"] = __import__("json").dumps(views); S["spec"] = __import__("json").dumps(SPEC); S["leaf"] = __import__("json").dumps(LEAF); aim(first); bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True); print("SAVED", len(S.objects), flush=True)
    for n_ in (want if want is not None else views): aim(views[n_]); S.render.filepath = os.path.join(folder, n_ + ".jpg"); bpy.ops.render.render(write_still=True); print("SHOT", n_, flush=True)
