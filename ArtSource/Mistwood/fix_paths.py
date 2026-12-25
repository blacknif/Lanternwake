# Lanternwake - Mistwood/fix_paths.py
# Points a scene's pictures at our Paint folder again and saves it. Blender remembers pictures relative to the .blend, so a
# file that was copied to another folder shows everything pink until this is run.   blender -b <scene.blend> -P fix_paths.py
import bpy, os
PAINT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Paint"); lost = []
for i in bpy.data.images:
    if i.source != 'FILE' or i.packed_file: continue
    p = os.path.join(PAINT, os.path.basename(i.filepath.replace("\\", "/")))
    if os.path.exists(p): i.filepath = bpy.path.relpath(p)
    elif not os.path.exists(bpy.path.abspath(i.filepath)): lost.append(i.name)
bpy.context.preferences.filepaths.save_version = 0; bpy.ops.wm.save_mainfile(compress=True); print("PATHS", os.path.basename(bpy.data.filepath), "still missing:", lost)
