#!/usr/bin/env python3
"""FOG LIFTED BY A TRIGGER: the Palace areas a walk-in hit's script reveals, where the map has no hidden block of its own (the sub-type 14
hit whose flag slot 3 is the area's flag, read live by Native\\HitRecords). Kaneshiro's guard room (154_3, flag 0x20000499) is revealed
only by D03_03_GuardRoomEncount_Right / _Left (hits 8 / 9: BIT_ON(7321)); U ranked it with the areas "a scene or another field reveals"
and sent Haru to a bag with "Unexplored, 2" in the list (2026-11-11). With this file the mod takes such a hit, while the game has it on
(HitRecords.TryLive: its enabled bit and its six flag slots), as the area's block: U walks into it like any other.

THE RULE: a hit with no prompt and no name (a walk-in: entering it runs it) and not sub-type 14, whose procedure — or one it calls,
two levels down — does BIT_ON(n) of a fog area's flag (the PARTS sheets' type 18 / 27 records). A hit with a prompt runs only when its
action is chosen (a duct's Crawl), and the thing is listed by its own name already: left out. n is the script's bit number; the flag is
MementosGates.FullId's (sections of 3072, 3072, 5120, 512, 512, 512).

Writes p5r.accessibility/navmesh/fog_triggers.txt: "F154_003_00 8 20000499" = field stem, hit index, the area's flag (hex).
Usage: python fog_triggers.py [--write] [filter]     (filter: a stem prefix, e.g. F154)"""
import glob, os, re, struct, sys
import walkin_exits as we
import roadmap as rm

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "fog_triggers.txt")
SIZES = (3072, 3072, 5120, 512, 512, 512)


def full_id(n):
    for s, size in enumerate(SIZES):
        if n < size:
            return (s << 28) | n
        n -= size
    return None


def fog_flags():
    flags = set()
    for p in glob.glob(os.path.join(rm.BASE, "PARTS_*.BIN")):
        a, b = os.path.basename(p)[6:-4].split("_")
        for r in rm.sheet_records("PARTS", int(a), int(b)):
            if r["type"] in (18, 27) and r["flag"] != -1:
                flags.add(r["flag"])
    return flags


def bits_set(name, body, by_name, depth=2, seen=None):
    """{bit: conditional?} the procedure sets, following its calls `depth` levels."""
    seen = seen if seen is not None else {name}
    out = {}
    for m in re.finditer(r"BIT_ON\((\d+)\)", body):
        # inside an if / else / while: the line is indented deeper than the procedure's own statements
        line_start = body.rfind("\n", 0, m.start()) + 1
        indent = len(body[line_start:m.start()]) - len(body[line_start:m.start()].lstrip())
        out[int(m.group(1))] = out.get(int(m.group(1)), True) and indent > 4
    if depth > 0:
        for callee in re.findall(r"(\w+)\(\);", body):
            if callee in by_name and callee not in seen:
                seen.add(callee)
                for n, cond in bits_set(callee, by_name[callee], by_name, depth - 1, seen).items():
                    out[n] = out.get(n, True) and cond
    return out


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F1")
    fog = fog_flags()
    rows = []
    for p in sorted(glob.glob(os.path.join(we.EX, "BASE", "FIELD", "HIT", flt + "*.HTB"))):
        stem = os.path.basename(p)[:-4]
        if not re.fullmatch(r"F1[5-6]\d_\d{3}_\d{2}", stem):
            continue
        hits = we.hits(stem)
        by_index, by_name = we.procedures(stem)
        for i, h in enumerate(hits):
            if len(h) < 0x1F or h[0x1C] not in by_index or h[0x1E] == 14:
                continue
            prompt, text = h[0x19], struct.unpack_from("<h", h, 0x1A)[0]
            name, body = by_index[h[0x1C]]
            for n, cond in sorted(bits_set(name, body, by_name).items()):
                f = full_id(n)
                if f not in fog:
                    continue
                walk_in = prompt == 0 and text == 0
                print(f"{stem} hit {i} {name}: fog flag {f:08X}" + (" (inside a condition)" if cond else "")
                      + ("" if walk_in else f"  LEFT OUT: prompt {prompt}, text {text}"))
                if walk_in:
                    rows.append(f"{stem} {i} {f:08X}")
    print(len(rows), "rows")
    if write:
        with open(OUT, "w", encoding="utf-8", newline="\n") as o:
            o.write("# fog_triggers.py --write: field stem, hit index, the fog area's flag it reveals (hex): a walk-in hit with no block of the area's own\n")
            o.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
