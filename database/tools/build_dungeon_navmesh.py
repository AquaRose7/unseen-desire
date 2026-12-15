#!/usr/bin/env python3
"""Assemble one walk map per Palace field from its room layout (FIELD\\MAP\\Dmmm_nnn.MAP, see dungeon_map.py and
NAVIGATION_PREP.md §1) — the rooms' shipped navmesh\\F0mm_nnn.tri placed on the grid, turned, and the TURNED rooms stood
up — written as Fmmm_nnn.tri under the RUNTIME field id (F151_001.tri …), the name WalkMap.For(major, minor) asks for.
Also writes entrances.txt (every FBN entrance per field: "F151_001 x y z") for the offline pathfinder test.
Usage: python build_dungeon_navmesh.py <out dir> [filter]     (STAGING only until Haru's go-ahead: the shipped folder is
       p5r.accessibility\\navmesh, and a file there changes what the mod says in a Palace)"""
import contextlib, glob, io, os, struct, sys
import dungeon_map as dm
import gfs_collision as g

from placed_objects import object_tris, fbn_objects   # shared with build_navmesh.py (2026-10-18)
import fixed_layouts   # the rooms' FIXED laid-out models: the Throne Room's stage (navmesh\fixed_layouts.txt, 2026-11-13)

out = sys.argv[1]
flt = sys.argv[2] if len(sys.argv) > 2 else ""
os.makedirs(out, exist_ok=True)
maps = sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP")))
written = 0
with open(os.path.join(out, "entrances.txt"), "w") as ent:
    for mp in maps:
        name = "F" + os.path.basename(mp)[1:8]
        if flt not in name: continue
        rooms, step = dm.read_map(mp)
        tris = []
        for r in rooms:
            t = dm.load_tri(r["model"])
            if t: tris += dm.place(t, r["gx"], r["gy"], r["turns"], 1, step)
        if not tris: continue
        # the field's placed objects (chairs, statues, chests …): their collision boxes, placed as the FBN says
        major, minor = int(name[1:4]), int(name[5:8])
        placed = set()
        for fbn in sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "DATA", "F%03d_%03d_*.FBN" % (major, minor)))):
            for om, on, pos, q in fbn_objects(fbn):
                if (om, on, pos) in placed: continue
                placed.add((om, on, pos))
                m = g.qmat(q, pos, (1, 1, 1))
                for t in object_tris(om, on):
                    tris.append(g.xf(m, t[0:3]) + g.xf(m, t[3:6]) + g.xf(m, t[6:9]))
        # the room's fixed laid-out models (fixed_layouts.py: collision of their own, no animations, not a door, no script names them) - once each
        for t in fixed_layouts.fixed_tris("D" + name[1:]):
            if tuple(t) not in placed: tris.append(t); placed.add(tuple(t))
        with open(os.path.join(out, name + ".tri"), "wb") as f:
            f.write(b"P5NV" + struct.pack("<I", len(tris)))
            for t in tris: f.write(struct.pack("<9f", *t))
        written += 1
        major, minor = int(name[1:4]), int(name[5:8])
        for fbn in sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "DATA", "F%03d_%03d_*.FBN" % (major, minor)))):
            for kind, (x, y, z) in dm.fbn_points(fbn):
                if kind == "entr": ent.write("%s %.1f %.1f %.1f\n" % (name, x, y, z))
print("assembled %d Palace fields -> %s" % (written, os.path.abspath(out)))
