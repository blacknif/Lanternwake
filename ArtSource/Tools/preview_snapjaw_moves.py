# Lanternwake - preview_snapjaw_moves.py
# Renders a video of Old Snapjaw (Snapjaw.fbx from build_snapjaw.py) going through his fight: rising and roaring,
# walking, Snap, Charge, Slam, Call Crabs, shell open with hits, a round won, a pinned claw, Burrow. It runs the same
# maths as SnapjawBoss.Show (body, shell, claw arms) and SnapjawAnimator (legs, pincers, face), so the look can be
# judged before Unity. If you change the numbers or the maths there, change them here too.
#
#   blender -b --factory-startup -P preview_snapjaw_moves.py -- <Snapjaw.fbx> <out.mp4> [--stills 40,120] [--cam x,y,z]
#
# The maths runs in Unity's space (x right, y up, z forward), like the C#; results are turned into Blender's at the end.
import bpy, sys, math, os, random
from mathutils import Vector, Quaternion, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
FPS = 24
random.seed(5)

# ---- SnapjawBoss / SnapjawAnimator numbers (keep in step) ----
PHASES = {"Snap": [0.6, 0.25, 0.6], "Charge": [1.0, 1.2, 0.8], "Slam": [0.8, 0.25, 0.7], "CallCrabs": [1.2, 0.6],
          "Burrow": [0.8, 1.5, 0.5, 0.3, 0.9]}
DEEP, WAKE = 4.0, 3.0
STEP_SECONDS, STEP_LIFT, STEP_AFTER, BREATHE = (0.5, 0.17), 0.35, 0.5, 0.03
EYE_TURN, JAW_OPEN, PINCER_WIDE, PINCER_SHUT = 40.0, 32.0, 32.0, -18.0
ROAR, GASP, BLINK, GRUMBLE, CHOMP = 1.2, 0.45, 0.14, 0.7, 0.3

# ---- The script: (start, state, attack); movement (start, forward m/s, sideways m/s, turn deg/s); moments ----
TIMELINE = [(0.0, "Waking", None), (3.0, "Fighting", None), (6.4, "Attacking", "Snap"), (7.85, "Fighting", None),
            (8.8, "Attacking", "Charge"), (11.8, "Fighting", None), (12.4, "Attacking", "Slam"), (14.15, "Fighting", None),
            (14.6, "Attacking", "CallCrabs"), (16.4, "Open", None), (19.4, "RoundBreak", None), (20.6, "Fighting", None),
            (22.8, "Attacking", "Burrow"), (26.8, "Fighting", None)]
MOVES = [(0.0, 0, 0, 0), (4.4, 3.0, 0, 0), (5.6, 0, 2.5, -20), (6.4, 0, 0, 0), (7.85, 0, -2.5, 0), (8.8, 0, 0, 0),
         (9.8, 10.0, 0, 0), (11.0, 0, 0, 0), (11.8, 0, 0, 30), (12.4, 0, 0, 0), (20.6, 2.5, 0, 0), (21.6, 0, 0, 0),
         (23.6, 6.0, 0, 0), (25.4, 0, 0, 0)]
HITS = [17.3, 18.1, 18.6]
PINNED = (20.6, 22.6)
LABELS = [(0.0, "Waking"), (3.0, "Roar"), (4.3, "Walk"), (6.4, "Snap"), (8.8, "Charge"), (12.4, "Slam"),
          (14.6, "Call crabs"), (16.4, "Shell open (dizzy)"), (17.3, "Hit!"), (19.4, "Round won"), (20.6, "Claw pinned"),
          (22.8, "Burrow"), (25.6, "Burst out")]
END = 28.0

# ---- Unity's maths ----
UP, RIGHT, FWD = Vector((0, 1, 0)), Vector((1, 0, 0)), Vector((0, 0, 1))
def clamp01(t): return max(0.0, min(1.0, t))
def lerp(a, b, t): return a + (b - a) * clamp01(t)
def smooth(a, b, t): t = clamp01(t); t = -2 * t * t * t + 3 * t * t; return b * t + a * (1 - t)
def towards(a, b, d): return b if abs(b - a) <= d else a + math.copysign(d, b - a)
def AA(deg, axis): return Quaternion(Vector(axis).normalized(), math.radians(deg))
def euler(x, y, z): return AA(y, UP) @ AA(x, RIGHT) @ AA(z, FWD)   # Unity's Euler order: z, then x, then y
def look(f, up):
    f = f.normalized(); r = up.cross(f).normalized(); u = f.cross(r)
    return Matrix((r, u, f)).transposed().to_quaternion()
M = Matrix(((-1, 0, 0), (0, 0, 1), (0, -1, 0)))
MI = M.transposed()
def u_vec(v): return M @ Vector(v)
def b_vec(v): return MI @ Vector(v)
def u_rot(mat3): return (M @ mat3 @ MI).to_quaternion()
def b_rot(q): return MI @ q.to_matrix() @ M
def k_of(dt, rate): return 1 - math.exp(-dt * rate)

# ---- The model, flattened: every part placed in the world each frame ----
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
objs = {o.name: o for o in bpy.data.objects}
for o in objs.values():
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw; o.rotation_mode = 'QUATERNION'
bpy.context.view_layer.update()
def rest(name):
    m = objs[name].matrix_world
    return u_vec(m.to_translation()), u_rot(m.to_3x3().normalized())

body0, body_r0 = rest("Body")
half_h = (max((objs["Body"].matrix_world @ Vector(c)).z for c in objs["Body"].bound_box)
          - min((objs["Body"].matrix_world @ Vector(c)).z for c in objs["Body"].bound_box)) / 2
def rel(name):   # a part's pivot and rotation against the body, at rest (boss faces +z at the origin)
    p, r = rest(name)
    return p - body0, r

class Leg: pass
legs = []
for s, side in enumerate("LR"):
    for i in range(4):
        n = f"Leg{side}{i}"
        L = Leg(); L.name = n; L.group = (i + s) % 2
        hip, ru = rest(n); knee, rl = rest(n + "_Lower"); foot = rest(n + "_Foot")[0]
        L.a, L.b = (knee - hip).length, (foot - knee).length
        u, l = (knee - hip) / L.a, (foot - knee) / L.b
        nrm = u.cross(l).normalized()
        L.off_u, L.off_l = look(u, nrm).inverted() @ ru, look(l, nrm).inverted() @ rl
        L.hip_rel = hip - body0
        L.tuck_rel = Vector((L.hip_rel.x * 0.85, -half_h * 0.7, L.hip_rel.z * 0.9))
        L.home = foot.copy()
        L.foot_w, L.from_w, L.stepping, L.t = foot.copy(), foot.copy(), False, 0.0
        legs.append(L)

class Pin: pass
pins = []
for n in ("ClawBig", "ClawSmall"):
    P = Pin(); P.name = n
    P.arm_rel, P.arm_r = rel(n)
    fp, P.fin_r = rest(n + "_Pincer"); tp_ = rest(n + "_Tip")[0]
    P.fin_off = fp - (P.arm_rel + body0)
    P.tip_off = tp_ - (P.arm_rel + body0)
    d = P.tip_off.normalized()
    axis = d.cross(UP).normalized()
    if (AA(10, axis) @ d).y > d.y: axis = -axis
    P.axis = P.fin_r.inverted() @ axis
    P.open, P.turn = 0.0, Quaternion()
    pins.append(P)

class Eye: pass
eyes = []
for side in "LR":
    E = Eye(); E.name = f"Eye{side}"
    E.rel, E.r = rel(E.name)
    bp, E.ball_r = rest(E.name + "_Ball")
    E.ball_off = bp - (E.rel + body0)
    E.side = math.copysign(1, E.rel.x)
    E.yaw = E.pitch = 0.0
    eyes.append(E)
jaw_rel, jaw_r = rel("Jaw")
shell_rel, shell_r = rel("Shell")
cracks = [(n,) + rel(n) for n in ("Crack1", "Crack2")]

# ---- State ----
root_p, root_yaw = Vector((0, 0, 0)), 0.0
last_p, velocity = root_p.copy(), Vector()
sink, lift, lean = DEEP, 0.0, Quaternion()
jaw = 0.0; squint = 0.75; perk = droop = dizzy = splay = 0.0
roarT = gaspT = burstT = chompT = grumbleT = blinkT = -1.0
next_blink, next_grumble, clack_phase = 2.0, 5.0, 0.0
last_state, last_phase_key = None, None
def rot_root(): return AA(root_yaw, UP)
def ground(p): return p - UP * UP.dot(p - root_p)
def flat(v): return v - UP * UP.dot(v)
def now_state(t):
    cur = TIMELINE[0]
    for e in TIMELINE:
        if t >= e[0]: cur = e
    return cur
def phase_of(attack, age):
    acc = 0.0
    for i, d in enumerate(PHASES[attack]):
        if age < acc + d: return i, age - acc
        acc += d
    return len(PHASES[attack]) - 1, age - acc + PHASES[attack][-1]
def move_at(t):
    cur = MOVES[0]
    for m in MOVES:
        if t >= m[0]: cur = m
    return cur

dt = 1.0 / FPS
frames = int(END * FPS)
names = ["Body", "Shell", "Jaw", "Crack1", "Crack2"] + [L.name for L in legs] + [L.name + "_Lower" for L in legs] + \
        [P.name for P in pins] + [P.name + "_Pincer" for P in pins] + [E.name for E in eyes] + [E.name + "_Ball" for E in eyes]
keyed = [objs[n] for n in names]
for o in objs.values():
    if o.type == 'EMPTY': o.hide_render = True
cam_track = []

for f in range(frames):
    t = f * dt
    start, state, attack = now_state(t)
    age = t - start
    phase, page = phase_of(attack, age) if attack else (0, age)
    # movement (host side in the game: SnapjawBoss moves the root)
    _, fwd, side_v, turn = move_at(t)
    if state == "Attacking" and attack == "Burrow" and phase in (1, 2): fwd = 6.0
    root_yaw += turn * dt
    root_p = root_p + rot_root() @ Vector((side_v, 0, fwd)) * dt
    moved = (root_p - last_p) / dt; last_p = root_p.copy()
    velocity = velocity.lerp(moved, k_of(dt, 8)); speed = Vector((velocity.x, 0, velocity.z)).length
    pinned = PINNED[0] <= t < PINNED[1]

    # moments (SnapjawAnimator.Watch / OnPhaseBegan / OnFlashed)
    if state != last_state:
        if last_state == "Waking": roarT = 0.0
        last_state = state
    key = (start, phase)
    if key != last_phase_key:
        last_phase_key = key
        if attack == "Snap" and phase == 1: chompT = 0.0
        if attack == "Burrow" and phase == 3: burstT = 0.0
    for h in HITS:
        if h <= t < h + dt: gaspT = 0.0
    for name_, length in (("roarT", ROAR), ("gaspT", GASP), ("burstT", 0.9), ("chompT", CHOMP), ("grumbleT", GRUMBLE)):
        v = globals()[name_]
        if v >= 0: v += dt; globals()[name_] = v if v < length else -1.0
    if blinkT >= 0:
        blinkT += dt
        if blinkT >= BLINK: blinkT = -1.0; next_blink = t + random.uniform(2.5, 6)
    if state == "Fighting" and grumbleT < 0 and t >= next_grumble: grumbleT = 0.0; next_grumble = t + random.uniform(4, 8)
    elif state != "Fighting": next_grumble = max(next_grumble, t + 2)

    # ---- SnapjawBoss.Show: sink, hop, lean, shell, claw arms ----
    underground = attack == "Burrow" and phase in (1, 2)
    hidden = underground
    if underground: sink = 2.4
    sink_to = DEEP if state == "Resetting" else 2.4 if (attack == "Burrow" and phase == 0) else 0.0
    rate = DEEP / WAKE if state == "Waking" else (2.4 / 0.8 if phase == 0 else 2.4 / 0.2) if attack == "Burrow" else 1.1 / 1.5
    sink = towards(sink, sink_to, dt * rate)
    hop = 0.0
    if attack == "Slam":
        hop = smooth(0, 1.2, page / PHASES["Slam"][0]) if phase == 0 else max(0.0, 1.2 - page / 0.08 * 1.2) if phase == 1 else 0.0
    lift = towards(lift, 1.0 if state == "Open" else 0.0, dt * 4)
    tl = (euler(math.sin(t * 23) * 3, 0, math.sin(t * 31) * 3) if state == "Waking"
          else euler(0, math.sin(t * 1.4) * 6, math.sin(t * 2.1) * 3) if state == "Open"
          else euler(-12, 0, math.sin(t * 9) * 4) if state == "RoundBreak"
          else euler(8, 0, math.sin(t * 30) * 1.5) if attack == "Charge" and phase == 0
          else euler(6, 0, 0) if attack == "Charge" and phase == 1
          else euler(-6 + math.sin(t * 12) * 2, 0, 0) if attack == "CallCrabs" and phase == 0 else Quaternion())
    lean = lean.slerp(tl, k_of(dt, 6))
    big = Vector(); small = Vector(); arate = 12.0
    if pinned: big = Vector((20 + math.sin(t * 25) * 4, math.sin(t * 17) * 5, 0))
    elif attack == "Snap":
        if phase == 0: big = Vector((-55 * smooth(0, 1, page / 0.6), -15, 0))
        elif phase == 1: big = Vector((25, 10, 0)); arate = 40
    if attack == "Charge" and phase in (0, 1):
        small = Vector((-45 if phase == 0 else -15, 0, 0))
        if not pinned: big = small.copy()
    elif attack == "CallCrabs" and phase == 0:
        c = math.sin(t * 18) * 10; small = Vector((-70, -c, 0))
        if not pinned: big = Vector((-70, c, 0))
    pins[0].turn = pins[0].turn.slerp(euler(*big), k_of(dt, arate))
    pins[1].turn = pins[1].turn.slerp(euler(*small), k_of(dt, 12))

    # ---- SnapjawAnimator: face and pincers ----
    tJaw, tSq, tPerk, tDroop, tDiz, tSplay, lk = 0.0, 0.75, 0.0, 0.0, 0.0, 0.0, 1.0
    tBig, tSmall, prate, squeezed, glare = 8 + math.sin(t * 1.3) * 3, 8 + math.sin(t * 1.1 + 1) * 3, 14.0, False, False
    if state == "Waking": tSq = 0.35; tJaw = 0.12 + 0.1 * math.sin(t * 23); lk = 0; tBig = tSmall = 15 + 12 * math.sin(t * 9)
    elif state == "Open": tDiz = 1; tSq = 0.55; tJaw = 0.45 + 0.08 * math.sin(t * 2.3); tDroop = 30; tSplay = 1; lk = 0; tBig = tSmall = 22
    elif state == "RoundBreak": tJaw = 0.85; tSq = 0.15; tPerk = -30; tDroop = 15; tBig = tSmall = 30; lk = 0; squeezed = True
    elif state == "Attacking":
        if attack == "Snap":
            if phase == 0: tSq = 0.5; tBig = PINCER_WIDE * 1.3; tSmall = 12
            elif phase == 1: tSq = 1; tBig = PINCER_SHUT; prate = 60
            else: tBig = lerp(PINCER_SHUT, 8, page / 0.6)
        elif attack == "Charge":
            if phase == 0: lk = 0.3; tPerk = 25; tSq = 0.55; tJaw = 0.25 + 0.3 * abs(math.sin(t * 14)); tBig = tSmall = 30
            elif phase == 1: lk = 0; tPerk = -20; tSq = 0.6; tJaw = 0.6; tBig = tSmall = 20
            else: tDiz = 0.6; tJaw = 0.3; tSq = 0.8; lk = 0.4
        elif attack == "Slam":
            if phase == 0: tJaw = 0.7; tSq = 1.2; tPerk = -20; tBig = tSmall = PINCER_WIDE; lk = 0.5
            elif phase == 1: tJaw = 0; tSq = 0.35; tBig = tSmall = PINCER_SHUT; prate = 40; squeezed = True
            else: tJaw = 0.1
        elif attack == "CallCrabs":
            if phase == 0:
                tJaw = 0.8 + 0.1 * math.sin(t * 9); tSq = 1.1; tPerk = -25; lk = 0.2
                c = math.sin(t * 18); tBig = tSmall = 30 if c > 0 else PINCER_SHUT; prate = 50
            else: tJaw = 0.2
        elif attack == "Burrow" and phase == 0: tSq = 0.1; tJaw = 0.1; squeezed = True; lk = 0
    elif grumbleT >= 0: tJaw = 0.22 * abs(math.sin(grumbleT * 11))
    if roarT >= 0:
        u = roarT / ROAR; e = math.sin(math.pi * clamp01(u * 1.6)) * (1 if u < 0.62 else 1 - (u - 0.62) / 0.38)
        tJaw = max(tJaw, clamp01(u * 5) * (1 - smooth(0, 1, (u - 0.7) / 0.3)) + 0.05 * math.sin(t * 40))
        tSq = lerp(tSq, 1.25, u * 5); tPerk = min(tPerk, -18 * clamp01(e + 0.2)); tBig = tSmall = PINCER_WIDE; lk = 0.3
    if burstT >= 0: e = 1 - burstT / 0.9; tJaw = max(tJaw, 0.9 * e); tSq = max(tSq, lerp(0.75, 1.25, e))
    if chompT >= 0: tJaw = max(tJaw, 0.35 * math.sin(math.pi * chompT / CHOMP))
    if gaspT >= 0: e = math.exp(-gaspT * 7); tJaw = max(tJaw, 0.9 * e); tSq = max(tSq, 1.3 * e); tPerk -= 15 * e
    if pinned:
        tBig = 28 + math.sin(t * 25) * 6
        if state != "Open": glare = True; tSq = min(tSq, 0.5)
    k = k_of(dt, 12)
    jaw = lerp(jaw, clamp01(tJaw), k_of(dt, 18)); squint = lerp(squint, tSq, k); perk = lerp(perk, tPerk, k)
    droop = lerp(droop, tDroop, k_of(dt, 4)); dizzy = lerp(dizzy, tDiz, k_of(dt, 4)); splay = lerp(splay, tSplay, k_of(dt, 4))
    pins[0].open = lerp(pins[0].open, tBig, k_of(dt, prate)); pins[1].open = lerp(pins[1].open, tSmall, k_of(dt, min(prate, 30)))
    if blinkT < 0 and t >= next_blink and not squeezed and gaspT < 0: blinkT = 0.0
    lid = 1 - 0.92 * math.sin(math.pi * clamp01(blinkT / BLINK)) if blinkT >= 0 else 1.0

    # ---- Body ----
    R = rot_root()
    B = R @ lean
    calm = 1.0 if state in ("Fighting", "Open") else 0.3
    body_p = root_p + R @ (body0 + UP * (hop - sink)) + UP * (math.sin(t * 1.6) * BREATHE * calm)
    placed = {"Body": (body_p, B @ body_r0, None)}
    shell_q = B @ euler(-35 * lift, 0, 0)
    sp = body_p + B @ shell_rel
    placed["Shell"] = (sp, shell_q @ shell_r, None)
    for n, crel, cr in cracks:
        placed[n] = (sp + shell_q @ (crel - shell_rel), shell_q @ cr, None)
    placed["Jaw"] = (body_p + B @ jaw_rel, B @ euler(jaw * JAW_OPEN, 0, 0) @ jaw_r, None)
    for P in pins:
        aq = B @ P.turn
        ap = body_p + B @ P.arm_rel
        placed[P.name] = (ap, aq @ P.arm_r, None)
        placed[P.name + "_Pincer"] = (ap + aq @ P.fin_off, aq @ P.fin_r @ AA(P.open, P.axis), None)
        P.tip_w = ap + aq @ P.tip_off
    # eyes: look at a viewer standing 7 m in front of where he started, or glare at the pinned claw
    pop = lerp(1, 0.25, sink / 1.5)
    viewer = Vector((2.0, 1.2, 7.0))
    for E in eyes:
        sp_e = body_p + B @ E.rel
        ball_w = sp_e + B @ E.ball_off
        tgt = pins[0].tip_w if glare else viewer
        d = B.inverted() @ (tgt - ball_w)
        yaw = max(-EYE_TURN, min(EYE_TURN, math.degrees(math.atan2(d.x, d.z)))) * lk
        pitch = max(-EYE_TURN * 0.7, min(EYE_TURN * 0.7, -math.degrees(math.atan2(d.y, math.hypot(d.x, d.z))))) * lk
        circ = t * 4 + (math.pi if E.side > 0 else 0)
        yaw += math.sin(circ) * 25 * dizzy; pitch += math.cos(circ) * 15 * dizzy
        E.yaw = lerp(E.yaw, yaw, k_of(dt, 8)); E.pitch = lerp(E.pitch, pitch, k_of(dt, 8))
        sq = B @ euler(perk + E.pitch * 0.6, E.yaw * 0.6, -E.side * droop)
        placed[E.name] = (sp_e, sq @ E.r, Vector((pop, pop, pop)))
        bq = sq @ euler(E.pitch * 0.4, E.yaw * 0.4, 0)
        placed[E.name + "_Ball"] = (sp_e + sq @ (E.ball_off * pop), bq @ E.ball_r, Vector((pop, pop, pop * max(0.05, squint * lid))))

    # ---- Legs: step, then reach ----
    sink_t = clamp01(sink / 1.2)
    scrabble = state == "Waking" or (attack == "Burrow" and phase == 0)
    duration = lerp(STEP_SECONDS[0], STEP_SECONDS[1], speed / 12)
    lead = velocity * duration * 0.5
    homes = [root_p + R @ L.home for L in legs]
    if sink_t > 0.5 or hidden:
        for L, h in zip(legs, homes): L.stepping = False; L.foot_w = ground(h)
    else:
        if not any(L.stepping for L in legs):
            need = STEP_AFTER if speed > 0.2 else STEP_AFTER * 0.3
            grp, worst = -1, need
            for L, h in zip(legs, homes):
                stray = flat(L.foot_w - h).length
                if stray > worst: worst, grp = stray, L.group
            if grp >= 0:
                for L in legs:
                    if L.group == grp: L.stepping, L.t, L.from_w = True, 0.0, L.foot_w.copy()
        for L, h in zip(legs, homes):
            if flat(L.foot_w - h).length > STEP_AFTER * 6: L.foot_w = ground(h); L.stepping = False; continue
            if not L.stepping: continue
            L.t += dt / duration
            tgt = ground(h + lead)
            u = smooth(0, 1, L.t)
            L.foot_w = L.from_w.lerp(tgt, u) + UP * (STEP_LIFT * math.sin(math.pi * clamp01(L.t)))
            if L.t >= 1: L.foot_w = tgt; L.stepping = False
    up_w = B @ UP
    for i, L in enumerate(legs):
        hip = body_p + B @ L.hip_rel
        foot = L.foot_w.copy()
        if scrabble: foot += up_w * max(0.0, math.sin(t * 11 + i * 1.9)) * 0.3 + B @ Vector((0, 0, math.cos(t * 11 + i * 1.9) * 0.25))
        if splay > 0.01: foot += up_w * max(0.0, math.sin(t * 3 + i * 2.3)) ** 12 * 0.3 * splay
        foot = foot.lerp(body_p + B @ L.tuck_rel, sink_t)
        outward = B @ Vector((L.hip_rel.x, 0, L.hip_rel.z)).normalized()
        hint = (up_w + outward * (0.4 + 0.8 * splay)).normalized()
        a, b = L.a, L.b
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
        placed[L.name] = (hip, look(u, nrm) @ L.off_u, None)
        placed[L.name + "_Lower"] = (knee, look(l, nrm) @ L.off_l, None)

    shown_cracks = (1 if t >= 19.4 else 0)
    for name, (p, q, sc_) in placed.items():
        o = objs[name]
        scale = Matrix.Diagonal((sc_.x, sc_.y, sc_.z, 1)) if sc_ is not None else Matrix.Identity(4)
        o.matrix_world = Matrix.Translation(b_vec(p)) @ b_rot(q).to_4x4() @ scale
        o.hide_render = hidden or (name == "Crack1" and shown_cracks < 1) or name == "Crack2"
    bpy.context.view_layer.update()
    for o in keyed:
        o.keyframe_insert("location", frame=f + 1); o.keyframe_insert("rotation_quaternion", frame=f + 1)
        o.keyframe_insert("scale", frame=f + 1); o.keyframe_insert("hide_render", frame=f + 1)
    cam_track.append(b_vec(root_p))

# ---- Labels, camera, render ----
sc = bpy.context.scene
sc.frame_start, sc.frame_end = 1, frames
sc.render.fps = FPS
cd = bpy.data.cameras.new("Cam"); cd.lens = 30
cam = bpy.data.objects.new("Cam", cd); sc.collection.objects.link(cam); sc.camera = cam
offset = Vector((-6.0, -10.0, 4.5))
if "--cam" in argv: offset = Vector(float(c) for c in argv[argv.index("--cam") + 1].split(","))
smoothed = cam_track[0].copy()
for f, p in enumerate(cam_track):
    smoothed = smoothed.lerp(p, 0.08)
    cam.location = smoothed + offset
    cam.rotation_euler = (smoothed + Vector((0, 0, 1.0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam.keyframe_insert("location", frame=f + 1); cam.keyframe_insert("rotation_euler", frame=f + 1)
for idx, (lt, text) in enumerate(LABELS):
    cu = bpy.data.curves.new(f"L{idx}", 'FONT'); cu.body = text; cu.size = 0.2; cu.align_x = 'CENTER'
    ob = bpy.data.objects.new(f"L{idx}", cu); sc.collection.objects.link(ob)
    ob.parent = cam; ob.location = (0, 0.75, -3); ob.visible_shadow = False
    mat = bpy.data.materials.new(f"LM{idx}"); mat.diffuse_color = (0.96, 0.65, 0.14, 1); cu.materials.append(mat)
    nxt = LABELS[idx + 1][0] if idx + 1 < len(LABELS) else END + 1
    for fr, hide in ((1, True), (int(lt * FPS) + 1, False), (int(nxt * FPS) + 1, True)):
        ob.hide_render = hide; ob.keyframe_insert("hide_render", frame=fr)
bpy.ops.mesh.primitive_plane_add(size=120)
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
        sc.render.filepath = os.path.join(folder, f"snapjaw_f{fr}.png")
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
