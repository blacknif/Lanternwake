# Lanternwake - merge_parts.py
# Tripo sometimes exports a model as several parts, each with its own texture. Our pipeline (clean_ai_part.py, the
# Unity part setup) wants ONE mesh with ONE colour texture. This packs every part's texture into one atlas image
# (pixel-exact copies, nothing re-rendered), moves each part's UVs into its tile, joins the parts and writes a
# single-mesh GLB that clean_ai_part.py can take as usual.
#
#   blender -b --factory-startup -P merge_parts.py -- <in.glb> <out.glb> [--atlas 2048]
#
# Tiles are power-of-two squares (a 1024 texture gets a 1024 tile); if they don't all fit, every tile is halved.
import bpy, sys
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
src, out_glb = argv[0], argv[1]
atlas_size = int(argv[argv.index("--atlas") + 1]) if "--atlas" in argv else 2048

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src, merge_vertices=True)

meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
for o in meshes:   # bake the parent chain (AI exporters wrap parts in scaled empties)
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
for o in list(bpy.context.scene.objects):
    if o not in meshes:
        bpy.data.objects.remove(o, do_unlink=True)

def colour_image(obj):
    for slot in obj.material_slots:
        mat = slot.material
        if not mat or not mat.use_nodes: continue
        for n in mat.node_tree.nodes:
            if n.type == 'BSDF_PRINCIPLED' and n.inputs["Base Color"].links:
                src_node = n.inputs["Base Color"].links[0].from_node
                if src_node.type == 'TEX_IMAGE' and src_node.image: return src_node.image
    return None

def pow2_at_most(n, cap):
    p = 1
    while p * 2 <= min(n, cap): p *= 2
    return p

parts = [(o, colour_image(o)) for o in meshes]
wanted = [pow2_at_most(max(img.size) if img else 64, atlas_size) for _, img in parts]

# Buddy allocation of square tiles; halve everything until it fits.
def allocate(sizes):
    free, spots = [(0, 0, atlas_size)], [None] * len(sizes)
    for i in sorted(range(len(sizes)), key=lambda k: -sizes[k]):
        s = sizes[i]
        free.sort(key=lambda b: b[2])
        block = next((b for b in free if b[2] >= s), None)
        if block is None: return None
        free.remove(block)
        x, y, bs = block
        while bs > s:
            bs //= 2
            free += [(x + bs, y, bs), (x, y + bs, bs), (x + bs, y + bs, bs)]
        spots[i] = (x, y, s)
    return spots

spots = allocate(wanted)
while spots is None:
    wanted = [max(16, s // 2) for s in wanted]
    spots = allocate(wanted)

atlas = np.zeros((atlas_size, atlas_size, 4), dtype=np.float32)
atlas[..., :3] = 0.5; atlas[..., 3] = 1.0
for (obj, img), (x, y, s) in zip(parts, spots):
    if img is not None:
        if tuple(img.size) != (s, s): img.scale(s, s)
        px = np.empty(s * s * 4, dtype=np.float32)
        img.pixels.foreach_get(px)
        atlas[y:y + s, x:x + s] = px.reshape(s, s, 4)   # rows start at the bottom, like UV v = 0
    # Move this part's UVs into its tile (half a pixel in from the edges so neighbours never bleed in).
    uvs = obj.data.uv_layers.active.data
    for loop in uvs:
        u = min(max(loop.uv[0], 0.0), 1.0); v = min(max(loop.uv[1], 0.0), 1.0)
        loop.uv = ((x + 0.5 + u * (s - 1)) / atlas_size, (y + 0.5 + v * (s - 1)) / atlas_size)
    print(f"PART {obj.name}: {img.name if img else 'no texture'} -> tile {s}px at ({x},{y})")

# Join into one mesh with one material.
bpy.ops.object.select_all(action='DESELECT')
for o in meshes: o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1: bpy.ops.object.join()
obj = bpy.context.view_layer.objects.active
obj.data.materials.clear()

image = bpy.data.images.new("Atlas_BaseColor", atlas_size, atlas_size, alpha=False)
image.pixels.foreach_set(atlas.ravel())
image.file_format = 'PNG'
image.pack()
mat = bpy.data.materials.new("Atlas"); mat.use_nodes = True
tex = mat.node_tree.nodes.new('ShaderNodeTexImage'); tex.image = image
bsdf = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
obj.data.materials.append(mat)

bpy.ops.export_scene.gltf(filepath=out_glb, export_format='GLB', use_selection=True)
print(f"MERGED {len(meshes)} parts -> {out_glb} ({len(obj.data.polygons)} faces, atlas {atlas_size}px)")
