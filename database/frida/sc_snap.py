import struct, sys, pickle
from task_dump import find_pid, rpm, k32
from btl_map import find_task
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0"*8)[0]
node, work = find_task(h, "btlResult task")
sc = q(q(work + 0x60) + 0x48) if work else 0
if sys.argv[1] == "save":
    b = b"".join(rpm(h, sc + c, 0x100) or b"\xee"*0x100 for c in range(0, 0x800, 0x100)) if sc else b""
    pickle.dump(b, open(f"snaps/sc_{sys.argv[2]}.bin", "wb")); print("saved", sys.argv[2], hex(sc), "ac", struct.unpack("<I", rpm(h, work + 0xAC, 4))[0] if work else None)
else:
    a = pickle.load(open(f"snaps/sc_{sys.argv[2]}.bin", "rb")); b = pickle.load(open(f"snaps/sc_{sys.argv[3]}.bin", "rb"))
    for o in range(0, min(len(a), len(b)) - 3, 4):
        x, y = struct.unpack_from("<I", a, o)[0], struct.unpack_from("<I", b, o)[0]
        if x != y and max(x, y) < 0x10000: print(hex(o), x, "->", y)
