# Lanternwake - preview_inspect.py
# A weapon's pull-out and inspect, seen from the player's own eyes, at the game's speed (60 frames = 1 second).
# SHOW holds the same numbers as WeaponShow.cs: change one, change the other.
#   blender -b <weapon>.blend -P preview_inspect.py -- <out .blend> <picture folder>
import bpy, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Matrix, Vector
out, prev = sys.argv[sys.argv.index("--") + 1:][:2]
# hand: the item's hand position (view metres). keys: seconds, hand moved by (right, up, forward), turned by (pitch, yaw,
# roll). draw: where it comes up from, turned how, and how far it swings past level. brk: opens at, over, shuts at, degrees.
SHOW = {
  "Revolver": dict(hand=(0.18, -0.15, 0.38), draw=((0.02, -0.28, -0.08), (55, 0, -25), -9), brk=(2.55, 0.16, 3.5, 55), spin=2.75, keys=[
    (0.00, (0, 0, 0), (0, 0, 0)),
    (0.40, (-0.165, 0.1, -0.13), (-8, 72, 6)),   # its left side
    (1.05, (-0.165, 0.105, -0.13), (-14, 58, 2)),
    (1.50, (-0.11, 0.105, -0.12), (-14, -60, -12)),   # rolled over: its right side
    (2.15, (-0.11, 0.11, -0.12), (-8, -76, -8)),
    (2.55, (-0.15, 0.055, -0.13), (-18, -6, 22)),   # up, to look into the cylinder
    (2.70, (-0.15, 0.04, -0.13), (-4, -6, 22)),   # a flick down: it breaks open
    (3.50, (-0.15, 0.055, -0.13), (-14, -2, 20)),
    (3.62, (-0.15, 0.075, -0.13), (-30, -2, 14)),   # a flick up: it snaps shut
    (4.00, (0, 0, 0), (0, 0, 0)),
  ]),
  "CoachShotgun": dict(hand=(0.12, -0.14, 0.27), draw=((0.05, -0.3, -0.06), (-40, 0, 25), 7), brk=(1.77, 0.16, 2.71, 42), spin=0, keys=[
    (0.00, (0, 0, 0), (0, 0, 0)),
    (0.40, (-0.03, 0.07, 0), (-12, -32, -8)),   # brought in, tilted to show its right side: never muzzle-right, that drags the left arm through the right
    (1.30, (-0.03, 0.08, 0), (-8, -40, 6)),   # leaned over slowly in the light
    (1.75, (-0.13, 0.045, -0.04), (-34, -6, 14)),   # muzzle up
    (1.93, (-0.13, 0.03, -0.04), (-22, -6, 16)),   # the barrels drop: a look at the shells
    (2.70, (-0.13, 0.045, -0.04), (-28, -3, 14)),
    (2.83, (-0.13, 0.06, -0.04), (-38, -3, 8)),   # flicked up: it snaps shut
    (3.25, (0, 0, 0), (0, 0, 0)),
  ]),
  "LeverRifle": dict(hand=(0.12, -0.14, 0.27), draw=((0.05, -0.3, -0.06), (-40, 0, 25), 7), brk=(1.65, 0.17, 2.1, -55), spin=0, cocked=-32, bolt=0.030, keys=[
    (0.00, (0, 0, 0), (0, 0, 0)),
    (0.40, (-0.03, 0.08, 0), (-12, -32, -8)),   # brought in, tilted to show its loading gate: never muzzle-right (see the Coach Shotgun)
    (1.25, (-0.03, 0.09, 0), (-8, -40, 6)),   # leaned over slowly in the light
    (1.65, (-0.06, 0.09, 0), (-20, -34, 12)),   # leaning so you see down into the top
    (1.82, (-0.06, 0.075, 0), (-12, -34, 16)),   # the lever thrown down: the bolt slides back
    (2.10, (-0.06, 0.085, 0), (-15, -30, 14)),
    (2.22, (-0.06, 0.1, 0), (-24, -26, 8)),   # and snapped up
    (2.65, (0, 0, 0), (0, 0, 0)),
  ]),
  # brk = the reel thumbed round against its spring.
  "HarpoonGun": dict(hand=(0.115, -0.14, 0.26), draw=((0.05, -0.3, -0.06), (-40, 0, 25), 7), brk=(1.70, 0.30, 2.2, -70), spin=0, keys=[
    (0.00, (0, 0, 0), (0, 0, 0)),
    (0.45, (-0.05, 0.08, 0), (-12, -34, -8)),   # tilted to show its lock and the reel: never muzzle-right (see the Coach Shotgun)
    (1.35, (-0.05, 0.09, 0), (-8, -42, 6)),   # leaned over slowly in the light
    (1.70, (-0.08, 0.09, -0.02), (-16, -30, 14)),   # leaning to look down at the reel
    (2.20, (-0.08, 0.085, -0.02), (-14, -28, 15)),
    (2.32, (-0.08, 0.10, -0.02), (-20, -26, 10)),   # the reel springs back tight
    (2.75, (0, 0, 0), (0, 0, 0)),
  ]),
}
NAME = os.path.basename(bpy.data.filepath)[:-6]
W = SHOW[NAME]; HAND, KEYS = W["hand"], W["keys"]
DRAW = 0.5
sm = lambda x: (lambda c: c * c * (3 - 2 * c))(max(0.0, min(1.0, x)))
def inspect(t):
    for (a, o0, e0), (b, o1, e1) in zip(KEYS, KEYS[1:]):
        if t <= b:
            k = sm((t - a) / (b - a))
            return [x + (y - x) * k for x, y in zip(o0, o1)], [x + (y - x) * k for x, y in zip(e0, e1)]
    return [0] * 3, [0] * 3
def draw(t):
    up = 1 - sm(t / (DRAW * 0.7)); over = math.sin(math.pi * max(0, min(1, (t / DRAW - 0.55) / 0.45)))
    m, e, past = W["draw"]
    return [v * up for v in m], [e[0] * up + past * over, e[1] * up, e[2] * up]
AT, OVER, SHUT, DEG = W["brk"]
opened = lambda t: DEG * sm((t - AT) / OVER) * (1 - sm((t - SHUT) / 0.11))
spun = lambda t: 360 * (1 - (1 - max(0, min(1, (t - W["spin"]) / 0.65))) ** 2) if W["spin"] else 0

M = Matrix(((-1, 0, 0), (0, 0, -1), (0, 1, 0)))     # game axes -> Blender's
def rot(e):
    x, y, z = map(math.radians, e)                   # Unity turns: roll, then pitch, then yaw
    return Matrix.Rotation(y, 3, 'Y') @ Matrix.Rotation(x, 3, 'X') @ Matrix.Rotation(z, 3, 'Z')
s = bpy.context.scene
s.timeline_markers.clear()
for o in list(bpy.data.objects):
    if o.name in ("Case", "Bullet", "Flying", "Pellet") or o.name.startswith("Load"): bpy.data.objects.remove(o)
for o in list(bpy.data.objects):
    if o.type != 'MESH': continue
    o.animation_data_clear(); o.hide_viewport = o.hide_render = False
gun = bpy.data.objects.new("Gun", None); s.collection.objects.link(gun); gun.empty_display_size = 0.01
D = bpy.data.objects
for o in list(D):
    if o.type == 'MESH' and o.parent is None: o.parent = gun; o.rotation_euler = (math.pi / 2, 0, 0)
OPENS = D.get("Barrel") or D.get("Barrels") or D.get("Lever") or D["Reel"]
BOLT = D.get("Bolt")   # slides back as a lever goes down
if BOLT: BOLT_HOME = BOLT.location.y = 0.0 - 0.0345
HAMMERS = [o for o in D if o.name.startswith("Hammer")]
SPIN = D.get("CylinderPivot")
if SPIN: SPIN.rotation_euler = (0, 0, 0)
for i in range(6):   # the rounds home in their chambers
    a = i * math.pi / 3
    if f"Round_{i}" in D: D[f"Round_{i}"].location = (-0.013 * math.cos(a), 0.013 * math.sin(a), -0.022)
for n, x in (("Shell_L", 0.012), ("Shell_R", -0.012)):
    if n in D: D[n].location = (x, 0.026, -0.032)
gun.rotation_mode = 'QUATERNION'
START, F = DRAW + 0.6, lambda t: 1 + 60 * t
END = START + KEYS[-1][0]
last = None
for f in range(1, round(F(END + 0.4)) + 1):
    t = (f - 1) / 60
    off, e = draw(t) if t < DRAW else inspect(t - START) if t > START else ([0] * 3, [0] * 3)
    gun.location = M @ Vector([h + o for h, o in zip(HAND, off)])
    q = (M @ rot(e) @ M.transposed()).to_quaternion()
    if last is not None and q.dot(last) < 0: q.negate()
    last = q.copy(); gun.rotation_quaternion = q
    OPENS.rotation_euler[0] = math.radians(90 + opened(t - START)); OPENS.keyframe_insert("rotation_euler", index=0, frame=f)
    if BOLT: BOLT.location.y = BOLT_HOME + W["bolt"] * opened(t - START) / DEG; BOLT.keyframe_insert("location", index=1, frame=f)
    if SPIN: SPIN.rotation_euler[2] = math.radians(spun(t - START)); SPIN.keyframe_insert("rotation_euler", index=2, frame=f)
    for h in HAMMERS: h.rotation_euler[0] = math.radians(90 + W.get("cocked", -38) * sm((t - 0.28) / 0.16)); h.keyframe_insert("rotation_euler", index=0, frame=f)
    gun.keyframe_insert("location", frame=f); gun.keyframe_insert("rotation_quaternion", frame=f)
s.frame_start, s.frame_end = 1, round(F(END + 0.4))
T = lambda i: KEYS[i][0]
CUES = [(0.05, "SFX: Pulled out (cloth / leather)"), (0.44, "SFX: Hammer cocked"), (START + 0.05, "SFX: Inspect: hands shift"),
        (START + AT + 0.03, "SFX: Inspect: breaks open"), (START + SHUT + 0.11, "SFX: Inspect: snaps shut"), (START + SHUT + 0.11, "VFX: Glint")]
if NAME == "HarpoonGun": CUES[3:] = [(START + AT, "SFX: Inspect: reel thumbed round, ratchet clicks"), (START + SHUT + 0.02, "SFX: Inspect: reel springs back")]
if W["spin"]: CUES += [(START + T(2) + 0.05, "SFX: Inspect: rolled over"), (START + W["spin"], "SFX: Inspect: cylinder spins")]   # only one hand can turn it right over
for t, n in CUES: s.timeline_markers.new(n, frame=round(F(t)))
cam = D["Cam"]; cam.parent = None; cam.location = (0, 0, 0)
cam.rotation_euler = (M @ Vector((0, 0, 1))).to_track_quat('-Z', 'Y').to_euler()
cam.data.sensor_fit = 'VERTICAL'; cam.data.angle = math.radians(60); s.render.resolution_x, s.render.resolution_y = 640, 360
s.camera = cam; s.cycles.samples = 8; s.cycles.use_denoising = True
for l in D:
    if l.type == 'LIGHT': l.location += M @ Vector((0.1, -0.1, 0.35))
os.makedirs(prev, exist_ok=True)
names = []
for i, t in enumerate((0.18, 0.8, START + T(1), START + T(2) * 0.8, START + T(2), START + T(3), START + (AT + OVER + SHUT) / 2, START + SHUT + 0.12)):
    s.frame_set(round(F(t))); s.render.filepath = os.path.join(prev, f"i{i}.png"); bpy.ops.render.render(write_still=True); names.append(s.render.filepath)
import numpy as np   # one contact sheet
im = [np.array(bpy.data.images.load(n).pixels[:]).reshape(360, 640, 4) for n in names]
sheet = np.concatenate([np.concatenate(im[4:8], 1), np.concatenate(im[0:4], 1)], 0)
o = bpy.data.images.new("sheet", 2560, 720); o.pixels = sheet.ravel().tolist(); o.filepath_raw = os.path.join(prev, "sheet.png"); o.file_format = 'PNG'; o.save()
for i in list(bpy.data.images):
    if i.name.startswith(("i", "sheet")): bpy.data.images.remove(i)
s.frame_set(1); s.render.fps = 60; s.sync_mode = 'FRAME_DROP'
bpy.ops.wm.save_as_mainfile(filepath=out); print("DONE")
