#!/usr/bin/env python3
"""Watch the after-battle RESULT tasks (read-only): each named task's work state words as they change, with the time.
python result_watch.py [seconds]"""
import struct, sys, time
from task_dump import find_pid, rpm, k32
from btl_map import find_task
h = k32.OpenProcess(0x0410, False, find_pid())
NAMES = ["btlResult task", "btlResult personaGet task", "battle_result_hlvup", "battle_result_hpslvup", "battle_result_frpslvup",
         "cmpMiscPlayerPanelDraw", "shdPersonaStatusDraw"]
end = time.time() + float(sys.argv[1] if len(sys.argv) > 1 else 40)
last = {}
while time.time() < end:
    for n in NAMES:
        node, work = find_task(h, n)
        if not work: s = None
        else:
            b = rpm(h, work, 0x40) or b""
            s = " ".join(f"{struct.unpack_from('<I', b, i)[0]:x}" for i in range(0, 0x40, 4))
            if n == "btlResult task":
                s += f" | a8={struct.unpack('<I', rpm(h, work + 0xA8, 4))[0]} b8={struct.unpack('<I', rpm(h, work + 0xB8, 4))[0]:x} bc={struct.unpack('<I', rpm(h, work + 0xBC, 4))[0]} c0={struct.unpack('<I', rpm(h, work + 0xC0, 4))[0]:x}"
        if s != last.get(n):
            print(f"{time.strftime('%H:%M:%S')}{time.time() % 1:.2f}"[:-1], n, s, flush=True); last[n] = s
    time.sleep(0.05)
