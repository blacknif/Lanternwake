# Lanternwake - make_hull_colliders.py
# Builds invisible convex collider pieces from a cleaned hull FBX (output of clean_ai_part.py):
#   Col_Bottom_N : the hull below the deck, cut into slices along its length, each with a perfectly flat top at deck level
#   Col_Wall_NN  : short pieces all the way round the outline that wrap the model's own rim, rails and bow post
# Every piece is convex and under Unity's 255-triangle limit, so it can be a convex MeshCollider on the moving boat.
#
#   blender -b --factory-startup -P make_hull_colliders.py -- <Boat_Hull.fbx> <Boat_Hull_Colliders.fbx> [options]
#
# Options (metres, Unity directions: +Z = bow):
#   --wall-height match    walls follow the model one-to-one (default); a number instead = flat invisible railing that high
#   --wall-thickness 0.35  how far in from the outer edge the walls reach (the rim is ~0.27-0.33 m wide)
#   --wall-chunk 0.8       length of each wall piece; shorter = closer fit, more pieces
#   --cuts -2,0,2          where the bottom is sliced along its length (Unity Z); more slices = closer fit to the curved keel
#   --visual-offset-y 0.5  where the hull model sits under the boat (Boat_Hull local Y), only used for the printed advice
#   --rest-depth 0.35      BoatBuoyancy restDepth, only used for the printed advice
#   --waterline -0.55      height of the teal/navy paint line below the deck (model space); float points put the water there
#   --fp-spacing 2.8       distance from the centre of mass to the front/back float points (about a third of the length)
#   --deck auto            auto = follow the real deck height along the length (decks that rise towards the bow);
#                          flat = deck is the plane z 0 everywhere
import bpy, bmesh, sys, os, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
src, out_fbx = argv[0], argv[1]
opts = {"--wall-height": "match", "--wall-thickness": "0.35", "--wall-bottom": "-0.1", "--wall-chunk": "0.8",
        "--cuts": "-2,0,2", "--grid": "0.12", "--max-tris": "240", "--visual-offset-y": "0.5", "--rest-depth": "0.35",
        "--waterline": "-0.55", "--fp-spacing": "2.8", "--deck": "auto"}
i = 2
while i < len(argv):
    opts[argv[i]] = argv[i + 1]; i += 2
# --wall-height match = walls follow the model's own rim, rails and bow post (default)
# --wall-height <m>   = flat invisible railing that high above the deck
wall_h = None if opts["--wall-height"] == "match" else float(opts["--wall-height"])
wall_t, wall_b, chunk = float(opts["--wall-thickness"]), float(opts["--wall-bottom"]), float(opts["--wall-chunk"])
max_tris = int(opts["--max-tris"])

# Blender space after import + apply: X = side, Y = length (bow at -Y), Z = up, deck at Z = 0.
# Unity space after export: x = -X, y = Z, z = -Y.
def to_unity(p): return (-p.x, p.z, -p.y)

bpy.ops.wm.read_factory_settings(use_empty=True)
if src.lower().endswith(".fbx"):
    bpy.ops.import_scene.fbx(filepath=src)
else:
    bpy.ops.import_scene.gltf(filepath=src)
hull = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
mw = hull.matrix_world.copy(); hull.parent = None; hull.matrix_world = mw
for o in list(bpy.context.scene.objects):
    if o is not hull: bpy.data.objects.remove(o, do_unlink=True)
bpy.context.view_layer.objects.active = hull; hull.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

bm = bmesh.new(); bm.from_mesh(hull.data)
verts = [v.co.copy() for v in bm.verts]
edges = [(e.verts[0].co.copy(), e.verts[1].co.copy()) for e in bm.edges]
bm.free()

bvh = BVHTree.FromObject(hull, bpy.context.evaluated_depsgraph_get())

# Deck height along the length (Blender Y). A flat deck is z 0 everywhere, but some hulls rise towards the bow.
# Rays straight down at x = -0.5, 0, +0.5; a sample only counts where all three agree (that's deck, not the bow post
# or a hole); gaps take the nearest good sample.
y_lo, y_hi, DY = min(v.y for v in verts), max(v.y for v in verts), 0.25
deck_ys = [y_lo + k * DY for k in range(int((y_hi - y_lo) / DY) + 2)]
deck_zs = []
for y in deck_ys:
    hits = [bvh.ray_cast(Vector((x, y, 50.0)), Vector((0, 0, -1)))[0] for x in (-0.5, 0.0, 0.5)]
    zs = [h.z for h in hits if h is not None]
    ok = len(zs) == 3 and max(zs) - min(zs) < 0.06 and abs(sum(zs) / 3) < 1.0
    deck_zs.append(sum(zs) / 3 if ok else None)
good = [k for k, z in enumerate(deck_zs) if z is not None]
deck_zs = [z if z is not None else deck_zs[min(good, key=lambda g: abs(g - k))] for k, z in enumerate(deck_zs)]

def deck_z(y):
    if opts["--deck"] == "flat": return 0.0
    t = min(max((y - y_lo) / DY, 0.0), len(deck_zs) - 1.001)
    k = int(t); f = t - k
    return deck_zs[k] * (1 - f) + deck_zs[k + 1] * f

print("DECK PROFILE (Unity z: height):", " ".join(f"{-y:+.1f}:{deck_z(y):+.2f}" for y in deck_ys[::4]))

def flat_top(p): return Vector((p.x, p.y, min(p.z, deck_z(p.y))))  # everything above the deck is pressed down onto it

def farthest_per_cell(points, key, centre):
    cells = {}
    for p in points:
        k = key(p)
        if k not in cells or (p - centre).length > (cells[k] - centre).length:
            cells[k] = p
    return list(cells.values())

def convex_object(name, points):
    bm2 = bmesh.new()
    for p in points: bm2.verts.new(p)
    res = bmesh.ops.convex_hull(bm2, input=bm2.verts[:])
    loose = [v for v in bm2.verts if not v.link_faces]
    if loose: bmesh.ops.delete(bm2, geom=loose, context='VERTS')
    bmesh.ops.triangulate(bm2, faces=bm2.faces[:])
    tris = len(bm2.faces)
    # volume + centroid (sum of tetrahedra from the origin)
    vol, cen = 0.0, Vector()
    for f in bm2.faces:
        a, b, c = (l.vert.co for l in f.loops)
        v6 = a.dot(b.cross(c)); vol += v6; cen += v6 * (a + b + c) / 4
    vol /= 6.0; cen = cen / (6.0 * vol) if vol else cen
    me = bpy.data.meshes.new(name); bm2.to_mesh(me); bm2.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    return ob, tris, abs(vol), cen

pieces = []  # (object, tris, volume, centroid)

# --- Bottom slices -------------------------------------------------------------------------------
cuts_unity = sorted(float(c) for c in opts["--cuts"].split(",") if c.strip())
cuts_blender = sorted(-c for c in cuts_unity)  # Unity z -> Blender -Y
bounds = [-math.inf] + cuts_blender + [math.inf]
for n in range(len(bounds) - 1):
    lo, hi = bounds[n], bounds[n + 1]
    body = [flat_top(v) for v in verts if lo <= v.y <= hi]
    plane = []
    for c in (lo, hi):
        if math.isinf(c): continue
        for a, b in edges:
            if (a.y - c) * (b.y - c) < 0:
                plane.append(flat_top(a.lerp(b, (c - a.y) / (b.y - a.y))))
        plane += [flat_top(v) for v in verts if abs(v.y - c) < 1e-6]
    if len(body) + len(plane) < 4: continue
    centre = sum(body + plane, Vector()) / (len(body) + len(plane))
    g = float(opts["--grid"])
    while True:
        top = [p for p in body if p.z >= -1e-6]
        rest = [p for p in body if p.z < -1e-6]
        pts = (farthest_per_cell(top, lambda p: (math.floor(p.x / g), math.floor(p.y / g)), centre)
               + farthest_per_cell(rest, lambda p: (math.floor(p.x / g), math.floor(p.y / g), math.floor(p.z / g)), centre)
               + farthest_per_cell(plane, lambda p: (round(p.y, 4), math.floor(p.x / g), math.floor(p.z / g)), centre))
        ob, tris, vol, cen = convex_object(f"Col_Bottom_{n + 1}", pts)
        if tris <= max_tris: break
        bpy.data.objects.remove(ob, do_unlink=True); g *= 1.2
    pieces.append((ob, tris, vol, cen))

# --- Walls: outline from above, simplified, one thin prism per straight-ish stretch -----------------
def hull2d(pts):
    pts = sorted(set((round(p.x, 4), round(p.y, 4)) for p in pts))
    def cross(o, a, b): return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lower, upper = [], []
    for p in pts:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], p) <= 0: lower.pop()
        lower.append(p)
    for p in reversed(pts):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], p) <= 0: upper.pop()
        upper.append(p)
    return lower[:-1] + upper[:-1]  # counter-clockwise

def simplify(poly, tol):
    # Douglas-Peucker on an open chain
    def dp(chain):
        if len(chain) < 3: return chain
        a, b = Vector(chain[0]), Vector(chain[-1]); ab = b - a
        best, idx = -1, 0
        for k in range(1, len(chain) - 1):
            p = Vector(chain[k])
            d = abs(ab.x * (p - a).y - ab.y * (p - a).x) / (ab.length or 1)
            if d > best: best, idx = d, k
        if best <= tol: return [chain[0], chain[-1]]
        return dp(chain[:idx + 1])[:-1] + dp(chain[idx:])
    far = max(range(len(poly)), key=lambda k: (Vector(poly[k]) - Vector(poly[0])).length)
    first = dp(poly[:far + 1]); second = dp(poly[far:] + [poly[0]])
    return first[:-1] + second[:-1]

outline = simplify(hull2d(verts), 0.03)
walls = 0
above = [v for v in verts if v.z > deck_z(v.y)]  # rim, rails, bow post
for k in range(len(outline)):
    p0, p1 = Vector(outline[k]), Vector(outline[(k + 1) % len(outline)])
    d = p1 - p0
    if d.length < 1e-3: continue
    inward = Vector((-d.y, d.x)).normalized()  # left of a counter-clockwise edge = inside
    if wall_h is not None:
        # Fixed-height invisible railing.
        ring = [p0, p1, p1 + inward * wall_t, p0 + inward * wall_t]
        walls += 1
        pieces.append(convex_object(f"Col_Wall_{walls:02d}", [Vector((q.x, q.y, deck_z(q.y) + z)) for q in ring for z in (wall_b, wall_h)]))
        continue
    # Match the model: cut the edge into short stretches; each piece wraps the real rim/rail/post geometry in its strip,
    # extended down to just below the deck so it joins the bottom pieces without a gap.
    steps = max(1, math.ceil(d.length / chunk))
    for s in range(steps):
        a, b = p0 + d * (s / steps), p0 + d * ((s + 1) / steps)
        seg = b - a
        pts = [Vector((q.x, q.y, deck_z(q.y) + wall_b)) for q in (a, b, a + inward * wall_t, b + inward * wall_t)]
        for v in above:
            rel = Vector((v.x, v.y)) - a
            t = rel.dot(seg) / seg.length_squared
            depth = rel.dot(inward)  # how far inside the outer edge
            if -0.01 <= t <= 1.01 and -0.05 <= depth <= wall_t:
                pts.append(v.copy())
                pts.append(Vector((v.x, v.y, deck_z(v.y) + wall_b)))
        # Exact rim profile where this piece ends, so neighbouring pieces meet without a V-shaped dip between them.
        dirn = seg.normalized()
        for end in (a, b):
            for e0, e1 in edges:
                s0 = (Vector((e0.x, e0.y)) - end).dot(dirn)
                s1 = (Vector((e1.x, e1.y)) - end).dot(dirn)
                if s0 * s1 >= 0: continue
                q = e0.lerp(e1, s0 / (s0 - s1))
                if q.z <= deck_z(q.y): continue
                depth = (Vector((q.x, q.y)) - a).dot(inward)
                if -0.05 <= depth <= wall_t:
                    pts.append(q)
                    pts.append(Vector((q.x, q.y, deck_z(q.y) + wall_b)))
        if all(p.z <= deck_z(p.y) + wall_b + 1e-6 for p in pts):
            continue  # nothing above the deck here
        walls += 1
        pieces.append(convex_object(f"Col_Wall_{walls:02d}", pts))

# --- Report ----------------------------------------------------------------------------------------
total_vol = sum(p[2] for p in pieces)
com = sum((p[3] * p[2] for p in pieces), Vector()) / total_vol
ucom = to_unity(com)
print(f"PIECES {len(pieces)} ({len(pieces) - walls} bottom, {walls} walls)")
for ob, tris, vol, cen in pieces:
    print(f"  {ob.name}: {tris} tris, {vol:.2f} m3")
print(f"COM (model space, Unity axes): x {ucom[0]:+.2f}  y {ucom[1]:+.2f}  z {ucom[2]:+.2f}")

off_y, rest = float(opts["--visual-offset-y"]), float(opts["--rest-depth"])
waterline_model = float(opts["--waterline"])  # teal/navy paint line below the deck
fp_y_model = waterline_model - rest
U = [to_unity(v) for v in verts]
def halfwidth(z):
    # ray from the side at the float-point height (z = Unity z, Blender y = -z): how wide the hull is there
    hit = bvh.ray_cast(Vector((50.0, -z, fp_y_model)), Vector((-1, 0, 0)))[0]
    return abs(hit.x) if hit is not None else 0
print(f"FLOAT POINTS (Boat space, y = {fp_y_model + off_y:+.2f} puts the water on the teal/navy line):")
sp = float(opts["--fp-spacing"])
for label, z in (("Front", ucom[2] + sp), ("Mid", ucom[2]), ("Back", ucom[2] - sp)):
    x = round(0.75 * halfwidth(z), 1)
    print(f"  FP_{label}Left ({-x:+.1f}, {fp_y_model + off_y:+.2f}, {z:+.2f})   FP_{label}Right ({x:+.1f}, {fp_y_model + off_y:+.2f}, {z:+.2f})")

# --- Export ------------------------------------------------------------------------------------------
bpy.data.objects.remove(hull, do_unlink=True)
bpy.ops.object.select_all(action='DESELECT')
for ob, *_ in pieces: ob.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=True, object_types={'MESH'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
    axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    mesh_smooth_type='OFF', path_mode='STRIP', add_leaf_bones=False, bake_anim=False)
print(f"WROTE {out_fbx}")
