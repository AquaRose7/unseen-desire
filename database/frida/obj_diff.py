#!/usr/bin/env python3
"""Snapshot one object (any address) and diff it after ONE step — for a menu owned by an object, not a task.
  python obj_diff.py save <label> <addr> [size=0x1000]   -> snaps\\obj_<label>.bin
  python obj_diff.py diff <a> <b>                        every u32 that differs, small values marked
Read-only (ReadProcessMemory)."""
import os, pickle, struct, sys
from task_dump import find_pid, rpm, k32

D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
os.makedirs(D, exist_ok=True)


def main():
    cmd = sys.argv[1]
    if cmd == "save":
        addr = int(sys.argv[3], 0)
        size = int(sys.argv[4], 0) if len(sys.argv) > 4 else 0x1000
        h = k32.OpenProcess(0x0410, False, find_pid())
        b = rpm(h, addr, size) or b""
        pickle.dump((addr, b), open(os.path.join(D, f"obj_{sys.argv[2]}.bin"), "wb"))
        print(f"saved {len(b):#x} bytes at {addr:#x}")
    elif cmd == "diff":
        (ea, a), (eb, b) = (pickle.load(open(os.path.join(D, f"obj_{x}.bin"), "rb")) for x in sys.argv[2:4])
        for off in range(0, min(len(a), len(b)) - 3, 4):
            x, y = struct.unpack_from("<I", a, off)[0], struct.unpack_from("<I", b, off)[0]
            if x != y:
                mark = " *" if x < 0x100 and y < 0x100 else ""
                print(f"+{off:#06x}: {x:#010x} -> {y:#010x}  ({x} -> {y}){mark}")


if __name__ == "__main__":
    main()
