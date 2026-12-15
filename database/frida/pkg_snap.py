#!/usr/bin/env python3
"""Save / diff the btl::Package (0x3000 bytes, read in 0x100 chunks) and the Gui (0x400): python pkg_snap.py save <label> |
python pkg_snap.py diff <a> <b> [<c> …] — prints u32 cells that differ, small values only, across all labels given."""
import pickle, struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task
if sys.argv[1] == "save":
    h = k32.OpenProcess(0x0410, False, find_pid())
    q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
    node, pkg = find_task(h, "battle")
    def rd(base, size):
        return b"".join((rpm(h, base + c, 0x100) or b"\xEE" * 0x100) for c in range(0, size, 0x100))
    pickle.dump({"pkg": rd(pkg, 0x3000), "gui": rd(q(pkg + 0x330), 0x400)}, open(f"snaps/pkg_{sys.argv[2]}.bin", "wb"))
    print("saved", sys.argv[2])
else:
    snaps = [pickle.load(open(f"snaps/pkg_{l}.bin", "rb")) for l in sys.argv[2:]]
    for k in ("pkg", "gui"):
        for o in range(0, len(snaps[0][k]) - 3, 4):
            v = [struct.unpack_from("<I", s[k], o)[0] for s in snaps]
            if len(set(v)) > 1 and max(v) < 0x1000:
                print(k, hex(o), v)
