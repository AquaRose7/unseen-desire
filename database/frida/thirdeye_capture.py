#!/usr/bin/env python3
"""THE THIRD EYE'S COLOURS by eye (overnight 2026-10-29 plan; RE_FINDINGS §58a): holds the Third Eye (left Ctrl, through the
background server), captures the game window, lets go, and writes beside the picture every active Shadow within 40 m —
its slot, direction and distance from Joker (compass, the camera held north), height difference, its record's highest
enemy level (+ 0x10), enemy count, kind — and Joker's level. Read-only memory; the press goes through the server.
Output: database/screenshots/thirdeye/<n>_<label>.png + .txt.   Usage: python thirdeye_capture.py LABEL [hold_ms=1500]"""
import json, math, os, struct, sys, time, urllib.request
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from task_dump import find_pid, rpm, k32
import screenshot as shot

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "screenshots", "thirdeye")
SERVER = "http://127.0.0.1:8765/do?t=%s&settle=%d"
NAMES = ["north", "north east", "east", "south east", "south", "south west", "west", "north west"]
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
u16 = lambda a: struct.unpack("<H", rpm(h, a, 2) or b"\0\0")[0]


def joker_level():   # FUN_1410163B0's read of the protagonist's level
    d34, d38 = struct.unpack("<h", rpm(h, 0x142851D34, 2))[0], u16(0x142851D38)
    if (d38 == 1 if d34 == 1 else d34 == 2): return u16(0x142851D48)
    row = d38 * 0x2A0
    return (rpm(h, 0x142851AD8 + u16(0x142851AD0 + row) * 0x30 + row, 1) or b"\0")[0]


def shadows():
    node, fid = q(0x142900BF8), q(0x142900BF0)
    if not node or q(node + 0xB8) != fid: return None, None, []
    w = q(node + 0x48)
    field = struct.unpack("<HH", rpm(h, w + 0x1F0, 4))
    jx, jy, jz = struct.unpack("<3f", rpm(h, w + 0x2A30, 12))
    out = []
    for i in range(20):
        raw = rpm(h, w + 0x69C0 + i * 0x700, 0x700)
        if not raw: continue
        model, flags, rec = struct.unpack_from("<Q", raw, 0)[0], struct.unpack_from("<Q", raw, 0x298)[0], struct.unpack_from("<Q", raw, 0x698)[0]
        state = struct.unpack_from("<H", raw, 0x638)[0]
        if not model or not (flags >> 58) & 1 or not rec or state == 8: continue
        x, y, z = struct.unpack_from("<3f", raw, 0x3C0)
        r = rpm(h, rec, 0x14) or b"\0" * 0x14
        dx, dz = x - jx, z - jz
        dist = math.hypot(dx, dz) / 100
        if dist > 40: continue
        deg = (math.degrees(math.atan2(dx, -dz)) + 360) % 360
        out.append((i, dist, NAMES[int((deg + 22.5) // 45) % 8], deg, (y - jy) / 100, r[0x10], r[0x0E], struct.unpack_from("<H", r, 8)[0],
                    struct.unpack_from("<H", r, 0)[0]))
    return field, (jx, jy, jz), sorted(out, key=lambda s: s[1])


def main():
    label = sys.argv[1] if len(sys.argv) > 1 else "eye"
    hold = int(sys.argv[2]) if len(sys.argv) > 2 else 1500
    os.makedirs(OUT, exist_ok=True)
    n = len([f for f in os.listdir(OUT) if f.endswith(".png")]) + 1
    path = os.path.abspath(os.path.join(OUT, "%03d_%s.png" % (n, label)))
    field, joker, near = shadows()
    with urllib.request.urlopen(SERVER % ("dikdown:1D+wait:%d" % hold, 50), timeout=30) as r: r.read()
    hwnd = shot.find_game_window(shot.find_pid())
    good, info = shot.capture(hwnd, path)
    with urllib.request.urlopen(SERVER % ("dikup:1D", 100), timeout=30) as r: r.read()
    lines = ["field %s, Joker %s, level %d, held %d ms, %s" % (field, tuple(round(v) for v in joker) if joker else None, joker_level(), hold, info)]
    for (i, dist, comp, deg, dy, maxlv, count, kind, enc) in near:
        lines.append("slot %2d  %-10s %5.1f m (%3.0f deg)  %+5.1f m  max level %2d  enemies %d  kind %d  encounter %d" % (i, comp, dist, deg, dy, maxlv, count, kind, enc))
    open(path[:-4] + ".txt", "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print(path); print("\n".join(lines))


if __name__ == "__main__":
    main()
