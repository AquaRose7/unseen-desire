#!/usr/bin/env python3
"""SHADOW WATCH, read-only (ReadProcessMemory; RE_FINDINGS 138): every change of a Shadow's STATE (symbol + 0x638), its flag bytes + 0x5FC /
+ 0x5FD / + 0x5FE and its CONTACT code + 0x618, each with the geometry the game's tests use: the distance, the ANGLE between the Shadow's
forward and the line to Joker (0 = he is straight ahead of it, 180 = straight behind), the height, Joker's action state (field + 0x2C50: 1
hidden in cover) and move state (field + 0x28FC: 4 dashing), and the security counts 131 / 135. Two forwards: the symbol's rotation + 0x3D0
applied to (0, 0, 1) as the game's tests do (FUN_14118F3B0, read as a quaternion x y z w), and the walking heading (from the last move) to
check it by. The game PAUSES when unfocused: the background control server keeps it running.
Usage: python shadow_watch.py [--secs N] [--log file] [--every ms]"""
import math, os, struct, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from task_dump import find_pid, rpm, k32

h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
COUNTS = 0x142855840


def work():
    node, fid = q(0x142900BF8), q(0x142900BF0)
    if not node or q(node + 0xB8) != fid: return 0
    return q(node + 0x48)


def rotate(qx, qy, qz, qw, v):
    # v' = q v q*  (x y z w); the game's FUN_14118F3B0 applies the symbol's rotation to (0, 0, 1)
    vx, vy, vz = v
    tx = 2 * (qy * vz - qz * vy); ty = 2 * (qz * vx - qx * vz); tz = 2 * (qx * vy - qy * vx)
    return (vx + qw * tx + (qy * tz - qz * ty), vy + qw * ty + (qz * tx - qx * tz), vz + qw * tz + (qx * ty - qy * tx))


def angle_to(fx, fz, dx, dz):
    lf, ld = math.hypot(fx, fz), math.hypot(dx, dz)
    if lf < 1e-6 or ld < 1e-6: return float("nan")
    c = max(-1.0, min(1.0, (fx * dx + fz * dz) / (lf * ld)))
    return math.degrees(math.acos(c))


args = sys.argv[1:]
secs = float(args[args.index("--secs") + 1]) if "--secs" in args else 1e9
every = float(args[args.index("--every") + 1]) / 1000 if "--every" in args else 0.05
logf = open(args[args.index("--log") + 1], "a", encoding="utf-8") if "--log" in args else None


def out(s):
    line = time.strftime("%H:%M:%S") + ("%.2f" % (time.time() % 1))[1:] + " " + s
    print(line, flush=True)
    if logf: logf.write(line + "\n"); logf.flush()


last, prevpos, heading, lastfield = {}, {}, {}, None
end = time.time() + secs
while time.time() < end:
    w = work()
    if not w:
        time.sleep(0.2); continue
    field = struct.unpack("<HH", rpm(h, w + 0x1F0, 4) or b"\0" * 4)
    if field != lastfield:
        out("field %d_%d" % field); lastfield = field; last.clear()
    jp = struct.unpack("<3f", rpm(h, w + 0x2A30, 12) or b"\0" * 12)
    act = struct.unpack("<H", rpm(h, w + 0x2C50, 2) or b"\0\0")[0]
    move = struct.unpack("<H", rpm(h, w + 0x28FC, 2) or b"\0\0")[0]
    sec = struct.unpack("<ii", rpm(h, COUNTS + 131 * 4, 8) or b"\0" * 8)[0], struct.unpack("<i", rpm(h, COUNTS + 135 * 4, 4) or b"\0" * 4)[0]
    for i in range(20):
        e = w + 0x69C0 + i * 0x700
        raw = rpm(h, e, 0x700)
        if not raw: continue
        model = struct.unpack_from("<Q", raw, 0)[0]
        flags = struct.unpack_from("<Q", raw, 0x298)[0]
        if not model or not (flags >> 58) & 1:
            if i in last: out("%2d gone" % i); last.pop(i)
            continue
        pos = struct.unpack_from("<3f", raw, 0x3C0)
        rot = struct.unpack_from("<4f", raw, 0x3D0)
        state = struct.unpack_from("<H", raw, 0x638)[0]
        b5fc, b5fd, b5fe, b5ff = raw[0x5FC], raw[0x5FD], raw[0x5FE], raw[0x5FF]
        contact = raw[0x618]
        fwd = rotate(*rot, (0.0, 0.0, 1.0))
        pp = prevpos.get(i)
        if pp and math.hypot(pos[0] - pp[0], pos[2] - pp[2]) > 15:
            heading[i] = (pos[0] - pp[0], pos[2] - pp[2]); prevpos[i] = pos
        elif not pp: prevpos[i] = pos
        dx, dz = jp[0] - pos[0], jp[2] - pos[2]
        key = (state, b5fc, b5fd, b5fe, b5ff, contact)
        if last.get(i) != key:
            hd = heading.get(i)
            out("%2d st %2d 5FC %02X 5FD %02X 5FE %02X 5FF %02X contact %d | %.1f m, angle %.0f (walk %s), dy %.0f | Joker act %d move %d | security %d / %d | rot %s"
                % (i, state, b5fc, b5fd, b5fe, b5ff, contact, math.hypot(dx, dz) / 100, angle_to(fwd[0], fwd[2], dx, dz),
                   "%.0f" % angle_to(hd[0], hd[1], dx, dz) if hd else "-", jp[1] - pos[1], act, move, sec[0], sec[1],
                   " ".join("%.3f" % r for r in rot)))
            last[i] = key
    time.sleep(every)
