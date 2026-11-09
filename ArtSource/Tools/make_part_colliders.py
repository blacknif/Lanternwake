# Lanternwake - make_part_colliders.py
# Builds invisible convex collider pieces for a cleaned part (output of clean_ai_part.py): each --box cuts the
# part's real geometry to that box and wraps what's inside in one convex piece. Use it for walls, posts, poles.
# Every piece stays under Unity's 255-triangle convex limit, so it works on the moving boat's Rigidbody.
#
#   blender -b --factory-startup -P make_part_colliders.py -- <Part.fbx> <Part_Colliders.fbx> --box Name:x0,x1,y0,y1,z0,z1 [--box ...]
#
# Box coordinates are the PART's own Unity space (metres from its pivot, before it is placed or rotated):
# +x right, +y up, +z the part's front. In Unity, put <Part>_Colliders under Boat/Colliders with exactly the same
# position/rotation as the part, then run Lanternwake > Art > Turn Selected Into Convex Colliders.
import bpy, bmesh, sys, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out_fbx = argv[0], argv[1]
boxes, max_tris = [], 240
i = 2
while i < len(argv):
    if argv[i] == "--box":
        name, nums = argv[i + 1].split(":")
        boxes.append((name, [float(n) for n in nums.split(",")]))
    elif argv[i] == "--max-tris":
        max_tris = int(argv[i + 1])
    i += 2

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
part = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
bpy.context.view_layer.objects.active = part; part.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

def to_blender(x, y, z): return Vector((-x, -z, y))   # Unity part space -> Blender (same mapping as the exporter)

def clipped_points(lo, hi):
    """The part's surface cut to the box [lo, hi] (Blender coords): bisect on all six planes, keep the inside."""
    bm = bmesh.new(); bm.from_mesh(part.data)
    for axis in range(3):
        for bound, sign in ((lo[axis], -1.0), (hi[axis], 1.0)):
            no = Vector((0, 0, 0)); no[axis] = sign            # outward normal; clear_outer drops that side
            co = Vector((0, 0, 0)); co[axis] = bound
            geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
            bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_outer=True)
    pts = [v.co.copy() for v in bm.verts]
    bm.free()
    return pts

def convex_piece(name, pts):
    g = 0.02
    while True:
        cells = {}
        for p in pts:  # thin the points on a grid if the hull gets too detailed for Unity
            cells.setdefault((math.floor(p.x / g), math.floor(p.y / g), math.floor(p.z / g)), p)
        bm = bmesh.new()
        for p in cells.values(): bm.verts.new(p)
        bmesh.ops.convex_hull(bm, input=bm.verts[:])
        loose = [v for v in bm.verts if not v.link_faces]
        if loose: bmesh.ops.delete(bm, geom=loose, context='VERTS')
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        tris = len(bm.faces)
        if tris <= max_tris or g > 0.5: break
        bm.free(); g *= 1.3
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    return ob, tris

pieces = []
for name, (x0, x1, y0, y1, z0, z1) in boxes:
    a, b = to_blender(x0, y0, z0), to_blender(x1, y1, z1)
    lo = Vector((min(a.x, b.x), min(a.y, b.y), min(a.z, b.z))); hi = Vector((max(a.x, b.x), max(a.y, b.y), max(a.z, b.z)))
    pts = clipped_points(lo, hi)
    if len(pts) < 4:
        print(f"SKIP {name}: nothing of the part inside that box"); continue
    ob, tris = convex_piece(name, pts)
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    ux = (min(-v.x for v in vs), max(-v.x for v in vs)); uy = (min(v.z for v in vs), max(v.z for v in vs)); uz = (min(-v.y for v in vs), max(-v.y for v in vs))
    print(f"PIECE {name}: {tris} tris  unity x {ux[0]:+.2f}..{ux[1]:+.2f}  y {uy[0]:+.2f}..{uy[1]:+.2f}  z {uz[0]:+.2f}..{uz[1]:+.2f}")
    pieces.append(ob)

bpy.data.objects.remove(part, do_unlink=True)
bpy.ops.object.select_all(action='DESELECT')
for ob in pieces: ob.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={'MESH'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
    axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    mesh_smooth_type='OFF', path_mode='STRIP', add_leaf_bones=False, bake_anim=False)
print(f"WROTE {out_fbx} ({len(pieces)} pieces)")
