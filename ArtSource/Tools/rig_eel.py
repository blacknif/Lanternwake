# Lanternwake - rig_eel.py
# Re-rigs an AI-made eel (Tripo FBX or GLB, rigged or not) for the game: drops the old bones, cuts the mesh down,
# sizes it, and gives it 10 bones Segment0 (head) ... Segment9 (tail), plus a Jaw bone, that EelAnimator moves in code
# (no clips).
#
#   blender -b --factory-startup -P rig_eel.py -- <in.fbx|in.glb> <out.fbx> [options]
#
# Options:
#   --length <m>     nose-to-tail length (default 2.5, the placeholder eel's)
#   --faces <n>      target face count (default 4000)
#   --flip 1         the head is at +Y instead of -Y (turn it round)
#   --bones <n>      segment bones (default 10)
#   --jaw-back <m>   adds a Jaw bone: how far back from the nose the mouth corner (the hinge) is
#   --jaw-cut <z>    ...and the height (m, from the middle) of the gap between the lips: below it is the jaw
#                    (this eel: --jaw-back 0.17 --jaw-cut -0.095; check with a side render of the head)
#   --preview <png>  also render a top + side view to check the result
#   --max-tex <px>   largest texture side kept (default 2048)
#   --rings <m>      cuts the mesh across the body every <m> metres (default 0.08): decimating leaves long thin
#                    triangles that can't bend, which show as flat dark patches on the inside of an S
#   --slim <k>       makes the body thinner (width and height x k, e.g. 0.7) at the same length: a thin eel can
#                    bend into a much bigger S before the inside of the bend folds. --jaw-cut is scaled with it.
#
# Why: Tripo's rig puts most of the eel on its root bone (it wouldn't bend) and adds stray bones. Segment bones are
# siblings under one root, not a chain: EelAnimator places each one itself (bend and turn), and in a chain every
# turn would add up down the body. The Jaw is a child of Segment0 so it follows the head. Front = Blender -Y, which becomes Unity +Z (same export as clean_ai_part).
import bpy, sys, os, math
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
src, out_fbx = argv[0], argv[1]
opts = {"--length": "2.5", "--faces": "4000", "--flip": "0", "--bones": "10", "--preview": "", "--max-tex": "2048",
        "--jaw-back": "", "--jaw-cut": "0", "--slim": "1", "--rings": "0.08"}
i = 2
while i < len(argv):
    opts[argv[i]] = argv[i + 1]; i += 2
name = os.path.splitext(os.path.basename(out_fbx))[0]
length, faces, nbones = float(opts["--length"]), int(opts["--faces"]), int(opts["--bones"])

bpy.ops.wm.read_factory_settings(use_empty=True)
if src.lower().endswith(".fbx"):
    bpy.ops.import_scene.fbx(filepath=src)
else:
    bpy.ops.import_scene.gltf(filepath=src, merge_vertices=True)

meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
if len(meshes) != 1:
    raise SystemExit(f"Expected exactly one mesh, found {len(meshes)}")
obj = meshes[0]

# Off the old rig: keep where it sits, lose the bones, their weights and everything else in the file.
mw = obj.matrix_world.copy()
for m in list(obj.modifiers):
    obj.modifiers.remove(m)
obj.parent = None
obj.matrix_world = mw
obj.vertex_groups.clear()
for o in list(bpy.context.scene.objects):
    if o is not obj:
        bpy.data.objects.remove(o, do_unlink=True)
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = obj.data
before = len(me.polygons)

# Join the seams the FBX split (smoothing and the cut-down need them whole), then cut down.
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=0.0001)
bpy.ops.object.mode_set(mode='OBJECT')
tris = sum(len(p.vertices) - 2 for p in me.polygons)   # the cut-down ends in triangles: count those
if tris > faces:
    dec = obj.modifiers.new("Decimate", 'DECIMATE')
    dec.ratio = faces / tris
    dec.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=dec.name)

def bbox():
    co = np.empty(len(me.vertices) * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    return Vector(co.min(axis=0)), Vector(co.max(axis=0))

# Long side along Y, head at -Y, nose-to-tail = length, origin in the middle.
mn, mx = bbox()
d = mx - mn
if d.x > d.y:
    me.transform(Matrix.Rotation(math.radians(90), 4, 'Z'))
if opts["--flip"] == "1":
    me.transform(Matrix.Rotation(math.radians(180), 4, 'Z'))
mn, mx = bbox()
s = length / (mx.y - mn.y)
me.transform(Matrix.Scale(s, 4))
slim = float(opts["--slim"])
if slim != 1.0:
    me.transform(Matrix.Diagonal((slim, 1.0, slim, 1.0)))
mn, mx = bbox()
c = (mn + mx) / 2
me.transform(Matrix.Translation(-c))
mn, mx = bbox()
rings = float(opts["--rings"])
if rings > 0:
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me)
    y = mn.y + rings
    while y < mx.y - rings * 0.5:
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, y, 0), plane_no=(0, 1, 0))
        y += rings
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(me); bm.free(); me.update()
    print(f"RESULT rings every {rings} m: faces now {len(me.polygons)}, verts {len(me.vertices)}")
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))

# Material: matte, base colour only, texture saved as a PNG next to the FBX (as clean_ai_part does).
out_dir = os.path.dirname(os.path.abspath(out_fbx))
tex_path = os.path.join(out_dir, f"{name}_BaseColor.png")
for slot in obj.material_slots:
    mat = slot.material
    if not mat or not mat.use_nodes:
        continue
    mat.name = name
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    for bsdf in [n for n in nodes if n.type == 'BSDF_PRINCIPLED']:
        for socket in ("Metallic", "Roughness", "Normal"):
            for link in list(bsdf.inputs[socket].links):
                links.remove(link)
        bsdf.inputs["Metallic"].default_value = 0.0
        bsdf.inputs["Roughness"].default_value = 0.9
        cl = bsdf.inputs["Base Color"].links
        tex = cl[0].from_node if cl else None
        if tex is not None and tex.type == 'TEX_IMAGE' and tex.image:
            img = tex.image
            if img.size[0] == 0:
                # Tripo's FBX points at a texture path from its own PC: use the image beside the FBX (or in a
                # sub-folder) instead.
                folder = os.path.dirname(os.path.abspath(src))
                found = [os.path.join(r, f) for r, _, fs in os.walk(folder) for f in fs
                         if f.lower().endswith((".png", ".jpg", ".jpeg"))]
                if not found:
                    raise SystemExit("No texture found next to the model")
                img = bpy.data.images.load(found[0])
                print(f"TEXTURE using {found[0]}")
            w, h = img.size
            px = np.empty(w * h * 4, dtype=np.float32)
            img.pixels.foreach_get(px)
            png = bpy.data.images.new(f"{name}_BaseColor", w, h, alpha=False)
            png.pixels.foreach_set(px)
            mt = int(opts["--max-tex"])
            if max(w, h) > mt:
                k = mt / max(w, h)
                png.scale(max(1, round(w * k)), max(1, round(h * k)))
            png.filepath_raw = tex_path
            png.file_format = 'PNG'
            png.save()
            tex.image = png
            print(f"TEXTURE {w}x{h} -> {tex_path} ({png.size[0]}x{png.size[1]})")
        else:
            print(f"WARNING {name}: no colour texture plugged into Base Color")
    for n in [n for n in nodes if n.type == 'TEX_IMAGE' and not n.outputs["Color"].links]:
        nodes.remove(n)
obj.name = name; me.name = name

# The rig: a root bone, and Segment bones spread evenly from just behind the nose to just before the tail tip.
arm_data = bpy.data.armatures.new(f"{name}Rig")
arm = bpy.data.objects.new(f"{name}Rig", arm_data)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
root = arm_data.edit_bones.new("EelRoot")
root.head = (0, 0, 0)
root.tail = (0, 0, 0.3 * (mx.z - mn.z) + 0.05)
L = mx.y - mn.y
step = L / nbones
for k in range(nbones):
    y = mn.y + step * (k + 0.5)                      # middle of its stretch of body, head first
    b = arm_data.edit_bones.new(f"Segment{k}")
    b.head = (0, y, 0)
    b.tail = (0, y + step * 0.8, 0)
    b.parent = root
    b.use_connect = False
jaw_on = opts["--jaw-back"] != ""
if jaw_on:
    hinge_y = mn.y + float(opts["--jaw-back"])
    cut_z = float(opts["--jaw-cut"]) * float(opts["--slim"])
    j = arm_data.edit_bones.new("Jaw")
    j.head = (0, hinge_y, cut_z)
    j.tail = (0, hinge_y - 0.1, cut_z)              # points to the nose
    j.parent = arm_data.edit_bones["Segment0"]
    j.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')

# Weights along the body: each vertex follows the two nearest bone middles, blended by how far along it is.
# (Blender's automatic weights fail on AI meshes with loose pieces, and for an eel this is exactly the shape we
# want: a smooth wave from nose to tail.)
groups = [obj.vertex_groups.new(name=f"Segment{k}") for k in range(nbones)]
centres = [mn.y + step * (k + 0.5) for k in range(nbones)]

# The jaw: below the lips and in front of the mouth corner, fading out over a few cm so it bends rather than tears.
# Small loose pieces (teeth) go wholly with whichever side their middle is on.
jaw_w = {}
if jaw_on:
    jaw_g = obj.vertex_groups.new(name="Jaw")
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
    seen = set()
    for v0 in bm.verts:
        if v0.index in seen: continue
        stack, comp = [v0], []
        seen.add(v0.index)
        while stack:
            x = stack.pop(); comp.append(x.index)
            for e in x.link_edges:
                o = e.other_vert(x)
                if o.index not in seen: seen.add(o.index); stack.append(o)
        if len(comp) < 300:
            cy = sum(me.vertices[i].co.y for i in comp) / len(comp)
            cz = sum(me.vertices[i].co.z for i in comp) / len(comp)
            for i in comp: jaw_w[i] = 1.0 if (cz < cut_z and cy < hinge_y) else 0.0
    bm.free()
    for v in me.vertices:
        if v.index in jaw_w: continue
        a = min(1.0, max(0.0, (hinge_y + 0.03 - v.co.y) / 0.08))
        b = min(1.0, max(0.0, (cut_z + 0.012 - v.co.z) / 0.024))
        jaw_w[v.index] = a * b

for v in me.vertices:
    y = v.co.y
    jw = jaw_w.get(v.index, 0.0)
    if y <= centres[0]:
        ws = {0: 1.0}
    elif y >= centres[-1]:
        ws = {nbones - 1: 1.0}
    else:
        k = min(nbones - 2, int((y - centres[0]) / step))
        t = (y - centres[k]) / step
        ws = {k: 1.0 - t, k + 1: t}
    for k, w in ws.items():
        if w * (1.0 - jw) > 0.0: groups[k].add([v.index], w * (1.0 - jw), 'REPLACE')
    if jw > 0.0: jaw_g.add([v.index], jw, 'REPLACE')
obj.parent = arm
mod = obj.modifiers.new("Armature", 'ARMATURE')
mod.object = arm
print(f"WEIGHTS {len(me.vertices)} vertices spread over {nbones} bones")

bpy.ops.object.select_all(action='DESELECT')
obj.select_set(True)
arm.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={'MESH', 'ARMATURE'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
    axis_forward='-Z', axis_up='Y', bake_space_transform=False,
    mesh_smooth_type='OFF', use_mesh_modifiers=False, use_armature_deform_only=False,
    primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL',
    path_mode='RELATIVE', embed_textures=False, add_leaf_bones=False, bake_anim=False)

print(f"RESULT {name}: faces {before} -> {len(me.polygons)}, verts {len(me.vertices)}")
print(f"RESULT size (m): length {mx.y - mn.y:.3f} width {mx.x - mn.x:.3f} height {mx.z - mn.z:.3f}")
print(f"RESULT bones: EelRoot + Segment0..Segment{nbones - 1}{' + Jaw' if jaw_on else ''} (head at -Y = Unity +Z)")
if jaw_on: print(f"RESULT jaw: {sum(1 for w in jaw_w.values() if w > 0.5)} vertices mostly on the jaw")
print(f"RESULT wrote {out_fbx}")

# Optional preview: top and side, textured, the head on the left.
if opts["--preview"]:
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'FLAT'
    sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x, sc.render.resolution_y = 1200, 500
    arm.hide_render = True
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = L * 1.15
    cam = bpy.data.objects.new("Cam", cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam
    base = os.path.splitext(opts["--preview"])[0]
    # Top: looking down, -Y (head) on the left. Side: from +X, -Y on the left.
    cam.location = (0, 0, 10); cam.rotation_euler = (0, 0, math.radians(90))
    sc.render.filepath = base + "_top.png"; bpy.ops.render.render(write_still=True)
    cam.location = (10, 0, 0); cam.rotation_euler = (math.radians(90), 0, math.radians(90))
    sc.render.filepath = base + "_side.png"; bpy.ops.render.render(write_still=True)
    print(f"RESULT preview {base}_top.png / _side.png")
