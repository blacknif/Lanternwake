# Lanternwake - build_cutlass.py
# The Cutlass: a pirate's broad curved blade of the 1700s with a brass scallop-shell guard. The fist holds it at 0, the
# point is up (y) and the edge faces away from you (z), as WeaponData.SwipePose swings it. Blade 72 cm, as in museums.
#   blender -b --factory-startup -P build_cutlass.py -- <unity folder> <blend file> <preview folder>
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from weapon_kit import *
from weapon_kit import _oval as oval_ring
out, blend, prev = sys.argv[sys.argv.index("--") + 1:][:3]
start(); cutlass_materials()
clamp = lambda x: max(0.0, min(1.0, x)); ease = lambda x: clamp(x) ** 2 * (3 - 2 * clamp(x))

# ---- Blade: broadening towards the point, its last part clipped and sharp on both sides ----
BACK = [(0.070, -0.0165), (0.200, -0.0160), (0.340, -0.0190), (0.480, -0.0262), (0.600, -0.0372), (0.655, -0.0440), (0.690, -0.0470), (0.725, -0.0520), (0.760, -0.0600), (0.788, -0.0690)]
EDGE = [(0.070, 0.0175), (0.200, 0.0182), (0.340, 0.0165), (0.480, 0.0125), (0.590, 0.0062), (0.655, -0.0010), (0.700, -0.0110), (0.735, -0.0265), (0.765, -0.0470), (0.788, -0.0688)]
def ring(y):
    b, e = follow(BACK, y), follow(EDGE, y); w = max(e - b, 1e-5)
    t = min(0.0036 - 0.0021 * clamp((y - 0.08) / 0.70), w * 0.30)
    g, f = ease((y - 0.094) / 0.012), ease((y - 0.650) / 0.018)
    start_z = b + w * (0.42 + 0.04 * f); hone = min(0.0017, w * 0.09)
    deep = 0.0011 * ease((y - 0.105) / 0.02) * ease((0.625 - y) / 0.03); wide = 0.0030 * (0.35 + 0.65 * deep / 0.0011); mid = b + 0.0080 + (w * 0.26 - 0.0080) * f
    groove = [(mid + wide * math.cos(math.pi * (1 - k / 6)), t - deep * math.sin(math.pi * k / 6) ** 1.2) for k in range(7)]
    false = b + min(0.0012 + (w * 0.20 - 0.0012) * f, w * 0.20); lip = t + (0.00055 - t) * g
    return [[(b, t * (0.80 - 0.70 * f)), (false, t)], [(false, t), groove[0]], groove, [groove[-1], (start_z, t)],
            [(start_z, t), ((start_z + e - hone) / 2, (t + lip) / 2), (e - hone, lip)], [(e - hone, lip), (e, t * 0.86 * (1 - g) + 0.00005)]]
ys = [0.070, 0.082, 0.092] + [0.094 + k * 0.002 for k in range(7)] + [0.112 + k * 0.012 for k in range(45)] + [0.650 + k * 0.0045 for k in range(30)] + [0.7835, 0.7860, 0.7875, 0.7880]
blade = ground_blade(sorted(set(ys)), ring, ["Blade"] * 5 + ["Edge"])

# ---- Grip: leather over a corded core, bound with brass wire down the hollows ----
TURNS, GY0, GY1 = 9, -0.0580, 0.0600
def core(y):
    k = (y - GY0) / (GY1 - GY0); swell = math.sin(math.pi * clamp(k)) ; return 0.0148 + 0.0022 * swell, 0.0122 + 0.0016 * swell, 0.0004 + 0.0012 * swell
rings = []
for i in range(91):
    y = GY0 + (GY1 - GY0) * i / 90; d, w, z = core(y); r = []
    for v, x in oval_ring(d, w, 32, 2.2):
        a = math.atan2(x, v); k = abs(math.sin((y - GY0) / (GY1 - GY0) * TURNS * math.pi - a / 2)); q = 1 + (0.0014 * k ** 0.6 - 0.0010) / math.hypot(x, v); r.append(P(x * q, y, z + v * q))
    rings.append(r)
wire = []
for i in range(TURNS * 18 + 1):
    a = i * 2 * math.pi / 18; y = GY0 + (GY1 - GY0) * i / (TURNS * 18); d, w, z = core(y); c, q = math.cos(a), math.sin(a); R = 1 / ((abs(c) / d) ** 2.2 + (abs(q) / w) ** 2.2) ** (1 / 2.2); wire.append((q * R, y, z + c * R))
parts = [blade, loft(rings, "Grip"), bar(wire, 0.00075, "Brass", 1, smooth=False),
    along_y([(-0.0590, 0.0004, 0.0156, 0.0130), (-0.0560, 0.0004, 0.0162, 0.0136), (-0.0545, 0.0004, 0.0156, 0.0130)], "Shell", 32, 2.2),
    along_y([(0.0560, 0.0004, 0.0154, 0.0128), (0.0575, 0.0004, 0.0162, 0.0136), (0.0625, 0.0004, 0.0162, 0.0136)], "Shell", 32, 2.2),
    # Pommel: a ribbed cap with a button on top.
    loft([[P(q * math.sin(a) * w, y, z + q * math.cos(a) * d) for a in [k * math.pi / 32 for k in range(64)] for q in [1 + rib * math.cos(16 * a)]]
          for y, z, d, w, rib in ((-0.0585, 0.0004, 0.0150, 0.0130, 0), (-0.0610, 0.0004, 0.0178, 0.0158, 0.02), (-0.0660, 0.0004, 0.0190, 0.0170, 0.03), (-0.0725, 0.0000, 0.0170, 0.0152, 0.03), (-0.0770, -0.0004, 0.0118, 0.0106, 0.02), (-0.0785, -0.0004, 0.0060, 0.0054, 0))], "Shell"),
    along_y([(-0.0780, -0.0004, 0.0050, 0.0046), (-0.0800, -0.0004, 0.0058, 0.0053), (-0.0820, -0.0004, 0.0050, 0.0046), (-0.0828, -0.0004, 0.0028, 0.0026)], "Shell", 20, 2.0),
    along_y([(0.0690, 0.0004, 0.0205, 0.0070), (0.0755, 0.0004, 0.0198, 0.0062), (0.0765, 0.0004, 0.0186, 0.0052)], "Shell", 32, 3.6)]                      # collar round the blade's root
# The shell: a dished scallop, wider to the front, its ribs fanning out from the blade.
RIBS, SEG = 22, 176
def dish(t, under):
    r = []
    for i in range(SEG):
        a = i * 2 * math.pi / SEG; c, s = math.cos(a), math.sin(a)
        far = 0.0600 if c > 0 else 0.0400; R = 1 / ((abs(c) / far) ** 2.2 + (abs(s) / 0.0470) ** 2.2) ** (1 / 2.2); R *= 1 + 0.035 * abs(math.cos(a * RIBS / 2)) ** 0.7 * t ** 2
        lift = 0.0016 * (abs(math.cos(a * RIBS / 2)) ** 0.8 - 0.5) * ease((t - 0.25) / 0.4)
        r.append(P(R * t * s, 0.0700 - 0.0230 * t ** 2.2 + lift - (0.0022 if under else 0), R * t * c))
    return r
steps = [0.16, 0.30, 0.42, 0.54, 0.66, 0.78, 0.89, 0.965, 1.0]
parts.append(loft([dish(t, False) for t in steps] + [dish(t, True) for t in reversed(steps)], "Shell"))
rim = [(0.0470 * 1.0, 0, 0)]
# Knuckle bow, from the shell round your fingers to the pommel; a curl behind.
parts.append(limb([(0, 0.0500, 0.0540, 0.0030, 0.0085), (0, 0.0380, 0.0625, 0.0024, 0.0072), (0, 0.0140, 0.0665, 0.0022, 0.0062), (0, -0.0160, 0.0630, 0.0022, 0.0060), (0, -0.0440, 0.0500, 0.0023, 0.0062), (0, -0.0610, 0.0310, 0.0026, 0.0066), (0, -0.0680, 0.0150, 0.0030, 0.0070)], "Shell", 14, 3.2, 5))
for y, z in ((0.0140, 0.0690), (0.0195, 0.0688), (0.0085, 0.0685)): parts.append(turned([(-0.0066, 0.0016), (0.0066, 0.0016)], "Shell", y=y, at=z - 0.0012, axis='x', seg=12))                             # three turned beads on the bow
parts.append(limb([(0, 0.0560, -0.0330, 0.0034, 0.0056), (0, 0.0480, -0.0460, 0.0030, 0.0050), (0, 0.0360, -0.0520, 0.0027, 0.0046), (0, 0.0270, -0.0470, 0.0026, 0.0046), (0, 0.0290, -0.0400, 0.0030, 0.0050)], "Shell", 12, 3.0, 5))
parts.append(turned([(-0.0062, 0.0026), (-0.0054, 0.0040), (0.0054, 0.0040), (0.0062, 0.0026)], "Shell", y=0.0305, at=-0.0405, axis='x', seg=18))
Cutlass = group("Cutlass", parts)

FAST = bool(os.environ.get("LW_FAST")); SIZE = 1024 if FAST else 4096
unwrap([Cutlass], SIZE, {"Blade": 1.0, "Edge": 1.0, "Grip": 0.9}); bake([Cutlass], out, "Cutlass", SIZE, 6 if FAST else 24)
export([Cutlass], os.path.join(out, "Cutlass.fbx"))
studio(); outdoors(); os.makedirs(prev, exist_ok=True)
shot(os.path.join(prev, "side.png"), (2.2, 0.38, 0.05), (0, 0.352, 0.0), 75, (600, 1100))
shot(os.path.join(prev, "other.png"), (-0.40, 0.25, -0.28), (0, 0.020, 0.0), 60, (700, 1100))
shot(os.path.join(prev, "grip.png"), (0.38, 0.13, 0.22), (0, 0.010, 0.008), 65)
shot(os.path.join(prev, "blade.png"), (0.45, 0.22, 0.05), (0, 0.200, 0.0), 70)
bpy.ops.wm.save_as_mainfile(filepath=blend); print("DONE")
