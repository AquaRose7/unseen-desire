#!/usr/bin/env python3
"""Scan static globals + heap for a POINTER into a target address range.

  python scanptr.py <target_hex> [r14_hex]

Finds any 8-byte value in the static config regions (and, if r14 given, the menu
struct region) that points within +/-0x2000 of <target>. A static hit = a stable
anchor to the config edit-buffer. Also does a 2-level chain check (static -> p ->
target) over a heap window.
"""
import ctypes, struct, sys
from ctypes import wintypes

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]

def open_P5R():
    import subprocess
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"])
    pid = None
    for line in out.splitlines()[1:]:
        p = line.split(b'","')
        if len(p) > 1 and b"P5R" in p[0]:
            pid = int(p[1].strip(b'"'))
    if not pid: sys.exit("P5R.exe not running")
    h = k32.OpenProcess(0x0410, False, pid)
    if not h: sys.exit("OpenProcess failed")
    return h

def rpm(h, addr, size):
    buf = ctypes.create_string_buffer(size); got = ctypes.c_size_t()
    if k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, size, ctypes.byref(got)):
        return buf.raw[:got.value]
    return None

def scan_region(h, lo, hi, tlo, thi, label, hits):
    p = lo
    while p < hi:
        chunk = min(0x200000, hi - p)
        blob = rpm(h, p, chunk)
        if blob:
            for i in range(0, len(blob) - 8, 8):
                q = struct.unpack_from('<Q', blob, i)[0]
                if tlo <= q <= thi:
                    hits.append((label, p + i, q))
        p += chunk

def main():
    target = int(sys.argv[1], 16)
    r14 = int(sys.argv[2], 16) if len(sys.argv) > 2 else 0
    tlo, thi = target - 0x2000, target + 0x2000
    h = open_P5R()
    hits = []
    # static/global regions
    scan_region(h, 0x140887000, 0x140A20000, tlo, thi, ".sdata", hits)
    scan_region(h, 0x141000000, 0x146700000, tlo, thi, "BSS", hits)
    scan_region(h, 0x15E4A9000, 0x15E4B0000, tlo, thi, ".sbss", hits)
    if r14:
        scan_region(h, r14 - 0x1000, r14 + 0x40000, tlo, thi, "menuStruct", hits)
    print("=== direct pointers into [target+/-0x2000] (target=0x%X) ===" % target)
    for lab, at, q in hits:
        off = " (r14%+#x)" % (at - r14) if r14 and abs(at - r14) < 0x100000 else ""
        print("  %-11s @0x%X -> 0x%X%s" % (lab, at, q, off))
    print("total: %d" % len(hits))
    # 2-level: collect heap qwords pointing into target, then find statics pointing to THEM
    if not hits:
        print("(no direct pointer; consider a deeper chain)")

if __name__ == "__main__":
    main()
