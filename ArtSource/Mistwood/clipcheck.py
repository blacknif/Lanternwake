# Lanternwake - Mistwood/clipcheck.py
# Does anything in the village stand inside anything else? Checks every placed thing (houses, cafes, lamps, boats, crates, trees)
# against every other one with their real shapes.   blender -b <village.blend> -P clipcheck.py -- [how many cm is allowed]
# Furniture inside the homes is checked while it is built (rooms.py, clipping).
import bpy, sys, re
from mathutils import Vector
from mathutils.bvhtree import BVHTree
A = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; OK = float(A[0]) / 100 if A else .03
SKIP = ("FarGround", "Sea", "ShoreWater", "Cam", "Mist", "Glow_", "Fireflies", "NearGround", "TownGround", "Clump", "Flower", "Fern", "Heather"); LEAFY = ("Leaf", "Needle", "Bush", "Petal", "Halo", "Shaft", "Fire", "Grass", "Blade"); T = []; made = {}
for o in bpy.context.scene.objects:
    if o.type != 'MESH' or o.name.startswith(SKIP) or not o.data.polygons: continue
    M = o.matrix_world; V = [M @ v.co for v in o.data.vertices]; names = [m.name if m else "" for m in o.data.materials] or [""]; F = [list(p.vertices) for p in o.data.polygons if not names[min(p.material_index, len(names) - 1)].startswith(LEAFY)]
    if not F: continue
    used = {i for f in F for i in f}; lo = [min(V[i][c] for i in used) for c in range(3)]; hi = [max(V[i][c] for i in used) for c in range(3)]; T.append([o.name, V, F, lo, hi, None, [names[min(p.material_index, len(names) - 1)] for p in o.data.polygons if not names[min(p.material_index, len(names) - 1)].startswith(LEAFY)]])
print("CLIPS things", len(T)); T.sort(key=lambda t: t[3][0]); n = 0
tree = lambda t: t[5] or t.__setitem__(5, BVHTree.FromPolygons(t[1], t[2])) or t[5]
for i, a in enumerate(T):
    for b in T[i + 1:]:
        if b[3][0] > a[4][0]: break
        if min(min(a[4][c], b[4][c]) - max(a[3][c], b[3][c]) for c in range(3)) < OK: continue
        hits = tree(a).overlap(tree(b))
        if not hits: continue
        P = [a[1][q] for x, _ in hits for q in a[2][x]]; Q = [b[1][q] for _, y in hits for q in b[2][y]]; box = [(max(min(p[c] for p in P), min(p[c] for p in Q)), min(max(p[c] for p in P), max(p[c] for p in Q))) for c in range(3)]; deep = min(q - p for p, q in box)
        if deep > OK: n += 1; print(f"CLIPS {deep * 100:4.0f} cm {len(hits):5d} faces  {a[0]} <> {b[0]}  at {[round((p + q) / 2, 1) for p, q in box]}  {sorted({a[6][x] for x, _ in hits})[:4]} <> {sorted({b[6][y] for _, y in hits})[:4]}")
print("CLIPS found", n)
