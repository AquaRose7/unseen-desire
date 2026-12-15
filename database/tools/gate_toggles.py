#!/usr/bin/env python3
"""WHAT A FLOAT SWITCHES (2026-12-06, the switch puzzles; Haru: "can we make a way so a route can be made to the yellow button"): in
Okumura's Transfer Line half the airlocks' own procedures flip the green gates as Joker floats through - zero_G_move_07_to_06 { ...;
ZERO_G_move_SET(); gate_green_chenge(); }, and gate_green_chenge toggles 7998 (if (BIT_CHK(7998) == 0) { BIT_ON(7998); ... } else
if (BIT_CHK(7998) == 1) { BIT_OFF(7998); ... }). The route to a lever plans through those flips (FieldNavigator's switch routes).

A call inside a condition keeps it: zero_G_move_06_to_07 flips only while 8002 is on (else it plays the event e342_022 the first time) -
written "7998 if 8002=1"; the mod plans through such a float only while its condition holds now (else the effect is not known).

A call that SETS a switch flag (one some float toggles) is kept too, "+": the same float's other branch, while 8002 is off, plays e342_022,
which BIT_ON(7998) - written "+7998 8002=0" (the route plans it as "set on").

Writes p5r.accessibility/navmesh/gate_toggles.txt: "F156_006_00 13 7998", "F156_006_00 4 7998 8002=1", "F156_006_00 4 +7998 8002=0" =
field stem, hit, flag (+ = set on), condition.
Usage: python gate_toggles.py [--write] [filter]     (filter: a stem prefix, default F156)"""
import os, re, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import hits, procedures  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
WARPS = os.path.join(HERE, "..", "..", "p5r.accessibility", "navmesh", "palace_warps.txt")
OUT = os.path.join(HERE, "..", "..", "p5r.accessibility", "navmesh", "gate_toggles.txt")
CALL = re.compile(r"(\w+)\(\);")
IF = re.compile(r"if \(BIT_CHK\((\d+)\) == ([01])\)")


def toggled(body):
    """The flags a procedure toggles: BIT_CHK(F) then both BIT_ON(F) and BIT_OFF(F) in it."""
    out = []
    for f in set(re.findall(r"BIT_CHK\((\d+)\)", body)):
        if re.search(r"BIT_ON\(%s\);" % f, body) and re.search(r"BIT_OFF\(%s\);" % f, body):
            out.append(int(f))
    return sorted(out)


def block_end(body, start):
    """The index of the brace closing the block opened at the first '{' from <start>; -1 when none."""
    open_at = body.find("{", start)
    if open_at < 0:
        return -1
    depth = 0
    for k in range(open_at, len(body)):
        depth += {"{": 1, "}": -1}.get(body[k], 0)
        if depth == 0:
            return k
    return -1


def condition(body, at):
    """The flag condition a call at <at> sits under, as (flag, must be on): inside an if's own block, or inside the else block right after
    it (braces matched - review 32); None when no such if holds it."""
    for m in reversed([m for m in IF.finditer(body) if m.start() < at]):
        flag, want = int(m.group(1)), m.group(2) == "1"
        close = block_end(body, m.end())
        if close < 0:
            continue
        if at < close:
            return flag, want
        rest = body[close + 1:]
        stripped = rest.lstrip()
        if stripped.startswith("else") and not stripped.startswith("else if"):
            else_start = close + 1 + (len(rest) - len(stripped))
            else_close = block_end(body, else_start)
            if else_start < at < else_close:
                return flag, not want
    return None


def rows(stem, warp_hits):
    """(hit, flag, set: bool, condition, procedure name) - set False = it toggles the flag, True = it turns it on."""
    by_index, by_name = procedures(stem)
    gates = []
    for i, h in enumerate(hits(stem)):
        if i in warp_hits:
            name, body = by_index.get(h[0x1C], ("", ""))
            gates.append((i, name, body))
    # the switch flags: what some float toggles
    switch = {f for _, name, body in gates for c in CALL.finditer(body) if c.group(1) in by_name and c.group(1) != name for f in toggled(by_name[c.group(1)])}
    out = []
    for i, name, body in gates:
        for c in CALL.finditer(body):
            if c.group(1) not in by_name or c.group(1) == name:
                continue
            callee = by_name[c.group(1)]
            cond = condition(body, c.start())
            flips = toggled(callee)
            for f in flips:
                out.append((i, f, False, cond, name))
            for f in sorted(switch - set(flips)):
                if re.search(r"BIT_ON\(%d\);" % f, callee):
                    out.append((i, f, True, cond, name))
    return out


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    prefix = args[0] if args else "F156"
    warp_hits = {}
    for line in open(WARPS, encoding="utf-8"):
        if line.startswith("#"):
            continue
        f = line.split()
        if len(f) > 2 and f[0].startswith(prefix):
            warp_hits.setdefault(f[0] + "_00", set()).add(int(f[1]))
    lines = []
    for stem in sorted(warp_hits):
        for i, flag, sets, cond, name in rows(stem, warp_hits[stem]):
            tail = f" {cond[0]}={1 if cond[1] else 0}" if cond else ""
            print(f"{stem} hit {i} ({name}): {'sets' if sets else 'toggles'} {flag}{tail}")
            lines.append(f"{stem} {i} {'+' if sets else ''}{flag}{tail}")
    if "--write" in sys.argv:
        with open(OUT, "w", encoding="utf-8", newline="\n") as fh:
            fh.write("# WHAT A FLOAT SWITCHES: field stem, hit, the flag it toggles (+ = turns on), [a condition flag=1/0] (database/tools/gate_toggles.py)\n")
            fh.write("\n".join(lines) + "\n")
        print(f"wrote {len(lines)} rows -> {OUT}")


if __name__ == "__main__":
    main()
