#!/usr/bin/env python3
"""The Challenge Battle HUD element guiChallenge@btl (vtable 0x14198B938) — read-only.
  python btl_challenge.py find                 where it is (the Gui's element lists + 0x28 .. + 0x40)
  python btl_challenge.py save <label>         its first 0x420 bytes -> snaps\\clg_<label>.bin
  python btl_challenge.py diff <a> <b>         every u32 that differs (with a float view)
  python btl_challenge.py ints <label>         every non-zero u32 of a save, as int and float
"""
import os, pickle, struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task

D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
os.makedirs(D, exist_ok=True)
VT = 0x14198B938


def element():
    h = k32.OpenProcess(0x0410, False, find_pid())
    q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
    node, pkg = find_task(h, "battle")
    gui = q(pkg + 0x330)
    for lst in (0x28, 0x30, 0x38, 0x40):
        head = q(gui + lst)
        n = q(head) if head > 0x10000 else 0
        for _ in range(64):
            if n < 0x10000:
                break
            el = q(n + 0x10)
            if el > 0x10000 and q(el) == VT:
                return h, el, f"gui+{lst:#x}"
            n = q(n + 0x30)
    return h, 0, None


def f32(x):
    return struct.unpack("<f", struct.pack("<I", x))[0]


def main():
    cmd = sys.argv[1]
    if cmd == "find":
        h, el, where = element()
        print("guiChallenge", hex(el), where)
    elif cmd == "save":
        h, el, where = element()
        b = rpm(h, el, 0x420)
        pickle.dump((el, b), open(os.path.join(D, f"clg_{sys.argv[2]}.bin"), "wb"))
        print("saved", sys.argv[2], hex(el))
    elif cmd == "diff":
        (ea, a), (eb, b) = (pickle.load(open(os.path.join(D, f"clg_{x}.bin"), "rb")) for x in sys.argv[2:4])
        if ea != eb:
            print("moved", hex(ea), "->", hex(eb))
        for off in range(0, min(len(a), len(b)) - 3, 4):
            x, y = struct.unpack_from("<I", a, off)[0], struct.unpack_from("<I", b, off)[0]
            if x != y:
                print(f"+{off:#05x}: {x:#010x} -> {y:#010x}   ({x} -> {y}; f {f32(x):.3f} -> {f32(y):.3f})")
    elif cmd == "ints":
        el, b = pickle.load(open(os.path.join(D, f"clg_{sys.argv[2]}.bin"), "rb"))
        for off in range(0, len(b) - 3, 4):
            x = struct.unpack_from("<I", b, off)[0]
            if x and not (0x10000 < x < 0x7FF000000000):
                print(f"+{off:#05x}: {x:#010x}  {x}  f {f32(x):.3f}")


if __name__ == "__main__":
    main()
