# Lanternwake - build_boardingaxe.py
# The Boarding Axe: a sailor's axe for grappling, cutting rigging and climbing a hull. A flared, forge-black head with a
# ground edge, notches under the beard to snag ropes, a spike behind, iron straps down a scorched ash haft. The haft runs
# along y, the edge faces z; the right fist holds it at y 0.25 and the left at 0.03 (the item's Hold Position).
#   blender -b --factory-startup -P build_boardingaxe.py -- <unity folder> <blend file> <preview folder>
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import noise
from weapon_kit import *
from weapon_kit import _oval as oval_ring
out, blend, prev = sys.argv[sys.argv.index("--") + 1:][:3]
start(); axe_materials()
clamp = lambda x: max(0.0, min(1.0, x)); ease = lambda x: clamp(x) ** 2 * (3 - 2 * clamp(x))

# ---- Haft ----
HAFT = [(-0.0850, -0.0070, 0.0205, 0.0158), (-0.0780, -0.0064, 0.0228, 0.0172), (-0.0600, -0.0048, 0.0214, 0.0162), (-0.0300, -0.0018, 0.0178, 0.0142), (0.0100, 0.0000, 0.0172, 0.0138), (0.1000, 0.0010, 0.0190, 0.0148), (0.1800, 0.0008, 0.0184, 0.0146), (0.2500, 0.0000, 0.0172, 0.0140), (0.3400, 0.0000, 0.0180, 0.0142), (0.4300, 0.0000, 0.0192, 0.0140), (0.5150, 0.0000, 0.0196, 0.0140)]
def haft(y): return follow([(q[0], q[1]) for q in HAFT], y), follow([(q[0], q[2]) for q in HAFT], y), follow([(q[0], q[3]) for q in HAFT], y)
parts = [along_y([tuple(q) for q in smooth(HAFT, 3)], "Ash", 28, 2.3, 0.0)]
def wrap(y0, y1, pitch, mat, thick=0.0016, step=0.0024):
    """A strip wound round the haft, each turn lapping over the last."""
    rows = []; n = round((y1 - y0) / step)
    for i in range(n + 1):
        y = y0 + (y1 - y0) * i / n; z, d, w = haft(y); r = []
        for v, x in oval_ring(d, w, 30, 2.3):
            a = math.atan2(x, v); k = (y / pitch - a / (2 * math.pi)) % 1.0; up = 0 if i in (0, n) else thick * (0.45 + 0.75 * k); q = 1 + up / math.hypot(x, v); r.append(P(x * q, y, z + v * q))
        rows.append(r)
    return loft(rows, mat)
parts += [wrap(-0.0420, 0.0790, 0.0125, "Leather"), wrap(0.1960, 0.2960, 0.0125, "Leather")]
for y0, turns in ((-0.0450, 3), (0.0785, 4), (0.1930, 4), (0.2950, 5)):                                          # tarred cord, whipped round each end
    for k in range(turns):
        y = y0 + k * 0.0024; z, d, w = haft(y); parts.append(bar([(x, y, z + v) for v, x in oval_ring(d + 0.0010, w + 0.0010, 22, 2.3)], 0.0013, "Cord", 1, closed=True, smooth=False))
z, d, w = haft(-0.0700)
parts.append(along_y([(-0.0735, z, d + 0.0014, w + 0.0012), (-0.0725, z, d + 0.0022, w + 0.0020), (-0.0655, z + 0.0006, d + 0.0014, w + 0.0014), (-0.0645, z + 0.0006, d + 0.0002, w + 0.0002)], "Brass", 30, 2.3))    # a brass band at the foot

# ---- Head: the cheek runs from the eye out to a long curved edge ----
TOP = [(0.0, 0.5020), (0.18, 0.4985), (0.38, 0.4990), (0.60, 0.5120), (0.80, 0.5360), (0.93, 0.5590), (1.0, 0.5740)]
LOW = [(0.0, 0.4360), (0.18, 0.4400), (0.38, 0.4370), (0.60, 0.4180), (0.80, 0.3880), (0.93, 0.3640), (1.0, 0.3520)]
THICK = [(0.0, 0.0165), (0.12, 0.0120), (0.35, 0.0066), (0.65, 0.0044), (0.86, 0.0031), (1.0, 0.0024)]
U, V = 44, 26
def head(u, v):
    """Side view: u from the eye (0) to where the edge is ground, v from the beard (0) to the top horn (1)."""
    lo, hi = follow(LOW, u), follow(TOP, u)
    for at in (0.40, 0.50, 0.60): lo += 0.0052 * max(0.0, 1 - abs(u - at) / 0.036)                                # rope notches
    y = lo + (hi - lo) * v; bow = 0.1500 - 0.0440 * abs((y - 0.4640) / 0.110) ** 2.1
    if u > 0: z = 0.0120 + (bow - 0.0120) * u
    else: z = 0.0120
    return z, y, follow(THICK, u)
bm = bmesh.new(); grid = {}
for s in (1, -1):
    for i in range(U + 1):
        for j in range(V + 1):
            z, y, t = head(i / U, j / V); rim = min(j, V - j) / V; t *= 0.80 + 0.20 * ease(rim / 0.10)
            t += (noise.noise((z * 70, y * 70, s * 3.0)) * 0.00035 if 0 < i < U else 0)                          # hammer marks
            grid[s, i, j] = bm.verts.new(P(s * t, y, z))
quad = lambda *k: bm.faces.new([grid[q] for q in k])
for i in range(U):
    for j in range(V): quad((1, i, j), (1, i + 1, j), (1, i + 1, j + 1), (1, i, j + 1)); quad((-1, i, j), (-1, i, j + 1), (-1, i + 1, j + 1), (-1, i + 1, j))
    for j in (0, V): quad((1, i, j), (-1, i, j), (-1, i + 1, j), (1, i + 1, j))
for j in range(V): quad((1, 0, j), (1, 0, j + 1), (-1, 0, j + 1), (-1, 0, j)); quad((1, U, j), (-1, U, j), (-1, U, j + 1), (1, U, j + 1))
parts.append(finish(bm, "Forged"))
# The ground edge: a bright bevel whose inner line wanders a little, as a grindstone leaves it.
bm = bmesh.new(); rows = []
for j in range(61):
    v = j / 60; z, y, t = head(1.0, v); cy, cz = y - 0.4640, 1.0
    slope = -0.0440 * 2.1 * abs(cy / 0.110) ** 1.1 * (1 if cy > 0 else -1) / 0.110; n = Vector((1.0, -slope)).normalized()                      # outward (z, y)
    full = math.sin(math.pi * clamp(v)) ** 0.45; wide = (0.0125 + 0.0009 * noise.noise((v * 9, 1.3, 0.2))) * (0.03 + 0.97 * full); back = (-0.0022 + 0.0010 * noise.noise((v * 13, 4.1, 0.7))) * full
    a, b = (z + n[0] * back, y + n[1] * back), (z + n[0] * wide, y + n[1] * wide * 0.8); rows.append([bm.verts.new(P(s * h, q[1], q[0])) for q, s, h in ((a, 1, 0.00285), (b, 1, 0.00012), (b, -1, 0.00012), (a, -1, 0.00285))])
for a, b in zip(rows, rows[1:]):
    for k in range(4): bm.faces.new([a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]])
bm.faces.new(rows[0]); bm.faces.new(rows[-1][::-1]); parts.append(finish(bm, "Edge"))
# Eye, spike and the straps riveted down the haft.
parts += [
    loft([[P(x, y, 0.0 + v) for v, x in oval_ring(d, w, 32, 3.2)] for y, d, w in ((0.4320, 0.0232, 0.0170), (0.4335, 0.0248, 0.0184), (0.5045, 0.0248, 0.0184), (0.5060, 0.0232, 0.0170))], "Iron"),
    limb([(0, 0.4700, -0.0180, 0.0190, 0.0120), (0, 0.4715, -0.0380, 0.0112, 0.0082), (0, 0.4700, -0.0650, 0.0078, 0.0066), (0, 0.4630, -0.0950, 0.0050, 0.0044), (0, 0.4500, -0.1210, 0.0024, 0.0022), (0, 0.4400, -0.1340, 0.0005, 0.0005)], "Iron", 12, 4.5, 4),
    prism([(-0.0130, 0.5100), (-0.0130, 0.5185), (0.0130, 0.5185), (0.0130, 0.5100)], 0.0022, "Iron", 0.0005)]                                       # the wedge that locks the haft in
for s in (1, -1):
    parts.append(prism([(-0.0088, 0.4400), (0.0088, 0.4400), (0.0080, 0.3300), (0.0050, 0.3170), (0.0000, 0.3120), (-0.0050, 0.3170), (-0.0080, 0.3300)], 0.0036, "Iron", 0.0006, x=s * 0.0146))
    for y in (0.3270, 0.3680, 0.4110): parts.append(turned([(s * 0.0150, 0.0040), (s * 0.0168, 0.0040), (s * 0.0181, 0.0030), (s * 0.0186, 0.0014)], "Brass", y=y, at=0.0, axis='x', seg=18))
    parts.append(turned([(s * 0.0170, 0.0052), (s * 0.0190, 0.0052), (s * 0.0204, 0.0040), (s * 0.0209, 0.0018)], "Iron", y=0.4690, at=0.0, axis='x', seg=20))
Axe = group("BoardingAxe", parts)

FAST = bool(os.environ.get("LW_FAST")); SIZE = 1024 if FAST else 4096
unwrap([Axe], SIZE, {"Forged": 1.3, "Edge": 1.3, "Ash": 0.9, "Cord": 0.7}); bake([Axe], out, "BoardingAxe", SIZE, 6 if FAST else 24)
export([Axe], os.path.join(out, "BoardingAxe.fbx"))
studio(); outdoors(); os.makedirs(prev, exist_ok=True)
shot(os.path.join(prev, "side.png"), (1.70, 0.27, 0.05), (0, 0.235, 0.01), 75, (700, 1100))
shot(os.path.join(prev, "other.png"), (-0.62, 0.62, 0.42), (0, 0.400, 0.02), 60, (700, 1100))
shot(os.path.join(prev, "grip.png"), (0.55, 0.20, 0.10), (0, 0.130, 0.0), 60)
shot(os.path.join(prev, "blade.png"), (0.48, 0.52, 0.10), (0, 0.460, 0.03), 62)
bpy.ops.wm.save_as_mainfile(filepath=blend); print("DONE")
