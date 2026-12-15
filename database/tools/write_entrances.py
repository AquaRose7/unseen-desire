#!/usr/bin/env python3
"""Write walktest's navmesh\\entrances.txt ("F151_001 x y z" = every FBN entrance point of every Palace field) WITHOUT
rebuilding the walk maps — the mod does not ship it, and `walktest` (sweep, --plan) needs it.

    python write_entrances.py <dir>     -> <dir>\\navmesh\\entrances.txt (1421 rows, 2026-09-28)

Stage a walktest <dir> as: <dir>\\navmesh\\*.tri (copy p5r.accessibility\\navmesh), palace_actions.txt, and this file."""
import glob, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dungeon_map as dm

out = os.path.join(sys.argv[1], "navmesh")
os.makedirs(out, exist_ok=True)
rows = []
for mp in sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP"))):
    name = "F" + os.path.basename(mp)[1:8]
    major, minor = int(name[1:4]), int(name[5:8])
    for fbn in sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "DATA", "F%03d_%03d_*.FBN" % (major, minor)))):
        for kind, (x, y, z) in dm.fbn_points(fbn):
            if kind == "entr": rows.append("%s %.1f %.1f %.1f" % (name, x, y, z))
with open(os.path.join(out, "entrances.txt"), "w") as f:
    f.write("\n".join(rows) + "\n")
print(len(rows), "entrances ->", os.path.join(out, "entrances.txt"))
