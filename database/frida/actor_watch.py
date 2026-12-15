#!/usr/bin/env python3
"""Which battle field names the ACTING unit? Polls the btl::Package (0x0..0x800) and the Gui (0x0..0x200) for qwords equal to a
unit's Participate / Unit / datUnit and prints each change with the time. python actor_watch.py [seconds]"""
import struct, sys, time
from task_dump import find_pid, rpm, k32
from btl_map import find_task

h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
NAMES = {1: "Joker", 2: "Skull", 3: "Mona", 4: "Panther", 5: "Fox", 6: "Queen", 7: "Oracle", 8: "Noir", 9: "Crow", 10: "Violet"}
def units(pkg):
    out = {}
    for off in (0x110, 0x130):
        e = q(pkg + off); n = 0
        while e and n < 16:
            part = q(e + 0x28); unit = q(part + 0x30); dat = q(unit + 0x10)
            b = rpm(h, dat, 0x10) or b"\0" * 16
            typ, uid = struct.unpack_from("<H", b, 4)[0], struct.unpack_from("<I", b, 8)[0]
            nm = NAMES.get(uid, f"enemy{uid:#x}") if typ == 1 else f"enemy{uid:#x}"
            for a, k in ((part, "part"), (unit, "unit"), (dat, "dat")): out[a] = f"{nm}.{k}"
            e = q(e); n += 1
    return out
end = time.time() + float(sys.argv[1] if len(sys.argv) > 1 else 60)
last = {}
while time.time() < end:
    node, pkg = find_task(h, "battle")
    if not pkg: time.sleep(0.2); continue
    u = units(pkg)
    gui = q(pkg + 0x330)
    cur = {}
    for base, size, tag in ((pkg, 0x2000, "pkg"), (gui, 0x200, "gui")):
        for c in range(0, size, 0x100):
            b = rpm(h, base + c, 0x100) or b""
            for o in range(0, len(b) - 7, 8):
                v = struct.unpack_from("<Q", b, o)[0]
                if v in u: cur[f"{tag}+{c + o:#x}"] = u[v]
    for k in sorted(set(cur) | set(last)):
        if cur.get(k) != last.get(k):
            print(time.strftime("%H:%M:%S"), f"{time.time() % 1:.2f}"[1:], k, last.get(k), "->", cur.get(k), flush=True)
    last = cur
    time.sleep(0.05)
