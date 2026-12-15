r"""The FIELD MOMENTS: every procedure of the field scripts that sets a camera shot or plays an animation on someone, as data
for drawing it (render_moments.py) and describing it (database\field_moments\Fmmm_nnn.txt). Plan: database\plans\2026-11-28-field-moments.md.

  python -X utf8 moments.py <flow root> <out dir> [--field F010_003] [--check-velvet]

<flow root> = the decompiled field scripts (BfDecompiler.exe over EN\SCRIPT\FIELD, EN\FIELD\*, BASE\FIELD\*, BASE\SCRIPT\FIELD - the
same relative paths, .flow + .msg beside it). Writes <out>\Fmmm_nnn.json per field: a list of moments, each
  {"script", "proc", "kind": "moment" | "look", "camera_proc", "steps": [...], "actors": {handle: {...}}, "branches": [...]}
A STEP is one statement in order with the conditions in force ("when": ["11931=1", ...], a BIT_CHK the script tests; "?" when the
condition is not a plain flag test): camera / fovy / free / campath / place / rotate / anim / move / msg / sel / fade / wait /
event / effect. A step's "actor" is a handle name; "actors" says who each is: pc:<n> (party slot n, 0 = Joker), party:<id>,
char:<C####_###_##> (a character model the script names), npcid:<id> (an NPC table row, model not resolved), obj:<id> (a field
object), item:<id>, clone:<handle>+<pack> (an add-motion pack on a model: AF<char>_<pack>.GAP, MDL_ANIM 60 + k = its k-th action).
"""
import json, os, re, sys
from collections import OrderedDict

CHAR_ROOT = r"D:\P5R_Extracted\BASE\MODEL\CHARACTER"
NUM = r"-?\d+(?:\.\d+)?f?"

PROC_HEAD = re.compile(r"^(?:void|int|float|bool)\s+(\w+)\(\)\s*$")
ASSIGN = re.compile(r"^(\w+)\s*=\s*(\w+)\((.*)\);$")
CALL = re.compile(r"^(\w+)\((.*)\);$")
IF = re.compile(r"^(else if|if)\s*\((.*)\)\s*$")
FLAG_TEST = re.compile(r"BIT_CHK\((\d+)\)\s*==\s*([01])")


def fnum(s):
    s = s.strip()
    if re.fullmatch(NUM, s):
        return float(s.rstrip("f"))
    return None


def split_args(s):
    out, depth, cur = [], 0, ""
    for ch in s:
        if ch == "(":
            depth += 1
        elif ch == ")":
            depth -= 1
        if ch == "," and depth == 0:
            out.append(cur.strip()); cur = ""
        else:
            cur += ch
    if cur.strip():
        out.append(cur.strip())
    return out


def anim_index(s):
    """MDL_ANIM's index: "(60 + 2)" -> 62, "38" -> 38, a variable -> None."""
    m = re.fullmatch(r"\(?\s*(\d+)\s*\+\s*(\d+)\s*\)?", s.strip())
    if m:
        return int(m.group(1)) + int(m.group(2))
    return int(s) if s.strip().isdigit() else None


def field_of(name):
    """The field a script belongs to, from its file name; None for shared scripts (CORP000, FIELD, DUNGEON ...)."""
    for pat, fmt in ((r"^FHIT_(\d{3})_(\d{3})", "F{}_{}"), (r"^FINI_(\d{3})_(\d{3})", "F{}_{}"), (r"^FNPC(\d{3})_(\d{3})", "F{}_{}"),
                     (r"^FSCR0?(\d{3,4})_(\d{3})", "F{}_{}"), (r"^FDOOR(\d{3})_(\d{3})", "F{}_{}"), (r"^FBOX(\d{3})_(\d{3})", "F{}_{}"),
                     (r"^EHIT_(\d{3})_(\d{3})", "K{}_{}"), (r"^ENPC(\d{3})_(\d{3})", "K{}_{}"), (r"^MHIT_(\d{3})_(\d{3})", "M{}_{}")):
        m = re.match(pat, name, re.I)
        if m:
            a = m.group(1)[-3:] if len(m.group(1)) == 4 and m.group(1)[0] == "0" else m.group(1)
            return fmt.format(a, m.group(2))
    return None


def read_msgs(msg_path):
    """label -> (speaker, text): the decompiler's .msg, tags dropped, [n] as a space."""
    out = {}
    if not os.path.exists(msg_path):
        return out
    label, speaker, buf = None, "", []
    def flush():
        if label:
            t = " ".join(buf)
            t = re.sub(r"\[n\]", " ", t)
            t = re.sub(r"\[[^\]]*\]", "", t)
            out[label] = (speaker, re.sub(r"\s+", " ", t).strip())
    for raw in open(msg_path, encoding="utf-8", errors="replace"):
        line = raw.rstrip("\n")
        m = re.match(r"^\[(?:msg|sel)\s+(\w+)(?:\s+\[([^\]]*)\])?\]", line)
        if m:
            flush(); label, speaker, buf = m.group(1), m.group(2) or "", []
        elif line.strip():
            buf.append(line.strip())
    flush()
    return out


def procedures(lines):
    """name -> body lines (without the outer braces)."""
    procs, i = OrderedDict(), 0
    while i < len(lines):
        m = PROC_HEAD.match(lines[i].strip())
        if m and i + 1 < len(lines) and lines[i + 1].strip() == "{":
            depth, j, body = 0, i + 1, []
            while j < len(lines):
                t = lines[j].strip()
                if t == "{":
                    depth += 1
                    if depth == 1:
                        j += 1; continue
                elif t == "}":
                    depth -= 1
                    if depth == 0:
                        break
                body.append(t); j += 1
            procs[m.group(1)] = body
            i = j + 1
        else:
            i += 1
    return procs


SEL_TEST = re.compile(r"\b(s?f?[Vv]ar\d+)\s*==\s*(\d+)")


def cond_terms(text, negate=False, sels=None):
    """A condition's terms: a story flag "11931=1" (a negated single test flips), a PLAYER'S CHOICE "sel:<label>=k" / "!sel:<label>=k"
    (the variable a SEL(label) answered: the medal device's "Use the medal" is sel:D01_04_e159_052_selA=0), else "?<the test>" -
    each unknown test its own term, so a line and an action under the same test are seen as one branch (check_triggers.py)."""
    sels = sels or {}
    if "||" not in text:
        sel = [(sels[v], k) for v, k in SEL_TEST.findall(text) if v in sels]
        if sel and len(sel) == len(SEL_TEST.findall(text)) and not FLAG_TEST.findall(text):
            if negate:
                return [f"!sel:{lab}={k}" for lab, k in sel] if len(sel) == 1 else ["selx:!" + " ".join(text.split())]
            return [f"sel:{lab}={k}" for lab, k in sel]
    flat = " ".join(text.split())
    if "SEL(" in text or any(re.search(r"\b" + re.escape(v) + r"\b", text) for v in sels):
        return [("selx:!" if negate else "selx:") + flat]      # a choice tested some other way: still the player's (check_triggers STRICT)
    tests = FLAG_TEST.findall(text)
    if not tests:
        return [("?!" if negate else "?") + flat]
    if negate:
        if len(tests) == 1 and "||" not in text:
            n, v = tests[0]
            return [f"{n}={1 - int(v)}"]
        return ["?!" + " ".join(text.split())]
    if "||" in text:
        return ["?" + " ".join(text.split())]
    return [f"{n}={v}" for n, v in tests]


class Handles:
    """What each variable holds: an actor kind, a float, an int - assignments over the whole file first (the globals sVar / sfVar),
    then each procedure's own."""
    def __init__(self):
        self.who = {}
        self.vals = {}
        self.sels = {}          # a variable SEL(label) answered -> label

    def assign(self, var, fn, args):
        a = split_args(args)
        def lit(k):
            if k >= len(a):
                return None
            if re.fullmatch(r"-?\d+", a[k]):
                return int(a[k])
            v = self.vals.get(a[k])                 # a global holding a plain number
            return int(v) if isinstance(v, float) and v.is_integer() else None
        if fn in ("FLD_PC_GET_RESHND", "FLD_PC_GET_CURRENT_RESHND"):
            self.who[var] = {"who": f"pc:{lit(0)}"}
        elif fn == "FLD_PC_ID_GET_RESHND":
            self.who[var] = {"who": f"party:{lit(0)}"}
        elif fn in ("FLD_NPC_SEARCH_RESHND", "FLD_NPC_SEARCH_RESHND2") and len(a) >= 3:
            c, mi, sub = lit(0), lit(1), lit(2)
            if None not in (c, mi, sub):
                self.who[var] = {"who": f"char:C{c:04d}_{mi:03d}_{sub:02d}"}
        elif fn in ("FLD_NPCID_SEARCH_RESHND", "FLD_NPCID_SEARCH_RESHND2"):
            self.who[var] = {"who": f"npcid:{lit(0)}"}
        elif fn == "FLD_OBJ_CNV_RESHND":
            self.who[var] = {"who": f"obj:{lit(0)}"}
        elif fn == "FLD_ITEM_MODEL_LOAD":
            self.who[var] = {"who": f"item:{lit(0)}"}
        elif fn in ("FLD_MODEL_CLONE_ADDMOTION", "FLD_MODEL_ADDMOTION_LOAD") and len(a) >= 2:
            self.who[var] = {"who": f"clone:{a[0]}+{lit(1)}", "base": a[0], "pack": lit(1)}
        elif fn == "FLD_MODEL_GET_X_TRANSLATE":
            self.vals[var] = ("x_of", a[0])
        elif fn == "FLD_MODEL_GET_Y_TRANSLATE":
            self.vals[var] = ("y_of", a[0])
        elif fn == "FLD_MODEL_GET_Z_TRANSLATE":
            self.vals[var] = ("z_of", a[0])
        elif fn == "FLD_MODEL_GET_Y_ROTATE":
            self.vals[var] = ("roty_of", a[0])


def scan_globals(procs, h):
    for body in procs.values():
        for t in body:
            m = ASSIGN.match(t)
            if m and m.group(1).startswith(("sVar", "sfVar")):
                h.assign(m.group(1), m.group(2), m.group(3))
    for body in procs.values():      # plain literal ints / floats kept in globals (sVar195 = 17; sfVar1 = 2.5f;)
        for t in body:
            m = re.match(r"^(s?f?Var\d+)\s*=\s*(" + NUM + r");$", t)
            if m and m.group(1).startswith(("sVar", "sfVar")) and m.group(1) not in h.vals:
                h.vals[m.group(1)] = fnum(m.group(2))


def walk(name, procs, h, msgs, depth=0, stack_when=None, seen=None):
    """The steps of procedure <name> in order, callees inlined (4 deep, no recursion)."""
    steps = []
    seen = set(seen or ()) | {name}
    when_stack = []                 # one entry per open "{": the terms that block adds
    prev_conds = []                 # the conditions of the if / else-if chain at the current depth, for an "else"
    pending = None
    base_when = list(stack_when or [])
    def when():
        w = list(base_when)
        for terms in when_stack:
            w.extend(terms)
        return w
    chain = {}                      # depth -> conditions so far in the chain
    for t in procs[name]:
        m = IF.match(t)
        if m:
            kind, cond = m.group(1), m.group(2)
            d = len(when_stack)
            if kind == "if":
                chain[d] = [cond]
                pending = cond_terms(cond, sels=h.sels)
            else:
                prior = chain.get(d, [])
                pending = [x for c in prior for x in cond_terms(c, negate=True, sels=h.sels)] + cond_terms(cond, sels=h.sels)
                chain.setdefault(d, []).append(cond)
            continue
        if t == "else":
            d = len(when_stack)
            pending = [x for c in chain.get(d, []) for x in cond_terms(c, negate=True, sels=h.sels)] or ["?"]
            chain[d] = []
            continue
        if t == "{":
            when_stack.append(pending or [])
            pending = None
            continue
        if pending is not None:
            # every if / else the decompiler writes is braced (2,606 scripts, 2026-11-28): a bare one would put its condition on the
            # wrong block - say so loudly rather than guess
            raise ValueError(f"{name}: an if / else without braces before '{t}'")
        if t == "}":
            if when_stack:
                when_stack.pop()
            continue
        if t.startswith(("while", "switch", "case", "default", "goto", "_", "return", "break")):
            continue
        m = ASSIGN.match(t)
        if m:
            h.assign(m.group(1), m.group(2), m.group(3))
            if m.group(2) == "SEL":
                lab = m.group(3).strip()
                h.sels[m.group(1)] = lab
                steps.append({"op": "sel", "label": lab, "when": when()})
            elif m.group(2) == "FLD_CAMERA_READ":
                steps.append({"op": "campath", "args": split_args(m.group(3)), "when": when()})
            continue
        m = CALL.match(t)
        if not m:
            continue
        fn, a = m.group(1), split_args(m.group(2))
        w = when()
        if fn in ("FLD_CAMERA_LOCK_INTERP", "FLD_CAMERA_SET_FIXED") and len(a) >= 7:
            v = [fnum(x) for x in a[:7]]
            steps.append({"op": "camera", "pos": v[:3], "quat": v[3:7], "computed": None in v, "when": w})
        elif fn in ("FLD_CAMERA_FOVY_INTERP", "FLD_CAMERA_SET_FOVY") and a:
            steps.append({"op": "fovy", "value": fnum(a[0]), "when": w})
        elif fn == "FLD_CAMERA_UNLOCK":
            steps.append({"op": "free", "when": w})
        elif fn == "FLD_CAMERA_ANIM":
            steps.append({"op": "campath", "args": a, "when": w})
        elif fn in ("FLD_MODEL_SET_TRANSLATE",) and len(a) >= 4:
            steps.append({"op": "place", "actor": a[0], "pos": [fnum(x) if fnum(x) is not None else h.vals.get(x, x) for x in a[1:4]], "when": w})
        elif fn in ("FLD_MODEL_SET_ROTATE",) and len(a) >= 4:
            steps.append({"op": "rotate", "actor": a[0], "roty": fnum(a[2]) if fnum(a[2]) is not None else h.vals.get(a[2], a[2]), "when": w})
        elif fn in ("MDL_ANIM", "FLD_MODEL_ANIM") and len(a) >= 2:
            steps.append({"op": "anim", "actor": a[0], "index": anim_index(a[1]), "loop": a[2] if len(a) > 2 else None, "when": w})
        elif fn in ("FLD_UNIT_SET_WALK", "FLD_UNIT_SET_RUN", "FLD_MODEL_DST_TRANSLATE", "FLD_MODEL_DIR_TRANSLATE", "FLD_MODEL_ADD_TRANSLATE",
                    "FLD_MODEL_UNIT_TRANSLATE"):
            steps.append({"op": "move", "actor": a[0] if a else None, "how": fn, "args": a[1:], "when": w})
        elif fn in ("MSG", "MSG_MIND", "MSG_SYSTEM") and a:
            sp, text = msgs.get(a[0], ("", ""))
            steps.append({"op": "msg", "label": a[0], "speaker": sp, "text": text, "mind": fn == "MSG_MIND", "when": w})
        elif fn in ("FADEOUT", "FADEIN"):
            steps.append({"op": "fade", "dir": "out" if fn == "FADEOUT" else "in", "when": w})
        elif fn == "WAIT" and a:
            steps.append({"op": "wait", "frames": fnum(a[0]), "when": w})
        elif fn == "CALL_EVENT" and len(a) >= 2:
            steps.append({"op": "event", "id": f"E{a[0].zfill(3)}_{a[1].zfill(3)}", "when": w})
        elif fn.startswith("FLD_EFFECT") and fn.endswith(("START", "SET_POS")):
            steps.append({"op": "effect", "how": fn, "args": a, "when": w})
        elif fn in procs and fn not in seen and depth < 4:
            steps.extend(walk(fn, procs, h, msgs, depth + 1, w, seen))
            if fn == "event_member_setup":
                # the story moment's PARTY (721 scripts): _choice_member takes the party's members in order (the story's fixed members
                # first), _make_handle loads them, and the helper's last copies hand member 1, 2, 3 to the moment's own variables
                copies = [m.groups() for m in (re.match(r"^(sVar\d+) = (sVar\d+);$", t) for t in procs[fn]) if m]
                for k, (dst, _) in enumerate(copies[-3:], start=1):
                    h.who[dst] = {"who": f"member:{k}"}
    return steps


def actor_info(var, h):
    """The resolved actor behind a handle variable, with its model / pack files where they can be named."""
    info = dict(h.who.get(var, {"who": "unknown"}))
    who = info["who"]
    if who.startswith("clone:"):
        base = h.who.get(info["base"], {"who": "unknown"})["who"]
        info["of"] = base
        char = char_of(base)
        if char and info.get("pack") is not None:
            gap = os.path.join(CHAR_ROOT, f"{char:04d}", "FIELD", f"AF{char:04d}_{info['pack']:03d}.GAP")
            info["gap"] = gap if os.path.exists(gap) else None
    char = char_of(info.get("of", who))
    if char is not None:
        info["char"] = char
    if who.startswith("char:"):
        gmd = os.path.join(CHAR_ROOT, who[5:9], who[5:] + ".GMD")
        info["gmd"] = gmd if os.path.exists(gmd) else None
    return info


def char_of(who):
    if who.startswith("pc:0") or who == "party:1":
        return 1
    m = re.match(r"party:(\d+)", who)
    if m:
        return int(m.group(1))
    m = re.match(r"char:C(\d{4})", who)
    return int(m.group(1)) if m else None


def moments_of(flow_path):
    lines = open(flow_path, encoding="utf-8", errors="replace").read().splitlines()
    procs = procedures(lines)
    msgs = read_msgs(os.path.splitext(flow_path)[0] + ".msg")
    script = os.path.splitext(os.path.basename(flow_path))[0]
    globals_ = Handles()
    scan_globals(procs, globals_)
    cams = {}
    for p in procs:
        m = re.match(r"N_CAM_(\d+)_\w*_SET$", p)
        if m:
            cams[m.group(1)] = p
    out = []
    for p in procs:
        if p.startswith("N_CAM_"):
            continue
        h = Handles(); h.who = dict(globals_.who); h.vals = dict(globals_.vals)
        steps = walk(p, procs, h, msgs)
        anims = [s for s in steps if s["op"] == "anim" and s["index"] not in (0, None)]
        cameras = [s for s in steps if s["op"] in ("camera", "campath")]
        if not anims and not cameras:
            continue
        camera_proc = None
        m = re.match(r"\w+?_(\d+)_", p)
        if m and m.group(1) in cams:
            camera_proc = cams[m.group(1)]
            hc = Handles(); hc.who = dict(globals_.who); hc.vals = dict(globals_.vals)
            steps = walk(camera_proc, procs, hc, msgs) + steps
        used = sorted({s["actor"] for s in steps if s.get("actor")})
        actors = {v: actor_info(v, h) for v in used}
        branches = sorted({x for s in steps for x in s["when"] if not x.startswith("?")})
        out.append({"script": script, "proc": p, "kind": "moment" if anims else "look", "camera_proc": camera_proc,
                    "actors": actors, "branches": branches, "steps": steps})
    return out


def main():
    args = sys.argv[1:]
    root, out = args[0], args[1]
    only = args[args.index("--field") + 1] if "--field" in args else None
    os.makedirs(out, exist_ok=True)
    by_field = {}
    for dp, _, files in os.walk(root):
        for f in files:
            if not f.endswith(".flow"):
                continue
            fld = field_of(f)
            if fld is None or (only and fld != only):
                continue
            by_field.setdefault(fld, []).extend(moments_of(os.path.join(dp, f)))
    total = 0
    for fld, ms in sorted(by_field.items()):
        if not ms:
            continue
        with open(os.path.join(out, fld + ".json"), "w", encoding="utf-8") as w:
            json.dump(ms, w, indent=1)
        total += len(ms)
    print(f"{len(by_field)} fields, {total} moments ({sum(1 for ms in by_field.values() for m in ms if m['kind'] == 'moment')} with someone moving)")
    if "--check-velvet" in args:
        check_velvet(by_field.get("F010_003", []))


def check_velvet(ms):
    by = {m["proc"]: m for m in ms}
    def need(cond, what):
        if not cond:
            print("VELVET FAIL:", what); sys.exit(1)
    bed = by.get("MAIN_02_BET")
    need(bed and bed["camera_proc"] == "N_CAM_02_Bet_SET", "the bed's camera proc")
    cam = next(s for s in bed["steps"] if s["op"] == "camera")
    need(cam["pos"] == [-18.543, 150.1993, 1030.103], f"the bed camera {cam['pos']}")
    anim = next(s for s in bed["steps"] if s["op"] == "anim" and s["index"] == 60)
    a = bed["actors"][anim["actor"]]
    need(a.get("gap", "").endswith("AF0001_211.GAP"), f"the bed's pack {a}")
    place = next(s for s in bed["steps"] if s["op"] == "place" and s["actor"] != anim["actor"])
    need(place["pos"] == [-1.15, 0.0, 888.14], f"the bed place {place['pos']}")
    toilet = by.get("MAIN_01_TOILET")
    need(toilet is not None, "the toilet moment")
    idx = [s["index"] for s in toilet["steps"] if s["op"] == "anim" and s["index"] and s["index"] >= 60]
    need(idx[:3] == [60, 61, 62], f"the toilet's actions {idx}")
    talk = by.get("CHK_VELVET_GIRL_TALK_INIT")
    need(talk is not None, "the twins' talk")
    cam = next(s for s in talk["steps"] if s["op"] == "camera")
    need(cam["pos"] == [-12.9576, 161.0723, 835.6066], f"the talk camera {cam['pos']}")
    places = [s for s in talk["steps"] if s["op"] == "place"]
    need({tuple(s["when"]) for s in places} == {("171=0",), ("171=1",)}, f"the talk's two placements {[s['when'] for s in places]}")
    print("VELVET OK")


if __name__ == "__main__":
    main()
