#!/usr/bin/env python3
"""Metaverse fields (runtime major 100..199) are ASSEMBLED from room models — FIELD\\MAP\\Dmmm_nnn.MAP (the path builder
FUN_14155A630 swaps field/map/d%03d_%03d.MAP in for model/field_tex/f%03d_%03d_%d.GFS when 100 <= major <= 199).
Layout (NAVIGATION_PREP.md §1): u32 count (big- OR little-endian), 12 more header bytes (byte 5 = the tile size: 1 = large
rooms, a 6400 x 6400 tile and one grid step = 800 world units; 0 = small rooms, 3200 and 400 — D156_013), then `count`
entries of (size - 16) / count bytes: +0 u16 model major, +2 u16 model minor, +4 u8 grid x, +5 u8 grid y, +6 u8 quarter
turns (counter-clockwise seen from above: x' = x cos + z sin, z' = -x sin + z cos), +11 u8 room index. A room model is
centred on its origin; grid (60, 60) = world (0, 0), x -> world X, y -> world Z.

This checks the layout against the game's own positions: every FBN entrance / trigger centre of the field should stand on
a flat floor triangle of the assembled rooms (the shipped navmesh\\Fmmm_nnn.tri files).
Usage: python dungeon_map.py [D151_005 ...]   (default: every Palace field D150..D189)
       python dungeon_map.py --rot cw|ccw ...  (quarter-turn direction to test; default ccw)"""
import glob, math, os, struct, sys

EXTRACT = r"D:\P5R_Extracted\BASE"
NAVMESH = os.path.join(os.path.dirname(__file__), "..", "..", "p5r.accessibility", "navmesh")


def read_map(path):
    """(rooms, step): each room dict(model, gx, gy, turns, extra, index); step = world units per grid unit."""
    b = open(path, "rb").read()
    be, le = struct.unpack_from(">I", b, 0)[0], struct.unpack_from("<I", b, 0)[0]
    big = be < le
    count = be if big else le
    size = (len(b) - 16) // count if count else 0
    e = ">" if big else "<"
    step = 800.0 if b[5] else 400.0
    # a 12-byte entry carries its room key at +11 only when the header's byte 11 is set (D155_002: keys 4 0 1 2 3, D157_007: 2); else
    # the key is the list position (82 maps, their +11 all 0)
    keyed = size >= 16 or (size >= 12 and b[11] != 0)
    rooms = []
    for i in range(count):
        o = 16 + i * size
        major, minor = struct.unpack_from(e + "HH", b, o)
        gx, gy, turns, extra = b[o + 4], b[o + 5], b[o + 6], b[o + 7]
        # k = the room's number in the field's DOOR ids (door id = k * 1600 + the door model's resId, the FDOOR script's
        # door_%04X procedures, RE_FINDINGS §57f): byte +11 of the entry when the map is keyed, else the list position. A 12-byte map
        # counted by position gave 155_2's doors the next room's ids - the live door list's 2, 1601, 1602, 3201 were 1602, 3201, 3202,
        # 4801 in the data, and a door was "moved" onto another floor's (Haru, 2026-11-14: "here is a door that the mod doesn't list");
        # its door script's procedures match 7 of 8 by +11, 4 by position
        rooms.append(dict(model="F%03d_%03d" % (major, minor), gx=gx, gy=gy, turns=turns, extra=extra,
                          index=b[o + 11] if size >= 12 else i, k=b[o + 11] if keyed else i))
    return rooms, step


# Room models whose shipped collision lies on its side: authored Z-up with the -90 deg X turn on an ANCESTOR node that
# gfs_collision.py does not read (F057_120: y -3080..2879, z -330..800). Found by room_orient.py — shipped ~0 of the
# field's positions on floor, turned all of them (2026-09-28).
TURNED = {"F057_001", "F057_051", "F057_053", "F057_081", "F057_082", "F057_120", "F057_121", "F057_122", "F057_150"}


def load_tri(name, fix=True):
    p = os.path.join(NAVMESH, name + ".tri")
    if not os.path.exists(p): return None
    b = open(p, "rb").read()
    n = struct.unpack_from("<I", b, 4)[0]
    v = struct.unpack_from("<%df" % (n * 9), b, 8)
    tris = [v[i * 9:(i + 1) * 9] for i in range(n)]
    if fix and name in TURNED:                      # the -90 deg X turn: (x, y, z) -> (x, z, -y)
        tris = [tuple(c for k in range(3) for c in (t[k * 3], t[k * 3 + 2], -t[k * 3 + 1])) for t in tris]
    return tris


def place(tris, gx, gy, turns, sense, step):
    ox, oz = (gx - 60) * step, (gy - 60) * step
    th = sense * turns * math.pi / 2
    c, s = round(math.cos(th)), round(math.sin(th))
    out = []
    for t in tris:
        q = []
        for k in range(3):
            x, y, z = t[k * 3:k * 3 + 3]
            q += [x * c + z * s + ox, y, -x * s + z * c + oz]
        out.append(q)
    return out


def fbn_points(path):
    d = open(path, "rb").read()
    pts, o = [], 0
    while o + 16 <= len(d):
        typ, ver, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16: break
        body = d[o + 16:o + size] if lo else b""
        o += size
        if not body: continue
        n, p = struct.unpack_from(">i", body, 0)[0], 16
        if typ in (1, 19, 22):
            for i in range(n): pts.append(("trig", struct.unpack_from(">fff", body, p + 8))); p += 0x64
        elif typ == 4:
            for i in range(n): pts.append(("entr", struct.unpack_from(">fff", body, p + 8))); p += 0x24
    return pts


def on_floor(tris, x, y, z):
    for t in tris:
        ax, ay, az, bx, by, bz, cx, cy, cz = t
        d = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
        if abs(d) < 1e-6: continue
        l1 = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / d
        l2 = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / d
        l3 = 1 - l1 - l2
        if min(l1, l2, l3) < -1e-4: continue
        ux, uy, uz = bx - ax, by - ay, bz - az
        vx, vy, vz = cx - ax, cy - ay, cz - az
        nx, ny, nz = uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx
        ln = math.sqrt(nx * nx + ny * ny + nz * nz) or 1
        if abs(ny / ln) < 0.7: continue
        h = l1 * ay + l2 * by + l3 * cy
        if -60 <= y - h <= 120: return True
    return False


def check(name, sense):
    mp = os.path.join(EXTRACT, "FIELD", "MAP", name + ".MAP")
    rooms, step = read_map(mp)
    tris, missing = [], []
    for r in rooms:
        t = load_tri(r["model"])
        if t is None: missing.append(r["model"]); continue
        tris += place(t, r["gx"], r["gy"], r["turns"], sense, step)
    major, minor = int(name[1:4]), int(name[5:8])
    pts = []
    for f in glob.glob(os.path.join(EXTRACT, "FIELD", "DATA", "F%03d_%03d_*.FBN" % (major, minor))):
        pts += fbn_points(f)
    hit = sum(1 for kind, (x, y, z) in pts if on_floor(tris, x, y, z))
    desc = " ".join("%s@(%d,%d)r%d%s" % (r["model"], r["gx"], r["gy"], r["turns"], "" if r["extra"] == 0 else "x%d" % r["extra"]) for r in rooms)
    return hit, len(pts), desc, missing


if __name__ == "__main__":
    args = sys.argv[1:]
    sense = 1
    if args[:1] == ["--rot"]: sense = -1 if args[1] == "cw" else 1; args = args[2:]
    names = args or sorted(os.path.basename(p)[:-4] for p in glob.glob(os.path.join(EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP")))
    tot_h = tot_p = 0
    for n in names:
        h, p, desc, missing = check(n, sense)
        tot_h += h; tot_p += p
        flag = "" if p == 0 or h == p else "  <-- %d off" % (p - h)
        print("%s %3d/%-3d %s%s%s" % (n, h, p, desc, "  MISSING " + ",".join(missing) if missing else "", flag))
    print("TOTAL %d/%d on floor" % (tot_h, tot_p))
