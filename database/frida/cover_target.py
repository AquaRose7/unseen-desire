#!/usr/bin/env python3
"""The cover-jump TARGET while Joker is in cover (2026-10-18 hunt): snapshot a task's work (default FLD_PANEL_WIRE_TARGET)
and fieldWork + 0x2900..0x3100, press a key through the control server, snapshot again, print what changed (floats shown).
Usage: python cover_target.py [server token, default dik:CD = right arrow] [port 8766]"""
import json, struct, sys, time, urllib.request
from slot_info import k32, pid_of, rd
import task_dump

h = k32.OpenProcess(0x0410, False, pid_of())
u = lambda a: struct.unpack("<Q", rd(h, a, 8) or bytes(8))[0]
node, ident = u(0x142900BF8), u(0x142900BF0)
fw = u(node + 0x48)


def task_work(name):
    for t in task_dump.tasks(h) if hasattr(task_dump, "tasks") else []:
        if t[0] == name: return t[2]
    return 0


regions = {"fieldWork": (fw, 0x18000)}
tw = int(sys.argv[3], 16) if len(sys.argv) > 3 else 0
if tw: regions["task"] = (tw, 0x400)
token = sys.argv[1] if len(sys.argv) > 1 else "dik:CD"
port = sys.argv[2] if len(sys.argv) > 2 else "8766"
before = {k: rd(h, a, n) for k, (a, n) in regions.items()}
said = json.loads(urllib.request.urlopen("http://127.0.0.1:%s/do?t=%s&settle=1200" % (port, token)).read())
after = {k: rd(h, a, n) for k, (a, n) in regions.items()}
print("pressed", token, "said", [s if isinstance(s, str) else s.get("text") for s in said.get("said", [])])
for k in regions:
    b, a = before[k], after[k]
    for o in range(0, len(b), 4):
        if b[o:o + 4] != a[o:o + 4]:
            x, y = struct.unpack_from("<I", b, o)[0], struct.unpack_from("<I", a, o)[0]
            fx, fy = struct.unpack_from("<f", b, o)[0], struct.unpack_from("<f", a, o)[0]
            f = (" (%.1f -> %.1f)" % (fx, fy)) if 1e-3 < abs(fy) < 1e6 or 1e-3 < abs(fx) < 1e6 else ""
            print("  %s +%03X %08X -> %08X%s" % (k, o + (0x2900 if k.startswith("field") else 0), x, y, f))
