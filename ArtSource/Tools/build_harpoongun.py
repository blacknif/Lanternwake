# Lanternwake - build_harpoongun.py
# The Harpoon Gun: a percussion line gun of the 1860s-70s that fires one harpoon on a rope. Our own design, after a generated
# picture (Items/Weapons/HarpoonGun_reference.png) and real Greener-type whaling guns: walnut stock, brass breech, blued
# barrel, side hammer, a brass-hung reel under the barrel. Built to the stand-in's measurements (ItemTools): the fist at 0
# round an upright grip, the barrel's line 0.08 m above it, about 0.8 m long.
# Moving parts: Hammer, Trigger, Reel (turns on its axle, x), Harpoon (slides out along z), Line (the rope from the reel to
# the harpoon's ring: hide it with the harpoon). Also what flies: HarpoonGunBullet (skin: HarpoonGunRound textures).
#
# Baked on the processor in short turns (this laptop overheats), so it runs in stages, set by LW_STAGE:
#   build                       shapes and texture layout, saved to <work>/work.blend
#   bake:<gun|round>:<0-3>:<n>  one pass, seed n, of colour / metal / roughness / depth; run several and they're averaged
#   finish                      joins the passes, writes textures + FBX + cue sheet + .blend
#   look                        preview pictures of the finished .blend
#   LW_STAGE=build LW_SIZE=4096 blender -t 4 -b --factory-startup -P build_harpoongun.py -- <unity folder> <blend file> <preview folder> <work folder>
import sys, os, math, glob
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import weapon_kit
from weapon_kit import *
from weapon_kit import _new, _f, _noise, _ramp
out, blend, prev, work = sys.argv[sys.argv.index("--") + 1:][:4]
STAGE = os.environ.get("LW_STAGE", "build").split(":")
SIZE = int(os.environ.get("LW_SIZE", "4096"))
SIZES = {"gun": SIZE, "round": max(1024, SIZE // 2)}
SKIN = {"gun": "HarpoonGun", "round": "HarpoonGunRound"}
SETS = {"gun": ["Frame", "Hammer", "Trigger", "Reel", "Line", "Harpoon"], "round": ["Flying"]}
for d in (work, prev): os.makedirs(d, exist_ok=True)

BY, M = 0.080, 0.395                   # the barrel's line, and its muzzle
HAMMER, TRIGGER = (0.0285, 0.066, -0.008), (0, 0.053, 0.036)
RY, RZ = 0.014, 0.290                  # the reel's axle
TIP, PIVOT = M + 0.150, M + 0.105      # the point, and what the game steers: a little behind it, where the head is as thick as the rope that is drawn to it

# ============ Materials: its own, after photos of oiled gunstocks, rust-blued barrels, bronze fittings and hemp line ============
def stockwood(name, decals=()):
    """Oil-finished walnut cut on the slab: growth rings running the length of the stock in long clear figures, honey brown
    between them, fine pores, a satin finish."""
    nt = _new(name); p = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(N(nt, "ShaderNodeTexCoord").outputs["Object"], p.inputs[0])
    wander = _f(nt, 'ADD', _f(nt, 'MULTIPLY', _noise(nt, 9, (1, 1, 0.38), 2.0, 0.0, 3.0), 0.085), _f(nt, 'MULTIPLY', _noise(nt, 70, (1, 1, 0.12), 2.0, 0.0, 8.0), 0.0050))
    across = _f(nt, 'ADD', _f(nt, 'ADD', p.outputs[1], _f(nt, 'MULTIPLY', p.outputs[0], 0.55)), _f(nt, 'ADD', _f(nt, 'MULTIPLY', p.outputs[2], 0.10), wander))
    ring = _f(nt, 'MULTIPLY', _f(nt, 'PINGPONG', across, 0.00155), 1 / 0.00155)                                # 0-1-0 from ring to ring
    fibre = _noise(nt, 760, (1, 1, 0.020), 3.0); big = _noise(nt, 30, (1, 1, 0.22), 3.0, 0.8, 5.0); smoke = remap(nt, _noise(nt, 17, (1, 1, 0.30), 3.0, 1.2, 12.0), 0.50, 0.68)
    tone = _f(nt, 'ADD', _f(nt, 'MULTIPLY', ring, 0.13), _f(nt, 'ADD', _f(nt, 'MULTIPLY', big, 0.72), _f(nt, 'MULTIPLY', fibre, 0.30)))
    col = _ramp(nt, tone, [(0.36, (0.040, 0.0140, 0.0070)), (0.50, (0.084, 0.0300, 0.0130)), (0.64, (0.142, 0.0530, 0.0210)), (0.80, (0.215, 0.0890, 0.0350))])
    col = mix(nt, col, (0.036, 0.0130, 0.0070, 1), math2(nt, 'MULTIPLY', smoke, 0.55))                                        # smoky streaks of the heartwood
    line = remap(nt, ring, 0.30, 0.02); keep = remap(nt, _noise(nt, 36, (1, 1, 0.20), 2.0, 0.0, 21.0), 0.38, 0.62, 0.12, 0.62); col = mix(nt, col, (0.030, 0.0105, 0.0058, 1), math2(nt, 'MULTIPLY', line, keep))      # the dark late wood, stronger in some places than others
    pore = remap(nt, _noise(nt, 980, (1, 1, 0.030), 0.0, 0.0, 5.0), 0.33, 0.20); col = mix(nt, col, (0.022, 0.0085, 0.0050, 1), math2(nt, 'MULTIPLY', pore, 0.5))
    col = mix(nt, col, (0.30, 0.135, 0.055, 1), math2(nt, 'MULTIPLY', edges(nt, 0.0014, 0.02, 0.08), 0.42))                    # edges handled paler
    high = _f(nt, 'MULTIPLY', pore, -0.000035)
    for d in decals:
        k = decal(nt, *d); high = _f(nt, 'ADD', high, _f(nt, 'MULTIPLY', k, -0.0004)); col = mix(nt, col, (0.024, 0.0095, 0.0055, 1), math2(nt, 'MULTIPLY', k, 0.85))
    col = mix(nt, col, (0.026, 0.0100, 0.0055, 1), math2(nt, 'MULTIPLY', corners(nt, 0.0035), 0.5))
    CHAN[name] = (nt, col, 0.0, remap(nt, fibre, 0.3, 0.7, 0.40, 0.32)); HEIGHT[name] = high
def hemp(name):
    """Three-strand hemp line. rope() stores (metres along, angle round) on the mesh, so the strands follow every bend."""
    nt = _new(name); at = N(nt, "ShaderNodeAttribute", attribute_name="rope"); q = N(nt, "ShaderNodeSeparateXYZ"); nt.links.new(at.outputs["Vector"], q.inputs[0])
    l, a = q.outputs[0], q.outputs[1]
    turn = _f(nt, 'ADD', _f(nt, 'MULTIPLY', a, 3 / (2 * math.pi)), _f(nt, 'MULTIPLY', l, 3 / 0.0190))            # counts strands
    dome = _f(nt, 'SINE', _f(nt, 'MULTIPLY', _f(nt, 'FRACT', turn), math.pi))                                   # 0 in the groove, 1 on a strand's back
    v = N(nt, "ShaderNodeCombineXYZ"); put(nt, _f(nt, 'MULTIPLY', turn, 9.0), v.inputs[0]); put(nt, _f(nt, 'MULTIPLY', _f(nt, 'SUBTRACT', l, _f(nt, 'MULTIPLY', a, 0.0012)), 150.0), v.inputs[1])
    yarn = N(nt, "ShaderNodeTexNoise", Scale=1.0, Detail=2.0); nt.links.new(v.outputs[0], yarn.inputs["Vector"]); yarn = yarn.outputs[0]
    col = _ramp(nt, yarn, [(0.30, (0.270, 0.165, 0.074)), (0.50, (0.430, 0.292, 0.142)), (0.70, (0.590, 0.440, 0.245))])
    col = mix(nt, col, (0.105, 0.056, 0.024, 1), remap(nt, dome, 0.52, 0.10, 0.0, 0.85))
    col = mix(nt, col, (0.120, 0.066, 0.030, 1), math2(nt, 'MULTIPLY', corners(nt, 0.0030), 0.45))
    CHAN[name] = (nt, col, 0.0, 0.86); HEIGHT[name] = _f(nt, 'ADD', _f(nt, 'MULTIPLY', remap(nt, dome, 0.0, 0.95), 0.00050), _f(nt, 'MULTIPLY', yarn, 0.00018))
def materials():
    BR = [(0.30, (0.500, 0.300, 0.095)), (0.50, (0.640, 0.410, 0.145)), (0.70, (0.740, 0.510, 0.205))]            # yellow gunmetal, kept polished
    brass = dict(worn=(0.95, 0.76, 0.40), wear=0.55, scale=30, detail=3.0, grime=0.38, smudge=0.03, age=0.45, scratch=0.22, dirt=(0.050, 0.030, 0.010))
    metal("Brass", BR, 0.23, **brass)
    metal("BrassL", BR, 0.24, decals=[("harpoon_whale", 'x', (-0.002, 0.079), (0.092, 0.062))], ink=0.90, **brass)
    BL = [(0.34, (0.017, 0.024, 0.042)), (0.66, (0.029, 0.039, 0.066))]                                             # a deep rust blue
    blue = dict(worn=(0.30, 0.33, 0.38), wear=0.40, scale=26, detail=2.0, grime=0.35, smudge=0.0, age=0.20, scratch=0.18)
    metal("Barrel", BL, 0.24, decals=[("harpoon_barrel", 'y', (0.0722, 0.0), (0.0620, 0.0050), True)], ink=0.0, inlay=(0.700, 0.500, 0.215), **blue)      # lettering let in with gold
    metal("Blue", BL, 0.26, **blue)
    ST = [(0.32, (0.205, 0.205, 0.208)), (0.68, (0.310, 0.308, 0.306))]
    steel = dict(worn=(0.62, 0.62, 0.61), wear=0.55, scale=44, detail=3.0, grime=0.42, smudge=0.03, age=0.45, scratch=0.25, dirt=(0.020, 0.017, 0.015))
    metal("Steel", ST, 0.27, **steel)
    metal("Lock", ST, 0.27, decals=[("harpoon_lock", 'x', (-0.002, 0.068), (0.092, 0.040)), ("harpoon_maker", 'x', (0.0130, 0.0622), (0.0230, 0.00575), True)], ink=0.92, **steel)
    metal("Forged", [(0.34, (0.092, 0.094, 0.099)), (0.66, (0.150, 0.151, 0.156))], 0.36, worn=(0.55, 0.55, 0.545), wear=0.85, scale=70, warp=0.5, detail=3.0, grime=0.35, smudge=0.0, age=0.6, scratch=0.2)      # the harpoon: hammered iron, bright on its edges
    stockwood("Wood", [("harpoon_anchor", 'x', (-0.178, 0.049), (0.0300, 0.0375))]); stockwood("Fore"); hemp("Rope")
    plain("Twine", (0.060, 0.032, 0.017), 0.0, 0.75, 0.6); plain("Bore", (0.010, 0.010, 0.012), 0.0, 0.7)

# ============ Rope ============
def rope(pts, r, ref, sides=9, closed=False, mat="Rope"):
    """A line laid through points (item space). ref: the way its texture seam faces, one direction per point or one for all."""
    p = [Vector(q) for q in pts]; n = len(p); bm = bmesh.new(); rings, along = [], [0.0]
    for i in range(1, n + closed): along.append(along[-1] + (p[i % n] - p[i - 1]).length)
    for i in range(n):
        d = (p[(i + 1) % n if closed else min(i + 1, n - 1)] - p[i - 1 if closed else max(i - 1, 0)]).normalized()
        u = Vector(ref[i] if isinstance(ref, list) else ref); u = (u - d * u.dot(d)).normalized(); v = d.cross(u)
        rings.append([bm.verts.new(P(*(p[i] + (u * math.cos(a) + v * math.sin(a)) * r))) for a in [k * 2 * math.pi / sides for k in range(sides)]])
    lay = bm.loops.layers.float_vector.new("rope"); chunk = 0; start = 0.0
    for i in range(n - 1 + closed):
        if along[i] - start > 0.10: chunk += 1; start = along[i]
        a, b = rings[i], rings[(i + 1) % n]
        for k in range(sides):
            j = (k + 1) % sides; f = bm.faces.new([a[k], a[j], b[j], b[k]])
            for l, (s, t) in zip(f.loops, ((i, k), (i, k + 1), (i + 1, k + 1), (i + 1, k))): l[lay] = (along[s], t * 2 * math.pi / sides, chunk + 1)
    if not closed:
        for ring in (rings[0], rings[-1]):
            f = bm.faces.new(ring)
            for l in f.loops: l[lay] = (0, 0, 0)          # 0 = an end: laid out like any other face
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new("part"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("part", me); bpy.context.scene.collection.objects.link(o); me.materials.append(MATS[mat]); return o
def lay_ropes(objs, size, r=0.003):
    """The rope's share of the texture: straight strips, not the shreds an automatic unwrap makes of a coil."""
    area = [0.0, 0.0]
    for o in objs:
        uv = o.data.uv_layers.active.data
        for f in o.data.polygons:
            if o.data.materials[f.material_index].name in ("Wood", "Fore"):
                q = [uv[l].uv for l in f.loop_indices]; area[0] += abs(sum(q[i - 1].cross(q[i]) for i in range(len(q)))) / 2; area[1] += f.area
    k = math.sqrt(area[0] / area[1]) * 1.25; found = 0
    for m, o in enumerate(objs):
        if "rope" not in o.data.attributes: continue
        uv, at = o.data.uv_layers.active.data, o.data.attributes["rope"].data; low = {}
        # Joined parts each count their pieces from 1, so go face by face: a strip = a run of neighbours with one number.
        run, last = 0, None
        for f in o.data.polygons:
            v = [at[l].vector for l in f.loop_indices]
            if v[0][2] == 0: continue
            if last is None or v[0][2] != last[0] or min(q[0] for q in v) < last[1] - 0.02: run += 1; low[run] = min(q[0] for q in v)
            last = (v[0][2], min(q[0] for q in v)); found += 1
            for l, q in zip(f.loop_indices, v): uv[l].uv = ((q[0] - low[run]) * k + m * 2.0, 3.0 + run * 0.5 + q[1] * r * k)
    print("ROPE FACES", found)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(margin_method='FRACTION', margin=8 / size, rotate=True, rotate_method='CARDINAL'); bpy.ops.object.mode_set(mode='OBJECT')

# ============ Shapes ============
octagon = lambda flat: flat / math.cos(math.pi / 8)
def harpoon(back):
    """The harpoon, everything moved back by `back` metres along z."""
    z = lambda v: v - back; at = lambda prof: [(z(d), r) for d, r in prof]
    parts = [
        turned(at([(0.1250, 0.0105), (0.1265, 0.0124), (0.1480, 0.0124), (0.1540, 0.0085), (M + 0.0760, 0.0085)]), "Forged", 0, BY, 20),           # shank, with the knob that fills the bore
        turned(at([(M - 0.0120, 0.0128), (M + 0.0002, 0.0128), (M + 0.0002, 0.0160), (M + 0.0010, 0.0168), (M + 0.0040, 0.0168), (M + 0.0050, 0.0158), (M + 0.0080, 0.0112), (M + 0.0090, 0.0084)]), "Brass", 0, BY, 28),    # brass collar resting on the muzzle
        turned(at([(M + 0.0180, 0.0084), (M + 0.0190, 0.0112), (M + 0.0200, 0.0120), (M + 0.0330, 0.0120), (M + 0.0340, 0.0112), (M + 0.0350, 0.0084)]), "Forged", 0, BY, 24),       # the ring's own collar
        prism([(z(M + 0.0215), 0.0700), (z(M + 0.0215), 0.0660), (z(M + 0.0235), 0.0636), (z(M + 0.0295), 0.0636), (z(M + 0.0315), 0.0660), (z(M + 0.0315), 0.0700)], 0.0046, "Forged", 0.0006),
        bar([(0, 0.0590 + 0.0085 * math.sin(k * math.pi / 8), z(M + 0.0265) + 0.0085 * math.cos(k * math.pi / 8)) for k in range(16)], 0.0017, "Forged", 2, closed=True),
    ]
    # The head: a forged spear point with two swept barbs, every face flat and every edge crisp.
    bm = bmesh.new(); V = lambda x, y, d: bm.verts.new(P(x, BY + y, z(M + d)))
    T = V(0, 0, 0.150); S, B, Nn = [[V(0, s * y, d) for s in (1, -1)] for y, d in ((0.0175, 0.100), (0.0285, 0.052), (0.0112, 0.0755))]
    R1, R0 = [[V(t * x, 0, d) for t in (1, -1)] for x, d in ((0.0105, 0.100), (0.0100, 0.0720))]; Mb = [[V(t * 0.0046, s * 0.0182, 0.0790) for t in (1, -1)] for s in (1, -1)]
    for s in (0, 1):
        for t in (0, 1):
            m, r1, r0 = Mb[s][t], R1[t], R0[t]
            for f in ((T, S[s], r1), (S[s], B[s], m), (B[s], Nn[s], m), (S[s], m, r1), (m, r0, r1), (m, Nn[s], r0)): bm.faces.new(f)
    bm.faces.new((Nn[0], R0[0], Nn[1], R0[1])); parts.append(finish(bm, "Forged", 0.0005, 2, 12))
    return parts

def build():
    bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.device = 'CPU'     # never the graphics card: the laptop overheats
    materials()
    BLOCK = [(0.0420, 0.0495), (0.0420, 0.1075), (0.0100, 0.1075), (-0.0115, 0.1038), (-0.0300, 0.0942), (-0.0460, 0.0815), (-0.0460, 0.0495)]
    SIDE = [(-0.0430, 0.0520), (-0.0430, 0.0810), (-0.0290, 0.0920), (-0.0110, 0.1015), (0.0100, 0.1050), (0.0400, 0.1050), (0.0400, 0.0520)]            # as in engrave_harpoon.py
    LOCK = [tuple(p) for p in smooth([(-0.0400, 0.0620), (-0.0370, 0.0705), (-0.0260, 0.0770), (-0.0080, 0.0810), (0.0120, 0.0800), (0.0260, 0.0765), (0.0360, 0.0700), (0.0380, 0.0620), (0.0340, 0.0564), (0.0140, 0.0544), (-0.0120, 0.0542), (-0.0320, 0.0556), (-0.0396, 0.0610)], 3)][:-1]
    frame = [
        # Stock and grip in one flowing piece, its slices fanning round the fist.
        stock([(0.0260, 0.0600, 0.0225, 0.0420, 0.0186, 3.0), (0.0160, 0.0640, 0.0200, 0.0200, 0.0182, 2.5), (0.0020, 0.0680, 0.0185, -0.0080, 0.0180, 2.3), (-0.0110, 0.0715, 0.0150, -0.0340, 0.0178, 2.3),
               (-0.0210, 0.0745, 0.0040, -0.0510, 0.0176, 2.3), (-0.0300, 0.0765, -0.0130, -0.0525, 0.0176, 2.3), (-0.0380, 0.0778, -0.0235, -0.0400, 0.0178, 2.3), (-0.0450, 0.0785, -0.0255, -0.0190, 0.0180, 2.3), (-0.0520, 0.0787, -0.0290, 0.0010, 0.0182, 2.3),
               (-0.0600, 0.0785, -0.0370, 0.0170, 0.0184, 2.3), (-0.0710, 0.0782, -0.0510, 0.0270, 0.0186, 2.3), (-0.0880, 0.0784, -0.0750, 0.0300, 0.0190, 2.3), (-0.1100, 0.0815, -0.1020, 0.0265, 0.0198, 2.3), (-0.1350, 0.0872, -0.1300, 0.0205, 0.0206, 2.3),
               (-0.1650, 0.0905, -0.1610, 0.0140, 0.0212, 2.3), (-0.2050, 0.0912, -0.2030, 0.0062, 0.0217, 2.3), (-0.2500, 0.0912, -0.2500, -0.0020, 0.0220, 2.3)], "Wood"),
        along_z([(-0.2490, 0.0446, 0.0474, 0.0225), (-0.2500, 0.0446, 0.0480, 0.0231), (-0.2555, 0.0446, 0.0480, 0.0231), (-0.2575, 0.0446, 0.0466, 0.0218)], "Brass", 40, 2.3),            # butt plate
        along_y([(-0.0425, -0.0040, 0.0176, 0.0142), (-0.0435, -0.0040, 0.0184, 0.0150), (-0.0545, -0.0035, 0.0180, 0.0146), (-0.0565, -0.0035, 0.0162, 0.0128)], "Brass", 32, 2.2),            # cap under the grip
        along_y([(-0.0560, -0.0020, 0.0036, 0.0036), (-0.0574, -0.0020, 0.0036, 0.0036), (-0.0580, -0.0020, 0.0026, 0.0026)], "Steel", 16, 2.0),
        bar([(0, -0.0580, -0.0044), (0, -0.0580, 0.0004)], 0.0004, "Bore", 1, smooth=False),
        prism(BLOCK, 0.0420, "Brass", 0.0026, segs=3),
        prism(SIDE, 0.0022, "BrassL", 0.0007, x=-0.0216),
        prism(LOCK, 0.0032, "Lock", 0.0008, x=0.0218),
        prism([(-0.0300, 0.0820), (-0.0450, 0.0808), (-0.0600, 0.0804), (-0.0750, 0.0799), (-0.0880, 0.0802), (-0.0930, 0.0796), (-0.0880, 0.0760), (-0.0600, 0.0750), (-0.0300, 0.0750)], 0.0115, "Brass", 0.0008),      # tang along the top of the wrist
        # Fore-end, its nose cap.
        along_z(smooth([(0.0424, 0.0655, 0.0195, 0.0262), (0.0700, 0.0650, 0.0225, 0.0286), (0.1100, 0.0640, 0.0272, 0.0284), (0.1600, 0.0632, 0.0300, 0.0272), (0.2050, 0.0645, 0.0270, 0.0268), (0.2380, 0.0668, 0.0215, 0.0264)], 3), "Fore", 32, 2.4),
        along_z([(0.2370, 0.0668, 0.0216, 0.0266), (0.2380, 0.0668, 0.0222, 0.0272), (0.2470, 0.0675, 0.0212, 0.0268), (0.2490, 0.0680, 0.0196, 0.0252)], "Brass", 32, 2.4),
        # Barrel: eight-sided breech, a turned ring, a round tube, a swelled muzzle.
        turned([(0.0400, octagon(0.0258)), (0.0408, octagon(0.0266)), (0.1060, octagon(0.0266)), (0.1068, octagon(0.0258))], "Barrel", 0, BY, 8, phase=math.pi / 8),
        turned([(0.1050, 0.0262), (0.1075, 0.0290), (0.1095, 0.0296), (0.1115, 0.0296), (0.1135, 0.0288), (0.1150, 0.0262)], "Brass", 0, BY, 40),
        # Guard: a flat strap from the fore-end to the front of the grip.
        limb([(0, 0.0500, 0.0700, 0.0018, 0.0062), (0, 0.0400, 0.0712, 0.0014, 0.0056), (0, 0.0270, 0.0680, 0.0013, 0.0054), (0, 0.0165, 0.0590, 0.0013, 0.0054), (0, 0.0128, 0.0460, 0.0013, 0.0054), (0, 0.0132, 0.0330, 0.0013, 0.0054), (0, 0.0118, 0.0248, 0.0014, 0.0053), (0, 0.0030, 0.0205, 0.0015, 0.0050), (0, -0.0080, 0.0190, 0.0013, 0.0046), (0, -0.0170, 0.0178, 0.0010, 0.0034)], "Brass", 14, 3.4, 4),
        prism([(-0.0100, 0.0470), (-0.0100, 0.0500), (0.0600, 0.0500), (0.0600, 0.0440), (0.0420, 0.0440), (0.0400, 0.0470)], 0.0160, "Brass", 0.0006),                                   # plate the trigger comes through
        prism([(0.0310, 0.0474), (0.0310, 0.0464), (0.0410, 0.0464), (0.0410, 0.0474)], 0.0062, "Bore", 0),
        # Percussion lock: a drum in the breech, its nipple, the copper-coloured cap.
        turned([(0.0150, 0.0074), (0.0335, 0.0074), (0.0345, 0.0062)], "Steel", y=0.0845, at=0.0500, axis='x', seg=24),
        turned([(0.0450, 0.0046), (0.0405, 0.0046), (0.0400, 0.0030), (0.0345, 0.0028)], "Steel", 0.0285, 0.0845, 18),
        turned([(0.0385, 0.0037), (0.0380, 0.0035), (0.0330, 0.0033), (0.0326, 0.0028)], "Brass", 0.0285, 0.0845, 18),
        slot(0.0345, 0.0845, 0.0500, 0.0048, 35, 0.0005),
        # Sights.
        prism([(0.1240, 0.1030), (0.1240, 0.1062), (0.1460, 0.1062), (0.1500, 0.1030)], 0.0100, "Blue", 0.0006),
        loft([[P(x, y, z) for x, y in ((-0.0062, 0.1055), (0.0062, 0.1055), (0.0062, 0.1120), (0.0050, 0.1132), (0.0026, 0.1132), (0.0, 0.1098), (-0.0026, 0.1132), (-0.0050, 0.1132), (-0.0062, 0.1120))] for z in (0.1270, 0.1296)], "Blue", 0.0003),
        prism([(0.3540, 0.1020), (0.3540, 0.1040), (0.3580, 0.1108), (0.3625, 0.1108), (0.3640, 0.1040), (0.3640, 0.1020)], 0.0026, "Blue", 0.0004),
        turned([(0.3570, 0.0006), (0.3576, 0.0020), (0.3622, 0.0020), (0.3628, 0.0008)], "Brass", 0, 0.1114, 14),
        # What the reel hangs from: a brass collar and two arms down to its axle.
        turned([(RZ - 0.0095, 0.0286), (RZ - 0.0088, 0.0295), (RZ + 0.0088, 0.0295), (RZ + 0.0095, 0.0286)], "Brass", 0, BY, 40),
    ]
    tube = turned([(0.1100, 0.0250), (0.1300, 0.0248), (0.3650, 0.0232), (0.3690, 0.0238), (0.3710, 0.0268), (0.3730, 0.0272), (0.3920, 0.0272), (0.3942, 0.0262), (M, 0.0246), (M, 0.0160), (M - 0.0014, 0.0150)], "Blue", 0, BY, 40)
    apply(tube); cut(tube, [turned([(0.1180, 0.0134), (M + 0.02, 0.0134)], "Bore", 0, BY, 28)]); frame.append(tube)
    arm = lambda: [(RZ + a, b) for a, b in [(-0.0078, 0.0850), (-0.0060, 0.0880), (0.0060, 0.0880), (0.0078, 0.0850), (0.0070, 0.0660), (0.0050, 0.0520), (0.0046, 0.0320)]] + [(RZ + 0.0098 * math.cos(a), RY + 0.0098 * math.sin(a)) for a in [math.radians(62 - k * 304 / 18) for k in range(19)]] + [(RZ - 0.0046, 0.0320), (RZ - 0.0050, 0.0520), (RZ - 0.0070, 0.0660)]
    for side in (1, -1):
        frame.append(prism(arm(), 0.0036, "Brass", 0.0007, x=side * 0.0308)); frame += screw(side, 0.0325, 0.0790, RZ, 0.0042, "Steel", 35 if side > 0 else 80)
        for y, z, r, t in ((0.0668, 0.2430, 0.0022, 20), (0.0600, 0.1600, 0.0036, 60)): frame += screw(side, 0.0267 if z > 0.2 else 0.0268, y, z, r, "Steel", t)
        if side < 0: frame.append(turned([(-0.0320, 0.0058), (-0.0350, 0.0058), (-0.0358, 0.0048)], "Steel", y=RY, at=RZ, axis='x', seg=6))         # the axle's nut
    for y, z, r, t in ((0.0635, 0.0295, 0.0030, 25), (0.0630, -0.0325, 0.0030, 120)): frame += screw(1, 0.0233, y, z, r, "Blue", t)
    for y, z, r, t in ((0.0800, -0.0830, 0.0028, 0), (0.0805, -0.0590, 0.0028, 0)):                                                       # screws down through the tang
        frame += [along_y([(y - 0.003, z, r, r), (y + 0.0004, z, r, r), (y + 0.0008, z, r * 0.75, r * 0.75)], "Steel", 18, 2.0), bar([(-r * 0.7, y + 0.0008, z), (r * 0.7, y + 0.0008, z)], 0.0004, "Bore", 1, smooth=False)]
    for y in (0.0800, 0.0090): frame += [turned([(-0.2560, 0.0040), (-0.2579, 0.0040), (-0.2585, 0.0030)], "Steel", 0, y, 18), bar([(-0.0028, y, -0.2585), (0.0028, y, -0.2585)], 0.0005, "Bore", 1, smooth=False)]
    # The fore-end, its cap and the reel's collar are solid shapes round the barrel: clear the harpoon's way through them.
    for i, o in enumerate(frame):
        c = [o.matrix_world @ v.co for v in o.data.vertices]; z0, z1 = min(-v.y for v in c), max(-v.y for v in c)
        if o is not tube and z1 > 0.13 and min(v.z for v in c) < BY - 0.008 and max(v.z for v in c) > BY + 0.008 and max(abs(v.x) for v in c) > 0.02 and min(v.x for v in c) < -0.01 < 0.01 < max(v.x for v in c):
            apply(o); cut(o, [turned([(0.1180, 0.0180), (M, 0.0180)], "Bore", 0, BY, 28)])
    group("Frame", frame)

    # ---- What moves ----
    X, y, z = HAMMER
    group("Hammer", [
        turned([(0.0238, 0.0092), (0.0325, 0.0092), (0.0333, 0.0082)], "Steel", y=y, at=z, axis='x', seg=28),
        turned([(0.0320, 0.0050), (0.0342, 0.0050), (0.0348, 0.0040)], "Blue", y=y, at=z, axis='x', seg=20), slot(0.0347, y, z, 0.0037, 40),
        limb([(X, 0.0680, -0.0070, 0.0082, 0.0040), (X, 0.0780, -0.0112, 0.0066, 0.0040), (X, 0.0875, -0.0098, 0.0056, 0.0040), (X, 0.0940, -0.0018, 0.0054, 0.0042), (X, 0.0938, 0.0090, 0.0056, 0.0046), (X, 0.0895, 0.0185, 0.0058, 0.0050), (X, 0.0858, 0.0258, 0.0056, 0.0052), (X, 0.0845, 0.0318, 0.0054, 0.0050)], "Steel", 16, 2.8),
        limb([(X, 0.0915, -0.0010, 0.0046, 0.0038), (X, 0.1000, -0.0036, 0.0036, 0.0036), (X, 0.1075, -0.0100, 0.0029, 0.0042), (X, 0.1110, -0.0185, 0.0025, 0.0052), (X, 0.1140, -0.0255, 0.0023, 0.0055), (X, 0.1185, -0.0290, 0.0017, 0.0046)], "Steel", 14, 2.8),
        turned([(0.0300, 0.0038), (0.0321, 0.0038)], "Bore", X, 0.0845, 16),                          # hollow of its nose, that shuts over the cap
    ] + [bar([(X - 0.0042, 0.1131 + k * 0.00068, -0.0170 - k * 0.0019), (X + 0.0042, 0.1131 + k * 0.00068, -0.0170 - k * 0.0019)], 0.00045, "Bore", 1, smooth=False) for k in range(5)], HAMMER)
    group("Trigger", [limb([(0, 0.0540, 0.0360, 0.0042, 0.0026), (0, 0.0430, 0.0358, 0.0030, 0.0027), (0, 0.0335, 0.0345, 0.0022, 0.0030), (0, 0.0255, 0.0362, 0.0018, 0.0031), (0, 0.0200, 0.0402, 0.0012, 0.0026)], "Steel", 14)], TRIGGER)
    R, wound, inward = 0.0235, [], []                                                # one layer of line, end to end across the drum
    TURNS, STEP = 7, 24
    for i in range(TURNS * STEP + 1):
        t = i / STEP; a = math.radians(-90) + t * 2 * math.pi; rr = R - 0.0046 * max(0.0, 1 - min(t, TURNS - t) * 8)
        wound.append((-0.0179 + 0.0358 * t / TURNS, RY + rr * math.sin(a), RZ + rr * math.cos(a))); inward.append((0, -math.sin(a), -math.cos(a)))
    reel = [rope(wound, 0.0030, inward), turned([(-0.0230, 0.0212), (0.0230, 0.0212)], "Fore", y=RY, at=RZ, axis='x', seg=26),
            turned([(-0.0330, 0.0044), (0.0400, 0.0044), (0.0408, 0.0034)], "Steel", y=RY, at=RZ, axis='x', seg=18)]
    for side in (1, -1):
        reel += [turned([(side * 0.0214, 0.0322), (side * 0.0220, 0.0332), (side * 0.0236, 0.0332), (side * 0.0240, 0.0326)], "Brass", y=RY, at=RZ, axis='x', seg=40),
                 turned([(side * 0.0238, 0.0326), (side * 0.0243, 0.0332), (side * 0.0272, 0.0332), (side * 0.0280, 0.0322), (side * 0.0280, 0.0140), (side * 0.0272, 0.0130)], "Fore", y=RY, at=RZ, axis='x', seg=40),
                 turned([(side * 0.0260, 0.0110), (side * 0.0284, 0.0110), (side * 0.0287, 0.0100)], "Brass", y=RY, at=RZ, axis='x', seg=28)]
        for k in range(6):
            a = k * math.pi / 3 + 0.3; reel.append(turned([(side * 0.0270, 0.0019), (side * 0.0284, 0.0019), (side * 0.0287, 0.0012)], "Brass", y=RY + 0.0235 * math.sin(a), at=RZ + 0.0235 * math.cos(a), axis='x', seg=12))
    H = (RY - 0.0170, RZ - 0.0150)                                                    # the crank's knob (y, z)
    a = math.atan2(H[0] - RY, H[1] - RZ); long = math.hypot(H[0] - RY, H[1] - RZ); at = lambda u, v: (RZ + u * math.cos(a) - v * math.sin(a), RY + u * math.sin(a) + v * math.cos(a))
    crank = [at(0.0075 * math.cos(t), 0.0075 * math.sin(t)) for t in [math.radians(60 + k * 240 / 12) for k in range(13)]] + [at(0.011, -0.0034), at(long - 0.008, -0.0030)] + [at(long + 0.0052 * math.cos(t), 0.0052 * math.sin(t)) for t in [math.radians(-125 + k * 250 / 12) for k in range(13)]] + [at(long - 0.008, 0.0030), at(0.011, 0.0034)]
    reel += [prism(crank, 0.0034, "Steel", 0.0006, x=0.0378), turned([(0.0360, 0.0028), (0.0600, 0.0028)], "Steel", y=H[0], at=H[1], axis='x', seg=12),
             turned([(0.0398, 0.0040), (0.0404, 0.0052), (0.0450, 0.0070), (0.0520, 0.0076), (0.0575, 0.0062), (0.0592, 0.0044)], "Fore", y=H[0], at=H[1], axis='x', seg=24), turned([(0.0585, 0.0040), (0.0604, 0.0040), (0.0610, 0.0030)], "Brass", y=H[0], at=H[1], axis='x', seg=16)]
    group("Reel", reel, (0, RY, RZ))
    group("Harpoon", harpoon(0.0), (0, BY, PIVOT))
    # The line: a last turn over the others, off the front of the reel, up to an eye spliced through the harpoon's ring.
    top, OFF = [], math.radians(-62)
    for i in range(35):
        t = i / 34; a = OFF - (1 - t) * math.radians(395); rr = R + 0.0053 - 0.0056 * max(0.0, 1 - t * 9)
        top.append((-0.0075 + 0.0075 * t, RY + rr * math.sin(a), RZ + rr * math.cos(a)))
    ring_in, base = Vector((0, 0.0553, M + 0.0254)), Vector((0, 0.0385, M + 0.0150)); d = (base - ring_in).normalized()       # the eye passes over the ring's lower wire
    free = [tuple(v) for v in smooth([top[-1], (0, 0.0035, RZ + 0.0410), (0, 0.0145, RZ + 0.0720), (0, 0.0245, M + 0.0010), tuple(base + d * 0.0075), tuple(base)], 6)]
    eye = []
    for k in range(18):
        t = k * 2 * math.pi / 18; m = (ring_in + base) / 2; h = (base - ring_in).length / 2; eye.append(tuple(m - d * h * math.cos(t) + Vector((0.0061 * math.sin(t), 0, 0))))
    whip = loft([[P(*(base + d * u + (Vector((1, 0, 0)) * math.cos(t) + d.cross(Vector((1, 0, 0))) * math.sin(t)) * r)) for t in [k * 2 * math.pi / 16 for k in range(16)]] for u, r in [(-0.0040, 0.0036)] + [(-0.0036 + j * 0.0006, 0.0044 if j % 2 else 0.0040) for j in range(21)] + [(0.0094, 0.0034)]], "Twine")
    group("Line", [rope(top + free[1:], 0.0030, [(0, -math.sin(OFF), -math.cos(OFF))] * 0 or (1, 0, 0)), rope(eye, 0.0025, tuple(Vector((1, 0, 0)).cross(d)), closed=True), whip], (0, RY, RZ))
    fly = group("Flying", harpoon(0.0), (0, BY, PIVOT)); fly.location = (0, 0, 0)

    for k, names in SETS.items():
        objs = [bpy.data.objects[n] for n in names]
        unwrap(objs, SIZES[k], {"BrassL": 1.9, "Lock": 2.2, "Barrel": 1.6, "Wood": 1.0, "Fore": 1.0, "Blue": 0.75, "Forged": 0.95} if k == "gun" else {})
        if k == "gun": lay_ropes(objs, SIZES[k])
        print(k, "TRIS", sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons), {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs})
    # The four pictures each material can paint, kept as named nodes so later stages can find them.
    for name, (nt, col, met, rough) in CHAN.items():
        for i, val in enumerate((col, met, rough)):
            em = N(nt, "ShaderNodeEmission"); em.name = f"CH{i}"
            if isinstance(val, bpy.types.NodeSocket): nt.links.new(val, em.inputs["Color"])
            else: em.inputs["Color"].default_value = (*val[:3], 1) if hasattr(val, "__len__") else (val, val, val, 1)
        bs = N(nt, "ShaderNodeBsdfPrincipled"); bs.name = "CH3"
        if name in HEIGHT: b = N(nt, "ShaderNodeBump", Strength=1.0, Distance=1.0); put(nt, HEIGHT[name], b.inputs["Height"]); nt.links.new(b.outputs[0], bs.inputs["Normal"])
        nt.links.new(nt.nodes["CH0"].outputs[0], next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL').inputs["Surface"])
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(work, "work.blend"))

def bake_pass(which, channel, seed):
    """One channel, a few samples a pixel. Passes with different seeds are averaged in finish()."""
    bpy.ops.wm.open_mainfile(filepath=os.path.join(work, "work.blend")); s = bpy.context.scene; s.cycles.device = 'CPU'; s.cycles.use_adaptive_sampling = False
    s.cycles.seed, s.render.bake.margin = seed * 977 + 13, 3; s.cycles.samples = int(os.environ.get("LW_SAMPLES", "6")); size = SIZES[which]
    objs = [bpy.data.objects[n] for n in SETS[which]]
    for o in bpy.data.objects: o.hide_render = o not in objs
    img = bpy.data.images.new("pass", size, size, float_buffer=True); img.colorspace_settings.name = 'Non-Color'
    for m in {m.name: m for o in objs for m in o.data.materials}.values():
        nt = m.node_tree; nt.links.new(nt.nodes[f"CH{channel}"].outputs[0], next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL').inputs["Surface"])
        t = N(nt, "ShaderNodeTexImage"); t.image = img; nt.nodes.active = t
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if channel == 3: bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
    else: bpy.ops.object.bake(type='EMIT')
    a = np.empty(size * size * 4, np.float32); img.pixels.foreach_get(a); a = a.reshape(-1, 4)[:, :3 if channel in (0, 3) else 1]
    np.save(os.path.join(work, f"{which}_{size}_{channel}_{seed}.npy"), a.astype(np.float16)); print("PASS", which, channel, seed)

def join_passes(which):
    size, name = SIZES[which], SKIN[which]; got = {}
    for c in range(4):
        files = glob.glob(os.path.join(work, f"{which}_{size}_{c}_*.npy")); total = None
        for f in files: a = np.load(f).astype(np.float32); total = a if total is None else total + a
        got[c] = total / len(files); print(name, "channel", c, "passes", len(files))
    def save(rgba, f, srgb):
        img = bpy.data.images.new(f"{name}_{f}", size, size, alpha=rgba.shape[1] == 4 and f == "MetallicSmoothness"); img.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
        if f == "MetallicSmoothness": img.alpha_mode = 'CHANNEL_PACKED'
        img.pixels.foreach_set(rgba.astype(np.float32).ravel()); img.filepath_raw = os.path.join(out, f"{name}_{f}.png"); img.file_format = 'PNG'; img.save(); img.pack(); return img
    one = np.ones((size * size, 1), np.float32); c = np.clip(got[0], 0, 1)
    base = save(np.hstack([np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-6) ** (1 / 2.4) - 0.055), one]), "BaseColor", True)       # painted in light, stored as a screen colour
    ms = save(np.hstack([got[1]] * 3 + [1 - np.clip(got[2], 0, 1)]), "MetallicSmoothness", False); depth = save(np.hstack([got[3], one]), "Normal", False)
    m = bpy.data.materials.new(name + "_Mat"); m.use_nodes = True; nt = m.node_tree; bs = nt.nodes["Principled BSDF"]
    t = N(nt, "ShaderNodeTexImage"); t.image = base; nt.links.new(t.outputs[0], bs.inputs["Base Color"])
    t = N(nt, "ShaderNodeTexImage"); t.image = ms; nt.links.new(t.outputs[0], bs.inputs["Metallic"]); nt.links.new(_f(nt, 'SUBTRACT', 1.0, t.outputs[1]), bs.inputs["Roughness"])
    t = N(nt, "ShaderNodeTexImage"); t.image = depth; k = N(nt, "ShaderNodeNormalMap"); nt.links.new(t.outputs[0], k.inputs["Color"]); nt.links.new(k.outputs[0], bs.inputs["Normal"])
    for o in [bpy.data.objects[n] for n in SETS[which]]:
        o.hide_render = False; o.data.materials.clear(); o.data.materials.append(m); o.data.polygons.foreach_set("material_index", [0] * len(o.data.polygons))
        if "rope" in o.data.attributes: o.data.attributes.remove(o.data.attributes["rope"])

def finish_up():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(work, "work.blend")); s = bpy.context.scene; s.cycles.device = 'CPU'; D = bpy.data.objects
    for k in SETS: join_passes(k)
    export([D[n] for n in SETS["gun"]], os.path.join(out, "HarpoonGun.fbx")); export([D["Flying"]], os.path.join(out, "HarpoonGunBullet.fbx"))
    for m in [m for m in bpy.data.materials if not m.name.endswith("_Mat")]: bpy.data.materials.remove(m)
    D["Flying"].location = P(0, -0.09, 0.30)                    # laid under the gun to look at

    # ---- The show, at the game's own speed (60 frames = 1 second): a shot that misses, and the line wound back in ----
    SHOT, OUT, BACK = 0.5, 0.40, 1.5                            # fires; how long it flies here; starts back
    HOME = BACK + 0.55; F = lambda t: 1 + 60 * t
    s.render.fps = 60; s.sync_mode = 'FRAME_DROP'; s.frame_start, s.frame_end = 1, round(F(HOME + 1.0))
    def key(o, times):
        for t, deg in times: o.rotation_euler[0] = math.radians(deg + 90); o.keyframe_insert("rotation_euler", index=0, frame=F(t))
    key(D["Hammer"], [(0, -38), (SHOT, -38), (SHOT + 0.03, 0), (HOME + 0.25, 0), (HOME + 0.41, -38)])
    key(D["Trigger"], [(0, 0), (SHOT - 0.03, 0), (SHOT, 14), (SHOT + 0.06, 14), (SHOT + 0.16, 0)])
    key(D["Reel"], [(0, 0), (SHOT, 0), (SHOT + OUT, 1440), (BACK, 1440), (HOME, 0)])
    h, home = D["Harpoon"], D["Harpoon"].location.copy()
    for t, far in ((0, 0), (SHOT, 0), (SHOT + OUT, 16.0), (BACK, 16.0), (HOME, 0)): h.location = home + P(0, 0, far); h.keyframe_insert("location", frame=F(t))
    for layer in h.animation_data.action.layers if h.animation_data else []:
        for strip in layer.strips:
            for bag in strip.channelbags:
                for c in bag.fcurves:
                    for k in c.keyframe_points: k.interpolation = 'LINEAR'
    l = D["Line"]                                               # in the game a drawn rope takes over while it's out
    for t, hide in ((0, False), (SHOT, True), (HOME, False)): l.hide_render = l.hide_viewport = hide; l.keyframe_insert("hide_render", frame=F(t)); l.keyframe_insert("hide_viewport", frame=F(t))
    CUES = [
        (SHOT, "VFX", "Muzzle flash + a soft puff of black-powder smoke", "the shot", "missing (a gun's flash is only for bullets)"),
        (SHOT, "SFX", "Dull thump of the charge, the hammer's snap in front of it", "the shot", "in game: `harpoon_fire`"),
        (SHOT + 0.03, "SFX", "Line whipping off the reel, the reel whirring", "while it flies out", "missing"),
        (SHOT + OUT, "SFX", "Harpoon strikes wood, rock or flesh", "when it lands", "in game (the weapon's hit sound)"),
        (SHOT + OUT, "VFX", "Splash or chips where it lands", "when it lands", "missing for the harpoon"),
        (SHOT + OUT + 0.05, "SFX", "Rope snaps taut", "hooked or stuck", "missing"),
        (BACK, "SFX", "Reel winding in: quick ratchet clicks", "all the way back (and while you hold left mouse on a hooked one)", "missing"),
        (HOME, "SFX", "Harpoon knocks home in the muzzle", "ready again", "missing"),
        (HOME + 0.41, "SFX", "Hammer cocked", "just after", "missing"),
    ]
    U = 1.1
    INSPECT = [(0.05, "SFX", "Pulled out (cloth, a hand on wood)", "as it comes out", "missing"), (0.44, "SFX", "Hammer cocked", "0.44 s after it comes out", "missing"),
               (U + 0.05, "SFX", "Hands shift", "inspect starts", "missing"), (U + 1.70, "SFX", "Reel thumbed round against its spring: 3 ratchet clicks", "1.7 s in", "missing"),
               (U + 2.20, "SFX", "Reel springs back tight", "2.2 s in", "missing")]
    cue_sheet(os.path.join(os.path.dirname(blend), "HarpoonGun_cues.md"), "HarpoonGun", CUES, INSPECT,
              "Not on this timeline: letting a hooked one go (SFX, missing). **The pull-out and inspect are a proposal**: `WeaponShow.cs` has none for the Harpoon Gun yet. Both hands stay on it, and the muzzle never turns right.")
    studio(); outdoors()
    for l in bpy.data.objects:
        if l.type == 'LIGHT': l.data.energy *= 1.5; l.location += P(0, 0.1, 0.1)
    s.frame_set(1); shot_camera(); bpy.ops.wm.save_as_mainfile(filepath=blend); print("DONE")
def shot_camera():
    s = bpy.context.scene; c = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); s.collection.objects.link(c); c.location = P(1.3, 0.12, 0.14); c.data.clip_start = 0.005
    c.rotation_euler = (P(0, 0.03, 0.14) - c.location).to_track_quat('-Z', 'Y').to_euler(); s.camera = c

VIEWS = {   # name: (eye, looking at, lens, picture size)
    "side": ((1.45, 0.10, 0.145), (0, 0.028, 0.145), 58, (1600, 620)), "left": ((-1.45, 0.10, 0.145), (0, 0.028, 0.145), 58, (1600, 620)),
    "lock": ((0.32, 0.13, 0.03), (0.01, 0.055, 0.012), 62, (1300, 900)), "whale": ((-0.32, 0.12, 0.0), (-0.01, 0.055, 0.012), 62, (1300, 900)),
    "reel": ((0.30, 0.08, 0.46), (0, 0.030, 0.315), 62, (1300, 900)), "head": ((0.20, 0.13, 0.62), (0, 0.068, 0.445), 62, (1300, 900)),
    "top": ((-0.25, 1.45, 0.145), (0, 0.03, 0.145), 58, (1600, 620)), "under": ((0.35, -1.05, 0.145), (0, 0.03, 0.145), 45, (1500, 700)),
    "butt": ((0.30, 0.16, -0.42), (0, 0.045, -0.17), 55, (1300, 900)), "breech": ((-0.05, 0.30, -0.06), (0, 0.09, 0.055), 60, (1300, 900)),
    "eyes": ((-0.20, 0.14, -0.40), (-0.20, 0.14, 0.60), 0, (1600, 900)),    # the player's own view: ItemData's hand position, 60 degrees
    "forend": ((-0.26, -0.02, 0.33), (0, 0.045, 0.22), 60, (1300, 900)),
}
def look():
    bpy.ops.wm.open_mainfile(filepath=blend); s = bpy.context.scene; s.cycles.device = 'CPU'; s.render.engine = 'CYCLES'; bpy.data.objects["Flying"].hide_render = True; s.frame_set(1)
    for n in (STAGE[1].split(",") if len(STAGE) > 1 else VIEWS):
        eye, at, lens, res = VIEWS[n]; k = float(os.environ.get("LW_SCALE", "1"))
        cam = bpy.data.objects["Cam"].data; cam.sensor_fit = 'AUTO'
        if not lens: cam.sensor_fit = 'VERTICAL'; lens = cam.sensor_height / 2 / math.tan(math.radians(30))
        shot(os.path.join(prev, n + ".png"), eye, at, lens, (int(res[0] * k), int(res[1] * k)), int(os.environ.get("LW_SAMPLES", "32")))
if STAGE[0] == "build": build()
elif STAGE[0] == "bake": bake_pass(STAGE[1], int(STAGE[2]), int(STAGE[3]))
elif STAGE[0] == "finish": finish_up()
elif STAGE[0] == "look": look()
