r"""BLENDER (background): import field model GFS files and report what is in them.
blender -b --factory-startup --python field_probe.py -- <a.GFS> [...]"""
import bpy, sys, os
from mathutils import Vector
ADDON = r"D:\Downloads\persona_render\addon"
sys.path.insert(0, ADDON)
import BlenderToolsForGFS
BlenderToolsForGFS.register()
for gfs in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    try:
        res = bpy.ops.import_file.import_gfs(filepath=gfs)
    except Exception as e:
        print("IMPORT FAILED", gfs, e); continue
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in meshes:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    imgs = [i for i in bpy.data.images]
    missing = [i.name for i in imgs if not i.has_data]
    names = sorted({o.name.split(".")[0] for o in bpy.data.objects})
    print("FIELD", os.path.basename(gfs), res, "objects", len(bpy.data.objects), "meshes", len(meshes),
          "tris", sum(len(o.data.polygons) for o in meshes), "images", len(imgs), "no data", len(missing))
    print("  BOUNDS", tuple(round(v) for v in lo), tuple(round(v) for v in hi))
    print("  NAMES", names[:120])
