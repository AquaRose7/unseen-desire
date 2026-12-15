#!/usr/bin/env python3
"""Walk the Battle INTEL cursor (step 24) with one pad token per stop and print, per stop, the AuthenticCommand's
+ 0x1680 (index), + 0x1788 (the selected Participate, named) and + 0x1790..+ 0x17C0 as ints, plus a crop of the banner and
the NEXT marker (RE_FINDINGS §56c). Usage: python intel_walk.py [stops=6] [token=right]"""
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
        names[part] = ("e" if off == 0x130 else "a") + str(uid)
        e = q(e)
au = q(q(q(pkg + 0x330) + 0x10) + 0x58)
stops = int(sys.argv[1]) if len(sys.argv) > 1 else 6
for i in range(stops + 1):
    if i: subprocess.run([PAD, "front", "wait:300", sys.argv[2] if len(sys.argv) > 2 else "right", "wait:900"], capture_output=True)
    ints = struct.unpack("<12i", rpm(h, au + 0x1790, 48))
    print(i, "index", struct.unpack("<i", rpm(h, au + 0x1680, 4))[0], "unit", names.get(q(au + 0x1788), hex(q(au + 0x1788))), "after", ints)
    subprocess.run([sys.executable, "screenshot_small.py", f"intelwalk{i}", "0,0,760,900"], capture_output=True)
