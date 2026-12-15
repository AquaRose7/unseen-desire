#!/usr/bin/env python3
"""The current FIELD (major, minor, division) and the player models' positions — read-only, the mod's own path
(Native/Field.cs): field task node @ 0x142900BF8 (valid while node + 0xB8 == the id @ 0x142900BF0), work = node + 0x48,
major + 0x1F0 / minor + 0x1F2 / div + 0x1FA; player models at work + 0x2A8 / 0x2B8 / 0x4C0 / 0x4C8, each: + 0x08 handle,
kind = qword + 0 >> 58, transform node in a kind-dependent slot, position at node + 0xA0.
With --check it also says whether the position stands on a floor of the ASSEMBLED Metaverse map (tools/dungeon_map.py).
Usage: python field_pos.py [--check] [--watch seconds]"""
import os, struct, sys, time
from task_dump import find_pid, rpm, k32

h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
SLOT = {3: 0x5C, 4: 0x5C, 7: 0x5C, 0xF: 0x5C, 0x10: 0x5C, 0x13: 0x5C, 0x17: 0x5C, 0x18: 0x5C, 0x1D: 0x5C, 0x1F: 0x5C,
        1: 0x5D, 2: 0x5D, 6: 0x5D, 0x1E: 0x5D, 8: 0x61, 9: 0x61, 10: 0x61, 0xC: 0x80, 0xD: 0x60, 0x1C: 0x5E}


def read():
    node, fid = q(0x142900BF8), q(0x142900BF0)
    if not node or q(node + 0xB8) != fid: return None
    work = q(node + 0x48)
    major, minor = struct.unpack("<HH", rpm(h, work + 0x1F0, 4))
    div = struct.unpack("<H", rpm(h, work + 0x1FA, 2))[0]
    players = []
    for slot in (0x2A8, 0x2B8, 0x4C0, 0x4C8):
        model = q(work + slot)
        if not model: continue
        handle = struct.unpack("<i", rpm(h, model + 8, 4))[0]
        s = SLOT.get(q(model) >> 58)
        tn = q(model + s * 8) if s else 0
        if tn: players.append((hex(slot), handle, struct.unpack("<3f", rpm(h, tn + 0xA0, 12))))
    return major, minor, div, players


args = sys.argv[1:]
check = "--check" in args
tris = None
end = time.time() + (float(args[args.index("--watch") + 1]) if "--watch" in args else 0)
last = None
while True:
    r = read()
    line = "no field" if r is None else "field %d_%d div %d  %s" % (r[0], r[1], r[2], "  ".join(
        "%s h%d (%.0f, %.0f, %.0f)" % (s, hd, *p) for s, hd, p in r[3]))
    if check and r and r[3] and 100 <= r[0] < 200:
        sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "tools"))
        import dungeon_map as dm
        if tris is None:
            rooms, step = dm.read_map(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D%03d_%03d.MAP" % (r[0], r[1])))
            tris = [t for rm in rooms for t in dm.place(dm.load_tri(rm["model"]) or [], rm["gx"], rm["gy"], rm["turns"], 1, step)]
        line += "  on assembled floor: %s" % dm.on_floor(tris, *r[3][0][2])
    if line != last: print(time.strftime("%H:%M:%S"), line, flush=True); last = line
    if time.time() >= end: break
    time.sleep(0.2)
