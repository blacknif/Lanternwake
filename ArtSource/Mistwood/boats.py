# Lanternwake - Mistwood/boats.py
# Our northern boats: overlapping planks nailed edge to edge (clinker), a keel and two curved stems in one sweep, ribs, seats
# and oars inside. Every job has its own wood: painted hull, tarred inside, varnished trim, pine floor, white cabin.
# y = along the boat (stern at -y), z 0 = the water.
from anikit import *
for n, t, s, c in (("Foul", "Hull", 1.5, "7e3f35"), ("FoulB", "Hull", 1.5, "3d4750"), ("BoatTar", "Tarred", 1.2, "f2cda4"), ("BoatPine", "Pine", 1.4, "f0dcc0"), ("Trim2", "Varnish", 1.1, "e2cfc2"), ("Spar", "Varnish", 1.3, "f6e4cc"), ("CabinWall", "Boards", 1.5, "f4efe2"), ("Canvas", "Cloth", 1.0, "cfc6ae"), ("SailTan", "Cloth", 1.0, "d8a878"), ("SailCream", "Cloth", 1.0, "f3ead6"), ("BuoyRed", "Chalk", 1.2, "d0584c"), ("BuoyWhite", "Chalk", 1.2, "f7f3ea"), ("Brass", "Smooth", 2, "d9ac58")): paint(n, t, s, c)
GRAINY.extend(("BoatTar", "BoatPine", "Trim2", "Spar"))

def quad(k, pts, mat, uv, out):
    """A face that looks towards `out`, whichever way its corners were listed."""
    p = [Vector(q) for q in pts]; n = (p[1] - p[0]).cross(p[2] - p[0]) + (p[2] - p[0]).cross(p[-1] - p[0]); f = n.dot(Vector(out)) > 0; k.face(p if f else p[::-1], mat, list(uv) if f else list(uv)[::-1])
def sweep(k, P, A, B, w, h, mat, u=0.0):
    """A squared beam that follows a bent line. P = the line, A and B = its sideways and upward directions at each point."""
    k.n += 1; k.hold += 1; run = u; E = lambda i, a, b: Vector(P[i]) + Vector(A[i]) * a * (w[i] if isinstance(w, list) else w) / 2 + Vector(B[i]) * b * (h[i] if isinstance(h, list) else h) / 2; o = (k.n * .618) % 1 * 3
    for i in range(len(P) - 1):
        l = (Vector(P[i + 1]) - Vector(P[i])).length
        for (a0, b0), (a1, b1) in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            q = (E(i, a0, b0) - E(i, a1, b1)).length; quad(k, [E(i, a0, b0), E(i, a1, b1), E(i + 1, a1, b1), E(i + 1, a0, b0)], mat, [(o, run), (o + q, run), (o + q, run + l), (o, run + l)], Vector(A[i]) * (a0 + a1) + Vector(B[i]) * (b0 + b1))
        run += l
    for i, s_ in ((0, -1), (len(P) - 1, 1)): j = 1 if i == 0 else i - 1; quad(k, [E(i, a, b) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], mat, [(0, 0), (.1, 0), (.1, .1), (0, .1)], Vector(P[i]) - Vector(P[j]))
    k.hold -= 1
def coil(k, x, y, z, r, turns=3, mat="Rope", th=.022):
    for j in range(turns):
        q = r - j * th * 1.9; [k.tube((x + math.cos(i * .5236) * q, y + math.sin(i * .5236) * q, z + th), (x + math.cos((i + 1) * .5236) * q, y + math.sin((i + 1) * .5236) * q, z + th), th, th, mat, 5) for i in range(12)]
def ringbuoy(k, c, R, r=.30, th=.055):
    """A lifebuoy, white with red bands. R turns it (flat side along its own y)."""
    c = Vector(c); at = lambda i: c + R @ Vector((math.cos(i * .3927) * r, 0, math.sin(i * .3927) * r)); [k.tube(at(i), at(i + 1), th, th, "BuoyRed" if i % 4 == 0 else "BuoyWhite", 7) for i in range(16)]

def boat(seed, hull, L=7.5, mast=True):
    r = random.Random(seed); k = M(); N_ = 17; T = [-1 + 2 * i / (N_ - 1) for i in range(N_)]; S_ = 6; big = L > 5.5; deep = .62 if big else .40; foul = "FoulB" if hull in ("HullR", "HullY") else "Foul"
    wd = lambda t: L * .172 * max(0, 1 - abs(t) ** 2.5) ** .72; gun = lambda t: (.80 if big else .58) + (.50 if big else .30) * abs(t) ** 2.3; keel = lambda t: -deep + (deep + .10) * abs(t) ** 5
    f = lambda s: 1 - (1 - s) ** 2.3; g = lambda s: s ** 1.35; reach = lambda s: L / 2 * (.80 + .20 * s ** .7)
    def P(t, s, sd, out=0.0):      # a spot on the skin: s 0 = the keel, 1 = the top edge
        x = max(.035, wd(t) * f(s)) if s > 0 else .035; return Vector((sd * (x + out), t * reach(s), keel(t) + (gun(t) - keel(t)) * g(s)))
    U = lambda j, q: -((S_ - 1 - j) + 1 - q) / 7 * 1.5
    k.hold += 1; k.n += 1
    for sd in (1, -1):
        for j in range(S_):
            s0, s1 = j / S_, (j + 1) / S_; m = foul if j < (3 if big else 2) else hull if j < S_ - 1 else ("White" if seed % 2 else "Trim2"); lap = .028
            for a, b in zip(T, T[1:]):
                p = [P(a, s0, sd, lap if j else 0), P(b, s0, sd, lap if j else 0), P(b, s1, sd), P(a, s1, sd)]; ya, yb = a * L / 2, b * L / 2; quad(k, p, m, [(ya, U(j, 0)), (yb, U(j, 0)), (yb, U(j, 1)), (ya, U(j, 1))], (sd, 0, -.4))
                if j: quad(k, [P(a, s0, sd), P(b, s0, sd), P(b, s0, sd, lap), P(a, s0, sd, lap)], m, [(ya, 0), (yb, 0), (yb, .03), (ya, .03)], (0, 0, -1))      # the lower edge of each plank stands proud of the one below
        inn = lambda t, s: P(t, s, sd, -min(.045, wd(t) * f(s) * .5) if s else 0)
        for j in range(1, S_):
            s0, s1 = j / S_, (j + 1) / S_; [quad(k, [inn(a, s0), inn(b, s0), inn(b, s1), inn(a, s1)], "BoatTar", [(s0 * 1.4, a * L / 2), (s0 * 1.4, b * L / 2), (s1 * 1.4 - .01, b * L / 2), (s1 * 1.4 - .01, a * L / 2)], (-sd, 0, .4)) for a, b in zip(T, T[1:])]
    k.hold -= 1
    # keel and stems, one curve from the top of the stern to the top of the bow
    line = [Vector((0, -reach(1) - .02, gun(1) + .34))] + [P(-1, s, 1) for s in (1, .8, .6, .4, .2)] + [Vector((0, t * reach(0), keel(t))) for t in T] + [P(1, s, 1) for s in (.2, .4, .6, .8, 1)] + [Vector((0, reach(1) + .02, gun(1) + .34))]
    for p in line: p.x = 0
    q = [(line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized() for i in range(len(line))]; dn = [Vector((0, d.z, -d.y)) for d in q]; sweep(k, [p + n * .035 for p, n in zip(line, dn)], [Vector((1, 0, 0))] * len(line), dn, .10, .17, "PostWood")
    for g_ in (1, -1): y = g_ * (reach(1) + .02); k.box((0, y, gun(1) + .37), (.13, .22, .05), "Trim2")
    # gunwale and rubbing strip
    for sd in (1, -1):
        TT = [t * .985 for t in T]; side = [Vector((sd, 0, 0))] * N_; up_ = [UP] * N_; sweep(k, [P(t, 1, sd, .005) + UP * .02 for t in TT], side, up_, .13 if big else .10, .055, "Trim2"); sweep(k, [P(t, (S_ - 1) / S_, sd, .040) for t in TT], side, up_, .035, .05, "Spar") if big else None
    floor = .36 if big else .20; IN = lambda y, z, m_=.07: max(.03, next((wd(y / (L / 2) / .97) * f(s) for s in [i / 24 for i in range(25)] if keel(y / (L / 2)) + (gun(y / (L / 2)) - keel(y / (L / 2))) * g(s) >= z), wd(y / (L / 2))) - m_)
    n = 7 if big else 5; half = [L / 2 * .80 - .05]; w_ = 2 * IN(0, floor) / n      # floor boards run the length of the boat and end where the hull narrows
    for i in range(n):
        x = (i - (n - 1) / 2) * w_; y = half[0]
        while y > .3 and IN(y, floor) < abs(x) + w_ / 2: y -= .06
        k.box((x, 0, floor - .025), (w_ - .018, 2 * y, .05), "BoatPine"); k.box((x, 0, floor - .062), (w_ + .002, 2 * y - .06, .02), "PostWood")      # dark wood under the gaps, or the water would show through
    ribs = [y for y in np.arange(-L * .37, L * .371, .74 if big else .62)]
    for y in ribs:
        t = y / (L / 2 * .93)
        for sd in (1, -1): q = [P(t, s, sd, -.075) for s in (.45, .62, .8, .97)]; q = [p for p in q if p.z > floor - .2]; [k.tube(a, b, .034, .034, "PostWood", 4) for a, b in zip(q, q[1:])]
    def thwart(y, d=.30): z = floor + (.36 if big else .27); w = 2 * IN(y, z, .09); k.box((0, y, z), (w, d, .05), "Trim2"); k.box((0, y, (z + floor) / 2 - .02), (.09, .07, z - floor - .05), "PostWood"); return z
    if mast:
        yc = -L * .17; cw, cl = min(L * .20, 2 * IN(yc + L * .13, floor + .3) - .5), L * .26; z0 = floor; H_ = 1.02      # the cabin: white boards, varnished corners, round windows, canvas roof
        k.box((0, yc, z0 + H_ / 2), (cw, cl, H_), "CabinWall"); [k.box((sx * cw / 2, yc + sy * cl / 2, z0 + H_ / 2), (.075, .075, H_ + .02), "Trim2") for sx in (1, -1) for sy in (1, -1)]; [k.box((sx * (cw / 2 + .012), yc, z0 + .06), (.05, cl - .08, .12), "Trim2") for sx in (1, -1)]
        for i in range(5): a = -.5 + i * .25; k.box((a * cw * 1.02, yc, z0 + H_ + .10 - .30 * a * a), (cw * .262, cl + .30, .05), "Canvas", Matrix.Rotation(a * .62, 3, 'Y'))
        [k.box((sx * (cw / 2 + .055), yc, z0 + H_ + .035), (.045, cl + .32, .075), "Trim2") for sx in (1, -1)]; [k.box((0, yc + sy * (cl / 2 + .155), z0 + H_ + .055), (cw + .12, .045, .075), "Trim2") for sy in (1, -1)]
        for sx in (1, -1):
            for sy in (-.24, .24):
                c = Vector((sx * (cw / 2 + .02), yc + sy * cl, z0 + H_ * .62)); k.tube(c - Vector((sx * .02, 0, 0)), c + Vector((sx * .022, 0, 0)), .17, .165, "Brass", 14); k.tube(c, c + Vector((sx * .030, 0, 0)), .125, .125, "Glass", 14)
        k.box((0, yc - cl / 2 - .02, z0 + .46), (.56, .05, .90), "Trim2"); k.box((0, yc - cl / 2 - .045, z0 + .46), (.42, .03, .76), "BoatPine"); k.box((.15, yc - cl / 2 - .075, z0 + .46), (.04, .04, .10), "Brass"); ringbuoy(k, (cw / 2 + .09, yc, z0 + .30), Matrix.Rotation(PI_ / 2, 3, 'Z'), .19, .038); k.tube((0, yc, z0 + H_ + .12), (0, yc, z0 + H_ + .30), .05, .05, "Brass", 8); k.tube((0, yc, z0 + H_ + .28), (0, yc, z0 + H_ + .34), .085, .05, "Brass", 8)
        ym, top = L * .12, L * .95; k.tube((0, ym, floor - .02), (0, ym, top), .10, .055, "Spar", 10); k.tube((0, ym, floor), (0, ym, floor + .12), .17, .15, "Trim2", 10); [k.tube((0, ym, z), (0, ym, z + .05), .112 - z * .005, .112 - z * .005, "Iron", 10) for z in (1.5, top - .35)]; k.tube((0, ym, top), (0, ym, top + .07), .07, .02, "Brass", 8)
        b0, b1 = Vector((0, ym - .10, 1.86)), Vector((0, -L * .37, 2.06)); k.tube(b0, b1, .055, .045, "Spar", 8); m = "SailTan" if seed % 2 else "SailCream"; n = 13      # the sail, rolled on its boom and tied down
        R_ = [(.09 + .085 * math.sin(PI_ * (.12 + .80 * i / n)) ** .7) * (.86 if i % 3 == 0 else 1.05) for i in range(n + 1)]
        for i in range(n): a, b = b0.lerp(b1, .04 + .92 * i / n) + UP * .13, b0.lerp(b1, .04 + .92 * (i + 1) / n) + UP * .13; k.tube(a, b, R_[i], R_[i + 1], m, 10); k.tube(a - UP * .03 - Vector((0, .02, 0)), a - UP * .03 + Vector((0, .02, 0)), R_[i] + .035, R_[i] + .035, "Rope", 10) if i % 3 == 0 and i else None
        for q in ((0, L * .485, gun(1) - .02), (IN(-.1, .8), -.1, gun(0)), (-IN(-.1, .8), -.1, gun(0)), (0, -L * .485, gun(1) - .02)): k.tube((0, ym, top - .22), q, .013, .013, "Rope", 5); k.box((q[0], q[1], q[2] + .06), (.05, .05, .12), "Iron")
        k.tube(b1 + UP * .02, (0, -L * .45, gun(.9) + .05), .011, .011, "Rope", 4); k.face([(0, ym, top - .05), (0, ym - .34, top - .15), (0, ym - .85, top - .20), (0, ym, top - .42)], "ClothRed", [(0, 0), (.3, 0), (.8, .1), (0, .4)]); k.face([(.004, ym, top - .42), (.004, ym - .85, top - .20), (.004, ym - .34, top - .15), (.004, ym, top - .05)], "ClothRed", [(0, .4), (.8, .1), (.3, 0), (0, 0)])
        thwart(L * .30, .34); coil(k, .32, L * .20, floor, .20, 4); s = thwart(-L * .36, .30); k.box((-.34, L * .215, floor + .16), (.40, .46, .30), "BoatPine"); [k.box((-.34, L * .215 + g_ * .20, floor + .16), (.43, .05, .33), "Trim2") for g_ in (1, -1)]
        cutout(k, (IN(L * .05, .8) + .16, L * .045, gun(0) - .20), (0, 1, 0), (.10, 0, 1), .95, .62, 5, "CutOwn"); [k.tube((sd * (wd(y / (L / 2)) + .10), y, gun(0) - .42), (sd * (wd(y / (L / 2)) + .10), y, gun(0) - .10), .065, .065, "Rope", 8) for sd in (1, -1) for y in (-L * .22, L * .20)]      # a net drying over the side, and fenders
        # rudder and tiller
        rp = [p + n * .27 for p, n in zip(line[2:9], dn[2:9])]; sweep(k, rp, [Vector((1, 0, 0))] * 7, dn[2:9], .055, [.24, .28, .32, .34, .36, .34, .26], "PostWood")      # the rudder follows the curve of the stern post, so it stays on it under water too
        ys = rp[0].y; k.tube((0, ys, rp[0].z - .05), (0, ys, gun(1) + .10), .035, .035, "PostWood", 7); k.tube((0, ys, gun(1) + .08), (0, -L * .33, gun(1) + .06), .028, .022, "Trim2", 7); [k.box(line[q] + dn[q] * .16, (.085, .30, .05), "Iron", Matrix.Rotation(math.atan2(dn[q].z, dn[q].y), 3, 'X')) for q in (3, 5)]
    else:
        zs = [thwart(y, .25) for y in (-L * .25, L * .02, L * .27)]
        for sd in (1, -1):      # rowlocks and oars, the oars laid over the seats
            y = L * .13; t = y / (L / 2); x = wd(t); k.box((sd * x, y, gun(t) + .06), (.07, .34, .045), "PostWood"); [k.tube((sd * x, y + e, gun(t) + .07), (sd * x, y + e, gun(t) + .22), .022, .018, "Iron", 6) for e in (-.07, .07)]
            a, b = Vector((sd * .20, -L * .34, zs[0] + .06)), Vector((sd * .13, L * .36, zs[0] + .10)); k.tube(a, b, .024, .028, "Spar", 7); d = (b - a).normalized(); c = a.lerp(b, .90); k.box(c + UP * .012, (.13, L * .17, .022), "BuoyRed" if seed % 2 else "BuoyWhite", Matrix.Rotation(math.atan2(-d.x, d.y), 3, 'Z'))
        coil(k, .0, L * .345, floor + .0, .11, 3, th=.016); k.tube((.05, -L * .12, floor), (.05, -L * .12, floor + .22), .10, .125, "Trim2", 10); k.tube((.05, -L * .12, floor + .05), (.05, -L * .12, floor + .075), .115, .117, "Iron", 10)
    return k.done("Boat")
