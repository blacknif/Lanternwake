# Lanternwake - show_weapon.py
# Opens a weapon's .blend ready to look at: textured view, framed on the gun, its moving parts playing.
#   blender <weapon>.blend -P show_weapon.py
import bpy
def show():
    w = bpy.context.window_manager.windows[0]
    for a in w.screen.areas:
        if a.type != 'VIEW_3D': continue
        sp = a.spaces.active; sp.shading.type = 'MATERIAL'; sp.overlay.show_overlays = False
        sp.clip_start = 0.001
        for o in bpy.data.objects: o.select_set(o.type == 'MESH')
        with bpy.context.temp_override(window=w, area=a, region=next(r for r in a.regions if r.type == 'WINDOW')):
            if 'Inspect' in bpy.data.filepath: bpy.ops.view3d.view_camera(); bpy.ops.view3d.view_center_camera()   # from your own eyes
            else: bpy.ops.view3d.view_axis(type='LEFT'); bpy.ops.view3d.view_orbit(angle=0.5, type='ORBITRIGHT'); bpy.ops.view3d.view_orbit(angle=0.3, type='ORBITUP')
            if 'Inspect' not in bpy.data.filepath: bpy.ops.view3d.view_selected()
            if not w.screen.is_animation_playing: bpy.ops.screen.animation_play()
        for o in bpy.data.objects: o.select_set(False)
        print("SHOWN", flush=True)
bpy.app.timers.register(show, first_interval=1.0)
