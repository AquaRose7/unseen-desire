r"""BLENDER (background): one field object model framed alone from four sides (a 2 x 2 sheet), textures unlit (their own colour).
blender -b --factory-startup --python obj_render.py -- <out.png> <model.GMD>"""
import bpy, sys, math
import numpy as np
from mathutils import Vector
sys.path.insert(0, r"D:\Downloads\persona_render\addon")
import BlenderToolsForGFS
BlenderToolsForGFS.register()

out, gmd = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.import_file.import_gfs(filepath=gmd)
HIDE = ("atari", "cam_hit", "shadow", "colli", "hit_")
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
for o in meshes:
    if any(h in o.name.lower() for h in HIDE):
        o.hide_render = True
for m in bpy.data.materials:
    if not m.use_nodes:
        continue
    nt = m.node_tree
    img = next((n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image is not None), None)
    for n in list(nt.nodes):
        if n.type != "TEX_IMAGE":
            nt.nodes.remove(n)
    outn = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(em.outputs[0], outn.inputs[0])
    if img is not None:
        nt.links.new(img.outputs[0], em.inputs[0])
        mix = nt.nodes.new("ShaderNodeMixShader"); tr = nt.nodes.new("ShaderNodeBsdfTransparent")
        nt.links.new(img.outputs[1], mix.inputs[0]); nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], outn.inputs[0])
        m.blend_method = "HASHED" if hasattr(m, "blend_method") else None
    else:
        em.inputs[0].default_value = (0.6, 0.6, 0.6, 1)
vis = [o for o in meshes if not o.hide_render]
def diag(o):
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    return (max(p.x for p in pts) - min(p.x for p in pts)) + (max(p.y for p in pts) - min(p.y for p in pts)) + (max(p.z for p in pts) - min(p.z for p in pts))
real = [o for o in vis if diag(o) > 6.5]          # an empty 2 x 2 x 2 placeholder at the origin stretched the frame
vis = real or vis
for o in meshes:
    if o not in vis:
        o.hide_render = True
pts = np.array([list(o.matrix_world @ Vector(c)) for o in vis for c in o.bound_box])
lo, hi = pts.min(0), pts.max(0)
centre, size = Vector(((lo + hi) / 2).tolist()), float(max(hi - lo))
print("BOUNDS", lo, hi)
scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
scene.world = bpy.data.worlds.new("w"); scene.world.color = (0.75, 0.75, 0.78)
scene.render.resolution_x = scene.render.resolution_y = 640
scene.render.image_settings.file_format = "PNG"
cam_data = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam); scene.camera = cam
cam_data.lens = 50; cam_data.clip_end = 100000
dist = size * 2.2 + 10
views = []
for k, yaw in enumerate((0, 90, 180, 270)):
    a = math.radians(yaw)
    d = Vector((math.sin(a), -math.cos(a), 0.35)).normalized()
    cam.location = centre + d * dist
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    p = out.replace(".png", f"_{k}.png"); scene.render.filepath = p
    bpy.ops.render.render(write_still=True); views.append(p)
full = np.zeros((1280, 1280, 4), dtype=np.float32)
for i, p in enumerate(views):
    img = bpy.data.images.load(p); px = np.array(img.pixels[:], dtype=np.float32).reshape(640, 640, 4)
    r, c = divmod(i, 2); full[(1 - r) * 640:(2 - r) * 640, c * 640:(c + 1) * 640] = px
    bpy.data.images.remove(img)
img = bpy.data.images.new("sheet", 1280, 1280, alpha=True); img.pixels = full.ravel()
img.filepath_raw = out; img.file_format = "PNG"; img.save()
print("DONE", out)
