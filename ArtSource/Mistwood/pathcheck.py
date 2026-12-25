# Lanternwake - Mistwood/pathcheck.py
# Is every road clear? Measures each placed thing (its real shape near the ground, not only its middle) against the roads and
# paving planned by paths.py, and walks every road to see that it never enters a home or ends in the grass.
#   blender -b <village.blend> -P pathcheck.py -- <land folder> <village>
import bpy, sys, os, json
import numpy as np
SRC, NAME = sys.argv[sys.argv.index("--") + 1:][:2]; W = np.load(os.path.join(SRC, "paths_Island.npz")); PATH, PAVED, G = W["path"], W["paved"], W["ground"]
x0, x1, y0, y1 = [int(v) for v in json.load(open(os.path.join(SRC, "ground_%s.json" % NAME)))]; START = json.load(open(os.path.join(SRC, "plan_Island.json")))["start"][NAME]
def pick(f, P, per): i = np.clip(((P[:, 1] + 512) * per).astype(int), 0, f.shape[0] - 1); j = np.clip(((P[:, 0] + 512) * per).astype(int), 0, f.shape[1] - 1); return f[i, j]
SKIP = ("FarGround", "NearGround", "Sea", "ShoreWater", "Clump", "Flower", "Cam", "Mist", "Glow_", "Fireflies", "Boat", "Dock", "Door_", "QuayWalls", "Bridge", "Footbridge", "Boardwalk", "Pavilion", "Festoon", "Lily", "Reeds", "Fern", "Heather"); NOT_PAVED = ("FishRack", "Rock", "Bush", "Tree", "Spruce", "Clump")
PITS = [tuple(o.location[:2]) for o in bpy.context.scene.objects if o.name.startswith("Planter")]; bad = n = 0; closest = {}; homes = []
for o in bpy.context.scene.objects:
    if o.type != 'MESH' or not o.data.vertices: continue
    grass = o.name.startswith(("Clump", "Flower"))
    if o.name.startswith(SKIP) and not grass: continue
    p = np.array(o.matrix_world.translation)
    if o.name.startswith("Tree") and any(np.hypot(p[0] - a, p[1] - b) < .3 for a, b in PITS): continue      # planted on the square on purpose
    if not (x0 < p[0] < x1 and y0 < p[1] < y1) and p[:2].any(): continue      # things modelled in place (the church) sit at 0, 0
    if grass: P = p[None]
    else:
        glow = {i for i, m in enumerate(o.data.materials) if m and m.name.startswith("Halo")}; solid = np.ones(len(o.data.vertices), bool); solid[[v for f in o.data.polygons if f.material_index in glow for v in f.vertices]] = False      # the soft light round a lantern is not in anyone's way
        c = np.empty(len(o.data.vertices) * 3, "f4"); o.data.vertices.foreach_get("co", c); M = np.array(o.matrix_world); P = c.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]; P = P[solid]; tree = o.name.startswith(("Tree", "Spruce")); P = P[(P[:, 2] - pick(G, P, 1) < (.6 if tree else 1.6))]
        if tree: P = P[np.hypot(*(P[:, :2] - p[:2]).T) < .7]
    if not len(P): continue
    n += 1; on = float(pick(PATH, P, 2).min()); pv = float(pick(PAVED, P, 2).min()); k = "".join(ch for ch in o.name.split(".")[0].split("_")[0] if ch.isalpha()); closest[k] = min(closest.get(k, 99), on)
    if o.name.startswith(("House_", "Cottage_", "Church")): homes.append((o.name, on))
    if (on < 0 and k != "Gangway") or (pv < -.05 and o.name.startswith(NOT_PAVED)): bad += 1; print(f"PATHCHECK {o.name} at {p.round(1).tolist()} stands {-on:.2f} m into a road, {-pv:.2f} m into the paving") if bad < 40 else None
print("PATHCHECK things", n, "in the way", bad, "| nearest to a road (m):", {k: round(v, 2) for k, v in sorted(closest.items())}); print("PATHCHECK homes", [(a, round(b, 1)) for a, b in homes])
from collections import deque      # one connected piece: from the quay you can walk every road without leaving road or paving
s = np.s_[(y0 + 512) * 2:(y1 + 512) * 2, (x0 + 512) * 2:(x1 + 512) * 2]; free = (np.minimum(PATH, PAVED)[s] < -.2); seen = np.zeros_like(free); q = deque([((START[1] - y0) * 2, (START[0] - x0) * 2)]); seen[q[0]] = free[q[0]]
while q:
    a, b = q.popleft()
    for c, d in ((a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)):
        if 0 <= c < free.shape[0] and 0 <= d < free.shape[1] and free[c, d] and not seen[c, d]: seen[c, d] = True; q.append((c, d))
print("PATHCHECK loose pieces of road or paving:", int((free & ~seen).sum() / 4), "square metres of", int(free.sum() / 4))
