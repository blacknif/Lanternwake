# Lanternwake - build_knife.py
# The Knife: a sailor's hunting knife after the Sheffield clip-point knives of the 1850s-80s. Stag handle between brass and
# leather washers, nickel silver guard, butt cap and shield, an etched blade. The fist holds it at 0, the point is up (y) and
# the edge faces away from you (z), as WeaponData.SwipePose swings it.
#   blender -b --factory-startup -P build_knife.py -- <unity folder> <blend file> <preview folder>
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import noise
from weapon_kit import *
from weapon_kit import _oval as oval_ring
out, blend, prev = sys.argv[sys.argv.index("--") + 1:][:3]
start(); knife_materials()
clamp = lambda x: max(0.0, min(1.0, x)); ease = lambda x: clamp(x) ** 2 * (3 - 2 * clamp(x))

# ---- The blade: strips from its back to its edge, each its own piece so the lines between them stay crisp ----
BACK = [(0.058, -0.0140), (0.100, -0.0143), (0.140, -0.0145), (0.166, -0.0145), (0.178, -0.0129), (0.192, -0.0111), (0.208, -0.0099), (0.224, -0.0096), (0.236, -0.0099), (0.2465, -0.0106)]
EDGE = [(0.058, 0.0118), (0.0795, 0.0118), (0.0835, 0.0152), (0.092, 0.0160), (0.130, 0.0165), (0.170, 0.0166), (0.190, 0.0150), (0.206, 0.0118), (0.221, 0.0066), (0.234, 0.0000), (0.2420, -0.0056), (0.2465, -0.0104)]
def along(line, y):
    pts = smooth(line, 8) if line is BACK else smooth(line, 6)
    for a, b in zip(pts, pts[1:]):
        if y <= b[0]: return a[1] + (b[1] - a[1]) * clamp((y - a[0]) / (b[0] - a[0] + 1e-9))
    return pts[-1][1]
ys = sorted(set([0.058, 0.064, 0.071, 0.077, 0.079, 0.080, 0.081, 0.082, 0.083, 0.084, 0.0855] + [0.0855 + k * 0.0035 for k in range(23)] + [0.166 + k * 0.0025 for k in range(29)] + [0.2388, 0.2412, 0.2432, 0.2447, 0.2458, 0.2465]))
def ring(y):
    """[(z, half thickness)] from the back to the edge at this height: back, false edge, groove, start of the bevel, honed edge."""
    b, e = along(BACK, y), along(EDGE, y); w = max(e - b, 1e-5)
    t = 0.0025 - 0.0014 * clamp((y - 0.08) / 0.165) ** 1.6; t = min(t, w * 0.34)
    g = ease((y - 0.0795) / 0.005)                                  # past the plain block at the guard, where the grinding starts
    f = ease((y - 0.163) / 0.012)                                   # along the clip: the back thins to a false edge
    start_z = b + w * (0.40 + 0.02 * f)
    hone = min(0.0011, w * 0.10)
    deep = 0.00085 * ease((y - 0.0870) / 0.009) * ease((0.1600 - y) / 0.009); wide = 0.0021 * (0.3 + 0.7 * deep / 0.00085)
    mid = b + 0.0058
    if f > 0: mid = b + 0.0058 + (w * 0.24 - 0.0058) * f
    groove = [(mid + wide * math.cos(math.pi * (1 - k / 6)), t - deep * math.sin(math.pi * k / 6) ** 1.2) for k in range(7)]
    false = b + min(0.0009 + (w * 0.19 - 0.0009) * f, w * 0.19)
    return [[(b, t * (0.78 - 0.60 * f)), (false, t)], [(false, t), groove[0]], groove, [groove[-1], (start_z, t)],
            [(start_z, t), (start_z + (e - hone - start_z) * 0.5, t + (0.00042 - t) * 0.5 * g), (e - hone, t + (0.00042 - t) * g)], [(e - hone, t + (0.00042 - t) * g), (e, t * 0.86 * (1 - g) + 0.00004)]]
bm = bmesh.new(); R = [ring(y) for y in ys]
def sheet(rows, mat):
    vs = [[bm.verts.new(p) for p in r] for r in rows]
    for a, b in zip(vs, vs[1:]):
        for i in range(len(a) - 1):
            q = [a[i], a[i + 1], b[i + 1], b[i]]
            f = bm.faces.new(q); f.material_index = mat
for s in (1, -1):
    for k in range(6): sheet([[P(s * h, y, z) for z, h in (r[k] if s > 0 else r[k][::-1])] for y, r in zip(ys, R)], 1 if k == 5 else 0)
sheet([[P(-r[0][0][1], y, r[0][0][0]), P(r[0][0][1], y, r[0][0][0])] for y, r in zip(ys, R)], 0)                 # the back
sheet([[P(r[5][1][1], y, r[5][1][0]), P(-r[5][1][1], y, r[5][1][0])] for y, r in zip(ys, R)], 1)                 # the edge itself
blade = bpy.data.meshes.new("part"); bm.normal_update(); bm.to_mesh(blade); bm.free()
blade = bpy.data.objects.new("part", blade); bpy.context.scene.collection.objects.link(blade)
for m in ("Blade", "Edge"): blade.data.materials.append(MATS[m])

# ---- Handle: a length of antler, swelling in the palm, never quite even ----
HANDLE = [(-0.0500, -0.0004, 0.0142, 0.0118), (-0.0420, 0.0000, 0.0150, 0.0125), (-0.0280, 0.0004, 0.0152, 0.0128), (-0.0100, 0.0008, 0.0161, 0.0138), (0.0080, 0.0006, 0.0163, 0.0140), (0.0240, 0.0000, 0.0152, 0.0130), (0.0380, -0.0004, 0.0139, 0.0118), (0.0460, -0.0004, 0.0136, 0.0114)]
rings = []
for y, z, d, w in smooth(HANDLE, 5):
    r = []
    for v, x in oval_ring(d, w, 48, 2.2):
        a = math.atan2(x, v); k = noise.noise((math.cos(a) * 2.6, y * 34, math.sin(a) * 2.6)) * 0.0010 + noise.noise((math.cos(a) * 7, y * 70 + 9, math.sin(a) * 7)) * 0.0005
        k *= ease((0.046 - y) / 0.008) * ease((y + 0.050) / 0.008); q = 1 + k / math.hypot(x, v); r.append(P(x * q, y, z + v * q))
    rings.append(r)
washer = lambda y0, y1, d, w, mat, b=0.0003: along_y([(y0, -0.0004, d, w), (y1, -0.0004, d, w)], mat, 36, 2.2, b)
parts = [blade, loft(rings, "Stag"),
    washer(0.0455, 0.0473, 0.0142, 0.0120, "Brass"), washer(0.0473, 0.0497, 0.0139, 0.0117, "Leather"), washer(0.0497, 0.0509, 0.0142, 0.0120, "Brass"), washer(0.0509, 0.0533, 0.0139, 0.0117, "Leather"),
    washer(-0.0513, -0.0498, 0.0147, 0.0123, "Brass"), washer(-0.0537, -0.0513, 0.0144, 0.0120, "Leather"),
    # The butt cap, domed, with a hole through it for a lanyard.
    along_y([(-0.0537, -0.0004, 0.0150, 0.0126), (-0.0550, -0.0004, 0.0154, 0.0130), (-0.0575, -0.0004, 0.0146, 0.0122), (-0.0625, -0.0004, 0.0148, 0.0123), (-0.0655, -0.0004, 0.0135, 0.0112), (-0.0676, -0.0004, 0.0102, 0.0084), (-0.0685, -0.0004, 0.0052, 0.0042)], "Nickel", 36, 2.2),
    turned([(-0.0128, 0.0024), (0.0128, 0.0024)], "Bore", y=-0.0605, at=-0.0004, axis='x', seg=16)]
for s in (1, -1):
    parts.append(turned([(s * 0.0112, 0.0036), (s * 0.0131, 0.0036), (s * 0.0135, 0.0030), (s * 0.0131, 0.0024)], "Nickel", y=-0.0605, at=-0.0004, axis='x', seg=22))
    # Two pins, and the shield let into the antler between them.
    for y, w in ((0.0310, 0.0124), (-0.0330, 0.0127)): parts.append(turned([(s * 0.009, 0.0019), (s * (w + 0.0006), 0.0019), (s * (w + 0.0011), 0.0011)], "Nickel", y=y, at=0.0, axis='x', seg=16))
    parts.append(prism([(-0.0052, 0.0085), (-0.0028, 0.0078), (0.0006, 0.0098), (0.0040, 0.0078), (0.0064, 0.0085), (0.0060, 0.0000), (0.0040, -0.0052), (0.0006, -0.0085), (-0.0028, -0.0052), (-0.0048, 0.0000)], 0.0040, "Nickel", 0.0004, x=s * 0.0128))
# Guard: an oval plate drawn out to a rounded finger rest on the edge side and a small one behind.
def plate(y, k):
    r = []
    for i in range(56):
        a = i * 2 * math.pi / 56; c, q = math.cos(a), math.sin(a)
        front = c > 0; long = 0.0285 if front else 0.0215
        z = long * c; belly = 0.0135 * math.sqrt(max(0, 1 - (z / 0.0190) ** 2)) if abs(z) < 0.0190 else 0
        lobe_at = (long - 0.0052) * (1 if front else -1); lobe = math.sqrt(max(0, 0.0052 ** 2 - (z - lobe_at) ** 2)) if abs(z - lobe_at) < 0.0052 else 0
        r.append(P(math.copysign(max(belly, lobe, 0.0036 if abs(z) < abs(lobe_at) else 0), q) * k if abs(q) > 1e-6 else 0, y - 0.0016 * (abs(z) / 0.0285) ** 2 * (1 if front else -0.3), z * (1 - (1 - k) * 0.35) - 0.0006))
    return r
parts.append(loft([plate(0.0533, 0.90), plate(0.0540, 1.0), plate(0.0569, 1.0), plate(0.0576, 0.90)], "Nickel"))
parts.append(along_y([(0.0570, -0.0008, 0.0150, 0.0056), (0.0592, -0.0008, 0.0146, 0.0050), (0.0598, -0.0008, 0.0140, 0.0044)], "Nickel", 32, 3.6))              # the collar the blade comes out of
Knife = group("Knife", parts)

FAST = bool(os.environ.get("LW_FAST")); SIZE = 1024 if FAST else 4096
unwrap([Knife], SIZE, {"Blade": 1.25, "Edge": 1.2, "Stag": 1.1}); bake([Knife], out, "Knife", SIZE, 6 if FAST else 24)
export([Knife], os.path.join(out, "Knife.fbx"))

studio(); outdoors(); os.makedirs(prev, exist_ok=True)
shot(os.path.join(prev, "side.png"), (0.75, 0.10, 0.02), (0, 0.088, 0.0), 75, (700, 1100))
shot(os.path.join(prev, "other.png"), (-0.62, 0.20, 0.35), (0, 0.088, 0.0), 75, (700, 1100))
shot(os.path.join(prev, "grip.png"), (0.24, 0.05, 0.07), (0, 0.010, 0.0), 70)
shot(os.path.join(prev, "blade.png"), (0.24, 0.13, 0.03), (0, 0.125, 0.0), 70)
bpy.ops.wm.save_as_mainfile(filepath=blend)
print("DONE")
