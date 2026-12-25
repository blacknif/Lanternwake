# Lanternwake - Mistwood/furniture.py
# The furniture of Mistwood, our own designs. Sizes come from real furniture (seats at 45 cm, tables at 74 to 78 cm, beds
# 200 cm long). The look is Scandinavian flat-pack (Jovan, 25 Dec: "make it all like IKEA"): flat boards, birch, pine and white paint,
# bent plywood, cube shelves, fronts without mouldings, slim legs. No turned legs, no crown mouldings. Shapes are ours, not copies.
# Everything is built from five shapes: slab (a board with rounded corners), pad (a cushion), bent (a curved rail), bow (bent
# plywood) and lathe (anything turned round). P is a function that puts a point of the piece into the model.
import math
from mathutils import Vector, Matrix
PI = math.pi; WOODS = ("Birch", "Honey", "Walnut"); SAME = lambda p: Vector(p)
CURTAINS = ("ClothCream", "ClothRose", "ClothSky", "ClothMint", "ClothButter", "ClothLilac")
# every trade has its own woods and paint: legs and frames, tops, cupboard backs
SKIN = dict(fisher=("Birch", "Birch", "PaintBlue"), bakery=("PaintWhite", "Birch", "PaintWhite"), books=("Birch", "Birch", "PaintWhite"), tavern=("Honey", "Honey", "PaintSage"), lantern=("Honey", "Birch", "PaintWhite"), family=("PaintWhite", "Birch", "PaintWhite"), herbs=("PaintSage", "Birch", "PaintWhite"), tailor=("PaintWhite", "Birch", "PaintRose"), painter=("Birch", "Birch", "PaintWhite"), captain=("Walnut", "Walnut", "PaintWhite"), tearoom=("PaintWhite", "Birch", "PaintRose"), music=("Birch", "Birch", "PaintButter"), carver=("Honey", "Honey", "PaintWhite"), weaver=("PaintWhite", "Honey", "PaintButter"), dairy=("PaintWhite", "Birch", "PaintSage"))

def ring(a, b, R, n, z):
    """The outline of a board with rounded corners, a x b, seen from above."""
    a, b = a / 2, b / 2; R = max(.002, min(R, a - .001, b - .001)); return [(cx * (a - R) + math.cos((t + i / n) * PI / 2) * R, cy * (b - R) + math.sin((t + i / n) * PI / 2) * R, z) for t, (cx, cy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))) for i in range(n + 1)]
def loft(k, P, rings, mat, caps=True, both=False):
    """Skin over a row of outlines. Wood grain runs along the longest side of the piece."""
    k.n += 1; k.hold += 1; old = k.va; wood = mat in WOODS; k.va = ((k.n * .41421) % 1 - .5) * .16 if wood else old; A = [p for r in rings for p in r]; ext = [max(p[i] for p in A) - min(p[i] for p in A) for i in range(3)]; long = ext.index(max(ext)); o = ((k.n * .61803) % 1 * 3.1, (k.n * .75488) % 1 * 3.1) if wood else (0, 0)
    def put(q):
        N = Vector((0, 0, 0))
        for a, b in zip(q, q[1:] + q[:1]): N += Vector(((a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])))
        m = max(range(3), key=lambda i: abs(N[i])); u, v = [i for i in range(3) if i != m]
        if u == long: u, v = v, u
        k.face([P(p) for p in q], mat, [(p[u] + o[0], p[v] + o[1]) for p in q])
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n): j = (i + 1) % n; put([a[i], a[j], b[j], b[i]])
    if caps: put(rings[0][::-1]); put(rings[-1])
    k.va = old; k.hold -= 1
def slab(k, P, a, b, c, mat, R=.03, r=.012, n=2):
    """A board, centred, with rounded corners R and softened edges r."""
    r = min(r, c * .45, min(a, b) * .3); loft(k, P, [ring(a - 2 * q, b - 2 * q, R - q, n, z - c / 2) for q, z in ((r, 0), (0, r), (0, c - r), (r, c))], mat)
def pad(k, P, a, b, c, mat, R=.08, plump=1.0):
    """A cushion: sides that belly out, a top that swells. Pillows are the same with a round underside (plump = 2)."""
    g = min(a, b) / .42; S = ((.030, 0), (.004, .28), (0, .55), (.016, .82), (.06, .97), (.13, 1.04)) if plump < 1.5 else ((.13, .0), (.05, .12), (.008, .34), (.008, .60), (.05, .86), (.13, 1.0)); loft(k, P, [ring(a - 2 * q * g, b - 2 * q * g, max(.02, R - q * g * .4), 3, z * c - c / 2) for q, z in S], mat)
def bent(k, P, path, w, h, mat, up=(0, 0, 1)):
    """A rail that follows a curve. h is measured along up, w across it."""
    U = Vector(up).normalized(); path = [Vector(p) for p in path]; c = min(w, h) * .3; S = ((w / 2, c - h / 2), (w / 2, h / 2 - c), (w / 2 - c, h / 2), (c - w / 2, h / 2), (-w / 2, h / 2 - c), (-w / 2, c - h / 2), (c - w / 2, -h / 2), (w / 2 - c, -h / 2)); R = []
    for i, p in enumerate(path): t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized(); side = U.cross(t).normalized(); R.append([tuple(p + side * x + U * y) for x, y in S])
    loft(k, P, R, mat)
def bow(k, P, path, w, t, mat, dish=0.0, x0=0.0, n=4):
    """Bent plywood (or a long cushion): a strip w wide and t thick that follows a path seen from the side, as (y, z) or (y, z, own
    width). dish = how much its two edges come forward, like a moulded seat."""
    R = []; c = min(.45, t * .35 / (w / 2)); X = [(-1 + c) + (2 - 2 * c) * i / n for i in range(n + 1)]
    for i, p in enumerate(path):
        a, b = path[max(i - 1, 0)], path[min(i + 1, len(path) - 1)]; q = math.hypot(b[0] - a[0], b[1] - a[1]); N = (-(b[1] - a[1]) / q, (b[0] - a[0]) / q); g = (p[2] if len(p) > 2 else w) / 2
        at = lambda x, u: (x0 + x * g, p[0] + N[0] * (u + dish * x * x), p[1] + N[1] * (u + dish * x * x)); R.append([at(x, t / 2) for x in X] + [at(1, t * .2), at(1, -t * .2)] + [at(x, -t / 2) for x in X[::-1]] + [at(-1, -t * .2), at(-1, t * .2)])
    loft(k, P, R, mat)
def round_path(pts, r=.08, n=4):
    """The same path with its corners rounded, as wood is really bent."""
    out = [pts[0]]
    for a, b, c in zip(pts, pts[1:], pts[2:]):
        u, v = (Vector(a) - Vector(b)), (Vector(c) - Vector(b)); q = min(r, u.length * .45, v.length * .45); u, v = Vector(b) + u.normalized() * q, Vector(b) + v.normalized() * q; out += [tuple(u * (1 - t) ** 2 + Vector(b) * 2 * t * (1 - t) + v * t * t) for t in (i / n for i in range(n + 1))]
    return out + [pts[-1]]
def lathe(k, P, prof, mat, n=14):
    """Something turned: its outline from the bottom up, as (radius, height)."""
    k.n += 1; k.hold += 1; wide = max(r for r, _ in prof); up = [0.0]
    for (a, b), (c, d) in zip(prof, prof[1:]): up.append(up[-1] + math.hypot(c - a, d - b))
    on = lambda i, r, h: P((math.cos(i * 2 * PI / n) * r, math.sin(i * 2 * PI / n) * r, h))
    for i in range(n):
        u0, u1 = i * 2 * PI * wide / n, (i + 1) * 2 * PI * wide / n
        for ((a, b), (c, d)), v0, v1 in zip(zip(prof, prof[1:]), up, up[1:]): k.face([on(i, a, b), on(i + 1, a, b), on(i + 1, c, d), on(i, c, d)], mat, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
    k.hold -= 1
def rod(k, P, a, b, r0, r1, mat, n=8): k.tube(P(a), P(b), r0, r1, mat, n)
def sheet(k, P, nu, nv, at, mat, uv=None, back=True):
    """Cloth: a grid of points at(u, v), u and v from 0 to 1, seen from both sides."""
    k.n += 1; k.hold += 1; G = [[Vector(at(i / nu, j / nv)) for i in range(nu + 1)] for j in range(nv + 1)]; uv = uv or (lambda u, v, p: (p[0], p[2] if abs(G[-1][0][2] - G[0][0][2]) > abs(G[-1][0][1] - G[0][0][1]) else p[1]))
    for j in range(nv):
        for i in range(nu):
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; p = [P(G[b][a]) for a, b in q]; t = [uv(a / nu, b / nv, G[b][a]) for a, b in q]; k.face(p, mat, t)
            if back: k.face(p[::-1], mat, t[::-1])
    k.hold -= 1

# ---- Out in the street ----
def parasol(k, P, m1, m2="AwnA", R=1.32, top=2.60, rim=2.13):
    """A wooden market parasol: eight panels that sag between their ribs, a scalloped edge, a vent cap and a heavy foot."""
    rib = lambda p, t, dz=0: Vector((math.cos(p * PI / 4) * R * t, math.sin(p * PI / 4) * R * t, top - (top - rim) * t ** 1.22 + dz)); wood = "Honey"
    def cloth(p, dz): return lambda f, t: rib(p, .02 + .98 * t, dz).lerp(rib(p + 1, .02 + .98 * t, dz), f) - Vector((0, 0, .055 * t * 4 * f * (1 - f)))
    for p in range(8):
        m = m1 if p % 2 else m2; at = cloth(p, 0); under = cloth(p, -.006); sheet(k, P, 4, 4, lambda u, v: at(1 - u, v), m, lambda u, v, q: (u, v * 1.3), False); sheet(k, P, 4, 4, lambda u, v: under(u, v), m, lambda u, v, q: (u, v * 1.3), False)
        hem = lambda u, v: at(1 - u, 1) - Vector((0, 0, (1 - v) * (.105 + .045 * abs(math.sin(3 * PI * u))))); sheet(k, P, 12, 1, hem, m, lambda u, v, q: (u, v * .15))
        rod(k, P, rib(p, .02, -.030), rib(p, 1.02, -.022), .010, .007, wood, 6); lathe(k, lambda q, c=rib(p, 1.02, -.022): P(c + Vector(q)), [(.002, -.014), (.012, -.006), (.012, .006), (.002, .014)], wood, 6); rod(k, P, (math.cos(p * PI / 4) * .035, math.sin(p * PI / 4) * .035, 1.80), rib(p, .52, -.034), .007, .007, wood, 6)
    cap = lambda p, t: Vector((math.cos(p * PI / 4) * .30 * t, math.sin(p * PI / 4) * .30 * t, top + .055 - .085 * t))
    for p in range(8): sheet(k, P, 2, 2, lambda u, v: cap(p + 1 - u, .05 + .95 * v), m2 if p % 2 else m1, lambda u, v, q: (u * .2, v * .3), False)
    lathe(k, P, [(.25, 0), (.25, .045), (.215, .072), (.062, .088), (.048, .20), (.026, .21)], "Step", 18); rod(k, P, (0, 0, .15), (0, 0, top + .06), .021, .021, wood, 10); lathe(k, P, [(.022, 1.755), (.042, 1.765), (.042, 1.815), (.022, 1.825)], "Copper", 12); lathe(k, P, [(.020, top + .04), (.030, top + .065), (.022, top + .085), (.036, top + .115), (.030, top + .145), (.003, top + .165)], wood, 12)
def bistro(k, P, mat):
    """A folding cafe chair: thin crossed iron legs, wooden slats, a curved back. It faces -y."""
    for i in range(5): slab(k, lambda q, y=-.165 + i * .082: P(Vector(q) + Vector((0, y, .452))), .41, .066, .018, mat, .012, .006, 1)
    for z in (.70, .825): bent(k, P, [(x * .205, .225 + .06 * (z - .45) + .032 * (1 - x * x), z) for x in (-1, -.6, -.2, .2, .6, 1)], .014, .07, mat)
    for g in (1, -1): rod(k, P, (g * .190, .262, .885), (g * .190, .195, .45), .010, .010, "Iron", 6); rod(k, P, (g * .190, .195, .45), (g * .190, -.215, 0), .010, .010, "Iron", 6); rod(k, P, (g * .172, -.185, .44), (g * .172, .235, 0), .010, .010, "Iron", 6)
    for y, z, w in ((-.185, .436, .172), (.185, .055, .172), (-.165, .055, .19)): rod(k, P, (-w, y, z), (w, y, z), .008, .008, "Iron", 6)
def cup(k, P, mat, tea="Leather"):
    """A mug with a handle and something hot in it."""
    lathe(k, P, [(.030, 0), (.040, .010), (.043, .050), (.045, .092), (.041, .092), (.039, .074)], mat, 12); lathe(k, P, [(.039, .076), (.002, .076)], tea, 12); bent(k, P, [(.040, 0, .072), (.064, 0, .070), (.072, 0, .048), (.062, 0, .026), (.040, 0, .022)], .010, .012, mat, (0, 1, 0))
def cafe_set(k, m, seat):
    slab(k, lambda q: P0(q, .735), .74, .74, .024, "Honey", .37, .008, 6); lathe(k, SAME, [(.374, .720), (.378, .726), (.378, .744), (.374, .748)], "Iron", 24)
    for i in range(3): a = i * 2 * PI / 3 + .5; c, d = math.cos(a), math.sin(a); bent(k, SAME, [(c * r, d * r, z) for r, z in ((.10, .722), (.16, .60), (.20, .40), (.25, .18), (.335, .012))], .022, .014, "Iron", (-d, c, 0))
    parasol(k, SAME, m)
    for a, r in ((.35, .62), (2.5, .66), (4.4, .64)): M = Matrix.Rotation(a - PI / 2, 3, 'Z'); c = Vector((math.cos(a) * r, math.sin(a) * r, 0)); bistro(k, lambda q: c + M @ Vector(q), seat)
    for x, y, t, mat in ((.19, .10, .5, "EnamelCream"), (-.17, -.12, 2.6, "EnamelBlue")): lathe(k, lambda q: Vector(q) + Vector((x, y, .748)), [(.035, 0), (.068, .008), (.070, .013), (.040, .008)], "EnamelCream", 14); M = Matrix.Rotation(t, 3, 'Z'); cup(k, lambda q: M @ Vector(q) + Vector((x, y, .757)), mat)
    lathe(k, lambda q: Vector(q) + Vector((-.06, .20, .748)), [(.030, 0), (.038, .03), (.026, .09), (.030, .105)], "EnamelGreen", 12)
P0 = lambda q, z: Vector(q) + Vector((0, 0, z))
def awning(k, x, w, y1, z1, y0, z0, mats, n=9):
    """A striped shop blind: cloth that sags a little, half-round flaps, an iron bar and two arms."""
    a = w / n
    for i in range(n):
        u0 = x - w / 2 + i * a; at = lambda u, v, dz=0: Vector((u0 + u * a, y0 + (y1 - y0) * v, z0 + (z1 - z0) * v - .05 * math.sin(PI * v) + dz)); m = mats[i % 2]
        sheet(k, SAME, 1, 4, at, m, lambda u, v, q: (u * a, v * 1.7), False); sheet(k, SAME, 1, 4, lambda u, v: at(1 - u, v, -.008), m, lambda u, v, q: (u * a, v * 1.7), False); sheet(k, SAME, 6, 1, lambda u, v: at(u, 0) - Vector((0, .004, (1 - v) * (.10 + .10 * math.sin(PI * u) ** .7))), m, lambda u, v, q: (u * a, v * .2))
    rod(k, SAME, (x - w / 2 - .02, y0 + .02, z0 - .02), (x + w / 2 + .02, y0 + .02, z0 - .02), .016, .016, "Iron", 8); [rod(k, SAME, (x + g * (w / 2 - .02), y0 + .02, z0 - .02), (x + g * (w / 2 - .02), y1, z0 - .22), .012, .012, "Iron", 6) for g in (1, -1)]

# ---- At home: these are Room's own pieces (rooms.py), all standing with their back towards +y ----
class Pieces:
    def skin(s, theme):
        """This home's woods and paints. Rooms still say Oak, OakLight and OakDark; each home answers in its own way."""
        a, b, c = SKIN.get(theme, ("Honey", "Birch", "PaintWhite")); s.main, s.top_, s.back = a, b, c; s.wear = dict(Oak=b, OakLight=b, OakDark=a); s.seat = s.q.randrange(3); s.drape = CURTAINS[s.q.randrange(6)]
    def m(s, mat): return s.wear.get(mat, mat)
    def put(s, x, y, z, tilt=0, roll=0, turn=0): M = Matrix.Rotation(turn, 3, 'Z') @ Matrix.Rotation(tilt, 3, 'X') @ Matrix.Rotation(roll, 3, 'Y'); return lambda q: s.p + s.R @ (Vector((x, y, z)) + M @ Vector(q))
    def soft(s, x, y, z, a, b, c, mat, R=.03, r=.012, n=2, tilt=0, roll=0, turn=0): slab(s.k, s.put(x, y, z + c / 2, tilt, roll, turn), a, b, c, s.m(mat), R, r, n); return s
    def pad(s, x, y, z, a, b, c, mat, R=.08, tilt=0, roll=0, turn=0, plump=1.0): pad(s.k, s.put(x, y, z + c / 2, tilt, roll, turn), a, b, c, s.m(mat), R, plump); return s
    def pole(s, a, b, r0, r1, mat, n=8): rod(s.k, s.put(0, 0, 0), a, b, r0, r1, s.m(mat), n); return s
    def rail(s, path, w, h, mat, up=(0, 0, 1)): bent(s.k, s.put(0, 0, 0), path, w, h, s.m(mat), up); return s
    def spun(s, x, y, z, prof, mat, n=14, tilt=0): lathe(s.k, s.put(x, y, z, tilt), prof, s.m(mat), n); return s
    def knob(s, x, y, z, mat="IronIn"): return s.spun(x, y, z, [(.006, 0), (.006, .012), (.014, .014), (.014, .022), (.002, .023)], mat, 10, PI / 2)
    def board(s, x, y, z, a, b, c, mat, tilt=0, roll=0, turn=0): return s.soft(x, y, z, a, b, c, mat, .004, .003, 1, tilt, roll, turn)      # a flat-pack board: straight, with just enough edge to catch the light
    def handle(s, x, y, z, l, up=False):
        """A slim bar handle on a front."""
        d = (0, 0, l / 2) if up else (l / 2, 0, 0); a, b = [tuple(p + g * q for p, q in zip((x, y - .026, z), d)) for g in (-1, 1)]; s.pole(a, b, .0055, .0055, "IronIn", 6); [s.pole(tuple(u + (v - u) * t for u, v in zip(a, b))[:1] + (y, a[2] + (b[2] - a[2]) * t), tuple(u + (v - u) * t for u, v in zip(a, b)), .0045, .0045, "IronIn", 5) for t in (.10, .90)]; return s
    def bow(s, path, w, t, mat, dish=0.0, x0=0.0, n=4): bow(s.k, s.put(0, 0, 0), path, w, t, s.m(mat), dish, x0, n); return s
    def legs(s, a, b, z, r0, r1, splay, mat): [s.pole((x * a, y * b, z), (x * (a + splay), y * (b + splay), 0), r0, r1, mat) for x in (1, -1) for y in (1, -1)]; return s
    def table(s, a=1.4, b=.8, h=.76, mat="Oak"):
        """Three kinds: round legs set out at the corners, square legs with an apron, or two trestles. Work tables get a slatted shelf below."""
        f = "OakDark"
        if h > .82:
            s.board(0, 0, h - .036, a, b, .036, mat); [s.board(x * (a / 2 - .05), y * (b / 2 - .05), 0, .056, .056, h - .036, f) for x in (1, -1) for y in (1, -1)]; [s.board(0, y * (b / 2 - .05), h - .115, a - .156, .024, .078, f) for y in (1, -1)]; [s.board(x * (a / 2 - .05), 0, z, .024, b - .156, .060, f) for x in (1, -1) for z in (h - .097, .14)]; n = max(4, int(b / .13)); [s.board(0, (i - (n - 1) / 2) * (b - .20) / n, .20, a - .05, (b - .20) / n - .022, .018, "Oak") for i in range(n)]; return s
        if s.seat == 0: s.soft(0, 0, h - .030, a, b, .030, mat, .085, .008, 5); [s.pole((x * (a / 2 - .10), y * (b / 2 - .10), h - .03), (x * (a / 2 - .055), y * (b / 2 - .055), 0), .027, .015, f, 12) for x in (1, -1) for y in (1, -1)]; [s.board(x * (a / 2 - .15), 0, h - .055, .05, b - .22, .025, f) for x in (1, -1)]
        elif s.seat == 1: s.board(0, 0, h - .028, a, b, .028, mat); [s.board(x * (a / 2 - .034), y * (b / 2 - .034), 0, .060, .060, h - .028, f) for x in (1, -1) for y in (1, -1)]; [s.board(0, y * (b / 2 - .032), h - .098, a - .128, .020, .070, f) for y in (1, -1)]; [s.board(x * (a / 2 - .032), 0, h - .098, .020, b - .128, .070, f) for x in (1, -1)]
        else:
            s.soft(0, 0, h - .028, a, b, .028, mat, .02, .006, 2)
            for x in (1, -1): X = x * (a / 2 - .22); s.board(X, 0, h - .073, .055, b - .16, .045, f); [s.pole((X, y * .07, h - .07), (X + x * .02, y * (b / 2 - .06), 0), .021, .017, f, 10) for y in (1, -1)]; s.board(X + x * .008, 0, .30, .022, .34, .040, f)
            s.board(0, 0, h - .066, a - .50, .05, .038, f)
        return s
    def round(s, r=.45, h=.74):
        """A round top on four slim legs that lean out."""
        s.soft(0, 0, h - .024, 2 * r, 2 * r, .024, "Oak", r, .008, 7); A = [PI / 4 + i * PI / 2 for i in range(4)]; [s.pole((math.cos(a) * r * .58, math.sin(a) * r * .58, h - .024), (math.cos(a) * r * .80, math.sin(a) * r * .80, 0), .020, .012, "OakDark", 10) for a in A]; [s.board(0, 0, h - .064 + i * .001, r * 1.24, .045, .040, "OakDark", turn=PI / 4 + i * PI / 2) for i in (0, 1)]; return s
    def chair(s, cloth=None):
        """Every home has one kind: straight slats, a moulded plywood shell, or the same shell in cloth."""
        cloth = cloth or s.r.choice(("ClothRed", "ClothBlue", "ClothGreen", "ClothGold", "ClothPink", "ClothTeal")); f = "OakDark"
        if s.seat == 0:
            s.board(0, -.005, .425, .42, .41, .022, "Oak").pad(0, -.012, .447, .37, .36, .035, cloth, .04); [s.board(x * .178, -.180, 0, .034, .034, .425, f) for x in (1, -1)]; back = lambda z: .185 + max(0, z - .43) * .15
            [s.rail([(x * .194, back(0), 0), (x * .194, back(.42), .42), (x * .194, back(.86), .86)], .024, .040, f, (0, 1, 0)) for x in (1, -1)]; [s.board(0, back(z + .035), z, .366, .015, w, f, tilt=-.15) for z, w in ((.60, .055), (.765, .085))]; [s.board(0, y, .365, .32, .018, .055, f) for y in (-.180, .170)]; [s.board(x * .186, 0, .365, .018, .325, .055, f) for x in (1, -1)]; return s
        shell = [(-.205, .432, .34), (-.190, .443, .39), (-.10, .445, .42), (.05, .437, .42), (.125, .443, .41), (.168, .475, .40), (.192, .54, .39), (.213, .64, .40), (.232, .74, .40), (.244, .80, .36), (.250, .825, .28)]
        if s.seat == 1: s.bow(shell, .42, .013, "Oak", .022).pad(0, -.04, .452, .33, .30, .026, cloth, .10)
        else: s.bow(shell, .42, .034, cloth, .020)
        s.board(0, -.115, .398, .30, .045, .026, f).board(0, .085, .398, .30, .045, .026, f); [s.pole((x * .125, y, .415), (x * .190, y + g * .075, 0), .016, .010, f, 10) for x in (1, -1) for y, g in ((-.115, -1), (.085, 1.6))]; return s
    def stool(s):
        """Two boards, a rail and a top with a grip: it doubles as a step."""
        s.soft(0, 0, .430, .36, .29, .024, "Oak", .035, .005, 2); [s.board(x * .145, 0, .001, .022, .25, .431, "OakDark", roll=x * -.05) for x in (1, -1)]; s.board(0, 0, .19, .285, .020, .075, "OakDark").board(0, 0, .345, .272, .020, .085, "OakDark"); return s.soft(0, 0, .4535, .095, .026, .002, "Leather", .013, .0005, 3)
    def bench(s, a=1.6):
        """A slatted bench on two frames."""
        [s.board(0, (i - 1.5) * .083, .415, a, .070, .022, "Oak") for i in range(4)]
        for x in (1, -1): X = x * (a / 2 - .15); [s.board(X, y * .125, 0, .040, .040, .375, "OakDark") for y in (1, -1)]; s.board(X, 0, .375, .040, .310, .040, "OakDark").board(X, 0, .12, .022, .21, .040, "OakDark")
        return s.board(0, 0, .345, a - .34, .022, .055, "OakDark")
    def shelf(s, a=1.4, h=2.1, rows=5, load="books", deep=.34):
        """A bookcase: straight sides, thin shelves, a plinth. For boxes and pots it is a cube shelf: thick outside, thin inside, some cubes with a bin."""
        f = s.main; cube = load in ("tools", "pots"); e = .038 if cube else .022; foot = .04 if cube else .06; step = (h - foot - e) / rows; n = max(1, round(a / (step if cube and step > .3 else .80))); bay = (a - e) / n
        s.b(0, deep / 2 - .012, foot, a - .02, .008, h - foot - .01, s.back if not cube else f); [s.board(x * (a / 2 - e / 2), 0, 0, e, deep, h, f) for x in (1, -1)]; s.board(0, 0, h - e, a - 2 * e - .001, deep - .002, e, f)
        [s.board(-a / 2 + e / 2 + i * bay, .002, foot, .018, deep - .02, h - foot - e, f) for i in range(1, n)]
        if not cube: s.board(0, -deep / 2 + .035, 0, a - 2 * e, .016, foot, f)
        for i in range(rows): s.board(0, .003, foot + i * step, a - 2 * e - .001, deep - .024, .020, f)
        if cube: s.board(0, 0, 0, a - .10, deep - .08, foot, f)
        s.new()
        for i in range(rows):
            for j in range(n):
                w, z, cx = bay - .045, foot + i * step + .020, -a / 2 + e / 2 + (j + .5) * bay; q = s.q.random()
                if cube and (load == "tools" or i == 0): s.bin(cx, z, w, step - .045, deep - .05) if q < .55 or w < .2 else s.load("books" if q < .8 else "jars", w, z, step - .045, cx)
                else: s.load(load, w, z, step - .045, cx)
        return s
    def bin(s, x, z, w, h, deep):
        """A cloth or board storage box that slides into a cube, with a round grip."""
        m = s.q.choice((s.drape, "ClothCream", "Honey", s.back, s.drape)); q = min(h * .88, w * 1.05); s.soft(x, -.006, z + .003, w, deep, q, m, .012, .008, 1); y = -.006 - deep / 2
        if m == "Honey": s.soft(x, y - .0005, z + q * .74, .10, .003, .028, "Leather", .013, .001, 3)
        else: s.spun(x, y + .001, z + q * .72, [(.030, 0), (.030, .004), (.024, .004), (.024, .001)], "Copper", 14, PI / 2).spun(x, y + .0015, z + q * .72, [(.024, 0), (.002, .0005)], "Leather", 14, PI / 2)
        return s
    def load(s, what, a, z, h, cx=0):
        """Fills one shelf from left to right, and stops before anything would stick out of its side."""
        x = cx - a / 2; end = cx + a / 2; z += .002
        while x < end - .06:
            if what == "books":
                t = s.r.uniform(.035, .075); q = h * s.r.uniform(.62, .90); lean = .16 if s.r.random() < .06 and x > cx - a / 2 + .1 else 0; w = t + (.17 * q if lean else 0)
                if x + w > end: break
                s.book(x + w / 2, -.02, z + (.008 if lean else 0), t, q, lean); x += w + (.02 if lean else 0)
            elif what == "jars":
                r = s.r.uniform(.045, .068); q = h * s.r.uniform(.45, .8); mt = s.pick("JarA", "JarB", "JarC", "Clay")
                if x + r * 2 > end: break
                s.spun(x + r, -.03, z, [(r * .82, 0), (r, q * .10), (r, q * .62), (r * .62, q * .80), (r * .60, q * .88)], mt, 12).spun(x + r, -.03, z + q * .86, [(r * .70, 0), (r * .72, q * .10), (r * .20, q * .13), (r * .24, q * .20), (.002, q * .22)], "Oak", 12); x += r * 2 + .045
            elif what == "bread":
                q = s.r.uniform(.17, .25)
                if x + q > end: break
                s.k_loaf(x + q / 2, -.03, z, q); x += q + .05
            elif what == "plates":
                q = s.pick("EnamelCream", "ClothSky", "EnamelCream", "ClothRose")
                if x + .22 > end: break
                s.spun(x + .11, .075, z + .108, [(.060, 0), (.070, .004), (.103, .016), (.105, .020), (.070, .012), (.002, .010)], q, 16, PI / 2 - .2); x += .25
            elif what == "tools":
                q = s.r.uniform(.16, .26)
                if x + q > end: break
                s.soft(x + q / 2, -.02, z, q, .22, h * s.r.uniform(.4, .8), s.pick("OakDark", s.back, "ClothCream", "OakLight"), .010, .006, 1); x += q + .05
            else:
                r = .10
                if x + r * 2 > end: break
                s.pot(x + r, -.02, z, .55).green(x + r, -.02, z + .15, .13, 26); x += .29
    def pot(s, x, y, z, q=1.0, mat="Clay"): return s.spun(x, y, z, [(.105 * q, 0), (.115 * q, .02 * q), (.150 * q, .20 * q), (.170 * q, .205 * q), (.172 * q, .255 * q), (.150 * q, .26 * q), (.145 * q, .225 * q)], mat, 16).spun(x, y, z, [(.146 * q, .232 * q), (.002, .238 * q)], "Leather", 12)
    def plant(s, size=1, flowers=None): return s.pot(0, 0, 0, size, s.pick("Clay", "EnamelCream", "EnamelBlue")).green(0, 0, .52 * size, .34 * size, 110, "Bush", flowers)
    def k_loaf(s, x, y, z, q): s.pad(x, y, z, q, .145, .10, "Crust", .06); [s.soft(x + (i - 1) * q * .24, y, z + .098, .018, .085, .012, "Bread", .008, .004, 1, turn=.35) for i in range(3)]; return s
    def mugs(s, n, a, z, y=0, keep=0, at=0):
        put = []
        for _ in range(n):
            for _ in range(12):
                x, q = s.r.uniform(-a / 2, a / 2), s.r.uniform(-.12, .12)
                if all(math.hypot(x - i, q - j) > .16 for i, j in put) and math.hypot(x - at, q) > keep: break
            else: continue
            put.append((x, q)); s.new(); cup(s.k, s.put(x, y + q, z, turn=s.r.uniform(0, 6)), s.pick("Clay", "EnamelCream", "EnamelBlue"))
        return s
    def dresser(s):
        """Six drawers with no handles: you pull them by the gap above each front."""
        f = s.main; s.board(0, .010, .13, 1.22, .42, .755, f).board(0, 0, .885, 1.27, .455, .024, "Oak"); [s.pole((x * .52, y * .155, .13), (x * .56, y * .18, 0), .020, .012, "Oak", 10) for x in (1, -1) for y in (1, -1)]
        for x in (-.3035, .3035):
            for z in (.142, .390, .638): s.board(x, -.211, z, .597, .018, .222, f).board(x, -.2035, z + .222, .585, .006, .016, "Leather")
        return s
    def counter(s, a=2.4, top="Oak"):
        """Kitchen cabinets: a set-back plinth, framed doors with bar handles and a thick wooden top."""
        s.board(0, .02, 0, a - .06, .46, .10, "OakDark").board(0, 0, .10, a, .55, .84, s.main).soft(0, -.01, .94, a + .06, .64, .042, top, .008, .005, 1).b(0, 0, .982, a - .1, .5, .008, top); n = max(2, int(a / .55)); w = a / n
        for i in range(n):
            x = (i - (n - 1) / 2) * w; q = w - .008; low = .612 if i % 2 else .828; s.board(x, -.284, .106, q, .018, low, s.main); [s.board(x + g * (q / 2 - .028), -.296, .106, .056, .008, low, s.main) for g in (1, -1)]; [s.board(x, -.296, z, q - .112, .008, .056, s.main) for z in (.106, .106 + low - .056)]
            if i % 2: s.board(x, -.284, .726, q, .018, .208, s.main).handle(x, -.293, .83, .16)
            s.handle(x + (1 if i % 4 < 2 else -1) * (q / 2 - .030), -.300, .106 + low - .13, .14, True)
            s.board(x, .283, .106, q, .016, .828, s.main)
        return s
    def cover(s, x, y, z, w, l, drop, cell):
        """A quilt lying over a bed and hanging down both sides."""
        n, m = 4, 4; U0, V0 = (cell % n + .01) / n, 1 - (cell // n + .99) / m
        def at(u, v):
            a = u * 2 - 1; g = 1 if a > 0 else -1; t = max(0, abs(a) - .70) / .30; puff = .011 * abs(math.sin(4 * PI * u) * math.sin(5 * PI * v)); wave = .014 * math.sin(v * 21 + g) * t
            return (x + (a / .70 * w / 2 if t == 0 else g * (w / 2 + .030 * math.sin(min(1, t * 2.2) * PI / 2) + wave)), y + (v - .5) * l, z + (puff + .012 * (1 - a * a) if t == 0 else -drop * t ** 1.15))
        sheet(s.k, s.put(0, 0, 0), 20, 10, at, "Props", lambda u, v, p: (U0 + u * .98 / n, V0 + v * .98 / m), False); return s
    def bed(s, c=None):
        """Three beds: a plain panel bed with drawers under it, a pine bed with slats, and one with a soft headboard."""
        c = c or s.r.choice(("ClothRed", "ClothBlue", "ClothGreen", "ClothGold", "ClothPink", "ClothTeal")); f = "OakDark"; kind = s.seat
        if kind == 0:
            s.board(0, .992, 0, 1.17, .045, .98, f).board(0, -.985, 0, 1.17, .030, .40, f)
            for x in (1, -1): s.board(x * .565, 0, .20, .022, 1.93, .16, f); [s.board(x * .555, y, .030, .018, .925, .155, f) for y in (-.475, .475)]
        elif kind == 1:
            [s.board(x * .555, y, 0, .055, .055, z, f) for x in (1, -1) for y, z in ((.985, .96), (-.985, .46))]; [s.board(0, .985, z, 1.054, .022, .090, f) for z in (.50, .66, .82)]; s.board(0, -.985, .24, 1.054, .022, .16, f); [s.board(x * .555, 0, .22, .024, 1.914, .13, f) for x in (1, -1)]
        else:
            s.soft(0, .985, .10, 1.17, .075, .92, s.drape, .05, .030, 3); [s.spun(x * .29, .949, z, [(.014, 0), (.012, .005), (.002, .007)], s.drape, 8, PI / 2) for x in (-1.3, 0, 1.3) for z in (.68, .86)]; s.soft(0, -.03, .12, 1.15, 1.92, .20, s.drape, .04, .015, 2); [s.pole((x * .48, y, .13), (x * .49, y, 0), .022, .016, f, 10) for x in (1, -1) for y in (-.85, .85)]
        s.pad(0, 0, .31, 1.08, 1.91, .19, "Linen", .09).cover(0, -.30, .518, 1.10, 1.30, .23, s.q.randrange(3)).pad(0, .37, .500, 1.17, .20, .060, "ClothCream", .05); [s.pad(x * .265, .70, .505, .49, .36, .15, "Linen", .10, .16, plump=2, turn=x * .06) for x in (1, -1)]; s.pad(.03, .50, .565, .32, .26, .12, c, .08, .55, plump=2)
        if s.q.random() < .6: s.teddy(-.34, .46, .57)
        return s
    def nightstand(s):
        """A little open cube with one drawer."""
        [s.board(x * .165, 0, .10, .018, .34, .40, "OakDark") for x in (1, -1)]; s.board(0, 0, .50, .37, .36, .020, "Oak").board(0, 0, .10, .312, .33, .016, "OakDark").board(0, .160, .116, .312, .012, .384, "OakDark").board(0, 0, .325, .312, .31, .014, "OakDark").board(0, -.158, .345, .306, .016, .145, "OakDark").knob(0, -.166, .418); [s.pole((x * .14, y * .13, .10), (x * .155, y * .145, 0), .013, .009, "Oak", 8) for x in (1, -1) for y in (1, -1)]; s.new(); [s.soft(-.02, -.01, .118 + i * .034, .20 - i * .01, .15, .032, CURTAINS[(i * 2 + 1) % 6], .005, .004, 1, turn=.1 - i * .12) for i in range(3)]; return s
    def teddy(s, x, y, z):
        """A small bear somebody still sleeps with."""
        fur = s.q.choice(("Crust", "ClothRose", "ClothCream")); B = lambda a, b, c, r, mt=fur, sq=1.0: s.spun(x + a, y + b, z + c, [(max(.002, math.cos(t) * r), math.sin(t) * r * sq) for t in (-PI / 2 + PI * i / 6 for i in range(7))], mt, 10)
        B(0, 0, .065, .068, sq=1.1); B(0, -.01, .180, .056); [B(g * .040, 0, .226, .020) for g in (1, -1)]; [B(g * .062, -.030, .100, .024) for g in (1, -1)]; [B(g * .042, -.072, .026, .029) for g in (1, -1)]; B(0, -.058, .168, .021, "Linen"); B(0, -.078, .176, .007, "Leather"); [B(g * .020, -.056, .196, .006, "Leather") for g in (1, -1)]; return s
    def armchair(s, c="ClothGreen", c2="ClothCream"):
        """A bent plywood easy chair with a long buttoned cushion; the home with cloth shells has a small boxy one instead."""
        f = "OakDark"
        if s.seat == 2: s.box_seat(.74, 1, c, c2); return s
        for x in (1, -1): s.bow(round_path([(.30, .56), (-.31, .53), (-.36, .020), (.33, .013)], .12, 5), .058, .024, "Oak", x0=x * .318, n=2)      # arm, front and runner in one bend
        lie = round_path([(-.33, .385), (.10, .275), (.355, .99)], .15, 5); [s.bow(lie, .045, .020, "Oak", x0=x * .235, n=2) for x in (1, -1)]; [s.pole((-.32, y, z), (.32, y, z), .011, .011, "Oak", 8) for y, z in ((-.300, .362), (.155, .315))]; [s.board(0, y, z, .43, .04, .014, "Oak", tilt=t) for y, z, t in ((-.15, .325, -.25), (.02, .283, -.25), (.236, .62, 1.22), (.318, .85, 1.22))]
        up = [(y - .052 * .94 if i > 6 else y, z + (.018 if i > 6 else .058)) for i, (y, z) in enumerate(lie)]; s.bow(up, .50, .080, c, .012); s.pad(0, .235, .855, .44, .20, .085, c, .06, 1.22, plump=2); return s.pad(.03, .05, .40, .34, .32, .12, c2, .08, 1.10, plump=2)
    def box_seat(s, a, n, c, c2):
        """A sofa or easy chair the plain way: a box on short legs, slim arms, loose cushions with a seam round them."""
        inner = a - .25; s.board(0, .02, .15, a - .02, .68, .14, c); [s.pole((x * (a / 2 - .07), y, .15), (x * (a / 2 - .055), y + g * .015, 0), .019, .012, "OakDark", 10) for x in (1, -1) for y, g in ((-.27, -1), (.31, 1))]; s.soft(0, .305, .27, a - .03, .13, .50, c, .035, .025, 3); [s.soft(x * (a / 2 - .06), .01, .14, .120, .72, .43, c, .030, .022, 3) for x in (1, -1)]; w = inner / n
        for i in range(n):
            x = (i - (n - 1) / 2) * w; s.soft(x, -.055, .292, w - .006, .59, .150, c, .035, .030, 3).soft(x, .175, .435, w - .010, .135, .40, c, .045, .045, 3, tilt=-.16)
        return s
    def sofa(s, c="ClothTeal", a=1.72, c2="ClothButter", c3="ClothRose"):
        s.box_seat(a, 2, c, c2); return s.pad(-a / 2 + .31, .01, .46, .36, .34, .12, c2, .07, 1.05, turn=.25, plump=2).pad(a / 2 - .32, .02, .46, .32, .30, .11, c3, .07, 1.08, turn=-.25, plump=2)
    def drapes(s, w, z0, z1, mat=None, ends=(.17, .17)):
        """Two plain straight curtains on a slim black rod."""
        mat = mat or s.drape; y = -.075; top = z1 + .10; P = s.put(0, 0, 0); s.pole((-w / 2 - ends[0], y, top), (w / 2 + ends[1], y, top), .009, .009, "IronIn"); [s.spun(x * (w / 2 + ends[x > 0]), y, top - .014, [(.003, 0), (.014, .003), (.014, .025), (.003, .028)], "IronIn", 10) for x in (1, -1)]
        for g in (1, -1):
            e = max(.01, ends[g > 0] - .03); W = w * .17 + e * .6
            def at(u, v): t = u if g < 0 else 1 - u; return (g * (w / 2 + e - t * W * (1 + .05 * (1 - v))), y + .020 * math.sin(t * PI * 9) * (.75 + .35 * (1 - v)), z0 - .12 + v * (top + .018 - z0 + .12))
            sheet(s.k, P, 27, 4, at, mat, lambda u, v, p: (u * .8, p[2]))
        return s
    def dummy(s, c):
        """A dressmaker's dummy on a turned stand."""
        P = s.put(0, 0, 0); body = [(.002, .74), (.150, .745), (.178, .79), (.172, .87), (.128, 1.00), (.122, 1.05), (.150, 1.16), (.172, 1.24), (.160, 1.33), (.105, 1.395), (.060, 1.425), (.052, 1.49), (.002, 1.495)]
        lathe(s.k, lambda q: P((q[0] * 1.12, q[1] * .74, q[2])), body, c, 18); s.spun(0, 0, 1.49, [(.050, 0), (.054, .012), (.030, .026), (.018, .040), (.026, .056), (.018, .074), (.002, .080)], "OakDark", 12).spun(0, 0, .10, [(.030, 0), (.040, .03), (.022, .08), (.018, .30), (.030, .36), (.018, .42), (.018, .66)], "OakDark", 10)
        for i in range(3): a = i * 2 * PI / 3 + .5; s.rail([(math.cos(a) * r, math.sin(a) * r, z) for r, z in ((.02, .15), (.10, .14), (.19, .08), (.27, .02))], .028, .030, "OakDark")
        return s.rail([(math.cos(t) * .122, math.sin(t) * .090, 1.405 - .02 * math.sin(t)) for t in (i * PI / 8 for i in range(17))], .006, .018, "ClothButter")
    def clock(s, z):
        """A plain wall clock: white face, thin rim, stopped at a friendly hour."""
        s.spun(0, .012, z, [(.158, .050), (.163, .050), (.163, 0)][::-1], s.q.choice(("OakDark", "IronIn", s.back)), 28, PI / 2).spun(0, .010, z, [(.160, .050), (.002, .050)], "EnamelCream", 28, PI / 2); h = s.q.uniform(0, 6)
        for a, l, w in ((h, .080, .012), (h * 12, .125, .008)): s.pole((0, -.045, z), (math.sin(a) * l, -.045, z + math.cos(a) * l), w / 2, w / 2, "Leather", 5)
        for i in range(12): a = i * PI / 6; b = .128 if i % 3 else .118; s.pole((math.sin(a) * b, -.0415, z + math.cos(a) * b), (math.sin(a) * .145, -.0415, z + math.cos(a) * .145), .003, .003, "Leather", 4)
        return s
    def plates(s, z):
        """Three thin frames with prints, hung as one group."""
        fr = s.q.choice(("OakDark", s.back, "IronIn")); C = s.q.sample(range(12), 3)
        for (x, dz, a, b), c in zip(((-.30, -.02, .26, .34), (.03, .06, .32, .24), (.33, -.05, .22, .28)), C): s.board(x, .022, z + dz - b / 2, a, .024, b, fr).board(x, .009, z + dz - b / 2 + .012, a - .024, .004, b - .024, "Linen").pic(x, .0045, z + dz - b * .31, a * .66, b * .62, "Art", c)
        return s
    def coat(s, x, y, z, c, turn=0):
        """A coat on a hook at height z."""
        P = s.put(x, y, 0, turn=turn); lathe(s.k, lambda q: P((q[0], q[1] * .38, q[2])), [(.150, z - .705), (.165, z - .70), (.135, z - .35), (.140, z - .10), (.110, z - .02), (.045, z + .055)], c, 14); [rod(s.k, P, (g * .115, -.005, z - .03), (g * .165, -.010, z - .46), .042, .034, s.m(c), 8) for g in (1, -1)]; return s
    def hatstand(s, c1, c2):
        """A straight pole on a round foot, pegs at two heights, with two coats and a hat."""
        s.spun(0, 0, 0, [(.185, 0), (.185, .018), (.180, .022), (.019, .022), (.017, .10), (.017, 1.765), (.002, 1.77)], "OakDark", 20)
        for i in range(4): a = i * PI / 2 + PI / 4; d = (math.cos(a), math.sin(a)); s.pole((d[0] * .012, d[1] * .012, 1.575), (d[0] * .12, d[1] * .12, 1.655), .010, .010, "Oak", 8)
        return s.coat(0, -.115, 1.58, c1).coat(.115, .02, 1.58, c2, PI / 2).spun(0, 0, 1.795, [(.17, 0), (.172, .006), (.100, .014), (.092, .07), (.060, .095), (.002, .10)], "Crust", 18)
    def pegs(s, a, z):
        """A peg rail with a coat, a hat and a bag."""
        s.board(0, 0, z, a, .018, .075, "OakDark"); n = max(3, int(a / .22)); xs = [(i - (n - 1) / 2) * a / n for i in range(n)]; [s.spun(x, -.008, z + .040, [(.009, 0), (.009, .045), (.019, .050), (.019, .066), (.002, .068)], "Oak", 12, PI / 2) for x in xs]; pick = s.q.sample(xs, 3); C = s.q.sample(("ClothBlue", "ClothRed", "ClothGreen", "ClothGold", "ClothPink", "ClothTeal"), 3)
        s.coat(pick[0], -.075, z, C[0])
        s.spun(pick[1], -.055, z + .02, [(.17, 0), (.172, .006), (.100, .014), (.092, .07), (.060, .095), (.002, .10)], C[1] if s.q.random() < .4 else "Crust", 18, PI / 2 - .25); x = pick[2]; s.pad(x, -.055, z - .36, .24, .09, .22, C[2], .04); [s.pole((x + g * .09, -.055, z - .16), (x, -.070, z + .055), .006, .006, C[2], 5) for g in (1, -1)]; return s
    def ledge(s, a, z):
        """A thick floating wall shelf with whatever this home likes to look at."""
        s.board(0, -.10, z - .018, a, .21, .046, s.q.choice(("Oak", s.main, s.back))); x = -a / 2 + .06; z += .028
        while x < a / 2 - .14:
            t = s.q.choice(("books", "pot", "cup", "bear", "jar", "books"))
            if t == "books":
                for _ in range(s.q.randrange(3, 6)):
                    w = s.q.uniform(.03, .05)
                    if x + w > a / 2 - .04: break
                    s.book(x + w / 2, -.10, z, w, s.q.uniform(.17, .25)); x += w
                x += .05
            elif t == "pot": s.pot(x + .07, -.10, z, .42, s.q.choice(("Clay", "EnamelCream", "EnamelBlue"))).green(x + .07, -.10, z + .17, .12, 28, "Bush", s.q.choice((None, "PetalA", "PetalB"))); x += .22
            elif t == "cup": cup(s.k, s.put(x + .05, -.10, z, turn=s.q.uniform(-1, 1)), s.q.choice(("EnamelCream", "EnamelRed", "EnamelGreen"))); x += .17
            elif t == "bear": s.teddy(x + .10, -.09, z); x += .25
            else: s.spun(x + .06, -.10, z, [(.045, 0), (.056, .02), (.056, .11), (.036, .14), (.036, .155)], s.q.choice(("JarA", "JarB", "JarC")), 12).spun(x + .06, -.10, z + .152, [(.040, 0), (.040, .02), (.002, .024)], "Oak", 10); x += .17
        return s
    def side_table(s, a=.9):
        """A narrow table against the wall with a plant or a lamp's worth of clutter."""
        s.board(0, -.17, .728, a, .32, .022, "Oak"); [s.board(x * (a / 2 - .020), -.17 + y * .142, 0, .036, .036, .728, s.main) for x in (1, -1) for y in (1, -1)]; [s.board(0, -.17 + y * .148, .65, a - .076, .018, .078, s.main) for y in (1, -1)]; s.board(0, -.17, .16, a - .012, .245, .018, s.main); s.pot(-a / 2 + .17, -.17, .75, .62, "EnamelCream").green(-a / 2 + .17, -.17, 1.03, .20, 50, "Bush", s.q.choice(("PetalA", "PetalB"))); y = .75
        for i in range(3): s.soft(a / 2 - .20, -.17, y, .22 - i * .015, .155 - i * .01, .034, s.q.choice(("ClothRed", "ClothBlue", "ClothGreen", "ClothGold")), .006, .005, 1, turn=s.q.uniform(-.3, .3)); y += .034
        return s
    def settle(s, a=1.3):
        """A low cube bench: bins below, a cushion on top to sit on."""
        n = max(2, round(a / .42)); w = (a - .036) / n; f = s.main; s.board(0, -.21, .39, a, .38, .032, f).board(0, -.21, .03, a - .068, .378, .022, f).board(0, -.21, 0, a - .10, .30, .03, f).board(0, -.026, .052, a - .068, .008, .338, f); [s.board(x * (a / 2 - .017), -.21, 0, .032, .378, .39, f) for x in (1, -1)]; [s.board(-a / 2 + .018 + i * w, -.21, .052, .016, .37, .338, f) for i in range(1, n)]
        old = s.p; s.p = s.p + s.R @ Vector((0, -.215, 0)); [s.bin(-a / 2 + .018 + (i + .5) * w, .052, w - .040, .345, .335) for i in range(n)]; s.p = old
        s.pad(0, -.21, .422, a - .03, .37, .055, s.drape, .04); C = s.q.sample(("ClothRose", "ClothButter", "ClothMint", "ClothSky", "ClothRed", "ClothTeal"), 2); [s.pad(g * (a / 2 - .22), -.10, .465, .36, .34, .12, c, .08, 1.2, turn=-g * .12, plump=2) for g, c in zip((1, -1), C)]; return s
    def pine(s, a, h, zs, deep=.36):
        """Open pine storage: four posts, plain shelves at the given heights and a steel cross at the back."""
        [s.board(x * (a / 2 - .018), y * (deep / 2 - .02), 0, .034, .040, h, "Honey") for x in (1, -1) for y in (1, -1)]; [s.board(0, 0, z, a - .072, deep, .020, "Honey") for z in zs]; [s.board(x * (a / 2 - .018), 0, z - .035, .018, deep - .08, .034, "Honey") for x in (1, -1) for z in zs]; [s.pole((-g * (a / 2 - .05), deep / 2 - .004, .15), (g * (a / 2 - .05), deep / 2 - .004, h - .12), .003, .003, "IronIn", 4) for g in (1, -1)]; return s
    def trolley(s):
        """A steel kitchen trolley: three deep trays on four posts, on wheels."""
        c = s.pick("EnamelGreen", "EnamelCream", "EnamelBlue", "EnamelRed"); [s.pole((x * .185, y * .13, .055), (x * .185, y * .13, .80), .008, .008, c, 8).spun(x * .185, y * .13, 0, [(.004, 0), (.022, .008), (.022, .036), (.008, .055)], "Leather", 10) for x in (1, -1) for y in (1, -1)]
        for z in (.10, .40, .70): s.board(0, 0, z, .37, .26, .010, c); [s.board(0, y * .130, z, .37, .006, .085, c) for y in (1, -1)]; [s.board(x * .185, 0, z, .006, .26, .085, c) for x in (1, -1)]
        s.new(); [s.load(l, .32, z, .20) for l, z in (("jars", .11), ("books", .41), ("pots", .71))]; return s
    def steps(s):
        """A folding step ladder with two treads and a plant on top."""
        [s.board(0, y, z, .36, .17, .022, "Oak") for y, z in ((-.10, .235), (.06, .478))]; [s.board(x * .165, -.055, .005, .022, .060, .50, "OakDark", tilt=-.26) for x in (1, -1)]; [s.board(x * .140, .145, .005, .022, .050, .48, "OakDark", tilt=.18) for x in (1, -1)]; return s.new().pot(0, .05, .50, .52, "EnamelCream").green(0, .05, .74, .15, 40, "Bush", s.pick("PetalA", "PetalB", None))
    def fairy(s, x0, x1, y, z, sag=.16):
        """A string of small warm lights."""
        n = max(4, int(abs(x1 - x0) / .22)); L = [(x0 + (x1 - x0) * i / n, y, z - sag * math.sin(PI * i / n) - .03 * math.sin(3 * PI * i / n)) for i in range(n + 1)]; [s.pole(a, b, .0035, .0035, "Leather", 4) for a, b in zip(L, L[1:])]; [s.spun(p[0], p[1], p[2] - .048, [(.002, 0), (.014, .010), (.015, .024), (.006, .040)], "ShadeIn", 8) for p in L[1:-1]]; return s
