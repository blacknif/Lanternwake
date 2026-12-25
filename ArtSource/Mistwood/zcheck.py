# Lanternwake - Mistwood/zcheck.py
# Finds z-fighting before you see it: every pair of surfaces that face the same way, lie in the same plane (closer than
# GAP) and overlap. The gap is measured at the spot where the two overlap (24 Dec: measuring from the middle of the island
# turned tiny differences in tilt into centimetres, which gave false alarms and could hide real ones).   blender -b <village.blend> -P zcheck.py -- [gap in mm] [json with the list]
import bpy, sys, re, json
import numpy as np
from collections import defaultdict
A = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; GAP = float(A[0]) / 1000 if A else .003
SKIP = ("Spruce", "Tree", "Bush", "Clump", "Flower", "FarGround", "Sea", "ShoreWater", "Cam", "Mist", "Glow_", "Fireflies"); base = lambda n: re.sub(r"\.\d+$", "", n)
P, N, D, C, T, OB, MA = [], [], [], [], [], [], []; seen = set()
for o in bpy.context.scene.objects:
    if o.type != 'MESH' or o.name.startswith(SKIP) or o.data.name in seen: continue
    seen.add(o.data.name); me = o.data; M = np.array(o.matrix_world); co = np.empty(len(me.vertices) * 3, "f8"); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]; names = [base(m.name) for m in me.materials]; dull = {i for i, n in enumerate(names) if n in ("Halo", "HaloIn", "HaloWin", "Shaft", "Fire", "Blade", "Leaf", "LeafB", "Needle", "Bush")}
    if me.name.startswith(("NearGround", "TownGround")): continue
    for f in me.polygons:
        if f.area < 4e-4 or len(f.vertices) > 40 or f.material_index in dull: continue
        q = co[list(f.vertices)]; n = np.cross(q[1] - q[0], q[2] - q[1]); l = np.linalg.norm(n)
        if l < 1e-9: continue
        P.append(q); N.append(n / l); OB.append(me.name); MA.append(names[f.material_index])
P0 = np.concatenate(P).mean(0); P = [q - P0 for q in P]; N = np.array(N); D = np.array([n @ q[0] for n, q in zip(N, P)]); key = np.round(N * 60).astype(int); G = defaultdict(list)
for i, k in enumerate(map(tuple, key)): G[k].append(i)
def clip(a, b):
    for i in range(len(b)):
        p, q = b[i], b[(i + 1) % len(b)]; e = q - p; out = []; s = [e[0] * (v[1] - p[1]) - e[1] * (v[0] - p[0]) for v in a]
        for j in range(len(a)):
            u, w = a[j], a[(j + 1) % len(a)]; su, sw = s[j], s[(j + 1) % len(a)]
            if su >= 0: out.append(u)
            if su * sw < 0: out.append(u + (w - u) * (su / (su - sw)))
        a = out
        if len(a) < 3: return 0, None
    a = np.array(a); return .5 * abs(np.dot(a[:, 0], np.roll(a[:, 1], -1)) - np.dot(a[:, 1], np.roll(a[:, 0], -1))), a.mean(0)
hits = defaultdict(lambda: [0, 0, 9, None]); total = 0
for k, L in G.items():
    L = np.array(L); L = L[np.argsort(D[L])]; n = N[L[0]]; u = np.cross(n, (0, 0, 1) if abs(n[2]) < .9 else (1, 0, 0)); u /= np.linalg.norm(u); v = np.cross(n, u); Q = [np.stack([P[i] @ u, P[i] @ v], -1) for i in L]; lo = np.array([q.min(0) for q in Q]); hi = np.array([q.max(0) for q in Q]); d = D[L]; slack = GAP + .035 * float(np.abs(np.concatenate(Q)).max()) * .35; end = np.searchsorted(d, d + slack, side="right"); CC = np.array([P[x].mean(0) for x in L]); size = np.array([np.linalg.norm(P[x].max(0) - P[x].min(0)) for x in L]); nn, nu, nv = N[L] @ n, N[L] @ u, N[L] @ v
    for i in range(len(L)):
        J = np.arange(i + 1, end[i])
        if not len(J): continue
        J = J[(np.minimum(hi[i], hi[J]) - np.maximum(lo[i], lo[J])).min(1) > .004]
        J = J[np.abs((CC[J] - CC[i]) @ N[L[i]]) < GAP + .035 * size[J]]      # quick and safe: the two tilt by .03 at most
        for j in J:
            s, m = clip(list(Q[i]), Q[j])
            if s < 4e-4: continue
            t = [(d[x] - m[0] * nu[x] - m[1] * nv[x]) / nn[x] for x in (i, j)]; gap = abs(t[0] - t[1])
            if gap > GAP: continue
            a, b = sorted([(OB[L[i]], MA[L[i]]), (OB[L[j]], MA[L[j]])]); h = hits[(re.sub(r"_\d+$|\.\d+$", "", a[0]), a[1], re.sub(r"_\d+$|\.\d+$", "", b[0]), b[1])]; h[0] += s; h[1] += 1; h[2] = min(h[2], gap); h[3] = [round(float(x), 2) for x in P[L[i]].mean(0) + P0]; total += 1
print("ZCHECK faces", len(P), "overlapping pairs", total, "area m2", round(sum(h[0] for h in hits.values()), 1))
for k, h in sorted(hits.items(), key=lambda t: -t[1][0])[:46]: print("  Z %7.2f m2 %5d x  gap %.1f mm  %s:%s | %s:%s  at %s" % (h[0], h[1], h[2] * 1000, *k, h[3]))
