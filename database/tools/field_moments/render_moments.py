r"""Draw field moments (moments.py's JSON) as picture sheets, for writing their descriptions.

  python -X utf8 render_moments.py <Fmmm_nnn.json> <out dir> [--proc NAME[,NAME]] [--when 11931=1,171=0] [--fovy 45]

Each moment is played through in the chosen VARIANT (--when: the script flags to take as set / clear; a flag not given counts as 0,
a step under a non-flag test "?" is kept) into SHOTS: a shot starts at a fixed camera (FLD_CAMERA_LOCK_INTERP / SET_FIXED, or the
hit's N_CAM_..._SET) and holds the people placed and the animations started under it. Blender (moment_render.py) draws each
animation from the shot's camera: one picture per second of it, at least 3, at most 12 (Haru, 2026-11-28: "for long animations
3 shots won't be enough"). Writes <out>\<script>_<proc>[_<when>]_shot<k>.png (a sheet, each picture labelled with the animation
and its second) and prints SHEET / SKIP lines. The people a field keeps standing (the Velvet Room's twins and Igor) come from
RESIDENTS below: their place from the field's FBN, their model from the script's own FLD_NPC_SEARCH_RESHND pairing."""
import glob, json, math, os, re, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
import dungeon_map as dm           # the Palace maps' room sections (place_render\render_palace.py's assembly)
import layout_models as lm
import placed_objects as po        # FBN block 18: the placed objects (model, place, turn, object id)
EXTRACT = r"D:\P5R_Extracted\BASE"
BLENDER = r"D:\Downloads\persona_render\blender\blender-4.2.23-windows-x64\blender.exe"
CHAR = r"D:\P5R_Extracted\BASE\MODEL\CHARACTER"
FIELD_TEX = r"D:\P5R_Extracted\BASE\MODEL\FIELD_TEX"

# Who stands in a field before any script moves them: (character model, game x, y, z, facing). The Velvet Room (F010_003):
# FINI_010_003 SUB_NPC_SetUp pairs C1002 (Caroline) with FBN npc 200 and C1001 (Justine) with 211, both turned 180; FBN block 14:
# 200 at (86.6, 0, 634.9), 211 at (-89.3, 0, 626.9), 500 at (-110, 0, 580) = Igor (C2001, the bust-up 201 his lines use).
# Lavenza (C2013) takes the twins' place once 11931 is set.
RESIDENTS = {
    "F010_003": [
        {"gmd": "1002/C1002_000_00.GMD", "pos": [86.6, 0.0, 634.9], "roty": 180, "unless": "11931=1"},
        {"gmd": "1001/C1001_000_00.GMD", "pos": [-89.3, 0.0, 626.9], "roty": 180, "unless": "11931=1"},
        {"gmd": "2013/C2013_000_00.GMD", "pos": [-89.3, 0.0, 626.9], "roty": 180, "if": "11931=1"},
        {"gmd": "2001/C2001_000_00.GMD", "pos": [-110.0, 0.0, 580.0], "roty": 0},
    ],
}

# The party by SLOT (FLD_PC_GET_RESHND(n)): the default order Joker, Ryuji, Morgana, Ann (Kamoshida's Palace; the drawing only:
# who stands in which slot depends on the player's party - a description names who the picture and the lines show, 2026-11-28).
PARTY_SLOTS = {0: 1, 1: 2, 2: 3, 3: 4}


def party_model(field, char):
    """A party member's model: the thief outfit (C<char>_051) in a Palace or Mementos, else Joker's place model / the member's _001."""
    if char == 1:
        return pc_model(field)
    major = int(field[1:4])
    minor = "051" if 150 <= major < 200 else "001"
    path = f"{char:04d}/C{char:04d}_{minor}_00.GMD"
    return path if os.path.exists(os.path.join(CHAR, path)) else None


_NPC = None


def npc_model(field, npcid):
    """An NPC table row's model (FLD_NPCID_SEARCH_RESHND(2)): resource/resrcNpcTbl.bin, 28-byte BIG-endian rows: + 0x00 the npcid,
    + 0x04 the character, + 0x06 the model variant byte, + 0x07 the sub (the loader FUN_141560D70 swaps the words; the search
    FUN_1508A0D30 reads them - RE §145). Variant 0 = by the place and clothes (the game computes it): the party's place model, else _000.
    340 = Morgana C0003_051, 3048 / 3049 = Shadow Kamoshida C2101_051, 1000 = Justine C1001_000."""
    global _NPC
    if _NPC is None:
        import struct
        _NPC = {}
        d = open(os.path.join(EXTRACT, "RESOURCE", "RESRCNPCTBL.BIN"), "rb").read()
        for i in range(len(d) // 28):
            r = d[i * 28:(i + 1) * 28]
            _NPC.setdefault(struct.unpack_from(">H", r, 0)[0], (struct.unpack_from(">H", r, 4)[0], r[6], r[7],
                                                               struct.unpack_from(">H", r, 20)[0], struct.unpack_from(">H", r, 22)[0]))
    row = _NPC.get(npcid)
    if row is None:
        return None
    char, minor, sub = row[:3]
    if minor == 0 and 1 <= char <= 10:
        return party_model(field, char)
    path = f"{char:04d}/C{char:04d}_{minor:03d}_{sub:02d}.GMD"
    if not os.path.exists(os.path.join(CHAR, path)):
        path = f"{char:04d}/C{char:04d}_000_00.GMD"
    return path if os.path.exists(os.path.join(CHAR, path)) else None


def npc_place(field, npcid):
    """Where an NPC stands before a script moves it: its row in the field's NPC table (FIELD/NPC/FNTmmm_nnn_00.BIN, 0x74-byte
    little-endian rows: + 0x00 the FBN id, + 0x02 the npcid - RE §57g) -> the FBN people block (14) entry with that id -> its first
    path node. None when the field does not list it."""
    import struct
    fnt = os.path.join(EXTRACT, "FIELD", "NPC", f"FNT{field[1:]}_00.BIN")
    fbn = os.path.join(EXTRACT, "FIELD", "DATA", f"{field}_00.FBN")
    if not (os.path.exists(fnt) and os.path.exists(fbn)):
        return None
    d = open(fnt, "rb").read()
    ids = [struct.unpack_from("<HH", d, i * 0x74) for i in range(len(d) // 0x74)]
    fbn_id = next((f for f, n in ids if n == npcid), None)
    if fbn_id is None:
        return None
    b, o = open(fbn, "rb").read(), 0
    while o + 16 <= len(b):
        typ, ver, size, lo = struct.unpack_from(">IIII", b, o)
        if size < 16:
            break
        if typ == 14 and lo:
            body = b[o + 16:o + size]
            n, k = struct.unpack_from(">i", body, 0)[0], 16
            for _ in range(n):
                nid, pn = struct.unpack_from(">h", body, k + 0x1C)[0], struct.unpack_from(">h", body, k + 0x2C)[0]
                if nid == fbn_id and pn > 0:
                    return list(struct.unpack_from(">fff", body, k + 0x30))
                k += 0x30 + pn * 12
        o += size
    return None


def npc_packs(npcid):
    """An NPC row's motion: word 10 (+ 0x14) = its BASE set BF<char>_<n>, word 11 (+ 0x16) = its added pack AF<char>_<n> (Morgana 340:
    BF0003_300; Shadow Kamoshida 3048: BF2101_051 + AF2101_252, 3049: + AF2101_250; Justine 1000: BF1001_200). (base, pack) paths, None
    where the file is not there."""
    if _NPC is None:
        npc_model("F000_000", npcid)
    row = (_NPC or {}).get(npcid)
    if row is None:
        return None, None
    char, b, a = row[0], row[3], row[4]
    base = os.path.join(CHAR, f"{char:04d}", "FIELD", f"BF{char:04d}_{b:03d}.GAP")
    pack = os.path.join(CHAR, f"{char:04d}", "FIELD", f"AF{char:04d}_{a:03d}.GAP")
    return (base if b and os.path.exists(base) else None), (pack if a and os.path.exists(pack) else None)


def mat_of(pos, q):
    """A game placement (position, quaternion x y z w) as a 3 x 4 matrix (place_render's LAYOUT rows)."""
    x, y, z, w = q
    R = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
         [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
         [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    return [R[i] + [pos[i]] for i in range(3)]


def mul(A, B):
    R = [[sum(A[i][k] * B[k][j] for k in range(3)) for j in range(3)] for i in range(3)]
    t = [sum(A[i][k] * B[k][3] for k in range(3)) + A[i][3] for i in range(3)]
    return [R[i] + [t[i]] for i in range(3)]


def layout_nodes_with_res(stem):
    """layout_models.layout_nodes with each node's fldLayoutOfModel_resId (the number a script's object id carries)."""
    path = os.path.join(lm.MODELS, stem + "_0.GFS")
    if not os.path.exists(path):
        return []
    d = open(path, "rb").read()
    out, seen, p = [], set(), d.find(lm.KEY)
    while p >= 0:
        s0, name, props = lm.node_header_before(d, p)
        if s0 >= 0 and s0 not in seen:
            seen.add(s0)
            major, minor = props.get("fldLayoutOfModel_major"), props.get("fldLayoutOfModel_minor")
            if isinstance(major, int) and isinstance(minor, int):
                cond = {k[len("fldLayoutOfModel_"):]: v for k, v in props.items() if k.startswith("fldLayoutOfModel_if_")}
                res = props.get("fldLayoutOfModel_resId")
                out.append((name, major, minor, lm.world_matrix(d, s0), cond, res if isinstance(res, int) else None))
        p = d.find(lm.KEY, p + 1)
    return out


def field_rows(field):
    """What a field's drawing is made of, as LAYOUT rows {name, model, m}: a PALACE field's room sections and their laid-out models
    (FIELD\MAP\Dmmm_nnn.MAP, as render_palace.py), else the field's own sections (FIELD_TEX\Fmmm_nnn_*.GFS, identity); then the FBN's
    placed objects. And the OBJECTS a script names (FLD_OBJ_CNV_RESHND): {id: {model, m, pos, yaw}} - 64000 + n = an FBN block 18 entry
    (its u16 id 0xFA00 | n); 1600 + n = the laid-out model whose fldLayoutOfModel_resId is n in the field's room sections (unique
    across them: 151_2's lock door resId 6 = 1606, its painting 13 = 1613; RE §145)."""
    rows, objects = [], {}
    def put(oid, path, m):
        objects.setdefault(oid, {"model": path, "m": m, "pos": [m[0][3], m[1][3], m[2][3]],
                                 "yaw": math.degrees(math.atan2(m[0][2], m[2][2]))})
    mp = os.path.join(EXTRACT, "FIELD", "MAP", "D" + field[1:] + ".MAP")
    I = [[1, 0, 0, 0], [0, 1, 0, 0], [0, 0, 1, 0]]
    if os.path.exists(mp):
        rooms, step = dm.read_map(mp)
        for r in rooms:
            a = math.radians(90 * r["turns"])
            c, sn = round(math.cos(a), 6), round(math.sin(a), 6)
            P = [[c, 0, sn, (r["gx"] - 60) * step], [0, 1, 0, 0], [-sn, 0, c, (r["gy"] - 60) * step]]
            for g in sorted(glob.glob(os.path.join(FIELD_TEX, r["model"] + "_*.GFS"))):
                rows.append({"name": os.path.basename(g)[:-4], "model": g, "m": P})
            for name, major, minor, M, cond, res in layout_nodes_with_res(r["model"]):
                if any(v in (0, b"\x00") for k, v in cond.items() if not k.startswith("if_")):
                    continue
                path = os.path.join(lm.MODELS, "OBJECT", "M%03d_%03d.GMD" % (major, minor))
                W = mul(P, [list(M[0]), list(M[1]), list(M[2])])
                if res is not None:
                    put(1600 + res, path, W)
                    put(res, path, W)          # the same field's scripts also name it by the bare resId (151_2's shelf: 65)
                if os.path.exists(path):
                    rows.append({"name": f"obj{1600 + res}" if res is not None else f"{r['model']}:{name}", "model": path, "m": W})
    else:
        for g in sorted(glob.glob(os.path.join(FIELD_TEX, field + "_*.GFS"))):
            rows.append({"name": os.path.basename(g)[:-4], "model": g, "m": I})
    for fbn in sorted(glob.glob(os.path.join(EXTRACT, "FIELD", "DATA", field + "_*.FBN"))):
        for major, minor, pos, q, oid in po.fbn_objects_with_ids(fbn):
            path = os.path.join(FIELD_TEX, "OBJECT", "M%03d_%03d.GMD" % (major, minor))
            put(oid, path, mat_of(pos, q))
            if os.path.exists(path):
                rows.append({"name": f"obj{oid}", "model": path, "m": mat_of(pos, q)})
    return rows, objects


# Joker's model by place (the drawing only: a description names no everyday clothes on a moment that plays any day).
def pc_model(field):
    major = int(field[1:4])
    if field == "F010_003":
        return "0001/C0001_101_00.GMD"          # the striped prison uniform and shackles (render 2026-11-28; check on a screenshot)
    if 150 <= major < 200:
        return "0001/C0001_051_00.GMD"          # the thief outfit
    return "0001/C0001_002_00.GMD"              # the school blazer


def holds(term, flags):
    """A story flag term ("11931=1") against the variant's flags; a choice ("sel:...") or an unknown test ("?...") is taken as held."""
    m = re.match(r"^(\d+)=(\d)$", term)
    if not m:
        return True
    return flags.get(int(m.group(1)), 0) == int(m.group(2))


def shots_of(moment, field, flags, objects=None):
    actors = moment["actors"]
    objects = objects or {}
    def obj_of(var):
        who = actors.get(var, {}).get("who", "")
        if who.startswith("obj:") and who[4:].isdigit():
            return objects.get(int(who[4:]))
        return None
    def value(v):
        """A number, or a coordinate the script reads off an object (FLD_MODEL_GET_X_TRANSLATE(obj) ...), else None."""
        if isinstance(v, (int, float)):
            return float(v)
        if isinstance(v, list) and len(v) == 2 and (o := obj_of(v[1])):
            if v[0] in ("x_of", "y_of", "z_of"):
                return float(o["pos"]["xyz".index(v[0][0])])
            if v[0] == "roty_of":
                return o["yaw"]
        return None
    def body(var):                                  # a clone plays on its base model
        a = actors.get(var, {})
        return a.get("base", var) if a.get("who", "").startswith("clone:") else var
    def model(var):
        a = actors.get(body(var), {})
        who = a.get("who", "")
        if who == "pc:0" or who == "party:1":
            return pc_model(field)
        if who.startswith("member:") and who[7:].isdigit() and int(who[7:]) in PARTY_SLOTS:   # event_member_setup's members 1 - 3
            return party_model(field, PARTY_SLOTS[int(who[7:])])
        if who.startswith("pc:") and who[3:].isdigit() and int(who[3:]) in PARTY_SLOTS:
            return party_model(field, PARTY_SLOTS[int(who[3:])])
        if who.startswith("party:") and who[6:].isdigit():
            return party_model(field, int(who[6:]))
        if who.startswith("char:"):
            return f"{who[5:9]}/{who[5:]}.GMD"
        if who.startswith("npcid:") and who[6:].isdigit():
            return npc_model(field, int(who[6:]))
        return None
    state, shots, cur, fovy = {}, [], None, None
    for s in moment["steps"]:
        if not all(holds(t, flags) for t in s["when"]):
            continue
        op = s["op"]
        if op == "camera" and not s["computed"]:
            cur = {"camera": s["pos"] + s["quat"], "fovy": fovy, "plays": [], "lines": [], "people": {}}
            shots.append(cur)
        elif op == "fovy" and isinstance(s["value"], float):
            fovy = s["value"]
            if cur: cur["fovy"] = fovy
        elif op == "free":
            cur = None
        elif op == "place" and None not in (pos := [value(x) for x in s["pos"]]):
            state.setdefault(body(s["actor"]), {})["pos"] = pos
        elif op == "rotate" and (ry := value(s["roty"])) is not None:
            state.setdefault(body(s["actor"]), {})["roty"] = ry
        elif op == "anim" and cur is not None and s["index"] is not None and (o := obj_of(body(s["actor"]))) and os.path.exists(o["model"]):
            # an OBJECT the script plays (a door, the painting, a lever): its own model's animation by number, the still copy hidden
            b = body(s["actor"])
            cur["people"][b] = {"gmd": o["model"], "m": o["m"], "pos": o["pos"], "roty": o["yaw"]}
            cur.setdefault("hide", []).append("obj" + actors[b]["who"][4:])
            cur["plays"].append({"who": b, "own": True, "index": s["index"]})
        elif op == "anim" and cur is not None and s["index"] not in (0, None):
            b = body(s["actor"])
            st = state.get(b, {})
            gmd = model(s["actor"])
            a = actors.get(s["actor"], {})
            pack = a.get("gap")                     # an add-motion clone's pack; the Blender side picks base set or pack by the index
            if "pos" not in st and actors.get(b, {}).get("who", "").startswith("npcid:"):
                at = npc_place(field, int(actors[b]["who"][6:]))      # an NPC the script does not move stands at its own place
                if at:
                    st = state.setdefault(b, {"roty": 0.0})
                    st["pos"] = at
            if gmd is None or "pos" not in st:
                cur.setdefault("skipped", []).append(f"{s['actor']} anim {s['index']}: " + ("no model" if gmd is None else "no place"))
                continue
            person = {"gmd": os.path.join(CHAR, gmd), "pos": st["pos"], "roty": st.get("roty", 0.0)}
            bwho = actors.get(b, {}).get("who", "")
            if bwho.startswith("npcid:"):                 # an NPC moves by its own table row's packs
                nbase, npack = npc_packs(int(bwho[6:]))
                if nbase:
                    person["base"] = nbase
                pack = pack or npack
            cur["people"][b] = person
            cur["plays"].append({"who": b, "pack": pack, "index": s["index"]})
        elif op == "msg" and cur is not None:
            cur["lines"].append(f"{s['speaker'] or '-'}: {s['text']}")
    for sh in shots:
        sh["residents"] = [dict(r, gmd=os.path.join(CHAR, r["gmd"])) for r in RESIDENTS.get(field, [])
                           if (("if" not in r or holds(r["if"], flags)) and ("unless" not in r or not holds(r["unless"], flags)))]
    return shots


def main():
    args = sys.argv[1:]
    src, out = args[0], os.path.abspath(args[1])
    os.makedirs(out, exist_ok=True)
    if src.endswith(".job.json"):
        # a HAND-BUILT job (jobs\*.job.json): a moment the scripts stage against an object, drawn in that object's frame (the
        # Velvet Room entry: its camera file and its people at the door) - the shots as moment_render.py takes them
        hand = json.load(open(src, encoding="utf-8"))
        for sh in hand["shots"]:
            for p in list(sh["people"].values()) + sh.get("residents", []):
                p["gmd"] = os.path.join(CHAR, p["gmd"])
            for p in sh["plays"]:
                if p.get("pack"):
                    p["pack"] = os.path.join(CHAR, p["pack"])
            sh.setdefault("residents", [])
            sh.setdefault("fovy", 45.0)
        return run_blender(hand.get("field", []), hand["shots"], out)
    field = os.path.splitext(os.path.basename(src))[0]
    procs = set(args[args.index("--proc") + 1].split(",")) if "--proc" in args else None
    when = args[args.index("--when") + 1] if "--when" in args else ""
    flags = {int(k): int(v) for k, v in (t.split("=") for t in when.split(",") if t)}
    fovy = float(args[args.index("--fovy") + 1]) if "--fovy" in args else 45.0
    jobs = []
    rows, objects = field_rows(field)
    for m in json.load(open(src, encoding="utf-8")):
        if procs and m["proc"] not in procs:
            continue
        for k, sh in enumerate(shots_of(m, field, flags, objects)):
            name = f"{m['script']}_{m['proc']}" + (f"_{when.replace('=', '-').replace(',', '_')}" if when else "") + f"_shot{k}"
            if sh.get("skipped"):
                print("SKIPPED in", name, sh["skipped"])
            jobs.append(dict(sh, name=name, fovy=sh["fovy"] or fovy))
    if not jobs:
        print("NOTHING to draw"); return
    run_blender([], jobs, out, rows)


def run_blender(gfs, jobs, out, rows=None):
    job = {"field": gfs, "layout": rows or [], "texdir": os.path.join(out, "_tex"), "frames_dir": os.path.join(out, "_frames"), "shots": jobs}
    jf = os.path.join(out, "_job.json")
    json.dump(job, open(jf, "w", encoding="utf-8"), indent=1)
    log = os.path.join(out, "_blender.log")
    with open(log, "w", encoding="utf-8") as lf:
        subprocess.run([BLENDER, "-b", "--factory-startup", "--python", os.path.join(HERE, "moment_render.py"), "--", jf],
                       stdout=lf, stderr=subprocess.STDOUT)
    made = json.load(open(os.path.join(job["frames_dir"], "manifest.json"), encoding="utf-8")) if os.path.exists(
        os.path.join(job["frames_dir"], "manifest.json")) else {}
    for name, frames in made.items():
        print("SHEET", sheet(name, frames, out))
    for l in open(log, encoding="utf-8", errors="replace"):
        if l.startswith(("FAILED", "Traceback", "NOTE")):
            print(l.rstrip())


def sheet(name, frames, out):
    """The frames side by side, 3 to a row, each labelled "<animation> <second>s"."""
    from PIL import Image, ImageDraw
    W, H = 640, 360
    cols = 3
    rows = math.ceil(len(frames) / cols)
    img = Image.new("RGB", (cols * W, rows * H), (20, 20, 20))
    d = ImageDraw.Draw(img)
    for i, f in enumerate(frames):
        pic = Image.open(f["png"]).convert("RGB").resize((W, H))
        x, y = (i % cols) * W, (i // cols) * H
        img.paste(pic, (x, y))
        label = f["label"]
        d.rectangle([x, y, x + 8 * len(label) + 10, y + 18], fill=(0, 0, 0))
        d.text((x + 5, y + 3), label, fill=(255, 255, 0))
    path = os.path.join(out, name + ".png")
    img.save(path)
    return path


if __name__ == "__main__":
    main()
