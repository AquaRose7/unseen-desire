"""The scene review's editor (plan 2026-12-02-scene-review.md): apply a batch of edits to scene files, each new line placed in STORY
ORDER (the mod matches anchors forward, so a cue must sit after every cue of an earlier line), then report the line each cue fires on.

A batch is a Python file defining EDITS = {"E309_401": [op, ...], ...} with ops:
  ("^", "fragment", "text")      a new description said BEFORE the first line (after the previous cue's) containing fragment
  ("@", "fragment", "text")      a new description said as the animation AFTER that line plays
  ("t", 12.5, "text")            a new timed description (the scene's own clock, seconds)
  ("set", "old text start", "new whole line")   replace the cue line whose TEXT (after =>) starts with old text start
  ("drop", "old text start")     remove that cue line
Usage: python scene_add.py <batch.py> [--dry]"""
import io, os, re, runpy, sys
D = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TIME = re.compile(r"^(\d+):(\d+(?:\.\d+)?)\s")
SKIP = ("Confidant card.", "If you see this, it's a bug")


def rec_lines(code):
    out = []
    for l in io.open(os.path.join(D, "screenshots", "scenes", code, "lines.txt"), encoding="utf-8"):
        p = l.rstrip("\r\n").split("\t")
        if len(p) >= 3 and p[0].isdigit() and not p[2].startswith(SKIP): out.append(p[2].lower())
    return out


def replay(cue_lines, lines):
    """[(line index or None)] for each cue line in file order (timed / comments: None)."""
    res, nxt = [], 0
    parsed = []
    for l in cue_lines:
        if l.startswith("#") or not l.strip() or TIME.match(l) or "=>" not in l or l[0] not in "^@": parsed.append(None); continue
        parsed.append((l[0], l[1:l.index("=>")].strip().lower()))
    at = [None] * len(cue_lines)
    order = [k for k, p in enumerate(parsed) if p]
    i = 0
    oi = 0
    while oi < len(order):
        k = order[oi]
        kind, frag = parsed[k]
        j = i
        while j < len(lines) and frag not in lines[j]: j += 1
        if j == len(lines): oi += 1; continue
        at[k] = j
        if kind == "^" and oi + 1 < len(order):
            k2 = order[oi + 1]
            if parsed[k2][0] == "@" and parsed[k2][1] in lines[j]:
                at[k2] = j; oi += 2; i = j + 1; continue
        oi += 1
        i = j + 1
    return at


def fmt_time(t):
    return f"{int(t // 60)}:{t % 60:04.1f}"


def apply(code, ops, dry):
    p = os.path.join(D, "scenes", code + ".txt")
    raw = io.open(p, encoding="utf-8", newline="").read()
    nl = "\r\n" if "\r\n" in raw else "\n"
    cue_lines = raw.split(nl)
    while cue_lines and cue_lines[-1] == "": cue_lines.pop()
    lines = rec_lines(code)
    for op in ops:
        kind = op[0]
        if kind in ("set", "drop"):
            hits = [k for k, l in enumerate(cue_lines) if "=>" in l and l.split("=>", 1)[1].strip().startswith(op[1])
                    or (TIME.match(l) and l.split(None, 1)[1].startswith(op[1]))]
            assert len(hits) == 1, (code, kind, op[1], hits)
            if kind == "set": cue_lines[hits[0]] = op[2]
            else: del cue_lines[hits[0]]
            continue
        if kind == "t":
            cue_lines.append(f"{fmt_time(op[1])} {op[2]}"); continue
        frag = op[1].lower()
        at = replay(cue_lines, lines)
        # where the new cue fires: the first line containing frag after the last cue placed before it ... find the target line
        target = next((j for j in range(len(lines)) if frag in lines[j]), None)
        assert target is not None, (code, "no line contains", op[1])
        # insert after the last cue firing on a line before target (or on target itself, for "@" after a "^" of the same line)
        pos = 0
        for k, a in enumerate(at):
            if a is None:
                if cue_lines[k].startswith("#"): pos = k + 1
                continue
            if a < target or (a == target and (kind == "@" or cue_lines[k][0] == "^")): pos = k + 1
        cue_lines.insert(pos, f"{kind}{op[1]} => {op[2]}")
    # timed lines in time order (the mod plays them through a running index): their slots kept, their contents sorted
    slots = [k for k, l in enumerate(cue_lines) if TIME.match(l)]
    secs = lambda l: int(TIME.match(l).group(1)) * 60 + float(TIME.match(l).group(2))
    for k, l in zip(slots, sorted((cue_lines[k] for k in slots), key=secs)): cue_lines[k] = l
    at = replay(cue_lines, lines)
    report = []
    for k, l in enumerate(cue_lines):
        if l.startswith("#") or not l.strip(): continue
        where = "TIMED" if TIME.match(l) else (f"line {at[k] + 1}: {lines[at[k]][:50]}" if at[k] is not None else "NEVER FIRES")
        report.append(f"   {l[:70]:70}  -> {where}")
    if not dry: io.open(p, "w", encoding="utf-8", newline="").write(nl.join(cue_lines) + nl)
    return report


batch = runpy.run_path(sys.argv[1])["EDITS"]
dry = "--dry" in sys.argv
for code, ops in batch.items():
    print(code)
    print("\n".join(apply(code, ops, dry)))
