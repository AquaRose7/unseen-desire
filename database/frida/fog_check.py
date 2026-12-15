#!/usr/bin/env python3
"""READ-ONLY: why the scanner's FOG (PalaceMap.Shows) hides a spot. Rebuilds a Palace field's minimap floors and fog AREAS as
PalaceMap.Load does (ROADMAP.TBL rows / texpack records, PARTS_<sheet>.BIN pieces of type 18 / 27), reads the live game flags as
GameFlags.IsSet does, and prints for Joker and every room-model door (palace_actions.txt id 16) its floor, its area and flag,
and whether the mod would show it. Usage: python fog_check.py [major minor div]"""
import os, struct, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from task_dump import find_pid, rpm, k32

EX = r"D:\P5R_Extracted"
ACTIONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "palace_actions.txt")
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
u32 = lambda a: struct.unpack("<I", rpm(h, a, 4) or b"\0" * 4)[0]


def flag_set(flag):
    pairs = struct.unpack("<32I", rpm(h, 0x14188E4E0, 128))
    for i in range(16):
        if pairs[i * 2] == flag: return (u32(0x1428DF270) & pairs[i * 2 + 1]) != 0
    sec = q(0x142511310 + (flag >> 28) * 16)
    if sec < 0x10000: return None
    return (u32(sec + ((flag >> 5) & 0x7FFFFF) * 4) >> (flag & 31)) & 1 == 1


def table():
    d = open(os.path.join(EX, "EN", "FIELD", "PANEL", "ROADMAP", "ROADMAP.TBL"), "rb").read()
    n, o, sec = struct.unpack_from(">i", d, 0)[0], 4, {}
    for _ in range(n):
        name = d[o:o + 32].split(b"\0")[0].decode(); size = struct.unpack_from(">i", d, o + 32)[0]
        sec[name] = d[o + 36:o + 36 + size]; o += 36 + size
    return sec


node, fid = q(0x142900BF8), q(0x142900BF0)
w = q(node + 0x48) if node and q(node + 0xB8) == fid else 0
live = struct.unpack("<HHH", rpm(h, w + 0x1F0, 6))
major, minor, div = (int(a) for a in sys.argv[1:4]) if len(sys.argv) > 3 else (live[0], live[1], 0)
jx, jy, jz = struct.unpack("<3f", rpm(h, w + 0x2A30, 12))
print("field %d_%d div %d (live %s), Joker (%.0f, %.0f, %.0f)" % (major, minor, div, live, jx, jy, jz))

tbl = table(); rows, pack = tbl["roadmap.bin"], tbl["texpack.bin"]
ox = oy = 0; group = -1
for o in range(0, len(rows) - 15, 16):
    maj = struct.unpack_from("<h", rows, o)[0]
    if maj < 0: break
    if maj == major and rows[o + 2] == minor and rows[o + 3] == div:
        ox, oy, group = struct.unpack_from("<hhh", rows, o + 4); break
g, rec = 0, -1
for o in range(0, len(pack) - 0x47, 0x48):
    if struct.unpack_from("<h", pack, o)[0] < 0:
        g += 1
        if g > group: break
        continue
    if g != group: continue
    fl = struct.unpack_from("<I", pack, o + 0x0C)[0]
    if fl == 0xFFFFFFFF or flag_set(fl): rec = o
sm, sn, nf = struct.unpack_from("<hhi", pack, rec)
scale = struct.unpack_from("<f", pack, rec + 8)[0] * 2 / 3
th = [struct.unpack_from("<f", pack, rec + 0x10 + i * 4)[0] for i in range(8)]
floors = [(float("-inf") if f == 0 else th[f - 1] - 100, float("inf") if f == nf - 1 else th[f] - 100) for f in range(nf)]
print("sheet %d_%d origin (%d, %d) scale %.3f; floors %s" % (sm, sn, ox, oy, scale, ["%.0f..%.0f" % fl for fl in floors]))

pieces = {}
d = open(os.path.join(EX, "BASE", "FIELD", "PANEL", "ROADMAP", "PARTS_%03d_%d.BIN" % (sm, sn)), "rb").read()
floor = 0
for o in range(0, len(d) - 0x47, 0x48):
    typ = struct.unpack_from("<h", d, o)[0]; fl = struct.unpack_from("<i", d, o + 0x1C)[0]
    if fl == -2: floor += 1; continue
    pw, ph, px, py = struct.unpack_from("<4f", d, o + 0x0C)
    if typ in (18, 27) and fl != -1:
        pieces.setdefault((floor, fl & 0xFFFFFFFF), []).append(((px - ox) * scale, (py - oy) * scale, (px + pw - ox) * scale, (py + ph - oy) * scale))


def floor_of(y):
    for f, (lo, hi) in enumerate(floors):
        if y < hi: return f
    return len(floors) - 1


def area_at(x, y, z):
    f = floor_of(y)
    for (af, fl), rects in pieces.items():
        if af == f and any(r[0] <= x < r[2] and r[1] <= z < r[3] for r in rects): return f, fl
    return f, None


def describe(tag, x, y, z):
    f, fl = area_at(x, y, z)
    s = flag_set(fl) if fl is not None else None
    near = [area_at(x + dx, y, z + dz) for dx, dz in ((100, 0), (-100, 0), (0, 100), (0, -100))]
    shown = fl is None or s is not False or any(a[1] is not None and flag_set(a[1]) is not False for a in near)
    print("%-28s (%6.0f %5.0f %6.0f) floor %d area flag %s set %s -> %s" % (
        tag, x, y, z, f, "%X" % fl if fl is not None else "-", s, "SHOWN" if shown else "HIDDEN"))


describe("Joker", jx, jy, jz)
stem = "F%03d_%03d" % (major, minor)
for line in open(ACTIONS, encoding="utf-8"):
    r = line.split()
    if r[0] == stem and r[1] == "16":
        describe("door" + (" -> %s_%s" % (r[8], r[9]) if len(r) > 9 else ""), float(r[2]), float(r[3]), float(r[4]))
print("areas per floor:", {f: sum(1 for (af, _) in pieces if af == f) for f in range(nf)})
