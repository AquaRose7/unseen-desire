import struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0"*8)[0]
node, pkg = find_task(h, "battle")
E = {}
e = q(pkg + 0x130); i = 0
while e and i < 10:
    E[q(e + 0x28)] = i; e = q(e); i += 1
tnode, work = find_task(h, "enemytalk")
ctx = q(work + 0x20)
print(sys.argv[1] if len(sys.argv) > 1 else "", "held enemy index", E.get(q(q(ctx + 0x10) + 0x60)), "fn", hex(q(ctx + 0x88)))
