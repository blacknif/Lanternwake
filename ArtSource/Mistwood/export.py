# Lanternwake - Mistwood/export.py
# Packs Mistwood for Unity: the ground in 64 tiles of 128 m, each in three levels of detail (every 1, 2 and 6 or so
# metres, with skirts so no gaps show between them), every tree, house and prop as its own model, and where each one goes.
#   blender -b Mistwood.blend -P export.py -- <land folder> <out folder>
import bpy, sys, os, json
import numpy as np
SRC, OUT = sys.argv[sys.argv.index("--") + 1:][:2]; os.makedirs(os.path.join(OUT, "Ground"), exist_ok=True); os.makedirs(os.path.join(OUT, "Models"), exist_ok=True)
Z = np.load(os.path.join(SRC, "land.npz")); H = Z["H"].astype(float); N = H.shape[0]; T = 128
# Unity mirrors x when it reads an FBX, so facing +Z here is what makes north come out as +Z there, not turned round.
def fbx(objs, path):
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, mesh_smooth_type='FACE', apply_scale_options='FBX_SCALE_UNITS', axis_forward='Z', axis_up='Y', bake_space_transform=True, bake_anim=False, add_leaf_bones=False, use_mesh_modifiers=False)
gm = bpy.data.materials.new("MistwoodGround"); tris = {}
def tile(i, j, step, name):
    xs = np.arange(0, T + 1, step); h = H[j * T + xs[:, None], i * T + xs[None, :]]; n = len(xs); X, Y = np.meshgrid(xs - T / 2, xs - T / 2); co = np.stack([X, Y, h], -1).reshape(-1, 3); q = np.arange(n * n).reshape(n, n); f = np.stack([q[:-1, :-1], q[:-1, 1:], q[1:, 1:], q[1:, :-1]], -1).reshape(-1, 4)
    rim = np.concatenate([q[0, :-1], q[:-1, -1], q[-1, :0:-1], q[:0:-1, 0]]); low = co[rim].copy(); low[:, 2] -= 1.5 * step; base = len(co); m = len(rim); k = np.arange(m); f = np.concatenate([f, np.stack([rim[k], base + k, base + (k + 1) % m, rim[(k + 1) % m]], -1)]); co = np.concatenate([co, low])
    me = bpy.data.meshes.new(name); me.from_pydata(co.tolist(), [], f.tolist()); me.polygons.foreach_set("use_smooth", np.ones(len(f), bool)); uv = me.uv_layers.new(name="UVMap"); li = np.array([l.vertex_index for l in me.loops]); w = (co[li, :2] + T / 2 + np.array([i, j]) * T) / (N - 1); uv.data.foreach_set("uv", w.ravel().astype("f4")); me.materials.append(gm); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); tris[step] = tris.get(step, 0) + len(f) * 2; return o
for j in range(8):
    for i in range(8):
        if H[j * T:j * T + T + 1, i * T:i * T + T + 1].max() < -8: continue        # nothing but deep water
        o = [tile(i, j, s, f"Ground_{i}{j}_LOD{k}") for k, s in enumerate((2, 4, 16))]; fbx(o, os.path.join(OUT, "Ground", f"Ground_{i}{j}.fbx")); [bpy.data.objects.remove(x) for x in o]
placed = json.load(open(os.path.join(SRC, "placed.json"))); names = sorted({p[0] for p in placed}); size = {}
for n in names:
    o = bpy.data.objects.new(n + "_x", bpy.data.meshes[n]); bpy.context.scene.collection.objects.link(o); me = o.data; size[n] = sum(len(p.vertices) - 2 for p in me.polygons); o.name = n; fbx([o], os.path.join(OUT, "Models", n + ".fbx")); bpy.data.objects.remove(o)
u = lambda p: dict(model=p[0], x=p[1], y=p[3], z=p[2], turn=round(-p[4] % 360, 1), size=p[5])                    # Blender (x, y north, z up) -> Unity (x, y up, z north)
json.dump(dict(things=[u(p) for p in placed]), open(os.path.join(OUT, "Mistwood_Placed.json"), "w"))
c = bpy.data.images.new("Ground", N - 1, N - 1); a = np.ones((N - 1, N - 1, 4)); a[..., :3] = Z["col"][:-1, :-1] / 255.0; c.pixels.foreach_set(a.ravel().astype("f4")); c.filepath_raw = os.path.join(OUT, "Mistwood_Ground.png"); c.file_format = 'PNG'; c.save()
from collections import Counter
C = Counter(p[0] for p in placed); print("GROUND triangles by step", tris); print("MODELS", {n: (size[n], C[n]) for n in names}); print("ALL", sum(size[n] * C[n] for n in names))
