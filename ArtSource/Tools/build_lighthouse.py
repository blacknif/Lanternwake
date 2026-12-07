# Lanternwake - build_lighthouse.py
# Turns the lighthouse model (ArtSource/Props/Lighthouse/Ligthouse.fbx, a friend's model, used with permission) into
# the game's Lighthouse.fbx: stretched scale baked out, scaled to 14 m, pivot at the bottom centre, the door facing
# Blender -Y (Unity +Z, where the Ember Heart cradle stands), the file's own spin animation and lights dropped (the
# game turns the lamp itself, and only once it's relit), plus two long beam cones and a simple collider.
#
#   blender -b --factory-startup -P build_lighthouse.py -- <in Ligthouse.fbx> <out folder> [--height 14] [--preview <png>]
#
# Writes <out>/Lighthouse.fbx and copies its textures to <out>/Textures/ (Lanternwake → World → Use Lighthouse Model
# makes the Unity materials from them).
# Objects (the names Lighthouse.cs and the Unity menu look for):
#   Tower            the building (materials Red, White, Slate, Window, OutsideWindows, Door)
#   Lamp             an empty in the middle of the lens
#     Lens           the lens (Slate, LampGlass): turns with the beams
#     Beam           two 160 m cones out of opposite sides of the lens (material Beam), UV v = 0 at the lamp, 1 at the tip
#   TowerCollider    a 16-sided tube hugging the tower (no material; Unity uses it for the MeshCollider only)
import bpy, sys, os, math, shutil, inspect, textwrap
import bmesh
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out_dir = argv[0], argv[1]
opts = {"--height": "14", "--preview": ""}
i = 2
while i < len(argv):
    opts[argv[i]] = argv[i + 1]; i += 2
HEIGHT = float(opts["--height"])
BEAM_LENGTH, BEAM_START_R, BEAM_END_R = 160.0, 0.35, 9.0   # metres; the cones widen a little, like a real beam

bpy.ops.wm.read_factory_settings(use_empty=True)

# Blender 5.2's FBX importer crashes on lights (cycles.cast_shadow no longer exists); patch that one line in memory.
import io_scene_fbx.import_fbx as fbx_import
_src = textwrap.dedent(inspect.getsource(fbx_import.blen_read_light)).replace("lamp.cycles.cast_shadow = lamp.use_shadow", "pass")
exec(compile(_src, fbx_import.__file__, "exec"), fbx_import.__dict__)
bpy.ops.import_scene.fbx(filepath=src)

# Drop the lights and the spin; bake every object's (uneven) scale and placement into its mesh.
for o in list(bpy.context.scene.objects):
    if o.type != 'MESH': bpy.data.objects.remove(o, do_unlink=True)
for o in bpy.context.scene.objects:
    o.animation_data_clear()
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
    o.data.transform(o.matrix_world); o.matrix_world.identity()
tower, lens = bpy.data.objects["Lighthouse"], bpy.data.objects["Lamp"]
tower.name = tower.data.name = "Tower"
lens.name = lens.data.name = "Lens"

# Scale to HEIGHT and stand it on the origin.
def bounds(objs):
    pts = [v.co for o in objs for v in o.data.vertices]
    return (Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))),
            Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts))))
lo, hi = bounds([tower, lens])
s = HEIGHT / (hi.z - lo.z)
shift = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
for o in (tower, lens):
    for v in o.data.vertices: v.co = (v.co - shift) * s
    o.data.update()

# The lamp: an empty in the middle of the lens, the lens hanging under it with its pivot there too.
llo, lhi = bounds([lens])
centre = (llo + lhi) / 2
centre.x = centre.y = 0.0   # on the tower's axis, so it turns in place
lamp = bpy.data.objects.new("Lamp", None)
bpy.context.scene.collection.objects.link(lamp)
lamp.location = centre
for v in lens.data.vertices: v.co -= centre
lens.data.update()
lens.parent = lamp

# The beam: two open cones out of opposite sides (Blender ±X, across the door), shaded smooth.
bm = bmesh.new()
uv = bm.loops.layers.uv.new("UVMap")
SEG, RINGS = 24, 8
for side in (1.0, -1.0):
    rings, uv_of = [], {}
    for r in range(RINGS + 1):
        t = r / RINGS
        x = side * (0.25 + t * BEAM_LENGTH)
        rad = BEAM_START_R + (BEAM_END_R - BEAM_START_R) * t
        ring = [bm.verts.new((x, rad * math.cos(a * 2 * math.pi / SEG), rad * math.sin(a * 2 * math.pi / SEG)))
                for a in range(SEG + 1)]   # the seam vertex twice, for clean UVs
        for a, vv in enumerate(ring): uv_of[vv] = (a / SEG, t)
        rings.append(ring)
    for r in range(RINGS):
        for a in range(SEG):
            quad = [rings[r][a], rings[r][a + 1], rings[r + 1][a + 1], rings[r + 1][a]]
            if side < 0: quad.reverse()   # normals outwards on both cones
            f = bm.faces.new(quad)
            for loop in f.loops: loop[uv].uv = uv_of[loop.vert]
for f in bm.faces: f.smooth = True
beam_me = bpy.data.meshes.new("Beam")
bm.to_mesh(beam_me); bm.free()
beam_me.materials.append(bpy.data.materials.new("Beam"))
beam = bpy.data.objects.new("Beam", beam_me)
bpy.context.scene.collection.objects.link(beam)
beam.parent = lamp

# Collider: the tower's widest radius every metre, as a closed 16-sided stack (balcony and lamp room included).
STEPS = int(math.ceil(HEIGHT))
radius = [0.0] * (STEPS + 1)
for v in tower.data.vertices:
    k = min(STEPS, max(0, int(round(v.co.z))))
    radius[k] = max(radius[k], math.hypot(v.co.x, v.co.y))
for k in range(STEPS + 1):   # fill gaps from neighbours (a band with no vertices)
    if radius[k] == 0.0: radius[k] = max(radius[max(0, k - 1)], radius[min(STEPS, k + 1)])
bm = bmesh.new()
rings = [[bm.verts.new((radius[k] * math.cos(a * math.pi / 8), radius[k] * math.sin(a * math.pi / 8), min(k, HEIGHT)))
          for a in range(16)] for k in range(STEPS + 1)]
for k in range(STEPS):
    for a in range(16):
        bm.faces.new([rings[k][a], rings[k][(a + 1) % 16], rings[k + 1][(a + 1) % 16], rings[k + 1][a]])
bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
col_me = bpy.data.meshes.new("TowerCollider")
bm.to_mesh(col_me); bm.free()
collider = bpy.data.objects.new("TowerCollider", col_me)
bpy.context.scene.collection.objects.link(collider)

# Textures: copy the ones the materials use next to the FBX (Unity makes the materials, so the FBX doesn't point at them).
tex_dir = os.path.join(out_dir, "Textures")
os.makedirs(tex_dir, exist_ok=True)
fbm = os.path.splitext(src)[0] + ".fbm"
for name in sorted(os.listdir(fbm)):
    shutil.copyfile(os.path.join(fbm, name), os.path.join(tex_dir, "Lighthouse_" + name))
    print(f"RESULT texture Lighthouse_{name}")
for m in bpy.data.materials:   # no image paths in the FBX
    if m.node_tree:
        for n in [n for n in m.node_tree.nodes if n.type == 'TEX_IMAGE']: m.node_tree.nodes.remove(n)

out_fbx = os.path.join(out_dir, "Lighthouse.fbx")
bpy.ops.object.select_all(action='DESELECT')
for o in (tower, lamp, lens, beam, collider): o.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={'MESH', 'EMPTY'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
    axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    mesh_smooth_type='OFF', use_mesh_modifiers=False,
    path_mode='STRIP', embed_textures=False, add_leaf_bones=False, bake_anim=False)

lo, hi = bounds([tower])
print(f"RESULT tower {hi.x - lo.x:.2f} x {hi.y - lo.y:.2f} m, {hi.z - lo.z:.2f} m tall, {len(tower.data.polygons)} faces")
print(f"RESULT lamp centre {lamp.location.z:.2f} m up; lens {len(lens.data.polygons)} faces; beam {len(beam_me.polygons)} faces")
print(f"RESULT base radius {radius[0]:.2f} m; collider radii {[round(r, 2) for r in radius]}")
print(f"RESULT wrote {out_fbx}")

if opts["--preview"]:
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x, sc.render.resolution_y = 1200, 900
    sc.world = bpy.data.worlds.new("W"); sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.07, 0.12, 1)
    beam_me.materials[0] = mb = bpy.data.materials.new("BeamPreview")
    mb.use_nodes = True; nt = mb.node_tree; nt.nodes.clear()
    mb.surface_render_method = 'BLENDED'
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs[0].default_value = (1, 0.8, 0.5, 1)
    # brightest at the lamp, gone at the tip (roughly what the Unity shader does)
    tc = nt.nodes.new("ShaderNodeTexCoord"); sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    fade = nt.nodes.new("ShaderNodeMapRange"); fade.inputs["To Min"].default_value = 1.2; fade.inputs["To Max"].default_value = 0.0
    nt.links.new(tc.outputs["UV"], sep.inputs[0]); nt.links.new(sep.outputs["Y"], fade.inputs[0]); nt.links.new(fade.outputs[0], em.inputs[1])
    tr = nt.nodes.new("ShaderNodeBsdfTransparent"); add = nt.nodes.new("ShaderNodeAddShader")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(em.outputs[0], add.inputs[0]); nt.links.new(tr.outputs[0], add.inputs[1]); nt.links.new(add.outputs[0], out.inputs[0])
    collider.hide_render = True
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN')); sun.data.energy = 1.5
    sun.rotation_euler = (math.radians(55), 0, math.radians(35)); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.lens = 22
    lamp.rotation_euler.z = math.radians(25)
    cam.location = (12, -32, 5)
    cam.rotation_euler = (Vector((0, 0, 9)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = opts["--preview"]
    bpy.ops.render.render(write_still=True)
