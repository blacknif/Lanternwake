# Lanternwake - build_snapjaw.py
# Builds Old Snapjaw from the five Tripo parts (Snapjaw_Body, _Shell, _ClawBig, _ClawSmall, _Leg in
# ArtSource/Creatures/<Part>/): the body with its eye stalks and lower lip cut free (so his face can move), the shell
# lid with two crack lines, eight legs cut at the knee, both claws with the lower finger cut free, all placed in his
# standing pose, one texture sheet, exported as one FBX that SnapjawBoss and SnapjawAnimator move in code.
#
#   blender -b --factory-startup -P build_snapjaw.py -- <ArtSource/Creatures> <out Snapjaw.fbx> [options]
#
# Options:
#   --width <m>      body width (default 3.8: radius 1.9 m from the design notes)
#   --leg <m>        hip to foot tip, straight (default 1.6)
#   --big <m>        big claw, shoulder to tip (default 2.0); --small <m> the small one (default 1.4)
#   --lift <m>       his underside above the sand when standing (default 0.15)
#   --preview <png>  also render pictures of the result
#
# Objects (the names the scripts look for). Each piece's pose is baked into its mesh and the objects carry no
# rotation of their own in Blender; the scripts still work everything out in the boss's own space, so the axes Unity
# gives the parts on import don't matter.
#   SnapjawRoot                 an empty at his feet (Unity folds a lone top object into the model's root)
#   Body                        the underbody, pivot in its middle
#     Shell                     the lid, pivot at its back edge (it lifts open from the front)
#       Crack1, Crack2          crack lines (shown one more per round won)
#     EyeL, EyeR                eye stalks, pivot at the base (L = his own left)
#       EyeL_Ball ...           the eyeball and lid, pivot in its middle (blinks)
#     Jaw                       the lower lip, pivot at its bottom (opens by tipping forward)
#     Mouth                     an empty in front of the mouth (roar puffs, bubbles)
#     LegL0..3, LegR0..3        upper legs, pivot at the hip (0 = front)
#       LegL0_Lower ...         lower legs, pivot at the knee
#         LegL0_Foot ...        an empty at the foot's tip
#     ClawBig (his right), ClawSmall (his left)   arm and upper finger, pivot at the shoulder
#       ClawBig_Pincer ...      the lower finger, pivot at its hinge
#       ClawBig_Tip ...         an empty between the finger tips
# Front = Blender -Y (Unity +Z). His left is Blender +X (Unity -X).
import bpy, bmesh, sys, os, math, random
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
src_dir, out_fbx = os.path.abspath(argv[0]), os.path.abspath(argv[1])
opts = {"--width": "3.8", "--leg": "1.6", "--big": "2.0", "--small": "1.4", "--lift": "0.15", "--preview": ""}
i = 2
while i < len(argv):
    opts[argv[i]] = argv[i + 1]; i += 2
WIDTH, LEG, BIG, SMALL, LIFT = (float(opts[k]) for k in ("--width", "--leg", "--big", "--small", "--lift"))
FACES = {"Body": 6000, "Shell": 3000, "ClawBig": 3000, "ClawSmall": 2000, "Leg": 1000}
UP = Vector((0, 0, 1))

# ---- Measured on these exact Tripo files (re-measure for new parts) ----
LEG_HIP, LEG_KNEE, LEG_TIP = Vector((-0.47, 0.0, 0.60)), Vector((0.12, 0.0, 0.64)), Vector((0.385, -0.02, 0.03))
LEG_SEAM = Vector((0.956, 0.0, -0.294))   # the seam between the two leg segments runs through the knee across this
CLAWS = {   # shoulder, lower-finger hinge, tip, and the lower finger: in front of x0 under z0, past x1 under z1
    "ClawBig": dict(shoulder=Vector((-0.48, 0, 0.17)), hinge=Vector((0.07, 0, 0.20)), tip=Vector((0.47, 0, 0.29)),
                    cut=(0.065, 0.235, 0.24, 0.285)),
    "ClawSmall": dict(shoulder=Vector((-0.48, 0, 0.215)), hinge=Vector((0.28, 0, 0.11)), tip=Vector((0.47, 0, 0.20)),
                      cut=(0.27, 0.20, 0.27, 0.20)),
}
LEG_SOCKETS = [-0.255, -0.088, 0.082, 0.31]   # y of the leg sockets along each side (front to back), raw body
SOCKET_Z = 0.17
CLAW_SOCKET = (0.30, 0.184)                   # the big round sockets beside the face (x out, z up), raw body
EYE_X, EYE_Y, EYE_BASE_Z, EYE_BALL_Z = 0.10, -0.43, 0.27, 0.315
JAW = dict(half=0.115, front=-0.405, bottom=0.035, top=0.238, slope=0.45)   # the lower lip, raw body

# ---- The pose ----
LEG_ANGLES = [38.0, 13.0, -13.0, -38.0]   # each leg's direction from straight out sideways, towards the front
CLAW_OUT = {"ClawBig": 16.0, "ClawSmall": 20.0}   # turned out from straight ahead
CLAW_PITCH = -5.0                                  # tips a little down
SHELL_WIDTH, SHELL_SQUASH, SHELL_SEAT = 1.0, 0.66, 0.27   # share of body width; height squash; seat height (raw body)
LEG_THIN = 0.62   # the AI leg is very chunky: its thickness (not its length) is scaled by this

bpy.ops.wm.read_factory_settings(use_empty=True)
coll = bpy.context.scene.collection
random.seed(7)


def load(part):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(src_dir, f"Snapjaw_{part}", f"Snapjaw_{part}.fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    obj = [o for o in new if o.type == 'MESH'][0]
    mw = obj.matrix_world.copy()
    obj.parent = None
    obj.matrix_world = mw
    for m in list(obj.modifiers): obj.modifiers.remove(m)
    for o in new:
        if o is not obj: bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.0001)
    bpy.ops.object.mode_set(mode='OBJECT')
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    if tris > FACES[part]:
        dec = obj.modifiers.new("Decimate", 'DECIMATE')
        dec.ratio = FACES[part] / tris
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=dec.name)
    obj.name = obj.data.name = part
    folder = os.path.join(src_dir, f"Snapjaw_{part}")
    tex = [os.path.join(r, f) for r, _, fs in os.walk(folder) for f in fs if f.lower().endswith((".png", ".jpg", ".jpeg"))]
    if not tex: raise SystemExit(f"No texture found in {folder}")
    print(f"RESULT {part}: {tris} -> {len(obj.data.polygons)} faces, texture {os.path.basename(tex[0])}")
    return obj, bpy.data.images.load(tex[0])


parts = {p: load(p) for p in ("Body", "Shell", "ClawBig", "ClawSmall", "Leg")}

# ---- One texture sheet, 4 x 2 squares of 1024: the five parts, a dark square (inside his mouth, the cracks) ----
SLOTS = {"Body": (0, 1), "Shell": (1, 1), "ClawBig": (2, 1), "ClawSmall": (3, 1), "Leg": (0, 0)}
DARK_SLOT = (1, 0)
DARK_UV = ((DARK_SLOT[0] + 0.5) * 0.25, (DARK_SLOT[1] + 0.5) * 0.5)
sheet = np.zeros((2048, 4096, 4), dtype=np.float32)
for part, (col, row) in SLOTS.items():
    img = parts[part][1]
    img.scale(1024, 1024)
    px = np.empty(1024 * 1024 * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    sheet[row * 1024:row * 1024 + 1024, col * 1024:col * 1024 + 1024] = px.reshape(1024, 1024, 4)
avg = sheet[1024:2048, 0:1024].reshape(-1, 4).mean(0)
sheet[0:1024, 2048:4096] = avg                                           # spare: shell-ish, so stray UVs don't show black
sheet[0:1024, 1024:2048] = np.array([0.09, 0.05, 0.04, 1.0], dtype=np.float32)   # the dark square
sheet[..., 3] = 1.0
atlas = bpy.data.images.new("Snapjaw_BaseColor", 4096, 2048, alpha=False)
atlas.pixels.foreach_set(sheet.ravel())
out_dir = os.path.dirname(out_fbx)
atlas.filepath_raw = os.path.join(out_dir, "Snapjaw_BaseColor.png")
atlas.file_format = 'PNG'
atlas.save()

mat = bpy.data.materials.new("Snapjaw")
mat.use_nodes = True
bsdf = [n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'][0]
bsdf.inputs["Metallic"].default_value = 0.0
bsdf.inputs["Roughness"].default_value = 0.9
tn = mat.node_tree.nodes.new("ShaderNodeTexImage")
tn.image = atlas
mat.node_tree.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])

for part, (obj, _) in parts.items():
    col, row = SLOTS[part]
    uv = obj.data.uv_layers.active.data
    co = np.empty(len(uv) * 2, dtype=np.float32)
    uv.foreach_get("uv", co)
    if co.min() < -0.01 or co.max() > 1.01: print(f"WARNING {part}: UVs outside 0..1 ({co.min():.2f}..{co.max():.2f})")
    co = co.reshape(-1, 2) * np.array([0.25, 0.5], dtype=np.float32) + np.array([col * 0.25, row * 0.5], dtype=np.float32)
    uv.foreach_set("uv", co.ravel())
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))


def split(me_src, inside, planes, name_in, name_out, dark_out=False, dark_in=False):
    """Cuts the mesh along the planes, then splits it into the faces whose middle is inside() and the rest. Each half
    gets its cut closed up (the AI mesh is a hollow skin): coloured like the skin next to it, or dark (a mouth)."""
    halves = []
    for nm, keep_inside, dark in ((name_out, False, dark_out), (name_in, True, dark_in)):
        me = me_src.copy(); me.name = nm
        bm = bmesh.new(); bm.from_mesh(me)
        for co, no in planes:
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
        gone = [f for f in bm.faces if inside(f.calc_center_median()) != keep_inside]
        bmesh.ops.delete(bm, geom=gone, context='FACES')
        old = set(bm.faces)
        filled = bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=1000)["faces"]
        tri = bmesh.ops.triangulate(bm, faces=filled)["faces"]
        uvl = bm.loops.layers.uv.active
        for f in tri:
            f.smooth = False
            for l in f.loops:
                if dark: l[uvl].uv = DARK_UV; continue
                others = [ol for ol in l.vert.link_loops if ol.face in old]
                if others: l[uvl].uv = others[0][uvl].uv
        bm.to_mesh(me); bm.free()
        halves.append(me)
    return halves   # (outside, inside)


X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

# ---- Body: the eyes (stalk + ball) and the lower lip come off ----
body_obj = parts["Body"][0]
body_me = body_obj.data
eye_mes = {}
for side, sx in (("L", 1.0), ("R", -1.0)):
    x0, x1 = sorted((sx * 0.045, sx * 0.165))
    in_eye = lambda c, x0=x0, x1=x1: x0 < c.x < x1 and c.y < EYE_Y + 0.045 and c.z > EYE_BASE_Z
    body_me, eye_me = split(body_me, in_eye, [((x0, 0, 0), X), ((x1, 0, 0), X), ((0, EYE_Y + 0.045, 0), Y),
                                              ((0, 0, EYE_BASE_Z), Z)], f"Eye{side}", "Body")
    stalk_me, ball_me = split(eye_me, lambda c: c.z > EYE_BALL_Z, [((0, 0, EYE_BALL_Z), Z)], f"Eye{side}_Ball", f"Eye{side}")
    eye_mes[side] = (stalk_me, ball_me)
J = JAW
n_l, n_r = Vector((J["slope"], 0, 1)).normalized(), Vector((-J["slope"], 0, 1)).normalized()
in_jaw = lambda c: (abs(c.x) < J["half"] and c.y < J["front"] and c.z > J["bottom"]
                    and c.z + J["slope"] * abs(c.x) < J["top"])
body_me, jaw_me = split(body_me, in_jaw, [((J["half"], 0, 0), X), ((-J["half"], 0, 0), X), ((0, J["front"], 0), Y),
                                          ((0, 0, J["bottom"]), Z), ((0, 0, J["top"]), n_l), ((0, 0, J["top"]), n_r)],
                        "Jaw", "Body", dark_out=True, dark_in=True)

# Body: real width, pivot in its middle.
co = np.array([v.co for v in body_me.vertices])
mn, mx = co.min(0), co.max(0)
k_body = WIDTH / (mx[0] - mn[0])
mid = Vector((mn + mx) / 2)
half_h = (mx[2] - mn[2]) / 2 * k_body
to_body = Matrix.Scale(k_body, 4) @ Matrix.Translation(-mid)   # raw body -> around the body's middle, metres
for me in [body_me, jaw_me] + [m for pair in eye_mes.values() for m in pair]:
    me.transform(to_body)
bvh = BVHTree.FromPolygons([v.co.copy() for v in body_me.vertices], [p.vertices[:] for p in body_me.polygons])
B = lambda p: to_body @ Vector(p)   # a raw body point, in the body's own space

# ---- Legs: upper and lower, cut on the seam through the knee ----
leg_upper_me, leg_lower_me = split(parts["Leg"][0].data, lambda c: (c - LEG_KNEE).dot(LEG_SEAM) > 0,
                                   [(LEG_KNEE, LEG_SEAM)], "LegLower", "LegUpper")
k_leg = LEG / (LEG_TIP - LEG_HIP).length
def thin(axis):
    # scales everything across `axis` (not along it) by LEG_THIN
    a = axis.normalized()
    outer = Matrix([[a[r] * a[c] for c in range(3)] for r in range(3)])
    return (Matrix.Identity(3) * LEG_THIN + outer * (1 - LEG_THIN)).to_4x4()


leg_upper_me.transform(Matrix.Scale(k_leg, 4) @ thin(LEG_KNEE - LEG_HIP) @ Matrix.Translation(-LEG_HIP))
leg_lower_me.transform(Matrix.Scale(k_leg, 4) @ thin(LEG_TIP - LEG_KNEE) @ Matrix.Translation(-LEG_KNEE))
a_len, b_len = (LEG_KNEE - LEG_HIP).length * k_leg, (LEG_TIP - LEG_KNEE).length * k_leg
u_raw, l_raw = (LEG_KNEE - LEG_HIP).normalized(), (LEG_TIP - LEG_KNEE).normalized()
bend = math.acos(max(-1.0, min(1.0, u_raw.dot(l_raw))))
n_raw = u_raw.cross(l_raw).normalized()

# ---- Claws: the arm with the upper finger, and the lower finger ----
claw_mes = {}
for name, c in CLAWS.items():
    x0, z0, x1, z1 = c["cut"]
    inside = lambda p, x0=x0, z0=z0, x1=x1, z1=z1: p.x > x0 and p.z < (z0 if p.x < x1 else z1)
    planes = [((x0, 0, 0), X), ((0, 0, z0), Z)] + ([((x1, 0, 0), X), ((0, 0, z1), Z)] if (x1, z1) != (x0, z0) else [])
    arm_me, pincer_me = split(parts[name][0].data, inside, planes, f"{name}_Pincer", name)
    k = (BIG if name == "ClawBig" else SMALL) / (c["tip"].x - c["shoulder"].x + 0.02)
    arm_me.transform(Matrix.Scale(k, 4) @ Matrix.Translation(-c["shoulder"]))
    pincer_me.transform(Matrix.Scale(k, 4) @ Matrix.Translation(-c["hinge"]))
    claw_mes[name] = (arm_me, pincer_me, k)

# ---- Shell: sized to the body, pivot at its back edge, bottom ----
shell_me = parts["Shell"][0].data
co = np.array([v.co for v in shell_me.vertices])
smn, smx = co.min(0), co.max(0)
k_shell = WIDTH * SHELL_WIDTH / (smx[0] - smn[0])
shell_me.transform(Matrix.Diagonal((k_shell, k_shell, k_shell * SHELL_SQUASH, 1)) @
                   Matrix.Translation(-Vector(((smn[0] + smx[0]) / 2, smx[1], smn[2]))))
# where it sits: centred over the opening (a touch behind the middle), its bottom at the seat height
seat = B((0, 0.025, SHELL_SEAT))
shell_depth = (smx[1] - smn[1]) * k_shell
shell_pivot = Vector((0, seat.y + shell_depth / 2, seat.z))   # back edge (Blender +Y = his back)
shell_bvh = BVHTree.FromPolygons([v.co.copy() for v in shell_me.vertices], [p.vertices[:] for p in shell_me.polygons])


def crack(points, width, name):
    """A thin dark ribbon lying on the shell along the given (x, y) points (shell space, metres)."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new()
    pts = []
    for x, y in points:
        hit = shell_bvh.ray_cast(Vector((x, y, 10.0)), Vector((0, 0, -1)))
        if hit[0] is None: continue
        pts.append((hit[0] + hit[1] * 0.02, hit[1]))
    rows = []
    for i, (p, n) in enumerate(pts):
        nxt = pts[min(i + 1, len(pts) - 1)][0] - pts[max(i - 1, 0)][0]
        side = n.cross(nxt).normalized() * width * (1.0 - 0.6 * i / max(1, len(pts) - 1))
        rows.append((bm.verts.new(p - side), bm.verts.new(p + side)))
    for (a0, a1), (b0, b1) in zip(rows, rows[1:]):
        f = bm.faces.new((a0, b0, b1, a1))
        for l in f.loops: l[uvl].uv = DARK_UV
    bm.to_mesh(me); bm.free()
    me.materials.append(mat)
    return me


def zigzag(start, end, steps, jag):
    s, e = Vector(start), Vector(end)
    d = (e - s); n = Vector((-d.y, d.x)).normalized()
    return [tuple(s + d * (i / steps) + n * (jag * (1 if i % 2 else -1) * (0 if i in (0, steps) else 1) * random.uniform(0.5, 1.0)))
            for i in range(steps + 1)]


half_w = WIDTH * SHELL_WIDTH / 2
mid_y = -shell_depth / 2   # the shell's own origin is its back edge: its middle is half its depth in front
crack_mes = [   # from near the coral out to the rim: first his right front, then his left back
    crack(zigzag((-0.28 * half_w, mid_y - 0.12 * shell_depth), (-0.92 * half_w, mid_y - 0.32 * shell_depth), 7, 0.09), 0.05, "Crack1"),
    crack(zigzag((0.25 * half_w, mid_y + 0.02 * shell_depth), (0.9 * half_w, mid_y + 0.30 * shell_depth), 7, 0.09), 0.05, "Crack2"),
]

# ---- Stance: solve the leg rise so his underside sits LIFT above the sand ----
hip_up = B((0, 0, SOCKET_Z)).z + half_h   # socket height above his underside
want = LIFT + hip_up                       # hip height above the sand


def hip_height(rise):
    return -(a_len * math.sin(rise) + b_len * math.sin(rise - bend))


lo, hi = math.radians(-30), math.radians(60)
for _ in range(60):
    m = (lo + hi) / 2
    if hip_height(m) > want: lo = m
    else: hi = m
rise = (lo + hi) / 2
centre_z = LIFT + half_h
print(f"RESULT stance: rise {math.degrees(rise):.1f} deg, hips {want:.2f} m up, body middle {centre_z:.2f} m, height {2 * half_h:.2f} m")

body_obj.data = body_me
body_obj.location = (0, 0, centre_z)
bpy.context.view_layer.update()
body_at = Vector((0, 0, centre_z))


def frame(f, up):
    f = f.normalized()
    up = (up - f * up.dot(f)).normalized()
    return Matrix((up.cross(f), up, f)).transposed()


def turn(f0, up0, f1, up1):
    return frame(f1, up1) @ frame(f0, up0).transposed()


def add(name, mesh, at, parent, R=None):
    """A part at world point `at`, no rotation: R (if any) is baked into its own copy of the mesh."""
    if mesh is not None:
        me = mesh.copy(); me.name = name
        if R is not None: me.transform(R.to_4x4())
        o = bpy.data.objects.new(name, me)
    else:
        o = bpy.data.objects.new(name, None); o.empty_display_size = 0.1
    coll.objects.link(o)
    if parent is not None: o.parent = parent
    o.location = at - (parent.matrix_world.translation if parent is not None else Vector())
    bpy.context.view_layer.update()
    return o


# The raw parts' own objects go first, so the new ones get their names without a .001 (their meshes stay in use).
for p in ("Shell", "ClawBig", "ClawSmall", "Leg"):
    bpy.data.objects.remove(parts[p][0], do_unlink=True)

# Shell (+ cracks)
shell_o = add("Shell", shell_me, body_at + shell_pivot, body_obj)
for me in crack_mes:
    o = add(me.name, me, body_at + shell_pivot, shell_o)
# Eyes and jaw
for side, sx in (("L", 1.0), ("R", -1.0)):
    stalk_me, ball_me = eye_mes[side]
    base = B((sx * EYE_X, EYE_Y, EYE_BASE_Z))
    ball = B((sx * EYE_X, EYE_Y, (EYE_BALL_Z + 0.40) / 2))
    stalk_me.transform(Matrix.Translation(-base)); ball_me.transform(Matrix.Translation(-ball))
    eo = add(f"Eye{side}", stalk_me, body_at + base, body_obj)
    add(f"Eye{side}_Ball", ball_me, body_at + ball, eo)
jaw_pivot = B((0, J["front"], J["bottom"]))
jaw_me.transform(Matrix.Translation(-jaw_pivot))
add("Jaw", jaw_me, body_at + jaw_pivot, body_obj)
add("Mouth", None, body_at + B((0, -0.47, 0.17)), body_obj)

# Legs
reach = 0.0
for side, sx in (("L", 1.0), ("R", -1.0)):
    for i, (sy, ang) in enumerate(zip(LEG_SOCKETS, LEG_ANGLES)):
        start = B((sx * 1.0, sy, SOCKET_Z))
        hit = bvh.ray_cast(start, Vector((-sx, 0, 0)))[0]
        hip = body_at + (hit if hit else B((sx * 0.45, sy, SOCKET_Z))) - Vector((sx * 0.06, 0, 0))   # into the socket
        a = math.radians(ang)
        d = Vector((sx * math.cos(a), -math.sin(a), 0))
        u = d * math.cos(rise) + UP * math.sin(rise)
        w = (-UP + u * UP.dot(u)).normalized()
        l = u * math.cos(bend) + w * math.sin(bend)
        n = u.cross(l).normalized()
        R = turn(u_raw, n_raw, u, n)
        knee = hip + u * a_len
        foot = knee + l * b_len
        reach = max(reach, foot.length)
        up_o = add(f"Leg{side}{i}", leg_upper_me, hip, body_obj, R)
        lo_o = add(f"Leg{side}{i}_Lower", leg_lower_me, knee, up_o, R)
        add(f"Leg{side}{i}_Foot", None, foot, lo_o)
    # Claws: big on his right (Blender -X), small on his left
    name = "ClawSmall" if sx > 0 else "ClawBig"
    c = CLAWS[name]
    arm_me, pincer_me, k = claw_mes[name]
    hit = bvh.ray_cast(B((sx * CLAW_SOCKET[0], -1.0, CLAW_SOCKET[1])), Vector((0, 1, 0)))[0]
    shoulder = body_at + (hit if hit else B((sx * CLAW_SOCKET[0], -0.4, CLAW_SOCKET[1]))) + Vector((0, 0.12, 0))
    out, pitch = math.radians(CLAW_OUT[name]), math.radians(CLAW_PITCH)
    f = (Vector((sx * math.sin(out), -math.cos(out), 0)) * math.cos(pitch) + UP * math.sin(pitch)).normalized()
    R = turn(X, Z, f, UP)
    arm = add(name, arm_me, shoulder, body_obj, R)
    add(f"{name}_Pincer", pincer_me, shoulder + R @ ((c["hinge"] - c["shoulder"]) * k), arm, R)
    add(f"{name}_Tip", None, shoulder + R @ ((c["tip"] - c["shoulder"]) * k), arm)

body_obj.name = body_obj.data.name = "Body"
root = bpy.data.objects.new("SnapjawRoot", None)
coll.objects.link(root)
body_obj.parent = root
bpy.context.view_layer.update()

# Overall size, for the boss's collider (Unity: x = -Blender x, y = Blender z, z = -Blender y)
pts = [o.matrix_world @ v.co for o in coll.objects if o.type == 'MESH' and not o.name.startswith("Leg") for v in o.data.vertices]
lo3 = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
hi3 = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
size, centre = hi3 - lo3, (hi3 + lo3) / 2
print(f"RESULT collider (Unity): size {size.x:.2f}, {size.z:.2f}, {size.y:.2f}  centre {-centre.x:.2f}, {centre.z:.2f}, {-centre.y:.2f}")
print(f"RESULT legs reach {reach:.2f} m from his middle; shell {WIDTH * SHELL_WIDTH:.2f} m wide")

bpy.ops.object.select_all(action='DESELECT')
for o in coll.objects: o.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={'MESH', 'EMPTY'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
    axis_forward='-Z', axis_up='Y', bake_space_transform=False,
    mesh_smooth_type='OFF', use_mesh_modifiers=False,
    path_mode='RELATIVE', embed_textures=False, add_leaf_bones=False, bake_anim=False)
print(f"RESULT wrote {out_fbx} and Snapjaw_BaseColor.png ({len(coll.objects)} objects)")

if opts["--preview"]:
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    sc.world = bpy.data.worlds.new("W"); sc.world.color = (0.25, 0.3, 0.35)
    sc.render.resolution_x, sc.render.resolution_y = 960, 640
    bpy.ops.mesh.primitive_plane_add(size=14)
    cd = bpy.data.cameras.new("C"); cd.lens = 40
    cam = bpy.data.objects.new("C", cd); coll.objects.link(cam); sc.camera = cam
    base = os.path.splitext(opts["--preview"])[0]
    for tag, loc, look in (("front", (-5.5, -8.5, 3.8), (0, 0, 0.9)), ("side", (10, 0.5, 2.5), (0, 0, 0.9)),
                           ("top", (0, -0.01, 12), (0, 0, 0)), ("face", (-0.6, -6.0, 1.6), (0, -1.6, 1.0))):
        cam.location = loc
        cam.rotation_euler = (Vector(look) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{base}_{tag}.png"
        bpy.ops.render.render(write_still=True)
    # his face again, mouth open and eyes turned, to check the cuts
    bpy.data.objects["Jaw"].rotation_euler.x = math.radians(30)
    for e, z in (("EyeL", 20), ("EyeR", -10)):
        bpy.data.objects[e].rotation_euler = (math.radians(-15), 0, math.radians(z))
    cam.location = (-0.6, -6.0, 1.6)
    cam.rotation_euler = (Vector((0, -1.6, 1.0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = f"{base}_face_open.png"
    bpy.ops.render.render(write_still=True)
