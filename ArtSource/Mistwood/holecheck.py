# Lanternwake - Mistwood/holecheck.py
# Finds see-through spots before you do. The game draws only the front of a surface, so a wall or lid without a back is a hole.
# This stands wherever a player could (rooms, stairs, streets) and in the air round every model, looks every way, and lists the
# surfaces first met from behind.   blender -b <village.blend> -P holecheck.py -- [name filter]
import bpy, sys, re, math, random
import numpy as np
from collections import defaultdict
from mathutils import Vector
from mathutils.bvhtree import BVHTree
A = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; ONLY = A[0] if A else ""; base = lambda n: re.sub(r"\.\d+$", "", n); R = random.Random(4)
PLANT = ("Spruce", "Tree", "Bush", "Clump", "Flower", "Fern", "Heather", "Reeds", "Cam", "Mist", "Glow_", "Fireflies", "Sea", "ShoreWater", "FarGround", "Sun"); BOTH = ("Halo", "HaloIn", "HaloWin", "Shaft", "Fire", "Flame", "Blade", "Leaf", "LeafB", "Needle", "Bush", "MossLeaf", "LeafGold", "Hanging", "Heather", "Petal", "Water", "Bogwater")
V, F, OWN, NAMES = [], [], [], []; off = 0; T = []; seen = defaultdict(int)
for o in bpy.context.scene.objects:
    if o.type != 'MESH' or o.name.startswith(PLANT): continue
    me = o.data; names = [base(m.name) if m else "" for m in me.materials]; skip = {i for i, n in enumerate(names) if n in BOTH or n.startswith("Cut")}; co = np.empty(len(me.vertices) * 3, "f8"); me.vertices.foreach_get("co", co); M = np.array(o.matrix_world); co = co.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]; V.extend(map(tuple, co)); me_i = len(NAMES); NAMES.append((me.name, names, o.matrix_world.inverted()))
    for f in me.polygons:
        if f.material_index in skip: continue
        F.append([v + off for v in f.vertices]); OWN.append((me_i, f.material_index))
    off += len(co)
    if not o.name.startswith(("NearGround", "TownGround")) and (not ONLY or ONLY in me.name) and seen[me.name] < 1 and len(co): seen[me.name] += 1; T.append((co.min(0), co.max(0)))
tree = BVHTree.FromPolygons(V, F); n = 42; DIRS = [Vector((math.sqrt(1 - z * z) * math.cos(i * 2.39996), math.sqrt(1 - z * z) * math.sin(i * 2.39996), z)) for i in range(n) for z in (1 - (2 * i + 1) / n,)]
def back(q, d, far=30):
    """What is met first, and whether from behind."""
    p, nn, i, dist = tree.ray_cast(q, d, far); return (None, 0, 0, 0) if i is None else (i, nn.dot(d) > .02, p, dist)
HIT = defaultdict(lambda: [0, None, None, 99]); eyes = 0; budget = max(6, min(60, 9000 // max(len(T), 1)))
for lo, hi in T:
    size = float(max(hi[0] - lo[0], hi[1] - lo[1])); want = int(min(budget * 4, budget * (1 + size / 6)))
    for k in range(want):
        q = Vector((R.uniform(lo[0] - 2.5, hi[0] + 2.5), R.uniform(lo[1] - 2.5, hi[1] + 2.5), R.uniform(lo[2] + .3, hi[2] + 2)))
        if k % 3:      # standing on something, with room for the head
            i, b, p, _ = back(q, Vector((0, 0, -1)))
            if i is None or b: continue
            q = p + Vector((0, 0, 1.65)); up = tree.ray_cast(p + Vector((0, 0, .1)), Vector((0, 0, 1)), 1.8)
            if up[2] is not None: continue
        c = tree.find_nearest(q)
        if c[0] is None or c[3] < .22: continue
        spin = R.uniform(0, 6.28); cs, sn = math.cos(spin), math.sin(spin); S = [(d, back(q, d)) for d in (Vector((v.x * cs - v.y * sn, v.x * sn + v.y * cs, v.z)) for v in DIRS)]; bad = [(d, h) for d, h in S if h[0] is not None and h[1]]; met = sum(h[0] is not None for _, h in S)
        if met and len(bad) > .45 * met: continue      # inside something solid: no player gets there
        eyes += 1
        for d, (i, _, p, dist) in bad:
            m, mat = OWN[i]; h = HIT[(base(NAMES[m][0]), NAMES[m][1][mat])]; h[0] += 1
            if dist < h[3]: h[1], h[2], h[3] = NAMES[m][2] @ p, q.copy(), dist
print("HOLES eyes", eyes, "models", len(T), "seen from behind", sum(h[0] for h in HIT.values()))
for k, h in sorted(HIT.items(), key=lambda t: -t[1][0])[:40]: print("  H %5d x  %s:%s  nearest %.1f m, at (own space) %s  eye %s" % (h[0], *k, h[3], [round(v, 2) for v in h[1]], [round(v, 1) for v in h[2]]))
