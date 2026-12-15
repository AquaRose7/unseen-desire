r"""BLENDER side of the Persona looks' renders (run by render_all.py; plan plans\2026-11-05-persona-looks.md, Task 2).

blender -b --factory-startup --python render_model.py -- <jobs.txt>
jobs.txt: one model a line, tab-separated: <model.GMD> <battle anim .GAP or -> <sheet.png> <opaque 0|1>

Each model: imported with BlenderToolsForGFS (loaded from ADDON with sys.path, nothing installed into Blender), posed with its battle
idle (the GAP's "BASE|0" at 30 %; none = the rest pose), rendered with Eevee from the front, the three-quarter side, the back, and a
close-up of the head (the bone ending " Head", else the top third), and the four put on one 1024 x 1024 SHEET (2 x 2). "opaque" ignores
the textures' alpha: the ENEMY models use it for something else and come out see-through (EM0006, 2026-11-05).
Prints "SHEET <png>" per model done and "FAILED <gmd> <reason>" per model that is not.
"""
import bpy, sys, os, math, traceback
import numpy as np
from mathutils import Vector

ADDON = r"D:\Downloads\persona_render\addon"
CELL = 512

sys.path.insert(0, ADDON)
import BlenderToolsForGFS
BlenderToolsForGFS.register()

if os.environ.get("NO_NORMALS"):
    # Hecate (PS0214): Blender's normals_split_custom_set never returned on her mesh (2026-11-05, faulthandler). The game's own
    # normals only refine the shading; smooth shading from the shape is enough to see what a model looks like.
    from BlenderToolsForGFS.src.BlenderIO.Import import ImportModel as _import_model
    _import_model.create_loop_normals = lambda mesh, normals: mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))

# Parts that are never the look: a ground plane ("jimen", untextured: Asterius' black disc) and motion-blur copies ("Blur_").
NOT_THE_LOOK = ("jimen", "blur_")


def clear():
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.armatures, bpy.data.materials, bpy.data.images,
                 bpy.data.actions, bpy.data.cameras, bpy.data.lights, bpy.data.worlds, bpy.data.textures):
        for block in list(coll):
            coll.remove(block)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)


def setup_scene():
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.render.resolution_x = scene.render.resolution_y = CELL
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.55, 0.55, 0.58, 1)
    bg.inputs[1].default_value = 1.0
    for name, rot, energy in (("key", (50, 0, 30), 4.0), ("fill", (60, 0, 200), 1.5), ("rim", (70, 0, 110), 1.0)):
        ld = bpy.data.lights.new(name, "SUN")
        ld.energy = energy
        obj = bpy.data.objects.new(name, ld)
        obj.rotation_euler = tuple(math.radians(a) for a in rot)
        scene.collection.objects.link(obj)
    cam_data = bpy.data.cameras.new("cam")
    cam_data.type = "ORTHO"
    cam = bpy.data.objects.new("cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    return scene, cam


def pose(arm, gap):
    if arm is None or gap == "-" or not os.path.exists(gap):
        return "rest pose (no animation file)"
    bpy.context.view_layer.objects.active = arm
    bpy.ops.import_file.import_gap(filepath=gap, armature_name=arm.name)
    name = os.path.splitext(os.path.basename(gap))[0] + "|BASE|0"
    act = bpy.data.actions.get(name)
    if act is None or act.frame_range[1] <= act.frame_range[0]:
        return "rest pose (no idle action)"
    if arm.animation_data is None:
        arm.animation_data_create()
    for t in arm.animation_data.nla_tracks:
        t.mute = True
    arm.animation_data.action = act
    bpy.context.scene.frame_set(int(act.frame_range[0] + 0.3 * (act.frame_range[1] - act.frame_range[0])))
    return "idle"


def upright(arm, posed=True):
    """A model that LIES sideways stands up: Eligor (PS0009) and Michael (PS0157) lay on their side in the rest pose AND in their idle,
    and the game shows them upright. Both must lie: the idle alone can really be flat (Cybele flies horizontally), the rest pose alone
    means nothing for a coffin or a king in a dome (Mot, King Frost, Isis stand up in their idle). "Lies" = the hips-to-head line points
    sideways or down; forward / back (a four-legged beast's head ahead of its hips) is left alone. With posed=False (--check, no
    animation loaded) the rest pose alone flags it. Returns a note or ""."""
    if arm is None:
        return ""
    root_name = "Bip01" if "Bip01" in arm.data.bones else "Bip01 Pelvis"
    if root_name not in arm.data.bones or "Bip01 Head" not in arm.data.bones:
        return ""
    bpy.context.view_layer.update()
    up = Vector((0, 0, 1))

    def lying(a, b):
        d = (arm.matrix_world @ b) - (arm.matrix_world @ a)
        if d.length < 1e-6:
            return None
        d.normalize()
        return None if d.angle(up) < math.radians(50) or (abs(d.y) >= abs(d.x) and d.z > -0.5) else d

    rest = lying(arm.data.bones[root_name].head_local, arm.data.bones["Bip01 Head"].head_local)
    if rest is None:
        return ""
    d = lying(arm.pose.bones[root_name].head, arm.pose.bones["Bip01 Head"].head) if posed else rest
    if d is None:
        return ""
    turn = d.rotation_difference(up).to_matrix().to_4x4()
    for o in bpy.data.objects:
        if o.parent is None and o.type in ("ARMATURE", "MESH", "EMPTY"):
            o.matrix_world = turn @ o.matrix_world
    bpy.context.view_layer.update()
    return f", turned upright ({math.degrees(d.angle(up)):.0f} degrees)"


def ignore_alpha():
    # the enemy textures' alpha is a MASK, not transparency: the colour is read as stored, never divided by the alpha — with it the
    # enemy Pixie came out exactly as the game draws her (blue boots; premultiplied, they were black: 2026-11-05)
    for img in bpy.data.images:
        img.alpha_mode = "CHANNEL_PACKED"
    for mat in bpy.data.materials:
        if not mat.use_nodes:
            continue
        for n in mat.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                for link in [l for l in mat.node_tree.links if l.to_socket == n.inputs["Alpha"]]:
                    mat.node_tree.links.remove(link)
                n.inputs["Alpha"].default_value = 1.0


def bounds(meshes):
    dg = bpy.context.evaluated_depsgraph_get()
    lo = Vector((1e9, 1e9, 1e9)); hi = Vector((-1e9, -1e9, -1e9))
    for o in meshes:
        ev = o.evaluated_get(dg)
        m = ev.to_mesh()
        if len(m.vertices):
            co = np.empty(len(m.vertices) * 3, dtype=np.float32)
            m.vertices.foreach_get("co", co)
            co = co.reshape(-1, 3) @ np.array(o.matrix_world)[:3, :3].T + np.array(o.matrix_world)[:3, 3]
            lo = Vector(np.minimum(np.array(lo), co.min(axis=0))); hi = Vector(np.maximum(np.array(hi), co.max(axis=0)))
        ev.to_mesh_clear()
    return lo, hi


def shoot(scene, cam, target, direction, scale, path):
    d = Vector(direction).normalized()
    cam.data.ortho_scale = scale
    cam.data.clip_end = scale * 40
    cam.location = target + d * scale * 10
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def sheet(cells, out):
    full = np.zeros((CELL * 2, CELL * 2, 4), dtype=np.float32)
    for k, path in enumerate(cells):
        img = bpy.data.images.load(path)
        px = np.array(img.pixels[:], dtype=np.float32).reshape(CELL, CELL, 4)
        bpy.data.images.remove(img)
        row, col = divmod(k, 2)
        full[(1 - row) * CELL:(2 - row) * CELL, col * CELL:(col + 1) * CELL] = px   # Blender's pixels start bottom-left
    img = bpy.data.images.new("sheet", CELL * 2, CELL * 2, alpha=True)
    img.pixels = full.ravel()
    img.filepath_raw = out
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def render(gmd, gap, out, opaque):
    clear()
    scene, cam = setup_scene()
    res = bpy.ops.import_file.import_gfs(filepath=gmd)
    if "FINISHED" not in res:
        raise RuntimeError(f"import {res}")
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if os.environ.get("CHECK_ONLY"):
        return "check" + upright(arm, posed=False)     # the rest pose flags it (no animation loaded, no pictures)
    how = pose(arm, gap)
    how += upright(arm)
    if opaque:
        ignore_alpha()
    # Both sides drawn and alpha CUT, not dithered: Robin Hood's cape came out white with back faces hidden and hashed alpha, the
    # game draws it dark navy (live, 2026-11-05, his battle Persona page); two-sided + a 0.1 cut showed it as the game does
    for mat in bpy.data.materials:
        mat.use_backface_culling = False
        if hasattr(mat, "blend_method"):
            mat.blend_method = "CLIP"
            mat.alpha_threshold = 0.1
    for o in bpy.data.objects:
        if o.type == "MESH" and any(k in o.name.lower() for k in NOT_THE_LOOK):
            o.hide_render = True
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and not o.hide_render]
    lo, hi = bounds(meshes)
    if hi.x < lo.x:
        raise RuntimeError("no geometry")
    center, size = (lo + hi) / 2, max(hi - lo)
    # Wings many times wider than the body (Satanael: ~35,000 against ~7,000) leave the body a speck: the front view keeps the whole,
    # the three-quarter and back views frame the body
    body = [o for o in meshes if "wing" not in o.name.lower()]
    body_center, body_size = center, size
    if body and len(body) < len(meshes):
        blo, bhi = bounds(body)
        if bhi.x >= blo.x and max(bhi - blo) * 3 < size:
            body_center, body_size = (blo + bhi) / 2, max(bhi - blo)
            how += ", side and back views framed on the body (huge wings)"
    head = None
    if arm is not None:
        hb = next((b for b in arm.pose.bones if b.name.endswith(" Head")), None)
        if hb is not None:
            head = arm.matrix_world @ hb.head
    height = hi.z - lo.z
    # (a head bone low in the body is still the face for a beast or a bird — Barong, Orthrus, Yatagarasu; King Frost's sits at the
    # padlock on his body and his close-up misses the face: his full views carry it)
    tmp = out[:-4]
    cells = []
    for name, d in (("front", (0, -1, 0)), ("front34", (0.7, -0.7, 0.15)), ("back", (0, 1, 0))):
        cells.append(f"{tmp}_{name}.png")
        c, s = (center, size) if name == "front" else (body_center, body_size)
        shoot(scene, cam, c, d, s * 1.1, cells[-1])
    scale = height * 0.35
    target = head + Vector((0, 0, scale * 0.15)) if head is not None else Vector((center.x, center.y, hi.z - height / 6))
    cells.append(f"{tmp}_head.png")
    shoot(scene, cam, target, (0, -1, 0), scale, cells[-1])
    sheet(cells, out)
    for c in cells:
        os.remove(c)
    return how


jobs = sys.argv[sys.argv.index("--") + 1]
for line in open(jobs, encoding="utf-8"):
    parts = line.rstrip("\r\n").split("\t")
    if len(parts) != 4:
        continue
    gmd, gap, out, opaque = parts
    try:
        how = render(gmd, gap, out, opaque == "1")
        print("SHEET", out, how, flush=True)
    except Exception as ex:
        print("FAILED", gmd, f"{type(ex).__name__}: {ex}", flush=True)
        traceback.print_exc()
