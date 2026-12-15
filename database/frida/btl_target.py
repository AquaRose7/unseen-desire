"""Temporary: the command screen's current target = AuthenticCommand(+0x58 of the CommandPanel at Gui+0x10)
+0x7D8 list {head +0x7E0, tail +0x7E8, count +0x7F0}; node +0x28 = target Participate -> +0x30 Unit -> +0x10 datUnit."""
import struct
from task_dump import find_pid, rpm, k32
from btl_map import find_task
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8))[0]
def name3(i):
    off = struct.unpack("<H", rpm(h, q(0x1428e7a68) + i * 2, 2))[0]
    return rpm(h, q(0x1428e7a70) + off, 0x40).split(b"\0")[0].decode("latin-1")
_, pkg = find_task(h, "battle")
gui = q(pkg + 0x330); cp = q(gui + 0x10); auth = q(cp + 0x58)
cnt = struct.unpack("<I", rpm(h, auth + 0x7f0, 4))[0]
node = q(auth + 0x7e0); out = []
while node and len(out) < 8:
    dat = q(q(q(node + 0x28) + 0x30) + 0x10)
    uid = struct.unpack("<I", rpm(h, dat + 8, 4))[0]
    out.append(name3(uid) if not (0x142000000 < dat < 0x143000000) else f"party id {uid}")
    node = q(node)
print("count", cnt, "targets", out)
