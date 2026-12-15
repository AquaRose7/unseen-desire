#!/usr/bin/env python3
"""Timeline of the rail map's fields while pad tokens are pressed (task fld_lmap is looked up
fresh every sample). python lmap_timeline.py "<pad tokens>" [seconds=8]"""
import struct, subprocess, sys, time, threading
from slot_info import k32, pid_of, rd, HEADS

PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
i32 = lambda a: struct.unpack("<i", rd(h, a, 4) or b"\0" * 4)[0]


def work(name):
    for head, nxt in HEADS:
        node, n = q(head), 0
        while node and n < 400:
            n += 1
            if (rd(h, q(node + 0x18), 40) or b"").split(b"\0")[0] == name.encode():
                return q(node + 0x48)
            node = q(node + nxt)
    return 0


threading.Thread(target=lambda: subprocess.run([PAD, "front", "wait:300", *sys.argv[1].split()], capture_output=True), daemon=True).start()
end = time.time() + float(sys.argv[2] if len(sys.argv) > 2 else 8)
t0, last = time.time(), None
while time.time() < end:
    w = work("fld_lmap")
    if w:
        k = (struct.unpack("<H", rd(h, w + 0x20, 2) or b"\0\0")[0], i32(w + 0x4ffc), i32(w + 0x9cc), i32(w + 0x1904), i32(w + 0x1c) >> 12 & 1)
    else:
        k = None
    if k != last:
        print(f"{(time.time() - t0) * 1000:7.0f} ms  lmap {w:#x} (state, sel, here, card, bit12) = {k}")
        last = k
    time.sleep(0.005)
