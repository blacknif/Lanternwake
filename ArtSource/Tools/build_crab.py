# Lanternwake - build_crab.py
# Builds the game's crab from the three Tripo parts (Crab_Body, Crab_Claw, Crab_Leg in ArtSource/Creatures/<Part>/):
# one body, six legs cut at the knee, two claws with the lower finger cut free, all placed in a standing pose, one
# texture sheet for the lot, exported as one FBX that CrabAnimator moves in code (no bones, no clips).
#
#   blender -b --factory-startup -P build_crab.py -- <ArtSource/Creatures> <out Crab.fbx> [options]
#
# Options:
#   --width <m>      body width (default 0.7, the placeholder's)
#   --leg <m>        hip-to-knee + knee-to-foot (default 0.48)
#   --claw <m>       claw length, shoulder to tip (default 0.38)
#   --preview <png>  also render a picture of the result
#
# Objects (the names CrabAnimator looks for), every pivot at its joint:
#   CrabRoot                   an empty at the crab's feet (Unity folds a lone top object into the model's root and
#                              renames it; this keeps Body its own part, standing at its proper height)
#   Body                       the shell, pivot in its middle
#     Mouth                    an empty at the front of the face (bubbles, a munch)
#     LegL0..2, LegR0..2       upper legs, pivot at the hip (0 = front, 2 = back; L = the crab's own left)
#       LegL0_Lower ...        lower legs, pivot at the knee
#         LegL0_Foot ...       an empty at the tip of the foot (where it steps: sand puffs, ticks)
#     ClawL, ClawR             the arm and the top of the pincer, pivot at the shoulder
#       ClawL_Pincer ...       the lower finger, pivot at its hinge
#       ClawL_Tip ...          an empty between the finger tips (where a nip lands)
#
# Why one FBX: the parts arrive already placed, so the prefab only needs one model swapped in. Why no mirrored
# copies: the leg and the claw are near enough symmetric that the left side is the right side turned round, which
# keeps every scale at 1 (Unity dislikes negative scales on moving parts).
# Front = Blender -Y (Unity +Z). The crab's left is Blender +X (it faces you in Blender's front view).
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
src_dir, out_fbx = os.path.abspath(argv[0]), os.path.abspath(argv[1])
opts = {"--width": "0.7", "--leg": "0.48", "--claw": "0.38", "--preview": ""}
i = 2
while i < len(argv):
    opts[argv[i]] = argv[i + 1]; i += 2
WIDTH, LEG, CLAW = float(opts["--width"]), float(opts["--leg"]), float(opts["--claw"])
FACES = {"Body": 3000, "Claw": 1500, "Leg": 800}
UP = Vector((0, 0, 1))

# The joints in each raw Tripo part (measured from renders of these exact files; re-measure for new parts).
LEG_HIP, LEG_KNEE, LEG_TIP = Vector((-0.30, -0.37, 0.19)), Vector((-0.29, 0.235, 0.25)), Vector((0.487, 0.165, 0.06))
CLAW_SHOULDER, CLAW_HINGE, CLAW_TIP = Vector((-0.48, 0.0, 0.19)), Vector((0.18, 0.0, 0.29)), Vector((0.49, 0.0, 0.37))
CLAW_CUT_X, CLAW_CUT_Z = 0.17, 0.325     # the lower finger: in front of x and under z (the gap between the fingers)

# The standing pose.
LEG_ANGLES = [35.0, 2.0, -32.0]   # each leg's direction from straight out sideways, towards the front (front, middle, back)
LEG_RISE = 25.0                   # the upper leg rises this much from the hip
HIP_BELOW = 0.08                  # hips sit this far below the body's middle
CLAW_OUT, CLAW_PITCH = 22.0, 10.0   # claw turned out; tilted up
CLAW_SOCKET = (0.31, 0.10)   # the round socket each side of the face, in the raw body (x out from the middle, z up)

bpy.ops.wm.read_factory_settings(use_empty=True)
coll = bpy.context.scene.collection


def load(part):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(src_dir, f"Crab_{part}", f"Crab_{part}.fbx"))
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
    folder = os.path.join(src_dir, f"Crab_{part}")
    tex = [os.path.join(r, f) for r, _, fs in os.walk(folder) for f in fs if f.lower().endswith((".png", ".jpg", ".jpeg"))]
    if not tex: raise SystemExit(f"No texture found in {folder}")
    print(f"RESULT {part}: {tris} -> {len(obj.data.polygons)} faces, texture {os.path.basename(tex[0])}")
    return obj, bpy.data.images.load(tex[0])


body, body_img = load("Body")
claw, claw_img = load("Claw")
leg, leg_img = load("Leg")

# ---- One texture sheet: body top-left, claw top-right, leg bottom-left (1024 each) ----
SHEET = {"Body": (body_img, (0.0, 0.5)), "Claw": (claw_img, (0.5, 0.5)), "Leg": (leg_img, (0.0, 0.0))}
atlas_px = np.zeros((2048, 2048, 4), dtype=np.float32)
for part, (img, (ox, oy)) in SHEET.items():
    img.scale(1024, 1024)
    px = np.empty(1024 * 1024 * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(1024, 1024, 4)
    atlas_px[int(oy * 2048):int(oy * 2048) + 1024, int(ox * 2048):int(ox * 2048) + 1024] = px
    if part == "Leg":   # the spare corner: the leg's average colour, so stray UVs look like shell, not black
        atlas_px[0:1024, 1024:2048] = px.reshape(-1, 4).mean(0)
atlas_px[..., 3] = 1.0
atlas = bpy.data.images.new("Crab_BaseColor", 2048, 2048, alpha=False)
atlas.pixels.foreach_set(atlas_px.ravel())
out_dir = os.path.dirname(os.path.abspath(out_fbx))
atlas.filepath_raw = os.path.join(out_dir, "Crab_BaseColor.png")
atlas.file_format = 'PNG'
atlas.save()

mat = bpy.data.materials.new("Crab")
mat.use_nodes = True
bsdf = [n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'][0]
bsdf.inputs["Metallic"].default_value = 0.0
bsdf.inputs["Roughness"].default_value = 0.9
tn = mat.node_tree.nodes.new("ShaderNodeTexImage")
tn.image = atlas
mat.node_tree.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])

for part, obj in (("Body", body), ("Claw", claw), ("Leg", leg)):
    ox, oy = SHEET[part][1]
    uv = obj.data.uv_layers.active.data
    co = np.empty(len(uv) * 2, dtype=np.float32)
    uv.foreach_get("uv", co)
    if co.min() < -0.01 or co.max() > 1.01: print(f"WARNING {part}: UVs outside 0..1 ({co.min():.2f}..{co.max():.2f})")
    co = co.reshape(-1, 2) * 0.5 + np.array([ox, oy], dtype=np.float32)
    uv.foreach_set("uv", co.ravel())
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))


def split(obj, inside, planes, name_in, name_out):
    """Cuts obj along the planes, then splits it into the faces whose middle is inside() and the rest. Each half
    gets its cut closed up (the AI mesh is a hollow skin), coloured like the shell next to it."""
    halves = []
    for nm, keep_inside in ((name_out, False), (name_in, True)):
        me = obj.data.copy(); me.name = nm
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
                others = [ol for ol in l.vert.link_loops if ol.face in old]
                if others: l[uvl].uv = others[0][uvl].uv
        bm.to_mesh(me); bm.free()
        halves.append(me)
    return halves   # (outside, inside)


# ---- Leg: upper (hip side) and lower (knee side), cut on the mitre through the knee ----
u_raw = (LEG_KNEE - LEG_HIP).normalized()
l_raw = (LEG_TIP - LEG_KNEE).normalized()
mitre = (u_raw + l_raw).normalized()
leg_upper_me, leg_lower_me = split(leg, lambda c: (c - LEG_KNEE).dot(mitre) > 0, [(LEG_KNEE, mitre)], "LegLower", "LegUpper")
# ---- Claw: the arm with the top of the pincer, and the lower finger ----
claw_arm_me, claw_pincer_me = split(
    claw, lambda c: c.x > CLAW_CUT_X and c.z < CLAW_CUT_Z,
    [((CLAW_CUT_X, 0, 0), (1, 0, 0)), ((0, 0, CLAW_CUT_Z), (0, 0, 1))], "ClawPincer", "ClawArm")

# Each piece's mesh around its own pivot, at its real size.
k_leg = LEG / ((LEG_KNEE - LEG_HIP).length + (LEG_TIP - LEG_KNEE).length)
k_claw = CLAW / (CLAW_TIP.x - CLAW_SHOULDER.x + 0.02)
leg_upper_me.transform(Matrix.Scale(k_leg, 4) @ Matrix.Translation(-LEG_HIP))
leg_lower_me.transform(Matrix.Scale(k_leg, 4) @ Matrix.Translation(-LEG_KNEE))
claw_arm_me.transform(Matrix.Scale(k_claw, 4) @ Matrix.Translation(-CLAW_SHOULDER))
claw_pincer_me.transform(Matrix.Scale(k_claw, 4) @ Matrix.Translation(-CLAW_HINGE))
a_len = (LEG_KNEE - LEG_HIP).length * k_leg
b_len = (LEG_TIP - LEG_KNEE).length * k_leg

# ---- Body: real width, pivot in the middle ----
bme = body.data
co = np.array([v.co for v in bme.vertices])
mn, mx = co.min(0), co.max(0)
body_scale = WIDTH / (mx[0] - mn[0])
socket_x, socket_z = CLAW_SOCKET[0] * body_scale, (CLAW_SOCKET[1] - (mn[2] + mx[2]) / 2) * body_scale
bme.transform(Matrix.Scale(body_scale, 4) @ Matrix.Translation(-Vector((mn + mx) / 2)))
co = np.array([v.co for v in bme.vertices])
half_h = (co[:, 2].max() - co[:, 2].min()) / 2
bvh = BVHTree.FromPolygons([v.co.copy() for v in bme.vertices], [p.vertices[:] for p in bme.polygons])


def surface(direction, z, sink):
    """Where a line from the body's middle (at height z) going out along direction leaves the shell, pulled in by sink."""
    d = Vector((direction.x, direction.y, 0)).normalized()
    start = Vector((0, 0, z)) + d * 1.0
    hit = bvh.ray_cast(start, -d)[0]
    return (hit if hit else Vector((0, 0, z)) + d * WIDTH * 0.5) - d * sink


def frame(f, up):
    """A rotation whose columns are (side, up, forward) built from a direction and an up hint."""
    f = f.normalized()
    up = (up - f * up.dot(f)).normalized()
    return Matrix((up.cross(f), up, f)).transposed()


def turn(f0, up0, f1, up1):
    return frame(f1, up1) @ frame(f0, up0).transposed()


# The legs' pose: the upper leg rises LEG_RISE, the knee keeps the model's own bend, the foot lands on z = 0.
bend = math.acos(max(-1.0, min(1.0, u_raw.dot(l_raw))))
n_raw = u_raw.cross(l_raw).normalized()
rise = math.radians(LEG_RISE)
probe_u = Vector((math.cos(rise), 0, math.sin(rise)))
probe_w = (-UP + probe_u * UP.dot(probe_u)).normalized()
probe_l = probe_u * math.cos(bend) + probe_w * math.sin(bend)
hip_z = -(a_len * probe_u.z + b_len * probe_l.z)          # hip height above the sand
centre_z = hip_z + HIP_BELOW                               # the body's middle
print(f"RESULT stance: body middle {centre_z:.3f} m up, underside {centre_z - half_h:.3f} m, hips {hip_z:.3f} m")

body.location = (0, 0, centre_z)
bpy.context.view_layer.update()


def add(name, mesh, world, parent):
    # Each object its own copy of the mesh: the FBX exporter mixes up materials on shared meshes.
    o = bpy.data.objects.new(name, mesh.copy()) if mesh is not None else bpy.data.objects.new(name, None)
    if mesh is None: o.empty_display_size = 0.04
    coll.objects.link(o)
    o.matrix_world = world
    if parent is not None:
        o.parent = parent
        o.matrix_parent_inverse = parent.matrix_world.inverted()
        o.matrix_world = world
    bpy.context.view_layer.update()
    return o


mouth = surface(Vector((0, -1, 0)), -half_h * 0.35, -0.01)
add("Mouth", None, Matrix.Translation(body.location + mouth), body)

reach = 0.0
for side, sx in (("L", 1.0), ("R", -1.0)):   # the crab's left is Blender +X
    for i, ang in enumerate(LEG_ANGLES):
        a = math.radians(ang)
        d = Vector((sx * math.cos(a), -math.sin(a), 0))
        hip = body.location + surface(d, -HIP_BELOW, 0.02)
        u = d * math.cos(rise) + UP * math.sin(rise)
        w = (-UP + u * UP.dot(u)).normalized()
        l = u * math.cos(bend) + w * math.sin(bend)
        n = u.cross(l).normalized()
        R = turn(u_raw, n_raw, u, n).to_4x4()
        knee = hip + u * a_len
        foot = knee + l * b_len
        reach = max(reach, abs(foot.x))
        up_o = add(f"Leg{side}{i}", leg_upper_me, Matrix.Translation(hip) @ R, body)
        lo_o = add(f"Leg{side}{i}_Lower", leg_lower_me, Matrix.Translation(knee) @ R, up_o)
        add(f"Leg{side}{i}_Foot", None, Matrix.Translation(foot), lo_o)
    # The shoulder: in the socket on the face (found from the front), sunk in a little.
    hit = bvh.ray_cast(Vector((sx * socket_x, -1.0, socket_z)), Vector((0, 1, 0)))[0]
    shoulder = body.location + (hit if hit else Vector((sx * socket_x, -0.3, socket_z))) + Vector((0, 0.03, 0))
    out, pitch = math.radians(CLAW_OUT), math.radians(CLAW_PITCH)
    f = (Vector((sx * math.sin(out), -math.cos(out), 0)) * math.cos(pitch) + UP * math.sin(pitch)).normalized()
    R = turn(Vector((1, 0, 0)), Vector((0, 0, 1)), f, UP).to_4x4()
    arm = add(f"Claw{side}", claw_arm_me, Matrix.Translation(shoulder) @ R, body)
    hinge = shoulder + R.to_3x3() @ ((CLAW_HINGE - CLAW_SHOULDER) * k_claw)
    add(f"Claw{side}_Pincer", claw_pincer_me, Matrix.Translation(hinge) @ R, arm)
    add(f"Claw{side}_Tip", None, Matrix.Translation(shoulder + R.to_3x3() @ ((CLAW_TIP - CLAW_SHOULDER) * k_claw)), arm)

for o in (claw, leg):
    bpy.data.objects.remove(o, do_unlink=True)
body.name = body.data.name = "Body"
root = bpy.data.objects.new("CrabRoot", None)
coll.objects.link(root)
bpy.context.view_layer.update()
mw = body.matrix_world.copy()
body.parent = root
body.matrix_world = mw

bpy.ops.object.select_all(action='DESELECT')
for o in coll.objects: o.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={'MESH', 'EMPTY'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
    axis_forward='-Z', axis_up='Y', bake_space_transform=False,
    mesh_smooth_type='OFF', use_mesh_modifiers=False,
    path_mode='RELATIVE', embed_textures=False, add_leaf_bones=False, bake_anim=False)
print(f"RESULT size (m): body {WIDTH:.2f} wide, legs reach {reach * 2:.2f} across, claws {CLAW:.2f} long")
print(f"RESULT wrote {out_fbx} and Crab_BaseColor.png ({len(coll.objects)} objects)")

if opts["--preview"]:
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    sc.world = bpy.data.worlds.new("W"); sc.world.color = (0.25, 0.3, 0.35)
    sc.render.resolution_x, sc.render.resolution_y = 960, 540
    bpy.ops.mesh.primitive_plane_add(size=4)
    cd = bpy.data.cameras.new("C"); cd.lens = 40
    cam = bpy.data.objects.new("C", cd); coll.objects.link(cam); sc.camera = cam
    base = os.path.splitext(opts["--preview"])[0]
    for tag, loc in (("front", (-1.2, -2.0, 0.9)), ("top", (0, -0.01, 2.6))):
        cam.location = loc
        cam.rotation_euler = (Vector((0, 0, 0.15)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{base}_{tag}.png"
        bpy.ops.render.render(write_still=True)
