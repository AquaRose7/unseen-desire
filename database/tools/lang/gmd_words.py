r"""(2026-12-12, the game words: RE §153) Blender: render a UI model's letters (a GMD whose words are 3D shapes) flat white on black, from the front (-Y) and from above (-Z),
each mesh object of a name containing one of the given words in its own picture, and the whole model too.
blender -b --factory-startup --python gmd_words.py -- <model.GMD> <out prefix> [word,word,...]
A word "*" = every mesh but the "_base" backs; "=name" = that mesh exactly. KEEP_MAT=1 keeps the model's own materials.
Blender + the GFS importer: D:\Downloads\persona_render (database\tools\persona_render). A model inside an .EPL: carve each "GFS0" by
the big-endian size in the 4 bytes before it. gmd_grid.py: <render dir> <kind> <word,...> <out.png> - rows = languages."""
import math, os, sys
import bpy
from mathutils import Vector

ADDON = r"D:\Downloads\persona_render\addon"
sys.path.insert(0, ADDON)
import BlenderToolsForGFS
BlenderToolsForGFS.register()

argv = sys.argv[sys.argv.index("--") + 1:]
gmd, prefix = argv[0], argv[1]
words = argv[2].split(",") if len(argv) > 2 and argv[2] else []

for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.cameras, bpy.data.lights, bpy.data.worlds):
    for b in list(coll): coll.remove(b)
scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE_NEXT"
scene.render.resolution_x, scene.render.resolution_y = 1200, 400
scene.render.image_settings.file_format = "PNG"
scene.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); scene.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0, 0, 0, 1)
res = bpy.ops.import_file.import_gfs(filepath=gmd)
print("IMPORT", res)
white = bpy.data.materials.new("white"); white.use_nodes = True
nt = white.node_tree; nt.nodes.clear()
em = nt.nodes.new("ShaderNodeEmission"); em.inputs[1].default_value = 1.0
outn = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(em.outputs[0], outn.inputs[0])
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
if os.environ.get("KEEP_MAT"):
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.35, 0.35, 0.4, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 3.0
    for m in bpy.data.materials:
        m.use_backface_culling = False
        if hasattr(m, "blend_method"): m.blend_method = "CLIP"; m.alpha_threshold = 0.1
else:
    for o in meshes:
        o.data.materials.clear(); o.data.materials.append(white)
print("MESHES", [o.name for o in meshes])
cam_data = bpy.data.cameras.new("cam"); cam_data.type = "ORTHO"
cam = bpy.data.objects.new("cam", cam_data); scene.collection.objects.link(cam); scene.camera = cam


def shoot(objs, out):
    for o in meshes: o.hide_render = o not in objs
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    if not pts: return
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    c = (lo + hi) / 2; size = hi - lo
    for view, rot, loc, span in (("front", (math.radians(90), 0, 0), Vector((c.x, lo.y - 100, c.z)), max(size.x, size.z * 3)),
                                 ):
        cam.rotation_euler = rot; cam.location = loc; cam.data.ortho_scale = span * 1.1 + 1e-3
        cam.data.clip_end = 100000
        scene.render.filepath = f"{prefix}_{out}_{view}.png"
        bpy.ops.render.render(write_still=True)


shoot(meshes, "all")
for word in words:
    objs = [o for o in meshes if "base" not in o.name.lower() and (word == "*" or (o.name == word[1:] if word.startswith("=") else word.lower() in o.name.lower()))]
    if objs: shoot(objs, "letters" if word == "*" else word.replace("=", "x_"))
print("DONE")
