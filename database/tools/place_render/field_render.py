r"""BLENDER (background): render a FIELD from its own model files, for writing place descriptions.
blender -b --factory-startup --python field_render.py -- <out_prefix> <texdir> <spots> <a.GFS> [<b.GFS> ...]
<spots> = "-" or "x,z;x,z;..." in GAME coordinates (cm; the game's x and z, its y is up): each spot gets four eye-level views
(north = -z first, then east, south, west), 150 cm above the floor found under it.
Writes <out_prefix>_plan.png (top-down, roofs and ceilings hidden) and <out_prefix>_spot<k>.png (a 2 x 2 sheet: N E / S W).
Materials are drawn UNLIT (their texture colour as emission): the field textures carry their own baked light."""
import bpy, sys, os, math
import numpy as np
from mathutils import Vector
sys.path.insert(0, r"D:\Downloads\persona_render\addon")
import BlenderToolsForGFS
BlenderToolsForGFS.register()

args = sys.argv[sys.argv.index("--") + 1:]
out, texdir, spots_arg, gfs_files = args[0], args[1], args[2], args[3:]
HIDE = ("atari", "cam_hit", "camera_", "eff", "shadow", "jimen_hit", "colli", "hit_")   # a "Box05" can be a stair: blockers go as UNTEXTURED
NO_PLAN = ("ceiling", "tenzyo", "tenjo", "yane", "roof")
CELL = 640

for g in gfs_files:
    bpy.ops.import_file.import_gfs(filepath=g)
# LAYOUT=<json> (layout_dump.py): the furniture the field lays out apart from its model, each under an empty carrying its game
# transform: game (x, y, z) -> Blender (x, -z, y), so the world matrix is C @ M @ C^-1 (the imported model is already in C's frame)
if os.environ.get("LAYOUT"):
    import json
    from mathutils import Matrix
    C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    placed = 0
    for row in json.load(open(os.environ["LAYOUT"], encoding="utf-8")):
        before = set(bpy.data.objects)
        try:
            bpy.ops.import_file.import_gfs(filepath=row["model"])
        except Exception as e:
            print("LAYOUT FAILED", row["name"], e); continue
        new = [o for o in bpy.data.objects if o not in before]
        M = Matrix([row["m"][0], row["m"][1], row["m"][2], [0, 0, 0, 1]])
        holder = bpy.data.objects.new("layout_" + row["name"], None)
        bpy.context.scene.collection.objects.link(holder)
        holder.matrix_world = C @ M @ C.inverted()
        for o in new:
            if o.parent is None:
                o.parent = holder
        placed += 1
    print("LAYOUT placed", placed)
loaded = {}
INDEX = {}
for line in open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "tex_index.tsv"), encoding="utf-8"):
    n_, arc, off, size = line.split()
    INDEX.setdefault(n_, (arc, int(off), int(size)))
TEXSRC = r"D:\P5R_Extracted\BASE\MODEL\FIELD_TEX\TEXTURES"
def fetch(key):
    """A texture not in texdir: copy it out of whichever archive holds it (the field textures are shared across fields)."""
    if key not in INDEX: return False
    arc, off, size = INDEX[key]
    with open(os.path.join(TEXSRC, arc), "rb") as r:
        r.seek(off); data = r.read(size)
    open(os.path.join(texdir, key), "wb").write(data); return True
for mat in bpy.data.materials:
    if not mat.use_nodes:
        continue
    for n in mat.node_tree.nodes:
        if n.type == "TEX_IMAGE" and n.image is not None:
            key = n.image.name.split(".dds")[0].lower() + ".dds"
            p = os.path.join(texdir, key)
            if os.path.exists(p) or fetch(key):
                if key not in loaded:
                    loaded[key] = bpy.data.images.load(p, check_existing=True)
                n.image = loaded[key]
print("TEXTURES loaded", len(loaded))
missing = [n.image.name for m in bpy.data.materials if m.use_nodes for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image is not None and not n.image.has_data]
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
untextured = []
for o in meshes:
    has_img = any(s.material and s.material.use_nodes and any(n.type == "TEX_IMAGE" and n.image for n in s.material.node_tree.nodes)
                  for s in o.material_slots)
    if o.name.lower().startswith(HIDE) or not has_img:
        o.hide_render = True
        if not has_img: untextured.append(o.name)
print("UNTEXTURED hidden", len(untextured), untextured[:40])
# unlit: each material emits its base colour (texture), alpha kept as a cut-out
for mat in bpy.data.materials:
    if not mat.use_nodes:
        continue
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is None:
        continue
    src = next((l.from_socket for l in nt.links if l.to_socket == bsdf.inputs["Base Color"]), None)
    if os.environ.get("NIGHT") and src is not None:
        # night: the surface's colour times its own baked night light ("Night Texture"); a surface without one, dimmed
        night = nt.nodes.get("Night Texture")
        mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        nt.links.new(src, mix.inputs[6])
        if night is not None and night.image is not None:
            nt.links.new(night.outputs["Color"], mix.inputs[7])
        else:
            mix.inputs[7].default_value = (0.25, 0.25, 0.3, 1)
        src = mix.outputs[2]
    em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
    if src is not None and em is not None:
        nt.links.new(src, em)
    else:
        em.default_value = bsdf.inputs["Base Color"].default_value
    bsdf.inputs["Emission Strength"].default_value = 1.0
    bsdf.inputs["Base Color"].default_value = (0, 0, 0, 1)
    bsdf.inputs["Specular IOR Level"].default_value = 0.0 if "Specular IOR Level" in bsdf.inputs else 0
    mat.use_backface_culling = False
    if hasattr(mat, "blend_method"):
        mat.blend_method = "CLIP"
        mat.alpha_threshold = 0.3

scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE_NEXT"
scene.render.image_settings.file_format = "PNG"
scene.view_settings.view_transform = "Standard"
world = bpy.data.worlds.new("w"); scene.world = world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.35, 0.35, 0.4, 1)
cam_data = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam); scene.camera = cam

vis = [o for o in meshes if not o.hide_render]
dg = bpy.context.evaluated_depsgraph_get()
allv = []
for o in vis:
    ev = o.evaluated_get(dg); m = ev.to_mesh()
    if len(m.vertices):
        co = np.empty(len(m.vertices) * 3, dtype=np.float32); m.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3) @ np.array(o.matrix_world)[:3, :3].T + np.array(o.matrix_world)[:3, 3]
        allv.append(co)
    ev.to_mesh_clear()
if not allv:
    print("EMPTY: no textured surface to draw"); print("DONE"); sys.exit(0)
allv = np.concatenate(allv)
lo, hi = allv.min(axis=0), allv.max(axis=0)
print("BOUNDS", lo.round(), hi.round(), "missing textures", len(missing))
print("MISSING", sorted({m.split(".dds")[0] for m in missing})[:80])

# plan: orthographic from above, roofs hidden
for o in vis:
    if any(k in o.name.lower() for k in NO_PLAN):
        o.hide_render = True
c = (lo + hi) / 2; size = max(hi[0] - lo[0], hi[1] - lo[1]) * 1.05
cam_data.type = "ORTHO"; cam_data.ortho_scale = size; cam_data.clip_end = (hi[2] - lo[2]) * 4 + 10000
cam.location = (c[0], c[1], hi[2] + 2000); cam.rotation_euler = (0, 0, 0)
scene.render.resolution_x = scene.render.resolution_y = 1280
scene.render.filepath = out + "_plan.png"
bpy.ops.render.render(write_still=True)
print("PLAN", out + "_plan.png", "covers x", round(c[0] - size / 2), round(c[0] + size / 2), "game z",
      round(-(c[1] + size / 2)), round(-(c[1] - size / 2)))
for o in vis:
    o.hide_render = False

# eye-level views
if spots_arg != "-":
    cam_data.type = "PERSP"; cam_data.lens = 18; cam_data.clip_start = 5; cam_data.clip_end = 60000
    scene.render.resolution_x = scene.render.resolution_y = CELL
    for k, s in enumerate(spots_arg.split(";")):
        v = [float(x) for x in s.split(",")]
        if len(v) == 3:                                      # game (x, y, z): y is the floor height
            gx, floor, gz = v
        else:
            gx, gz = v
            near = allv[(np.abs(allv[:, 0] - gx) < 60) & (np.abs(allv[:, 1] + gz) < 60)]
            floor = float(near[:, 2].min()) if len(near) else 0.0
        bx, by = gx, -gz                                     # game (x, z) -> Blender (x, -z)
        cells = []
        for name, yaw in (("N", 0), ("E", -90), ("S", 180), ("W", 90)):
            cam.location = (bx, by, floor + 150)
            cam.rotation_euler = (math.radians(90), 0, math.radians(yaw))
            path = f"{out}_spot{k}_{name}.png"; scene.render.filepath = path
            bpy.ops.render.render(write_still=True); cells.append(path)
        full = np.zeros((CELL * 2, CELL * 2, 4), dtype=np.float32)
        for i, p in enumerate(cells):
            img = bpy.data.images.load(p); px = np.array(img.pixels[:], dtype=np.float32).reshape(CELL, CELL, 4)
            bpy.data.images.remove(img); r, cc = divmod(i, 2)
            full[(1 - r) * CELL:(2 - r) * CELL, cc * CELL:(cc + 1) * CELL] = px
            os.remove(p)
        img = bpy.data.images.new("sheet", CELL * 2, CELL * 2, alpha=True); img.pixels = full.ravel()
        img.filepath_raw = f"{out}_spot{k}.png"; img.file_format = "PNG"; img.save(); bpy.data.images.remove(img)
        print("SPOT", k, s, "floor", round(floor), f"{out}_spot{k}.png")
print("DONE")
