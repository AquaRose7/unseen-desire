#!/usr/bin/env python3
"""A Metaverse field's PLACED ROOM PARTS at runtime (read-only, from outside; prep for Mementos, 2026-10-23):
fieldWork + 0x2A0 (object kind 0xB) -> [0x8D + cell] = the part in grid cell (cell = cx * 16 + cy, 16 x 16; FUN_1411A67C0,
FUN_1411A6650); a part is kind 0xC, its transform node at [0x80] (FUN_141550900 case 0xC). For a Palace field the room
list is known offline (FIELD\\MAP\\Dmmm_nnn.MAP: model, grid x / y, quarter turns), so this prints, per part: the cell, the
node's position candidates and every u16 / u32 / string in the part that could be its MODEL id — to find the offset that
names the tile (then a Mementos floor, generated per visit, can be read the same way).
Usage: python map_parts.py [--dump N] [--record FILE]   (--dump: hex of the first N bytes of each part; --record: the
       floor as "cell model turns x y z" lines, the walktest input — RE §101b: the model is packed in the part's head)"""
import os, struct, sys
from slot_info import k32, pid_of, rd

dump = int(sys.argv[sys.argv.index("--dump") + 1], 0) if "--dump" in sys.argv else 0
out_path = sys.argv[sys.argv.index("--record") + 1] if "--record" in sys.argv else None
record = [] if out_path else None
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or bytes(8))[0]
node = q(0x142900BF8)
w = q(node + 0x48) if node else 0
if not w:
    sys.exit("no field work")
major, minor = struct.unpack("<HH", rd(h, w + 0x1F0, 4))
dng_no, dng_level = struct.unpack("<HH", rd(h, w + 0x1FE, 4))
print(f"field {major}_{minor}  dng no {dng_no} level {dng_level}")
root = q(w + 0x2A0)
kind = (q(root) >> 58) & 0x3F
print(f"manager {root:#x} kind {kind:#x}")
if kind != 0xB:
    sys.exit("manager is not kind 0xB")

# the MAP's own models, to look for in each part
mp = os.path.join(r"D:\P5R_Extracted\BASE\FIELD\MAP", "D%03d_%03d.MAP" % (major, minor))
want = {}
if os.path.exists(mp):
    sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "tools"))
    import dungeon_map as dm
    rooms, step = dm.read_map(mp)
    for r in rooms:
        print(f"  MAP: {r['model']} grid ({r['gx']}, {r['gy']}) turns {r['turns']} index {r['index']}")
        mj, mn = int(r["model"][1:4]), int(r["model"][5:8])
        want[(mj, mn)] = r["model"]
for cell in range(256):
    p = q(root + (0x8D + cell) * 8)
    if not p:
        continue
    k = (q(p) >> 58) & 0x3F
    b = rd(h, p, 0x800) or bytes(0x800)
    nd = q(p + 0x80 * 8)
    pos = struct.unpack("<3f", rd(h, nd + 0xA0, 12) or bytes(12)) if nd else (0, 0, 0)
    hits = []
    for o in range(0, len(b) - 4, 2):
        a, c = struct.unpack_from("<HH", b, o)
        if (a, c) in want:
            hits.append(f"+{o:#x}={want[(a, c)]}")
    strs = []
    for o in range(0, len(b) - 8, 8):              # pointers to a short ASCII name ("f051_010" …)
        ptr = struct.unpack_from("<Q", b, o)[0]
        if 0x10000 < ptr < 0x7FFFFFFFFFFF:
            s = rd(h, ptr, 24) or b""
            t = s.split(b"\0")[0]
            if 4 <= len(t) and all(32 <= ch < 127 for ch in t) and (b"_" in t or b"/" in t):
                strs.append(f"[{o:#x}]->{t.decode()}")
    head = q(p)                                    # the model, packed in the head (RE §101b): major >> 20 & 0xFFF, minor & 0xFFFF
    model = "F%03d_%03d" % ((head >> 20) & 0xFFF, head & 0xFFFF)
    turns = b[0x378]
    print(f"cell {cell:3} ({cell >> 4},{cell & 15}) {model} turns {turns} part {p:#x} kind {k:#x} node {nd:#x} pos ({pos[0]:.0f}, {pos[1]:.0f}, {pos[2]:.0f})")
    if record is not None:
        record.append(f"{cell} {model} {turns} {pos[0]:.0f} {pos[1]:.0f} {pos[2]:.0f}")
    if hits: print("    model pair at", " ".join(hits[:6]))
    if strs: print("    names", " ".join(strs[:6]))
    if dump:
        for o in range(0, dump, 32):
            print(f"    {o:04x} " + b[o:o + 32].hex(" "))
if record is not None:
    with open(out_path, "w") as f:
        f.write(f"# field {major}_{minor}, dng {dng_no} level {dng_level}: cell model turns x y z (map_parts.py --record)\n")
        f.write("\n".join(record) + "\n")
    print("recorded", len(record), "parts to", out_path)
