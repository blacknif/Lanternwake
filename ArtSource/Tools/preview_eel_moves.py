# Lanternwake - preview_eel_moves.py
# Renders a short video of the rigged eel playing EelAnimator's moves (Cruise → Hunt → Coil → Charge → Ram → Bite →
# Hurt → Stunned), using the same maths as Assets/Scripts/Combat/EelAnimator.cs, so the look can be judged before
# touching Unity. If you change the numbers or the maths in EelAnimator, change them here too.
#
#   blender -b --factory-startup -P preview_eel_moves.py -- <Eel.fbx> <out.mp4> [--stills 36,110,200]
#
# Space: EelAnimator works in Unity's eel space (x right, y up, z forward); Blender's is x, -y forward, z up.
# U(x, y, z) → B(x, -z, y). A turn of +θ about Unity's up is +θ about Blender's Z; about Unity's right, +θ about
# Blender's X; about Unity's forward, +θ about Blender's -Y.
import bpy, sys, math
from mathutils import Vector, Quaternion, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
FPS = 24

# ---- EelAnimator's numbers (keep in step) ----
SWING = {"Cruise": 30.0, "Hunt": 38.0, "Charge": 55.0, "Hooked": 60.0}
BEATS = {"Cruise": 0.6, "Hunt": 1.0, "Charge": 3.8, "Hooked": 3.0}
WAVE, CALM, ATTACK, BOB = 0.85, 2.5, 9.0, 0.05
WINDUP, JAW_OPEN, PULL, LUNGE, COIL = 0.35, 55.0, 0.25, 0.55, 62.0
SNAP, RECOVER, RAM_T, HURT_T = 0.1, 0.5, 0.9, 0.6

# ---- The script: (start second, mode, speed m/s), and one-off moves ----
MODES = [(0.0, "Cruise", 1.5), (3.0, "Hunt", 4.0), (4.2, "Coil", 0.5), (4.9, "Charge", 9.0), (6.4, "Hunt", 3.0),
         (11.0, "Stunned", 0.0), (13.5, "Cruise", 1.5)]
EVENTS = [(6.4, "Ram"), (8.0, "Bite"), (9.6, "Hurt")]
LABELS = [(0.0, "Cruise"), (3.0, "Hunt"), (4.2, "Coil"), (4.9, "Charge"), (6.4, "Ram"), (7.2, "Hunt"), (8.0, "Bite"),
          (9.6, "Hurt"), (11.0, "Stunned"), (13.5, "Cruise")]
END = 15.0

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
bones = sorted([b for b in arm.pose.bones if b.name.startswith("Segment")], key=lambda b: int(b.name[7:]))
jaw = arm.pose.bones.get("Jaw")

def u2b(v): return Vector((v[0], -v[2], v[1]))
def b2u(v): return Vector((v[0], v[2], -v[1]))

rest_m = [arm.matrix_world @ b.bone.matrix_local for b in bones]
rest_u = [b2u(m.to_translation()) for m in rest_m]
rest_q = [m.to_quaternion() for m in rest_m]
head_z, tail_z = rest_u[0].z, rest_u[-1].z
n = len(bones)
along = [(head_z - p.z) / (head_z - tail_z) for p in rest_u]
span = abs(head_z - tail_z)
length = span * n / (n - 1)
SAMPLES = 48
jaw_rest = (arm.matrix_world @ jaw.bone.matrix_local) if jaw else None

def smooth(u): u = max(0.0, min(1.0, u)); return u * u * (3 - 2 * u)

state = dict(amp=SWING["Cruise"], beat=BEATS["Cruise"], wave=WAVE, curl=0.0, roll=0.0, phase=0.0)
side = 1.0
dt = 1.0 / FPS
frames = int(END * FPS)
for f in range(frames):
    t = f * dt
    mode, speed = [m for m in MODES if m[0] <= t][-1][1:]
    tAmp, tBeat, tCurl, tRoll, tWave, push, lift, open_, attack = 0, 0, 0, 0, WAVE, 0.0, 0.0, 0.0, False
    if mode == "Hunt": tAmp, tBeat = SWING["Hunt"], BEATS["Hunt"] + speed * 0.1
    elif mode == "Coil":
        tAmp, tBeat, tWave, push, attack = COIL, 0.12, 0.8, -PULL * 0.6, True
        lift = math.sin(t * 40) * 0.015
    elif mode == "Charge": tAmp, tBeat, attack = SWING["Charge"], BEATS["Charge"], True
    elif mode == "Stunned": tAmp, tBeat, tCurl, tRoll = 4.0, 0.2, 0.12 * side, 70 * side
    else: tAmp, tBeat = SWING["Cruise"], BEATS["Cruise"] + speed * 0.1
    k = 1 - math.exp(-dt * (ATTACK if attack else CALM))
    s_ = state
    s_["amp"] += (tAmp - s_["amp"]) * k
    s_["beat"] += (tBeat - s_["beat"]) * k
    s_["wave"] += (tWave - s_["wave"]) * k
    s_["curl"] += (tCurl - s_["curl"]) * (1 - math.exp(-dt * (ATTACK if attack else CALM * 1.5)))
    s_["roll"] += (tRoll - s_["roll"]) * (1 - math.exp(-dt * 3))
    s_["phase"] += 2 * math.pi * s_["beat"] * dt

    extra = 0.0
    for (et, name) in EVENTS:
        u = t - et
        if u < 0: continue
        if name == "Bite" and u < WINDUP + SNAP + RECOVER:
            if u < WINDUP:
                v = smooth(u / WINDUP); push += -PULL * v; lift += 0.12 * v; open_ = JAW_OPEN * v
            elif u < WINDUP + SNAP:
                v = (u - WINDUP) / SNAP
                push += -PULL + (LUNGE + PULL) * (1 - (1 - v) ** 2); lift += 0.12 + (-0.05 - 0.12) * v
                open_ = JAW_OPEN * (1 - v * v)
            else:
                v = min(1, (u - WINDUP - SNAP) / RECOVER)
                push += LUNGE * (1 - smooth(v)) + math.sin(v * 30) * 0.04 * (1 - v); lift += -0.05 * (1 - v)
        if name == "Ram" and u < RAM_T:
            push += -PULL * 1.2 * math.exp(-u * 8); extra += math.sin(u * 16) * 0.3 * math.exp(-u * 4)
            open_ = max(open_, JAW_OPEN * 0.4 * math.exp(-u * 6))
        if name == "Hurt" and u < HURT_T:
            extra += 0.25 * math.exp(-u * 7) * (1 + 0.3 * math.sin(u * 40))

    curl = s_["curl"] + extra
    kk = 2 * math.pi / max(0.2, s_["wave"])
    rollB = Quaternion((0, -1, 0), math.radians(s_["roll"]))
    delta0 = None
    bend, bow = math.radians(s_["amp"]), 2 * curl
    ang = [bend * (0.45 + 0.55 * (j / (SAMPLES - 1))) * math.sin(kk * j / (SAMPLES - 1) - s_["phase"]) + bow * j / (SAMPLES - 1)
           for j in range(SAMPLES)]
    mean = sum(ang) / SAMPLES
    step = span / (SAMPLES - 1)
    bx, bz = [0.0], [0.0]
    for j in range(1, SAMPLES):
        a_ = 0.5 * (ang[j - 1] + ang[j]) - mean
        bx.append(bx[-1] + math.sin(a_) * step); bz.append(bz[-1] - math.cos(a_) * step)
    meanX = sum(bx) / SAMPLES
    for i, pb in enumerate(bones):
        s = along[i]
        fj = min(max(s * (SAMPLES - 1), 0.0), SAMPLES - 1.001); j0 = int(fj); u_ = fj - j0
        x = bx[j0] + (bx[j0 + 1] - bx[j0]) * u_ - meanX
        z = rest_u[0].z + bz[j0] + (bz[j0 + 1] - bz[j0]) * u_
        yaw = -math.degrees(ang[j0] + (ang[j0 + 1] - ang[j0]) * u_ - mean)
        front = max(0.0, 1 - s / 0.45)
        y = lift * front + BOB * math.sin(s_["phase"] * 0.5 + s * 2) * s
        p = Vector((rest_u[i].x + x, rest_u[i].y + y, z + push * (0.6 + 0.4 * front)))
        pB = rollB @ u2b(p)
        q = rollB @ Quaternion((0, 0, 1), math.radians(yaw)) @ rest_q[i]
        m = Matrix.Translation(pB) @ q.to_matrix().to_4x4()
        pb.matrix = arm.matrix_world.inverted() @ m
        if i == 0: delta0 = m @ rest_m[0].inverted()
    if jaw:
        bpy.context.view_layer.update()
        hinge = delta0 @ jaw_rest.to_translation()
        rq = (delta0.to_quaternion() @ Quaternion((1, 0, 0), math.radians(open_)) @ jaw_rest.to_quaternion())
        jaw.matrix = arm.matrix_world.inverted() @ (Matrix.Translation(hinge) @ rq.to_matrix().to_4x4())
    bpy.context.view_layer.update()
    for pb in bones + ([jaw] if jaw else []):
        pb.keyframe_insert("location", frame=f + 1)
        pb.keyframe_insert("rotation_quaternion", frame=f + 1)

# ---- Labels, camera, render ----
sc = bpy.context.scene
sc.frame_start, sc.frame_end = 1, frames
sc.render.fps = FPS
labels = []
for idx, (lt, text) in enumerate(LABELS):
    cu = bpy.data.curves.new(f"L{idx}", 'FONT'); cu.body = text; cu.size = 0.22; cu.align_x = 'CENTER'
    ob = bpy.data.objects.new(f"L{idx}", cu); sc.collection.objects.link(ob)
    ob.location = (0, 0.4, 0.9)
    labels.append(ob)
    mat = bpy.data.materials.new(f"LM{idx}"); mat.diffuse_color = (0.96, 0.65, 0.14, 1); cu.materials.append(mat)
    nxt = LABELS[idx + 1][0] if idx + 1 < len(LABELS) else END + 1
    for fr, hide in ((1, True), (int(lt * FPS) + 1, False), (int(nxt * FPS) + 1, True)):
        ob.hide_render = hide; ob.keyframe_insert("hide_render", frame=fr)
arm.hide_render = True
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'
sc.display.shading.color_type = 'TEXTURE'
sc.world = bpy.data.worlds.new("W"); sc.world.color = (0.06, 0.11, 0.15)
sc.render.resolution_x, sc.render.resolution_y = 960, 540
cd = bpy.data.cameras.new("Cam"); cd.lens = 32
cam = bpy.data.objects.new("Cam", cd); sc.collection.objects.link(cam); sc.camera = cam
cam.location = (2.6, -2.2, 2.0)   # in front and above, to one side: the bends and the mouth both show
if "--cam" in argv:   # --cam x,y,z: look from somewhere else (e.g. 0,0,6 = straight down; 4,-0.6,0.3 = side at the head)
    cam.location = tuple(float(c) for c in argv[argv.index("--cam") + 1].split(","))
    cam.rotation_euler = (Vector((0, 0.1, 0)) - Vector(cam.location)).to_track_quat('-Z', 'Y').to_euler()
cam.rotation_euler = (Vector((0, 0.1, 0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
for ob in labels:   # face the camera
    c = ob.constraints.new('TRACK_TO'); c.target = cam; c.track_axis = 'TRACK_Z'; c.up_axis = 'UP_Y'
if "--stills" in argv:   # stills: --stills 36,110,... → <out folder>/eel_f<frame>.png (for checking without a video player)
    import os
    folder = os.path.dirname(os.path.abspath(out))
    sc.render.image_settings.file_format = 'PNG'
    for fr in [int(x) for x in argv[argv.index("--stills") + 1].split(",")]:
        sc.frame_set(fr)
        sc.render.filepath = os.path.join(folder, f"eel_f{fr}{'_' + argv[argv.index('--tag') + 1] if '--tag' in argv else ''}.png")
        bpy.ops.render.render(write_still=True)
    raise SystemExit(0)
sc.render.filepath = out
try:
    sc.render.image_settings.media_type = 'VIDEO'
except Exception:
    pass
sc.render.image_settings.file_format = 'FFMPEG'
sc.render.ffmpeg.format = 'MPEG4'
sc.render.ffmpeg.codec = 'H264'
sc.render.ffmpeg.constant_rate_factor = 'MEDIUM'
bpy.ops.render.render(animation=True)
print(f"RESULT wrote {out} ({frames} frames)")
