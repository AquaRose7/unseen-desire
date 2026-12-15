#!/usr/bin/env python3
"""THE THIRD EYE'S COLOURS from Haru's own play (2026-10-29: "do you want me to load few and we move while you see them around
me?"). READ-ONLY: nothing is pressed. While Haru holds the Third Eye (fieldWork + 0x2C54 bit 0x4000, Native/Field.cs), the game
window is captured 0.7 s after the press and every 1.5 s while held (4 at most per hold), and beside each picture every active
Shadow within 60 m: its slot, record kind (0 normal, 2 Savage — red aura of its own), highest enemy level (record + 0x10),
enemy count, distance, height difference, and where it should sit in the picture — its angle off the camera's view (camWork
+ 0x304, the GET_YAW convention) and the screen x it maps to (a 90-degree view, fitted on the pictures) — with Joker's level.
Output: database/screenshots/thirdeye_live/<n>_<field>.png + .txt. Usage: python thirdeye_watch.py [minutes=120]"""
import math, os, struct, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from task_dump import find_pid, rpm, k32
import screenshot as shot
import thirdeye_capture as tc

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "screenshots", "thirdeye_live")
HALF_FOV = 45.0   # fits the pictures better than 35 (2026-10-29)
q = tc.q


def field_work():
    node, fid = q(0x142900BF8), q(0x142900BF0)
    return q(node + 0x48) if node and q(node + 0xB8) == fid else 0


def eye_held(w):
    raw = rpm(tc.h, w + 0x2C54, 4)
    return bool(raw) and (struct.unpack("<I", raw)[0] & 0x4000) != 0


def camera_yaw(w):
    node = q(w + 0x100)
    cam = q(node + 0x48) if node else 0
    raw = rpm(tc.h, cam + 0x304, 4) if cam else None
    return struct.unpack("<f", raw)[0] if raw else None


def snapshot(n, w):
    field = struct.unpack("<HH", rpm(tc.h, w + 0x1F0, 4))
    jx, jy, jz = struct.unpack("<3f", rpm(tc.h, w + 0x2A30, 12))
    yaw = camera_yaw(w)
    path = os.path.abspath(os.path.join(OUT, "%03d_%d_%d.png" % (n, field[0], field[1])))
    good, info = shot.capture(shot.find_game_window(shot.find_pid()), path)
    lines = ["field %s, Joker (%d, %d, %d), level %d, camera yaw %s, %s" % (field, jx, jy, jz, tc.joker_level(),
             "%.0f" % yaw if yaw is not None else "?", info)]
    for i in range(20):
        raw = rpm(tc.h, w + 0x69C0 + i * 0x700, 0x700)
        if not raw: continue
        model, flags, rec = struct.unpack_from("<Q", raw, 0)[0], struct.unpack_from("<Q", raw, 0x298)[0], struct.unpack_from("<Q", raw, 0x698)[0]
        if not model or not (flags >> 58) & 1 or not rec or struct.unpack_from("<H", raw, 0x638)[0] == 8: continue
        x, y, z = struct.unpack_from("<3f", raw, 0x3C0)
        d = math.hypot(x - jx, z - jz) / 100
        if d > 60: continue
        r = rpm(tc.h, rec, 0x14) or b"\0" * 0x14
        where = ""
        if yaw is not None:
            rel = (math.degrees(math.atan2(x - jx, z - jz)) - yaw + 540) % 360 - 180   # + = to the LEFT on screen (checked on the pictures)
            sx = 50 - 50 * math.tan(math.radians(rel)) / math.tan(math.radians(HALF_FOV)) if abs(rel) < 80 else None
            where = "off view %+4.0f deg%s" % (rel, (", screen x %3.0f%%" % sx) if sx is not None and 0 <= sx <= 100 else ", NOT in view")
        lines.append("slot %2d  kind %d  max level %2d  enemies %d  %5.1f m  %+5.1f m up  %s" % (
            i, struct.unpack_from("<H", r, 8)[0], r[0x10], r[0x0E], d, (y - jy) / 100, where))
    open(path[:-4] + ".txt", "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print(os.path.basename(path), "|", " / ".join(lines), flush=True)


def main():
    minutes = float(sys.argv[1]) if len(sys.argv) > 1 else 120
    os.makedirs(OUT, exist_ok=True)
    n = len([f for f in os.listdir(OUT) if f.endswith(".png")]) + 1
    until, held_since, taken, last = time.time() + minutes * 60, None, 0, 0.0
    print("watching the Third Eye for %d minutes" % minutes, flush=True)
    while time.time() < until:
        time.sleep(0.15)
        w = field_work()
        if not w or not eye_held(w): held_since = None; continue
        now = time.time()
        if held_since is None: held_since, taken, last = now, 0, 0.0
        if taken >= 4 or now - held_since < 0.7 or now - last < 1.5: continue
        try: snapshot(n, w)
        except Exception as ex: print("capture failed:", ex, flush=True)
        n, taken, last = n + 1, taken + 1, now


if __name__ == "__main__":
    main()
