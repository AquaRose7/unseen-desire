#!/usr/bin/env python3
"""Live-read P5R memory. Usage: python peek.py <addr> [span] [more addrs...]
Prints hex + u8/u16/u32 views around each address (span/2 before, span/2 after)."""
import ctypes, struct, sys
from ctypes import wintypes

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]


def open_P5R():
    import subprocess
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"])
    for line in out.splitlines()[1:]:
        parts = line.split(b'","')
        if len(parts) > 1 and b"P5R" in parts[0]:
            return k32.OpenProcess(0x0410, False, int(parts[1].strip(b'"')))
    sys.exit("P5R not running")


h = open_P5R()


def rpm(addr, size):
    buf = ctypes.create_string_buffer(size)
    got = ctypes.c_size_t()
    if k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, size, ctypes.byref(got)):
        return buf.raw[:got.value]
    return None


args = sys.argv[1:]
span = 0x100
addrs = []
for a in args:
    v = int(a, 0)
    if v < 0x10000:
        span = v
    else:
        addrs.append(v)

for target in addrs:
    start = target - span // 2
    blob = rpm(start, span)
    print("\n===== 0x%X (start 0x%X) =====" % (target, start))
    if not blob:
        print("unreadable")
        continue
    for o in range(0, len(blob), 0x10):
        row = blob[o:o + 0x10]
        mark = " <-- " if start + o <= target < start + o + 0x10 else "     "
        hexs = " ".join("%02x" % b for b in row)
        u16 = " ".join("%5d" % v for v in struct.unpack("<%dH" % (len(row) // 2), row[:len(row) // 2 * 2]))
        print("0x%X:%s%s | %s" % (start + o, mark, hexs, u16))
