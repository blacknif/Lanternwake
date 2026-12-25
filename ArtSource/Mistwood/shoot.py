# Lanternwake - Mistwood/shoot.py
# Takes pictures of the finished Mistwood file. Uses Blender's real-time renderer: steadier on this graphics card, and nearest to what Unity will show.
#   blender -b Mistwood.blend -P shoot.py -- <picture folder> <shot names, comma separated> [size, 1 = 1600 wide]
import bpy, sys, os, json, math
from mathutils import Vector
A = sys.argv[sys.argv.index("--") + 1:]; PICS, NAMES = A[:2]; QUICK = float(A[2]) if len(A) > 2 else 1.0; S = bpy.context.scene; PLACED = json.loads(S["placed"]); GROUP = bpy.data.node_groups["Fog"]; MATS = bpy.data.materials; wn = S.world.node_tree.nodes; bg, lit, glow, ramp = wn["Background"], wn["Lit"], wn["Glow"], wn["Ramp"].color_ramp; su = bpy.data.lights["Sun"]; COLS = bpy.data.collections; cam = S.camera
def mood(name):
    """day = low sun through morning mist; dusk = blue evening, the lamps doing the work; mist = morning, thick between the trees; map = clear, to see the whole island."""
    c, top, clouds, sunny, dens, power, warm, sky, glass = {"day": ((.44, .56, .57), (.17, .34, .46), (.80, .84, .84), (1.0, .80, .56), .0021, 5.6, (1.0, .80, .56), .85, 1.3), "dusk": ((.085, .135, .185), (.022, .050, .105), (.20, .20, .27), (.62, .34, .26), .0040, .75, (.62, .72, 1.0), 2.1, 4.5), "mist": ((.44, .56, .57), (.17, .34, .46), (.80, .84, .84), (1.0, .80, .56), .0085, 5.2, (1.0, .80, .56), 1.0, 1.6), "map": ((.50, .62, .64), (.20, .38, .50), (.85, .88, .88), (1.0, .84, .62), .00016, 5.0, (1.0, .84, .62), .9, 1.0)}[name]
    n = GROUP.nodes; n["Colour"].outputs[0].default_value = (*c, 1); n["Warm"].outputs[0].default_value = (*sunny, 1); n["Density"].outputs[0].default_value = dens; ramp.elements[0].color = (*c, 1); ramp.elements[1].color = (*top, 1); lit.outputs[0].default_value = (*clouds, 1); glow.outputs[0].default_value = (*sunny, 1); bg.inputs[1].default_value = sky; su.energy = power; su.color = warm; MATS["Glass"].node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = glass
LIGHTS = bpy.data.collections.new("LampLight"); S.collection.children.link(LIGHTS); pl = bpy.data.lights.new("Lamp", 'POINT'); pl.energy = 170; pl.color = (1.0, 0.56, 0.22); pl.shadow_soft_size = 0.12; pw = bpy.data.lights.new("Door", 'POINT'); pw.energy = 120; pw.color = (1.0, 0.62, 0.30); pw.shadow_soft_size = 0.4; ps = bpy.data.lights.new("Rune", 'POINT'); ps.energy = 650; ps.color = (.30, 1.0, .85); ps.shadow_soft_size = 0.5
def lamps(e, on):
    """The nearest lamps and doorways really light the ground (a few hundred lights would be slow, and unseen in fog)."""
    for o in list(LIGHTS.objects): bpy.data.objects.remove(o)
    if not on: return
    near = sorted((((x - e.x) ** 2 + (y - e.y) ** 2), n, x, y, z, a) for n, x, y, z, a, _ in PLACED if n in ("LampPost", "WatchPost", "Pillar") or n.startswith(("House", "Wharf", "Rorbu", "Stilthouse")) or n in ("Cabin", "Fishhut", "Turfhouse", "Hall"))[:26]
    for _, n, x, y, z, a in near:
        a = math.radians(a); d, t, k, u = (pl, 0.64, 0, 2.2) if n == "LampPost" else (pl, 0, -.8, 2.9) if n == "WatchPost" else (ps, 0, -2.0, 3.4) if n == "Pillar" else (pw, 0.9, {"Hall": -13.5}.get(n, -7.0 if n.startswith("Wharf") else -4.6), 2.2); o = bpy.data.objects.new("Glow", d); o.location = (x + math.cos(a) * t - math.sin(a) * k, y + math.sin(a) * t + math.cos(a) * k, z + u); LIGHTS.objects.link(o)
CPU = os.environ.get("CPU") == "1"
def open_view(e, l, name):
    """Nothing right in front of the lens: hide trees and rocks that stand within a few metres of the camera's view."""
    d = (l - e).normalized(); hidden = []
    if CPU and name != "island" and not name.startswith("harbour"):      # one picture per run: throw away what the mist hides, to save memory
        bpy.data.batch_remove([o for g, r in (("Undergrowth", 110), ("Forest", 380)) for o in COLS[g].objects if (o.location - e).length > r])
    for g in ("Forest", "Undergrowth"):
        for o in COLS[g].objects:
            v = o.location - e; v.z = 0; t = v.dot(Vector((d.x, d.y, 0)))
            if v.length < 7 or (0 < t < 17 and (v - Vector((d.x, d.y, 0)) * t).length < 3.2): o.hide_render = True; hidden.append(o)
    return hidden
S.render.engine = 'BLENDER_EEVEE'; S.eevee.taa_render_samples = 64 if QUICK == 1 else 24; S.eevee.use_raytracing = True; S.eevee.use_shadows = True
S.view_settings.view_transform = 'AgX'; S.view_settings.look = 'AgX - Medium High Contrast'; S.render.resolution_x, S.render.resolution_y = 1600, 900; S.render.image_settings.file_format = 'JPEG'; S.render.image_settings.quality = 90; S.render.resolution_percentage = int(100 * QUICK)

if CPU:   # processor only: this laptop shut down twice while the graphics card was drawing
    S.render.engine = 'CYCLES'; S.cycles.device = 'CPU'; S.cycles.samples = 20; S.cycles.use_denoising = True; S.cycles.denoising_use_gpu = False; S.cycles.max_bounces = 4; S.cycles.transparent_max_bounces = 12; S.render.use_simplify = True; S.cycles.texture_limit_render = '256' if QUICK < .5 else '512'; S.render.use_persistent_data = False
os.makedirs(PICS, exist_ok=True)
for NAME in NAMES.split(","):
    V = json.loads(S["shots"])[NAME]; e, l = Vector(V["eye"]), Vector(V["look"]); mood(V["mood"]); lamps(e, V["mood"] == "dusk"); gone = open_view(e, l, NAME); cam.location = e; cam.rotation_euler = (l - e).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = V["lens"]; S.render.filepath = os.path.join(PICS, NAME + ".jpg"); bpy.ops.render.render(write_still=True); print("SHOT", NAME, flush=True)
    for o in gone: o.hide_render = False
