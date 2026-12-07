# Lanternwake - preview_crab_moves.py
# Renders a video of the crab (Crab.fbx from build_crab.py) playing CrabAnimator's moods in a row (Wander → Peck →
# Alert → Chase with clacks → Nip → Back Off → Hurt → Stunned → up again → Dying), using the same maths as
# Assets/Scripts/Combat/CrabAnimator.cs, so the look can be judged before touching Unity. If you change the numbers
# or the maths in CrabAnimator, change them here too.
#
#   blender -b --factory-startup -P preview_crab_moves.py -- <Crab.fbx> <out.mp4> [--stills 40,120] [--cam x,y,z]
#
# The maths runs in Unity's own space (x right, y up, z forward) so it reads line for line like the C#; the
# results are turned into Blender's space at the end (Unity (x, y, z) = Blender (-x, -z, y) mirrored back).
import bpy, sys, math, os, random
from mathutils import Vector, Quaternion, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
FPS = 24
random.seed(3)

# ---- CrabAnimator's numbers (keep in step) ----
STEP_SECONDS, STEP_LIFT, STEP_AFTER = (0.26, 0.13), (0.05, 0.1), 0.09
RISE = (0.09, 0.06, 0.03)
CALM_EASE, ATTACK_EASE = 4.0, 14.0
NIP_WINDUP, NIP_OPEN, LUNGE = 0.3, 60.0, 0.2
SNAP, NIP_RECOVER, HURT_TIME, FLIP_TIME, PECK_TIME, CLACK_TIME, CURL_TIME = 0.09, 0.45, 0.5, 0.4, 1.1, 0.32, 0.6

# ---- The script: (start, mood, sideways m/s, forward m/s, facing degrees); one-off moves; labels ----
SEGMENTS = [(0.0, "Wander", -0.9, 0, 0), (2.2, "Wander", 0, 0, 0), (4.6, "Alert", 0, 0, 0), (5.1, "Chase", 2.6, 0, 0),
            (6.6, "Chase", -2.6, 0, 0), (8.0, "Chase", 0, 0, 25), (9.0, "BackOff", 1.2, -0.6, 25), (10.4, "Wander", 0, 0, 25),
            (14.0, "Wander", 0.6, 0, 0), (15.6, "Wander", 0, 0, 0)]
NIP_AT, HURT_AT, STUN = 8.0, 10.6, (11.4, 14.0)
PECK_AT, CLACK_AT, DIE_AT = [3.0], [5.9, 7.1], 15.6
LABELS = [(0.0, "Wander"), (3.0, "Peck"), (4.6, "Alert"), (5.1, "Chase"), (5.9, "Clack"), (6.3, "Chase"), (8.0, "Nip"),
          (9.0, "Back off"), (10.6, "Hurt"), (11.4, "Stunned"), (14.0, "Up again"), (15.6, "Dying")]
END = 17.4

# ---- Unity's maths ----
UP, RIGHT, FWD = Vector((0, 1, 0)), Vector((1, 0, 0)), Vector((0, 0, 1))
def clamp01(t): return max(0.0, min(1.0, t))
def lerp(a, b, t): return a + (b - a) * clamp01(t)
def smooth(a, b, t): t = clamp01(t); t = -2 * t * t * t + 3 * t * t; return b * t + a * (1 - t)
def towards(a, b, d): return b if abs(b - a) <= d else a + math.copysign(d, b - a)
def AA(deg, axis): return Quaternion(Vector(axis).normalized(), math.radians(deg))
def look(f, up):
    f = f.normalized(); r = up.cross(f).normalized(); u = f.cross(r)
    return Matrix((r, u, f)).transposed().to_quaternion()
def up_across(d): return (UP - d * UP.dot(d)).normalized()
M = Matrix(((-1, 0, 0), (0, 0, 1), (0, -1, 0)))       # Blender → Unity
MI = M.transposed()
def u_vec(v): return M @ Vector(v)
def b_vec(v): return MI @ Vector(v)
def u_rot(mat3): return (M @ mat3 @ MI).to_quaternion()
def b_rot(q): return MI @ q.to_matrix() @ M

# ---- The model ----
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
objs = {o.name: o for o in bpy.data.objects}
for o in objs.values():   # flat: every part placed in the world each frame, as the C# does
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw; o.rotation_mode = 'QUATERNION'
bpy.context.view_layer.update()
def rest(name):
    m = objs[name].matrix_world
    return u_vec(m.to_translation()), u_rot(m.to_3x3().normalized())

body_pos, body_rot = rest("Body")
body_rest_pos, body_rest_rot = body_pos.copy(), body_rot.copy()   # root at the origin, facing +z
half_h = max((objs["Body"].matrix_world @ Vector(c)).z for c in objs["Body"].bound_box) - objs["Body"].matrix_world.to_translation().z

class Leg: pass
legs = []
for s, side in enumerate("LR"):
    for i in range(3):
        n = f"Leg{side}{i}"
        L = Leg(); L.name = n; L.group = (i + s) % 2
        hip, L.rest_u = rest(n); knee, L.rest_l = rest(n + "_Lower"); foot = rest(n + "_Foot")[0]
        L.a, L.b = (knee - hip).length, (foot - knee).length
        u, l = (knee - hip) / L.a, (foot - knee) / L.b
        nrm = u.cross(l).normalized()
        L.off_u = look(u, nrm).inverted() @ L.rest_u
        L.off_l = look(l, nrm).inverted() @ L.rest_l
        L.hip_rel, L.foot_rel, L.home = hip - body_pos, foot - body_pos, foot.copy()
        L.foot_w, L.from_w, L.stepping, L.t = foot.copy(), foot.copy(), False, 0.0
        legs.append(L)

class Claw: pass
claws = []
for side in "LR":
    n = f"Claw{side}"
    C = Claw(); C.name = n
    arm_p, arm_r = rest(n); pin_p, pin_r = rest(n + "_Pincer"); tip_p = rest(n + "_Tip")[0]
    d = (tip_p - arm_p).normalized()
    C.shoulder_rel = arm_p - body_pos
    C.flat = Vector((d.x, 0, d.z)).normalized()
    C.rest_pitch = math.degrees(math.asin(max(-1, min(1, d.y))))
    sd = Vector((math.copysign(1, C.shoulder_rel.x), 0, 0))
    C.outward = (sd - C.flat * sd.dot(C.flat)).normalized()
    C.off_arm = look(d, up_across(d)).inverted() @ arm_r
    C.pin_local_rot = arm_r.inverted() @ pin_r
    C.pin_local_pos = arm_r.inverted() @ (pin_p - arm_p)
    axis = d.cross(UP).normalized()
    if (AA(10, axis) @ d).y > d.y: axis = -axis
    C.pin_axis = pin_r.inverted() @ axis
    C.raise_, C.spread, C.open = 0.0, 0.0, 0.0
    claws.append(C)

# ---- State (as the C# fields) ----
root_p, root_yaw = Vector((0, 0, 0)), 0.0
last_p, velocity = root_p.copy(), Vector((0, 0, 0))
st = dict(stance=0.0, pitch=0.0, roll=0.0, anger=0.0, flip=0.0, curl=0.0, still=0.0)
flip_side = 1.0
alertT = nipT = hurtT = peckT = clackT = dyingT = -1.0
nip_claw = peck_claw = clacks = 0
snapped = pecked = False
hurt_from = Vector((0, 0, -1))
last_mode = None
def rot_root(): return AA(root_yaw, UP)
def tp(v): return root_p + rot_root() @ v
def ground(p): return p - UP * UP.dot(p - root_p)
def flat(v): return v - UP * UP.dot(v)

dt = 1.0 / FPS
frames = int(END * FPS)
keyed = [objs["Body"]] + [objs[L.name] for L in legs] + [objs[L.name + "_Lower"] for L in legs] + \
        [objs[C.name] for C in claws] + [objs[C.name + "_Pincer"] for C in claws]
for o in objs.values():
    if o.type == 'EMPTY': o.hide_render = True
cam_track = []

for f in range(frames):
    t = f * dt
    seg = [s for s in SEGMENTS if s[0] <= t][-1]
    mood, side_v, fwd_v, yaw_goal = seg[1], seg[2], seg[3], seg[4]
    # the brain: move the root
    root_yaw += (yaw_goal - root_yaw) * (1 - math.exp(-dt * 12))
    root_p = root_p + rot_root() @ Vector((side_v, 0, fwd_v)) * dt
    stunned = STUN[0] <= t < STUN[1]
    alive = t < DIE_AT
    # events
    if abs(t - NIP_AT) < dt / 2: nip_claw, nipT, snapped, peckT, clackT = 0, 0.0, False, -1.0, -1.0
    if abs(t - HURT_AT) < dt / 2: hurtT = 0.0; d = rot_root().inverted() @ Vector((-1, 0, 0)); d.y = 0; hurt_from = d.normalized()
    if abs(t - STUN[0]) < dt / 2: flip_side = -1.0
    if abs(t - DIE_AT) < dt / 2: dyingT = 0.0

    # ---- LateUpdate ----
    moved = (root_p - last_p) / dt; last_p = root_p.copy()
    velocity = velocity.lerp(moved, 1 - math.exp(-dt * 10))
    speed = Vector((velocity.x, 0, velocity.z)).length
    st["still"] = st["still"] + dt if speed < 0.12 else 0.0
    if mood != last_mode:
        if mood == "Alert": alertT = 0.0
        last_mode = mood
    dying = dyingT >= 0
    tStance = tPitch = tRoll = tRaise = tSpread = tOpen = tAnger = 0.0
    attack = False
    if dying or stunned:
        tRaise = -10 + math.sin(t * 5) * 15; tOpen = 10; attack = dying
    elif mood == "Alert": tStance, tPitch, tRaise, tSpread, tOpen, tAnger, attack = RISE[0], 10, 45, 30, 40, 0.6, True
    elif mood == "Chase": tStance, tPitch, tRaise, tSpread, tOpen, tAnger, attack = RISE[1], 6, 35, 25, 22 + 10 * math.sin(t * 6), 1.0, True
    elif mood == "BackOff": tStance, tPitch, tRaise, tSpread, tOpen, tAnger = RISE[2], -4, 25, -15, 10, 0.8
    k = 1 - math.exp(-dt * (ATTACK_EASE if attack else CALM_EASE))
    for key, goal in (("stance", tStance), ("pitch", tPitch), ("roll", tRoll), ("anger", tAnger)):
        st[key] = lerp(st[key], goal, k)
    st["flip"] = towards(st["flip"], 1.0 if (dying or stunned) else 0.0, dt / FLIP_TIME)
    flip_ease = smooth(0, 1, st["flip"])
    hop = math.sin(math.pi * st["flip"]) * 0.18 * (1 if 0 < st["flip"] < 1 else 0)
    if dying: dyingT += dt; st["curl"] = smooth(0, 1, dyingT / CURL_TIME)
    else: st["curl"] = towards(st["curl"], 0, dt)
    for C in claws:
        C.raise_ = lerp(C.raise_, tRaise, k); C.spread = lerp(C.spread, tSpread, k); C.open = lerp(C.open, tOpen, k)
    lean = body_dip = 0.0
    if alertT >= 0:
        alertT += dt; hop += math.sin(math.pi * clamp01(alertT / 0.25)) * 0.06
        if alertT > 0.25: alertT = -1.0
    shove = Vector((0, 0, 0))
    if hurtT >= 0:
        hurtT += dt; e = math.exp(-hurtT * 8)
        shove = hurt_from * 0.08 * e
        for C in claws: C.raise_ = max(C.raise_, tRaise + 25 * e)
        if hurtT > HURT_TIME: hurtT = -1.0
    hurt_tilt = -hurt_from.dot(RIGHT) * 18 * math.exp(-hurtT * 8) if hurtT >= 0 else 0.0
    pitch_now = st["pitch"]
    # nip
    if nipT >= 0:
        nipT += dt; w, tt = NIP_WINDUP, nipT
        c, other = claws[nip_claw], claws[1 - nip_claw]
        if tt < w:
            u = smooth(0, 1, tt / w); lean -= 0.08 * u; pitch_now += 12 * u
            c.raise_ = lerp(c.raise_, 70, u); c.spread = lerp(c.spread, 25, u); c.open = lerp(c.open, NIP_OPEN, u)
            other.raise_ = max(other.raise_, 20 * u)
        elif tt < w + SNAP:
            u = (tt - w) / SNAP; e = 1 - (1 - u) * (1 - u)
            lean += lerp(-0.08, LUNGE, e); pitch_now += lerp(12, -8, e); body_dip -= 0.03 * e
            c.raise_ = lerp(70, -10, e); c.spread = lerp(25, -15, e); c.open = lerp(NIP_OPEN, -14, e * e)
        else:
            snapped = True
            u = clamp01((tt - w - SNAP) / NIP_RECOVER); back = 1 - smooth(0, 1, u)
            lean += LUNGE * back + math.sin(u * 28) * 0.02 * (1 - u); pitch_now -= 8 * back; body_dip -= 0.03 * back
            c.open = lerp(-14, c.open, u)
            if u >= 1: nipT = -1.0
    # peck
    if peckT < 0 and any(abs(t - p) < dt / 2 for p in PECK_AT): peckT, pecked, peck_claw = 0.0, False, 1
    if peckT >= 0:
        peckT += dt; c = claws[peck_claw]; tt = peckT
        if tt < 0.35: u = smooth(0, 1, tt / 0.35); r, s_, o = -35 * u, -15 * u, 30 * u; body_dip -= 0.02 * u
        elif tt < 0.45: u = (tt - 0.35) / 0.1; r, s_, o = -35, -15, lerp(30, -12, u); body_dip -= 0.02
        elif tt < 0.8: u = smooth(0, 1, (tt - 0.45) / 0.35); r, s_, o = lerp(-35, 15, u), lerp(-15, -35, u), -12; body_dip -= 0.02 * (1 - u)
        else: u = smooth(0, 1, (tt - 0.8) / (PECK_TIME - 0.8)); r, s_, o = lerp(15, 0, u), lerp(-35, 0, u), lerp(-12, 0, u)
        c.raise_, c.spread, c.open = r, s_, o
        if peckT >= PECK_TIME: peckT = -1.0
    # clack
    if clackT < 0 and mood == "Chase" and nipT < 0 and any(abs(t - p) < dt / 2 for p in CLACK_AT): clackT = 0.0
    if clackT >= 0:
        clackT += dt; tt = clackT
        if tt < 0.08: o = lerp(20, 45, tt / 0.08)
        elif tt < 0.12: o = -12
        elif tt < 0.2: o = 40
        elif tt < 0.24: o = -12
        else: o = lerp(-12, 22, (tt - 0.24) / (CLACK_TIME - 0.24))
        for C in claws: C.open = o
        if clackT >= CLACK_TIME: clackT = -1.0

    # ---- Body ----
    in_air = sum(1 for L in legs if L.stepping)
    bob = -0.012 * in_air / 3
    pos = body_rest_pos + UP * (st["stance"] + bob + body_dip) + FWD * lean + shove
    pos.y = lerp(pos.y, half_h + 0.01, flip_ease) + hop
    delta = AA(flip_side * 180 * flip_ease, FWD) @ AA(st["roll"] + hurt_tilt, FWD) @ AA(-pitch_now, RIGHT)
    shrink = 1.0 if alive else max(0.0, 1 - clamp01((t - DIE_AT) / 1.2) ** 2)
    R = rot_root()
    placed = {"Body": (tp(pos), R @ delta @ body_rest_rot)}

    # ---- Claws ----
    for C in claws:
        sp = math.radians(C.spread)
        fl = (C.flat * math.cos(sp) + C.outward * math.sin(sp)).normalized()
        pt = math.radians(max(-60, min(80, C.rest_pitch + C.raise_)))
        d = fl * math.cos(pt) + UP * math.sin(pt)
        arm_p = tp(pos + delta @ (C.shoulder_rel * shrink))
        arm_r = R @ delta @ look(d, up_across(d)) @ C.off_arm
        pin_r = arm_r @ C.pin_local_rot @ AA(C.open, C.pin_axis)
        placed[C.name] = (arm_p, arm_r)
        placed[C.name + "_Pincer"] = (arm_p + arm_r @ (C.pin_local_pos * shrink), pin_r)

    # ---- Legs: Step ----
    on_back = flip_ease > 0.5
    duration = lerp(STEP_SECONDS[0], STEP_SECONDS[1], st["anger"]) / (1 + speed * 0.15)
    lift = lerp(STEP_LIFT[0], STEP_LIFT[1], st["anger"])
    lead = velocity * duration * 0.6
    if on_back:
        for L in legs: L.stepping = False; L.foot_w = ground(tp(L.home))
    else:
        busy = [any(L.stepping for L in legs if L.group == g) for g in (0, 1)]
        if not busy[0] and not busy[1]:
            need = STEP_AFTER if (speed > 0.08 or st["still"] < 0.3) else 0.025
            group, worst = -1, need
            for L in legs:
                stray = flat(L.foot_w - tp(L.home)).length
                if stray > worst: worst, group = stray, L.group
            if group >= 0:
                for L in legs:
                    if L.group == group: L.stepping, L.t, L.from_w = True, 0.0, L.foot_w.copy()
        for L in legs:
            home = tp(L.home)
            if flat(L.foot_w - home).length > STEP_AFTER * 4: L.foot_w, L.stepping = home, False; continue
            if not L.stepping: continue
            L.t += dt / duration
            target = ground(home + lead)
            u = smooth(0, 1, clamp01(L.t))
            L.foot_w = L.from_w.lerp(target, u) + UP * (lift * math.sin(math.pi * clamp01(L.t)))
            if L.t >= 1: L.foot_w, L.stepping = target, False
    up_w = R @ (delta @ UP)
    for i, L in enumerate(legs):
        hip = tp(pos + delta @ (L.hip_rel * shrink))
        foot = L.foot_w.copy()
        if flip_ease > 0:
            w = 1 - st["curl"]
            air = L.foot_rel + Vector((0, math.sin(t * 14 + i * 1.3) * 0.05, math.cos(t * 11 + i) * 0.04)) * w
            belly = L.hip_rel * 0.6 + Vector((0, -1, 0)) * half_h * 0.9
            air = air.lerp(belly, st["curl"] * 0.8)
            foot = foot.lerp(tp(pos + delta @ (air * shrink)), flip_ease)
        outward = R @ (delta @ Vector((L.hip_rel.x, 0, L.hip_rel.z)).normalized())
        hint = (up_w + outward * 0.25).normalized()
        # Reach
        a, b = L.a * max(shrink, 1e-4), L.b * max(shrink, 1e-4)
        to_foot = foot - hip
        dd = max(abs(a - b) + 0.001, min(a + b - 0.001, to_foot.length))
        along = to_foot.normalized() if to_foot.length > 1e-4 else -hint
        foot = hip + along * dd
        cs = max(-1, min(1, (a * a + dd * dd - b * b) / (2 * a * dd)))
        bend = hint - along * hint.dot(along)
        bend = bend.normalized() if bend.length > 1e-3 else UP
        knee = hip + a * (along * cs + bend * math.sqrt(1 - cs * cs))
        u, l = (knee - hip) / a, (foot - knee) / b
        nrm = u.cross(l).normalized()
        placed[L.name] = (hip, look(u, nrm) @ L.off_u)
        placed[L.name + "_Lower"] = (knee, look(l, nrm) @ L.off_l)

    for name, (p, q) in placed.items():
        o = objs[name]
        o.matrix_world = Matrix.Translation(b_vec(p)) @ b_rot(q).to_4x4() @ Matrix.Scale(max(shrink, 0.001), 4)
    bpy.context.view_layer.update()
    for o in keyed:
        o.keyframe_insert("location", frame=f + 1); o.keyframe_insert("rotation_quaternion", frame=f + 1)
        o.keyframe_insert("scale", frame=f + 1)
    cam_track.append(b_vec(root_p))

# ---- Labels, camera, render ----
sc = bpy.context.scene
sc.frame_start, sc.frame_end = 1, frames
sc.render.fps = FPS
cd = bpy.data.cameras.new("Cam"); cd.lens = 35
cam = bpy.data.objects.new("Cam", cd); sc.collection.objects.link(cam); sc.camera = cam
offset = Vector((0.9, -3.0, 1.5))
if "--cam" in argv: offset = Vector(float(c) for c in argv[argv.index("--cam") + 1].split(","))
smoothed = cam_track[0].copy()
for f, p in enumerate(cam_track):
    smoothed = smoothed.lerp(p, 0.15)
    cam.location = smoothed + offset
    cam.rotation_euler = (smoothed + Vector((0, 0, 0.2)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam.keyframe_insert("location", frame=f + 1); cam.keyframe_insert("rotation_euler", frame=f + 1)
labels = []
for idx, (lt, text) in enumerate(LABELS):
    cu = bpy.data.curves.new(f"L{idx}", 'FONT'); cu.body = text; cu.size = 0.2; cu.align_x = 'CENTER'
    ob = bpy.data.objects.new(f"L{idx}", cu); sc.collection.objects.link(ob)
    ob.parent = cam; ob.location = (0, 0.62, -3); ob.visible_shadow = False
    mat = bpy.data.materials.new(f"LM{idx}"); mat.diffuse_color = (0.96, 0.65, 0.14, 1); cu.materials.append(mat)
    nxt = LABELS[idx + 1][0] if idx + 1 < len(LABELS) else END + 1
    for fr, hide in ((1, True), (int(lt * FPS) + 1, False), (int(nxt * FPS) + 1, True)):
        ob.hide_render = hide; ob.keyframe_insert("hide_render", frame=fr)
bpy.ops.mesh.primitive_plane_add(size=40)
sand = bpy.context.object
sm = bpy.data.materials.new("Sand"); sm.diffuse_color = (0.78, 0.7, 0.55, 1); sand.data.materials.append(sm)
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'
sc.display.shading.color_type = 'TEXTURE'
sc.display.shading.show_shadows = True
sc.world = bpy.data.worlds.new("W"); sc.world.color = (0.45, 0.6, 0.7)
sc.render.resolution_x, sc.render.resolution_y = 960, 540
if "--stills" in argv:
    folder = os.path.dirname(os.path.abspath(out))
    sc.render.image_settings.file_format = 'PNG'
    for fr in [int(x) for x in argv[argv.index("--stills") + 1].split(",")]:
        sc.frame_set(fr)
        sc.render.filepath = os.path.join(folder, f"crab_f{fr}.png")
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
