# Lanternwake - clean_ai_part.py
# Cleans an AI-generated GLB (TRELLIS / Tripo / Hunyuan) into a Unity-ready FBX + base-colour PNG.
#
# Run with Blender in the background (no need to open Blender):
#   blender -b --factory-startup -P clean_ai_part.py -- <in.glb|in.fbx> <out.fbx> [options]
#
# Options:
#   --size <m>          real size of the part along --axis (default 1.0)
#   --axis length|width|height   which dimension --size refers to (default length)
#   --rotate <deg>      turn the part around the vertical axis first (default 0)
#   --pivot deck|bottom|base|center|top   where the origin goes (default bottom); top = hanging parts (lanterns)
#                       base   = centre of the foot (masts, posts with something sticking out sideways)
#                       deck   = middle of the biggest flat upward surface (hull deck)
#                       bottom = centre of the base (posts, masts, engines sit on it)
#                       center = centre of the bounding box (wheel hub etc.)
#   --smooth <deg>      smooth-by-angle threshold (default 30)
#   --name <Name>       object/material name (default: output file name)
#   --max-tex <px>      largest texture side kept (default 2048); JPEG textures (Tripo) are re-saved as PNG
#
# Why each step: AI exporters bake in preview lights, random scale, arbitrary facing and a
# fully metallic material, and ship without normals. Unity's FBX importer wants metres, Y up,
# and the front of the model on Blender's -Y (which becomes Unity +Z with these export settings).
import bpy, sys, os, math
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
src, out_fbx = argv[0], argv[1]
opts = {"--size": "1.0", "--axis": "length", "--rotate": "0", "--pivot": "bottom",
        "--smooth": "30", "--max-tex": "2048", "--name": os.path.splitext(os.path.basename(out_fbx))[0]}
i = 2
while i < len(argv):
    opts[argv[i]] = argv[i + 1]; i += 2
name = opts["--name"]
max_tex = int(opts["--max-tex"])
size, axis = float(opts["--size"]), opts["--axis"]

bpy.ops.wm.read_factory_settings(use_empty=True)
# Merge vertices so smoothing works across UV seams (glTF splits vertices at every seam).
if src.lower().endswith(".fbx"):   # Tripo FBX download (texture in the .fbm folder next to it)
    bpy.ops.import_scene.fbx(filepath=src)
    for o in bpy.context.scene.objects:   # FBX keeps seams split too; merge so smoothing works across them
        if o.type == 'MESH':
            bpy.context.view_layer.objects.active = o
            bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
            bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
else:
    bpy.ops.import_scene.gltf(filepath=src, merge_vertices=True)

meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
if len(meshes) != 1:
    raise SystemExit(f"Expected exactly one mesh, found {len(meshes)}")
obj = meshes[0]

# Bake the parent chain (AI exporters often wrap the mesh in scaled empties), then drop everything else.
mw = obj.matrix_world.copy()
obj.parent = None
obj.matrix_world = mw
for o in list(bpy.context.scene.objects):
    if o is not obj:
        bpy.data.objects.remove(o, do_unlink=True)
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = obj.data

# Facing: optional turn around the vertical axis.
rot = math.radians(float(opts["--rotate"]))
if rot:
    me.transform(Matrix.Rotation(rot, 4, 'Z'))

# Scale to real size.
def bbox():
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
    return Vector((min(xs), min(ys), min(zs))), Vector((max(xs), max(ys), max(zs)))
mn, mx = bbox()
dims = {"width": mx.x - mn.x, "length": mx.y - mn.y, "height": mx.z - mn.z}
k = size / dims[axis]
me.transform(Matrix.Scale(k, 4))
mn, mx = bbox()

# Pivot.
cx, cy = (mn.x + mx.x) / 2, (mn.y + mx.y) / 2
if opts["--pivot"] == "deck":
    # Biggest flat upward surface in the middle of the part = the deck.
    half_w, L = (mx.x - mn.x) / 2, mx.y - mn.y
    samples = []
    for p in me.polygons:
        c = p.center
        if p.normal.z > 0.9 and abs(c.x - cx) < 0.6 * half_w and 0.2 < (c.y - mn.y) / L < 0.8:
            samples.append((c.z, p.area))
    if not samples:
        raise SystemExit("No deck found: no flat upward faces in the middle of the part")
    samples.sort()
    total = sum(a for _, a in samples); acc = 0
    for z, a in samples:  # area-weighted median height
        acc += a
        if acc >= total / 2:
            pz = z; break
    zs = [z for z, _ in samples]
    print(f"DECK faces={len(samples)} height range={min(zs):.3f}..{max(zs):.3f} m (median {pz:.3f})")
elif opts["--pivot"] == "base":
    # Centre of the foot (lowest 3% of the height), not of the whole box: a mast's arm or a post's axle
    # sticks out to one side, which would push a bounding-box pivot off the pole.
    foot = [v.co for v in me.vertices if v.co.z < mn.z + 0.03 * (mx.z - mn.z)]
    cx = (min(c.x for c in foot) + max(c.x for c in foot)) / 2
    cy = (min(c.y for c in foot) + max(c.y for c in foot)) / 2
    pz = mn.z
elif opts["--pivot"] == "center":
    pz = (mn.z + mx.z) / 2
elif opts["--pivot"] == "top":   # things that hang (lanterns): origin at the top of the ring
    pz = mx.z
else:
    pz = mn.z
me.transform(Matrix.Translation(Vector((-cx, -cy, -pz))))
obj.location = (0, 0, 0)

# Smooth shading: curved sides smooth, hard edges stay sharp.
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(float(opts["--smooth"])))

# Material: not metallic, and save the base-colour texture next to the FBX (exact bytes, no re-encode).
out_dir = os.path.dirname(os.path.abspath(out_fbx))
tex_path = os.path.join(out_dir, f"{name}_BaseColor.png")
for slot in obj.material_slots:
    mat = slot.material
    if not mat or not mat.use_nodes:
        continue
    mat.name = name
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    for bsdf in [n for n in nodes if n.type == 'BSDF_PRINCIPLED']:
        # Only the painted colour is kept. PBR maps (metal/roughness/normal) from the AI are unplugged:
        # they make painted wood look plastic, and our Unity material is matte by design.
        for socket in ("Metallic", "Roughness", "Normal"):
            for link in list(bsdf.inputs[socket].links):
                links.remove(link)
        bsdf.inputs["Metallic"].default_value = 0.0
        bsdf.inputs["Roughness"].default_value = 0.9
        colour_links = bsdf.inputs["Base Color"].links
        src_node = colour_links[0].from_node if colour_links else None
        if src_node is not None and src_node.type == 'TEX_IMAGE' and src_node.image:
            img = src_node.image
            w, h = img.size
            if img.packed_file and img.file_format == 'PNG' and max(w, h) <= max_tex:
                with open(tex_path, "wb") as f:   # already a PNG of a sensible size: keep the exact bytes
                    f.write(img.packed_file.data)
                img.filepath = tex_path
            else:
                # Tripo ships JPEG (often 4096²). Our pipeline and Git LFS expect PNG, and a 1 m part
                # doesn't need more than 2048², so copy the pixels into a fresh PNG, scaled down if needed.
                px = np.empty(w * h * 4, dtype=np.float32)
                img.pixels.foreach_get(px)
                png = bpy.data.images.new(f"{name}_BaseColor", w, h, alpha=False)
                png.pixels.foreach_set(px)
                if max(w, h) > max_tex:
                    s = max_tex / max(w, h)
                    png.scale(max(1, round(w * s)), max(1, round(h * s)))
                png.filepath_raw = tex_path
                png.file_format = 'PNG'
                png.save()
                src_node.image = png
            print(f"TEXTURE {img.file_format} {w}x{h} -> {tex_path} ({src_node.image.size[0]}x{src_node.image.size[1]})")
        else:
            print(f"WARNING {name}: no colour texture plugged into Base Color")
    for n in [n for n in nodes if n.type == 'TEX_IMAGE' and not n.outputs["Color"].links]:
        nodes.remove(n)   # unplugged PBR images: don't let the FBX reference them
obj.name = name; me.name = name

bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={'MESH'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
    axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    mesh_smooth_type='OFF', use_mesh_modifiers=True,
    path_mode='RELATIVE', embed_textures=False, add_leaf_bones=False, bake_anim=False)

mn, mx = bbox()
print(f"RESULT {name}: faces={len(me.polygons)} verts={len(me.vertices)}")
print(f"RESULT size (m): width X={mx.x - mn.x:.3f} length Y={mx.y - mn.y:.3f} height Z={mx.z - mn.z:.3f}")
print(f"RESULT from pivot: x {mn.x:.3f}..{mx.x:.3f}  y(front..back, front=-Y) {mn.y:.3f}..{mx.y:.3f}  z {mn.z:.3f}..{mx.z:.3f}")
print(f"RESULT wrote {out_fbx}")
print(f"RESULT wrote {tex_path}")
