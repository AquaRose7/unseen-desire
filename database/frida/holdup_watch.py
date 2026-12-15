#!/usr/bin/env python3
"""Watch the Hold Up / negotiation context (task enemytalk: work + 0x20 = ctx; ctx + 0x88 state function, + 0xA0 the choice,
+ 0x90 / + 0x94 bytes) and print each change with the time. python holdup_watch.py [seconds]"""
import struct, sys, time
from task_dump import find_pid, rpm, k32
from btl_map import find_task
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
i32 = lambda a: struct.unpack("<i", rpm(h, a, 4) or b"\0" * 4)[0]
end = time.time() + float(sys.argv[1] if len(sys.argv) > 1 else 30)
last = None
while time.time() < end:
    node, work = find_task(h, "enemytalk")
    if not work:
        s = "no enemytalk"
    else:
        ctx = q(work + 0x20)
        s = f"state={i32(work)} ctx={ctx:#x} fn={q(ctx + 0x88):#x} a0={i32(ctx + 0xA0)} 90={rpm(h, ctx + 0x90, 1)[0]} 94={i32(ctx + 0x94)} 98={rpm(h, ctx + 0x98, 8).hex()}"
    if s != last:
        print(time.strftime("%H:%M:%S"), s, flush=True); last = s
    time.sleep(0.05)
