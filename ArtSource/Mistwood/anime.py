# Lanternwake - Mistwood/anime.py
# The small test street for the anime look. Everything it is made of lives in anikit.py.
#   blender -b --factory-startup -P anime.py -- <blend file> <picture folder> [size] [views, comma separated]
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); os.environ["NEAR"] = "1"
from anikit import *
A = sys.argv[sys.argv.index("--") + 1:]; random.seed(4)
row = [(5.4, dict(floors=3, theme="fisher", paper="WpBlue", wall="Sky", bays=2, dormers=1, door="DoorB")), (7.6, dict(floors=3, theme="bakery", paper="WpCream", wall="Orange", bays=4, dormers=2, awning=True, tall=2.95)), (5.8, dict(floors=4, theme="books", paper="WpGreen", wall="Mustard", bays=3, gable=True, tall=2.6)), (6.6, dict(floors=2, theme="tavern", paper="WpClay", wall="Cream", bays=3, timber=True, dormers=2, door="DoorB")), (6.0, dict(floors=3, theme="lantern", paper="WpPlum", wall="Brick", bays=3, dormers=1, roof="Slate")), (8.6, dict(floors=1, theme="family", paper="WpRose", wall="Mustard", bays=4, low=True, shut=True, dormers=2)), (6.2, dict(floors=2, theme="herbs", paper="WpOchre", wall="Sage", bays=3, dormers=1))]
x = -21.5
for w_, a_ in row: house((x + w_ / 2, 0, 0), 0, w_, **a_); x += w_ + .02

# ---- Ground, blades, trees ----
way = lambda x, y: 1 - min(1, max(0, (abs(x - (1.5 + 2.6 * math.sin((y + 6) * .19))) - 1.05 + .5 * noise.noise(Vector((x * .8, y * .8, 0)))) / .5))
hill = lambda x, y: .32 * noise.noise(Vector((x * .11, y * .11, 3))) * min(1, max(0, -(y + 6.6) / 4))
n = 260; xs = np.linspace(-45, 45, n); ys = np.linspace(-45, -6.2, 150); me = bpy.data.meshes.new("Lawn"); me.from_pydata([(a, b, hill(a, b)) for b in ys for a in xs], [], [(j * n + i, j * n + i + 1, j * n + i + n + 1, j * n + i + n) for j in range(149) for i in range(n - 1)]); u = me.uv_layers.new(name="UVMap"); [setattr(u.data[l.index], "uv", me.vertices[l.vertex_index].co.xy) for l in me.loops]; me.attributes.new("Path", 'FLOAT', 'POINT').data.foreach_set("value", [way(v.co.x, v.co.y) for v in me.vertices]); me.materials.append(MATS["Lawn"]); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); stand(me, (0, 0, 0))
k = M(); k.box((0, -2.6, -.15), (90, 6.8, .3), "Cobble"); k.box((0, -6.1, -.03), (90, .34, .34), "Kerb"); k.box((0, 30, -.3), (300, 60, .3), "Hill"); k.done("Street", (0, 0, 0))
CL = [clump(i, 64, .36, .23) for i in range(3)] + [clump(9, 46, .32, .36)]; cam_at = Vector((-6.5, -22.5, 0)); rng = np.random.default_rng(2); put = 0
for a, b in zip(rng.uniform(-30, 30, 30000), rng.uniform(-25, -6.4, 30000)):
    far = math.hypot(a - cam_at.x, b - cam_at.y)
    edge = 1 - min(1, max(0, 1.75 - abs(a - (1.5 + 2.6 * math.sin((b + 6) * .19)))) / .9)      # the guide's mask: blades shrink away towards the path
    if edge < .15 or far < 1.6 or random.random() > (1 if far < 12 else .55): continue
    t = noise.noise(Vector((a * .22, b * .22, 9))); stand(CL[3] if t > .22 and random.random() < .5 else CL[put % 3], (a, b, hill(a, b)), random.uniform(0, 6.28), random.uniform(.75, 1.2) * (1 + t * .5) * (.35 + .65 * edge), False); put += 1      # blades shading each other is what makes grass look dark and noisy
F = [flower("White"), flower("PetalB"), flower("PetalA")]
for a, b in zip(rng.uniform(-22, 22, 2600), rng.uniform(-20, -7, 2600)):
    if noise.noise(Vector((a * .3, b * .3, 5))) > .22 and way(a, b) < .1 and math.hypot(a - cam_at.x, b - cam_at.y) > 2.2: stand(F[int(rng.integers(3))], (a, b, hill(a, b)), random.uniform(0, 6), random.uniform(.8, 1.3))
T1, T2, T3 = tree(1, "Leaf"), tree(2, "LeafB", 6.5), tree(5, "Leaf", 9)
for m_, x_, y_, s_ in ((T2, 7.6, -9.4, .95), (T1, 14.5, -11.5, 1.05), (T1, -17.5, -10.5, 1.0), (T3, -26, 5, 1.2), (T3, 28, 4, 1.25), (T1, -12, 15, 1.7), (T3, 3, 17, 1.6), (T1, 17, 16, 1.6), (T3, 23, -13, .9), (T1, -30, -11, 1.0)): stand(m_, (x_, y_, hill(x_, y_) if y_ < 0 else 0), x_, s_)
k = M(); [puffs(k, [(Vector((i * .7, random.uniform(-.2, .2), .35)), random.uniform(.42, .6)) for i in range(4)], 1100, .12, "Bush")]; b_ = k.done("Bush"); [stand(b_, (x_, y_, 0), t_) for x_, y_, t_ in ((-15.5, -6.9, 0), (6.4, -7, .1), (15, -7.1, 0), (-5.2, -7.2, .2))]
for x_ in (-9.6, 5.2, 18): k = M(); k.tube((0, 0, 0), (0, 0, .5), .16, .10, "Iron"); k.tube((0, 0, .5), (0, 0, 3.3), .06, .045, "Iron"); k.box((0, 0, 3.55), (.30, .30, .46), "Lit"); [k.box((a * .16, b * .16, 3.55), (.04, .04, .5), "Iron") for a in (1, -1) for b in (1, -1)]; k.tube((0, 0, 3.8), (0, 0, 4.05), .30, .03, "Iron", 4); k.done("StreetLamp", (x_, -5.5, 0))
m_ = bpy.data.meshes.new("Hills"); xs = np.linspace(-260, 260, 160); m_.from_pydata([(a, 120 + 20 * r_, [0, 1][r_] * (24 + 26 * noise.noise(Vector((a * .013, 1, 0))) + 9 * noise.noise(Vector((a * .04, 7, 0))))) for r_ in (0, 1) for a in xs], [], [(i, i + 1, i + 161, i + 160) for i in range(159)]); m_.uv_layers.new(name="UVMap"); m_.materials.append(MATS["Hill"]); stand(m_, (0, 0, 0))

light_rooms(); VIEWS = {"street": (tuple(cam_at + UP * 1.9), (-.8, 0, 5.4), 21), **{h_["theme"]: room_view(h_) for h_ in ROOMS}}; VIEWS["grass"] = ((-3.6, -17.5, 1.25), (1.6, -6, .5), 24)
finish(A[0], A[1], float(A[2]) if len(A) > 2 else 1, VIEWS, A[3].split(",") if len(A) > 3 else None)
