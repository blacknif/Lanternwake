# Lanternwake - Mistwood/unity_pack.py
# Packs one finished village for Unity. What it does to keep the game fast (all standard big-world practice):
#   one material   every wall, roof and prop reads one stack of 16 textures; which one, its tint and its moss are stored on
#                  the model, so a whole house draws in one or two goes instead of forty
#   detail levels  houses lose their thin parts with distance, trees keep fewer but bigger leaves
#   rooms apart    furniture is its own model, so it only loads when you stand near
#   lists          grass and trees are only positions; the graphics card draws them in bulk
#   one island     the far ground, the wild trees, the heights and the kinds of ground belong to no village: they go in their
#                  own pack, "Land", with a hole where each finished village sits, so nothing is ever drawn twice
#   blender -b <village.blend> -P unity_pack.py -- <land folder> <village> <out folder>
#   blender -b Kelpwick.blend  -P unity_pack.py -- <land folder> Land <out folder>       (borrows Kelpwick's tree models)
import bpy, sys, os, json, re, math
import numpy as np
SRC, NAME, OUT = sys.argv[sys.argv.index("--") + 1:][:3]; os.makedirs(OUT, exist_ok=True); LAND = NAME == "Land"; S = bpy.context.scene; SPEC = json.loads(S["spec"]); LEAF = json.loads(S["leaf"]); rng = np.random.default_rng(5)
SLICES = ["Rock", "Footing", "Cobble", "Brick", "Plaster", "Wood", "Planks", "Bark", "Tiles", "TilesGrey", "Shingle", "Cloth", "Smooth", "Metal", "Grass", "Dirt",
    "Furniture", "Boards", "Weathered", "Hull", "Parquet", "FloorTile", "PaperA", "PaperB", "Doors", "Books", "Rugs", "Art", "Props", "Panes", "Panel", "Ashlar", "Granite", "Hearth", "Shades", "Sand", "Silver", "Tarred", "Varnish", "Chalk", "Pine", "Walnut", "Cuts", "Sawn", "Straw",
    "Limewash", "Fallen", "Roughcast", "Scored", "LimeBrick", "Patched", "Lapped", "Batten", "Scales", "OakRay", "Ash", "Curly", "Hewn", "PineBark", "Posts", "Field", "LogPeel", "LogBark", "Rope", "Moss"]; LEAVES = list(LEAF)
GLOW = dict(Lit=("ffcf7d", 1.7), ShadeIn=("ffd79a", .40), Flame=("ff7a2c", .42), Rune=("f08a2c", .55), GlowCap=("4fc4b8", .9), GlowGill=("b8fff0", 1.6), Firefly=("ffe27a", 4)); base = lambda n: re.sub(r"\.\d+$", "", n)
hexa = lambda s: [int(s[i:i + 2], 16) / 255 for i in (0, 2, 4)]
BASIN = dict(BasinWater=1, WellWater=6, FountWater=11)
def card(n):      # material name -> slot, texture, size, turn, tint, wall flag, code (0-1 moss, 2+ glow, -1 glass)
    n = base(n)
    if n == "Pane": return "Glass", 12, 2, False, (.8, .9, .95), 0, 0
    if n in ("Halo", "HaloIn", "HaloWin", "Shaft", "Fire"): return "Glow", 0, 1, False, hexa(dict(Halo="ffb45e", HaloIn="ffbe6e", HaloWin="ffb05a", Shaft="ffe2ae", Fire="ffffff")[n]), 0, ("Halo", "HaloIn", "HaloWin", "Shaft", "Fire").index(n)
    if n == "GlassP": return "World", SLICES.index("Panes"), 1, False, hexa("4a7288"), 0, -1
    if n == "LampP": return "World", SLICES.index("Shades"), 1, False, (1, 1, 1), 0, 2.30
    if n == "LitP": return "World", SLICES.index("Panes"), 1, False, (1, 1, 1), 0, 2.8
    if n in BASIN: return "Basin", 12, 2, False, (1, 1, 1), 1, BASIN[n]      # small water you look down into: how murky (1 clear), above 10 = rings run out from the middle
    if n == "Blade": return "Blade", 0, 1, False, (1, 1, 1), 0, 0
    if n in LEAF: return "Leaves", LEAVES.index(n), 1, False, (1, 1, 1), 0, 0
    if n == "Glass": return "World", 12, 2, False, hexa("4a7288"), 0, -1
    if n in GLOW: return "World", 12, 2, False, hexa(GLOW[n][0]), 0, 2 + GLOW[n][1]
    q = SPEC[n]; return "Cut" if q["tex"] == "Cuts" else "World", SLICES.index(q["tex"]), q["size"], q["turn"], hexa(q["tint"]), q["wall"], q["moss"]
# ---- No two neighbours alike ----
# One wall material can be shown by several pictures: (picture, metres across, own tint or None). Each model gets the one its nearest
# neighbours use least; long decks and shingles mix them plank by plank. Pictures with a colour of their own bring their own tint.
PLASTER = [("Scored", 5.2, None), ("Fallen", 5.6, None), ("Limewash", 5, None), ("LimeBrick", 4.6, None), ("Patched", 6, None), ("Roughcast", 4, None)]; BOARDS = lambda t, first: [first, ("Lapped", 2.0, t), ("Batten", 1.9, t), ("Scales", 2.1, t)]
TABLE = lambda own, *more: [(own, 0, None), *more]
CHOICE = {**{n: PLASTER for n in ("Orange", "Mustard", "Brick", "Sky", "Sage", "Cream", "Rose")}, **{n: BOARDS(None, ("Boards", 0, None)) for n in ("BoardRed", "BoardDark", "BoardHoney", "CabinWall")},
    "TarWall": BOARDS("7a6052", ("Tarred", 0, None)), "GreyWall": BOARDS("b9b4ac", ("Silver", 0, None)), "BoardPlum": BOARDS("8f7a74", ("Wood", 0, None)), "BoardUmber": BOARDS("a58e70", ("Wood", 0, None)),
    **{n: TABLE("Furniture", ("OakRay", 1.2, None), ("Ash", 1.3, None), ("Curly", 1.4, None)) for n in ("Oak", "OakLight", "OakDark", "Birch")}, "Rafter": TABLE("Furniture", ("Hewn", 1.5, None), ("OakRay", 1.4, None)), 
    "PostWood": TABLE("Tarred", ("Hewn", 1.6, "96765e"), ("Wood", 1.4, "8d7462")), "Honey": TABLE("Pine", ("Ash", 1.3, "e8b878")), "Walnut": TABLE("Walnut", ("Curly", 1.3, "94664a"), ("OakRay", 1.2, "86604a"))}
PLANKS = {"DeckWood": [("Silver", 0, None), ("Weathered", 1.5, "f4ead8"), ("Wood", 1.6, "cdbfae")], "ShakeWood": [("Weathered", 0, None), ("Silver", 1.2, "b3a08a")], "ShakeOld": [("Silver", 0, None), ("Weathered", 1.2, "b5a898")]}
def even(name, L):
    """The boards of one deck may differ in grain, not in brightness: each picture's tint is set so that its average colour comes out close to
    the first one's (white and yellow boards side by side looked like a mistake, 24 Dec)."""
    mean = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "Paint", "means.json"))); goal = np.array(mean[L[0][0]]) * hexa(SPEC[name]["tint"]); return [L[0]] + [(t, m, "".join("%02x" % int(min(1, g / a * (1.03 - .05 * (i % 2))) * 255) for g, a in zip(goal, mean[t]))) for i, (t, m, _) in enumerate(L[1:])]
PLANKS = {n: even(n, L) for n, L in PLANKS.items() if n in SPEC}
PLANKS["FieldStone"] = [("Field", 0, None), ("Field", 1.5, "eedcc2"), ("Field", 2.0, "dfe3e6"), ("Field", 1.7, "cfc8bf")]
PICK = {}
def deal():
    """Hands out the pictures: every model looks at the nearest models that wear the same sort of wall."""
    import zlib; W = {}
    for o in sorted(S.objects, key=lambda o: o.name):
        if o.type != 'MESH': continue
        for m in o.data.materials:
            n = base(m.name) if m else ""
            if n in CHOICE: W.setdefault(CHOICE[n][-1][0] if n not in PLASTER_N else "Plaster", {}).setdefault((o.data.name, n), []).append(o.matrix_world.translation.copy())
    for fam in sorted(W):
        done_ = []
        for (me, n), at in sorted(W[fam].items(), key=lambda t: (round(t[1][0].x + t[1][0].y), t[0])):
            L = CHOICE[n]; near = sorted((min((p - q).length for p in at for q in b), i, len(b)) for b, i, k in done_ if k == L[0][0])[:len(L) - 1]; cost = [sum(1 / (4 + d) for d, i, _ in near if i == j) + .002 * sum(1 for _, i, k in done_ if i == j and k == L[0][0]) for j in range(len(L))]; r = zlib.crc32((me + n).encode()) % len(L); j = min(range(len(L)), key=lambda j: (round(cost[j], 4), (j - r) % len(L))); PICK[me, n] = j; done_.append((at, j, L[0][0]))
PLASTER_N = ("Orange", "Mustard", "Brick", "Sky", "Sage", "Cream", "Rose"); deal()
def dress(q, model):
    """The material cards of one model with its own pictures put in, and which card each face uses."""
    cards = [card(n) for n in q["names"]] if q["names"] else []; mat = q["mat"].copy()
    def other(c, v): return (c[0], SLICES.index(v[0]), v[1] or c[2], c[3], hexa(v[2]) if v[2] else c[4], c[5], c[6])
    for i, n in enumerate([base(x) for x in q["names"]] if q["names"] else []):
        if (model, n) in PICK: cards[i] = other(cards[i], CHOICE[n][PICK[model, n]])
        elif n in PLANKS:
            L = PLANKS[n]; f = np.nonzero(q["mat"] == i)[0]; k = (np.floor(np.abs(q["vary"][f]) * 7919).astype(int) % 5) % len(L)
            for j in range(1, len(L)): mat[f[k == j]] = len(cards); cards.append(other(cards[i], L[j]))
        elif n == "Bark" and model.startswith("Spruce") and __import__("zlib").crc32(model.encode()) % 3 == 0: cards[i] = other(cards[i], ("PineBark", 1.7, "e6d6c8"))
    return cards, mat
SLOT = ["World", "Glass", "Leaves", "Blade", "Glow", "Cut", "Basin"]; UMAT = {n: bpy.data.materials.new("MW_" + n) for n in SLOT + ["Ground", "Water"]}
for n, m in UMAT.items(): m.name = "MW_" + n
def read(me):
    """The mesh as plain arrays."""
    nl, nf, nv = len(me.loops), len(me.polygons), len(me.vertices); g = lambda c, k, n, t, d=1: (lambda a: (c.foreach_get(k, a), a.reshape(-1, d) if d > 1 else a)[1])(np.empty(n * d, t)); q = dict(model=me.name, co=g(me.vertices, "co", nv, "f4", 3), li=g(me.loops, "vertex_index", nl, "i4"), start=g(me.polygons, "loop_start", nf, "i4"), total=g(me.polygons, "loop_total", nf, "i4"), mat=g(me.polygons, "material_index", nf, "i4"), area=g(me.polygons, "area", nf, "f4"), nor=g(me.polygons, "normal", nf, "f4", 3), uv=g(me.uv_layers[0].data, "uv", nl, "f4", 2))
    q["tip"] = g(me.attributes["Tip"].data, "value", nv, "f4") if "Tip" in me.attributes else np.zeros(nv, "f4"); q["puff"] = g(me.attributes["Puff"].data, "vector", nv, "f4", 3) if "Puff" in me.attributes else np.tile(np.array([[0, 0, 1]], "f4"), (nv, 1)); q["vary"] = g(me.attributes["Vary"].data, "value", nf, "f4") if "Vary" in me.attributes else np.zeros(nf, "f4"); q["names"] = [m.name for m in me.materials]; q["glow"] = np.isin(q["mat"], [i for i, n in enumerate(q["names"]) if card(n)[0] == "Glow"]); q["basin"] = np.isin(q["mat"], [i for i, n in enumerate(q["names"]) if card(n)[0] == "Basin"]); return q
def smooth(P, N, W, limit=.70):
    """Round parts look round and hard edges stay hard: corners at one spot share light if their faces nearly agree."""
    key = np.round(P * 500).astype(np.int64); key = key[:, 0] * 73856093 ^ key[:, 1] * 19349663 ^ key[:, 2] * 83492791; o = np.argsort(key, kind="stable"); k = key[o]; first = np.r_[True, k[1:] != k[:-1]]; gid = np.cumsum(first) - 1; pos = np.arange(len(k)) - np.nonzero(first)[0][gid]; out = N.copy(); K = 14; ok = pos < K; G = gid.max() + 1; A = np.zeros((G, K, 3), "f4"); w = np.zeros((G, K), "f4"); A[gid[ok], pos[ok]] = N[o][ok]; w[gid[ok], pos[ok]] = W[o][ok]; near = (np.einsum("gik,gjk->gij", A, A) > limit) * w[:, None, :]; R = np.einsum("gij,gjk->gik", near, A); R /= np.maximum(np.linalg.norm(R, axis=-1, keepdims=True), 1e-6); out[o[ok]] = R[gid[ok], pos[ok]]; return np.where(np.linalg.norm(out, axis=1, keepdims=True) > .5, out, N)
def solid(q, keep, room=False):
    """What you bump into: the real shape, part by part (faces that share corners), without leaves, glows, water and small stuff. The old way took the
    far-off model, which drops every narrow face: railings, bars and ropes had no collider, and thinned-out leaves were walls (Jovan, 25 Dec).
    Sawn balustrades and lattices count too: they are pictures with holes, but nobody walks through them."""
    slot = np.array([SLOT.index(card(n)[0]) for n in q["names"]])[q["mat"]]; fi = np.repeat(np.arange(len(q["mat"])), q["total"]); cell = np.full(len(q["mat"]), -1)
    if (slot == 5).any(): mid = np.zeros((len(cell), 2)); np.add.at(mid, fi, q["uv"]); mid /= q["total"][:, None]; cell = np.where(slot == 5, np.floor(mid[:, 0] % 1 * 4) + 4 * np.floor((1 - mid[:, 1] % 1) * 4), -1)
    hard = keep & ((slot <= 1) | (np.isin(cell, (2, 3)) & (not room))); key = np.unique(np.round(q["co"] * 1000).astype(np.int64), axis=0, return_inverse=True)[1].ravel(); k = key[q["li"]]; first = k[q["start"]][fi]
    root = np.arange(key.max() + 1)      # every corner takes the lowest number it can reach along hard faces, until nothing changes
    use = hard[fi]; a, b = k[use], first[use]
    while True:
        low = np.minimum(root[a], root[b]); new = root.copy(); np.minimum.at(new, a, low); np.minimum.at(new, b, low); new = new[new]
        if (new == root).all(): break
        root = new
    part = root[first[q["start"]]]; P = q["co"][q["li"]]; ids, inv = np.unique(part, return_inverse=True); n = len(ids); w = use.astype(float); g = inv.ravel()[fi]; N = np.maximum(np.bincount(g, w, n), 1); M_ = np.stack([np.bincount(g, w * P[:, i], n) / N for i in range(3)], -1); D = (P - M_[g]) * w[:, None]
    C = np.stack([np.stack([np.bincount(g, D[:, i] * D[:, j], n) for j in range(3)], -1) for i in range(3)], -2); ax = np.linalg.eigh(C)[1]; E = np.einsum("li,lij->lj", D, ax[g]); lo, hi = np.zeros((n, 3)), np.zeros((n, 3)); np.minimum.at(lo, g[use], E[use]); np.maximum.at(hi, g[use], E[use]); size = np.sort(hi - lo, 1)[:, ::-1]      # how long, wide and thick each part is, however it is turned
    long, wide, thick = size.T; ok = (wide >= .14) & (long > .2) if room else ((wide >= .055) & (long >= .16)) | ((long >= .28) & (wide >= .025)); ok &= ~((thick < .035) & (long < .9) & (wide < .5)) | (thick < 1e-3)      # thin little boards are shingles and trim: what they lie on is solid already
    return hard & ok[inv.ravel()]
def make(name, q, keep, leaf=None, thin=0.0):
    """A Unity-ready mesh from the chosen faces. leaf = (share kept, size) for far-off trees; thin = drop parts narrower than this."""
    cards, mat = dress(q, q["model"]); slot = np.array([SLOT.index(c[0]) for c in cards])[mat]; F = np.nonzero(keep)[0]
    if thin:
        e = np.zeros(len(q["mat"]), "f4"); nxt = np.arange(len(q["li"])) + 1; end = q["start"] + q["total"] - 1; nxt[end] = q["start"]; ln = np.linalg.norm(q["co"][q["li"][nxt]] - q["co"][q["li"]], axis=1); np.maximum.at(e, np.repeat(np.arange(len(e)), q["total"]), ln); F = F[(slot[F] >= 2) | (q["area"][F] / np.maximum(e[F], 1e-4) > thin)]
    if leaf is not None: green = slot[F] == 2; F = F[~green | (rng.random(len(F)) < leaf[0])]; tuft = slot[F] == 3; one = np.cumsum(q["total"] == 3) - (q["total"] == 3); F = F[~tuft | (one[F] * .618034 % 1 < leaf[0] * 1.2)]      # grass roofs thin out by whole blades
    if not len(F): return None
    F = F[np.argsort(slot[F], kind="stable")]; loops, tot = [], []
    for f in F:
        a, n = q["start"][f], q["total"][f]
        L = list(range(a, a + n)); L = [L[0], L[1], L[3], L[4]] if leaf is not None and slot[f] == 2 and n == 6 else L; loops += L; tot.append(len(L))
    loops, tot = np.array(loops), np.array(tot); vi = q["li"][loops]; P = q["co"][vi].copy(); fi = np.repeat(np.arange(len(F)), tot); f_ = F[fi]; N_ = smooth(P, q["nor"][f_], q["area"][f_] + 1e-5); sl = slot[f_]; green = sl == 2; N_[green] = q["puff"][vi][green]; N_[sl == 3] = (0, 0, 1); N_[sl == 4] = q["puff"][vi][sl == 4]
    if leaf is not None and leaf[1] != 1: mid = np.zeros((len(F), 3), "f4"); np.add.at(mid, fi, P); mid /= tot[:, None]; P[green] = (mid[fi] + (P - mid[fi]) * leaf[1])[green]
    C = np.array([[c[1], c[2], c[3], *c[4], c[5], c[6]] for c in cards], "f4")[mat[f_]]; uv = q["uv"][loops]; uv = np.where(C[:, 2:3] > 0, uv[:, ::-1], uv) / C[:, 1:2]; uv2 = np.stack([C[:, 0], C[:, 7]], -1); col = np.concatenate([C[:, 3:6], C[:, 6:7]], -1); va = q["vary"][f_]; w_ = (sl == 0) | (sl == 5); glass = w_ & (C[:, 7] < -.5); wood = w_ & ~glass; col[wood, :3] = np.clip(col[wood, :3] * (1 + va[wood, None]), 0, 1); col[glass, 3] = va[glass]; ba = sl == 6; uv2[ba] = np.stack([np.full(ba.sum(), .5), C[ba, 7]], -1); col[ba] = (1, 1, 1, 1); gl = sl == 4; col[gl, 3] = va[gl]; uv2[gl, 0] = np.sqrt(q["area"][f_][gl]) / 2; low, high = q["co"][:, 2].min(), q["co"][:, 2].max(); sway = np.clip((P[:, 2] - low) / max(high - low, 1), 0, 1) * np.clip(np.hypot(P[:, 0], P[:, 1]) / 2 + .25, 0, 1); one = rng.random(len(F))[fi]; col[green] = np.stack([one, one, one, sway], -1)[green]; col[sl == 3, 3] = q["tip"][vi][sl == 3]
    me = bpy.data.meshes.new(name); n = len(P); me.vertices.add(n); me.vertices.foreach_set("co", P.ravel()); me.loops.add(n); me.loops.foreach_set("vertex_index", np.arange(n, dtype="i4")); me.polygons.add(len(F)); me.polygons.foreach_set("loop_start", np.r_[0, np.cumsum(tot)[:-1]].astype("i4")); used = [i for i in range(len(SLOT)) if (slot[F] == i).any()]; [me.materials.append(UMAT[SLOT[i]]) for i in used]; me.polygons.foreach_set("material_index", np.array([used.index(i) for i in slot[F]], "i4")); me.uv_layers.new(name="UV0").data.foreach_set("uv", uv.astype("f4").ravel()); me.uv_layers.new(name="UV1").data.foreach_set("uv", uv2.astype("f4").ravel()); me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER').data.foreach_set("color", col.astype("f4").ravel()); me.update(calc_edges=True); N_ /= np.maximum(np.linalg.norm(N_, axis=1, keepdims=True), 1e-6); me.normals_split_custom_set(N_.tolist()); TRI[name] = int((tot - 2).sum()); USE[name] = [SLOT[i] for i in used]; return me
TRI = {}; USE = {}
def fbx(meshes, path):
    """Everything in one file, each model at the origin. Blender x, y (north), z (up) comes out as Unity x, z, y."""
    O = []
    for me in meshes: o = bpy.data.objects.new(me.name, me); me.name = o.name; S.collection.objects.link(o); O.append(o)
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in O]; bpy.context.view_layer.objects.active = O[0]; bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, mesh_smooth_type='OFF', use_triangles=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='Z', axis_up='Y', bake_space_transform=True, bake_anim=False, add_leaf_bones=False, use_mesh_modifiers=False, colors_type='LINEAR', use_custom_props=False); [bpy.data.objects.remove(o) for o in O]; print("FBX", os.path.basename(path), len(O), round(os.path.getsize(path) / 1e6, 1), "MB", flush=True)

# ---- Sort the village into models and where they stand ----
FIELD = {"Spruce": "tree", "Tree": "tree", "Bush": "bush", "Clump": "grass", "Flower": "flower", "Fern": "bush", "Heather": "bush", "Rock": "rock", "DeadTree": "tree", "Reeds": "bush", "Lily": "flower", "Glowshrooms": "flower"}; NOT = ("Sea", "Bog")      # whole names only: "Sea" as a beginning also threw away the SeaBenches
SKIP = ("FarGround", "NearGround", "ShoreWater", "Cam", "Sun", "RoomLamp", "RoomFill", "Mist", "Glow_", "Fireflies"); ISLE = json.load(open(os.path.join(SRC, "plan_Island.json"))); BOXES = [json.load(open(os.path.join(SRC, "ground_%s.json" % v))) for v in ISLE["villages"]]; box = json.load(open(os.path.join(SRC, "ground_%s.json" % ("Kelpwick" if LAND else NAME)))); x0, x1, y0, y1 = box
MODELS, THINGS, ROWS, KINDS, seen = [], [], [], [], {}; near_ground = next(o for o in S.objects if base(o.name) == "NearGround"); turn = lambda o: -math.degrees(o.rotation_euler.z) % 360
def kind_of(me, kind):
    n = me.name.replace(".", "_"); q = read(me); every = np.ones(len(q["mat"]), bool); L = []
    if kind == "tree": L = [make(n + "_L0", q, every), make(n + "_L1", q, every, (.42, 1.5), .03), make(n + "_L2", q, every, (.15, 2.5), .10), make(n + "_L3", q, every, (.05, 4.3), .22)]
    elif kind == "bush": L = [make(n + "_L0", q, every), make(n + "_L1", q, every, (.30, 1.8))]
    elif kind == "grass":      # far grass: every fourth blade, wider, straight up
        blade = np.cumsum(np.r_[True, np.diff(q["total"]) > 0])[: len(q["mat"])] if False else (np.cumsum(q["total"] == 3) - (q["total"] == 3)); L = [make(n + "_L0", q, every)]; far = make(n + "_L1", q, (blade % 4 == 0)); c = np.empty(len(far.vertices) * 3, "f4"); far.vertices.foreach_get("co", c); c = c.reshape(-1, 3); w = np.empty(len(far.polygons), "i4"); far.polygons.foreach_get("loop_total", w); b = np.repeat(np.cumsum(w == 3) - (w == 3), w); mid = np.zeros((b.max() + 1, 3)); np.add.at(mid, b, c); mid /= np.bincount(b)[:, None]; c[:, :2] = mid[b][:, :2] + (c[:, :2] - mid[b][:, :2]) * 1.7; far.vertices.foreach_set("co", c.ravel()); L.append(far)
    else: L = [make(n + "_L0", q, every)]
    KINDS.append(dict(name=n, kind=kind, levels=[m.name for m in L])); MODELS.extend(L); return len(KINDS) - 1
for o in sorted(S.objects, key=lambda o: o.name):
    if o.type != 'MESH' or o.name.startswith(SKIP) or base(o.name) in NOT or (LAND and not o.name.startswith(tuple(FIELD))): continue
    me, b = o.data, base(o.name); f = next((v for k, v in FIELD.items() if b.startswith(k)), None); p = o.matrix_world.translation; inside = x0 < p.x < x1 and y0 < p.y < y1
    if f:
        if not inside: continue
        i = seen.get(me.name) if me.name in seen else seen.setdefault(me.name, kind_of(me, f)); LAND or ROWS.append((i, p.x, p.z, p.y, turn(o), o.scale.x)); continue
    if me.name not in seen:
        n = me.name.replace(".", "_"); q = read(me); every = np.ones(len(q["mat"]), bool); room = me.get("room"); T = dict(model=n, levels=[], room="", roomBlock="", block="", lamps=[], inner=[], door=b.startswith("Door_"), glow="", basin="", posts=[dict(x=l[0], y=l[2], z=l[1], power=l[3]) for l in json.loads(me.get("posts", "[]"))])
        if q["glow"].any(): m = make(n + "_Glow", q, q["glow"]); MODELS.append(m); T["glow"] = m.name; every &= ~q["glow"]
        if q["basin"].any(): m = make(n + "_Basin", q, q["basin"]); MODELS.append(m); T["basin"] = m.name; every &= ~q["basin"]
        if room: r0, r1 = room; inn = np.zeros(len(every), bool); inn[r0:r1] = True; inn &= ~q["glow"] & ~q["basin"]; every &= ~inn; m = make(n + "_Room", q, inn); MODELS.append(m); T["room"] = m.name; T["lamps"] = [dict(x=l[0], y=l[2], z=l[1], power=l[3]) for l in json.loads(me["lamps"])]; T["inner"] = list(me["inner"]); m = make(n + "_RoomBlock", q, solid(q, inn, True)); T["roomBlock"] = m.name if m else ""; MODELS.extend([m] if m else []); m or print("ROOM WITHOUT SOLID", n, int(inn.sum()))
        L = [make(n + "_L0", q, every)]; big = len(every) > 260 and not T["door"]
        if big: L += [make(n + "_L1", q, every, (.35, 1.6), .06), make(n + "_L2", q, every, (.10, 3), .24)]
        L = [m for m in L if m]; MODELS.extend(L); T["levels"] = [m.name for m in L]; hard = solid(q, every) if not T["door"] else every & False
        if hard.any(): m = make(n + "_Block", q, hard); MODELS.append(m); T["block"] = m.name; print("SOLID", n, int(every.sum()), "->", int(hard.sum()))
        seen[me.name] = T
    T = seen[me.name]; THINGS.append(dict(model=T["model"], x=p.x, y=p.z, z=p.y, turn=turn(o), size=o.scale.x))
TYPES = [t for t in seen.values() if isinstance(t, dict)]
# trees over the rest of the island, so it looks whole from the sea
PLACED = json.load(open(os.path.join(SRC, "placed.json"))); H0 = dict(np.load(os.path.join(SRC, "land.npz"))); PLAN = dict(np.load(os.path.join(SRC, "paths_Island.npz")))
H0["trail"] = np.pad(PLAN["road"], ((0, 1), (0, 1)), mode="edge")      # the roads as re-planned round the villages (paths.py)
HT = np.pad(PLAN["ground"], ((0, 1), (0, 1)), mode="edge")[:1025, :1025]; hh = lambda x, y: float(HT[int(min(max(y + 512, 0), 1023)), int(min(max(x + 512, 0), 1023))]); K = {k["name"]: i for i, k in enumerate(KINDS)}; sp = [i for i, k in enumerate(KINDS) if k["name"].startswith("Spruce")]; tr = [i for i, k in enumerate(KINDS) if k["name"].startswith("Tree")]; wild = 0
def visible():
    """The land as it is really drawn, for every metre: 4 m squares cut corner to corner, and the true ground in the squares beside
    water. Plants, the villages' edges and the water all use this, so nothing floats or sinks."""
    Q = 256; c = HT[12:1013:4, 12:1013:4]; n = c.shape[0] - 1; v, u = np.mgrid[0:n * 4 + 1, 0:n * 4 + 1]; i, j = np.minimum(u // 4, n - 1), np.minimum(v // 4, n - 1); fu, fv = u / 4 - i, v / 4 - j; a, b, e, d = c[j, i], c[j, i + 1], c[j + 1, i], c[j + 1, i + 1]; flat = np.where(fu > fv, a + (b - a) * fu + (d - b) * fv, a + (d - e) * fu + (e - a) * fv)
    wet = np.zeros(HT.shape, bool); wet[WET > -90] = True; w = wet[12:1013, 12:1013]; fine = np.zeros((n, n), bool); vv, uu = np.nonzero(w)
    for dv in (-3, 0, 3):
        for du in (-3, 0, 3): fine[np.clip((vv + dv) // 4, 0, n - 1), np.clip((uu + du) // 4, 0, n - 1)] = True
    off = np.abs(flat - HT[12:1013, 12:1013])[:n * 4, :n * 4].reshape(n, 4, n, 4).max((1, 3)); fine |= off > .45      # and where big squares would cut the corner off a ridge or a hollow
    near = np.pad(fine, 1); corner = np.ones((n * 4 + 1,) * 2, bool)       # true ground only where every square that touches this point is a fine one
    for jj in (0, -1):
        for ii in (0, -1): corner &= near[np.clip((v + jj) // 4, -1, n) + 1, np.clip((u + ii) // 4, -1, n) + 1]
    S = HT.astype("f4").copy(); S[12:1013, 12:1013] = np.where(corner, HT[12:1013, 12:1013], flat); return S, fine
def water():
    """How high the river and the lake stand (-99 = dry), and which way the river runs there."""
    L = PLAN["river"].astype(float); W = np.full(HT.shape, -99.0); F = np.zeros(HT.shape + (4,)); ALONG = np.zeros(HT.shape + (2,)); yy, xx = np.mgrid[0:1025, 0:1025] - 512; run = np.gradient(L[:, :2], axis=0); run /= np.maximum(np.linalg.norm(run, axis=1, keepdims=True), 1e-6); best = np.full(HT.shape, 99.0)
    far = np.r_[0, np.cumsum(np.hypot(*np.diff(L[:, :2], axis=0).T))]; drop = np.clip(-np.gradient(L[:, 2]) / .5 * 3, 0, 1); churn = drop.copy()
    for k in range(1, len(L)): churn[k] = max(drop[k], churn[k - 1] * .90)      # white water goes on for a few metres below a fall
    for k in range(len(L)):
        x, y, z = L[k]; a, b = max(int(y) + 500, 0), max(int(x) + 500, 0); q = np.s_[a:a + 26, b:b + 26]; dx, dy = xx[q] - x, yy[q] - y; d = np.hypot(dx, dy); m = d < best[q]; best[q] = np.where(m, d, best[q]); W[q] = np.where(m & (d < 11), z, W[q]); F[q] = np.where((m & (d < 11))[..., None], (run[k, 0], run[k, 1], drop[k], churn[k]), F[q])
        ALONG[q] = np.where(m[..., None], np.stack([far[k] + dx * run[k, 0] + dy * run[k, 1], dy * run[k, 0] - dx * run[k, 1]], -1), ALONG[q])      # metres down the river and across it: the foam is drawn on these, so it never shears in a bend
    def wider(m, n):
        for _ in range(n): m = np.logical_or.reduce([np.roll(np.roll(m, dx, 1), dy, 0) for dx in (-1, 0, 1) for dy in (-1, 0, 1)])
        return m
    lake = H0["lake"] > 0; W[(HT < -1) & (W > -90) & (W < 1)] = -.12      # where the bed is sea already, the river has reached the sea
    river = (best < 8.5) & (W > HT - .02) & ~lake; edge = wider(lake, 2) & ~((best < 8.5) & ~lake); W[lake | edge] = ISLE_LAKE; F[lake | edge] = 0
    # 1 on the river, sinking to 0 over the last 18 m, and near any spot where the bed is the sea's already: there it fades into the sea
    INL = np.where(lake | edge, 1.0, np.clip((far[-1] - 3 - ALONG[..., 0]) / 18, 0, 1)); by, bx = np.nonzero((HT < -1) & river); ry, rx = np.nonzero(wider(river, 2) & (INL < 1) & ~lake)
    if len(bx): INL[ry, rx] = np.minimum(INL[ry, rx], np.clip((np.hypot(rx[:, None] - bx, ry[:, None] - by).min(1) - 1.5) / 9, 0, 1))
    W[~(wider(river, 2) | wider(lake, 2))] = -99
    # Still water that is not the lake: the Mire's pools (all at one height, in their own hollow) and the mirror pool in Keeper's Ring
    lvl = np.pad(PLAN["bog"], ((0, 1), (0, 1)), mode="edge")[:1025, :1025]; bog = wider((lvl > -90) & (HT < lvl - .01), 2) & (lvl > -90); W[bog] = lvl[bog]; mx, my, mr, ml = PLAN["mirror"]; pool = np.hypot(xx - mx, yy - my) < mr + .8; W[pool] = ml; STILL[bog] = 1; STILL[pool] = 2; F[bog | pool] = 0; F[pool, 2] = 1; INL[bog | pool] = 1
    for m, y in ((bog, float(lvl.max())), (pool, float(ml)), (lake, ISLE_LAKE)): v, u = np.nonzero(m); STILLS.append(dict(x0=float(u.min() - 512), x1=float(u.max() - 512), z0=float(v.min() - 512), z1=float(v.max() - 512), y=y))
    return W, F, ALONG, INL      # the sheet runs on two metres into the bank, so the bank cuts the edge and not the squares
def at_ground(x, y):
    u, v = min(max(x + 512, 0), 1023.99), min(max(y + 512, 0), 1023.99); i, j = int(u), int(v); u -= i; v -= j; a, b, c, d = SEEN[j, i], SEEN[j, i + 1], SEEN[j + 1, i], SEEN[j + 1, i + 1]; return float(a + (b - a) * u + (d - b) * v if u > v else a + (d - c) * u + (c - a) * v)
ISLE_LAKE = json.load(open(os.path.join(SRC, "places.json")))["lake"]["level"]; STILL = np.zeros(HT.shape, "u1"); STILLS = []; WET, FLOW, ALONG, INLAND = water(); SEEN, FINE = visible()
def rocky():
    """Where the ground is too steep for soil, 2 m wider than the bare rock itself."""
    gy, gx = np.gradient(HT.astype("f4")); a = np.hypot(gx, gy); b = a.copy()
    for dx in range(-2, 3):
        for dy in range(-2, 3): b = np.maximum(b, np.roll(np.roll(a, dx, 1), dy, 0))
    return b > .60
ROCK = rocky(); gone = 0; STEMS = set()
def soil(x, y):
    for q in (3, 5, 8, 11):
        for i in range(12):
            a, b = x + q * math.cos(i * .5236), y + q * math.sin(i * .5236); u, v = int(min(max(a + 512, 0), 1023)), int(min(max(b + 512, 0), 1023))
            if not ROCK[v, u] and HT[v, u] > 1.9 and H0["trail"][v, u] > 2.5 and not H0["lake"][v, u] and not H0["river"][v, u]: return a, b
    return None
for m, x, y, z, a, s in PLACED if LAND else []:
    if any(b[0] < x < b[1] and b[2] < y < b[3] for b in BOXES) or not m.startswith(("Spruce", "OldPine", "Giant", "Alder", "Birch")): continue
    if ROCK[int(min(max(y + 512, 0), 1023)), int(min(max(x + 512, 0), 1023))]: spot = soil(x, y); gone += spot is None; x, y = spot or (x, y)
    if ROCK[int(min(max(y + 512, 0), 1023)), int(min(max(x + 512, 0), 1023))]: continue
    a_, b_ = int(min(max(y + 512, 2), 1022)), int(min(max(x + 512, 2), 1022))
    if (WET[a_ - 2:a_ + 3, b_ - 2:b_ + 3] > HT[a_ - 2:a_ + 3, b_ - 2:b_ + 3] - .1).any(): continue      # not in the river or the lake
    if m.startswith(("Alder", "Birch")): i, s = tr[wild % len(tr)], s * .85
    else: i = sp[wild % len(sp)]; s *= .62 if "Young" in m else 1.35 if m == "Giant" else 1
    ROWS.append((i, x, at_ground(x, y) - .25, y, -a % 360, s)); wild += 1; STEMS.add((int(x // 3), int(y // 3)))

# ---- The same grass over the whole island, up to each village's edge (villages.py has the same recipe) ----
CARPET = []
if LAND:
    import gzip; from mathutils import noise, Vector
    STEP = .82; N = 1248; edge = lambda k, a, b: PLAN[k][np.clip(((b + 512) * 2).astype(int), 0, 2047), np.clip(((a + 512) * 2).astype(int), 0, 2047)]; jit = rng.integers(0, 16, (N, N, 2)); g = np.arange(N) * STEP - 512; X = g[None, :] + jit[..., 0] * .05 - .375; Y = g[:, None] + jit[..., 1] * .05 - .375
    iy, ix = np.clip((Y + 512).astype(int), 0, 1023), np.clip((X + 512).astype(int), 0, 1023); ok = (edge("path", X, Y) > .30) & (edge("paved", X, Y) > .12) & (edge("crag", X, Y) > .15) & (edge("beach", X, Y) > .15) & (SEEN[iy, ix] > .5) & (WET[iy, ix] < SEEN[iy, ix] + .05) & (np.abs(X) < 496) & (np.abs(Y) < 496)
    for b in BOXES: ok &= ~((X > b[0]) & (X < b[1]) & (Y > b[2]) & (Y < b[3]))
    by = {k["name"]: i for i, k in enumerate(KINDS)}; clumps = [by[n] for n in ("Clump0", "Clump1", "Clump2", "Clump9")]; blooms = [by[n] for n in sorted(by) if n.startswith("Flower")]; shrubs = [by[n] for n in sorted(by) if n.startswith("Bush")]; stones = [by[n] for n in sorted(by) if n.startswith("Rock")]; CARPET = clumps + blooms
    out = np.zeros((N, N, 6), "u1"); js, is_ = np.nonzero(ok); R1 = rng.random((len(js), 6)); extra = 0; clear = np.minimum(edge("path", X, Y), np.minimum(edge("paved", X, Y), edge("beach", X, Y)))
    for n, (j, i) in enumerate(zip(js.tolist(), is_.tolist())):
        x, y = float(X[j, i]), float(Y[j, i]); t = noise.noise(Vector((x * .22, y * .22, 9))); q = R1[n]; z = at_ground(x, y); size = (.9 + .45 * q[0]) * (1 + t * .5); kind = 4 if t > .22 and q[1] < .5 else 1 + n % 3; flower = 1 + int(q[3] * (len(blooms) - .001)) if q[2] < (.20 if t > .05 else .05) else 0; h = int(round((z + 5) * 400)); out[j, i] = (kind | flower << 3, int(size * 100), jit[j, i, 0] | jit[j, i, 1] << 4, int(q[4] * 255), h & 255, h >> 8)
        if q[2] > .984 and clear[j, i] > (3.3 if q[2] > .992 else 1.7) and (int(x // 3), int(y // 3)) not in STEMS: ROWS.append((shrubs[n % len(shrubs)], x, z, y, q[4] * 360, .7 + .6 * q[5]) if q[2] > .992 else (stones[n % len(stones)], x, z - .1, y, q[4] * 360, .5 + q[5])); extra += 1
    open(os.path.join(OUT, NAME + "_Grass.bytes"), "wb").write(gzip.compress(out.tobytes(), 9, mtime=0)); print("GRASS tufts", len(js), "bushes and stones", extra, "MB", round(os.path.getsize(os.path.join(OUT, NAME + "_Grass.bytes")) / 1e6, 1))

# ---- Ground: fine tiles round the village, coarse ones for the rest of the island ----
def ground(name, xs, ys, Z_, P, C, V):
    X, Y = np.meshgrid(xs, ys); n, m = len(xs), len(ys); i = np.arange(n * m).reshape(m, n); me = bpy.data.meshes.new(name); me.from_pydata(np.stack([X, Y, Z_], -1).reshape(-1, 3).tolist(), [], np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4).tolist()); me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool)); li = np.empty(len(me.loops), "i4"); me.loops.foreach_get("vertex_index", li); me.uv_layers.new(name="UV0").data.foreach_set("uv", np.stack([X, Y], -1).reshape(-1, 2)[li].astype("f4").ravel()); me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER').data.foreach_set("color", np.stack([P, C, V, V * 0 + 1], -1).reshape(-1, 4)[li].astype("f4").ravel()); me.materials.append(UMAT["Ground"]); TRI[name] = 2 * (n - 1) * (m - 1); return me
if not LAND: g = near_ground.data; nv = len(g.vertices); co = np.empty(nv * 3, "f4"); g.vertices.foreach_get("co", co); co = co.reshape(-1, 3); w = int((np.abs(co[:, 1] - co[0, 1]) < 1e-4).sum()); G = co.reshape(-1, w, 3); at = {}
for k in ("Path", "Crag", "Paved") if not LAND else (): a = np.empty(nv, "f4"); g.attributes[k].data.foreach_get("value", a); at[k] = a.reshape(-1, w)
coarse = np.vectorize(at_ground)
if not LAND: rim = np.minimum(np.minimum(G[..., 0] - G[0, 0, 0], G[0, -1, 0] - G[..., 0]), np.minimum(G[..., 1] - G[0, 0, 1], G[-1, 0, 1] - G[..., 1])); k_ = np.clip((9 - rim) / 4, 0, 1); G[..., 2] = np.where(k_ > 0, G[..., 2] * (1 - k_) + (coarse(G[..., 0], G[..., 1]) + .04) * k_, G[..., 2])
stems, kept, twins = [], [], 0      # two trees never share a spot: the later one goes
for r_ in ROWS:
    if KINDS[r_[0]]["kind"] == "tree":
        if any(abs(r_[1] - u) < 1.6 and abs(r_[3] - v) < 1.6 for u, v in stems): twins += 1; continue
        stems.append((r_[1], r_[3]))
    kept.append(r_)
ROWS[:] = kept; print("TWINS trees taken out", twins)
if not LAND:      # plants on the village's rim follow the blended ground
    for n, (i, x, z, y, t, s_) in enumerate(ROWS):
        k = min(max((9 - min(x - x0, x1 - x, y - y0, y1 - y)) / 4, 0), 1)
        if k > 0 and not KINDS[i]["name"].startswith("Lily"): ROWS[n] = (i, x, z + (at_ground(x, y) + .04 - hh(x, y)) * k if False else z * (1 - k) + (at_ground(x, y) + .02 - (.2 if KINDS[i]["kind"] == "tree" else 0)) * k, y, t, s_)
# Plants on a slope. Grass, ferns, heather and bushes lean with the ground (their feet follow it, their stems stay upright); then bushes and stones
# sink until no part of their rim hangs in the air. Where that would bury a bush, it goes.
def foot(me, touch=False, n=12):
    """How low a bush's rim reaches in each direction, and how far out that is. touch = a ball with no skirt (heather): its rim must come down to the soil."""
    c = np.empty(len(me.vertices) * 3, "f4"); me.vertices.foreach_get("co", c); c = c.reshape(-1, 3); r = np.hypot(c[:, 0], c[:, 1]); s = ((np.arctan2(c[:, 1], c[:, 0]) / 6.283185 * n + .5) // 1 % n).astype(int); out = []
    for i in range(n):
        m = s == i
        if m.any(): R = r[m].max(); rim = m & (r > R * .7); out.append((i * 6.283185 / n, float(R * .85), float(c[rim, 2].min() if touch else min(c[rim, 2].min(), 0))))
    return out
def belly(me, n=12):
    """A stone is a ball more than a mound: its middle must sit at the soil all round, and its underside, 60 % of the way out, inside it."""
    R = max(math.hypot(v.co.x, v.co.y) for v in me.vertices); low = {}
    for f in me.polygons:
        p = [me.vertices[i].co for i in f.vertices]
        for b, c in zip(p[1:], p[2:]):
            for i in range(13):
                for j in range(13 - i):
                    q = (p[0] * i + b * j + c * (12 - i - j)) / 12; r = math.hypot(q.x, q.y)
                    if R * .5 <= r <= R * .7: k = round(math.atan2(q.y, q.x) / 6.283185 * n) % n; low[k] = min(low.get(k, 9), q.z)
    return [(k * 6.283185 / n, R * .85, 0.0) for k in range(n)] + [(k * 6.283185 / n, R * .6, float(z)) for k, z in low.items()]
def soil_height(x, y):
    if LAND or not (x0 < x < x1 and y0 < y < y1): return at_ground(x, y)
    gx, gy = G[0, :, 0], G[:, 0, 1]; i, j = int(np.clip(np.searchsorted(gx, x) - 1, 0, len(gx) - 2)), int(np.clip(np.searchsorted(gy, y) - 1, 0, len(gy) - 2)); u, v = (x - gx[i]) / (gx[i + 1] - gx[i]), (y - gy[j]) / (gy[j + 1] - gy[j]); q = G[..., 2]; return float((q[j, i] * (1 - u) + q[j, i + 1] * u) * (1 - v) + (q[j + 1, i] * (1 - u) + q[j + 1, i + 1] * u) * v)
def slope(x, y, e): return tuple(min(max((soil_height(x + a, y + b) - soil_height(x - a, y - b)) / (2 * e), -1.2), 1.2) for a, b in ((e, 0), (0, e)))
def settle(F, x, y, z, turn, s, sx, sy): return min([z] + [soil_height(x + dx, y + dy) - low * s - sx * dx - sy * dy - .04 for a, r, low in F for dx, dy in ((math.cos(a + turn) * r * s, math.sin(a + turn) * r * s),)])
named = lambda k, *n: k["name"].startswith(n); model = lambda k: bpy.data.meshes[k["levels"][0]]
FEET = {i: belly(model(k)) if named(k, "Rock") else foot(model(k), named(k, "Heather")) for i, k in enumerate(KINDS) if named(k, "Bush", "Rock", "Heather")}; LEANS = {i: .30 if named(k, "Clump") else .60 for i, k in enumerate(KINDS) if named(k, "Clump", "Fern", "Heather", "Bush", "FlowerPetals", "FlowerClover")}; set_, sunk, buried = [], [], 0
for i, x, z, y, t, s_ in ROWS:
    sx, sy = slope(x, y, LEANS[i] * s_) if i in LEANS else (0.0, 0.0)
    if i in FEET:
        z2 = settle(FEET[i], x, y, z, -math.radians(t), s_, sx, sy)
        if z - z2 > .02: sunk.append(z - z2)
        if z - z2 > .50 * s_ and i in LEANS: buried += 1; continue
        z = z2
    set_.append((i, x, z, y, t, s_, sx, sy))
ROWS[:] = set_; print("SETTLED bushes and stones sunk", len(sunk), "deepest %.2f m" % max(sunk, default=0), "too steep and gone", buried, "| leaning", sum(abs(r[6]) + abs(r[7]) > .03 for r in ROWS))
TILES = []; D = 4; cut = lambda n: [round(i * (n - 1) / D) for i in range(D + 1)]; cy, cx = (0, 0) if LAND else (cut(G.shape[0]), cut(w))
for j in range(0 if LAND else D):
    for i in range(D): a, b, c, d = cy[j], cy[j + 1] + 1, cx[i], cx[i + 1] + 1; TILES.append(ground("Ground_%d%d" % (i, j), G[0, c:d, 0], G[a:b, 0, 1], G[a:b, c:d, 2], *(at[k][a:b, c:d] for k in ("Path", "Crag", "Paved"))))
def sheet(name, tris, V, uv, col, mat, uv1=None, uv2=None):
    me = bpy.data.meshes.new(name); me.from_pydata(V.tolist(), [], tris.tolist()); me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool)); li = tris.ravel(); me.uv_layers.new(name="UV0").data.foreach_set("uv", uv[li].astype("f4").ravel()); uv1 is not None and me.uv_layers.new(name="UV1").data.foreach_set("uv", uv1[li].astype("f4").ravel()); uv2 is not None and me.uv_layers.new(name="UV2").data.foreach_set("uv", uv2[li].astype("f4").ravel()); me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER').data.foreach_set("color", col[li].astype("f4").ravel()); me.materials.append(UMAT[mat]); TRI[name] = len(tris); return me
WATERS = []
if LAND:
    gone_ = lambda x, y, s_: any(x >= b[0] + 4 and x + s_ <= b[1] - 4 and y >= b[2] + 4 and y + s_ <= b[3] - 4 for b in BOXES)
    for J in range(10):
        for I in range(10):
            pts, tris = {}, []; p = lambda i, j: pts.setdefault((i, j), len(pts))
            for j in range(J * 25, J * 25 + 25):
                for i in range(I * 25, I * 25 + 25):
                    st = 1 if FINE[j, i] else 4
                    if SEEN[12 + j * 4:17 + j * 4, 12 + i * 4:17 + i * 4].max() < -7: continue
                    for v in range(j * 4, j * 4 + 4, st):
                        for u in range(i * 4, i * 4 + 4, st):
                            if gone_(u - 500, v - 500, st): continue
                            a, b, c, d = p(u, v), p(u + st, v), p(u + st, v + st), p(u, v + st); tris += [(a, b, c), (a, c, d)]
            if tris: K_ = np.array(list(pts)); V = np.c_[K_ - 500.0, SEEN[K_[:, 1] + 12, K_[:, 0] + 12]]; TILES.append(sheet("Island_%d%d" % (I, J), np.array(tris), V, V[:, :2], np.ones((len(V), 4)), "Ground"))
            for bog in (False, True):
                pts, tris = {}, []
                for v in range(J * 100, J * 100 + 100):
                    for u in range(I * 100, I * 100 + 100):
                        q = np.s_[v + 12:v + 14, u + 12:u + 14]
                        if bool(STILL[q].any()) == bog and WET[q].min() > -90 and (WET[q] - HT[q]).max() > -.06: a, b, c, d = p(u, v), p(u + 1, v), p(u + 1, v + 1), p(u, v + 1); tris += [(a, b, c), (a, c, d)]
                if tris: K_ = np.array(list(pts)); jj, ii = K_[:, 1] + 12, K_[:, 0] + 12; V = np.c_[K_ - 500.0, WET[jj, ii]]; f_ = FLOW[jj, ii]; WATERS.append(sheet(("Bog_%d%d" if bog else "Water_%d%d") % (I, J), np.array(tris), V, V[:, :2], np.c_[f_[:, :2] * .5 + .5, f_[:, 2], f_[:, 3]], "Water", np.c_[WET[jj, ii] - HT[jj, ii], INLAND[jj, ii]], ALONG[jj, ii]))
    m = (WET > .05) & (WET - HT > -.3); np.where(m, np.round((WET + 5) * 1000), 0).astype("<u2").tofile(os.path.join(OUT, "Land_Water.bytes")); print("WATER", len(WATERS), "tiles, triangles", sum(TRI[w.name] for w in WATERS), "wet m2", int(m.sum()), "| ground triangles", sum(TRI[w.name] for w in TILES), "| leaks at the side:", int(((WET > -90) & (WET > HT + .02) & (np.minimum.reduce([np.roll(WET, k_, x_) for k_ in (1, -1) for x_ in (0, 1)]) < -90) & (WET > .1)).sum()))
fbx([m for m in MODELS if m], os.path.join(OUT, NAME + "_Models.fbx")); fbx(TILES + WATERS, os.path.join(OUT, NAME + "_Ground.fbx")); R = np.array([(r[0], *r[1:]) for r in ROWS], "f4"); R.tofile(os.path.join(OUT, NAME + "_Field.bytes"))
if LAND:
    HT[::4, ::4].astype("f4").tofile(os.path.join(OUT, NAME + "_Heights.bytes")); made = np.zeros(HT.shape, "u1")      # what the ground is made of, for footsteps: the same edges you see
    for k, v in (("beach", 1), ("crag", 2), ("path", 1), ("paved", 2)): made[:1024, :1024][PLAN[k][::2, ::2] < 0] = v
    made.tofile(os.path.join(OUT, NAME + "_Kinds.bytes"))
json.dump(dict(village=NAME, box=box, slices=SLICES, leaves=[dict(name=n, dark=LEAF[n][0], mid=LEAF[n][1], light=LEAF[n][2]) for n in LEAVES], kinds=KINDS, types=TYPES, things=THINGS, tiles=[t.name for t in TILES], waters=[t.name for t in WATERS], carpet=CARPET, stills=STILLS if LAND else [], golden=[dict(x=x, y=float(at_ground(x, y)), z=y, size=s) for (x, y), s in ((ISLE["keepersring"]["tree"], 7.0), (ISLE["lanternfall"]["tree"], 6.0))] if LAND else [], slots=[dict(mesh=k, use=v) for k, v in USE.items()]), open(os.path.join(OUT, NAME + "_Pack.json"), "w"), indent=0)
print("PACK", len(MODELS), "models", len(THINGS), "things", len(ROWS), "in lists", wild, "wild trees,", gone, "had no soil near and went"); [print("  ", k, TRI[k]) for k in sorted(TRI, key=TRI.get, reverse=True)[:14]]; print("KINDS", [(k["name"], [TRI[l] for l in k["levels"]]) for k in KINDS])
