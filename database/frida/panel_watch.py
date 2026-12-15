#!/usr/bin/env python3
"""The ENEMY PANEL's timeline (read-only; RE_FINDINGS §56a): press one pad token, then print each change of task
BTL_ENEMY_ANALYZE's state (work + 0x02: 1 loading, 2 camera, 3 slide-in, 4 input, 5 / 6 closing), shown index (+ 0x04)
and count (+ 0x08) with the ms since the press — how long a reader gated on state 4 waits.
Usage: python panel_watch.py [token=lb] [seconds=3]"""
import struct, subprocess, sys, time
from task_dump import find_pid, rpm, k32
from btl_map import find_task

PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
h = k32.OpenProcess(0x0410, False, find_pid())
token = sys.argv[1] if len(sys.argv) > 1 else "lb"
span = float(sys.argv[2]) if len(sys.argv) > 2 else 3.0
subprocess.run([PAD, "front", "wait:300"], capture_output=True)
t0 = time.perf_counter()
subprocess.Popen([PAD, *token.split()], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
last = None
while time.perf_counter() - t0 < span:
    node, work = find_task(h, "BTL_ENEMY_ANALYZE")
    now = "gone"
    if work:
        b = rpm(h, work, 0x10) or b"\0" * 0x10
        now = f"state {struct.unpack_from('<H', b, 2)[0]} index {struct.unpack_from('<i', b, 4)[0]} count {struct.unpack_from('<i', b, 8)[0]}"
    if now != last:
        print(f"+{(time.perf_counter() - t0) * 1000:6.0f} ms  {now}", flush=True)
        last = now
    time.sleep(0.002)
