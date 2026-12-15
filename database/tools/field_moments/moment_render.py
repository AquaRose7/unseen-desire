r"""BLENDER side of render_moments.py: draw each SHOT of a field moment from its camera, picture by picture through its animations.

blender -b --factory-startup --python moment_render.py -- <job.json>
job: {"field": [GFS...], "texdir", "frames_dir", "shots": [{"name", "camera": [x,y,z,qx,qy,qz,qw], "fovy",
       "people": {var: {"gmd", "pos", "roty"}}, "residents": [{"gmd", "pos", "roty"}], "plays": [{"who", "gap", "action", "index"}]}]}
Writes <frames_dir>/<shot>_<k>.png and <frames_dir>/manifest.json {shot: [{"png", "label"}]}.
Game (x, y, z), y up -> Blender (x, -z, y): a placed model C @ M @ C^-1, the camera C @ M (both look down their local -Z, up +Y).
Everything drawn UNLIT (its texture's colour): the field textures carry their own baked light; a character is drawn the same way so
both read alike. One picture per second of an animation, at least 3, at most 12 (Haru, 2026-11-28)."""
import bpy, sys, os, json, math
from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, r"D:\Downloads\persona_render\addon")
import BlenderToolsForGFS
BlenderToolsForGFS.register()

job = json.load(open(sys.argv[sys.argv.index("--") + 1], encoding="utf-8"))
C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
HIDE = ("atari", "cam_hit", "camera_", "eff", "shadow", "jimen", "colli", "hit_", "blur_")
PLACE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "place_render")
TEXSRC = r"D:\P5R_Extracted\BASE\MODEL\FIELD_TEX\TEXTURES"
FPS = 30.0

# ---- the field, its textures (as place_render\field_render.py) ----
for g in job["field"]:
    bpy.ops.import_file.import_gfs(filepath=g)
LAYOUT_HOLDERS = {}
# LAYOUT rows (render_moments.field_rows): a Palace's room sections, their laid-out models, the FBN's placed objects - each under a holder
# carrying its game matrix (3 x 4): world = C @ M @ C^-1, as place_render\field_render.py's LAYOUT
for row in job.get("layout", []):
    before = set(bpy.data.objects)
    try:
        bpy.ops.import_file.import_gfs(filepath=row["model"])
    except Exception as e:
        print("NOTE layout failed", row["name"], e); continue
    new = [o for o in bpy.data.objects if o not in before]
    holder = bpy.data.objects.new("layout_" + row["name"], None)
    bpy.context.scene.collection.objects.link(holder)
    LAYOUT_HOLDERS.setdefault(row["name"], []).append(holder)
    holder.matrix_world = C @ Matrix([row["m"][0], row["m"][1], row["m"][2], [0, 0, 0, 1]]) @ C.inverted()
    for o in new:
        if o.parent is None:
            o.parent = holder
field_objs = set(bpy.data.objects)
INDEX = {}
for line in open(os.path.join(PLACE, "tex_index.tsv"), encoding="utf-8"):
    n_, arc, off, size = line.split()
    INDEX.setdefault(n_, (arc, int(off), int(size)))
texdir = job["texdir"]; os.makedirs(texdir, exist_ok=True)


def fetch(key):
    if key not in INDEX:
        return False
    arc, off, size = INDEX[key]
    with open(os.path.join(TEXSRC, arc), "rb") as r:
        r.seek(off); data = r.read(size)
    open(os.path.join(texdir, key), "wb").write(data)
    return True


UNLIT = set()


def unlit(mat):
    if not mat.use_nodes or mat.name in UNLIT:
        return
    UNLIT.add(mat.name)
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is None:
        return
    src = next((l.from_socket for l in nt.links if l.to_socket == bsdf.inputs["Base Color"]), None)
    em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
    if src is not None:
        nt.links.new(src, em)
    else:
        em.default_value = bsdf.inputs["Base Color"].default_value
    bsdf.inputs["Emission Strength"].default_value = 1.0
    bsdf.inputs["Base Color"].default_value = (0, 0, 0, 1)
    mat.use_backface_culling = False
    if hasattr(mat, "blend_method"):
        mat.blend_method = "CLIP"; mat.alpha_threshold = 0.3


loaded = {}
for mat in bpy.data.materials:
    if not mat.use_nodes:
        continue
    for n in mat.node_tree.nodes:
        if n.type == "TEX_IMAGE" and n.image is not None and not n.image.has_data:
            key = n.image.name.split(".dds")[0].lower() + ".dds"
            p = os.path.join(texdir, key)
            if os.path.exists(p) or fetch(key):
                loaded.setdefault(key, bpy.data.images.load(p, check_existing=True)); n.image = loaded[key]
for o in field_objs:
    if o.type != "MESH":
        continue
    has_img = any(s.material and s.material.use_nodes and any(n.type == "TEX_IMAGE" and n.image for n in s.material.node_tree.nodes)
                  for s in o.material_slots)
    if o.name.lower().startswith(HIDE) or not has_img:
        o.hide_render = True
    for s in o.material_slots:
        if s.material:
            unlit(s.material)

scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE_NEXT"
scene.render.image_settings.file_format = "PNG"
scene.view_settings.view_transform = "Standard"
scene.render.resolution_x, scene.render.resolution_y = 640, 360   # the sheet's own size
world = bpy.data.worlds.new("w"); scene.world = world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.05, 0.1, 1)
cd = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cd)
scene.collection.objects.link(cam); scene.camera = cam
cd.sensor_fit = "VERTICAL"; cd.clip_start = 5; cd.clip_end = 100000


OWN_ACTIONS = {}     # armature name -> {k: action}: an OBJECT model's own animations ("M051_130|BASE|k"), made by its import


def place_model(gmd, pos, roty, m=None):
    before = set(bpy.data.objects)
    acts_before = set(bpy.data.actions.keys())
    bpy.ops.import_file.import_gfs(filepath=gmd)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.type == "MESH":
            if any(k in o.name.lower() for k in HIDE):
                o.hide_render = True
            for s in o.material_slots:
                if s.material:
                    unlit(s.material)
    holder = bpy.data.objects.new("holder", None); scene.collection.objects.link(holder)
    if m is not None:
        holder.matrix_world = C @ Matrix([m[0], m[1], m[2], [0, 0, 0, 1]]) @ C.inverted()
    else:
        holder.matrix_world = C @ Matrix.Translation(Vector(pos)) @ Matrix.Rotation(math.radians(roty), 4, "Y") @ C.inverted()
    for o in new:
        if o.parent is None:
            o.parent = holder
    new.append(holder)
    arm = next((o for o in new if o.type == "ARMATURE"), None)
    if arm is not None:
        own = {}
        for a in bpy.data.actions.keys():
            if a not in acts_before and "|BASE|" in a and a.rsplit("|", 1)[1].isdigit():
                own[int(a.rsplit("|", 1)[1])] = bpy.data.actions[a]
        OWN_ACTIONS[arm.name] = own
    return new, arm


def action_of(arm, gap, k):
    """The k-th BASE action of a pack on this armature (imported once per armature)."""
    base = os.path.splitext(os.path.basename(gap))[0]
    key = f"{arm.name}:{base}"
    if key not in imported:
        before = set(bpy.data.actions.keys())
        bpy.context.view_layer.objects.active = arm
        bpy.ops.import_file.import_gap(filepath=gap, armature_name=arm.name)
        imported[key] = {a.split("|")[-1]: a for a in bpy.data.actions.keys() if a not in before and "|BASE|" in a}
    name = imported[key].get(str(k))
    return bpy.data.actions.get(name) if name else None


def base_pack(gmd):
    """A model's BASE field set (MDL_ANIM indices 0 - 59): BF<char>_<model minor>.GAP (Joker's prison model C0001_101 -> BF0001_101,
    the thief C0001_051 -> BF0001_051), else the people's BF<char>_200 (Igor, the twins). 2026-11-28, from the files' names: the
    game's own lookup is not read yet."""
    name = os.path.basename(gmd)
    char, minor = name[1:5], name[6:9]
    for n in (minor, "200"):
        gap = os.path.join(os.path.dirname(gmd), "FIELD", f"BF{char}_{n}.GAP")
        if os.path.exists(gap):
            return gap
    return None


def playable(act):
    return act is not None and act.frame_range[1] > act.frame_range[0]


def idle_of(arm, gmd, base=None):
    """A person's standing idle: their base set's action 0 (the rest pose is a T)."""
    gap = base or base_pack(gmd)
    a = action_of(arm, gap, 0) if gap else None
    return a if playable(a) else None


def play_action(arm, gmd, pack, index, base=None):
    """MDL_ANIM's index on a model: below the size of its BASE set it plays from that set; from there on from the pack an
    add-motion clone brought (FLD_MODEL_CLONE_ADDMOTION), its (index - size)-th action. The base set holds 60 for the party
    (BF0001_*), 30 for the people (BF1002_200: the twins' MDL_ANIM(clone, 30) at the Velvet door = AF1002_030's first)."""
    base = base or base_pack(gmd)
    size = 0
    if base:
        action_of(arm, base, 0)
        size = len(imported[f"{arm.name}:{os.path.splitext(os.path.basename(base))[0]}"])
    if not size:
        size = 60 if os.path.basename(gmd)[1:3] == "00" else 30
    if pack and index >= size:
        return action_of(arm, pack, index - size)
    return action_of(arm, base, index) if base else None


def camera_from_file(gmd):
    """A camera FILE (FLD_CAMERA_READ: CAMERA\\FIELD\\FCMRmmmm_nnn_kkk.GMD), placed against the object its helper names - drawn in
    that object's own frame (the object at the origin). Its lens is the file's. Returns the imported objects (removed after)."""
    before = set(bpy.data.objects)
    bpy.ops.import_file.import_gfs(filepath=gmd)
    new = [o for o in bpy.data.objects if o not in before]
    src = next(o for o in new if o.type == "CAMERA")
    cam.matrix_world = src.matrix_world.copy()
    cd.sensor_fit, cd.sensor_width, cd.sensor_height, cd.lens = src.data.sensor_fit, src.data.sensor_width, src.data.sensor_height, src.data.lens
    print("NOTE camera", os.path.basename(gmd), "lens", round(cd.lens, 2), "at", tuple(round(v) for v in cam.matrix_world.translation))
    return new


def drive(arm, act):
    """The armature plays <act> alone: the importer's NLA tracks would otherwise take over once the action is unset."""
    ad = arm.animation_data or arm.animation_data_create()
    for tr in list(ad.nla_tracks):
        ad.nla_tracks.remove(tr)
    ad.action = act


def pose_at(arm, act, t):
    """Pose one armature at its own time, then keep that pose with NO animation data (a later frame_set does not move it: the
    frame change flushed the animated values into the pose bones)."""
    if arm is None or act is None:
        return
    drive(arm, act)
    scene.frame_set(int(round(t)))
    arm.animation_data_clear()


FOLLOW = {"side": Vector((0, 1, 0))}


def pelvis_of(arm):
    b = next((b for b in arm.pose.bones if b.name.endswith("Pelvis")), None) or next(iter(arm.pose.bones), None)
    return arm.matrix_world @ b.head if b is not None else arm.matrix_world.translation


def follow(arm):
    """A camera 4.5 m to the side of the body, level with it: each picture shows the pose large (a special hook's flight is 50 m)."""
    at = pelvis_of(arm)
    eye = at + FOLLOW["side"] * 450 + Vector((0, 0, 60))
    cam.location = eye
    cam.rotation_euler = (at - eye).to_track_quat("-Z", "Y").to_euler()
    return at


def frame_path(arm_acts):
    """Aim the camera at everything the bodies pass through: the heads and pelvises sampled every 4 frames of their actions, a box
    around them, the camera to the side of its longest floor direction, back far enough for a 60 degree view to hold it all."""
    pts = []
    for arm, act in arm_acts:
        if arm is None:
            continue
        drive(arm, act)
        a0, a1 = act.frame_range
        for f in range(int(a0), int(a1) + 1, 4):
            scene.frame_set(f)
            for b in arm.pose.bones:
                if b.name.endswith(("Head", "Pelvis")):
                    pts.append(arm.matrix_world @ b.head)
        arm.animation_data_clear()
    if not pts:
        return
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centre = (lo + hi) / 2
    ext = hi - lo
    side = Vector((0, 1, 0)) if ext.x >= ext.y else Vector((1, 0, 0))     # across the longer floor extent
    FOLLOW["side"] = side
    size = max(ext.length, 200.0)
    eye = centre + side * (size * 1.1 + 250) + Vector((0, 0, size * 0.15 + 60))
    cam.location = eye
    cam.rotation_euler = (centre - eye).to_track_quat("-Z", "Y").to_euler()
    cd.sensor_fit = "VERTICAL"
    cd.angle_y = math.radians(60)
    print("NOTE frame", [round(v) for v in centre], "size", round(size))


imported = {}
frames_dir = job["frames_dir"]; os.makedirs(frames_dir, exist_ok=True)
manifest = {}
for sh in job["shots"]:
    hidden = []
    try:
        made = []
        objs, arms, gmds = [], {}, {}
        hidden, bases = [], {}
        for tag in sh.get("hide", []):                  # an animated object's still copy in the room
            for hd in LAYOUT_HOLDERS.get(tag, []):
                for ch in [hd] + list(hd.children_recursive):
                    if not ch.hide_render:
                        ch.hide_render = True; hidden.append(ch)
        for var, p in sh["people"].items():
            o, a = place_model(p["gmd"], p["pos"], p["roty"], p.get("m")); objs += o; arms[var] = a; gmds[var] = p["gmd"]
            if p.get("base"):
                bases[var] = p["base"]
        for i, r in enumerate(sh["residents"]):
            o, a = place_model(r["gmd"], r["pos"], r["roty"]); objs += o; arms[f"res{i}"] = a; gmds[f"res{i}"] = r["gmd"]
        hold = {}
        for var, a in arms.items():
            act = idle_of(a, gmds[var], bases.get(var)) if a is not None else None
            hold[var] = (act, act.frame_range[0] if act else 0)
            pose_at(a, *hold[var])
        if sh.get("camera_gmd"):
            objs += camera_from_file(sh["camera_gmd"])
        else:
            x, y, z, qx, qy, qz, qw = sh["camera"]
            cam.matrix_world = C @ Matrix.Translation(Vector((x, y, z))) @ Quaternion((qw, qx, qy, qz)).to_matrix().to_4x4()
            cd.sensor_fit = "VERTICAL"
            cd.angle_y = math.radians(sh["fovy"])
        plays = []
        for p in sh["plays"]:
            arm = arms.get(p["who"])
            if p.get("own"):
                act = OWN_ACTIONS.get(arm.name, {}).get(p["index"]) if arm else None
            else:
                act = play_action(arm, gmds.get(p["who"], ""), p.get("pack") or p.get("gap"), p["index"], bases.get(p["who"])) if arm else None
            if not playable(act):
                print("NOTE", sh["name"], "animation", p["index"], "of", p["who"], "is empty - drawn as the idle")
            elif not any(q["who"] == p["who"] and a is act for q, a in plays):
                plays.append((p, act))      # the same animation again on the same person (a loop re-started) adds no picture
        if not plays:
            path = os.path.join(frames_dir, f"{sh['name']}_0.png")
            scene.render.filepath = path; bpy.ops.render.render(write_still=True)
            made.append({"png": path, "label": "still"})
        if plays and sh.get("auto_frame"):
            # no camera of the game's (a special grappling hook): stand the camera to the side of the path the body really takes
            frame_path([(arms[p["who"]], act) for p, act in plays])
        if plays and sh.get("together"):
            # the script starts these on the same frame (the Velvet Room entry: Joker, the wardens): one clock for all
            span = max(act.frame_range[1] - act.frame_range[0] for _, act in plays)
            n = max(3, min(12, math.ceil(span / FPS)))
            for i in range(n):
                t = span * i / (n - 1)
                for p, act in plays:
                    a0, a1 = act.frame_range
                    pose_at(arms[p["who"]], act, min(a0 + t, a1))
                if sh.get("follow"):
                    at = follow(arms[plays[0][0]["who"]])
                    print("NOTE path", sh["name"], f"{t / FPS:.1f}s", "at", [round(at.x), round(-at.y), round(at.z)], "(game x, z, height)")
                path = os.path.join(frames_dir, f"{sh['name']}_t{i}.png")
                scene.render.filepath = path; bpy.ops.render.render(write_still=True)
                made.append({"png": path, "label": f"together {t / FPS:.1f}s"})
            plays = []
        for k, (p, act) in enumerate(plays):
            arm = arms.get(p["who"])
            for var, a in arms.items():        # everyone else holds where they are
                if var != p["who"]:
                    pose_at(a, *hold[var])
            a0, a1 = act.frame_range
            n = max(3, min(12, math.ceil((a1 - a0) / FPS)))
            drive(arm, act)
            for i in range(n):
                t = a0 + (a1 - a0) * i / (n - 1)
                scene.frame_set(int(round(t)))
                path = os.path.join(frames_dir, f"{sh['name']}_{k}_{i}.png")
                scene.render.filepath = path; bpy.ops.render.render(write_still=True)
                made.append({"png": path, "label": f"{k + 1}. {act.name.split('|')[0]}#{act.name.split('|')[-1]} {(t - a0) / FPS:.1f}s"})
            arm.animation_data_clear()
            hold[p["who"]] = (act, a1)
        manifest[sh["name"]] = made
    except Exception as e:
        import traceback; traceback.print_exc()
        print("FAILED", sh["name"], e)
    finally:
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)
        for ch in hidden:
            ch.hide_render = False
json.dump(manifest, open(os.path.join(frames_dir, "manifest.json"), "w", encoding="utf-8"), indent=1)
print("DONE")
