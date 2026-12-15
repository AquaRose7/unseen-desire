#!/usr/bin/env python3
"""Command step + target list every ~10 ms, printed on change (read-only): how long a target step shows the OLD target.
python tgt_timeline.py [seconds]"""
import struct, sys, time
from task_dump import find_pid, rpm, k32
from btl_map import find_task
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
i32 = lambda a: struct.unpack("<i", rpm(h, a, 4) or b"\0" * 4)[0]
end = time.time() + float(sys.argv[1] if len(sys.argv) > 1 else 20)
last = None; t0 = None
while time.time() < end:
    node, pkg = find_task(h, "battle")
    cp = q(q(pkg + 0x330) + 0x10) if pkg else 0
    au = q(cp + 0x58) if cp else 0
    phase = i32(au + 0x848) if au else -1
    names = []
    if au:
        n, c = q(au + 0x7E0), i32(au + 0x7F0)
        for _ in range(max(0, min(c, 8))):
            dat = q(q(q(n + 0x28) + 0x30) + 0x10)
            b = rpm(h, dat, 0x10) or b"\0" * 16
            names.append(("P" if struct.unpack_from("<H", b, 4)[0] == 1 else "E") + str(struct.unpack_from("<I", b, 8)[0]))
            n = q(n)
    s = (phase, tuple(names))
    if s != last:
        now = time.time()
        if last and s[0] != last[0]: t0 = now
        print(f"{time.strftime('%H:%M:%S')}{now % 1:.3f}"[:-1], f"+{(now - t0) * 1000:.0f}ms" if t0 else "", s, flush=True); last = s
    time.sleep(0.008)
