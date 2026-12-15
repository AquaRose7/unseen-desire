#!/usr/bin/env python3
"""CommandPanel (Gui + 0x10) and AuthenticCommand (+ 0x58), 0x2000 bytes each: press one pad token and print the fields that
changed, naming unit pointers (RE_FINDINGS §56c). Usage: python cp_diff.py [token=right]"""
import struct, subprocess, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task
PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
node, pkg = find_task(h, "battle")
names = {}
for off in (0x110, 0x130):
    e = q(pkg + off)
    while e > 0x10000:
        part = q(e + 0x28); unit = q(part + 0x30); dat = q(unit + 0x10)
        uid = struct.unpack("<I", rpm(h, dat + 8, 4))[0]
        tag = ("e" if off == 0x130 else "a") + str(uid)
        names[part] = "part:" + tag; names[unit] = "unit:" + tag; names[dat] = "dat:" + tag; names[e] = "node:" + tag
        e = q(e)
gui = q(pkg + 0x330); cp = q(gui + 0x10); au = q(cp + 0x58)
objs = {"gui": gui, "cp": cp, "au": au}
A = {k: rpm(h, v, 0x2000) or b"" for k, v in objs.items()}
subprocess.run([PAD, "front", "wait:300", sys.argv[1] if len(sys.argv) > 1 else "right", "wait:1000"], capture_output=True)
for k, v in objs.items():
    a, b = A[k], rpm(h, v, 0x2000) or b""
    for o in range(0, min(len(a), len(b)) - 7, 4):
        x, y = struct.unpack_from("<Q", a, o)[0], struct.unpack_from("<Q", b, o)[0]
        if o % 8 == 0 and (x in names or y in names) and x != y: print(k, f"+{o:X}", names.get(x, hex(x)), "->", names.get(y, hex(y)))
        xi, yi = struct.unpack_from("<i", a, o)[0], struct.unpack_from("<i", b, o)[0]
        if xi != yi and -2 <= xi <= 64 and -2 <= yi <= 64: print(k, f"+{o:X}", xi, "->", yi)
    for o in range(0, len(b) - 7, 8):
        y = struct.unpack_from("<Q", b, o)[0]
        if y in names: print(k, f"holds +{o:X}", names[y])
