#!/usr/bin/env python3
"""THE LEVERS' COLOURS (2026-12-06, the switch puzzles; Haru: "Pull Lever 2, blue"): of a field's Pull Lever hits, the colour the game's own
hit script names in the procedure the hit runs - Okumura's Transfer Line (156_6): D05_GIM_BLUE_SWITCH01 - 03, D05_GIM_YELLOW_SWITCH (the
three blue levers switch one flag, the yellow another; a sighted player tells them by colour). A hit's procedure is HTB + 0x1C
(walkin_exits.procedures); only a colour word in the procedure's own name counts - nothing is authored.

THE LEVER'S FLAG (its state, said "pulled" / "not pulled"; Haru, 2026-12-06: "the buttons first and if they are pressed or not"): the hit
procedure sets a local flag and runs a field script (FLD_LOCAL_FLAG_ON((49152 + 49)); FLD_SCRIPT_READ(156, 6, 100)), whose dispatch calls the
coloured procedure on that flag (if (FLD_LOCAL_FLAG_CHK((49152 + 49)) == 1) { GIM_BLUE_SWITCH01(); }), whose first BIT_CHK is the switch's flag
(7996 for the blue three, 7997 the yellow). "-" when the chain is not found.

Writes p5r.accessibility/navmesh/lever_colours.txt: "F156_006_00 57 blue 7996" = field stem, hit index, colour, the switch's flag.
Usage: python lever_colours.py [--write] [filter]     (filter: a stem prefix, e.g. F156)"""
import glob, os, re, struct, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import BF_DECOMPILER, CACHE, EX, hits, procedures  # noqa: E402
import subprocess

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "lever_colours.txt")
PULL_LEVER = 15          # FLDACTIONNAME's "Pull Lever"
SUB_ACTION = 9
COLOUR = re.compile(r"(?:^|_)(BLUE|YELLOW|GREEN|RED|WHITE|BLACK|PURPLE|ORANGE|PINK|GOLD|SILVER)(?:_|\d|$)")


SCRIPT_READ = re.compile(r"FLD_SCRIPT_READ\((\d+), (\d+), (\d+)\)")
LOCAL_ON = re.compile(r"FLD_LOCAL_FLAG_ON\(\(49152 \+ (\d+)\)\)")


def script_procedures(major, minor, num):
    """{name: body} of a field script FSCR<major>_<minor>_<num>.BF, decompiled once into walkin_exits' CACHE."""
    name = "FSCR%04d_%03d_%03d" % (major, minor, num)
    src = os.path.join(EX, "EN", "SCRIPT", "FIELD", name + ".BF")
    if not os.path.exists(src):
        return {}
    os.makedirs(CACHE, exist_ok=True)
    flow = os.path.join(CACHE, name + ".flow")
    if not os.path.exists(flow):
        subprocess.run([BF_DECOMPILER, src, flow], capture_output=True)
    if not os.path.exists(flow):
        return {}
    text = open(flow, encoding="utf-8", errors="replace").read()
    return dict(re.findall(r"void (\w+)\(\)\s*\{(.*?)\n\}", text, re.S))


def lever_flag(body):
    """The flag the lever's switch keeps, by the chain in the docstring; None when not found."""
    read, local = SCRIPT_READ.search(body), LOCAL_ON.search(body)
    if not (read and local):
        return None
    by_name = script_procedures(*(int(g) for g in read.groups()))
    for b in by_name.values():
        m = re.search(r"FLD_LOCAL_FLAG_CHK\(\(49152 \+ %s\)\) == 1\)" % local.group(1), b)
        if not m:
            continue
        # the branch up to the next local-flag test: 156_5's blue 01 and 03 call their switch inside a story check (if (BIT_CHK(8013) == 0) {...})
        rest = b[m.end():]
        stop = rest.find("FLD_LOCAL_FLAG_CHK")
        branch = rest if stop < 0 else rest[:stop]
        called = [c for c in re.findall(r"(\w+)\(\);", branch) if c in by_name]
        # the switch's own procedure first (its name says so), else the first that tests a flag
        for c in sorted(called, key=lambda c: 0 if "SWITCH" in c.upper() or "LEVER" in c.upper() else 1):
            f = re.search(r"BIT_CHK\((\d+)\)", by_name[c])
            if f:
                return int(f.group(1))
        return None
    return None


def colours(stem):
    """(hit index, colour, procedure name, the switch's flag or None) for each Pull Lever hit whose procedure names a colour."""
    by_index, _ = procedures(stem)
    out = []
    for i, h in enumerate(hits(stem)):
        if h[0x1E] != SUB_ACTION or struct.unpack_from("<h", h, 0x1A)[0] != PULL_LEVER:
            continue
        name, body = by_index.get(h[0x1C], ("", ""))
        m = COLOUR.search(name.upper())
        if m:
            out.append((i, m.group(1).lower(), name, lever_flag(body)))
    return out


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    prefix = args[0] if args else "F15"
    # the hits are BASE's HTB files (walkin_exits.hits), their scripts EN's FHIT_<stem>.BF
    stems = sorted({os.path.basename(p)[:-4] for p in glob.glob(os.path.join(EX, "BASE", "FIELD", "HIT", "F*.HTB"))})
    lines = []
    for stem in stems:
        if not stem.startswith(prefix):
            continue
        try:
            found = colours(stem)
        except Exception as ex:
            print(f"{stem}: skipped ({type(ex).__name__}: {ex})")
            continue
        for i, colour, name, flag in found:
            print(f"{stem} hit {i}: {colour} ({name}), flag {flag}")
            lines.append(f"{stem} {i} {colour} {flag if flag is not None else '-'}")
    if "--write" in sys.argv:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write("# THE LEVERS' COLOURS: field stem, hit index, colour, the switch's flag - from the game's own scripts (database/tools/lever_colours.py)\n")
            f.write("\n".join(lines) + "\n")
        print(f"wrote {len(lines)} levers -> {OUT}")


if __name__ == "__main__":
    main()
