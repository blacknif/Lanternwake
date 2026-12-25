# Lanternwake - Mistwood/lakeside.py
# Stillmere, the village on the lake: a boardwalk runs from a landing on the shore to a market pier, and three arms of timber
# houses on posts go out from there. A lantern pavilion stands at the far end, and a few log homes stay on dry land.
# Only the layout is here. villages.py calls it; paths.py decides the lane, the landing and the level ground (plan["stillmere"]).
from landkit import *
from lamps import *
PI = math.pi; W = 1.3; DEEP = 8.4      # half a boardwalk's width; how far its posts reach down

def planks(k, u0, u1, v0, v1, along):
    """A deck from u0 to u1 and v0 to v1, top at 0. along = the way you walk ('u' or 'v'); boards lie across it."""
    a0, a1, b0, b1 = (u0, u1, v0, v1) if along == "u" else (v0, v1, u0, u1); n = max(1, round((a1 - a0) / .5)); s = (a1 - a0) / n; r = random.Random(int(a0 * 7 + b0 * 3)); put = lambda a, b, z, x, y, h, m: k.box((a, b, z), (x, y, h), m) if along == "u" else k.box((b, a, z), (y, x, h), m)
    parts = max(1, round((b1 - b0) / 5)); wide = (b1 - b0) / parts
    for i in range(n): [put(a0 + s * (i + .5), b0 + wide * (j + .5), -.06, s - .04, wide - .03, .12, "DeckWood") for j in range(parts)]
    put((a0 + a1) / 2, (b0 + b1) / 2, -.142, a1 - a0 - .06, b1 - b0 - .06, .036, "PostWood")      # closes the slits between the boards, so nothing falls or looks through
    for b in (b0 + .22, b1 - .22): put((a0 + a1) / 2, b, -.27, a1 - a0 - .02, .16, .22, "PostWood")
    m = max(1, round((a1 - a0) / 4))
    for i in range(m + 1):
        a = a0 + .25 + (a1 - a0 - .5) * i / m
        for b in (b0 + .22, b1 - .22): p = (a, b) if along == "u" else (b, a); pile(k, *p, -.36, -DEEP, -1.15)
def rail(k, a, b):
    """A handrail between two points on the deck's edge."""
    a, b = Vector((*a, 0)), Vector((*b, 0)); L = (b - a).length; n = max(1, round(L / 1.9)); R = Matrix.Rotation(math.atan2(b.y - a.y, b.x - a.x), 3, 'Z')
    [k.box(a.lerp(b, i / n) + UP * .52, (.11, .11, 1.04), "PostWood") for i in range(n + 1)]; [k.box((a + b) / 2 + UP * z, (L + .11, .09, .08), "PaleWood", R) for z in (.55, 1.07)]
def pavilion():
    """A summer house from the time when every garden had one: white posts, sawn lace, green panels, roses, varnished benches."""
    k = M(); P = octo(3.7, 8, PI / 8)
    for i, (x, y) in enumerate(P):
        k.box((x, y, .16), (.32, .32, .32), "RailGreen"); k.box((x, y, 1.5), (.19, .19, 2.8), "RailWhite"); k.box((x, y, 2.62), (.27, .27, .09), "RailGreen"); q = P[(i + 1) % 8]; a, b = Vector((x, y, 0)), Vector((*q, 0)); d = (b - a).normalized(); R = Matrix.Rotation(math.atan2(d.y, d.x), 3, 'Z'); L = (b - a).length; c = (a + b) / 2
        k.box(c + UP * 2.98, (L + .1, .22, .2), "RailWhite", R); frieze(k, a + d * .10 + UP * 2.88, b - d * .10 + UP * 2.88, .56, VALANCE, "CutWhite", step=.66); [cutout(k, p + e * d * .37 + UP * 2.62, d * e, UP, .55, .55, BRACKET, "CutGreen") for p, e in ((a, 1), (b, -1))]
        if i != 5:
            frieze(k, a + d * .10 + UP * .92, b - d * .10 + UP * .92, .80, BALUSTER, "CutWhite", step=.80); k.box(c + UP * .95, (L - .16, .13, .07), "RailGreen", R); k.box(c + UP * .10, (L - .16, .09, .08), "RailGreen", R); m = c * .86
            [k.box(m + UP * .46 + R @ Vector((0, g * .12, 0)), (L * .82, .10, .045), "Bench", R) for g in (-1, 0, 1)]; [k.box(m + R @ Vector((g * L * .32, 0, .22)), (.08, .34, .43), "RailGreen", R) for g in (1, -1)]; [k.box(c * .915 + R @ Vector((g * L * .32, 0, .66)), (.07, .05, .46), "RailGreen", R) for g in (1, -1)]; [k.box(c * .925 + UP * z, (L * .84, .035, .09), "Bench", R) for z in (.66, .82)]
        if i in (1, 2, 6): cutout(k, a * 1.045 + UP * 1.45, Vector((-a.y, a.x, 0)), UP, 1.15, 2.9, CLIMB); cutout(k, a * 1.02 + UP * 1.45, a, UP, .9, 2.6, CLIMB)
        if i in (1, 6): frieze(k, a * 1.06 + UP * 3.1, b * 1.06 + UP * 3.1, 1.15, VINE, "CutOwn", step=1.2)
    slab(k, octo(4.75, 8, PI / 8), 1.5, "Shake", (0, 0, 3.08), .50); slab(k, octo(2.05, 8, PI / 8), .5, "RailWhite", (0, 0, 4.58), .98); slab(k, octo(2.7, 8, PI / 8), 2.0, "ShakeMoss", (0, 0, 5.08), .07)
    for rr, z, h in ((4.75, 3.08, .30), (2.7, 5.08, .26)):
        O_ = octo(rr, 8, PI / 8); k.face([(x, y, z) for x, y in reversed(O_)], "PaleWood", [(x, y) for x, y in reversed(O_)]); [frieze(k, (*O_[i], z + .02), (*O_[(i + 1) % 8], z + .02), h, BARGE, "CutWhite", step=h * 1.4) for i in range(8)]
    [k.box((x * .62, y * .62, 3.03), (3.7, .10, .10), "RailWhite", Matrix.Rotation(math.atan2(y, x), 3, 'Z')) for x, y in P]
    k.tube((0, 0, 7.0), (0, 0, 7.25), .16, .10, "Patina", 8); k.tube((0, 0, 7.25), (0, 0, 8.1), .05, .015, "Gold", 6); k.box((.16, 0, 7.86), (.46, .02, .20), "Gold"); k.tube((0, 0, 2.62), (0, 0, 3.02), .02, .02, "Iron", 5); k.tube((0, 0, 2.97), (0, 0, 3.10), .56, .56, "RailGreen", 8); k.tube((0, 0, 1.92), (0, 0, 2.52), .30, .24, "Lit", 8); k.tube((0, 0, 2.52), (0, 0, 2.68), .36, .08, "Patina", 8); k.tube((0, 0, 1.84), (0, 0, 1.92), .20, .32, "Patina", 8)
    [hung(k, (x * .8, y * .8, 2.99), 2.12, .85, 1 + i % 3) for i, (x, y) in enumerate(P[::2])]
    return k.done("Pavilion")
def festoon(corners, seed=1):
    """Tall posts with ropes of little lanterns between them."""
    k = M(); r = random.Random(seed)
    for x, y in corners: k.box((x, y, 1.8), (.14, .14, 3.6), "PostWood")
    for i in range(len(corners)):
        a, b = Vector((*corners[i], 3.5)), Vector((*corners[(i + 1) % len(corners)], 3.5)); n = max(6, round((b - a).length / .9)); at = lambda t: a.lerp(b, t) - UP * .8 * (1 - (2 * t - 1) ** 2)
        for j in range(n):
            k.tube(at(j / n), at((j + 1) / n), .014, .014, "Rope", 4)
            if j and j % 2 == 0: p = at(j / n); e = paper(k, p - UP * .34, .26, .13, (i + j // 2) % 2); k.tube(e, p, .008, .008, "Iron", 5); k.tube(p - UP * .022, p + UP * .022, .022, .022, "Rope", 6)
    for i0, i1 in ((0, 1), (2, 3)):      # flags along the two long sides of the market
        a, b = Vector((*corners[i0], 3.3)), Vector((*corners[i1], 3.3)); n = 8; [cutout(k, a.lerp(b, (i + .5) / n) - UP * (.55 + .5 * (1 - (2 * (i + .5) / n - 1) ** 2)), b - a, UP, (b - a).length / n, 1.6, FLAGS) for i in range(n)]
    return k.done("Festoon")

def stillmere(LAKEZ, PLAN, h, home, wet):
    """Builds everything people made. home() is villages.py's own. Gives back the camera views."""
    P = PLAN["stillmere"]; O = Vector((*P["pier"], P["deck"])); th = P["turn"]; Rz = Matrix.Rotation(th, 3, 'Z'); at = lambda u, v, z=0: O + Rz @ Vector((u, v, z)); V0 = -P["reach"]; put = lambda me, u, v, t=0, z=0: stand(me, at(u, v, z), th + t)
    # ---- Boardwalks ----
    H_, V_ = 8.0, 6.0; E, WEST, N = 46.0, -27.0, 33.0; k = M(); planks(k, -W, W, V0 - 2.2, -V_, "v"); [rail(k, (s * (W - .06), V0 + 1.5), (s * (W - .06), -V_ - .1)) for s in (1, -1)]; put(k.done("Boardwalk"), 0, 0)
    k = M(); planks(k, -H_, H_, -V_, V_, "u"); q = .08      # the market pier: rails with gaps for the boats, and steps into the water
    for a, b in (((-H_ + q, -V_ + q), (-W - .2, -V_ + q)), ((W + .2, -V_ + q), (3.8, -V_ + q)), ((6.2, -V_ + q), (H_ - q, -V_ + q)), ((-H_ + q, -V_ + q), (-H_ + q, -W - .2)), ((-H_ + q, W + .2), (-H_ + q, V_ - q)), ((H_ - q, -V_ + q), (H_ - q, -W - .2)), ((H_ - q, W + .2), (H_ - q, V_ - q)), ((-H_ + q, V_ - q), (-5.2, V_ - q)), ((-3.2, V_ - q), (-W - .2, V_ - q)), ((W + .2, V_ - q), (H_ - q, V_ - q))): rail(k, a, b)
    [k.box((5, -V_ - .17 - i * .34, -.06 - (i + 1) * .22), (2.2, .36, .12), "PaleWood" if i % 3 == 0 else "DeckWood") for i in range(11)]; [k.box((5 + s * 1.05, -V_ - 1.9, -1.42), (.12, 4.5, .24), "PostWood", Matrix.Rotation(math.atan2(.22, .34), 3, 'X')) for s in (1, -1)]
    put(k.done("Boardwalk"), 0, 0)
    east, west, north = [(14, 1), (23.2, 1), (32.4, 1), (41.4, 1), (14.4, -1), (23.6, -1)], [(-13.6, 1), (-22.6, 1), (-13.9, -1), (-22.7, -1)], [(17.4, -1), (26.6, -1), (17.7, 1), (26.7, 1)]
    def arm(a0, a1, along, houses, end):
        """One arm, with rails only where no house stands against it."""
        k = M(); planks(k, *((a0, a1, -W, W) if along == "u" else (-W, W, a0, a1)), along)
        for s in (1, -1):
            taken = sorted((c - 3.75, c + 3.75) for c, side in houses if side == s); x = a0 + .2
            for c, d in taken + [(a1, a1)]:
                if c - x > .8: p, q = ((x, s * (W - .06)), (c - .05, s * (W - .06))); rail(k, *((p, q) if along == "u" else (p[::-1], q[::-1])))
                x = d + .05
        if end is not None: e = end; rail(k, *(((e, -W + .06), (e, W - .06)) if along == "u" else ((-W + .06, e), (W - .06, e))))
        put(k.done("Boardwalk"), 0, 0)
    arm(H_, E, "u", east, E - .06); arm(WEST, -H_, "u", west, WEST + .06); arm(V_, N, "v", north, None)
    k = M(); planks(k, -4.6, 4.6, N, N + 9.2, "v"); e = .08; [rail(k, a, b) for a, b in (((-4.6 + e, N + e), (-W - .2, N + e)), ((W + .2, N + e), (4.6 - e, N + e)), ((-4.6 + e, N + e), (-4.6 + e, N + 9.2 - e)), ((4.6 - e, N + e), (4.6 - e, N + 9.2 - e)), ((-4.6 + e, N + 9.2 - e), (4.6 - e, N + 9.2 - e)))]; put(k.done("Boardwalk"), 0, 0); put(pavilion(), 0, N + 4.6)
    # ---- Homes: on posts along the arms, and log houses on the shore ----
    STYLES = ("stilt", "stiltB", "stiltC"); i = 0; g = W + 1.62
    for c, s in east + west: home(at(c, s * g), th + (0 if s > 0 else PI), STYLES[i % 3], 5.6, 7.4, LAKEZ); i += 1
    for c, s in north: home(at(s * g, c), th - s * PI / 2, STYLES[i % 3], 5.6, 7.4, LAKEZ); i += 1
    for x, y, z, t in P["homes"]: home((x, y, z - .02), t, "log", 6, 7.4)
    # ---- Life on the pier ----
    put(ST[1], -5.4, 3.6, 0); put(ST[0], 5.2, 3.4, 0); CF = [cafe("ClothTeal"), cafe("ClothRed")]; put(CF[0], -4.9, -3.3, .4); put(CF[1], 1.9 + .6, -2.9, 1.2); put(festoon(((-7.2, -5.2), (7.2, -5.2), (7.2, 5.2), (-7.2, 5.2))), 0, 0); put(heap(71, ("crate", "barrel", "crate")), 7.0, -3.6, PI / 2)
    LP = crook(); [put(LP, u, v) for u, v in ((-1.05, V0 + 3), (1.05, V0 / 2 - 3), (18.6, 1.05), (27.8, -1.05), (36.9, 1.05), (45.4, -1.05), (-18.2, 1.05), (-26.4, -1.05), (-1.05, 12.2), (1.05, 22.2), (-1.05, 31.6))]
    for j, u, v, t in ((3, -4.2, 8.3, PI / 2), (4, 3.4, -11.6, .2), (0, 38.6, -4.2, PI / 2), (3, 31.6, -3.4, PI / 2 + .1), (4, 7.6, 37.4, .15), (2, -9.2, 38.0, .5), (1, 30, 27, .9)): b = at(u, v); stand(B_[j], (b.x, b.y, LAKEZ + .02), th + t)
    # ---- The lake's edge: lily pads and reeds ----
    LILY = M(); random.seed(3)
    for n in range(9): a = random.uniform(0, 6.28); r_ = random.uniform(0, 1.5); s = random.uniform(.18, .34); c = Vector((math.cos(a) * r_, math.sin(a) * r_, .035)); LILY.face([c + Vector((math.cos(a + .3 + j * .66) * s, math.sin(a + .3 + j * .66) * s, 0)) for j in range(9)], "Bush", [(0, 0)] * 9); LILY.tube(c, c + UP * .10, .05, .10, "PetalA", 6) if n % 3 == 0 else None
    LILY = LILY.done("Lily"); RD = [reeds(i) for i in range(3)]; r = random.Random(9); n = m = tries = 0
    def free(x, y, pad):      # clear of boardwalks, houses and boats
        q = Rz.transposed() @ (Vector((x, y, 0)) - Vector((O.x, O.y, 0))); u, v = q.x, q.y; return not (abs(u) < W + pad and V0 - 4 < v < N + 12 or WEST - 1 - pad < u < E + 1 + pad and abs(v) < 13 + pad or abs(u) < 14 + pad and 12 < v < 32 + pad or abs(u) < 11 + pad and N - 3 < v < N + 10 + pad)
    while (n < 60 or m < 46) and tries < 60000:
        tries += 1; x, y = r.uniform(-20, 100), r.uniform(-8, 104); d = LAKEZ - h(x, y)
        if not wet(x, y) or not free(x, y, 1.2) or math.hypot(x - 45, y - 13) < 13: continue      # and nothing where the river leaves
        if m < 46 and .15 < d < .75: stand(RD[m % 3], (x, y, h(x, y) + .1), x, r.uniform(.8, 1.15)); m += 1
        elif n < 60 and .8 < d < 5: stand(LILY, (x, y, LAKEZ), x, r.uniform(.8, 1.5)); n += 1
    print("STILLMERE houses", i, "+", len(P["homes"]), "reeds", m, "lilies", n)
    v = lambda u, w, z: tuple(at(u, w, z)); return {"front": (v(-30, -30, 5), v(6, 4, 3), 26), "pier": (v(0, -20, 1.7), v(0, 6, 2.4), 24), "above": (v(-50, -60, 48), v(6, 6, 0), 28)}
