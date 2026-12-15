#!/usr/bin/env python3
"""A KICK DOWN THAT OPENS A WAY (RE_FINDINGS §131): a Palace action hit "Kick Down" (FLDACTIONNAME 39 / 40, sub-type 9) whose procedure - or
the event script it reads - plays Joker's kick (add_motion_DOOR_KICK) and then a laid-out part's animation, the part falling into the way it
opens, and sets a story bit (155_3's D155_03_c_10_START: FSCR0155_003_010 plays 1605's animation 1, BIT_ON(7602); 155_6's KickBoard: 54,
animation 1, BIT 10966). Haru, 2026-11-14: "a place that says no route but when I went there I was able to press something to make a route".

Writes p5r.accessibility\\navmesh\\kick_parts.txt: "F155_003_00 24 1605 1 7602" = HTB stem, the Kick Down's hit, the part's id (as
movable.bin keys it), the animation the kick leaves it in, the bit set once kicked. A hit whose part or bit is not found is printed and left out.
Usage: python kick_parts.py [--write] [filter]     (filter: a stem prefix, default F1)"""
import glob, os, re, struct, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import walkin_exits as we  # noqa: E402
from digit_rows import event_script  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "kick_parts.txt")
KICK_IDS = (39, 40)
ACTION_SUB = 9


def kicked_part(body):
    """(part id, animation) of the first part animated after Joker's kick in this body, or None."""
    at = body.find("add_motion_DOOR_KICK")
    if at < 0: return None
    for call in re.finditer(r"(?:MDL_ANIM|FLD_MODEL_ANIM)\((\w+), (\d+),", body[at:]):
        # the handle as it stands at this call: a script reuses one variable (155_6's var17 = 54, then 64009, then 64013)
        before = body[:at + call.start()]
        handle = [m.group(1) for m in re.finditer(re.escape(call.group(1)) + r" = FLD_OBJ_CNV_RESHND\((\d+)\);", before)]
        if handle: return int(handle[-1]), int(call.group(2))
    return None


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F1")
    if write and any(not a.startswith("--") for a in sys.argv[1:]):
        sys.exit("--write rewrites the whole table: run it without a filter (a filter would leave only its own rows)")
    rows = []
    for p in sorted(glob.glob(os.path.join(we.EX, "BASE", "FIELD", "HIT", flt + "*.HTB"))):
        stem = os.path.basename(p)[:-4]
        if not re.fullmatch(r"F1\d\d_\d{3}_\d{2}", stem): continue
        hits = we.hits(stem)
        by_index, by_name = None, None
        for i, h in enumerate(hits):
            if len(h) < 0x1F or h[0x1E] != ACTION_SUB or struct.unpack_from("<h", h, 0x1A)[0] not in KICK_IDS: continue
            if by_index is None: by_index, by_name = we.procedures(stem)
            if h[0x1C] not in by_index: continue
            name, body = by_index[h[0x1C]]
            bit = re.search(r"BIT_ON\((\d+)\);", body)
            part = kicked_part(body)
            read = re.search(r"FLD_SCRIPT_READ\((\d+), (\d+), (\d+)\)", body)
            if part is None and read:
                for proc in event_script(int(read.group(1)), int(read.group(2)), int(read.group(3))).values():
                    part = kicked_part(proc)
                    if part: break
            if part is None or not bit:
                print(f"{stem} hit {i} {name}: part {part}, bit {bit and bit.group(1)} - left out")
                continue
            rows.append((stem, i, part[0], part[1], int(bit.group(1))))
            print(f"{stem} hit {i} {name}: kicks part {part[0]} into animation {part[1]}, bit {bit.group(1)}")
    print(len(rows), "kick downs")
    if write:
        with open(OUT, "w", encoding="utf-8", newline="\n") as o:
            o.write("# kick_parts.py --write: HTB stem, the Kick Down's hit, the part it kicks (movable.bin id), the animation the kick leaves it in, the bit set once kicked\n")
            o.write("\n".join(" ".join(str(x) for x in r) for r in rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
