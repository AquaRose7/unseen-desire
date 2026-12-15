#!/usr/bin/env python3
"""MEMENTOS' STORY WALLS (Haru, 2026-11-03: "I was able to auto walk inside a door and broke the game, then I can go to lower area where I
shouldn't"): a fixed Mementos area's lock wall (Aiyatsbus' end, 191_61: "...I didn't expect this wall to still be here.") is a laid-out model
(M191_001, "m191_001gate") whose collision the field's start script switches off only once the story opens it:

    var1 = FLD_OBJ_CNV_RESHND(19);
    if (BIT_CHK(10106) == 1) { FLD_MODEL_ANIM(var1, 2, ...); FLD_OBJ_MODEL_COLLIS(var1, 0); }

The walk map holds only the floor pieces, so the auto walk's rail went through it (RE_FINDINGS §116). This writes each such wall: its field,
the flag that opens it, its room model and its collision box in that room model's own space (x0 z0 x1 z1 y0 y1). The mod turns the box
with the live floor piece and closes it in the walk map while the flag is off (Native\\MementosGates).

Writes navmesh/mementos_gates.txt. Usage: python mementos_gates.py [--write]"""
import glob
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dungeon_map as dm  # noqa: E402
import gfs_collision as g  # noqa: E402
import movable_collision as mc  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
TOOL = os.path.join(HERE, "BfDecompiler", "bin", "Release", "net9.0", "BfDecompiler.exe")
OUT = os.path.join(HERE, "..", "..", "p5r.accessibility", "navmesh", "mementos_gates.txt")


def walls_of(flow):
    """[(resId, flag)] of a start script: a model whose collision goes off under BIT_CHK(flag) == 1."""
    out = []
    handles = {m.group(1): int(m.group(2), 0) for m in re.finditer(r"(\w+) = FLD_OBJ_CNV_RESHND\((0x[0-9A-Fa-f]+|\d+)\);", flow)}
    for m in re.finditer(r"if \(BIT_CHK\((\d+)\) == 1\)\s*\{(.*?)\}", flow, re.S):
        for c in re.finditer(r"FLD_OBJ_MODEL_COLLIS\((\w+), 0\)", m.group(2)):
            if c.group(1) in handles:
                out.append((handles[c.group(1)], int(m.group(1))))
    return out


def model_box(major, minor, matrix):
    """The model's rest-pose collision, placed by the layout matrix: (x0, z0, x1, z1, y0, y1) in the room model's space, or None."""
    p = os.path.join(mc.OBJECTS, "M%03d_%03d.GMD" % (major, minor))
    if not os.path.exists(p):
        return None
    d = open(p, "rb").read()
    kids = []
    for s0 in g.find_collision_roots(d):
        try:
            kids.append(mc.read_tree(g.R(d, s0), collis=True))
        except Exception:
            pass
    root = {"name": "RootNode", "t": (0.0, 0.0, 0.0), "q": (0.0, 0.0, 0.0, 1.0), "s": (1.0, 1.0, 1.0), "meshes": [], "props": {}, "kids": kids, "collis": False}
    tris = mc.pose_tris(root, {})
    if not tris:
        return None
    pts = [g.xf(matrix, t[i:i + 3]) for t in tris for i in (0, 3, 6)]
    xs, ys, zs = [q[0] for q in pts], [q[1] for q in pts], [q[2] for q in pts]
    return min(xs), min(zs), max(xs), max(zs), min(ys), max(ys)


def main():
    write = "--write" in sys.argv
    rows = []
    with tempfile.TemporaryDirectory() as work:
        for bf in sorted(glob.glob(r"D:\P5R_Extracted\EN\FIELD\INIT\FINI_19*.BF")):
            name = os.path.basename(bf)
            copy = os.path.join(work, name)
            shutil.copy2(bf, copy)
            subprocess.run([TOOL, copy], capture_output=True, timeout=180)
            flow = copy[:-3] + ".flow"
            if not os.path.exists(flow):
                continue
            walls = walls_of(open(flow, encoding="utf-8", errors="replace").read())
            if not walls:
                continue
            major, minor = int(name[5:8]), int(name[9:12])
            map_path = os.path.join(dm.EXTRACT, "FIELD", "MAP", "D%03d_%03d.MAP" % (major, minor))
            if not os.path.exists(map_path):
                continue
            rooms, _ = dm.read_map(map_path)
            for res, flag in walls:
                for room in {r["model"] for r in rooms}:
                    for node, mm, mat, res_id in mc.layout_matrices(room):
                        if res_id != res:
                            continue
                        box = model_box(mm[0], mm[1], mat)
                        if box is None:
                            continue
                        rows.append("F%03d_%03d %d %s %s" % (major, minor, flag, room, " ".join("%.0f" % v for v in box)))
                        print(f"F{major:03d}_{minor:03d}: {node} (M{mm[0]:03d}_{mm[1]:03d}, res {res}) in {room}, opened by flag {flag}: box {box}", flush=True)
    print(len(rows), "walls")
    if write:
        with open(OUT, "w", newline="\n") as f:
            f.write("# mementos_gates.py --write: a field, the flag that opens its wall, the room model, the wall's box in it (x0 z0 x1 z1 y0 y1)\n")
            f.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
