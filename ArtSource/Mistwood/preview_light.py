# Lanternwake - Mistwood/preview_light.py
# Makes a lighter copy of a Mistwood scene that is safe to look around in: plain Solid view, flat colours, less grass.
#   blender -b <scene.blend> -P preview_light.py -- <output.blend>
import bpy, sys, random
import numpy as np
S = bpy.context.scene; random.seed(1); C = [o for o in S.objects if o.name.startswith("Clump")]; bpy.data.batch_remove([o for o in C if random.random() < (.68 if len(C) > 6000 else 0)])
G = dict(Needle=(.10,.34,.20), Water=(.10,.42,.55), Bogwater=(.10,.20,.15), Flame=(1,.4,.1), Pane=(.35,.60,.70), Blade=(.42,.66,.22), Lawn=(.36,.58,.20), Leaf=(.20,.48,.14), LeafB=(.85,.36,.42), LeafGold=(.95,.55,.12), MossLeaf=(.30,.45,.15), Hanging=(.32,.45,.32), Bush=(.12,.36,.10), Glass=(.18,.36,.48), Lit=(1,.72,.32), Rune=(.2,.95,.8), GlowCap=(.2,.75,.70), GlowGill=(.5,1,.9), Firefly=(1,.8,.2))
for m in bpy.data.materials:
    if not m.use_nodes: continue
    n = m.node_tree.nodes; t = next((x for x in n if x.type == 'TEX_IMAGE' and x.image and x.image.name.split('.')[0].endswith('_BC')), None); mx = next((x for x in n if x.type == 'MIX_RGB' and x.blend_type == 'MULTIPLY' and not x.inputs[2].is_linked), None)
    c = G.get(m.name) or (tuple(mx.inputs[2].default_value)[:3] if mx else (.6,.6,.6)); m.diffuse_color = (*c, 1)
    n.active = t if t and m.name in ("Tiles", "Stone", "Cobble", "Kerb", "Floor") else next(x for x in n if x.type != 'TEX_IMAGE')
EXTRA = []
for n_, c in (("View_Path", (.62, .46, .28)), ("View_Rock", (.38, .40, .44)), ("View_Paved", (.46, .43, .39))): m = bpy.data.materials.new(n_); m.diffuse_color = (*c, 1); EXTRA.append(m)
for me in bpy.data.meshes:      # Solid view cannot blend ground paints, so each patch of ground takes its strongest one
    if "Path" in me.attributes and "Crag" in me.attributes:
        [me.materials.append(m) for m in EXTRA]; q = np.zeros(len(me.polygons), "i4"); start = np.empty(len(me.polygons), int); me.polygons.foreach_get("loop_start", start); v = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", v)
        for i, k in enumerate(("Path", "Crag", "Paved")): a = np.empty(len(me.vertices), "f4"); me.attributes[k].data.foreach_get("value", a); q[a[v[start]] > .5] = i + 1
        me.polygons.foreach_set("material_index", q)
S.cycles.device = 'CPU'; S.cycles.preview_samples = 24; S.cycles.use_preview_denoising = True; S.cycles.preview_denoising_use_gpu = False; S.render.threads_mode = 'FIXED'; S.render.threads = 8
for scr in bpy.data.screens:
    for ar in scr.areas:
        for sp in ar.spaces:
            if sp.type == 'VIEW_3D': sp.shading.type = 'SOLID'; sp.shading.color_type = 'TEXTURE'; sp.shading.show_shadows = False; sp.clip_end = 3000; sp.overlay.show_overlays = False; sp.region_3d.view_perspective = 'CAMERA'
import os; PAINT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Paint")
for i in bpy.data.images:      # full paths while saving, so the copy finds its pictures from any folder
    p = os.path.join(PAINT, os.path.basename(i.filepath.replace("\\", "/")))
    if i.source == 'FILE' and os.path.exists(p): i.filepath = p
bpy.ops.wm.save_as_mainfile(filepath=sys.argv[-1], compress=True); print("SAVED", len(S.objects))
