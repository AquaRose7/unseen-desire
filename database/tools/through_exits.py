#!/usr/bin/env python3
"""THROUGH-EXITS: real-world hits whose script MOVES Joker to another part of the SAME field — Shibuya's ticket gates
(GATE_IN_HIKARIE: FLD_PC_GET_RESHND, then FLD_MODEL_SET_TRANSLATE of the player 3 m on; no CALL_FIELD). The mod routes
through them as a Palace routes through its jumps (FieldNavigator.ThroughEdges; Haru's night 2026-10-26: eight "No walking
route" in the Underground Walkway). An exit whose script, or one it calls, holds a CALL_FIELD leaves the field: never one
(the walkway's "Station Square", "Underground Mall", "Central Street" sit between two islands too — the first build took
them for gates, 2026-10-27).

The PUSH: a gate goes ONE way. Its script adds an offset to the player's position and turns it by a yaw (position_rotate:
x' = dx cos + dz sin, z' = dz cos - dx sin; GATE_IN_HIKARIE = (0, 300) at 90 = east, GATE_OUT_HIKARIE at -90 = west — checked
live: Go Inside moved Joker from the walkway east onto the platform side, 2026-10-27). Linked both ways, the platform side's
route out said "via Go Inside Ticket Gate" where the game's prompt is "Go Outside Ticket Gate" (review, checked live).

Writes navmesh/through_exits.txt: "F001_002_00 12 -300.0 0.0" = field stem, hit index, the push in cm (x, z; left out when the
script's offset is not found: then both ways). The mod links the hit's own spot to where the push lands (the OUT gate's far
side 1.5 m out was still inside the barrier: one-way edges found no way out, live 2026-10-27).
Usage: python through_exits.py [--write] [filter]     (filter: a stem prefix, e.g. F001)"""
import glob, math, os, re, struct, sys
import walkin_exits as we

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "through_exits.txt")

OFFSET = re.compile(r"(sfVar\d+) = \((sfVar\d+) \+ (-?[\d.]+)f\);\s*\n\s*(sfVar\d+) = \((sfVar\d+) \+ (-?[\d.]+)f\);\s*\n"
                    r"\s*(sfVar\d+) = \((sfVar\d+) \+ (-?[\d.]+)f\);(?:\s*\n\s*(sfVar\d+) = (-?\d+);)?")


def bodies_of(name, body, by_name):
    return [body] + [by_name[c] for c in re.findall(r"(\w+)\(\);", body) if c in by_name and c != name]


def moves_player(text):
    """The procedure (or one it calls) takes the player's handle and translates a model, and calls no field."""
    return "FLD_PC_GET_RESHND" in text and "FLD_MODEL_SET_TRANSLATE" in text and "CALL_FIELD" not in text


def push(text):
    """How far (x, z, cm) the script moves the player, or None: the first offset added to the player's position, turned by
    the yaw that follows it when position_rotate() is called."""
    m = OFFSET.search(text)
    if not m: return None
    dx, dz = float(m.group(3)), float(m.group(9))
    if m.group(11) is not None and "position_rotate()" in text:
        a = math.radians(int(m.group(11)))
        dx, dz = dx * math.cos(a) + dz * math.sin(a), dz * math.cos(a) - dx * math.sin(a)
    return None if math.hypot(dx, dz) < 1 else (dx, dz)


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F0")
    rows = []
    for htb in sorted(glob.glob(os.path.join(we.EX, "BASE", "FIELD", "HIT", flt + "*.HTB"))):
        stem = os.path.basename(htb)[:-4]
        if not stem[1:4].isdigit() or int(stem[1:4]) >= 100: continue
        hs = we.hits(stem)
        if not hs: continue
        by_index, by_name = we.procedures(stem)
        for i, h in enumerate(hs):
            if h[0x1C] not in by_index: continue
            name, body = by_index[h[0x1C]]
            text = "\n".join(bodies_of(name, body, by_name))
            if moves_player(text):
                p = push(text)
                rows.append(f"{stem} {i}" + (f" {p[0]:.1f} {p[1]:.1f}" if p else ""))
                print(stem, i, name, "push", "?" if p is None else f"({p[0]:.0f}, {p[1]:.0f})")
    print(len(rows), "through-exits")
    if write:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write("# through_exits.py --write: field stem, hit index, the push x z in cm (an exit whose script moves Joker on in the same field)\n")
            f.write("\n".join(rows) + "\n")
        print("->", OUT)


if __name__ == "__main__":
    main()
