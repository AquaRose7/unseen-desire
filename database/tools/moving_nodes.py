"""THE NODES OF THE MOVING COLLISION, per pose: for every model of navmesh/movable.bin, where each of its first collision nodes stands in each pose
(movable_collision.NODES: depth first, as the game keeps them - LayoutModels.ReadNodes), placed as its triangles are. MovingCollision tells the
pose a model stands in by these when the game says -1 (no animation): Madarame's 153_3 shutter M153_004 had finished opening (its atari_grill
node 310.5 up, live 2026-11-24) and its laid-out box and its open box both held every node - the tie read "laid out", the open shutter became a
wall and every way past it "no walking route" (Haru and a player). A model no reader option reads now, or a pose it does not give (an alias), is
left out: the boxes decide it as before.
Writes navmesh/moving_nodes.txt, LF: "F153_003 11 -1 x y z x y z x y z" (field, whole resId, pose, its collision nodes' places, up to 16).
The game's order is not always this one (153_3's two wall gims, one model: the second's nodes 1 and 2 live in the other order), so the mod matches
the nodes it reads against the whole set, each to its own place.
Usage: python moving_nodes.py [--write] [filter]   (filter: field stem prefixes, e.g. F153_003)"""
import contextlib
import io
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import movable_collision as mc  # noqa: E402

NAV = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh")
KEEP = 16   # every collision node (the mod reads 3, in the game's own order: MovingCollision.NodesRead)


def shipped():
    """[(major, minor, resId, (mj, mi), [anims])] of movable.bin."""
    d = open(os.path.join(NAV, "movable.bin"), "rb").read()
    assert d[:4] == b"P5MV"
    count, o, out = struct.unpack_from("<I", d, 4)[0], 8, []
    for _ in range(count):
        major, minor, res_id, mj, mi, n = struct.unpack_from("<HHHHHH", d, o); o += 12
        anims = []
        for _ in range(n):
            anim, nt = struct.unpack_from("<iI", d, o); o += 8 + nt * 36
            anims.append(anim)
        out.append((major, minor, res_id, (mj, mi), anims))
    return out


def nodes_of(map_name, res_id, mid):
    """{anim: [(x, y, z)]} for one laid-out model, by the first reader options that read it (as movable_add.py's --resync / --partial)."""
    mc.NODES = True
    try:
        for resync, partial in ((False, False), (True, False), (False, True), (True, True)):
            mc.RESYNC, mc.PARTIAL_OK = resync, partial
            with contextlib.redirect_stderr(io.StringIO()):
                got = [e for e in mc.field_moving(map_name) if e[0] == res_id and e[1] == mid]
            if len(got) == 1:
                return {anim: [tuple(t[0:3]) for t in tris][:KEEP] for anim, tris in got[0][3]}
        return None
    finally:
        mc.NODES, mc.RESYNC, mc.PARTIAL_OK = False, False, False


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F")
    rows, cache, missing = [], {}, 0
    for major, minor, res_id, mid, anims in shipped():
        stem = "F%03d_%03d" % (major, minor)
        if not stem.startswith(flt):
            continue
        key = ("D%03d_%03d" % (major, minor), res_id, mid)
        if key not in cache:
            cache[key] = nodes_of(*key)
        places = cache[key]
        if not places:
            missing += 1
            print(f"{stem} {res_id} (model {mid[0]}_{mid[1]}): not read now - left to the boxes")
            continue
        for anim in anims:
            if anim not in places:
                print(f"{stem} {res_id} pose {anim}: no such animation read now - left to the boxes")
                continue
            rows.append(f"{stem} {res_id} {anim} " + " ".join(f"{v:.1f}" for p in places[anim] for v in p))
    print(len(rows), "poses,", missing, "models not read")
    if write:
        with open(os.path.join(NAV, "moving_nodes.txt"), "w", newline="\n") as f:
            f.write("# moving_nodes.py --write: field, whole resId, pose, its first collision nodes' places (x y z each), depth first (MovingPose)\n")
            f.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(os.path.join(NAV, "moving_nodes.txt")))
    else:
        for r in rows[:12]:
            print(" ", r)


if __name__ == "__main__":
    main()
