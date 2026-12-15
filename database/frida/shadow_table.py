#!/usr/bin/env python3
"""The field's SHADOW SYMBOL table, read-only (RE_FINDINGS §58; the mod's reader is Native\\Shadows.cs): 20 entries at
fieldWork + 0x69C0, stride 0x700. Entry: +0x00 model ptr, +0x298 qword flags (bit 58 = active), +0x3C0 position vec3,
+0x5FC / +0x5FE flag bytes (0x5FC bit 6 = hidden until FLD_SHOW_ENEMY), +0x638 u16 state (1 walk, 3 stop at a turn,
8 GONE = transparent, 9 reappearing), +0x640 the state table, +0x698 record (+0 encounter, +6 type, +8 kind, +0xA model).
The game PAUSES when unfocused: bring it to the front (PadDriver front) before watching the Shadows walk.
Usage: python shadow_table.py [--watch secs] [--raw i]"""
import os, struct, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from task_dump import find_pid, rpm, k32

h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]


def work():
    node, fid = q(0x142900BF8), q(0x142900BF0)
    if not node or q(node + 0xB8) != fid: return 0
    return q(node + 0x48)


def entries(w):
    ppos = struct.unpack("<3f", rpm(h, w + 0x2A30, 12))
    out = []
    for i in range(20):
        e = w + 0x69C0 + i * 0x700
        raw = rpm(h, e, 0x700)
        if not raw: continue
        model = struct.unpack_from("<Q", raw, 0)[0]
        flags = struct.unpack_from("<Q", raw, 0x298)[0]
        pos = struct.unpack_from("<3f", raw, 0x3C0)
        state = struct.unpack_from("<H", raw, 0x638)[0]
        rec = struct.unpack_from("<Q", raw, 0x698)[0]
        enc = typ = kind = smodel = -1
        if rec:
            d = rpm(h, rec, 12)
            if d: enc, typ, kind, smodel = struct.unpack_from("<I2xHHH", d, 0)
        out.append((i, model, flags, pos, raw[0x5FC], raw[0x5FE], state, enc, typ, kind, smodel))
    return ppos, out


args = sys.argv[1:]
w = work()
if not w: sys.exit("no field")
print("fieldWork %X field %s  enemy count %d" % (w, struct.unpack("<HH", rpm(h, w + 0x1F0, 4)), struct.unpack("<i", rpm(h, w + 0x141C4, 4))[0]))
if "--raw" in args:
    i = int(args[args.index("--raw") + 1])
    raw = rpm(h, w + 0x69C0 + i * 0x700, 0x700)
    for o in range(0, 0x700, 16):
        print("+%03X  %s" % (o, " ".join("%02x" % b for b in raw[o:o + 16])))
    sys.exit()
watch = float(args[args.index("--watch") + 1]) if "--watch" in args else 0
end = time.time() + watch
last = {}
while True:
    ppos, es = entries(w)
    for (i, model, flags, pos, b5fc, b5fe, state, enc, typ, kind, smodel) in es:
        if not model and not flags: continue
        dist = ((pos[0] - ppos[0]) ** 2 + (pos[2] - ppos[2]) ** 2) ** 0.5 / 100
        line = "%2d %s st %d pos (%.0f, %.0f, %.0f) %.1fm 5FC %02X 5FE %02X encounter %d type %d kind %d model %d" % (
            i, "ACTIVE" if (flags >> 58) & 1 and model else "off   ", state, *pos, dist, b5fc, b5fe, enc, typ, kind, smodel)
        if not watch: print(line)
        else:
            key = (i, (flags >> 58) & 1, state, round(pos[0] / 50), round(pos[2] / 50))
            if last.get(i) != key:
                print(time.strftime("%H:%M:%S"), line, flush=True); last[i] = key
    if time.time() >= end: break
    time.sleep(0.2)
