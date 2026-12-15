"""Append ONE field's moving model to a movable.bin (CLAUDE.md: the shipped file holds only swept models; --write would add all 132).
movable_add.py <in.bin> <out.bin> <map e.g. D154_002> <resId> [--partial] [--alias N=M]
Added so: Kaneshiro's machine-room lift (D154_002 resId 2), the night of 2026-11-11 — swept old vs new with WT_POSES first.
--resync: step over an animation's embedded effect list (movable_collision.RESYNC; Futaba's 155_3 floor M155_037, 2026-11-14).
--partial: keep the animations read before data the reader does not know (movable_collision.PARTIAL_OK; the vault rings, 154_5).
--alias N=M: write animation N with animation M's triangles — the vault rings' field script plays animation 2 for "already open"
(FINI_154_005 MAPOBJ_SET: MDL_ANIM(ring, 2) only once its flag 7201 / 7202 / 7203 is set), the end of animation 1, the opening."""
import os, struct, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import movable_collision as mc

src, dst, map_name, want = sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4])
mc.PARTIAL_OK = "--partial" in sys.argv
mc.RESYNC = "--resync" in sys.argv   # past an embedded effect list, the next animation where the rest parses to the end (155_3's M155_037)
aliases = [tuple(int(x) for x in a.split("=", 1)[1].split("=")) for a in sys.argv if a.startswith("--alias=")]
d = open(src, "rb").read()
assert d[:4] == b"P5MV"
count = struct.unpack_from("<I", d, 4)[0]
# walk the existing entries (to check this one is not there already)
o, have = 8, set()
for _ in range(count):
    major, minor, res_id, mj, mi, n = struct.unpack_from("<HHHHHH", d, o); o += 12
    have.add((major, minor, res_id))
    for _ in range(n):
        anim, nt = struct.unpack_from("<iI", d, o); o += 8 + nt * 36
assert o == len(d), (o, len(d))
major, minor = int(map_name[1:4]), int(map_name[5:8])
assert (major, minor, want) not in have, "already in the file"
new = None
for res_id, mid, name, poses in mc.field_moving(map_name):
    if res_id == want:
        new = (res_id, mid, name, poses)
assert new, "no such moving model"
res_id, (mj, mi), name, poses = new
by_anim = dict(poses)
for n, m in aliases:
    assert m in by_anim and n not in by_anim, (n, m, sorted(by_anim))
    poses = poses + [(n, by_anim[m])]
out = bytearray(d)
struct.pack_into("<I", out, 4, count + 1)
out += struct.pack("<HHHHHH", major, minor, res_id, mj, mi, len(poses))
for anim, tris in poses:
    out += struct.pack("<iI", anim, len(tris))
    for t in tris:
        out += struct.pack("<9f", *t)
open(dst, "wb").write(out)
print(f"{count} -> {count + 1} models: added {name} (resId {res_id}, model {mj}_{mi}, {len(poses)} poses) of {map_name} -> {dst}")
