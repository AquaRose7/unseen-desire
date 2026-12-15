#!/usr/bin/env python3
"""Steer Joker up 151_4's SPIRAL STAIRCASE from outside (overnight 2026-10-29 plan; RE_FINDINGS §57h) and log where he really
goes: the walk map cuts the flight at its landings (atari02's 1.5 m bands), Haru ran it in 10 s. Needs the background
server (remote_host.py) attached, Joker at the stairwell's foot (F9 `field 151 4 0 0`), the game in front of nobody.
Locks the camera north (the mod's Shift + I, twice), then each step: Joker's angle round the shaft centre, a target 25 degrees
further anticlockwise (south -> east -> north -> west, the way the steps rise) at the ring's middle radius, the W A S D keys
toward it for STEP_MS; logs (x, y, z), the angle and the keys. Stops at the target height or after STUCK steps without
progress. Read-only memory; presses go through the server. Usage: python spiral_climb.py [target_y=1200] [max_steps=160]"""
import json, math, os, struct, sys, time, urllib.request
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from task_dump import find_pid, rpm, k32

SERVER = "http://127.0.0.1:8765/do?t=%s&settle=%d"
CX, CZ, R = 2250.0, -7025.0, 650.0          # the ring's centre and middle radius (the drawing of F151_004.tri)
AHEAD, STEP_MS, STUCK = 25.0, 260, 12
KEYS = {"W": "11", "A": "1E", "S": "1F", "D": "20"}

h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]


def where():
    node, fid = q(0x142900BF8), q(0x142900BF0)
    if not node or q(node + 0xB8) != fid: return None
    w = q(node + 0x48)
    field = struct.unpack("<HH", rpm(h, w + 0x1F0, 4))
    return field, struct.unpack("<3f", rpm(h, w + 0x2A30, 12))


def do(tokens, settle=150):
    with urllib.request.urlopen(SERVER % (tokens, settle), timeout=30) as r:
        return json.loads(r.read().decode("utf-8", "replace"))


def keys_toward(dx, dn):
    """W / S by north (n = -z), A / D by east; both when the smaller part is over 0.38 of the larger."""
    ks = []
    big = max(abs(dx), abs(dn)) or 1
    if abs(dn) >= 0.38 * big: ks.append("W" if dn > 0 else "S")
    if abs(dx) >= 0.38 * big: ks.append("D" if dx > 0 else "A")
    return ks


def main():
    target_y = float(sys.argv[1]) if len(sys.argv) > 1 else 1200.0
    max_steps = int(sys.argv[2]) if len(sys.argv) > 2 else 160
    r = where()
    if not r or r[0] != (151, 4): sys.exit("not in 151_4: %s" % (r,))
    print("start", r, flush=True)
    for _ in range(2):   # the camera to north and locked (Shift + I twice)
        print("camera:", do("vkdown:10+vk:49+vkup:10", 600).get("said"), flush=True)
    best_y, since = r[1][1], 0
    for step in range(max_steps):
        r = where()
        if not r: print("no field"); break
        x, y, z = r[1]
        n = -z
        ang = math.degrees(math.atan2(n - (-CZ), x - CX))     # 0 = east, 90 = north (anticlockwise)
        t = math.radians(ang + AHEAD)
        tx, tn = CX + R * math.cos(t), -CZ + R * math.sin(t)
        ks = keys_toward(tx - x, tn - n)
        down = "+".join("dikdown:" + KEYS[k] for k in ks)
        up = "+".join("dikup:" + KEYS[k] for k in ks)
        do("%s+wait:%d+%s" % (down, STEP_MS, up), 60)
        print("%3d (%6.0f %6.0f %6.0f) angle %6.1f keys %s" % (step, x, y, z, ang, "".join(ks)), flush=True)
        if y >= target_y: print("reached", y); break
        if y > best_y + 15: best_y, since = y, 0
        else:
            since += 1
            if since >= STUCK: print("STUCK at", (round(x), round(y), round(z))); break
    print("end", where(), flush=True)


if __name__ == "__main__":
    main()
