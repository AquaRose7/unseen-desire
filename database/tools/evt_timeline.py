"""THE SCENE'S OWN TIMELINE from the game's script file (plan database\\plans\\2026-12-02-evt-timeline.md).

Every in-engine scene has BASE\\EVENT\\Ennn\\Ennn\\Ennn_nnn.EVT: what happens, to the frame, on the scene's own clock (30 a second,
the clock scene_capture.py records: event_proc work + 0x428). This prints the cast and the moments the PICTURE changes - camera cuts,
fades, body motions, added (face) animations, show / hide, rumbles - with the scene's lines, so a description can be checked where
the recorder's pictures (one every ~0.7 s) fall between two moments.

  evt_timeline.py E299_002                  the timeline (camera, fades, lines, motions, added animations, show / hide, rumble)
  evt_timeline.py E299_002 --from=1400 --to=1660
  evt_timeline.py E299_002 --all            also the environment, sound and every other command, raw
  evt_timeline.py E299_002 --moments        only the frames where the picture changes, one per line ("frame<TAB>what")
  evt_timeline.py E299_002 --at             the frames to aim pictures at, comma-separated (for scene_capture.py --at=)

The file: "EVT" + a byte (0 = little-endian, 1 = big-endian; both kinds ship). Header u32: + 0x1C frames, + 0x20 fps (one byte), + 0x30 / 0x34 /
0x38 objects count / offset / row size, + 0x40 / 0x44 / 0x48 commands count / offset / row size. A command row: tag (4 chars),
version, object id, flags, start frame, length, data offset, data size. An object row: id, type, ?, ?, model folder (a character:
1 - 10 the main cast), outfit model << 16, ?, the shared animation pack, the scene's own pack.
MAA_ (an added animation, FUN_140DCB710): kind, number (0 - 59), ?, weight; up to 8 at once per model. What a number LOOKS like is
not in the file: the aimed pictures show it.
"""
import glob, io, os, re, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ROOTS = [r"D:\P5R_Extracted\BASE\EVENT", r"D:\P5R_Extracted\EN\EVENT"]
CAST = {1: "Joker", 2: "Ryuji", 3: "Morgana", 4: "Ann", 5: "Yusuke", 6: "Makoto", 7: "Haru", 8: "Futaba", 9: "Akechi", 10: "Kasumi"}
CHARACTER_TYPE = 0x01000101

FADES = {"Fd__", "FdS_", "FS__", "FOD_", "FDFl"}
QUIET = {"EnDf", "EnL0", "EnFD", "EnHd", "EnSh", "EnBc", "EnCc", "Snd_", "ESD_", "ERgs", "EAlp", "SFlt", "AlEf", "Chap", "SBE_",
         "ML__", "MLa_", "PCc_", "PLf_", "PBRd", "LBX_"}


def find(scene):
    for root in ROOTS:
        hits = glob.glob(os.path.join(root, "**", scene.upper() + ".EVT"), recursive=True)
        if hits: return hits[0]
    return None


class Evt:
    def __init__(self, path):
        d = open(path, "rb").read()
        if d[:3] != b"EVT": raise ValueError("not an EVT: " + path)
        self.e = ">" if d[3] == 1 else "<"
        self.d = d
        u = lambda o: struct.unpack_from(self.e + "I", d, o)[0]
        self.frames, self.fps = u(0x1C), d[0x20]   # the rate is one byte (a big-endian file reads 0x1E000000 as a u32)
        oc, oo, osz = u(0x30), u(0x34), u(0x38)
        cc, co, csz = u(0x40), u(0x44), u(0x48)
        self.objects = {}
        for i in range(oc):
            r = struct.unpack_from(self.e + "9I", d, oo + i * osz)
            self.objects[r[0]] = {"id": r[0], "type": r[1], "folder": r[4], "model": r[5] >> 16, "shared": r[7], "own": r[8]}
        self.commands = []
        for i in range(cc):
            o = co + i * csz
            tag = d[o:o + 4].decode("latin1")
            ver, obj, flags, start, length, doff, dsize = struct.unpack_from(self.e + "7I", d, o + 4)
            # the command's CONDITION (+ 0x20: kind, index, value, comparison): kind 3 = a flag, kind 4 = a count (2026-12-03)
            cond = struct.unpack_from(self.e + "4I", d, o + 0x20) if csz >= 0x30 else (0, 0, 0, 0)
            # flags bit 0 = the command is OFF: the fusions' "always" jump 266 -> 678 is off in E090_001, on in E090_100 (short)
            self.commands.append({"i": i, "tag": tag, "obj": obj, "start": start, "len": length, "data": d[doff:doff + dsize],
                                  "cond": cond, "off": bool(flags & 1)})

    @staticmethod
    def cond_text(c):
        """A command's condition as the scripts and F9 write it: E762_001's 293 -> 809 is "if flag 3839" (the EVT keeps a flag
        as section << 24 | index; the sections hold 3072, 3072, 5120, 512, 512, 512 flags - MementosGates.FullId), 2 -> 290 is
        "if count 60 == 0". Comparison 0 is ==, 1 is != (both seen); others print their number."""
        kind, index, value, cmp = c.get("cond", (0, 0, 0, 0))
        op = {0: "==", 1: "!="}.get(cmp, "cmp%d" % cmp)
        if kind == 3:
            sec, n = index >> 24, index & 0xFFFFFF
            flag = sum((3072, 3072, 5120, 512, 512, 512)[:sec]) + n
            on = (value != 0) == (cmp == 0)
            return "if flag %d %s" % (flag, "on" if on else "off")
        if kind == 4:
            return "if count %d %s %d" % (index, op, value)
        if kind == 2:   # the scene's local data: its script's EVT_SET_LOCAL_DATA, or (no script sets it) a choice's answer
            return "if local %d %s %d" % (index, op, value)
        if kind == 0:
            return "always"
        return "if kind %d (%d, %d, %s)" % (kind, index, value, op)

    def ints(self, data, n=None):
        n = len(data) // 4 if n is None else n
        return struct.unpack_from(self.e + "%di" % n, data)

    def floats(self, data, n=None):
        n = len(data) // 4 if n is None else n
        return struct.unpack_from(self.e + "%df" % n, data)

    def who(self, obj):
        o = self.objects.get(obj)
        if not o: return "object %d" % obj
        if o["type"] == CHARACTER_TYPE:
            return CAST.get(o["folder"], "person %04d" % o["folder"])
        return "object %d (type %X, %d)" % (obj, o["type"], o["folder"])


def lines_of(scene):
    """The scene's lines BY THEIR NAME'S NUMBER - the number a Msg_ command carries is the message's own (MSG_003), not its place
    in the file (E309_101 has no MSG_002: by place, every later line was one off). {"MSG": {n: text}, "SEL": {n: options}}."""
    out = {"MSG": {}, "SEL": {}}
    try:
        import scene_scripts
        msg = scene_scripts.decompiled("MESSAGE", scene)
    except Exception:
        return out
    parts = re.split(r"^\[(Message|Selection) (\w+)(?: \[([^\]]*)\])?\]\s*$", msg, flags=re.M)
    for i in range(1, len(parts), 4):
        kind, name, speaker, body = parts[i:i + 4]
        # MSG_, MND_ (a thought), SYS_ ...: the number is shared across prefixes; "_5_0" is a VARIANT of the same number
        # (E101_001: MSG_032_0_0 and MSG_032_5_0 are two lines) - keyed (number, variant, sub)
        m = re.match(r"[A-Z]+_(\d+)(?:_(\d+)_(\d+))?", name)
        if not m: continue
        text = scene_scripts.text_of(body)
        key = (int(m.group(1)), int(m.group(2) or 0), int(m.group(3) or 0))
        out["SEL" if kind == "Selection" else "MSG"][key] = (speaker + ": " if speaker and kind == "Message" else "") + text
    return out


def line_text(lines, data, e):
    """A Msg_ command's line: u32 + 0 its kind (1 / 5 a message; 3 / 7 a message and the choice after it), u16 + 4 the
    message's number."""
    if len(data) < 8: return -1, ""
    kind, n = struct.unpack_from(e + "I", data, 0)[0], struct.unpack_from(e + "H", data, 4)[0]
    v, sub = data[6], data[7]   # the variant: E101_001's (0, 0x0500) = MSG_000_5_0
    text = lines["MSG"].get((n, v, sub)) or lines["MSG"].get((n, v, 0)) or lines["MSG"].get((n, 0, 0), "")
    if kind & 2:
        sel = [t for k, t in sorted(lines["SEL"].items()) if k[0] == n + 1]
        text += " / choice: " + (sel[0] if sel else "?")
    return n, text


def script_lines(scene):
    """The lines the scene's own SCRIPT prints, by procedure: {index: [text, ...]} - a Scr_ command (u32 + 4 the procedure)
    runs one (E101_001's thought "Everything's hazy" is MND_001 in procedure 3, run at 2634, the frame the recorder heard it).
    From BfDecompiler's .flow ("// Procedure Index: N") and the script's own .msg."""
    out = {}
    try:
        import scene_scripts
        flow = scene_scripts.decompiled("SCRIPT", scene)
        msgp = os.path.join(scene_scripts.CACHE, scene + ".msg")
        msg = io.open(msgp, encoding="utf-8", errors="replace").read() if os.path.exists(msgp) else ""
    except Exception:
        return out
    texts = {}
    for name, body in re.findall(r"^\[(?:msg|sel) (\w+)(?:[^\]]*)\]\s*$(.*?)(?=^\[(?:msg|sel) |\Z)", msg, flags=re.M | re.S):
        t = re.sub(r"\[n\]", " ", body)
        t = re.sub(r"\[[^\]]*\]", "", t)
        texts[name] = re.sub(r"\s+", " ", t).strip()
    for idx, body in re.findall(r"// Procedure Index: (\d+)\s*\n(.*?)(?=// Procedure Index: |\Z)", flow, flags=re.S):
        names = [n for n in re.findall(r"\b([A-Z]{2,5}_\d{3}_\d+_\d+)\b", body) if n in texts]
        if names: out[int(idx)] = [texts[n] for n in names]
    return out


def describe(evt, c, lines):
    """One command as a timeline line, or None for what is not shown (QUIET without --all)."""
    t, data = c["tag"], c["data"]
    who = evt.who(c["obj"])
    if t == "Scr_":
        n = struct.unpack_from(evt.e + "I", data, 4)[0] if len(data) >= 8 else -1
        said = evt.script.get(n) if hasattr(evt, "script") else None
        return "SCRIPT %d%s" % (n, (": " + " / ".join(x[:60] for x in said)) if said else "")
    if t == "Msg_":
        n, text = line_text(lines, data, evt.e)   # u16 fields: a big-endian file read as u32 gave 0x00010000
        return "LINE %d: %s" % (n, text or "(no such message: nothing shows)")
    if t.startswith("C") and t != "Chap":
        return "CAMERA (%s)" % t
    if t in FADES:
        return "FADE (%s, %d frames)" % (t, c["len"])
    if t == "MAB_":
        return "MOTION %s: body animation %d" % (who, evt.ints(data, 1)[0])
    if t == "MAA_":
        k = evt.ints(data, 3); w = evt.floats(data, 4)[3]; flag = evt.ints(data)[7]
        return "ADDED %s: kind %d, animation %d, weight %.2f%s" % (who, k[0], k[1], w, ", looped" if flag & 1 else "")
    if t == "MAlp":
        return "ALPHA %s (%s)" % (who, " ".join(str(x) for x in evt.ints(data)))
    if t == "MSD_":
        return "PLACED %s" % who
    if t == "MRgs":
        return "APPEARS %s" % who
    if t == "MRot":
        return "TURNS %s" % who
    if t in ("MMov", "MMv_"):
        return "MOVES %s (%d frames)" % (who, c["len"])
    if t == "PRum":
        return "RUMBLE (%d frames)" % c["len"]
    return None


def moments(evt, lines, lo, hi):
    """(frame, what) where the PICTURE changes: cuts, fades, motions, added animations, show / hide, places, rumbles."""
    out = []
    for c in evt.commands:
        if not lo <= c["start"] <= hi: continue
        if c["tag"] in QUIET or c["tag"] == "Msg_": continue
        s = describe(evt, c, lines)
        if s: out.append((c["start"], s))
    return sorted(out)


def aim(evt, lines, lo, hi):
    """Frames to take pictures at: a few frames after each change (a cut's new shot, a motion under way), merged when close."""
    frames = set()
    for f, s in moments(evt, lines, lo, hi):
        if s.startswith(("CAMERA", "FADE", "PLACED", "APPEARS")): frames.add(f + 3)
        elif s.startswith(("MOTION", "ADDED", "TURNS", "MOVES", "ALPHA")): frames.update((f + 8, f + 20))
        elif s.startswith("RUMBLE"): frames.add(f + 2)
    frames = sorted(x for x in frames if x < evt.frames)
    kept = []
    for x in frames:
        if not kept or x - kept[-1] >= 4: kept.append(x)
    return kept


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    opt = {a.split("=")[0]: (a.split("=") + [""])[1] for a in sys.argv[1:] if a.startswith("--")}
    if not args:
        print(__doc__); return
    scene = args[0].upper()
    path = find(scene)
    if not path:
        print("no EVT for", scene); return
    evt = Evt(path)
    lines = lines_of(scene)
    evt.script = script_lines(scene)
    lo, hi = int(opt.get("--from") or 0), int(opt.get("--to") or 10 ** 9)
    if "--at" in opt:
        print(",".join(str(f) for f in aim(evt, lines, lo, hi))); return
    if "--moments" in opt:
        for f, s in moments(evt, lines, lo, hi): print("%d\t%s" % (f, s))
        return
    print("%s  %d frames (%.1f s at %d a second)  %s" % (scene, evt.frames, evt.frames / max(evt.fps, 1), evt.fps, path))
    for o in evt.objects.values():
        if o["type"] == CHARACTER_TYPE:
            print("  cast: object %d = %s (model %04d_%03d)" % (o["id"], evt.who(o["id"]), o["folder"], o["model"]))
    for c in sorted(evt.commands, key=lambda c: (c["start"], c["i"])):
        if not lo <= c["start"] <= hi: continue
        s = describe(evt, c, lines)
        if s is None:
            if "--all" not in opt: continue
            s = "%s %s %s" % (c["tag"], evt.who(c["obj"]), " ".join(str(x) for x in evt.ints(c["data"])[:8]))
        print("%5d  %5.1f s  %s" % (c["start"], c["start"] / max(evt.fps, 1), s))


if __name__ == "__main__":
    main()
