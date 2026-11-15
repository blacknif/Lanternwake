# Lanternwake - measure_clip_motion.py
# Blender (headless) check of Mixamo animation FBX files: how fast each clip really travels, how much the hips/chest
# twist, and whether the feet cross over. Use it after downloading a new Walk/Run, then put the speeds into
# Assets/Scripts/Editor/KeeperAnimationSetup.cs (WalkClipSpeed / RunClipSpeed) so the Keeper's feet don't slide.
#
# Run (Git Bash):
#   "/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup \
#       -P ArtSource/Tools/measure_clip_motion.py -- "Project Unknown/Assets/Art/Characters/Anims/Walk.fbx" ...
# Clips must be downloaded WITHOUT "In Place" for the speed to be measurable.
import bpy, sys, math
from mathutils import Vector

KEEPER_REST_HIPS = 0.885   # Keeper.vrm T-pose hip height (m); Unity scales the clip's motion by hip height


def unwrap(vals):
    out = [0.0]
    for a, b in zip(vals, vals[1:]):
        out.append(out[-1] + (b - a + 180) % 360 - 180)
    return out


for path in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    pb = {b.name.split(":")[-1]: b for b in arm.pose.bones}
    act = arm.animation_data.action
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    sc = bpy.context.scene
    fps = sc.render.fps / sc.render.fps_base

    arm.data.pose_position = "REST"; bpy.context.view_layer.update()
    rest_hips = (arm.matrix_world @ pb["Hips"].matrix).translation.z
    arm.data.pose_position = "POSE"

    def W(name):
        return arm.matrix_world @ pb[name].matrix

    def yaw(m):
        v = m.to_3x3() @ Vector((0, 0, 1))
        return math.degrees(math.atan2(v.x, v.y))

    rows = []
    for f in range(f0, f1 + 1):
        sc.frame_set(f)
        rows.append(dict(hip=W("Hips").translation.copy(), lf=W("LeftFoot").translation.copy(),
                         rf=W("RightFoot").translation.copy(), hy=yaw(W("Hips")), cy=yaw(W("Spine2"))))

    travel = rows[-1]["hip"] - rows[0]["hip"]; travel.z = 0
    if travel.length > 0.05:
        fwd = travel.normalized()
    else:
        sc.frame_set(f0); v = W("Hips").to_3x3() @ Vector((0, 0, 1)); v.z = 0; fwd = v.normalized()
    side = Vector((fwd.y, -fwd.x, 0))
    dist = travel.dot(fwd)
    secs = (f1 - f0) / fps
    speed = dist / secs if secs > 0 else 0
    hy, cy = unwrap([r["hy"] for r in rows]), unwrap([r["cy"] for r in rows])
    lat_l = [(r["lf"] - r["hip"]).dot(side) for r in rows]
    lat_r = [(r["rf"] - r["hip"]).dot(side) for r in rows]

    print(f"\n=== {path.replace(chr(92), '/').split('/')[-1]}: {secs:.2f} s, rest hips {rest_hips:.3f} m")
    print(f"  speed: {speed:.2f} m/s on the Mixamo dummy  ->  {speed * KEEPER_REST_HIPS / rest_hips:.2f} m/s on the Keeper"
          + ("   (0 = downloaded In Place: not measurable)" if dist < 0.05 else ""))
    print(f"  twist per stride: hips {max(hy) - min(hy):.0f} deg, chest {max(cy) - min(cy):.0f} deg; turn over the loop {hy[-1]:+.1f} deg")
    print(f"  feet sideways vs hips: left {min(lat_l):+.3f}..{max(lat_l):+.3f} m, right {min(lat_r):+.3f}..{max(lat_r):+.3f} m"
          + ("   <- feet cross the centre line" if max(lat_l) > 0 or min(lat_r) < 0 else ""))
