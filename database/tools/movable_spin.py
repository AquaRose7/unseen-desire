#!/usr/bin/env python3
"""SPINNING MODELS: a moving model whose collision only TURNS about the vertical (Kaneshiro's vault rings, 154_5: three locked by PINs, three
the Control Panel turns), read by the game's own live facing instead of its animations (two of whose data blocks the reader cannot step over:
movable_collision.py's PARTIAL_OK keeps animations 0 and 1 only, and the panel sets the rings with animations 2, 4 and 5).

For each listed model: its collision node's LAID-OUT facing in the field — the yaw of the node's world X axis, atan2(z, x) in degrees, the
same reading as the game's live node matrix (LayoutModels, node 0, + 0x20 the X axis row) — and its laid-out pivot (the node's world place).
The mod turns the model's laid-out triangles (movable.bin, pose -1) by (live yaw - laid yaw) about the pivot, moved to the live place.
Checked: ring 2 (resId 3201) laid out reads -30.0 here and (0.866, 0, -0.5) = -30 live while closed (Haru's game, 2026-11-11); rings 1 / 3
read +20 / -40, the angles their gaps predict (gap at 90 degrees when open, live yaw 0).

Writes p5r.accessibility/navmesh/moving_spin.txt: "F154_005 3201 -30.00 2.9 0.0 -500.8" = field stem, resId, laid yaw, pivot x y z.
Usage: python movable_spin.py [--write] D154_005:3200,3201,3202,3203,1604,1605"""
import math, os, sys
import movable_collision as mc

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "moving_spin.txt")
g, dm = mc.g, mc.dm


def collision_node(d):
    root = mc.scene_root(d)
    node = next((n for n in mc.walk_nodes(root) if n["collis"]), None) if root else None
    if node is None:   # a collision node the scene read does not reach (ring 1's): walked back to, as model_poses does
        node = mc.read_tree(g.R(d, g.find_mesh_node_before(d, d.find(b"\x00\x0cfldCollisObj"))), collis=True)
    return node


def spins(map_name, want):
    rooms, step = dm.read_map(os.path.join(dm.EXTRACT, "FIELD", "MAP", map_name + ".MAP"))
    rows = []
    for r in rooms:
        for name, (mj, mn), m, res in mc.layout_matrices(r["model"]):
            if res is None or r.get("k", 0) * 1600 + res not in want:
                continue
            d = open(os.path.join(mc.OBJECTS, "M%03d_%03d.GMD" % (mj, mn)), "rb").read()
            node = collision_node(d)
            w = g.mul(m, g.qmat(node["q"], node["t"], node["s"]))
            x = (w[0][0], w[1][0], w[2][0])
            if abs(x[1]) > 0.01:
                print("%s %d: the collision node's X axis leaves the floor plane (%s): not a spin, left out" % (map_name, r.get("k", 0) * 1600 + res, x))
                continue
            px, py, pz = w[0][3], w[1][3], w[2][3]
            if r["model"] in dm.TURNED: px, py, pz = px, pz, -py
            wx, wy, wz = dm.place([(px, py, pz, 0, 0, 0, 0, 0, 0)], r["gx"], r["gy"], r["turns"], 1, step)[0][:3]
            if r["turns"] or r["model"] in dm.TURNED:
                print("%s %d: its room is turned: the yaw is not checked for that, left out" % (map_name, r.get("k", 0) * 1600 + res))
                continue
            yaw = math.degrees(math.atan2(x[2], x[0]))
            rows.append(("F" + map_name[1:], r.get("k", 0) * 1600 + res, yaw, (wx, wy, wz), name, (mj, mn)))
    return rows


def main():
    write = "--write" in sys.argv
    rows = []
    for arg in (a for a in sys.argv[1:] if not a.startswith("--")):
        map_name, ids = arg.split(":")
        rows += spins(map_name, {int(i) for i in ids.split(",")})
    for stem, res, yaw, (x, y, z), name, (mj, mn) in rows:
        print("%s %d %s M%03d_%03d: laid yaw %.1f, pivot (%.0f, %.0f, %.0f)" % (stem, res, name, mj, mn, yaw, x, y, z))
    if write:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write("# movable_spin.py --write: field stem, resId, the collision node's laid-out yaw (deg, atan2(z, x) of its world X axis), its pivot x y z\n")
            f.write("# MovingCollision turns the model's laid-out triangles by (live yaw - this) about the pivot (RE_FINDINGS 125: the vault rings)\n")
            for stem, res, yaw, (x, y, z), _, _ in rows:
                f.write("%s %d %.2f %.1f %.1f %.1f\n" % (stem, res, yaw, x, y, z))
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
