#!/usr/bin/env python3
"""READ-ONLY watcher for the battle RESULTS' items (RE_FINDINGS §55e; BattleResults reads + 0x10 as ONE 8-byte item and
+ 0x18 as its count): each time the `btlResult task` appears, its work's first 0x50 bytes (the 0x4C copied from the battle,
FUN_140B103A0) are printed as u16 / u32 / u64, once when it appears and once 4 s later. A Disaster Shadow's drops were
"Item: none" while the page showed them (Haru, 2026-10-28). Nothing is written to the game.
Usage: python result_items_watch.py [minutes=30]"""
import os, struct, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from task_dump import find_pid, rpm, k32, task_name

h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]


def find(name):
    for head, nxt in ((0x142530FB0, 0x80), (0x142530FA0, 0x70)):
        n, guard = q(head), 0
        while n and guard < 400:
            p = q(n + 0x18)                          # the name POINTER (task_dump.py's OFF_NAME)
            if 0x10000 < p < 0x7FFFFFFFFFFF and task_name(rpm(h, p, 0x40) or b"") == name: return n
            n, guard = q(n + nxt), guard + 1
    return 0


def show(tag, work):
    d = rpm(h, work, 0x50) or b""
    if len(d) < 0x50: print(tag, "unreadable"); return
    print(tag, "work %X" % work)
    print("   u64:", " ".join("%X" % v for v in struct.unpack("<10Q", d)))
    print("   u16 +0x10..+0x1F:", struct.unpack_from("<8H", d, 0x10))
    print("   u16 +0x20..+0x4F:", struct.unpack_from("<24H", d, 0x20), flush=True)


minutes = float(sys.argv[1]) if len(sys.argv) > 1 else 30
end, seen = time.time() + minutes * 60, 0
print("watching for btlResult task, %.0f min" % minutes, flush=True)
while time.time() < end:
    node = find("btlResult task")
    work = q(node + 0x48) if node else 0
    if work and work != seen:
        seen = work
        show(time.strftime("%H:%M:%S") + " results appeared", work)
        time.sleep(4)
        show(time.strftime("%H:%M:%S") + " 4 s later", work)
    elif not work:
        seen = 0
    time.sleep(0.25)
print("done", flush=True)
