r"""Check the field moments' descriptions against the scripts they describe.

  python -X utf8 check.py <moments json dir> <database\field_moments dir> --flow <decompiled scripts root>
  python -X utf8 check.py --selftest

Each anchor ("^fragment => ..." / "@fragment => ...") of a "== PROC" moment in Fmmm_nnn.txt must be part of a line its OWN
procedure shows (moments.py's JSON for that field, any script with that procedure name) - BAD otherwise - and of no line another
moment of the field shows - SHARED otherwise (the mod starts the moment whose anchor a line holds: a shared one could start the
wrong moment). EVERY message of the field's scripts counts (--flow, REQUIRED since the review of 2026-11-28: a line of a procedure
that is no moment starts one too), less the moment's own messages (by label). A moment whose script branches on flags and has no ?n / !n line gets a WARN (one picture for every branch?).
Prints OK when nothing is BAD or SHARED; exits 1 otherwise."""
import json, os, re, sys

ANCHOR = re.compile(r"^([\^@])(.*?)=>(.*)$")



START = object()   # a start rule's place in a moment's list (FieldMomentText.StartRule, 2026-12-14): no fragment to find
BAD_START = object()   # a "start " line FieldMomentText cannot read: dropped silently in the game
POSE = object()   # a pose rule (FieldMomentText.PoseRule, 2026-12-15): said each time a part's animation turns, no fragment to find
BAD_POSE = object()   # a "pose " line FieldMomentText cannot read
def parse_txt(text):
    moments, proc = {}, None
    for raw in text.splitlines():
        line = raw.strip()
        if line.startswith("=="):
            proc = line[2:].strip(); moments.setdefault(proc, [])
            continue
        m = ANCHOR.match(line)
        if m and proc:
            moments[proc].append((m.group(2).strip(), m.group(3).strip()))
        elif proc and line.startswith("start ") and not re.match(r"^start\s+(count|flag)\s+\d+\s*->\s*-?\d+(?:\s+if\s+(count|flag)\s+\d+\s*=\s*-?\d+)?\s*=>\s*\S", line):
            moments[proc].append((BAD_START, line))                          # a start rule the parser would drop
        elif proc and re.match(r"^start\s+(count|flag)\s+\d+\s*->", line) and "=>" in line:
            moments[proc].append((START, line.split("=>", 1)[1].strip()))    # said as the field loads by the script's count: it plays
        elif proc and line.startswith("pose "):
            ok = re.match(r'^pose\s+\d+\s*->\s*-?\d+(?:\s+if\s+pose\s+\d+\s*=\s*-?\d+)?\s*=>\s*\S', line)
            moments[proc].append((POSE, line.split("=>", 1)[1].strip()) if ok else (BAD_POSE, line))
        elif proc and re.match(r"^end\s*=>", line):
            moments[proc].append((None, line.split("=>", 1)[1].strip()))     # said as the moment ends: no anchor to check
    return moments


def lines_by_proc(field_json):
    out = {}
    for m in field_json:
        texts = out.setdefault(m["proc"], set())
        for s in m["steps"]:
            if s["op"] == "msg" and s["text"]:
                texts.add(s["text"].lower())
                out.setdefault(m["proc"] + "#labels", set()).add(s.get("label"))
                out.setdefault(m["proc"] + "#pairs", set()).add((s.get("label"), s["text"].lower()))
        out.setdefault(m["proc"] + "#branches", set()).update(m["branches"])
    return out


def field_messages(flow_root, field):
    """label -> text (lower case) of every message in the field's scripts (moments.py's read_msgs over the .msg files)."""
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import moments
    out = {}
    for dp, _, files in os.walk(flow_root):
        for f in files:
            if f.endswith(".msg") and moments.field_of(f) == field:
                for label, (_, text) in moments.read_msgs(os.path.join(dp, f)).items():
                    out[f + ":" + label] = text.lower()
    return out


def check(field, txt_moments, field_json, all_msgs=None):
    problems, warns = [], []
    by = lines_by_proc(field_json)
    for proc, anchors in txt_moments.items():
        own = by.get(proc)
        if own is None:
            problems.append(f"BAD {field} {proc}: no such moment in the scripts")
            continue
        if not any(frag is not None for frag, _ in anchors):
            problems.append(f"BAD {field} {proc}: no ^ / @ / start / pose line - a moment starts only on one, it would never play")
        for frag, text in anchors:
            if frag is BAD_START or frag is BAD_POSE:
                problems.append(f"BAD {field} {proc}: a {'start' if frag is BAD_START else 'pose'} rule the game cannot read: {text}")
                continue
            if frag is None or frag is START or frag is POSE:
                continue
            f = frag.lower()
            if not any(f in t for t in own):
                problems.append(f"BAD {field} {proc}: '{frag}' is in none of its lines")
            # another moment's line holding the fragment - unless it is one of this moment's OWN messages (same label) that a
            # caller reaches too: a Palace's D01_VELVET_HIT inlines D_VELVET_ROOM, the same message twice, not a second line; or a
            # TWIN's - a variant of the scene described word for word the same (the trap's A and C, the four switches of 151_15,
            # 2026-11-28): whichever of them starts, the same words are said
            twins = {p for p, a in txt_moments.items() if p != proc and a == anchors}
            own_labels = set(by.get(proc + "#labels", set())).union(*(by.get(t + "#labels", set()) for t in twins))
            others = [p[:-6] for p, pairs in by.items() if p.endswith("#pairs") and p[:-6] != proc and p[:-6] not in twins
                      and any(f in t and (lab is None or lab not in own_labels) for lab, t in pairs)]
            if all_msgs:
                others += [k for k, t in all_msgs.items() if f in t and k.split(":", 1)[1] not in own_labels]
            if others:
                problems.append(f"SHARED {field} {proc}: '{frag}' is also in {', '.join(sorted(others)[:4])}")
        if by.get(proc + "#branches") and not any(re.match(r"^[?!]\d", t) for _, t in anchors):
            warns.append(f"WARN {field} {proc}: the script branches on {len(by[proc + '#branches'])} flag tests, no line is conditioned")
    return problems, warns


def selftest():
    js = [{"proc": "MAIN_A", "branches": [], "steps": [{"op": "msg", "text": "You don't have time to be lying around!"}]},
          {"proc": "MAIN_B", "branches": ["11931=1"], "steps": [{"op": "msg", "text": "Lying around again?"}]}]
    p, _ = check("F000_000", {"MAIN_A": [("lying around", "x")]}, js)
    assert any(x.startswith("SHARED") for x in p), p                      # check_rejects_shared_anchor
    p, _ = check("F000_000", {"MAIN_A": [("no time to be", "x")]}, js)
    assert any(x.startswith("BAD") for x in p), p                         # not in its own lines
    p, w = check("F000_000", {"MAIN_A": [("have time to be", "x")], "MAIN_B": [("again?", "x")]}, js)
    assert not p and len(w) == 1 and "MAIN_B" in w[0], (p, w)             # a branching moment with no ?n / !n: WARN
    js2 = [{"proc": "D_VELVET_ROOM", "branches": [], "steps": [{"op": "msg", "label": "QUIET_01", "text": "it seems you long to be imprisoned."}]},
           {"proc": "D01_VELVET_HIT", "branches": [], "steps": [{"op": "msg", "label": "QUIET_01", "text": "it seems you long to be imprisoned."}]}]
    p, _ = check("F151_001", {"D_VELVET_ROOM": [("long to be imprisoned", "x")]}, js2)
    assert not p, p                                                       # the same message reached by a caller is not SHARED
    js[0]["steps"][0]["label"] = "BED_mes01"
    p, _ = check("F000_000", {"MAIN_A": [("have time to be", "x")]}, js, {"F.msg:BED_mes01": "you don't have time to be lying around!",
                                                                             "F.msg:bed_error": "i told you, you don't have time to be lying"})
    assert any(x.startswith("SHARED") and "bed_error" in x for x in p), p   # a line of a procedure that is no moment
    assert not args_ok(["jsons", "txts"]) and args_ok(["jsons", "txts", "--flow", "flow"])   # --flow is required
    p, _ = check("F000_000", {"MAIN_A": [(None, "He stands up.")]}, js)
    assert any("never play" in x for x in p), p                           # a moment with only end lines can never start
    js3 = [{"proc": "TRAP_A", "branches": [], "steps": [{"op": "msg", "label": "A_mes01", "text": "oh no! it's a trap!"}]},
           {"proc": "TRAP_C", "branches": [], "steps": [{"op": "msg", "label": "C_mes01", "text": "oh no! it's a trap!"}]}]
    same = [("it's a trap", "Knights close in.")]
    p, _ = check("F000_000", {"TRAP_A": same, "TRAP_C": same}, js3, {"F.msg:A_mes01": "oh no! it's a trap!", "F.msg:C_mes01": "oh no! it's a trap!"})
    assert not p, p                                                       # twins, described word for word the same: not SHARED
    p, _ = check("F000_000", {"TRAP_A": same, "TRAP_C": [("it's a trap", "Something else.")]}, js3)
    assert any(x.startswith("SHARED") for x in p), p                      # the same line, other words: SHARED
    print("SELFTEST OK")


def args_ok(argv):
    """The two folders and --flow: without every message of the field the SHARED test misses lines that start a moment."""
    return len(argv) >= 4 and "--flow" in argv and argv.index("--flow") + 1 < len(argv)


def main():
    if sys.argv[1:] == ["--selftest"]:
        selftest(); return
    if not args_ok(sys.argv[1:]):
        print(__doc__); sys.exit(2)
    jdir, tdir = sys.argv[1], sys.argv[2]
    flow = sys.argv[sys.argv.index("--flow") + 1]
    bad, n = 0, 0
    for f in sorted(os.listdir(tdir)):
        if not f.endswith(".txt"):
            continue
        field = f[:-4]
        jp = os.path.join(jdir, field + ".json")
        if not os.path.exists(jp):
            print(f"BAD {field}: no moments JSON"); bad += 1; continue
        msgs = field_messages(flow, field) if flow else None
        p, w = check(field, parse_txt(open(os.path.join(tdir, f), encoding="utf-8").read()), json.load(open(jp, encoding="utf-8")), msgs)
        for x in p + w:
            print(x)
        bad += len(p); n += 1
    print("OK" if bad == 0 else f"{bad} problems", f"({n} files)")
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
