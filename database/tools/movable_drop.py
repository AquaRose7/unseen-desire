#!/usr/bin/env python3
"""TAKE MOVING MODELS OUT of navmesh/movable.bin, by field and resId, leaving every other entry byte for byte (a full
movable_collision.py --write rebuild changes 30+ other models: 154 -> 187, 2026-11-11). For entries the tool should never
have written: a DOOR MODEL laid out under a node not named a door (154_11's "Dummy01", 54_101, resId 11: its closed pose
walled the doorway and the card reader had "no walking route"; movable_collision.py now leaves such nodes out by
action_hits.is_door_layout, as palace_actions does).
Usage: python movable_drop.py <src movable.bin> <dst> F154_011:11 [F159_003:22 ...]"""
import struct, sys

src, dst, drops = sys.argv[1], sys.argv[2], sys.argv[3:]
want = {(int(d[1:4]), int(d[5:8]), int(d.split(":")[1])) for d in drops}
d = open(src, "rb").read()
assert d[:4] == b"P5MV"
n = struct.unpack_from("<I", d, 4)[0]
o, kept, gone = 8, [], []
for _ in range(n):
    start = o
    major, minor, res_id, mj, mi, np_ = struct.unpack_from("<HHHHHH", d, o); o += 12
    for _ in range(np_):
        anim, nt = struct.unpack_from("<iI", d, o); o += 8 + nt * 36
    (gone if (major, minor, res_id) in want else kept).append(((major, minor, res_id, mj, mi), d[start:o]))
assert o == len(d), "trailing bytes"
missing = want - {g[0][:3] for g in gone}
assert not missing, f"not in the file: {missing}"
open(dst, "wb").write(b"P5MV" + struct.pack("<I", len(kept)) + b"".join(b for _, b in kept))
for (major, minor, res_id, mj, mi), _ in gone:
    print("dropped field %d_%d resId %d model M%03d_%03d" % (major, minor, res_id, mj, mi))
print(n, "->", len(kept), "entries")
