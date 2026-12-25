# Lanternwake - build_revolver.py
# The Revolver: a late-1800s top-break sailor's sidearm, built to RevolverLooks.cs' measurements (hinge, cylinder,
# chambers), so the game's reload and hands fit it. Parts that move are separate objects with their pivot in the right
# place: Barrel (hinge) > CylinderPivot > Round_0..5, Hammer, Trigger.
#   blender -b --factory-startup -P build_revolver.py -- <unity folder> <blend file> <preview folder>
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from weapon_kit import *
out, blend, prev = sys.argv[sys.argv.index("--") + 1:][:3]
start(); revolver_materials()

HINGE, CYL = (0, 0.05, 0.058), (0, 0.065, 0.03)
CR, CL = 0.013, 0.044          # chamber circle, cylinder length
BORE_Y = 0.078

# ---- Frame and grip ----
def section(y, zc, d, w, n=16, e=2.5):
    r = []
    for i in range(n):
        a = i * 2 * math.pi / n; c, s = math.cos(a), math.sin(a)
        r.append(P(w * math.copysign(abs(s) ** (2 / e), s), y, zc + d * math.copysign(abs(c) ** (2 / e), c)))
    return r
GRIP = [(0.0365, -0.0095, 0.0110, 0.0095), (0.0345, -0.0095, 0.0132, 0.0117), (0.0300, -0.0095, 0.0142, 0.0126), (0.0240, -0.0095, 0.0145, 0.0128), (0.010, -0.0100, 0.0160, 0.0146), (-0.010, -0.0135, 0.0165, 0.0155),
        (-0.030, -0.0205, 0.0172, 0.0155), (-0.046, -0.0275, 0.0190, 0.0163), (-0.055, -0.0310, 0.0195, 0.0163)]
frame = [
    loft([section(*g) for g in GRIP], "Walnut", 0.001),
    loft([section(y, z, d + 0.0014, 0.0042) for y, z, d, w in GRIP], "Iron", 0.0005),
    loft([section(-0.0535, -0.0305, 0.0208, 0.0176), section(-0.0585, -0.0322, 0.0208, 0.0176), section(-0.0625, -0.0332, 0.0165, 0.0135)], "Iron", 0.0009),
    bar([(0.0062 * math.cos(a), -0.0685 + 0.0062 * math.sin(a), -0.0335) for a in [i * math.pi / 4 for i in range(8)]], 0.0012, "Iron", closed=True),
    bar([(0, -0.0600, -0.0335), (0, -0.0640, -0.0335)], 0.0028, "Iron", 2, smooth=False),
    # The frame's side: shield behind the cylinder, the strap under it, down to the grip.
    prism([(-0.021, 0.034), (-0.0195, 0.060), (-0.013, 0.074), (-0.004, 0.085), (0.0045, 0.085), (0.0055, 0.0405), (0.048, 0.0405), (0.0515, 0.037),
           (0.049, 0.029), (0.040, 0.0245), (0.010, 0.0225), (-0.002, 0.020), (-0.012, 0.024)], 0.0225, "Frame", 0.0014, segs=3),
    turned([(-0.004, 0.0205), (-0.001, 0.0238), (0.0058, 0.0238)], "Iron", y=CYL[1], seg=24, bevel=0.0007),
    prism([(0.044, 0.0275), (0.044, 0.040), (0.0525, 0.054), (0.0575, 0.0565), (0.0635, 0.054), (0.0655, 0.048), (0.061, 0.037), (0.052, 0.029)], 0.0095, "Iron", 0.0009),
    limb([(0, 0.0340, 0.0462, 0.0016, 0.0046), (0, 0.0215, 0.0490, 0.0012, 0.0044), (0, 0.0090, 0.0484, 0.0011, 0.0042), (0, -0.0040, 0.0400, 0.0011, 0.0041), (0, -0.0078, 0.0250, 0.0011, 0.0041), (0, -0.0042, 0.0105, 0.0012, 0.0041),
          (0, 0.0080, 0.0040, 0.0014, 0.0043), (0, 0.0220, 0.0035, 0.0014, 0.0045)], "Case", 14, 3.4, 4),                                          # flat strap guard
    turned([(-0.0116, 0.0098), (-0.0112, 0.0106), (0.0112, 0.0106), (0.0116, 0.0098)], "Iron", y=0.0480, at=0.0570, axis='x', seg=30),              # the round knuckle at the hinge
]
for s in (1, -1):
    for z, y, r, t in ((0.036, 0.0325, 0.0030, 20), (0.002, 0.0300, 0.0030, 100), (-0.0105, 0.0520, 0.0026, 60)): frame += screw(s, 0.0112, y, z, r, "Screw", t)
    for z, y in ((-0.0060, 0.0700), (0.0180, 0.0365), (0.0440, 0.0360)): frame.append(turned([(s * 0.0100, 0.0012), (s * 0.01140, 0.0012), (s * 0.0116, 0.0007)], "Iron", y=y, at=z, axis='x', seg=12))   # pins
    frame.append(turned([(s * 0.0125, 0.0046), (s * 0.0157, 0.0046), (s * 0.0161, 0.0040)], "Iron", y=0.004, at=-0.0115, axis='x', seg=24))        # the grip's screw, in its little cup
    frame += screw(s, 0.0157, 0.004, -0.0115, 0.0030, "Screw", 35)
# The plate that covers the works, on the right: its joint shows as a fine line.
frame.append(bar([(0.01125, y, z) for z, y in ((0.0035, 0.0400), (0.0030, 0.0560), (-0.0010, 0.0625), (-0.0080, 0.0640), (-0.0140, 0.0590), (-0.0163, 0.0480), (-0.0150, 0.0360), (-0.0080, 0.0310), (-0.0005, 0.0345))], 0.00030, "Bore", 1, closed=True))
Frame = group("Frame", frame)

Hammer = group("Hammer", [prism([(-0.009, 0.056), (-0.0065, 0.082), (-0.011, 0.0885), (-0.021, 0.0905), (-0.034, 0.0985), (-0.0375, 0.0955),
                                      (-0.029, 0.0845), (-0.0225, 0.073), (-0.0205, 0.056)], 0.0085, "Case", 0.0013, segs=3)]
               + [bar([(-0.0033, 0.0923 + k * 0.0020, -0.0245 - k * 0.0032), (0.0033, 0.0923 + k * 0.0020, -0.0245 - k * 0.0032)], 0.0005, "Bore", 1, smooth=False) for k in range(4)]
               + sum([screw(q, 0.0042, 0.0615, -0.0145, 0.0026, "Screw", 75) for q in (1, -1)], []),
               (0, 0.058, -0.014))
Trigger = group("Trigger", [limb([(0, 0.0290, 0.0210, 0.0042, 0.0029), (0, 0.0180, 0.0206, 0.0028, 0.0029), (0, 0.0085, 0.0208, 0.0021, 0.0032), (0, 0.0015, 0.0238, 0.0016, 0.0033), (0, -0.0015, 0.0262, 0.0011, 0.0028)], "Case", 14)], (0, 0.026, 0.021))

# ---- What tips open ----
octa = math.pi / 8
barrel = turned([(0.0535, 0.0132), (0.0725, 0.0128), (0.0760, 0.0118), (0.1100, 0.0109), (0.2015, 0.0102), (0.2030, 0.0094), (0.2034, 0.0080), (0.2024, 0.0060)], "Tube", y=BORE_Y, seg=36)
apply(barrel); cut(barrel, [turned([(0.05, 0.0050), (0.21, 0.0050)], "Bore", y=BORE_Y, seg=24)])
top = [
    barrel,
    prism([(-0.004, 0.0893), (-0.004, 0.0955), (0.002, 0.0972), (0.060, 0.0965), (0.074, 0.0925), (0.080, 0.0880), (0.056, 0.085), (0.0535, 0.0893)], 0.0112, "Iron", 0.0011, segs=3),   # strap over the cylinder
    prism([(0.062, 0.0860), (0.062, 0.0952), (0.076, 0.0925), (0.1995, 0.0908), (0.2005, 0.0898), (0.2005, 0.0860)], 0.0060, "Rib", 0.0006),                                       # the rib along the top
    prism([(-0.0125, 0.0905), (-0.0125, 0.0978), (-0.0085, 0.1), (0.001, 0.1), (0.003, 0.0962), (-0.002, 0.0905)], 0.0165, "Blue", 0.0011, segs=3),                                 # the latch
    prism([(-0.0095, 0.0985), (-0.0095, 0.1022), (-0.0070, 0.1022), (-0.0070, 0.0985)], 0.0046, "Blue", 0.0005, x=0.0036), prism([(-0.0095, 0.0985), (-0.0095, 0.1022), (-0.0070, 0.1022), (-0.0070, 0.0985)], 0.0046, "Blue", 0.0005, x=-0.0036),   # rear sight: a notch in it
    prism([(0.1790, 0.0895), (0.1800, 0.0935), (0.1825, 0.0966), (0.1860, 0.0978), (0.1895, 0.0966), (0.1920, 0.0935), (0.1930, 0.0895)], 0.0026, "Iron", 0.0005),                    # half-moon front sight
    turned([(-0.0017, 0.0010), (0.0017, 0.0010)], "Brass", y=0.0962, at=0.1850, axis='x', seg=12),
    prism([(0.0665, 0.058), (0.0665, 0.075), (0.1500, 0.0745), (0.1465, 0.0702), (0.1340, 0.0690), (0.1285, 0.0655), (0.1060, 0.0640), (0.0985, 0.0600), (0.078, 0.0570)], 0.0100, "Iron", 0.0016, segs=3),   # stepped housing for the ejector
    turned([(-0.0135, 0.0042), (-0.0128, 0.0052), (0.0128, 0.0052), (0.0135, 0.0042)], "Iron", y=HINGE[1], at=HINGE[2], axis='x', seg=14),
]
for s in (1, -1): top += screw(s, 0.0132, HINGE[1], HINGE[2], 0.0046, "Screw", 50)
for s in (1, -1):
    for z, t in ((0.008, 10), (0.040, 80)): top += screw(s, 0.0056, 0.0932, z, 0.0021, "Screw", t)
for k in range(5):   # finger grooves on the latch
    for s in (1, -1): top.append(bar([(s * 0.00835, 0.0925, -0.0105 + k * 0.0019), (s * 0.00835, 0.0972, -0.0105 + k * 0.0019)], 0.00035, "Bore", 1, smooth=False))
for s in (1, -1):   # cheeks either side of the frame's lug, on the hinge pin
    top.append(prism([(0.0530, 0.0445), (0.0530, 0.077), (0.076, 0.077), (0.080, 0.062), (0.070, 0.0485), (0.061, 0.0425)], 0.0062, "Iron", 0.0010, x=s * 0.0083))
Barrel = group("Barrel", top, HINGE)

cyl = turned([(0.008, 0.0212), (0.0092, 0.0230), (0.0500, 0.0230), (0.0520, 0.0205)], "Cyl", y=CYL[1], seg=48)
cutters = []
for i in range(6):
    a = i * math.pi / 3
    cutters.append(turned([(0.0, 0.0049), (0.06, 0.0049)], "Bore", CR * math.cos(a), CYL[1] + CR * math.sin(a), seg=14))
    b = a + math.pi / 6   # a flute between each pair
    cutters.append(turned([(0.0210, 0.0006), (0.0222, 0.0032), (0.0245, 0.0050), (0.0275, 0.0056), (0.06, 0.0056)], "Cyl", 0.0262 * math.cos(b), CYL[1] + 0.0262 * math.sin(b), seg=14))
    cutters.append(prism([(0.0125, -0.0011), (0.0125, 0.0011), (0.0165, 0.0011), (0.0165, -0.0011)], 0.003, "Bore", 0, 0))   # the stop notch
    n = cutters[-1]; n.matrix_world = Matrix.Translation(P(0, CYL[1], 0)) @ Matrix.Rotation(-a if False else a, 4, 'Y') @ Matrix.Translation(P(0.0232, 0, 0))
cut(cyl, cutters)
star = loft([[P(q * math.cos(a), CYL[1] + q * math.sin(a), z) for a in [k * math.pi / 24 for k in range(48)] for q in [(0.0082 - 0.0011 * math.cos(6 * a)) * w]] for z, w in ((0.0058, 0.94), (0.0062, 1.0), (0.0084, 1.0))], "Bright")
ratchet = loft([[P(q * math.cos(a), CYL[1] + q * math.sin(a), z) for a, q in [(k * math.pi / 6 + (0.22 if k % 2 else 0), 0.0046 if k % 2 else 0.0032) for k in range(12)]] for z in (0.0046, 0.0060)], "Bright")
Cylinder = group("CylinderPivot", [cyl, star, ratchet, turned([(0.050, 0.0036), (0.0530, 0.0036)], "Bright", y=CYL[1], seg=16)], CYL, Barrel)

rounds = []
for i in range(6):
    a = i * math.pi / 3; x, y = CR * math.cos(a), CYL[1] + CR * math.sin(a)
    rounds.append(group(f"Round_{i}", [
        turned([(0.0062, 0.0056), (0.0066, 0.0061), (0.0078, 0.0061), (0.0081, 0.0046), (0.0405, 0.0046)], "Brass", x, y, seg=14),
        turned([(0.0059, 0.0019), (0.0064, 0.0021)], "Bright", x, y, seg=8),
        turned([(0.040, 0.0046), (0.0445, 0.0030), (0.0465, 0.0008)], "Lead", x, y, seg=10)], (x, y, 0.008), Cylinder))

objs = [Frame, Hammer, Trigger, Barrel, Cylinder] + rounds
FAST = bool(os.environ.get("LW_FAST"))   # a quick, rougher look while shaping it
SIZE = 1024 if FAST else 4096         # 2048 showed its pixels up close (Jovan, 22 Dec)
unwrap(objs, SIZE, {"Frame": 2.0, "Rib": 1.6, "Tube": 1.2, "Walnut": 0.9, "Brass": 0.6, "Lead": 0.6}); bake(objs, out, "Revolver", SIZE, 6 if FAST else 24)
export(objs, os.path.join(out, "Revolver.fbx"))

# ---- The round (RevolverRound: Case + Bullet, base at 0, pointing forward) and the bullet that flies (tip at 0) ----
Case = group("Case", [
    turned([(0.0, 0.0052), (0.0004, 0.0061), (0.0014, 0.0061), (0.0018, 0.0043), (0.0027, 0.0046), (0.0234, 0.0046), (0.0238, 0.0043), (0.0238, 0.0039), (0.0185, 0.0038)], "Brass", seg=20),
    turned([(0.0184, 0.0037), (0.0187, 0.0037)], "Bore", seg=12),
    turned([(-0.0003, 0.0017), (0.0004, 0.0020)], "Bright", seg=12)])
LEAD = [(0.0200, 0.0037), (0.0243, 0.0043), (0.0285, 0.0043), (0.0312, 0.0036), (0.0330, 0.0022), (0.0340, 0.0006)]
Bullet = group("Bullet", [turned(LEAD, "Lead", seg=18)])
Flying = group("Flying", [turned([((z - 0.034) * 1.8, r * 1.5) for z, r in LEAD], "Lead", seg=14)])
extra = [Case, Bullet, Flying]
unwrap(extra, 1024)
Bullet.location, Flying.location = P(0, 0.05, 0), P(0, 0.1, 0)   # apart while painting, so they don't shade each other
bake(extra, out, "RevolverRound", size=1024)
Bullet.location = Flying.location = (0, 0, 0)
export([Case, Bullet], os.path.join(out, "RevolverRound.fbx")); export([Flying], os.path.join(out, "RevolverBullet.fbx"))
Case.location = Bullet.location = P(0, -0.06, 0.10); Flying.location = P(0, -0.06, 0.175)   # laid beside the gun to look at

# ---- The show, at the game's own speed (60 frames = 1 second; times from Revolver_Weapon and RevolverLooks) ----
# One shot, then a full reload. Every moment that has, or needs, a sound or an effect is a marker on the timeline and a
# line in Revolver_cues.md. Change a time in the game: change it here too.
OPEN, EACH, CLOSE, SHOT_GAP = 0.45, 0.32, 0.40, 0.35
SHOT, RELOAD = 0.5, 1.3
LOAD = RELOAD + OPEN; SHUT = LOAD + 6 * EACH; END = SHUT + CLOSE
F = lambda t: 1 + 60 * t
s = bpy.context.scene; s.render.fps = 60; s.sync_mode = 'FRAME_DROP'; s.frame_start, s.frame_end = 1, round(F(END + 0.5))
def key(o, axis, times):
    for t, deg in times:
        o.rotation_euler[axis] = math.radians(deg + (90 if axis == 0 else 0)); o.keyframe_insert("rotation_euler", index=axis, frame=F(t))
key(Hammer, 0, [(0, -38), (SHOT, -38), (SHOT + 0.03, 0), (SHOT + 0.12, 0), (SHOT + SHOT_GAP, -38), (RELOAD, -38), (RELOAD + 0.06, 0), (END, 0), (END + 0.16, -38)])
key(Trigger, 0, [(0, 0), (SHOT - 0.03, 0), (SHOT, 16), (SHOT + 0.06, 16), (SHOT + 0.16, 0)])
key(Cylinder, 2, [(0, 0), (SHOT, 0), (SHOT + 0.083, 60)])
key(Barrel, 0, [(0, 0), (RELOAD + OPEN * 0.4, 0), (RELOAD + OPEN * 0.9, 55), (SHUT + CLOSE * 0.2, 55), (SHUT + CLOSE * 0.55, 0)])
THROWN = RELOAD + OPEN * 0.85
for i, r in enumerate(rounds):
    z, t = r.location.copy(), LOAD + i * EACH
    for at, back, hide in ((0, 0, False), (THROWN, 0, False), (THROWN + 0.12, 0.07, False), (THROWN + 0.13, 0.07, True), (t + EACH * 0.4, 0.05, True),
                           (t + EACH * 0.45, 0.05, False), (t + EACH * 0.75, 0.045, False), (t + EACH * 0.95, 0, False)):
        r.location = z + Vector((0, 0, -back)); r.keyframe_insert("location", frame=F(at))
        r.hide_viewport = r.hide_render = hide; r.keyframe_insert("hide_viewport", frame=F(at)); r.keyframe_insert("hide_render", frame=F(at))

INSPECT_CUES = '''
## Pull-out and inspect (F)

Markers on the timeline in `Revolver_Inspect.blend` (`ArtSource/Tools/preview_inspect.py`).

| Frame | Kind | What | When in the game | Status |
|---|---|---|---|---|
| 4 | SFX | Pulled out (cloth / leather) | as it comes out | missing |
| 27 | SFX | Hammer cocked | 0.44 s after it comes out | missing |
| 70 | SFX | Hand shifts | inspect starts | missing |
| 133 | SFX | Rolled over | 1.1 s in | missing |
| 220 | SFX | Breaks open | 2.55 s in | stand-in: needs `shotgun_open` |
| 232 | SFX | Cylinder spins | 2.75 s in | missing |
| 284 | SFX | Snaps shut | 3.6 s in | stand-in: needs `shotgun_close` |
| 284 | VFX | Glint at the latch | 3.6 s in | missing (optional) |
'''
CUES = [  # time, sound or visual, what, when in the game, where it stands
    (SHOT, "VFX", "Muzzle flash + smoke", "the shot", "in game (basic): improve in the VFX pass"),
    (SHOT, "SFX", "Gunshot", "the shot", "stand-in: needs `gunshot`"),
    (SHOT + 0.083, "SFX", "Cylinder clicks round", "0.08 s after the shot", "missing"),
    (SHOT + SHOT_GAP, "SFX", "Hammer cocked", "0.35 s after the shot", "missing"),
    (RELOAD, "SFX", "Latch opens", "reload starts", "stand-in: needs `shotgun_open` (shared with the shotgun)"),
    (THROWN, "VFX", "Six cases thrown out", "0.38 s into opening", "in game; a puff of smoke from the chambers could be added"),
    (THROWN + 0.45, "SFX", "Cases tinkle on the deck", "about 0.45 s after they're thrown", "missing"),
] + [(LOAD + i * EACH + EACH * 0.9, "SFX", f"Round {i + 1} pushed in", "0.29 s into each round", "stand-in: needs `shell_in`") for i in range(6)] + [
    (SHUT + CLOSE * 0.55, "SFX", "Snaps shut", "0.22 s into closing", "stand-in: needs `shotgun_close`. Plays 0.22 s too early now (as closing starts)"),
    (SHUT + CLOSE * 0.55, "VFX", "Tiny spark / glint at the latch", "0.22 s into closing", "missing (optional)"),
    (END + 0.16, "SFX", "Hammer cocked", "just after the reload", "missing"),
]
for t, kind, what, _, _ in CUES: s.timeline_markers.new(f"{kind}: {what}", frame=round(F(t)))
with open(os.path.join(os.path.dirname(blend), "Revolver_cues.md"), "w", encoding="utf-8", newline="\n") as f:
    f.write("# Revolver: where sounds and effects go\n\nMade by `ArtSource/Tools/build_revolver.py` (edit CUES there). Each line is also a marker on the timeline in `Revolver.blend` "
            "(60 frames = 1 second, the game's own speed).\n\n| Frame | Kind | What | When in the game | Status |\n|---|---|---|---|---|\n")
    for t, kind, what, when, status in CUES: f.write(f"| {round(F(t))} | {kind} | {what} | {when} | {status} |\n")
    f.write("\nNot on this timeline: a dry click when you fire empty (SFX, missing); the bullet landing (VFX + SFX, in game; `impact_*` files still stand-ins).\n")
    f.write(INSPECT_CUES)

studio(); outdoors(); os.makedirs(prev, exist_ok=True)
s.frame_set(1)
shot(os.path.join(prev, "side.png"), (0.62, 0.05, 0.075), (0, 0.018, 0.075))
shot(os.path.join(prev, "plate.png"), (0.26, 0.09, 0.02), (0, 0.050, 0.022), 70)
shot(os.path.join(prev, "front.png"), (0.30, 0.18, 0.46), (0, 0.022, 0.08))
shot(os.path.join(prev, "view.png"), (-0.1, 0.2, -0.32), (0, 0.045, 0.06), 55)
s.frame_set(round(F(LOAD + 5.7 * EACH))); shot(os.path.join(prev, "open.png"), (0.26, 0.2, -0.32), (0, 0.045, 0.05))
s.frame_set(1)
shot(os.path.join(prev, "round.png"), (0.16, 0.0, 0.06), (0, -0.06, 0.128), 60, (900, 500))
bpy.ops.wm.save_as_mainfile(filepath=blend)
print("DONE")
