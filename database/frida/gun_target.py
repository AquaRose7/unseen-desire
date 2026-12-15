import struct
from task_dump import find_pid, rpm, k32
from btl_map import find_task, load_vtables
vt = load_vtables(); GUN = {v: k for k, v in vt.items()}["guiGunSelect@btl@@"]
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0"*8)[0]
_, pkg = find_task(h, "battle")
gui = q(pkg + 0x330)
lst = q(gui + 0x30); found = []
for link in (0x0, 0x8):
    el = q(q(lst + link) + 0x10)
    if q(el) == GUN: found.append(el)
for el in found:
    cnt = struct.unpack("<I", rpm(h, el + 0x68, 4))[0]; n = q(el + 0x58); ids = []
    while n and len(ids) < 8:
        dat = q(q(q(n + 0x28) + 0x30) + 0x10); ids.append(struct.unpack("<I", rpm(h, dat + 8, 4))[0]); n = q(n)
    print(f"guiGunSelect {el:#x} count {cnt} targets {ids} skill {struct.unpack('<H', rpm(h, el + 0x80, 2))[0]} active {rpm(h, el + 0x19, 2).hex()}")
print("gui+0x30 list head", hex(q(lst)) if lst else None)
