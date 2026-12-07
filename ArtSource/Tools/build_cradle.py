# Lanternwake - build_cradle.py
# Builds the Ember Heart cradle that stands at the lighthouse's door, from scratch: a round stone step with a little
# moss, three curled iron legs, an open iron bowl (ribs, rings and scrollwork, brass rim and finials) with a few coals
# in it, about 1 m tall. Its look is painted with node materials (rusty iron, worn brass, stone, coal), then baked
# into one texture set (Cycles), so Unity needs only one URP Lit material.
#
#   blender -b --factory-startup -P build_cradle.py -- <out folder> [--tex 1024] [--samples 32] [--preview <png>]
#
# Writes <out>/LighthouseCradle.fbx and LighthouseCradle_BaseColor.png, _Normal.png (OpenGL, as Unity wants) and
# _MetallicSmoothness.png (metal in RGB, smoothness in alpha: URP Lit's Metallic Map).
# Objects: Cradle (the mesh, pivot at the bottom centre) and HeartSpot (an empty where the Ember Heart sits).
import bpy, sys, os, math
import bmesh
import numpy as np
from mathutils import Vector, noise

argv = sys.argv[sys.argv.index("--") + 1:]
out_dir = argv[0]
opts = {"--tex": "1024", "--samples": "32", "--preview": ""}
i = 1
while i < len(argv):
    opts[argv[i]] = argv[i + 1]; i += 2
TEX, SAMPLES = int(opts["--tex"]), int(opts["--samples"])

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
coll = scene.collection

# ============ Sizes (metres) ============
STEP_R, STEP_H = 0.55, 0.14                 # the stone step
BOWL_Z0, BOWL_Z1 = 0.52, 0.90               # bowl bottom / rim height
BOWL_R0, BOWL_R1 = 0.08, 0.40               # bowl radius at the bottom / rim
RIBS = 8
HEART_Z = 0.85                              # middle of the Ember Heart (a 0.5 m ball) in the bowl

def bowl_r(z):
    """The bowl's radius at height z (a rounded cup)."""
    u = min(1.0, max(0.0, (z - BOWL_Z0) / (BOWL_Z1 - BOWL_Z0)))
    return BOWL_R0 + (BOWL_R1 - BOWL_R0) * math.sqrt(1.0 - (1.0 - u) ** 2)

def bowl_z(u): return BOWL_Z0 + (BOWL_Z1 - BOWL_Z0) * u

# ============ Shape helpers ============
def link(me, name, mat):
    o = bpy.data.objects.new(name, me)
    coll.objects.link(o)
    o.data.materials.append(MATS[mat])
    return o

def tube(points, radius, name, mat, sides=1):
    """A round bar along the points (a curve with a bevel, turned into a mesh). sides: bevel resolution."""
    cu = bpy.data.curves.new(name, 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth, cu.bevel_resolution, cu.use_fill_caps = radius, sides, True
    sp = cu.splines.new('POLY')
    sp.points.add(len(points) - 1)
    for p, co in zip(sp.points, points): p.co = (co[0], co[1], co[2], 1.0)
    o = bpy.data.objects.new(name, cu)
    coll.objects.link(o)
    o.data.materials.append(MATS[mat])
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.convert(target='MESH')
    o.select_set(False)
    return o

def ring(z, r, minor, name, mat, seg=32, minor_seg=6):
    bm = bmesh.new()
    verts = [[bm.verts.new(((r + minor * math.cos(b * 2 * math.pi / minor_seg)) * math.cos(a * 2 * math.pi / seg),
                            (r + minor * math.cos(b * 2 * math.pi / minor_seg)) * math.sin(a * 2 * math.pi / seg),
                            z + minor * math.sin(b * 2 * math.pi / minor_seg))) for b in range(minor_seg)] for a in range(seg)]
    for a in range(seg):
        for b in range(minor_seg):
            bm.faces.new([verts[a][b], verts[(a + 1) % seg][b], verts[(a + 1) % seg][(b + 1) % minor_seg], verts[a][(b + 1) % minor_seg]])
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    return link(me, name, mat)

def ball(at, r, name, mat, sub=2):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    for v in bm.verts: v.co += Vector(at)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    return link(me, name, mat)

def on_bowl(angle, z, out=0.0):
    r = bowl_r(z) + out
    return (r * math.cos(angle), r * math.sin(angle), z)

# ============ Materials (painted with nodes, baked later) ============
MATS = {}
def material(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    MATS[name] = m
    return m, nt, bsdf

def N(nt, kind, **inputs):
    n = nt.nodes.new(kind)
    for k, v in inputs.items():
        if k in n.inputs: n.inputs[k].default_value = v
        else: setattr(n, k, v)
    return n

def mix(nt, a, b, fac, kind='RGBA'):
    """a → b by fac (colours or numbers). a/b: values or sockets."""
    m = nt.nodes.new("ShaderNodeMix"); m.data_type = kind
    ia, ib, out = (6, 7, 2) if kind == 'RGBA' else (2, 3, 0)
    for idx, val in ((ia, a), (ib, b)):
        if isinstance(val, bpy.types.NodeSocket): nt.links.new(val, m.inputs[idx])
        else: m.inputs[idx].default_value = val
    nt.links.new(fac, m.inputs[0])
    return m.outputs[out]

def noise_fac(nt, coords, scale, detail=6.0, rough=0.55, lo=0.45, hi=0.7):
    n = N(nt, "ShaderNodeTexNoise", Scale=scale, Detail=detail, Roughness=rough)
    nt.links.new(coords, n.inputs["Vector"])
    ramp = N(nt, "ShaderNodeMapRange", **{"From Min": lo, "From Max": hi})
    nt.links.new(n.outputs["Fac"], ramp.inputs["Value"])
    return ramp.outputs[0], n.outputs["Fac"]

def crevices(nt, distance=0.04):
    """1 in tight corners and joins, 0 out in the open (ambient occlusion, turned round)."""
    ao = N(nt, "ShaderNodeAmbientOcclusion", Distance=distance, samples=16)
    inv = N(nt, "ShaderNodeMath", operation='SUBTRACT', Value=1.0)
    inv.inputs[0].default_value = 1.0
    nt.links.new(ao.outputs["AO"], inv.inputs[1])
    return inv.outputs[0]

def bump(nt, bsdf, height_sockets, strength):
    prev = None
    for h, s in height_sockets:
        b = N(nt, "ShaderNodeBump", Strength=abs(s * strength), Distance=0.02, invert=s < 0)   # negative = dents
        nt.links.new(h, b.inputs["Height"])
        if prev is not None: nt.links.new(prev, b.inputs["Normal"])
        prev = b.outputs["Normal"]
    nt.links.new(prev, bsdf.inputs["Normal"])

METAL = {}   # material → the socket that says how metallic it is (baked through Emission)

def maximum(nt, a, b):
    m = N(nt, "ShaderNodeMath", operation='MAXIMUM')
    nt.links.new(a, m.inputs[0]); nt.links.new(b, m.inputs[1])
    return m.outputs[0]

# Iron: dark blued iron, rust in patches and in every joint.
m, nt, bsdf = material("Iron")
tc = N(nt, "ShaderNodeTexCoord").outputs["Object"]
patch, _ = noise_fac(nt, tc, 7.0, lo=0.5, hi=0.68)
rust = maximum(nt, patch, crevices(nt))
grain, grain_raw = noise_fac(nt, tc, 60.0, detail=4.0, lo=0.3, hi=0.7)
iron_col = mix(nt, (0.035, 0.034, 0.038, 1), (0.075, 0.07, 0.07, 1), grain)
nt.links.new(mix(nt, iron_col, (0.30, 0.10, 0.03, 1), rust), bsdf.inputs["Base Color"])
nt.links.new(mix(nt, 0.45, 0.85, rust, 'FLOAT'), bsdf.inputs["Roughness"])
METAL[m.name] = mix(nt, 0.85, 0.05, rust, 'FLOAT')
nt.links.new(METAL[m.name], bsdf.inputs["Metallic"])
bump(nt, bsdf, [(grain_raw, 0.15), (patch, 0.35)], 1.0)

# Brass: warm and worn, darker tarnish where it's sheltered.
m, nt, bsdf = material("Brass")
tc = N(nt, "ShaderNodeTexCoord").outputs["Object"]
tarnish_patch, _ = noise_fac(nt, tc, 12.0, lo=0.55, hi=0.75)
tarnish = maximum(nt, tarnish_patch, crevices(nt, 0.03))
nt.links.new(mix(nt, (0.80, 0.53, 0.20, 1), (0.25, 0.18, 0.08, 1), tarnish), bsdf.inputs["Base Color"])
nt.links.new(mix(nt, 0.28, 0.6, tarnish, 'FLOAT'), bsdf.inputs["Roughness"])
METAL[m.name] = mix(nt, 1.0, 0.65, tarnish, 'FLOAT')
nt.links.new(METAL[m.name], bsdf.inputs["Metallic"])
_, fine = noise_fac(nt, tc, 90.0)
bump(nt, bsdf, [(fine, 0.08)], 1.0)

# Stone: weathered grey, darker cracks, a little moss on top.
m, nt, bsdf = material("Stone")
tc = N(nt, "ShaderNodeTexCoord").outputs["Object"]
tone, tone_raw = noise_fac(nt, tc, 5.0, lo=0.35, hi=0.7)
vor = N(nt, "ShaderNodeTexVoronoi", feature='DISTANCE_TO_EDGE', Scale=5.0, Randomness=1.0)
nt.links.new(tc, vor.inputs["Vector"])
crack = N(nt, "ShaderNodeMapRange", **{"From Min": 0.0, "From Max": 0.04, "To Min": 1.0, "To Max": 0.0})
nt.links.new(vor.outputs["Distance"], crack.inputs["Value"])
col = mix(nt, (0.24, 0.22, 0.19, 1), (0.15, 0.145, 0.135, 1), tone)   # (linear colours: these read as mid grey)
col = mix(nt, col, (0.07, 0.065, 0.06, 1), crack.outputs[0])
geo = N(nt, "ShaderNodeNewGeometry")
sep = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], sep.inputs[0])
up = N(nt, "ShaderNodeMapRange", **{"From Min": 0.6, "From Max": 0.95}); nt.links.new(sep.outputs["Z"], up.inputs["Value"])
moss_patch, _ = noise_fac(nt, tc, 8.0, lo=0.58, hi=0.72)
moss = N(nt, "ShaderNodeMath", operation='MULTIPLY'); nt.links.new(up.outputs[0], moss.inputs[0]); nt.links.new(moss_patch, moss.inputs[1])
nt.links.new(mix(nt, col, (0.19, 0.27, 0.09, 1), moss.outputs[0]), bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.9
METAL[m.name] = None
_, fine = noise_fac(nt, tc, 25.0)
bump(nt, bsdf, [(fine, 0.35), (crack.outputs[0], -0.5)], 1.0)

# Coal: near-black lumps with grey ash.
m, nt, bsdf = material("Coal")
tc = N(nt, "ShaderNodeTexCoord").outputs["Object"]
ash, ash_raw = noise_fac(nt, tc, 30.0, lo=0.62, hi=0.75)
nt.links.new(mix(nt, (0.03, 0.027, 0.025, 1), (0.30, 0.29, 0.27, 1), ash), bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.95
METAL[m.name] = None
bump(nt, bsdf, [(ash_raw, 0.6)], 1.0)

# ============ The shapes ============
parts = []

# Stone step: a slightly uneven round slab with chamfered edges.
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, segments=20, radius1=STEP_R, radius2=STEP_R * 0.94, depth=STEP_H)
for v in bm.verts:
    v.co.z += STEP_H / 2
    wobble = 1.0 + 0.035 * noise.noise(Vector((v.co.x * 4, v.co.y * 4, 0.3)))
    v.co.x *= wobble; v.co.y *= wobble
    if v.co.z > STEP_H * 0.5: v.co.z += 0.012 * noise.noise(Vector((v.co.x * 5, v.co.y * 5, 1.7)))
me = bpy.data.meshes.new("Step"); bm.to_mesh(me); bm.free()
step = link(me, "Step", "Stone")
bev = step.modifiers.new("Bevel", 'BEVEL'); bev.width, bev.segments, bev.limit_method = 0.025, 2, 'ANGLE'
parts.append(step)

# The bowl's solid bottom (a cup up to a third of the way), with a little thickness.
bm = bmesh.new()
SEG, ROWS = 24, 6
rows = []
for r in range(ROWS + 1):
    z = bowl_z(0.32 * r / ROWS)
    rows.append([bm.verts.new(on_bowl(a * 2 * math.pi / SEG, z)) for a in range(SEG)])
for r in range(ROWS):
    for a in range(SEG):
        bm.faces.new([rows[r][a], rows[r][(a + 1) % SEG], rows[r + 1][(a + 1) % SEG], rows[r + 1][a]])
bm.faces.new(list(reversed(rows[0])))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
me = bpy.data.meshes.new("Dish"); bm.to_mesh(me); bm.free()
dish = link(me, "Dish", "Iron")
sol = dish.modifiers.new("Solidify", 'SOLIDIFY'); sol.thickness, sol.offset = 0.014, -1.0
parts.append(dish)

# Ribs up the bowl, each ending in a small outward curl just above the rim, with a brass bead on top.
for k in range(RIBS):
    ang = k * 2 * math.pi / RIBS
    pts = [on_bowl(ang, bowl_z(0.2 + 0.8 * t / 14), 0.004) for t in range(15)]
    rr, zz = BOWL_R1 + 0.004, BOWL_Z1
    for t in range(1, 8):   # the curl: up, out and down
        a = math.pi * t / 7
        pts.append(((rr + 0.035 * (1 - math.cos(a))) * math.cos(ang), (rr + 0.035 * (1 - math.cos(a))) * math.sin(ang),
                    zz + 0.04 * math.sin(a)))
    parts.append(tube(pts, 0.013, f"Rib{k}", "Iron"))
    top = rr + 0.035   # the bead sits on the top of the curl
    parts.append(ball((top * math.cos(ang), top * math.sin(ang), zz + 0.04 + 0.013 + 0.016), 0.02, f"Bead{k}", "Brass", 1))

# Rings: where the solid bottom ends, half way up, and the brass rim; a brass collar under the bowl.
parts.append(ring(bowl_z(0.32), bowl_r(bowl_z(0.32)) + 0.004, 0.014, "RingLow", "Iron"))
parts.append(ring(bowl_z(0.64), bowl_r(bowl_z(0.64)) + 0.004, 0.011, "RingMid", "Iron"))
parts.append(ring(BOWL_Z1, BOWL_R1 + 0.006, 0.022, "Rim", "Brass", seg=40, minor_seg=8))
parts.append(ring(BOWL_Z0 + 0.01, 0.10, 0.022, "Collar", "Brass", seg=20))
parts.append(ball((0, 0, BOWL_Z0 - 0.015), 0.04, "Knob", "Brass"))   # a drop under the bowl, where the legs meet

# Scrollwork: a pair of C-scrolls (mirrored, like a lyre) in each gap between the ribs, on the bowl's surface.
def scroll_2d(n=18):
    """One scroll in a unit box: a stem rising from the bottom middle, leaning out, then curling in at the top."""
    pts = []
    for i in range(n):
        t = i / (n - 1)
        if t < 0.45:   # the stem
            s = t / 0.45
            pts.append((-0.55 * s ** 1.4, 0.05 + 0.6 * s))
        else:          # the curl: round a centre, shrinking
            s = (t - 0.45) / 0.55
            ang = math.pi * (1.0 - 2.4 * s)
            rad = 0.2 * (1.0 - 0.75 * s)
            pts.append((-0.35 + rad * math.cos(ang) - 0.0, 0.65 + rad * math.sin(ang)))
    return pts

gap = 2 * math.pi / RIBS
for k in range(RIBS):
    mid = (k + 0.5) * gap
    for side in (1, -1):
        pts = []
        for x, y in scroll_2d():
            z = bowl_z(0.35 + 0.27 * y)
            pts.append(on_bowl(mid + side * x * gap * 0.42, z, 0.003))
        parts.append(tube(pts, 0.0075, f"Scroll{k}{'R' if side > 0 else 'L'}", "Iron"))

# Legs: three, from under the bowl out and down to the step, each ending in a scroll foot.
def leg_profile(n=26):
    """(distance from the middle, height) along a leg."""
    pts = []
    body = [(0.10, 0.55), (0.20, 0.48), (0.31, 0.37), (0.40, 0.25), (0.45, 0.17)]
    for i in range(len(body) - 1):   # the curved body, smoothed (Catmull-Rom between the points)
        p0, p1, p2, p3 = body[max(0, i - 1)], body[i], body[i + 1], body[min(len(body) - 1, i + 2)]
        for s in range(4):
            t = s / 4
            pts.append(tuple(0.5 * (2 * p1[j] + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t * t
                                    + (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t ** 3) for j in range(2)))
    pts.append(body[-1])
    c = (0.49, STEP_H + 0.022 + 0.045)   # the foot curl: along the step, then up, back and in
    for i in range(1, 11):
        s = i / 10
        ang = -math.pi / 2 + 2.2 * math.pi * s * 0.75
        rad = 0.045 * (1.0 - 0.6 * s)
        pts.append((c[0] + rad * math.cos(ang), c[1] + rad * math.sin(ang)))
    return pts

for k in range(3):
    ang = k * 2 * math.pi / 3 + gap / 2   # between ribs
    pts = [(rho * math.cos(ang), rho * math.sin(ang), z) for rho, z in leg_profile()]
    parts.append(tube(pts, 0.022, f"Leg{k}", "Iron", sides=2))

# A few coals in the bottom of the bowl.
for k, (a, d, r) in enumerate([(0.3, 0.05, 0.05), (1.6, 0.11, 0.045), (2.6, 0.09, 0.055), (3.9, 0.12, 0.04),
                               (5.0, 0.07, 0.05), (5.9, 0.13, 0.042)]):
    mid = Vector((d * math.cos(a), d * math.sin(a), BOWL_Z0 + 0.035 + r * 0.6))
    c = ball(mid, r, f"Coal{k}", "Coal", 1)
    for v in c.data.vertices:   # lumpy: push each point in or out from the coal's own middle
        v.co = mid + (v.co - mid) * (1.0 + 0.25 * noise.noise(v.co * 30))
    parts.append(c)

# ============ One mesh ============
bpy.ops.object.select_all(action='DESELECT')
for o in parts:
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    for mod in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=mod.name)
    o.select_set(False)
for o in parts: o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
cradle = bpy.context.view_layer.objects.active
cradle.name = cradle.data.name = "Cradle"
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=1e-5)
bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.006, scale_to_bounds=False)
bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(50))
print(f"RESULT cradle {len(cradle.data.polygons)} faces, materials {[m.name for m in cradle.data.materials]}")

# ============ Bake ============
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = SAMPLES
scene.render.bake.margin = 8

def image(name, colour):
    img = bpy.data.images.new(name, TEX, TEX, alpha=False, float_buffer=False)
    img.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
    return img

def target(img):
    for m in cradle.data.materials:
        nt = m.node_tree
        n = nt.nodes.get("BakeTarget") or nt.nodes.new("ShaderNodeTexImage")
        n.name = "BakeTarget"; n.image = img
        nt.nodes.active = n

cradle.select_set(True)
bpy.context.view_layer.objects.active = cradle

base_img = image("LighthouseCradle_BaseColor", True)
target(base_img)
bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'})
rough_img = image("rough", False)
target(rough_img)
bpy.ops.object.bake(type='ROUGHNESS')
normal_img = image("LighthouseCradle_Normal", False)
target(normal_img)
bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')

# Metallic: plug each material's metal value into an Emission shader for a moment and bake that.
metal_img = image("metal", False)
target(metal_img)
for m in cradle.data.materials:
    nt = m.node_tree
    em = nt.nodes.new("ShaderNodeEmission"); em.name = "MetalOut"
    if METAL[m.name] is not None: nt.links.new(METAL[m.name], em.inputs["Strength"])
    else: em.inputs["Strength"].default_value = 0.0
    em.inputs["Color"].default_value = (1, 1, 1, 1)
    nt.links.new(em.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
bpy.ops.object.bake(type='EMIT')

def pixels(img):
    a = np.empty(TEX * TEX * 4, dtype=np.float32); img.pixels.foreach_get(a); return a.reshape(-1, 4)

def save(img, name):
    img.filepath_raw = os.path.join(out_dir, name + ".png"); img.file_format = 'PNG'; img.save()
    print(f"RESULT wrote {img.filepath_raw}")

os.makedirs(out_dir, exist_ok=True)
save(base_img, "LighthouseCradle_BaseColor")
save(normal_img, "LighthouseCradle_Normal")
ms = bpy.data.images.new("LighthouseCradle_MetallicSmoothness", TEX, TEX, alpha=True)
ms.colorspace_settings.name = 'Non-Color'
mp, rp = pixels(metal_img), pixels(rough_img)
out = np.empty_like(mp)
out[:, 0] = out[:, 1] = out[:, 2] = np.clip(mp[:, 0], 0, 1)
out[:, 3] = np.clip(1.0 - rp[:, 0], 0, 1)
ms.pixels.foreach_set(out.ravel())
save(ms, "LighthouseCradle_MetallicSmoothness")

# ============ Export: one material, the baked one ============
for p in cradle.data.polygons: p.material_index = 0
cradle.data.materials.clear()
final = bpy.data.materials.new("LighthouseCradle")
final.use_nodes = True
cradle.data.materials.append(final)
spot = bpy.data.objects.new("HeartSpot", None)
coll.objects.link(spot)
spot.location = (0, 0, HEART_Z)

bpy.ops.object.select_all(action='DESELECT')
cradle.select_set(True); spot.select_set(True)
out_fbx = os.path.join(out_dir, "LighthouseCradle.fbx")
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={'MESH', 'EMPTY'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
    axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    mesh_smooth_type='OFF', use_mesh_modifiers=False,
    path_mode='STRIP', embed_textures=False, add_leaf_bones=False, bake_anim=False)
pts = [v.co for v in cradle.data.vertices]
print(f"RESULT size {max(p.x for p in pts) - min(p.x for p in pts):.2f} x {max(p.y for p in pts) - min(p.y for p in pts):.2f} m, "
      f"{max(p.z for p in pts):.2f} m tall; wrote {out_fbx}")

# ============ Preview: the baked result, with a glowing heart in it ============
if opts["--preview"]:
    nt = final.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = base_img; nt.links.new(t.outputs[0], bsdf.inputs["Base Color"])
    t2 = nt.nodes.new("ShaderNodeTexImage"); t2.image = normal_img
    nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(t2.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    t3 = nt.nodes.new("ShaderNodeTexImage"); t3.image = ms
    nt.links.new(t3.outputs["Color"], bsdf.inputs["Metallic"])
    inv = nt.nodes.new("ShaderNodeMath"); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
    nt.links.new(t3.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
    heart = ball((0, 0, HEART_Z), 0.25, "HeartPreview", "Coal", 3)
    hm = bpy.data.materials.new("HeartGlow"); hm.use_nodes = True
    hb = hm.node_tree.nodes["Principled BSDF"]
    hb.inputs["Base Color"].default_value = (1, 0.45, 0.12, 1)
    hb.inputs["Emission Color"].default_value = (1, 0.45, 0.12, 1); hb.inputs["Emission Strength"].default_value = 3
    heart.data.materials[0] = hm
    glow = bpy.data.objects.new("Glow", bpy.data.lights.new("Glow", 'POINT')); glow.data.energy = 60
    glow.data.color = (1, 0.55, 0.25); glow.location = (0, 0, HEART_Z); coll.objects.link(glow)
    bpy.ops.mesh.primitive_plane_add(size=6)
    gm = bpy.data.materials.new("Ground"); gm.use_nodes = True
    gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.35, 0.3, 0.22, 1)
    bpy.context.active_object.data.materials.append(gm)
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x, scene.render.resolution_y = 1000, 1000
    scene.world = bpy.data.worlds.new("W"); scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.45, 0.55, 0.7, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.8
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN')); sun.data.energy = 3
    sun.rotation_euler = (math.radians(50), 0, math.radians(30)); coll.objects.link(sun)
    cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); coll.objects.link(cam); scene.camera = cam
    cam.data.lens = 50
    base = os.path.splitext(opts["--preview"])[0]
    for tag, loc, look in (("side", (1.2, -2.6, 1.1), (0, 0, 0.5)), ("above", (0.9, -1.4, 2.0), (0, 0, 0.6))):
        cam.location = loc
        cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        for o in (heart, glow): o.hide_render = tag == "side"
        scene.render.filepath = f"{base}_{tag}.png"
        bpy.ops.render.render(write_still=True)
