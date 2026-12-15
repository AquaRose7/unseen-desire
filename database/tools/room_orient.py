#!/usr/bin/env python3
"""Which Metaverse ROOM models' collision came out of gfs_collision.py lying on its side (authored Z-up, the -90 deg X turn
on an ancestor node the extractor does not read)? For every room model used by a Palace .MAP, count the field's FBN
entrances / triggers that fall inside the room's tile and stand on a floor triangle — once as shipped, once turned
(x, y, z) -> (x, z, -y). Prints the models whose TURNED version wins clearly (NAVIGATION_PREP.md §1).
Usage: python room_orient.py [> out.txt]"""
import glob, os, collections
import dungeon_map as dm

TURN = lambda t: tuple(c for k in range(3) for c in (t[k * 3], t[k * 3 + 2], -t[k * 3 + 1]))
maps = sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP")))
score = collections.defaultdict(lambda: [0, 0, 0])            # model -> [points, as shipped, turned]
cache = {}
for mp in maps:
    name = os.path.basename(mp)[:-4]
    major, minor = int(name[1:4]), int(name[5:8])
    pts = []
    for f in glob.glob(os.path.join(dm.EXTRACT, "FIELD", "DATA", "F%03d_%03d_*.FBN" % (major, minor))): pts += dm.fbn_points(f)
    rooms, step = dm.read_map(mp)
    for r in rooms:
        if r["model"] not in cache: cache[r["model"]] = dm.load_tri(r["model"], fix=False)
        raw = cache[r["model"]]
        if raw is None: continue
        ox, oz = (r["gx"] - 60) * step, (r["gy"] - 60) * step
        half = step * 4
        mine = [p for _, p in pts if abs(p[0] - ox) <= half and abs(p[2] - oz) <= half]
        if not mine: continue
        a = dm.place(raw, r["gx"], r["gy"], r["turns"], 1, step)
        b = dm.place([TURN(t) for t in raw], r["gx"], r["gy"], r["turns"], 1, step)
        s = score[r["model"]]
        s[0] += len(mine)
        s[1] += sum(1 for p in mine if dm.on_floor(a, *p))
        s[2] += sum(1 for p in mine if dm.on_floor(b, *p))
turned = []
for m, (n, a, b) in sorted(score.items()):
    verdict = "TURN" if b >= max(3, 2 * a) and b >= 0.6 * n else ""
    if verdict: turned.append(m)
    print("%s points %3d  shipped %3d  turned %3d  %s" % (m, n, a, b, verdict))
print("TURNED:", " ".join(turned))
