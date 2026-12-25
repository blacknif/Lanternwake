# Lanternwake - Mistwood/standcheck.py
# Triple check for every house and prop in a finished village:
#   1 stairs   in line with the door, touching the wall, no step higher than you can walk up
#   2 loose    nothing hangs in the air: every part must touch another part that leads down to the ground
#   blender -b <village.blend> -P standcheck.py
import bpy, re, math
import numpy as np
S = bpy.context.scene; base = lambda n: re.sub(r"\.\d+$", "", n); SOFT = ("Leaf", "LeafB", "LeafGold", "Needle", "Bush", "Hanging", "Blade", "Halo", "HaloIn", "HaloWin", "Shaft", "Fire", "Water", "Bogwater", "Heather", "MossLeaf", "PetalA", "PetalB"); SKIP = ("Far", "Near", "Sea", "Shore", "Clump", "Flower", "Mist", "Glow", "Fire", "Cam", "Bush", "Fern", "Heather", "Rock", "Door_", "Lily", "River", "Lake")
LEAFY = set(__import__("json").loads(S["leaf"])) | set(SOFT); bad = {"stairs": 0, "loose": 0}; doors = [o for o in S.objects if o.name.startswith("Door_")]; seen = set(); n_st = n_mo = 0
def arrays(me): nv, nl, nf = len(me.vertices), len(me.loops), len(me.polygons); g = lambda c, k, n, t: (lambda a: (c.foreach_get(k, a), a)[1])(np.empty(n, t)); return g(me.vertices, "co", nv * 3, "f4").reshape(-1, 3), g(me.loops, "vertex_index", nl, "i4"), g(me.polygons, "loop_start", nf, "i4"), g(me.polygons, "loop_total", nf, "i4"), g(me.polygons, "material_index", nf, "i4"), g(me.polygons, "normal", nf * 3, "f4").reshape(-1, 3), [base(m.name) for m in me.materials]
def stairs(name, co, li, st, to, mi, no, names, dx, front, sill):
    """front = where the wall ends (local y, towards the street is minus), sill = the height of the door's foot."""
    global n_st; n_st += 1; tops = []
    for f in np.nonzero(np.isin(mi, [i for i, n in enumerate(names) if n == "Step"]) & (no[:, 2] > .9))[0]: p = co[li[st[f]:st[f] + to[f]]]; tops.append((p[:, 2].mean(), p[:, 0].min(), p[:, 0].max(), p[:, 1].min(), p[:, 1].max()))
    tops = sorted([t for t in tops if abs((t[1] + t[2]) / 2 - dx) < 1.2 and front - 3 < t[4] < front + .7], reverse=True)
    if not tops: return print("STAIRS", name, "none")
    z, a, b, y0, y1 = tops[0]; off = (a + b) / 2 - dx; gap = front - y1; rise = sill - z; W = [q[0] for q in tops]; steps = max([p - q for p, q in zip(W, W[1:])] + [0]); ok = abs(off) < .05 and gap < .06 and -.03 < rise < .24 and steps < .30
    if not ok: bad["stairs"] += 1; print("STAIRS BAD", name, "off centre %.2f  gap to wall %.2f  door sill above step %.2f  highest step %.2f" % (off, gap, rise, steps))
for o in sorted(S.objects, key=lambda o: o.name):
    if o.type != 'MESH' or o.name.startswith(SKIP): continue
    me = o.data; A = None
    if o.name.startswith(("Cottage_", "House_")):
        A = arrays(me); d = [q for q in doors if (q.matrix_world.translation - o.matrix_world.translation).length < 9]; L = [o.matrix_world.inverted() @ q.matrix_world.translation for q in d]; L = [p for p in L if abs(p.y - .10) < .05 and abs(p.x) < 5]
        for p in L[:1]:
            if "Step" in A[6]: stairs(o.name, *A, p.x + .47, -.02, p.z - .035)
    if me.name in seen: continue
    seen.add(me.name); n_mo += 1; A = A or arrays(me); co, li, st, to, mi, no, names = A
    if o.name.startswith("Stabbur"): f = np.nonzero(mi == names.index("Door"))[0]; p = np.concatenate([co[li[st[i]:st[i] + to[i]]] for i in f]); stairs(o.name, *A, float((p[:, 0].min() + p[:, 0].max()) / 2), -1.95, .95)
    hard = ~np.isin(mi, [i for i, n in enumerate(names) if n in LEAFY]); room = me.get("room")
    if room: hard[room[0]:room[1]] = False
    if hard.sum() < 2: continue
    # which faces hang together (corners at one spot), then which of those pieces touch
    key = np.unique(np.round(co * 1000).astype(np.int64), axis=0, return_inverse=True)[1].ravel(); fi = np.repeat(np.arange(len(st)), to); keep = hard[fi]; par = np.arange(key.max() + 1)
    def find(i):
        while par[i] != i: par[i] = par[par[i]]; i = par[i]
        return i
    for f in np.nonzero(hard)[0]:
        q = key[li[st[f]:st[f] + to[f]]]; a = find(q[0])
        for b in q[1:]: par[find(b)] = a
    root = np.array([find(k) for k in key]); used = np.zeros(len(co), bool); used[li[keep]] = True; R, inv = np.unique(root[used], return_inverse=True); lo = np.full((len(R), 3), 1e9); hi = -lo; np.minimum.at(lo, inv, co[used]); np.maximum.at(hi, inv, co[used]); P = [[] for _ in R]; n = len(R)
    if n < 2: continue
    ground = lo[:, 2] < max(lo[:, 2].min() + .30, .12); reach = ground.copy(); front = np.nonzero(reach)[0]; tol = .02
    while len(front):      # spread upward from the ground through everything that touches
        new = np.zeros(n, bool)
        for i in front: new |= ((lo <= hi[i] + tol) & (hi >= lo[i] - tol)).all(1)
        front = np.nonzero(new & ~reach)[0]; reach |= new
    F = np.nonzero(~reach & ((hi - lo).max(1) > .13))[0]
    if len(F): bad["loose"] += 1; mats = {}; [mats.setdefault(names[mi[fi[np.nonzero(root[li] == R[i])[0][0]]]], []).append(i) for i in F]; print("LOOSE", o.name, len(F), "parts:", "; ".join("%s x%d at (%.2f %.2f %.2f)" % (m, len(v), *((lo[v[0]] + hi[v[0]]) / 2)) for m, v in list(mats.items())[:4]))
print("STANDCHECK stairs looked at", n_st, "bad", bad["stairs"], "| models", n_mo, "with loose parts", bad["loose"], flush=True)
