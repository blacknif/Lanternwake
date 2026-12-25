# Lanternwake - Mistwood/landkit.py
# Shared outdoor pieces for every village: water, boats, docks, stalls, café tables, fences and heaps of props.
from anikit import *
from rooms import Room
from furniture import cafe_set
PI = PI_
paint("Patina", "TilesGrey", 2.2, "8fd0b8"); paint("Gold", "Smooth", 2, "f0c65a"); paint("Hull", "Wood", 2, "5583b0"); paint("HullR", "Wood", 2, "c8584c"); paint("HullG", "Wood", 2, "4f8f72"); paint("HullY", "Wood", 2, "e2b04e"); paint("ChurchBrick", "Footing", 1.5, "f09a7a")
from boats import boat, coil, ringbuoy, sweep      # after the hull colours above
water()
B_ = [boat(1, "Hull"), boat(2, "HullR", 8.5), boat(3, "HullG", 7), boat(4, "HullY", 5, False), boat(5, "Hull", 4.6, False), boat(6, "HullR", 9.5)]
def striped(k, x, y, z, a, b, m1="AwnA", m2="AwnB"): [k.box((x + (i - 2.5) * a / 6, y, z), (a / 6, b, .06), m2 if i % 2 else m1, Matrix.Rotation(.24, 3, 'X')) or k.box((x + (i - 2.5) * a / 6, y - b / 2 * .97, z - b * .12 - .10), (a / 6, .04, .24), m2 if i % 2 else m1) for i in range(6)]
def stall(seed, m2, load):
    random.seed(seed); k = M(); k.box((0, 0, .5), (2.8, 1.1, .9), "PaleWood"); k.box((0, 0, .98), (3.0, 1.3, .08), "DeckWood"); [k.box((x * 1.4, y * .7, 1.25), (.09, .09, 2.5), "PostWood") for x in (1, -1) for y in (1, -1)]; striped(k, 0, -.05, 2.6, 3.3, 2.1, "AwnA", m2)
    for i in range(5):
        x = -1.15 + i * .575; k.box((x, -.1, 1.10), (.5, .85, .16), "PostWood")
        for _ in range(14): p_ = Vector((x + random.uniform(-.18, .18), -.1 + random.uniform(-.34, .34), 1.20)); k.tube(p_, p_ + UP * .10, .075, .045, load[i % len(load)], 7)
    return k.done("Stall")
ST = [stall(1, "AwnB", ("ClothRed", "ClothGold", "ClothGreen")), stall(2, "ClothTeal", ("Fish", "Linen", "JarA")), stall(3, "ClothGold", ("Crust", "Bread", "ClothPink")), stall(4, "ClothGreen", ("PetalA", "PetalB", "Bush"))]
def cafe(m):
    """A cafe table with its parasol, three folding chairs and what is left of somebody's coffee."""
    k = M(); cafe_set(k, m, dict(ClothRed="PaintWhite", ClothTeal="PaintButter").get(m, "PaintSage"))
    return k.done("Cafe")
def dock():      # one 6 m length along y; 0 = the water
    k = M(); [k.box((random.uniform(-.04, .04), -2.75 + i * .5, 1.14), (2.9, .47, .12), "DeckWood") for i in range(12)]; [k.box((s_ * 1.02, 0, 1.03), (.15, 5.96, .12), "PostWood") for s_ in (1, -1)]
    for y in (-2.4, 2.4): [pile(k, s_ * 1.35, y, 1.75, -6.5, 0, rope=s_ * y > 0) for s_ in (1, -1)]; k.box((0, y, .98), (2.9, .2, .2), "PostWood")
    return k.done("Dock")
def heap(seed, kinds):
    """A little pile of barrels, crates and pots that makes a doorstep look lived in."""
    k = M(); s = Room(k, leaf, (0, 0, 0), 2, 2, 3, 9, seed)
    for i, n in enumerate(kinds):
        s.at((i - (len(kinds) - 1) / 2) * .72, s.r.uniform(-.15, .15), s.r.uniform(-20, 20))
        s.barrel() if n == "barrel" else s.crate(s.pick("Fish", "ClothRed", "ClothGreen", "Crust")) if n == "crate" else s.plant(s.r.uniform(.9, 1.3), s.pick("PetalA", "PetalB")) if n == "plant" else s.bench(1.5)
    return k.done("Heap")
def billet(k, x0, x1, c, r, a0, a1, cell):
    """A piece of firewood split out of a round log: bark on its back, pale split faces, a cut end. a0 to a1 = which part of the log."""
    n = max(2, round((a1 - a0) / .5)); m = (a0 + a1) / 2; c = Vector((0, c[0] + math.cos(m) * .012, c[1] + math.sin(m) * .012)); A = [a0 + (a1 - a0) * i / n for i in range(n + 1)]; P = lambda x, a, q=r: Vector((x, c.y + math.cos(a) * q, c.z + math.sin(a) * q)); L = x1 - x0; u = k.n * .37; w = (a1 - a0) * r / n
    def make():
        [k.face([P(x0, a), P(x1, a), P(x1, b), P(x0, b)], "LogBark", [(u + i * w, u), (u + i * w, u + L), (u + i * w + w, u + L), (u + i * w + w, u)]) for i, (a, b) in enumerate(zip(A, A[1:]))]
        for a, g in ((A[0], 1), (A[-1], -1)): k.face([P(x0, a, 0), P(x1, a, 0), P(x1, a), P(x0, a)][::g], "SplitWood", [(u, u), (u, u + L), (u + r, u + L), (u + r, u)][::g])
        x, y = cell % 4 * .25 + .125, cell // 4 * .25 + .125; uv = lambda a, q: (x + .1185 * math.cos(a) * q, y + .1185 * math.sin(a) * q)
        for e, g in ((x0, -1), (x1, 1)): k.face([P(e, 0, 0)] + [P(e, a) for a in A][::1] if g > 0 else ([P(e, 0, 0)] + [P(e, a) for a in A])[::-1], "Sawn", ([uv(0, 0)] + [uv(a, 1) for a in A])[::g])
    k.one(make, "LogBark")
def lash(k, discs, at, along, r=.020, turns=2):
    """Rope pulled tight round a pile of logs, with a knot and two loose ends. discs = (across, up, radius) of each log; at = where along the logs."""
    P = [(a + math.cos(t) * (q + r * .8), max(z + math.sin(t) * (q + r * .8), .03)) for a, z, q in discs for t in (i * 6.2832 / 16 for i in range(16))]; P = sorted(set((round(a, 4), round(b, 4)) for a, b in P)); H_ = []
    for S_ in (P, P[::-1]):      # the outline the rope takes
        h_ = []
        for p in S_:
            while len(h_) > 1 and (h_[-1][0] - h_[-2][0]) * (p[1] - h_[-2][1]) - (h_[-1][1] - h_[-2][1]) * (p[0] - h_[-2][0]) <= 1e-9: h_.pop()
            h_.append(p)
        H_ += h_[:-1]
    V_ = lambda p, o=0.0: Vector((p[0], at + o, p[1])) if along == "y" else Vector((at + o, p[0], p[1]))
    for j in range(turns): o = (j - (turns - 1) / 2) * r * 2.3; [k.tube(V_(a, o), V_(b, o), r, r, "Rope", 6) for a, b in zip(H_, H_[1:] + H_[:1]) if a[1] > .05 or b[1] > .05]
    top = max(H_, key=lambda p: p[1] + p[0] * .55); out = Vector((.75, 0, .65)) if along == "y" else Vector((0, .75, .65)); c = V_(top) + out * r * .6; side = Vector((0, 1, 0)) if along == "y" else Vector((1, 0, 0))
    k.tube(c - side * r * 2.6, c + side * r * 2.6, r * 1.9, r * 1.9, "Rope", 8); [k.tube(c + side * g * r * 2.2, c + side * g * r * 5 + out * .02 - UP * .05, r * .9, r * .9, "Rope", 6) or k.tube(c + side * g * r * 5 + out * .02 - UP * .05, c + side * g * r * 6 + out * .03 - UP * .20, r * .9, r * .6, "Rope", 6) for g in (1, -1)]
paint("SplitWood", "Pine", 1.1, "ddc096"); paint("PileDark", "LogBark", 1.2, "5a463e"); GRAINY.append("SplitWood")
def woodpile():
    """Firewood as people really stack it: whole rounds round the outside, where the rope lies, and split pieces inside, point up or point down,
    each its own; between four posts on two rails."""
    r = random.Random(31); k = M(); D = []
    for i in range(5):
        for j in range(7 - i % 2):
            y, z = -.9 + j * .3 + (.15 if i % 2 else 0), .24 + i * .262; q = r.uniform(.132, .148); e = r.uniform(-.035, .035); x0, x1 = -.55 + e, .55 + e; D.append((y, z, q)); t = r.uniform(0, 6.28); cell = r.randrange(16); kind = r.random()
            if kind < .30 or i in (0, 4) or j in (0, 6 - i % 2): k.tube((x0, y, z), (x1, y, z), q, q * .97, "LogBark", 10); k.tube((x0 + .002, y, z), (x0 - .004, y, z), q * .98, q * .97, "LogBark", 10); k.sawn((x1 + .005, y, z), (1, 0, 0), q * .955); k.sawn((x0 - .009, y, z), (-1, 0, 0), q * .955)
            else: a = r.choice((.50, .50, .43, .56)) * PI / 2; R_ = .272 if a < .85 else .262; t = (PI / 2 if (i + j) % 2 else -PI / 2) + r.uniform(-.10, .10); billet(k, x0, x1, (y - math.cos(t) * R_ * .5, z - math.sin(t) * R_ * .5), R_, t - a, t + a, cell)      # as high as its place, so it lies on the row below
    k.box((0, 0, .72), (.90, 1.66, 1.12), "PileDark"); [k.box((x, 0, .05), (.11, 2.36, .13), "PostWood") for x in (-.36, .36)]; [k.box((x, s * 1.12, .70), (.09, .09, 1.44), "PostWood") for x in (-.36, .36) for s in (1, -1)]
    [lash(k, D, x, "x") for x in (-.17, .17)]; return k.done("Woodpile")
def fence(): k = M(); [k.box((x, 0, .5), (.12, .12, 1.15), "PostWood") for x in (-1.5, 0)]; [k.box((0, -.02, z), (3.0, .06, .13), "DeckWood", Matrix.Rotation(q, 3, 'Y')) for z, q in ((.42, .03), (.82, -.02))]; return k.done("Fence")
def well(): k = M(); basin(k, -.1, .85, 1.05, 1.0, .80, .06, "Stone", 14); [rimstone(k, i, 14, .78, 1.12, .85, .97, "Kerb") for i in range(14)]; surface(k, .80, .56, "WellWater", 14); [k.box((x, 0, 1.86), (.14, .14, 2.42), "PostWood") or k.box((x, 0, 2.55), (.11, 1.16, .11), "PostWood") for x in (-.95, .95)]; [k.box((0, s_ * .5, 2.655), (2.3, .10, .10), "PostWood") for s_ in (1, -1)]; k.tube((-1.1, 0, 1.9), (1.1, 0, 1.9), .09, .09, "DeckWood", 8); [k.box((0, s_ * .55, 2.75), (2.6, 1.35, .12), "ShakeMoss", Matrix.Rotation(-s_ * .65, 3, 'X')) for s_ in (1, -1)]; k.tube((.2, 0, 1.25), (.2, 0, 1.55), .15, .19, "DeckWood", 9); k.tube((.2, 0, 1.5), (.2, 0, 1.9), .015, .015, "Rope", 4); return k.done("Well")
def rack(): k = M(); [k.tube((x, y, 0), (x, 0, 3.0), .07, .05, "DeckWood", 6) for x in (-2, 0, 2) for y in (-1.1, 1.1)]; [k.tube((-2.4, y, z), (2.4, y, z), .045, .045, "PaleWood", 6) for y, z in ((0, 3.0), (.42, 1.9), (-.42, 1.9))]; [k.tube((-2.2 + i * .26, y, z - .10), (-2.2 + i * .26, y, z + .05), .008, .008, "Rope", 4) or k.box((-2.2 + i * .26, y, z - .30), (.10, .05, .46), "Fish") for i in range(18) for y, z in ((0, 3.0), (.42, 1.9), (-.42, 1.9))]; return k.done("FishRack")
def light_tower(): k = M(); [k.tube((0, 0, a), (0, 0, b), r, q, m, 16) for a, b, r, q, m in ((0, .5, 1.7, 1.6, "Stone"), (.5, 2.2, 1.25, 1.14, "ClothRed"), (2.2, 3.9, 1.14, 1.03, "White"), (3.9, 5.6, 1.03, .92, "ClothRed"), (5.6, 5.8, 1.35, 1.35, "White"), (5.8, 6.7, .62, .62, "Lit"), (6.7, 7.5, .95, .05, "Patina"))]; [k.box((math.cos(i * .785) * 1.25, math.sin(i * .785) * 1.25, 6.15), (.06, .06, .7), "Iron") for i in range(8)]; return k.done("HarbourLight")

water("Bogwater", "7d8f5e", "4a6650", "2b4640", 1.1, False, False)

def pool(name, mat, box, z, h, cell=1.0, skip=None):
    """A sheet of water that knows how deep it is everywhere, so the shader can show shallows and foam. Dry cells are left out."""
    x0, x1, y0, y1 = box; xs, ys = np.linspace(x0, x1, max(2, int((x1 - x0) / cell) + 1)), np.linspace(y0, y1, max(2, int((y1 - y0) / cell) + 1)); D = np.array([[z - h(a, b) for a in xs] for b in ys]); n = len(xs); V = [(a, b, z) for b in ys for a in xs]; ok = np.maximum.reduce([D[:-1, :-1], D[1:, :-1], D[:-1, 1:], D[1:, 1:]]) > -.05; F_ = [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j, i in zip(*np.nonzero(ok)) if not (skip and skip((xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2))]
    me = bpy.data.meshes.new(name); me.from_pydata(V, [], F_); me.attributes.new("Deep", 'FLOAT', 'POINT').data.foreach_set("value", D.astype("f4").ravel()); me.materials.append(MATS[mat]); me.polygons.foreach_set("use_smooth", [True] * len(F_)); return stand(me, (0, 0, 0))
def sea(box, h, cell=1.0, skip=None):
    """Fine water near the shore, and four big plain sheets out to the horizon."""
    x0, x1, y0, y1 = box; pool("ShoreWater", "Water", box, 0.0, h, cell, skip); k = M(); B = 3000; [k.face([(a, c, 0), (b, c, 0), (b, d, 0), (a, d, 0)], "Water", [(0, 0)] * 4) for a, b, c, d in ((-B, x0, -B, B), (x1, B, -B, B), (x0, x1, -B, y0), (x0, x1, y1, B))]; k.done("Sea", (0, 0, 0))

# ---- The old keepers: carved stone that still glows, and the wild places ----
w, p = new("Rune"); w.finish(srgb("f08a2c"), glow=.9)      # lantern amber: pale blue looked like holes with the sky behind (24 Dec)
w, p = new("Firefly"); w.finish(srgb("ffe27a"), glow=6.0)
w, p = new("GlowCap"); nz_ = w.z(w.n("NewGeometry").outputs["Normal"]); w.finish(w.mix(w.step(nz_, -.2, .9), srgb("8ff5e0"), srgb("2f8f92")), glow=.95)
w, p = new("GlowGill"); w.finish(srgb("b8fff0"), glow=1.6); leaves("MossLeaf", "4f7a4a", "7fa054", "b4c46a")
paint("FieldStone", "Field", 1.7, "fff6e6"); paint("Relic", "Rock", 3.4, "e6e2d6"); paint("RelicDark", "Rock", 2.6, "a9a8a6"); paint("DeadWood", "Wood", 1.6, "8f8577"); paint("MossCap", "Moss", 1.7, "f4f2dc"); leaves("LeafGold", "c98a35", "f0b64a", "ffe08a"); leaves("Hanging", "4a5f48", "6b8260", "96a67c")
leaves("Moss", "6f8a3c", "a3b24c", "d3cf6e"); leaves("PetalGold", "d9962f", "f6bd4a", "ffe596"); leaves("PadLeaf", "3f7050", "62965c", "97bd74"); leaves("BirchLeaf", "8c9c42", "c0c556", "ecdc86")      # the Mire and the Ring. That makes 12 kinds, the most the shader holds (_MistLeaves), and every village must list the same ones
def slab(k, pts, h, mat, at=(0, 0, 0), grow=1.0, R=None):
    """An upright stone from an outline: slightly smaller at the top, like it was cut by hand."""
    k.one(lambda: slab_(k, pts, h, mat, at, grow, R), mat)
def slab_(k, pts, h, mat, at, grow, R):
    at = Vector(at); R = R or Matrix.Identity(3); a = [at + R @ Vector((x, y, 0)) for x, y in pts]; b = [at + R @ Vector((x * grow, y * grow, h)) for x, y in pts]; n = len(pts)
    for i in range(n): j = (i + 1) % n; L_ = (a[j] - a[i]).length; k.face([a[i], a[j], b[j], b[i]], mat, [(i * 1.1, 0), (i * 1.1 + L_, 0), (i * 1.1 + L_, h), (i * 1.1, h)])
    k.face(b, mat, [(x, y) for x, y in pts]); k.face(a[::-1], mat, [(x, y) for x, y in pts[::-1]])      # the underside too: from below, a cap without one lets the sky through
octo = lambda r, n=8, t=0.0: [(math.cos(i * 2 * PI / n + t) * r, math.sin(i * 2 * PI / n + t) * r) for i in range(n)]
def runes(k, x, y, z, seed, n=4, R=None):
    """A column of glowing strokes on a stone's front (towards -y)."""
    r = random.Random(seed); R = R or Matrix.Identity(3)
    for i in range(n):
        c = Vector((x, y, z + i * .46))
        for _ in range(3): a, b, g = r.uniform(-.10, .10), r.uniform(-.13, .13), r.choice((0, PI / 2, .7, -.7)); k.box(R @ (c + Vector((a, 0, b))), (.055, .05, r.uniform(.16, .30)), "Rune", R @ Matrix.Rotation(g, 3, 'Y'))
def pillar(seed): k = M(); slab(k, octo(1.55), .5, "RelicDark"); slab(k, octo(1.25), .35, "Relic", (0, 0, .5)); slab(k, octo(.98), 4.6, "Relic", (0, 0, .85), .88); slab(k, octo(1.05), .25, "RelicDark", (0, 0, 3.2)); slab(k, octo(1.25), .4, "Relic", (0, 0, 5.4), 1.12); slab(k, octo(1.4), .3, "RelicDark", (0, 0, 5.8), .8); k.box((0, -.86, 3.9), (.62, .22, .82), "RelicDark"); k.box((0, -.92, 3.9), (.42, .2, .60), "Rune"); runes(k, 0, -.93, 1.4, seed, 4); puffs(k, [(Vector((.5, .3, 6.1)), .35), (Vector((-.4, -.2, 6.1)), .28)], 260, .10, "Hanging"); return k.done("Pillar")
def standing(seed):
    r = random.Random(seed); h_ = r.uniform(3.4, 5.2); k = M(); o = [(x * r.uniform(.85, 1.15), y * r.uniform(.85, 1.15)) for x, y in ((-.95, -.40), (-.3, -.52), (.6, -.48), (1, -.1), (.8, .42), (-.1, .5), (-.9, .3))]; slab(k, o, h_ * .7, "Relic", (0, 0, -.6), .90); slab(k, [(x * .9, y * .9) for x, y in o], h_ * .3 + .6, "Relic", (0, 0, h_ * .7 - .6), .45); runes(k, .05, -.52, .8, seed, 4); puffs(k, [(Vector((.3, .1, h_ * .86)), .32)], 130, .10, "Hanging"); return k.done("StandingStone")
def ruin_arch(seed, broken=False, W=2.5, H_=4.2):
    """A keepers' gate of cut blocks. Broken ones have lost half their curve."""
    r = random.Random(seed); k = M()
    for s_ in (1, -1):
        z = -.4
        while z < H_ * (1 if not broken or s_ > 0 else .75): t = r.uniform(.6, .85); k.box((s_ * W + r.uniform(-.04, .04), r.uniform(-.015, .015), z + t / 2), (1.15 + r.uniform(-.08, .08), 1.22 + r.uniform(-.04, .04), t + .01), "Relic" if r.random() < .7 else "RelicDark", Matrix.Rotation(r.uniform(-.03, .03), 3, 'Z')); z += t
        k.box((s_ * W, 0, .25), (1.6, 1.65, .55), "RelicDark"); runes(k, s_ * W, -.605, 1.3, seed + s_, 3)
    n = 9
    for i in range(n):
        a = PI * (i + .5) / n
        if broken and a > PI * .55: continue
        k.box((math.cos(a) * W, 0, H_ + math.sin(a) * W * .92), (1.15, 1.2, W * PI / n * 1.04), "Relic" if i % 2 else "RelicDark", Matrix.Rotation(-a, 3, 'Y'))
    if not broken: k.box((0, -.05, H_ + W * .95), (.85, 1.35, 1.35), "RelicDark"); k.box((0, -.74, H_ + W * .95), (.36, .06, .5), "Rune")
    puffs(k, [(Vector((W * .7, 0, H_ + W * .95)), .55), (Vector((W + .3, .2, H_)), .45)], 420, .11, "Hanging")
    if broken: [k.box((-W * 1.42 + i * .72, -1.6 + r.uniform(-.6, .6), .3), (1.1, .9, .8), "Relic", Matrix.Rotation(r.uniform(-.5, .5), 3, 'Y') @ Matrix.Rotation(i, 3, 'Z')) for i in range(3)]
    return k.done("RuinArch")
def lighthouse():
    """The great light of Lanternfall: 26 m, so it reads from the sea."""
    k = M(); slab(k, octo(5.2, 10), 1.2, "RelicDark"); slab(k, octo(4.5, 10), 1.0, "Relic", (0, 0, 1.2), .95); n = 6; z = 2.2; r = 3.6
    for i in range(n): t = 2.9; r2 = r - .22; k.tube((0, 0, z), (0, 0, z + t), r, r2, "White" if i % 2 else "ClothRed", 20); k.tube((0, 0, z - .08), (0, 0, z + .08), r + .08, r + .08, "Kerb", 20); [(k.box((math.cos(a) * (r - .06), math.sin(a) * (r - .06), z + 1.4), (.9, .3, 1.3), "White", Matrix.Rotation(a + PI / 2, 3, 'Z')), k.box((math.cos(a) * r, math.sin(a) * r, z + 1.4), (.62, .3, 1.02), "Lit", Matrix.Rotation(a + PI / 2, 3, 'Z'))) for a in (-PI / 2 + i * 1.1,) if i]; z += t; r = r2
    k.tube((0, 0, z), (0, 0, z + .5), r + .2, r + 1.2, "Kerb", 20); k.tube((0, 0, z + .5), (0, 0, z + .7), r + 1.25, r + 1.25, "White", 20); z += .7
    for i in range(20): a = i * PI / 10; c = Vector((math.cos(a), math.sin(a), 0)) * (r + 1.1); k.box(c + UP * (z + .5), (.07, .07, 1.0), "Iron"); [k.tube(c + UP * (z + q), Vector((math.cos(a + PI / 10), math.sin(a + PI / 10), 0)) * (r + 1.1) + UP * (z + q), .03, .03, "Iron", 5) for q in (.5, 1.0)]
    k.tube((0, 0, z), (0, 0, z + .8), 1.75, 1.75, "White", 14); k.tube((0, 0, z + .8), (0, 0, z + 3.3), 1.45, 1.45, "Pane", 14); k.tube((0, 0, z + 1.1), (0, 0, z + 3.0), .62, .62, "Lit", 12); [k.box((math.cos(a) * 1.55, math.sin(a) * 1.55, z + 2.05), (.10, .10, 2.6), "Iron") for a in (i * PI / 4 for i in range(8))]; k.tube((0, 0, z + 3.3), (0, 0, z + 3.6), 1.95, 1.95, "Patina", 14); k.tube((0, 0, z + 3.6), (0, 0, z + 5.4), 1.85, .15, "Patina", 14); k.tube((0, 0, z + 5.4), (0, 0, z + 6.6), .06, .03, "Gold", 6)
    k.box((0, -4.2, 2.6), (2.0, 1.4, 3.0), "White"); k.box((0, -4.86, 2.45), (1.25, .16, 2.3), "DoorB"); k.box((0, -4.9, 3.85), (1.25, .12, .4), "Lit"); [k.box((0, -5.3 - i * .45, 1.05 - i * .28), (2.8, .6, .35), "Kerb") for i in range(4)]; return k.done("Lighthouse")
def limb(k, P, R, mat, sides=9, n=5):
    """A smooth bending branch through the given points (no kinks): shared rings, eased between points."""
    P = [Vector(p) for p in P]; Q = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]; pts = []
    for i in range(1, len(Q) - 2):
        a, b, c, d = Q[i - 1:i + 3]
        for j in range(n): t = j / n; pts.append((.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3), R[i - 1] + (R[i] - R[i - 1]) * t))
    pts.append((P[-1], R[-1])); u = None; rings = []; run = 0; prev = None
    for m, (p, r) in enumerate(pts):
        d = (pts[min(m + 1, len(pts) - 1)][0] - pts[max(m - 1, 0)][0]).normalized(); u = (d.orthogonal() if u is None else u - d * u.dot(d)).normalized(); v = d.cross(u); run += (p - prev).length if prev else 0; prev = p; rings.append(([p + (u * math.cos(q * 2 * PI / sides) + v * math.sin(q * 2 * PI / sides)) * r * (1 + .10 * math.sin(q * 2.1 + m * .7)) for q in range(sides + 1)], run))
    w = SPEC[mat]["size"] if mat in SPEC else 1; w = w * max(1, round(2 * PI * sum(R) / len(R) / w)) / sides if sum(R) / len(R) * 2 * PI > w * .6 else 2 * PI * sum(R) / len(R) / sides      # the picture goes round a whole number of times: no stretching, no seam
    for (a, la), (b, lb) in zip(rings, rings[1:]): [k.face([a[q], a[q + 1], b[q + 1], b[q]], mat, [(q * w, la), (q * w + w, la), (q * w + w, lb), (q * w, lb)]) for q in range(sides)]
    return pts
def beard(k, c, d, a, r=.09, along=None):      # a hanging tuft of lichen. c = the middle of the branch there, r = how thick it is, along = which way it runs
    # Five thin strands of different lengths, each with a kink and a pointed end, so it reads as moss and not as a rag.
    for i in range(5):
        q = a + i * 2.4 + d; s_ = Vector((math.cos(q), math.sin(q), 0)); o = c + s_ * (.035 + .05 * (i % 3)) if along is None else c + along * (i - 2) * .05 + along.cross(UP).normalized() * r * .6 * (-1) ** i - UP * r * .45; g = d * (1, .62, .80, .45, .70)[i]; w = s_.cross(UP) * (.034, .028, .040, .030, .024)[i]; m = o + s_ * .05 - UP * g * .45; f = (s_ * 4 + UP).normalized()
        k.face([o - w * .6, o + w * .6, m + w, m - w], "Hanging", [(0, 0)] * 4, tip=[0, 0, .4, .4], puff=f); k.face([m - w, m + w, o + s_ * .01 - UP * g], "Hanging", [(0, 0)] * 3, tip=[.4, .4, 1], puff=f)
def spot(P, t):
    """A place on a bent branch, from limb()'s own points: the middle there, how thick it is, and which way it runs."""
    i = min(int(t * (len(P) - 1)), len(P) - 2); f = t * (len(P) - 1) - i; return P[i][0].lerp(P[i + 1][0], f), P[i][1] + (P[i + 1][1] - P[i][1]) * f, (P[i + 1][0] - P[i][0]).normalized()
def hang(k, P, t, d, a): c, r, w = spot(P, t); beard(k, c, d, a, r, w)
def dead_tree(seed):
    r = random.Random(seed); random.seed(seed); k = M(); h_ = r.uniform(7.5, 11.5); lean = r.uniform(0, 6.28); L_ = Vector((math.cos(lean), math.sin(lean), 0)); S_ = Vector((-L_.y, L_.x, 0)); w_ = r.uniform(.5, 1.3); P_ = [Vector((0, 0, -1)), Vector((0, 0, .5)), L_ * w_ * .5 + S_ * .2 + UP * h_ * .3, L_ * w_ + S_ * -.25 + UP * h_ * .62, L_ * w_ * .5 + S_ * .1 + UP * h_]; T_ = limb(k, P_, (.85, .55, .40, .25, .03), "DeadWood", 11, 6)
    for i in range(6): a = i * 1.05 + r.uniform(-.2, .2); q = Vector((math.cos(a), math.sin(a), 0)); limb(k, (q * r.uniform(1.5, 2.3) - UP * .6, q * .85 + UP * .12, q * .3 + UP * r.uniform(.9, 1.5)), (.05, .17, .22), "DeadWood", 7, 4)
    for i in range(9):
        b, rad = T_[int(len(T_) * r.uniform(.36, .93))]; a = i * 2.4 + r.uniform(-.3, .3); q = Vector((math.cos(a), math.sin(a), 0)); l = (1.2 - b.z / h_) * h_ * .40; e = b + q * l + UP * l * r.uniform(.25, .6); m_ = b + q * l * .55 + UP * l * r.uniform(-.02, .12); A_ = limb(k, (b, m_, e), (rad * .55, rad * .35, .012), "DeadWood", 6, 4); g = Vector((math.cos(a + 1), math.sin(a + 1), .5)); limb(k, (m_, m_ + g * l * .2, m_ + g * l * .36 + UP * l * .10), (rad * .26, rad * .16, .01), "DeadWood", 5, 3)
        for j in range(9): hang(k, A_, r.uniform(.14, .55), r.uniform(.4, 1.5), j)
    return k.done("DeadTree")
def shrooms(seed):
    r = random.Random(seed); k = M()
    for _ in range(6):
        x, y, z, g = r.uniform(-.6, .6), r.uniform(-.6, .6), r.uniform(.25, .75), r.uniform(.6, 1.4); limb(k, ((x, y, -.1), (x + .04, y, z * .5), (x + .02, y + .03, z)), (.055 * g, .038 * g, .032 * g), "Linen", 8, 3); C_ = [(.02, -.02), (.25, -.05), (.27, .0), (.22, .10), (.12, .17), (.0, .19)]
        for (r0, z0), (r1, z1) in zip(C_, C_[1:]): k.tube((x + .02, y + .03, z + z0 * g), (x + .02, y + .03, z + z1 * g + .0001), max(r0 * g, .002), max(r1 * g, .002), "GlowGill" if z0 < -.01 and r0 < .1 else "GlowCap", 12)
    return k.done("Glowshrooms")
def reeds(seed):
    r = random.Random(seed); k = M()
    for i in range(26):
        p_ = Vector((r.uniform(-.5, .5), r.uniform(-.5, .5), -.4)); h_ = r.uniform(1.2, 2.1); a = r.uniform(0, 6.28); s_ = Vector((math.cos(a), math.sin(a), 0)) * .022; l = Vector((-s_.y, s_.x, 0)) * r.uniform(2, 14); q0, q1, q2 = p_, p_ + UP * h_ * .6 + l * .4, p_ + UP * h_ + l; k.face([q0 - s_, q0 + s_, q1 + s_, q1 - s_], "Blade", [(0, 0)] * 4, [0, 0, .6, .6]); k.face([q1 - s_, q1 + s_, q2], "Blade", [(0, 0)] * 3, [.6, .6, 1])
        if i % 5 == 0: k.tube(q0, q0 + UP * h_ * .95, .012, .012, "Bush", 4); k.tube(q0 + UP * h_ * .95, q0 + UP * (h_ * .95 + .28), .045, .045, "Leather", 7)
    return k.done("Reeds")
def fireflies(at_, spread, n, seed=1):
    r = random.Random(seed); k = M()
    for _ in range(n): c = Vector((r.gauss(0, spread), r.gauss(0, spread), r.uniform(.4, 4.2))); g = r.uniform(.018, .04); k.tube(c - UP * g, c, .003, g, "Firefly", 5); k.tube(c, c + UP * g, g, .003, "Firefly", 5)
    return k.done("Fireflies", at_)
def nest():      # the Mire Mother's: a drowned giant's stump, split open on one side, with a glow deep inside
    r = random.Random(5); random.seed(5); k = M(); n = 40; mouth = -PI / 2; lobes = [r.uniform(0, 6.28) for _ in range(3)]
    def lean(a, z):      # the split is wide at the foot and narrow at the top
        d = (a - mouth + PI) % (2 * PI) - PI; e = 3 * 2 * PI / n; h = max(.30, min(.60, .62 - z * .10)); return mouth + math.copysign(abs(d) * h / e if abs(d) <= e else h + (abs(d) - e) * (PI - h) / (PI - e), d)
    def ring(rad, z, flare, rag=0): return [Vector((math.cos(a) * q, math.sin(a) * q, z + rag * (.5 + .5 * math.sin(a * 5 + 1) + .35 * math.sin(a * 11)))) for a in (i * 2 * PI / n for i in range(n)) for a in (lean(a, z),) for q in (rad * (1 + flare * (max(0, math.sin(a * 3.5 + .6)) ** 1.5) + .045 * math.sin(a * 13) + .03 * math.sin(a * 21 + z)),)]
    O = [ring(5.4, -1, .75), ring(4.7, .4, .45), ring(4.0, 1.7, .18), ring(3.6, 3.3, .06), ring(3.45, 4.7, .03, 1.7)]; I_ = [ring(2.6, .4, 0), ring(2.75, 1.7, 0), ring(2.95, 3.3, 0), ring(3.05, 4.5, .02, 1.6)]
    # The split: six of the forty staves are left out between the floor and 3.3 m. Inner and outer wall leave out the same ones, and the cut wood between them is closed.
    gap = [j % n for j in range(27, 33)]
    def skin(A_, B2, mat, za, zb, inside=False, split=False):
        for i in range(n):
            if split and i in gap: continue
            p = [A_[i], A_[(i + 1) % n], B2[(i + 1) % n], B2[i]]; k.face(p[::-1] if inside else p, mat, [(i * .5, za), (i * .5 + .5, za), (i * .5 + .5, zb), (i * .5, zb)][::-1 if inside else 1])
    Z_ = (-1, .4, 1.7, 3.3, 5.0); [skin(O[i], O[i + 1], "DeadWood", Z_[i], Z_[i + 1], split=i in (1, 2)) for i in range(4)]; skin(O[4], I_[3], "PaleWood", 5, 5.4); [skin(I_[i], I_[i + 1], "PostWood", Z_[i + 1], Z_[i + 2], True, i < 2) for i in range(3)]; k.face(I_[0], "PostWood", [(v.x, v.y) for v in I_[0]])
    for g in (0, 1): [k.face([O[g + 1][j], O[g + 2][j], I_[g + 1][j], I_[g][j]][::s_], "PaleWood", [(0, Z_[g + 1]), (0, Z_[g + 2]), (1, Z_[g + 2]), (1, Z_[g + 1])][::s_]) for j, s_ in ((27, 1), (33, -1))]      # the two cut sides
    for j in gap: [k.face([o[j], o[j + 1], q[j + 1], q[j]][::s_], "PaleWood", [(j * .5, 0), (j * .5 + .5, 0), (j * .5 + .5, 1), (j * .5, 1)][::s_]) for o, q, s_ in ((O[3], I_[2], -1), (O[1], I_[0], 1))]      # its top and its sill
    for i in range(9):
        a = i * .7 + .25; off = abs((a - mouth + PI) % (2 * PI) - PI)
        if off > .5: q = Vector((math.cos(a), math.sin(a), 0)); s_ = Vector((-q.y, q.x, 0)) * r.uniform(-2, 2); limb(k, (q * r.uniform(8.5, 12) + s_ - UP * .9, q * 7 + s_ * .5 + UP * r.uniform(.1, .7), q * 4.6 + UP * .9, q * 3.5 + UP * 2.6), (.10, .42, .62, .30), "DeadWood", 10, 5)
    for i in range(26): f = r.uniform(27.3, 32.7); j = int(f); b, c = O[3][j % n], O[3][(j + 1) % n]; beard(k, b.lerp(c, f - j), r.uniform(.5, 1.7), i, .05, (c - b).normalized())      # from the very edge of the split
    [k.tube((x, y, .3), (x, y, .3 + g), g * .8, g * .15, "GlowCap", 10) for x, y, g in ((0, 0, .8), (1.1, .6, .5), (-1.0, .5, .55), (.5, -1.3, .4), (-.7, -1.1, .35))]
    puffs(k, [(Vector((math.cos(a) * 3.3, math.sin(a) * 3.3, 5.1)), g) for a, g in ((.3, .9), (1.2, .6), (2.4, 1.0), (3.6, .6))] + [(Vector((math.cos(a) * 4.6, math.sin(a) * 4.6, .9)), .7) for a in (.7, 2.1, 3.3)], 1500, .14, "MossLeaf"); return k.done("MireNest")
def bridge():      # humped timber bridge, 18 m along y, for where the roads cross the river; z 0 = 1.55 m under the bank
    k = M(); up = lambda y: 1.62 + 1.25 * math.cos(y / 9.2 * PI / 2) ** 1.3
    for i in range(34): y = -8.9 + i * .54; a = math.atan2(up(min(9, y + .27)) - up(max(-9, y - .27)), .54); k.box((0, y, up(y)), (3.3, .53, .13), "DeckWood", Matrix.Rotation(a, 3, 'X'))
    for s_ in (1, -1):
        for i in range(9): y = -8.4 + i * 2.1; k.box((s_ * 1.55, y, up(y) + .55), (.16, .16, 1.25), "PostWood"); k.box((s_ * 1.55, y, up(y) + 1.2), (.24, .24, .08), "PaleWood")
        for i in range(8): y = -8.4 + i * 2.1; [k.tube((s_ * 1.55, y, up(y) + q), (s_ * 1.55, y + 2.1, up(y + 2.1) + q), .06, .06, "DeckWood", 6) for q in (.55, 1.02)]; k.tube((s_ * 1.3, y, up(y) - .22), (s_ * 1.3, y + 2.1, up(y + 2.1) - .22), .17, .17, "PostWood", 7)
        k.box((s_ * 1.3, -7.9, .6), (.9, 1.5, 2.6), "Stone"); k.box((s_ * 1.3, 7.9, .6), (.9, 1.5, 2.6), "Stone")
    return k.done("Bridge")
