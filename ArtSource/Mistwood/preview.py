# Lanternwake - Mistwood/preview.py
# Makes a light copy of Mistwood to look around in: Solid view with flat colours, small plants only near the homes.
# Never touches the real file, and never uses the heavy Rendered view (this laptop has shut down drawing that).
#   blender -b Mistwood.blend -P preview.py -- <land folder> <preview file>
import bpy, sys, os, json
import numpy as np
from mathutils import Vector
SRC, OUT = sys.argv[sys.argv.index("--") + 1:][:2]; S = bpy.context.scene; COLS = bpy.data.collections
P = {n: Vector(p["at"]).xy for n, p in json.load(open(os.path.join(SRC, "places.json")))["places"].items()}
bpy.data.batch_remove([o for o in COLS["Undergrowth"].objects if min((o.location.xy - p).length for p in P.values()) > 34])
FLAT = {"Sea_Water": (.05, .13, .16), "Still_Water": (.06, .16, .15), "Glass": (1, .7, .3), "Lamp": (1, .65, .25), "GlowCap": (.3, .95, .85)}
for m in bpy.data.materials:
    if not m.use_nodes: continue
    n = m.node_tree.nodes; tex = next((x for x in n if x.type == 'TEX_IMAGE' and x.image and "BaseColor" in x.image.name), None); keep = tex if tex and not m.get("tint") or m.get("tex") == "Foliage" else None
    if m.name == "OldNeedles": keep = next((x for x in n if x.type == 'TEX_IMAGE'), None)
    c = FLAT.get(m.name) or (tuple(m["colour"]) if "colour" in m else (.3, .3, .3)); m.diffuse_color = (*[min(1, v) for v in c], 1); n.active = keep or next(x for x in n if x.type != 'TEX_IMAGE')
col = np.load(os.path.join(SRC, "land.npz"))["col"].astype("f4") / 255; im = bpy.data.images.new("LandColours", col.shape[1], col.shape[0]); im.pixels.foreach_set(np.concatenate([col, np.ones((*col.shape[:2], 1), "f4")], 2).ravel()); im.update(); im.pack()
g = bpy.data.objects["Ground"]; q = g.data.materials[0].node_tree.nodes.new("ShaderNodeTexImage"); q.image = im; g.data.materials[0].node_tree.nodes.active = q
u = g.data.uv_layers["UVMap"].data; a = np.empty(len(u) * 2, "f4"); u.foreach_get("uv", a); u.foreach_set("uv", a / 1025 + .5)
v = json.loads(S["shots"])["harbour"]; e, l = Vector(v["eye"]), Vector(v["look"]); S.camera.location = e; S.camera.rotation_euler = (l - e).to_track_quat('-Z', 'Y').to_euler(); S.camera.data.lens = v["lens"]
for scr in bpy.data.screens:
    for ar in scr.areas:
        for sp in ar.spaces:
            if sp.type == 'VIEW_3D': sp.shading.type = 'SOLID'; sp.shading.color_type = 'TEXTURE'; sp.clip_end = 3000; sp.overlay.show_overlays = False; sp.region_3d.view_perspective = 'CAMERA'
S.render.engine = 'BLENDER_WORKBENCH'; bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True); print("SAVED", len(bpy.data.objects), "things")
