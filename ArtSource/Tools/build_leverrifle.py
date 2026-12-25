# Lanternwake - build_leverrifle.py
# The Lever Rifle: a brass-framed lever gun of the 1860s-70s, built to LeverRifle.cs' measurements (lever hinge, loading
# gate, the left hand's hold, the sights' line). Moving parts: Lever, Bolt (slides back as the lever goes down), Hammer,
# Trigger. Also its round (LeverRifleRound: Case + Bullet) and the bullet that flies (LeverRifleBullet).
#   blender -b --factory-startup -P build_leverrifle.py -- <unity folder> <blend file> <preview folder>
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from weapon_kit import *
out, blend, prev = sys.argv[sys.argv.index("--") + 1:][:3]
start(); rifle_materials()

HINGE, HAMMER, TRIGGER = (0, 0.014, 0.098), (0, 0.036, 0.034), (0, 0.014, 0.050)
BORE_Y, TUBE_Y, MUZZLE, SIGHT = 0.050, 0.0300, 0.600, 0.072
BUTT_Y, BUTT_R, BUTT_Z = -0.040, 0.146, -0.280      # the hollow of the butt: the middle's height, its curve, where its middle sits
octagon = lambda flat: flat / math.cos(math.pi / 8)

# ---- What stays still: stock, receiver, barrel ----
WOOD = [(0.036, 0.0560, 0.036, 0.0140, 0.0148, 3.2), (0.020, 0.0490, 0.018, 0.0085, 0.0150, 2.8), (0.000, 0.0405, -0.002, 0.0030, 0.0152, 2.4), (-0.030, 0.0325, -0.032, -0.0045, 0.0158, 2.3),
        (-0.068, 0.0280, -0.070, -0.0145, 0.0168, 2.3), (-0.092, 0.0282, -0.096, -0.0230, 0.0180, 2.3), (-0.112, 0.0312, -0.120, -0.0325, 0.0190, 2.3), (-0.140, 0.0305, -0.146, -0.0420, 0.0198, 2.3),
        (-0.200, 0.0250, -0.202, -0.0620, 0.0207, 2.3), (-0.260, 0.0198, -0.262, -0.0830, 0.0211, 2.3), (-0.310, 0.0155, -0.310, -0.1000, 0.0212, 2.3)]
wood = stock(WOOD, "Stock")
round_end = lambda grow: turned([(-0.06, BUTT_R - grow), (0.06, BUTT_R - grow)], "Gunmetal", y=BUTT_Y, at=BUTT_Z - BUTT_R, axis='x', seg=160)
cut(wood, [round_end(0.0)])
# The crescent butt plate: the same outline as the wood, a hair bigger, between two such curves.
arc = lambda r, n=24: [(BUTT_Z - BUTT_R + r * math.cos(a), BUTT_Y + r * math.sin(a)) for a in [-0.46 + 0.92 * k / n for k in range(n + 1)]]
plate = stock([(a, b + 0.0007, c, d - 0.0007, w + 0.0007, e) for a, b, c, d, w, e in WOOD[-3:]], "Gunmetal")
band = prism(arc(BUTT_R + 0.0002) + arc(BUTT_R - 0.0042)[::-1], 0.06, "Gunmetal", 0)
m = plate.modifiers.new("Keep", 'BOOLEAN'); m.object, m.operation, m.solver = band, 'INTERSECT', 'EXACT'
apply(plate); bpy.data.objects.remove(band)
b = plate.modifiers.new("Bevel", 'BEVEL'); b.width, b.segments, b.limit_method, b.angle_limit = 0.0008, 2, 'ANGLE', math.radians(50)

receiver = prism([(0.1340, 0.0135), (0.1340, 0.0635), (0.0600, 0.0635), (0.0480, 0.0625), (0.0385, 0.0585), (0.0300, 0.0520), (0.0262, 0.0400), (0.0262, 0.0220), (0.0300, 0.0085), (0.0520, 0.0105)], 0.0312, "Gunmetal", 0.0022, segs=3)
apply(receiver)
cut(receiver, [prism([(0.0520, 0.0560), (0.0520, 0.0700), (0.0960, 0.0700), (0.0960, 0.0560)], 0.0136, "Bore", 0),            # the port in the top
               turned([(0.0200, 0.0062), (0.0540, 0.0062)], "Bore", y=0.0530, seg=20),                                      # where the bolt comes out of the back
               prism([(0.0220, 0.0300), (0.0220, 0.0700), (0.0400, 0.0700), (0.0400, 0.0300)], 0.0076, "Bore", 0)])           # the hammer's slot
PANEL = [(0.0470, 0.0175), (0.0460, 0.0270), (0.0485, 0.0450), (0.0570, 0.0595), (0.1270, 0.0605), (0.1270, 0.0170)]         # as in engrave_art.py
frame = [
    wood, plate, receiver,
    prism(PANEL, 0.0030, "PlateL", 0.0008, x=-0.0155, segs=3), prism(PANEL, 0.0030, "PlateR", 0.0008, x=0.0155, segs=3),
    along_z([(0.1290, 0.0388, 0.0260, 0.0166), (0.1300, 0.0388, 0.0266, 0.0172), (0.1365, 0.0388, 0.0266, 0.0172), (0.1375, 0.0388, 0.0258, 0.0164)], "Gunmetal", 40, 5.0),       # the ring at its front, holding the wood
    prism([(0.0300, 0.0520), (0.0180, 0.0487), (0.0000, 0.0413), (-0.0200, 0.0356), (-0.0400, 0.0312), (-0.0440, 0.0290), (-0.0200, 0.0310), (0.0100, 0.0400), (0.0300, 0.0450)], 0.0110, "Gunmetal", 0.0008),    # tang let into the top of the wrist
    prism([(0.0320, 0.0090), (0.0140, 0.0070), (-0.0060, 0.0014), (-0.0300, -0.0048), (-0.0560, -0.0112), (-0.0580, -0.0090), (-0.0300, -0.0010), (0.0000, 0.0060), (0.0320, 0.0140)], 0.0120, "Gunmetal", 0.0008),   # and under it
    along_z([(0.1360, 0.0335, 0.0180, 0.0162), (0.1700, 0.0330, 0.0178, 0.0168), (0.2300, 0.0325, 0.0170, 0.0168), (0.3310, 0.0325, 0.0156, 0.0150)], "Fore", 36, 2.9),              # fore-end
    along_z([(0.3300, 0.0325, 0.0160, 0.0154), (0.3310, 0.0325, 0.0164, 0.0158), (0.3480, 0.0328, 0.0160, 0.0152), (0.3540, 0.0332, 0.0145, 0.0135), (0.3560, 0.0335, 0.0125, 0.0112)], "Gunmetal", 36, 2.9),   # its cap
    turned([(0.1200, 0.0084), (0.5790, 0.0084), (0.5795, 0.0076)], "Iron", y=TUBE_Y, seg=28),                                 # magazine tube
    turned([(0.5785, 0.0080), (0.5865, 0.0080), (0.5880, 0.0068)], "Steel", y=TUBE_Y, seg=28),
    bar([(-0.0055, TUBE_Y, 0.5880), (0.0055, TUBE_Y, 0.5880)], 0.0007, "Bore", 1, smooth=False),
    along_z([(0.5150, 0.0408, 0.0206, 0.0116), (0.5160, 0.0408, 0.0216, 0.0124), (0.5250, 0.0408, 0.0216, 0.0124), (0.5260, 0.0408, 0.0206, 0.0116)], "Gunmetal", 36, 4.0),          # band round both
]
barrel = turned([(0.1300, octagon(0.0110)), (0.5988, octagon(0.0106)), (0.6000, octagon(0.0098)), (0.6000, 0.0070), (0.5985, 0.0060)], "Iron", y=BORE_Y, seg=8, phase=math.pi / 8)
apply(barrel); cut(barrel, [turned([(0.40, 0.0050), (0.61, 0.0050)], "Bore", y=BORE_Y, seg=24)]); frame.append(barrel)
# Rear sight: a sprung leaf on the barrel, stepped, with a buckhorn notch. Front: a blade with a brass bead.
frame += [
    prism([(0.1780, 0.0600), (0.1780, 0.0626), (0.2020, 0.0640), (0.2300, 0.0630), (0.2380, 0.0600)], 0.0088, "Blue", 0.0006),
    loft([[P(x, y, z) for x, y in ((-0.0062, 0.0610), (0.0062, 0.0610), (0.0066, 0.0690), (0.0060, 0.0728), (0.0046, 0.0744), (0.0032, 0.0740), (0.0036, 0.0726), (0.0030, 0.0712), (0.0010, 0.0703), (0, 0.0695),
                                   (-0.0010, 0.0703), (-0.0030, 0.0712), (-0.0036, 0.0726), (-0.0032, 0.0740), (-0.0046, 0.0744), (-0.0060, 0.0728), (-0.0066, 0.0690))] for z in (0.1800, 0.1822)], "Blue", 0.0003),
    prism([(0.1950, 0.0630), (0.2030, 0.0668), (0.2060, 0.0668), (0.2060, 0.0655), (0.2090, 0.0655), (0.2090, 0.0644), (0.2120, 0.0644), (0.2120, 0.0630)], 0.0034, "Steel", 0.0003),                     # its little stepped riser
    prism([(0.5700, 0.0596), (0.5700, 0.0618), (0.5900, 0.0618), (0.5900, 0.0596)], 0.0076, "Blue", 0.0005),
    prism([(0.5725, 0.0610), (0.5790, 0.0705), (0.5830, 0.0714), (0.5862, 0.0700), (0.5880, 0.0610)], 0.0018, "Blue", 0.0004),
    turned([(0.5768, 0.0004), (0.5773, 0.0015), (0.5830, 0.0015)], "Brass", y=SIGHT - 0.0008, seg=14),
]
# Loading gate (right): a blued spring leaf in a cut-out, its back end sunk where the rounds go in.
stadium = lambda z0, z1, y, r, n=18: [(z1 + r * math.sin(a), y + r * math.cos(a)) for a in [k * math.pi / n for k in range(n + 1)]] + [(z0 - r * math.sin(a), y - r * math.cos(a)) for a in [k * math.pi / n for k in range(n + 1)]]
frame += [
    cut(prism(stadium(0.0705, 0.0895, 0.0350, 0.0077), 0.0012, "Bore", 0, x=0.0166), [turned([(0.0100, 0.0066), (0.0200, 0.0066)], "Bore", y=0.0350, at=0.0690, axis='x', seg=28)]),
    cut(prism(stadium(0.0705, 0.0895, 0.0350, 0.0070), 0.0016, "Blue", 0.0004, x=0.0168), [turned([(0.0163, 0.0020), (0.0168, 0.0042), (0.0180, 0.0066)], "Blue", y=0.0350, at=0.0690, axis='x', seg=28)]),   # hollowed at the back for your thumb
]
frame += [turned([(0.0170, 0.0015), (0.0178, 0.0015), (0.0180, 0.0009)], "Bright", y=0.0350, at=0.0900, axis='x', seg=14)]
for s in (1, -1):
    for z, y, r, t in ((0.0570, 0.0430, 0.0027, 25), (0.1190, 0.0250, 0.0025, 100), (0.1190, 0.0520, 0.0025, 60)): frame += screw(s, 0.0170, y, z, r, "Blue", t)
    frame += screw(s, 0.0151, 0.0325, 0.3420, 0.0022, "Blue", 70)
    for z, y in ((0.0400, 0.0180), (0.0400, 0.0500)): frame.append(turned([(s * 0.0140, 0.0013), (s * 0.0160, 0.0013), (s * 0.0162, 0.0008)], "Steel", y=y, at=z, axis='x', seg=12))
for y, z, a in ((0.0362, -0.0160, 0), (0.0432, 0.0060, 0)):   # screws down through the top tang
    frame += [along_y([(y - 0.003, z, 0.0026, 0.0026), (y + 0.0006, z, 0.0026, 0.0026), (y + 0.0010, z, 0.0018, 0.0018)], "Blue", 16, 2.0), bar([(-0.0018, y + 0.0010, z), (0.0018, y + 0.0010, z)], 0.0004, "Bore", 1, smooth=False)]
for y in (0.0000, -0.0760):   # and through the butt plate
    z = BUTT_Z - BUTT_R + math.sqrt((BUTT_R - 0.0042) ** 2 - (y - BUTT_Y) ** 2)
    frame += [turned([(z + 0.002, 0.0034), (z - 0.0006, 0.0034), (z - 0.0010, 0.0026)], "Blue", 0, y, seg=16), bar([(-0.0024, y, z - 0.0010), (0.0024, y, z - 0.0010)], 0.0005, "Bore", 1, smooth=False)]
frame.append(prism([(-0.2890, 0.0165), (-0.2880, 0.0190), (-0.2600, 0.0212), (-0.2420, 0.0225), (-0.2400, 0.0205), (-0.2600, 0.0180)], 0.0110, "Gunmetal", 0.0008))            # the plate's tongue along the comb
# Saddle ring on the left: tied to the ship's rail, or to you.
frame += [turned([(-0.0160, 0.0040), (-0.0195, 0.0034), (-0.0225, 0.0034), (-0.0232, 0.0026)], "Steel", y=0.0300, at=0.0385, axis='x', seg=18),
          bar([(-0.0210 - 0.0010 * math.sin(k * math.pi / 6), 0.0190 + 0.0105 * math.cos(k * math.pi / 6), 0.0385 + 0.0105 * math.sin(k * math.pi / 6)) for k in range(12)], 0.0011, "Steel", 2, closed=True)]
Frame = group("Frame", frame)

# ---- What moves ----
Bolt = group("Bolt", [turned([(0.0345, 0.0040), (0.0352, 0.0052), (0.0800, 0.0052)], "Steel", y=0.0530, seg=20),
                      prism([(0.0765, 0.0565), (0.0765, 0.0615), (0.0930, 0.0615), (0.0930, 0.0565)], 0.0126, "Steel", 0.0008),
                      prism([(0.0800, 0.0610), (0.0800, 0.0622), (0.0925, 0.0622), (0.0935, 0.0610)], 0.0034, "Bright", 0.0004)], (0, 0.0530, 0.0345))      # extractor along its top
ham = [limb([(0, 0.0330, 0.0345, 0.0068, 0.0034), (0, 0.0460, 0.0325, 0.0052, 0.0034), (0, 0.0560, 0.0285, 0.0044, 0.0034), (0, 0.0630, 0.0220, 0.0034, 0.0036), (0, 0.0655, 0.0130, 0.0022, 0.0043), (0, 0.0690, 0.0050, 0.0013, 0.0040)], "Case", 14, 3.2, 4),
       prism([(0.0270, 0.0480), (0.0275, 0.0600), (0.0335, 0.0600), (0.0345, 0.0480)], 0.0068, "Case", 0.0008)]
ham += [bar([(-0.0036, 0.0672 + k * 0.0008, 0.0128 - k * 0.0020), (0.0036, 0.0672 + k * 0.0008, 0.0128 - k * 0.0020)], 0.00042, "Bore", 1, smooth=False) for k in range(4)]
Hammer = group("Hammer", ham, HAMMER)
Trigger = group("Trigger", [limb([(0, 0.0170, 0.0500, 0.0038, 0.0026), (0, 0.0050, 0.0490, 0.0026, 0.0027), (0, -0.0040, 0.0500, 0.0020, 0.0030), (0, -0.0105, 0.0535, 0.0014, 0.0030), (0, -0.0132, 0.0562, 0.0010, 0.0024)], "Case", 14)], TRIGGER)
def tilted(z0, y0, z1, y1, r, n=12):
    """A long round-ended loop from one point to another, seen from the side."""
    a0 = math.atan2(y1 - y0, z1 - z0)
    return [(z1 + r * math.cos(a0 - math.pi / 2 + k * math.pi / n), y1 + r * math.sin(a0 - math.pi / 2 + k * math.pi / n)) for k in range(n + 1)] + [(z0 + r * math.cos(a0 + math.pi / 2 + k * math.pi / n), y0 + r * math.sin(a0 + math.pi / 2 + k * math.pi / n)) for k in range(n + 1)]
A = (0.0180, -0.0165, -0.0470, -0.0315)
loop = prism(tilted(*A, 0.0150), 0.0092, "Case", 0, segs=3); cut(loop, [prism(tilted(*A, 0.0116), 0.02, "Case", 0)])
b = loop.modifiers.new("Bevel", 'BEVEL'); b.width, b.segments, b.limit_method, b.angle_limit, b.harden_normals = 0.0011, 3, 'ANGLE', math.radians(40), True
Lever = group("Lever", [
    loop,
    limb([(0, 0.0160, 0.0980, 0.0060, 0.0044), (0, 0.0060, 0.1000, 0.0044, 0.0045), (0, -0.0060, 0.0975, 0.0032, 0.0046), (0, -0.0175, 0.0880, 0.0026, 0.0046), (0, -0.0250, 0.0720, 0.0023, 0.0046), (0, -0.0268, 0.0560, 0.0022, 0.0046),
          (0, -0.0240, 0.0420, 0.0024, 0.0046), (0, -0.0200, 0.0330, 0.0030, 0.0046), (0, -0.0170, 0.0310, 0.0030, 0.0044)], "Case", 16, 3.6, 4),
    limb([(0, -0.0400, -0.0560, 0.0026, 0.0044), (0, -0.0425, -0.0625, 0.0018, 0.0042), (0, -0.0480, -0.0665, 0.0008, 0.0036)], "Case", 14, 3.2),            # the curl at its tail
] + screw(1, 0.0040, 0.0040, 0.0995, 0.0024, "Blue", 40) + screw(-1, 0.0040, 0.0040, 0.0995, 0.0024, "Blue", 40), HINGE)

objs = [Frame, Bolt, Hammer, Trigger, Lever]
FAST = bool(os.environ.get("LW_FAST"))   # a quick, rougher look while shaping it
SIZE = 1024 if FAST else 4096         # 2048 showed its pixels in the checkering (Jovan, 22 Dec)
unwrap(objs, SIZE, {"PlateL": 2.6, "PlateR": 2.6, "Gunmetal": 1.05, "Iron": 0.62, "Stock": 0.95, "Fore": 1.1, "Brass": 0.6})
bake(objs, out, "LeverRifle", SIZE, 6 if FAST else 24)
export(objs, os.path.join(out, "LeverRifle.fbx"))

# ---- The round (LeverRifleRound: Case + Bullet, base at 0, pointing forward) and the bullet that flies (tip at 0) ----
Case = group("Case", [
    turned([(0.0, 0.0056), (0.0004, 0.0064), (0.0015, 0.0064), (0.0019, 0.0049), (0.0028, 0.0057), (0.0215, 0.0055), (0.0245, 0.0050), (0.0296, 0.0049), (0.0300, 0.0046), (0.0300, 0.0043), (0.0240, 0.0042)], "Brass", seg=22),
    turned([(0.0239, 0.0041), (0.0242, 0.0041)], "Bore", seg=12),
    turned([(-0.0003, 0.0022), (0.0004, 0.0025)], "Bright", seg=14)])
LEAD = [(0.0250, 0.0041), (0.0302, 0.0046), (0.0335, 0.0046), (0.0368, 0.0040), (0.0390, 0.0030), (0.0398, 0.0024), (0.0400, 0.0016)]      # flat-nosed, so it's safe nose to tail in a tube
Bullet = group("Bullet", [turned(LEAD, "Lead", seg=20)])
Flying = group("Flying", [turned([((z - 0.040) * 1.8, r * 1.4) for z, r in LEAD], "Lead", seg=16)])
extra = [Case, Bullet, Flying]
unwrap(extra, 1024)
Bullet.location, Flying.location = P(0, 0.05, 0), P(0, 0.1, 0)   # apart while painting, so they don't shade each other
bake(extra, out, "LeverRifleRound", size=1024)
Bullet.location = Flying.location = (0, 0, 0)
export([Case, Bullet], os.path.join(out, "LeverRifleRound.fbx")); export([Flying], os.path.join(out, "LeverRifleBullet.fbx"))
Case.location = Bullet.location = P(0, -0.06, 0.16); Flying.location = P(0, -0.06, 0.235)   # laid beside the gun to look at

# ---- The show, at the game's own speed (60 frames = 1 second; times from LeverRifle_Weapon and LeverRifle.cs) ----
OPEN, EACH, CLOSE, CYCLE = 0.30, 0.50, 0.50, 0.42
SHOT, RELOAD, ROUNDS = 0.5, 1.5, 3
LOAD = RELOAD + OPEN; SHUT = LOAD + ROUNDS * EACH; END = SHUT + CLOSE
F = lambda t: 1 + 60 * t
s = bpy.context.scene; s.render.fps = 60; s.sync_mode = 'FRAME_DROP'; s.frame_start, s.frame_end = 1, round(F(END + 0.5))
def key(o, axis, times):
    for t, deg in times: o.rotation_euler[axis] = math.radians(deg + 90); o.keyframe_insert("rotation_euler", index=axis, frame=F(t))
home = Bolt.location.y
for start_at in (SHOT, SHUT):
    for k in range(0, 27):
        t = k / 60; a = -55 * math.sin(math.pi * min(1, t / CYCLE)); key(Lever, 0, [(start_at + t, a)])
        Bolt.location.y = home + 0.030 * a / -55; Bolt.keyframe_insert("location", index=1, frame=F(start_at + t))
key(Hammer, 0, [(0, -32), (SHOT, -32), (SHOT + 0.03, 0), (SHOT + 0.06, 0), (SHOT + 0.20, -32), (END, -32)])
key(Trigger, 0, [(0, 0), (SHOT - 0.03, 0), (SHOT, 14), (SHOT + 0.06, 14), (SHOT + 0.16, 0)])
bpy.ops.object.select_all(action='DESELECT')
loads = []
for i in range(ROUNDS):   # rounds pushed in through the gate
    for src in (Case, Bullet):
        o = src.copy(); o.name = f"Load{i}_{src.name}"; s.collection.objects.link(o); loads.append(o); t = LOAD + i * EACH
        for at, (x, z), hide in ((0, (0.028, 0.025), True), (t + EACH * 0.55, (0.028, 0.025), False), (t + EACH * 0.75, (0.028, 0.025), False), (t + EACH * 0.95, (0.012, 0.070), False), (t + EACH * 0.96, (0.012, 0.070), True)):
            o.location = P(x, 0.035, z); o.keyframe_insert("location", frame=F(at)); o.hide_viewport = o.hide_render = hide
            o.keyframe_insert("hide_viewport", frame=F(at)); o.keyframe_insert("hide_render", frame=F(at))

CUES = [  # time, sound or visual, what, when in the game, where it stands
    (SHOT, "VFX", "Muzzle flash + smoke", "the shot", "in game (basic): improve in the VFX pass"),
    (SHOT, "SFX", "Gunshot", "the shot", "stand-in: needs `gunshot`"),
    (SHOT + 0.10, "SFX", "Lever down: bolt slides back, hammer cocks", "0.1 s after the shot", "stand-in: one clack at 0.19 s"),
    (SHOT + CYCLE * 0.45, "VFX", "Spent case flies out of the top, a wisp of smoke with it", "0.19 s after the shot", "case in game; the wisp is missing"),
    (SHOT + 0.36, "SFX", "Lever up: bolt shuts", "0.36 s after the shot", "missing"),
    (SHOT + 0.75, "SFX", "Case tinkles on the deck", "about 0.75 s after the shot", "missing"),
    (RELOAD, "SFX", "Rolled over to its gate (cloth, a hand on wood)", "reload starts", "missing"),
] + [(LOAD + i * EACH + EACH * 0.9, "SFX", f"Round {i + 1} pushed through the gate, which springs shut", "0.45 s into each round", "stand-in: needs `shell_in`") for i in range(ROUNDS)] + [
    (SHUT + 0.10, "SFX", "Lever worked (only if it was empty)", "0.1 s into closing", "stand-in: plays 0.1 s early"),
]
for t, kind, what, _, _ in CUES: s.timeline_markers.new(f"{kind}: {what}", frame=round(F(t)))
with open(os.path.join(os.path.dirname(blend), "LeverRifle_cues.md"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# Lever Rifle: where sounds and effects go\n\nMade by `ArtSource/Tools/build_leverrifle.py` (edit CUES there). Each line is also a marker on the timeline in `LeverRifle.blend` "
            "(60 frames = 1 second, the game's own speed; it loads 3 rounds here, up to 8 in the game).\n\n| Frame | Kind | What | When in the game | Status |\n|---|---|---|---|---|\n")
    for t, kind, what, when, status in CUES: f.write(f"| {round(F(t))} | {kind} | {what} | {when} | {status} |\n")
    f.write('''
## Pull-out and inspect (F)

Markers on the timeline in `LeverRifle_Inspect.blend` (`ArtSource/Tools/preview_inspect.py`): pulled out, hammer cocked, hands
shift, rolled over, lever down, lever up. The lever's two use the open / shut stand-ins in the game; the rest are missing.
''')

studio(); outdoors(); os.makedirs(prev, exist_ok=True)
s.frame_set(1)
shot(os.path.join(prev, "side.png"), (1.35, 0.06, 0.15), (0, -0.005, 0.15), 50, (1500, 560))
shot(os.path.join(prev, "plate.png"), (0.32, 0.10, 0.05), (0, 0.025, 0.050), 70)
shot(os.path.join(prev, "left.png"), (-0.34, 0.12, 0.09), (0, 0.030, 0.070), 70)
shot(os.path.join(prev, "view.png"), (-0.12, 0.24, -0.34), (0, 0.030, 0.10), 45)
s.frame_set(round(F(SHOT + 0.21))); shot(os.path.join(prev, "open.png"), (0.40, 0.26, -0.14), (0, 0.015, 0.05), 60)
s.frame_set(1)
shot(os.path.join(prev, "aim.png"), (0, SIGHT, -0.17), (0, SIGHT, 0.6), 55)
shot(os.path.join(prev, "round.png"), (0.18, 0.0, 0.12), (0, -0.06, 0.188), 60, (900, 500))
bpy.ops.wm.save_as_mainfile(filepath=blend)
print("DONE")
