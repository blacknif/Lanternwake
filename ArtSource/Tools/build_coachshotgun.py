# Lanternwake - build_coachshotgun.py
# The Coach Shotgun: a short late-1800s side-by-side hammer gun, built to CoachGun.cs' measurements (hinge,
# chambers, fore-end). Moving parts: Barrels (hinge) > Shell_L, Shell_R; Hammer_L, Hammer_R; Trigger_L, Trigger_R.
# Also its loose shell (CoachShotgunRound: Case + Bullet, where "Bullet" is the folded end a spent shell has lost) and
# one pellet (CoachShotgunBullet).
#   blender -b --factory-startup -P build_coachshotgun.py -- <unity folder> <blend file> <preview folder>
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from weapon_kit import *
out, blend, prev = sys.argv[sys.argv.index("--") + 1:][:3]
start(); shotgun_materials()

HINGE = (0, 0.036, 0.112)            # low and forward of the chambers, so they rise clear of the action when it opens
CX, CY, CZ = 0.012, 0.062, 0.08      # chambers: +-CX
MUZZLE = 0.58
SIDES = (-1, 1)                       # left, right

# Shapes after real hammer coach guns (looked up 22 Dec): one flowing stock with a curved grip, teardrop side plates let into
# the wood, S-curved outside hammers, a round "ball" behind each barrel, plain tubes with a rib between them.
# Materials after the same photos: blued barrels, colour case-hardened action, aged steel hammers and guard, oiled walnut.
walnut("Grip", (-0.030, 0.0050, 0.0360, 0.0190, 55), decals=[("lantern", 'x', (-0.196, -0.012), (0.0165, 0.0225))])
walnut("Fore", (0.110, 0.0010, 0.0560, 0.0105, 2))      # in the barrels' own space

# ---- What stays still: stock, action, guard ----
frame = [
    stock([(0.050, 0.0722, 0.050, 0.0290, 0.0216, 3.6), (0.022, 0.0728, 0.022, 0.0262, 0.0224, 3.6), (-0.004, 0.0712, 0.0100, 0.0228, 0.0226, 3.6), (-0.021, 0.0655, 0.0070, 0.0130, 0.0222, 3.3),
           (-0.036, 0.0550, 0.0015, -0.0020, 0.0204, 2.8), (-0.050, 0.0445, -0.0060, -0.0170, 0.0184, 2.5), (-0.063, 0.0378, -0.0165, -0.0325, 0.0178, 2.4), (-0.076, 0.0350, -0.0320, -0.0415, 0.0178, 2.3),
           (-0.089, 0.0342, -0.0510, -0.0425, 0.0181, 2.3), (-0.102, 0.0335, -0.0730, -0.0360, 0.0186, 2.3), (-0.118, 0.0322, -0.0980, -0.0322, 0.0194, 2.3), (-0.147, 0.0295, -0.1380, -0.0385, 0.0202, 2.3),
           (-0.200, 0.0255, -0.1980, -0.0595, 0.0210, 2.3), (-0.262, 0.0210, -0.2620, -0.0850, 0.0214, 2.3)], "Grip"),
    along_z([(-0.2600, -0.0318, 0.0540, 0.0222), (-0.2680, -0.0322, 0.0540, 0.0222), (-0.2725, -0.0326, 0.0510, 0.0190)], "Horn", 26, e=2.3, bevel=0.0012),
    prism([(0.046, 0.0480), (0.078, 0.0480), (0.108, 0.0480), (0.119, 0.0440), (0.1235, 0.0360), (0.119, 0.0285), (0.110, 0.0240), (0.046, 0.0225)], 0.0440, "Case", 0.0024, segs=3),     # the bar under the barrels
    prism([(0.050, 0.0450), (0.050, 0.0730), (0.0560, 0.0752), (0.0780, 0.0757), (0.0780, 0.0450)], 0.0260, "Case", 0.0012),                                           # the flat face the barrels shut against
    prism([(0.060, 0.0700), (0.060, 0.0757), (0.024, 0.0752), (-0.004, 0.0735), (-0.022, 0.0672), (-0.0350, 0.0582), (-0.0470, 0.0482), (-0.0460, 0.0440), (-0.0200, 0.0620), (0.0, 0.0670)], 0.0100, "Case", 0.0010),                    # strap down the back of the wood
    prism([(0.050, 0.0225), (0.050, 0.0290), (0.006, 0.0270), (0.010, 0.0205)], 0.0190, "Case", 0.0012),                                                               # plate the triggers come through
    limb([(0, 0.0772, 0.0440, 0.0016, 0.0052), (0, 0.0780, 0.0300, 0.0020, 0.0050), (0.0003, 0.0776, 0.0100, 0.0020, 0.0032), (0.0012, 0.0766, -0.0030, 0.0021, 0.0036),
          (0.0026, 0.0752, -0.0145, 0.0026, 0.0066), (0.0030, 0.0744, -0.0220, 0.0018, 0.0050)], "Steel", 14, 2.6),                                                         # the top lever, its thumb pad to the right
    limb([(0, 0.0255, 0.0690, 0.0016, 0.0052), (0, 0.0100, 0.0702, 0.0012, 0.0049), (0, -0.0060, 0.0622, 0.0011, 0.0046), (0, -0.0137, 0.0440, 0.0011, 0.0046), (0, -0.0130, 0.0240, 0.0012, 0.0045), (0, -0.0066, 0.0098, 0.0014, 0.0043),
          (0, -0.0092, 0.0012, 0.0014, 0.0041), (0, -0.0205, -0.0078, 0.0013, 0.0038), (0, -0.0318, -0.0150, 0.0010, 0.0026)], "Steel", 14, 3.4, 4),                    # flat strap guard, its tail let into the grip
    along_y([(-0.0370, -0.0405, 0.0150, 0.0132), (-0.0422, -0.0405, 0.0142, 0.0126), (-0.0436, -0.0405, 0.0112, 0.0098)], "Horn", 24, 2.2, 0.0006),                         # black cap under the grip
    along_y([(-0.0430, -0.0405, 0.0030, 0.0030), (-0.0442, -0.0405, 0.0026, 0.0026)], "Bright", 14, 2.0),
    prism([(-0.0305, 0.0595), (-0.0318, 0.0640), (-0.0345, 0.0630), (-0.0400, 0.0575), (-0.0408, 0.0535)], 0.0066, "Bright", 0.0008),                                            # the safety's slide
    bar([(0, -0.0590, -0.2100), (0, -0.0700, -0.2100)], 0.0024, "Steel", 2, smooth=False),
    bar([(0.0082 * math.cos(k * math.pi / 5), -0.0765 + 0.0082 * math.sin(k * math.pi / 5), -0.2100) for k in range(10)], 0.0011, "Steel", 2, closed=True),                    # sling ring
    prism([(0.0800, 0.0470), (0.0800, 0.0483), (0.1000, 0.0483), (0.1000, 0.0470)], 0.0100, "Bore", 0),                                                                          # slot the barrels' hook drops into
]
for k in range(3): frame.append(bar([(-0.0028, 0.0628 - k * 0.0018, -0.0350 - k * 0.0017), (0.0028, 0.0628 - k * 0.0018, -0.0350 - k * 0.0017)], 0.00045, "Bore", 1, smooth=False))
for y in (0.004, -0.066): frame.append(turned([(-0.2700, 0.0036), (-0.2730, 0.0036), (-0.2736, 0.0026)], "Bright", 0, y, seg=16))                                      # butt plate screws
for k in range(13): frame.append(bar([(-0.0125, 0.0070 - k * 0.0058 - 0.0060, -0.2727), (0.0125, 0.0070 - k * 0.0058 - 0.0060, -0.2727)], 0.0006, "Bore", 1, smooth=False)) # and its ridges
PLATE = [tuple(p) for p in smooth([(-0.0250, 0.0430), (-0.0225, 0.0490), (-0.0140, 0.0545), (-0.0010, 0.0585), (0.0150, 0.0600), (0.0360, 0.0590), (0.0455, 0.0545), (0.0540, 0.0474), (0.0660, 0.0452), (0.1040, 0.0450), (0.1145, 0.0425),
         (0.1195, 0.0360), (0.1145, 0.0295), (0.1040, 0.0268), (0.0600, 0.0268), (0.0150, 0.0275), (-0.0040, 0.0302), (-0.0170, 0.0345), (-0.0230, 0.0385), (-0.0249, 0.0428)], 2)][:-1]
def inset(d):   # the plate's outline drawn in by d, for the engraved line
    out = []
    for i, (z, y) in enumerate(PLATE):
        a, b = Vector(PLATE[i - 1]), Vector(PLATE[(i + 1) % len(PLATE)]); t = (b - a).normalized(); out.append((z + t[1] * d, y - t[0] * d))
    return out
PIVOT = (0.0120, 0.0460)              # the hammers' screw (z, y)
for k in range(5): frame.append(bar([(0.0024 - 0.0044, 0.0781 - k * 0.0003, -0.0095 - k * 0.0022), (0.0024 + 0.0044, 0.0781 - k * 0.0003, -0.0095 - k * 0.0022)], 0.0004, "Bore", 1, smooth=False))
LIP = [(z, y) for z, y in inset(-0.0036) if z < 0.0460]
low, high = min((p for p in LIP if p[1] < 0.040), key=lambda p: -p[0]), min((p for p in LIP if p[1] > 0.040), key=lambda p: -p[0])
for s in SIDES:
    x = s * 0.012
    frame.append(prism(LIP, 0.0052, "Walnut", 0.0016, x=s * 0.0209, segs=3))                                                               # the wood stands proud round the plate
    frame.append(limb([(s * 0.0186, 0.0402, -0.0262, 0.0040, 0.0026), (s * 0.0171, 0.0352, -0.0335, 0.0042, 0.0028), (s * 0.0158, 0.0285, -0.0420, 0.0008, 0.0020)], "Walnut", 16, 2.2))   # the carved drop behind it
    for z, y in ((-0.0085, 0.0385), (-0.0020, 0.0360), (-0.0105, 0.0510), (0.0550, 0.0400), (0.1000, 0.0405)): frame.append(turned([(s * 0.0220, 0.0013), (s * 0.02445, 0.0013), (s * 0.0247, 0.0008)], "Bright", y=y, at=z, axis='x', seg=12))   # lock pins
    frame.append(turned([(0.0430, 0.0030), (0.0450, 0.0078), (0.0490, 0.0116), (0.0550, 0.0141), (0.0620, 0.0151), (0.0780, 0.0153)], "Ball", x, CY, seg=30))                 # the ball behind each barrel
    frame.append(turned([(0.0715, 0.0022), (0.0783, 0.0022)], "Bore", x, CY, seg=10))                                                       # firing pin hole
    frame.append(turned([(0.0400, 0.0024), (0.0406, 0.0030), (0.0440, 0.0030), (0.0445, 0.0042), (0.0500, 0.0042)], "Bright", s * 0.0135, 0.0680, seg=12))                    # the pin the hammer hits
    frame.append(prism(PLATE, 0.0040, "Plate", 0.0010, x=s * 0.0222, segs=3))
    frame.append(bar([(s * 0.0242, y, z) for z, y in inset(0.0026)], 0.00035, "Bore", 1, closed=True, smooth=False))                         # engraved line round the plate
    for z, y, r, t in ((HINGE[2], HINGE[1], 0.0054, 65), (0.0820, 0.0360, 0.0024, 20), (-0.0165, 0.0440, 0.0022, 110), (0.0400, 0.0350, 0.0022, 145)): frame += screw(s, 0.0240, y, z, r, turn=t)
    frame.append(bar([(s * 0.0243, HINGE[1] + 0.0066 * math.sin(k * math.pi / 8), HINGE[2] + 0.0066 * math.cos(k * math.pi / 8)) for k in range(16)], 0.00035, "Bore", 1, closed=True, smooth=False))
Frame = group("Frame", frame)

def hammer(s):
    """An S-curved hammer: a round boss on the plate, a neck curving in over the wood to the pin, a curled thumb spur."""
    z, y = PIVOT; X = lambda v: s * v
    return [turned([(X(0.0243), 0.0082), (X(0.0300), 0.0082), (X(0.0308), 0.0072)], "Steel", y=y, at=z, axis='x', seg=26),
            turned([(X(0.0300), 0.0046), (X(0.0316), 0.0046), (X(0.0322), 0.0036)], "Bright", y=y, at=z, axis='x', seg=18), slot(X(0.0321), y, z, 0.0033, 40), bar([(X(0.0308), y + 0.0062 * math.sin(k * math.pi / 8), z + 0.0062 * math.cos(k * math.pi / 8)) for k in range(16)], 0.00040, "Bore", 1, closed=True, smooth=False),
            limb([(X(0.0275), y + 0.002, z - 0.001, 0.0083, 0.0035), (X(0.0276), y + 0.0100, z - 0.0030, 0.0065, 0.0035), (X(0.0268), y + 0.0180, z - 0.0010, 0.0057, 0.0037), (X(0.0235), y + 0.0255, z + 0.0060, 0.0060, 0.0042),
                  (X(0.0180), y + 0.0282, z + 0.0160, 0.0065, 0.0050), (X(0.0145), y + 0.0250, z + 0.0240, 0.0060, 0.0052), (X(0.0135), y + 0.0222, z + 0.0282, 0.0055, 0.0050)], "Steel", 14),
            limb([(X(0.0222), y + 0.0250, z + 0.0085, 0.0050, 0.0040), (X(0.0215), y + 0.0330, z + 0.0050, 0.0037, 0.0035), (X(0.0212), y + 0.0400, z - 0.0020, 0.0030, 0.0038), (X(0.0212), y + 0.0435, z - 0.0110, 0.0026, 0.0050),
                  (X(0.0212), y + 0.0462, z - 0.0180, 0.0024, 0.0054), (X(0.0212), y + 0.0505, z - 0.0215, 0.0018, 0.0047)], "Steel", 14)] \
         + [bar([(X(0.0212) - 0.0040, y + 0.0452 + k * 0.00055, z - 0.0085 - k * 0.0016), (X(0.0212) + 0.0040, y + 0.0452 + k * 0.00055, z - 0.0085 - k * 0.0016)], 0.00045, "Bore", 1, smooth=False) for k in range(6)]
Hammers = [group("Hammer_" + n, hammer(s), (s * 0.0275, PIVOT[1], PIVOT[0])) for n, s in zip("LR", SIDES)]
Triggers = [group("Trigger_" + n, [limb([(s * 0.0035, 0.0280, z, 0.0042, 0.0026), (s * 0.0035, 0.0170, z + 0.0004, 0.0030, 0.0026), (s * 0.0035, 0.0070, z - 0.0016, 0.0022, 0.0028), (s * 0.0035, -0.0010, z + 0.0006, 0.0018, 0.0030),
                                                 (s * 0.0035, -0.0060, z + 0.0050, 0.0013, 0.0026)], "Steel", 12)], (s * 0.0035, 0.026, z)) for n, s, z in (("L", -1, 0.027), ("R", 1, 0.047))]

# ---- What tips down: the barrels, their ribs and the fore-end ----
tubes = []
for s in SIDES:
    x = s * CX
    t = turned([(CZ + 0.0005, 0.0146), (CZ + 0.0015, 0.0151), (CZ + 0.0520, 0.0149), (CZ + 0.0530, 0.0142), (CZ + 0.0900, 0.0133), (CZ + 0.2200, 0.0121), (MUZZLE - 0.0010, 0.0116), (MUZZLE, 0.0108)], "Iron", x, CY, seg=32)
    apply(t)
    cut(t, [turned([(CZ - 0.01, 0.0100), (CZ + 0.063, 0.0100), (CZ + 0.067, 0.0088), (MUZZLE + 0.02, 0.0088)], "Bore", x, CY, seg=24)]
           + ([prism([(CZ - 0.01, 0.0), (CZ - 0.01, 0.12), (MUZZLE + 0.02, 0.12), (MUZZLE + 0.02, 0.0)], 0.06, "Iron", 0, x=-s * 0.03)]))   # each tube stops at the middle, where they join
    tubes.append(t)
top = tubes + [
    prism([(CZ + 0.0005, 0.0660), (CZ + 0.0005, 0.0757), (CZ + 0.060, 0.0752), (CZ + 0.120, 0.0728), (MUZZLE - 0.004, 0.0722), (MUZZLE - 0.004, 0.0660)], 0.0098, "Rib", 0.0010),    # sighting rib, dipping between the barrels
    prism([(CZ + 0.0005, 0.0490), (CZ + 0.0005, 0.0580), (MUZZLE - 0.004, 0.0580), (MUZZLE - 0.004, 0.0535), (0.330, 0.0525), (0.140, 0.0490)], 0.0110, "Iron", 0.0008),
    prism([(0.0690, 0.0759), (0.0690, 0.0776), (0.0720, 0.0782), (0.0880, 0.0776), (0.0880, 0.0745), (0.0805, 0.0759)], 0.0072, "Iron", 0.0007),                             # the rib runs back over the action to lock it
    prism([(0.0820, 0.0500), (0.0820, 0.0400), (0.0850, 0.0375), (0.0900, 0.0375), (0.0900, 0.0415), (0.0930, 0.0440), (0.0980, 0.0440), (0.0980, 0.0500)], 0.0082, "Bright", 0.0007), # the hook underneath
    prism([(CZ - 0.0001, 0.0500), (CZ - 0.0001, 0.0590), (CZ + 0.0040, 0.0590), (CZ + 0.0040, 0.0500)], 0.0210, "Bright", 0.0006),                                              # extractor, between the two shells
    along_y([(0.0240, 0.2050, 0.0150, 0.0052), (0.0213, 0.2050, 0.0146, 0.0049), (0.0208, 0.2050, 0.0130, 0.0036)], "Bright", 22, 2.0),                                       # oval plate under the fore-end
    along_y([(0.0212, 0.2050, 0.0030, 0.0030), (0.0200, 0.2050, 0.0024, 0.0024)], "Steel", 14, 2.0),
    turned([(0.3270, 0.0034), (0.3365, 0.0034), (0.3375, 0.0024)], "Bright", 0, 0.0452, seg=16),                                                                              # button that frees the fore-end
    bar([(0, 0.0540, 0.4000), (0, 0.0455, 0.4000)], 0.0024, "Steel", 2, smooth=False),
    bar([(0.0082 * math.cos(k * math.pi / 5), 0.0385 + 0.0082 * math.sin(k * math.pi / 5), 0.4000) for k in range(10)], 0.0011, "Steel", 2, closed=True),                       # sling ring
    turned([(-0.0030, 0.0004), (-0.0022, 0.0021), (0.0, 0.0030), (0.0022, 0.0021), (0.0030, 0.0004)], "Brass", y=0.0742, at=MUZZLE - 0.012, axis='x', seg=12),            # bead
    prism([(0.1265, 0.0520), (0.1265, 0.0400), (0.1320, 0.0300), (0.1500, 0.0262), (0.1500, 0.0520)], 0.0380, "Case", 0.0022, segs=3),                                          # the fore-end's iron
    along_z(smooth([(0.1480, 0.0400, 0.0140, 0.0196), (0.1650, 0.0390, 0.0155, 0.0212), (0.2050, 0.0380, 0.0162, 0.0218), (0.2550, 0.0392, 0.0148, 0.0208), (0.2950, 0.0420, 0.0118, 0.0184), (0.3180, 0.0432, 0.0108, 0.0170)], 3), "Fore", 26),
    along_z([(0.3165, 0.0432, 0.0116, 0.0178), (0.3235, 0.0436, 0.0114, 0.0176), (0.3310, 0.0452, 0.0078, 0.0130)], "Walnut", 26, bevel=0.0009),
]
Barrels = group("Barrels", top, HINGE)

def shell(x, y, z):
    """A paper shell standing on (x, y, z), pointing forward: the case, and the folded end."""
    at = lambda prof: [(z + d, r) for d, r in prof]
    case = [turned(at([(-0.0018, 0.0094), (-0.0014, 0.0106), (0.0, 0.0106), (0.0006, 0.0097), (0.0140, 0.0097), (0.0146, 0.0092)]), "Brass", x, y, seg=22),
            turned(at([(0.0130, 0.0090), (0.0145, 0.0093), (0.0575, 0.0093), (0.0590, 0.0088), (0.0590, 0.0078), (0.0480, 0.0076)]), "Paper", x, y, seg=22),
            turned(at([(0.0478, 0.0074), (0.0484, 0.0074)]), "Bore", x, y, seg=12),
            turned(at([(-0.0022, 0.0026), (-0.0012, 0.0030)]), "Bright", x, y, seg=12)]
    fold = [turned(at([(0.0540, 0.0074), (0.0580, 0.0077), (0.0572, 0.0040), (0.0562, 0.0008)]), "Paper", x, y, seg=12)]
    return case, fold
Shells = []
for n, s in zip("LR", SIDES):
    a, b = shell(s * CX, CY, CZ)
    Shells.append(group("Shell_" + n, a + b, (s * CX, CY, CZ), Barrels))

objs = [Frame, *Hammers, *Triggers, Barrels, *Shells]
FAST = bool(os.environ.get("LW_FAST"))   # a quick, rougher look while shaping it
SIZE = 1024 if FAST else 4096         # 2048 showed its pixels up close (Jovan, 22 Dec)
unwrap(objs, SIZE, {"Iron": 0.60, "Plate": 2.7, "Ball": 1.9, "Case": 1.15, "Grip": 0.95, "Steel": 1.0, "Rib": 1.5, "Horn": 0.7}); bake(objs, out, "CoachShotgun", SIZE, 6 if FAST else 24)
export(objs, os.path.join(out, "CoachShotgun.fbx"))

a, b = shell(0, 0, 0)
Case, Fold = group("Case", a), group("Bullet", b)
Pellet = group("Pellet", [turned([(-0.0150, 0.0010), (-0.0135, 0.0042), (-0.0080, 0.0068), (-0.0025, 0.0042), (-0.0010, 0.0010)], "Lead", seg=12)])
extra = [Case, Fold, Pellet]
unwrap(extra, 1024)
Fold.location, Pellet.location = P(0, 0.1, 0), P(0, 0.2, 0)   # apart while painting, so they don't shade each other
bake(extra, out, "CoachShotgunRound", size=1024)
Fold.location = Pellet.location = (0, 0, 0)
export([Case, Fold], os.path.join(out, "CoachShotgunRound.fbx")); export([Pellet], os.path.join(out, "CoachShotgunBullet.fbx"))
Case.location = Fold.location = P(0, -0.06, 0.16); Pellet.location = P(0, -0.06, 0.27)

# ---- The show, at the game's own speed (times from CoachShotgun_Weapon and CoachGun.cs): both barrels, then a reload ----
OPEN, EACH, CLOSE, GAP = 0.35, 0.55, 0.25, 0.30
SHOTS, RELOAD = (0.5, 1.0), 1.7                         # right barrel first
LOAD = RELOAD + OPEN; SHUT = LOAD + 2 * EACH; END = SHUT + CLOSE
F = lambda t: 1 + 60 * t
s = bpy.context.scene; s.render.fps = 60; s.sync_mode = 'FRAME_DROP'; s.frame_start, s.frame_end = 1, round(F(END + 0.6))
def key(o, times):
    for t, deg in times:
        o.rotation_euler[0] = math.radians(deg + 90); o.keyframe_insert("rotation_euler", index=0, frame=F(t))
for i, shot_at in ((1, SHOTS[0]), (0, SHOTS[1])):
    key(Hammers[i], [(0, -38), (shot_at, -38), (shot_at + 0.03, 0), (END, 0), (END + 0.16, -38)])
    key(Triggers[i], [(0, 0), (shot_at - 0.03, 0), (shot_at, 16), (shot_at + 0.06, 16), (shot_at + 0.16, 0)])
key(Barrels, [(0, 0), (RELOAD, 0), (LOAD, 42), (SHUT, 42), (SHUT + CLOSE * 0.6, 0)])
THROWN = RELOAD + OPEN * 0.6
for i, r in enumerate(Shells):
    z, t = r.location.copy(), LOAD + i * EACH
    for at, back, hide in ((0, 0, False), (THROWN, 0, False), (THROWN + 0.12, 0.10, False), (THROWN + 0.13, 0.10, True), (t + EACH * 0.45, 0.08, True), (t + EACH * 0.5, 0.08, False), (t + EACH * 0.75, 0.08, False), (t + EACH * 0.95, 0, False)):
        r.location = z + Vector((0, 0, -back)); r.keyframe_insert("location", frame=F(at))
        r.hide_viewport = r.hide_render = hide; r.keyframe_insert("hide_viewport", frame=F(at)); r.keyframe_insert("hide_render", frame=F(at))
CUES = [
    (SHOTS[0], "VFX", "Muzzle flash + smoke (right barrel)", "first shot", "in game (basic): bigger than the Revolver's in the VFX pass"),
    (SHOTS[0], "SFX", "Blast", "first shot", "stand-in: needs `shotgun`"),
    (SHOTS[1], "VFX", "Muzzle flash + smoke (left barrel)", "second shot", "in game (basic): bigger than the Revolver's in the VFX pass"),
    (SHOTS[1], "SFX", "Blast", "second shot", "stand-in: needs `shotgun`"),
    (RELOAD, "SFX", "Breaks open", "reload starts", "stand-in: needs `shotgun_open`"),
    (THROWN, "VFX", "Two spent shells thrown out", "0.21 s into opening", "in game; a curl of smoke from the chambers could be added"),
    (THROWN + 0.45, "SFX", "Shells drop on the deck", "about 0.45 s after they're thrown", "missing"),
    (LOAD + EACH * 0.9, "SFX", "Shell 1 pushed in", "0.5 s into each shell", "stand-in: needs `shell_in`"),
    (LOAD + EACH * 1.9, "SFX", "Shell 2 pushed in", "0.5 s into each shell", "stand-in: needs `shell_in`"),
    (SHUT + CLOSE * 0.6, "SFX", "Snaps shut", "0.15 s into closing", "stand-in: needs `shotgun_close`. Plays 0.15 s too early now (as closing starts)"),
    (END + 0.16, "SFX", "Hammers cocked", "just after the reload", "missing"),
]
U = 1.1   # the inspect starts here in the _Inspect.blend (preview_inspect.py)
INSPECT = [
    (0.05, "SFX", "Pulled out (cloth / leather)", "as it comes out", "missing"), (0.44, "SFX", "Hammers cocked", "0.44 s after it comes out", "missing"),
    (U + 0.05, "SFX", "Hands shift", "inspect starts", "missing"), (U + 1.2, "SFX", "Rolled over", "1.2 s in", "missing"),
    (U + 2.85, "SFX", "Breaks open", "2.85 s in", "stand-in: needs `shotgun_open`"), (U + 3.87, "SFX", "Snaps shut", "3.87 s in", "stand-in: needs `shotgun_close`"),
    (U + 3.87, "VFX", "Glint at the thumb lever", "3.87 s in", "missing (optional)"),
]
cue_sheet(os.path.join(os.path.dirname(blend), "CoachShotgun_cues.md"), "CoachShotgun", CUES, INSPECT, "Not on this timeline: a dry click when you fire empty (SFX, missing); the pellets landing (VFX + SFX, in game; `impact_*` files still stand-ins).")

studio(); outdoors(); os.makedirs(prev, exist_ok=True)
for l in bpy.data.objects:
    if l.type == 'LIGHT': l.data.energy *= 1.6; l.location += P(0, 0.1, 0.1)
s.frame_set(1)
shot(os.path.join(prev, "side.png"), (1.5, 0.12, 0.15), (0, 0.0, 0.15), 60)
shot(os.path.join(prev, "grip.png"), (0.42, 0.10, -0.02), (0, 0.015, -0.01), 60)
shot(os.path.join(prev, "plate.png"), (0.30, 0.10, 0.06), (0, 0.040, 0.045), 75)
shot(os.path.join(prev, "view.png"), (-0.16, 0.24, -0.36), (0, 0.04, 0.12), 45)
shot(os.path.join(prev, "front.png"), (0.32, 0.20, 0.40), (0, 0.04, 0.09), 45)
s.frame_set(round(F(LOAD + 1.8 * EACH)))
shot(os.path.join(prev, "open.png"), (0.20, 0.24, -0.26), (0, 0.045, 0.08), 45)
s.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=blend)
print("DONE")
