# Lanternwake - preview_melee.py
# A melee weapon's moves seen from the player's own eyes, at the game's speed (60 frames = 1 second): pulled out, inspected
# (F), then its attacks. The pull-out and inspect are read straight from WeaponShow.cs, so the two can't drift apart; the
# attacks copy WeaponData.SwipePose / RaisePose / ChopPose. Also writes <Name>_cues.md: every moment for a sound or effect.
#   blender -b <weapon>.blend -P preview_melee.py -- <out .blend> <picture folder> <cues .md>
import bpy, sys, os, math, re
import numpy as np
from mathutils import Matrix, Vector, Quaternion
out, prev, cues_md = sys.argv[sys.argv.index("--") + 1:][:3]
HERE = os.path.dirname(os.path.abspath(__file__))
NAME = os.path.basename(bpy.data.filepath)[:-6]
ITEM = {  # hand position and rotation, hold position (the item), seconds a swing
  "Knife": dict(hand=(0.2, -0.13, 0.4), swing=0.6), "Cutlass": dict(hand=(0.2, -0.15, 0.4), swing=0.8, guard=((0.25, 0.17, 0.1), (15, 0, 40))),
  "BoardingAxe": dict(hand=(0.14, -0.06, 0.42), turn=(15, 0, -48), hold=(0, -0.25, 0), charge=0.6, chop=0.5)}[NAME]
src = open(os.path.join(HERE, "../../Project Unknown/Assets/Scripts/Combat/WeaponShow.cs"), encoding="utf-8").read()
body = re.sub(r"//.*", "", re.search(r"WeaponShow %s = new WeaponShow\s*\{(.*?)\n    \};" % NAME, src, re.S)[1])
body = body.replace("Vector3.zero", "(0,0,0)").replace("new Vector3", ""); body = re.sub(r"(\d)f\b", r"\1", body)
one = lambda key, d: (lambda m: eval(m[1]) if m else d)(re.search(r"\b%s = (\([^)]*\)|[-\d.]+)" % key, body))
many = lambda key: (lambda m: eval("[" + m[1] + "]") if m else [])(re.search(r"\b%s = new\[\]\s*\{(.*?)\}" % key, body, re.S))
FROM, TURN, PAST, REST, KEYS, FLIPS, SWISH = one("drawFrom", (0, 0, 0)), one("drawTurn", (0, 0, 0)), one("drawPast", 0), one("rest", (0, 0, 0)), many("keys"), many("flips"), many("swishes")
HAND, AXE = Vector(ITEM["hand"]), NAME == "BoardingAxe"; DRAW, LONG = 0.5, KEYS[-1][0]
clamp = lambda x: max(0.0, min(1.0, x)); sm = lambda x: clamp(x) ** 2 * (3 - 2 * clamp(x))
def E(e):   # Unity turns: roll, then pitch, then yaw
    x, y, z = map(math.radians, e); return (Matrix.Rotation(y, 3, 'Y') @ Matrix.Rotation(x, 3, 'X') @ Matrix.Rotation(z, 3, 'Z')).to_quaternion()
I = Quaternion(); mix = lambda a, b, k: a.slerp(b if a.dot(b) >= 0 else -b, k); V = Vector
def show(t):
    for (a, o0, e0), (b, o1, e1) in zip(KEYS, KEYS[1:]):
        if t <= b: k = sm((t - a) / (b - a)); return V(o0).lerp(V(o1), k), E([p + (q - p) * k for p, q in zip(e0, e1)])
    return V(), I
def in_hand(t):
    q, about, lift = I, V(), 0
    for at, sec, turn, ab, up, _ in FLIPS:
        u = clamp((t - at) / sec)
        if u <= 0: continue
        q = q @ E([v * (u if up else sm(u)) for v in turn])
        if u < 1: about, lift = V(ab), up * 4 * u * (1 - u)
    return q, about, lift
def swipe(t, step):
    long = ITEM["swing"] * (1.4 if step == 2 else 1); t /= long
    if t < 0 or t >= 1: return V(), I
    c, side = -0.15, 1 if step == 0 else -1
    if step == 2: a, b, m, A, B = V((0.07, 0.07, -0.16)), V((c, 0.05, 0.58)), V((c, 0.05, 0.58)), E((55, 15, 0)), E((90, 0, 0))
    else: a, b, m, A, B = V((c + 0.55 * side, 0.24, -0.06)), V((c - 0.62 * side, -0.2, 0.04)), V((c * 2, 0, 1)), E((50, 110 * side, -35 * side)), E((80, -110 * side, -35 * side))
    if t < 0.38: k = sm(t / 0.38); return a * k, mix(I, A, k)
    if t < 0.62: k = 1 - (1 - (t - 0.38) / 0.24) ** 4; return a.lerp(m, k).lerp(m.lerp(b, k), k), mix(A, B, k)
    k = sm((t - 0.62) / 0.38); return b * (1 - k), mix(B, I, k)
UP, UPQ, DN, DNQ = V((-0.08, 0.36, -0.14)), E((-75, 0, 12)), V((-0.1, -0.04, 0.38)), E((88, 0, 0))
def chop(t, rest):   # raised over 0.6 s, held a blink, let go
    c = ITEM["charge"] + 0.2
    if t < 0: return V(), rest
    if t < c: k = sm(t / ITEM["charge"]); return UP * k, mix(rest, UPQ, k)
    t = (t - c) / ITEM["chop"]
    if t < 0.3: k = (t / 0.3) ** 2; return UP.lerp(DN, k), mix(UPQ, DNQ, k)
    if t < 0.5: return DN, DNQ
    k = sm((t - 0.5) / 0.5); return DN * (1 - k), mix(DNQ, rest, k)
START = DRAW + 0.6; HIT = START + LONG + 0.5
SW = [0, ITEM.get("swing", 0), ITEM.get("swing", 0) * 2]; ATTACK = (ITEM["charge"] + 0.2 + ITEM["chop"]) if AXE else ITEM["swing"] * 3.4
GUARD = HIT + ATTACK + 0.4; END = GUARD + (1.2 if "guard" in ITEM else 0)
def pose(t):
    """(hand moved, hand's whole turn, weapon's own turn, about, lift) at this moment."""
    off, q, own, about, lift, share = V(), I, I, V(), 0, 1
    if t < DRAW:
        left = 1 - sm(t / (DRAW * 0.7)); over = math.sin(math.pi * clamp((t / DRAW - 0.55) / 0.45)); off = V(FROM) * left; q = E([TURN[0] * left + PAST * over, TURN[1] * left, TURN[2] * left])
        if NAME == "Cutlass" and t < 0.55: a = sm(t / 0.55); q = E((0, 0, 360 * a)) @ q; off = off + V((0, 0.05, 0.05)) * math.sin(math.pi * t / 0.55)
    s = t - START
    if 0 < s < LONG: off, q = show(s); own, about, lift = in_hand(s); share = 1 - sm(s / 0.35) * (1 - sm((s - LONG + 0.35) / 0.35))
    if AXE:
        rest = E(ITEM["turn"]); o, whole = chop(t - HIT, rest); a = t - HIT
        if a > 0: share = max(1 - a / 0.2, 1 - (ATTACK - a) / 0.15)
        own = mix(I, E(REST), sm(share if a > 0 else 1)) @ own
        return off + o, q @ whole, own, about, lift
    for i in range(3):
        a, long = t - HIT - SW[i], ITEM["swing"] * (1.4 if i == 2 else 1)
        if 0 <= a < long: o, w = swipe(a, i); off = off + o; share = max(1 - a / 0.12, 1 - (long - a) / 0.15, 0); q = w @ mix(I, E(REST), sm(share)) @ q; return off, q, own, about, lift
    if "guard" in ITEM and GUARD < t < END: k = sm(min((t - GUARD) / 0.12, (END - t) / 0.12)); return off + V(ITEM["guard"][0]) * k, mix(I, E(REST), 1 - k) @ mix(I, E(ITEM["guard"][1]), k), own, about, lift
    return off, mix(I, E(REST), sm(share)) @ q, own, about, lift

M = Matrix(((-1, 0, 0), (0, 0, -1), (0, 1, 0)))     # game axes -> Blender's
s = bpy.context.scene; s.timeline_markers.clear(); D = bpy.data.objects
hand = D.new("Hand", None); s.collection.objects.link(hand); hand.empty_display_size = 0.01; hand.rotation_mode = 'QUATERNION'
o = D[NAME]; o.parent = hand; o.rotation_euler = (math.pi / 2, 0, 0); o.location = (0, 0, 0)
last = None; F = lambda t: round(1 + 60 * t)
for f in range(1, F(END + 0.3) + 1):
    off, q, own, about, lift = pose((f - 1) / 60)
    at = HAND + off + q @ (V(ITEM.get("hold", (0, 0, 0))) + about - own @ about) + V((0, lift, 0)); q = q @ own
    hand.location = M @ at; w = (M @ q.to_matrix() @ M.transposed()).to_quaternion()
    if last is not None and w.dot(last) < 0: w.negate()
    last = w.copy(); hand.rotation_quaternion = w
    hand.keyframe_insert("location", frame=f); hand.keyframe_insert("rotation_quaternion", frame=f)
s.frame_start, s.frame_end = 1, F(END + 0.3)
C = [(0.05, "SFX", "Pulled out (" + ("leather and steel" if not AXE else "wood in the hands") + ")", "drawn", "missing"), (0.32, "VFX", "Glint along the edge", "drawn", "missing")]
C += [(START + a, "SFX", "Whoosh: " + ("tossed" if NAME == "Knife" else "twirled round the wrist" if NAME == "Cutlass" else "the haft rolled over"), f"inspect, {a} s in", "stand-in: `swish`") for a in SWISH]
if NAME == "Knife": C += [(START + 2.16, "SFX", "Caught: a slap of antler in the palm", "inspect, 2.16 s in", "missing"), (START + 1.0, "VFX", "Glint runs along the etching", "inspect, 1 s in", "missing")]
if NAME == "Cutlass": C += [(START + 0.9, "VFX", "Glint runs along the blade", "inspect, 0.9 s in", "missing"), (START + 1.85, "SFX", "A faint ring of steel as it's sighted down", "inspect, 1.85 s in", "missing"), (GUARD + 0.1, "SFX", "Guard up: a scrape", "right mouse", "missing"), (GUARD + 0.6, "SFX", "Clang (a hit blocked)", "a hit on the guard", "stand-in: `clang`"), (GUARD + 0.6, "VFX", "Sparks (more for a perfect parry)", "a hit on the guard", "missing")]
if AXE: C += [(START + 2.85, "SFX", "Thump: the haft into the palm", "inspect, 2.85 s in", "missing"), (HIT, "SFX", "Raised: a breath, leather creaks", "left mouse held", "missing"), (HIT + 0.6, "VFX", "Glint: fully charged", "held 0.6 s", "missing"),
    (HIT + 0.8, "SFX", "Whoosh: the chop", "let go", "stand-in: `swish`"), (HIT + 0.8, "VFX", "Heavy arc after the head", "let go", "missing"), (HIT + 0.95, "SFX", "The bite (creature / wood)", "0.15 s after letting go", "stand-in: hit sound"), (HIT + 0.95, "VFX", "Splinters or a burst where it lands", "0.15 s after letting go", "missing")]
else:
    for i in range(3):
        long = ITEM["swing"] * (1.4 if i == 2 else 1); what = ("Swipe, right to left", "Swipe, left to right", "Stab (hits harder)")[i]
        C += [(HIT + SW[i], "SFX", f"Whoosh: {what}", "the click (better at the cut, below)", "stand-in: `swish`"), (HIT + SW[i] + long * 0.38, "VFX", f"Trail after the edge: {what}", f"{long * 0.38:.2f} s after the click", "missing"), (HIT + SW[i] + long * 0.43, "SFX", "It lands", f"{long * 0.43:.2f} s after the click", "stand-in: hit sound"), (HIT + SW[i] + long * 0.43, "VFX", "A nick of light where it lands", f"{long * 0.43:.2f} s after the click", "missing")]
C.sort(key=lambda c: c[0])
for t, kind, what, *_ in C: s.timeline_markers.new(f"{kind}: {what}", frame=F(t))
with open(cues_md, "w", encoding="utf-8", newline="\n") as f:
    f.write(f"# {NAME}: where sounds and effects go\n\nWritten by `ArtSource/Tools/preview_melee.py` (edit C there). Each line is also a marker on the timeline in `{NAME}_Inspect.blend` (60 frames = 1 second, the game's own speed): pulled out, inspected, then its attacks.\n\n| Frame | Kind | What | When in the game | Status |\n|---|---|---|---|---|\n")
    for t, kind, what, when, status in C: f.write(f"| {F(t)} | {kind} | {what} | {when} | {status} |\n")
cam = D["Cam"]; cam.parent = None; cam.location = (0, 0, 0); cam.rotation_euler = (M @ V((0, 0, 1))).to_track_quat('-Z', 'Y').to_euler()
cam.data.sensor_fit = 'VERTICAL'; cam.data.angle = math.radians(60); cam.data.clip_start = 0.03; s.render.resolution_x, s.render.resolution_y = 480, 270
s.camera = cam; s.cycles.samples = 6; s.cycles.use_denoising = True
for l in D:
    if l.type == 'LIGHT': l.location += M @ V((0.1, -0.1, 0.35))
os.makedirs(prev, exist_ok=True); names = []
ins = {"Knife": (0.4, 1.3, 1.6, 1.8, 1.92, 2.05), "Cutlass": (0.45, 1.35, 1.85, 2.35, 2.8, 2.95), "BoardingAxe": (0.5, 1.4, 1.65, 1.95, 2.45, 2.8)}[NAME]
hits = (0.6, 0.85, 0.95) if AXE else tuple(SW[i] + ITEM["swing"] * (1.4 if i == 2 else 1) * 0.45 for i in range(3))
for i, t in enumerate([0.14, 0.24, 0.9] + [START + a for a in ins] + [HIT + a for a in hits]):
    s.frame_set(F(t)); s.render.filepath = os.path.join(prev, f"m{i}.png"); bpy.ops.render.render(write_still=True); names.append(s.render.filepath)
im = [np.array(bpy.data.images.load(n).pixels[:]).reshape(270, 480, 4) for n in names]
sheet = np.concatenate([np.concatenate(im[k:k + 4], 1) for k in (8, 4, 0)], 0)
g = bpy.data.images.new("sheet", 1920, 810); g.pixels = sheet.ravel().tolist(); g.filepath_raw = os.path.join(prev, "moves.png"); g.file_format = 'PNG'; g.save()
for i in list(bpy.data.images):
    if i.name.startswith(("m", "sheet")) and i.name[1:2].isdigit() or i.name == "sheet": bpy.data.images.remove(i)
s.frame_set(1); s.render.fps = 60; s.sync_mode = 'FRAME_DROP'
bpy.ops.wm.save_as_mainfile(filepath=out); print("DONE")
