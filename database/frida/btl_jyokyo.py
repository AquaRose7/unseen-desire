#!/usr/bin/env python3
"""The battle's STATUS STRIP (the top-left message box: "Accuracy/Evasion reverted!", the bosses' hints) — read-only.
btl::Package + 0x438 → JyokyoHelp@GUI (vtable 0x14198BC58, BATTLE_PLAN §3c).
  python btl_jyokyo.py save <label>     the object's first 0x400 bytes (+ what its first pointers lead to) -> snaps\\jh_<label>.bin
  python btl_jyokyo.py diff <a> <b>     every u32 that differs
  python btl_jyokyo.py watch [s]        prints the object's small u32s whenever they change (for the moment a message shows)"""
import os, pickle, struct, sys, time
from task_dump import find_pid, rpm, k32
from btl_map import find_task

D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
os.makedirs(D, exist_ok=True)


def obj():
    h = k32.OpenProcess(0x0410, False, find_pid())
    q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
    found = find_task(h, "battle")
    pkg = found[1] if found else 0
    jh = q(pkg + 0x438) if pkg else 0
    return h, q, jh


def main():
    cmd = sys.argv[1]
    if cmd == "save":
        h, q, jh = obj()
        b = rpm(h, jh, 0x400)
        pickle.dump((jh, b), open(os.path.join(D, f"jh_{sys.argv[2]}.bin"), "wb"))
        print("saved", hex(jh), "vtable", hex(q(jh)))
    elif cmd == "diff":
        (ea, a), (eb, b) = (pickle.load(open(os.path.join(D, f"jh_{x}.bin"), "rb")) for x in sys.argv[2:4])
        for off in range(0, min(len(a), len(b)) - 3, 4):
            x, y = struct.unpack_from("<I", a, off)[0], struct.unpack_from("<I", b, off)[0]
            if x != y:
                print(f"+{off:#05x}: {x:#010x} -> {y:#010x}  ({x} -> {y})")
    elif cmd == "watch":
        secs = float(sys.argv[2]) if len(sys.argv) > 2 else 60
        h, q, jh = obj()
        last, t0 = None, time.time()
        while time.time() - t0 < secs:
            b = rpm(h, jh, 0x200) or b""
            vals = tuple(struct.unpack_from("<I", b, o)[0] for o in range(0, len(b) - 3, 4))
            if vals != last:
                if last:
                    ch = [f"+{i*4:#x}:{last[i]}->{vals[i]}" for i in range(len(vals)) if vals[i] != last[i] and vals[i] < 0x100000 and last[i] < 0x100000]
                    if ch:
                        print(f"{time.time()-t0:6.2f} " + " ".join(ch[:16]), flush=True)
                last = vals
            time.sleep(0.03)


def catch(secs):
    """When the strip shows (+ 0x20 = 1), dump what + 0x10 and + 0x18 point at (0x100 bytes each), once per showing."""
    h, q, jh = obj()
    t0, shown = time.time(), False
    while time.time() - t0 < secs:
        on = struct.unpack("<I", rpm(h, jh + 0x20, 4) or b"\x00" * 4)[0] == 1
        if on and not shown:
            for off in (0x10, 0x18):
                p = q(jh + off)
                b = rpm(h, p, 0x100) if p > 0x10000 else b""
                print(f"{time.time()-t0:6.2f} +{off:#x} -> {p:#x}: {b[:0x60].hex()}", flush=True)
                print("        text?", "".join(chr(c) if 32 <= c < 127 else "." for c in b), flush=True)
            print("        +0x28..+0x40:", rpm(h, jh + 0x28, 0x18).hex(), flush=True)
        shown = on
        time.sleep(0.02)


if __name__ == "__main__":
    if sys.argv[1] == "catch":
        catch(float(sys.argv[2]) if len(sys.argv) > 2 else 120)
        sys.exit(0)
    main()
