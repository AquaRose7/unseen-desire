#!/usr/bin/env python3
"""THE DOORS THAT LOAD ANOTHER FIELD (RE_FINDINGS section 112): nothing walks through one in this field, whatever the collision mesh has behind it. Which side he stands on comes from
the field's own data: where the game sets him down when he comes back through it (navmesh entrances.txt, written by build_dungeon_navmesh.py), not the door model's facing, which points
the other way for 75 of 119 of them. A door whose script loads its own field (the Annex's door to the Will Seed) moves him through and is left out.

Usage: python link_doors.py <staging navmesh dir with entrances.txt> <out file>
Writes: "F151_004 962.3 800.0 -5633.5 0.000 -1.000" = field, door, the unit way from the door to the side he stands on. p5r.accessibility\\navmesh\\link_doors.txt, read by WalkMap.Thresholds."""
import collections
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ACTIONS = os.path.join(HERE, "..", "..", "p5r.accessibility", "navmesh", "palace_actions.txt")
NEAR_CM = 800.0
# A door whose own BODY reaches into his side, measured live (walked at it: where Joker's centre stops, + 40 cm of his body): written as a seventh
# column, closed in front of the door by WalkMap.Thresholds. Kaneshiro's bank doors stop him 177 cm before their line (the night of 2026-11-11).
BODY_CM = {("F154_001", -1300, -1500): 140.0, ("F154_002", -1200, 3100): 140.0}
LEVEL_CM = 300.0


def main(staging, out_path):
    spawns = collections.defaultdict(list)
    with open(os.path.join(staging, "entrances.txt"), encoding="utf-8", errors="replace") as f:
        for line in f:
            p = line.split()
            if len(p) == 4:
                spawns[p[0]].append((float(p[1]), float(p[2]), float(p[3])))
    rows, own, none = [], 0, 0
    with open(ACTIONS, encoding="utf-8") as f:
        for line in f:
            p = line.split()
            if len(p) < 10 or p[1] != "16":
                continue
            field, x, y, z, nx, nz = p[0], float(p[2]), float(p[3]), float(p[4]), float(p[6]), float(p[7])
            if field == f"F{int(p[8]):03d}_{int(p[9]):03d}":
                own += 1
                continue
            near = [s for s in spawns.get(field, []) if abs(s[1] - y) <= LEVEL_CM and math.hypot(s[0] - x, s[2] - z) <= NEAR_CM]
            if not near or (nx == 0.0 and nz == 0.0):
                none += 1
                continue
            s = min(near, key=lambda q: math.hypot(q[0] - x, q[2] - z))
            side = 1.0 if (s[0] - x) * nx + (s[2] - z) * nz > 0 else -1.0
            body = BODY_CM.get((field, round(x), round(z)))
            rows.append(f"{field} {x:.1f} {y:.1f} {z:.1f} {nx * side:.3f} {nz * side:.3f}" + (f" {body:.0f}" if body else ""))
    with open(out_path, "w", encoding="utf-8", newline="\n") as f:
        f.write("# link_doors.py: a door that loads another field; the unit way from it to the side Joker stands on. The ground behind it is closed in the walk map.\n")
        f.write("\n".join(rows) + "\n")
    print(f"{len(rows)} doors written; {own} load their own field, {none} with no spawn near or no facing: left out")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
