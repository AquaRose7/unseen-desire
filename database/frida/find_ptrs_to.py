#!/usr/bin/env python3
"""Find qword pointers into a VA range in the RUNNING P5R process.
Usage: python find_ptrs_to.py <lo> <hi>
Scans committed PRIVATE + IMAGE readable memory; flags hits inside the EXE
image range (static -> chain root)."""
import ctypes, struct, sys
from ctypes import wintypes

try:
    import numpy as np
except ImportError:
    sys.exit("needs numpy")

MEM_COMMIT = 0x1000
MEM_PRIVATE = 0x20000
MEM_IMAGE = 0x1000000
PAGE_GUARD = 0x100
PAGE_NOACCESS = 0x01
READ_MASK = 0x02 | 0x04 | 0x08 | 0x20 | 0x40 | 0x80

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
k32.VirtualQueryEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t]


class MBI(ctypes.Structure):
    _fields_ = [("BaseAddress", ctypes.c_void_p), ("AllocationBase", ctypes.c_void_p),
                ("AllocationProtect", wintypes.DWORD), ("PartitionId", wintypes.WORD),
                ("RegionSize", ctypes.c_size_t), ("State", wintypes.DWORD),
                ("Protect", wintypes.DWORD), ("Type", wintypes.DWORD)]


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


lo, hi = int(sys.argv[1], 0), int(sys.argv[2], 0)
regions, addr, mbi = [], 0, MBI()
while addr < 0x7FFFFFFF0000:
    if not k32.VirtualQueryEx(h, ctypes.c_void_p(addr), ctypes.byref(mbi), ctypes.sizeof(mbi)):
        break
    base = mbi.BaseAddress or 0
    size = mbi.RegionSize
    if (mbi.State == MEM_COMMIT and mbi.Type in (MEM_PRIVATE, MEM_IMAGE)
            and (mbi.Protect & READ_MASK)
            and not (mbi.Protect & (PAGE_GUARD | PAGE_NOACCESS))):
        regions.append((base, size))
    addr = base + size

hits = []
for base, size in regions:
    p, end = base, base + size
    while p < end:
        ln = int(min(0x400000, end - p))
        blob = rpm(p, ln)
        if blob:
            arr = np.frombuffer(blob, dtype=np.uint8)
            for phase in (0, 4):
                cnt = (len(blob) - phase) // 8
                if cnt <= 0:
                    continue
                sub = arr[phase:phase + cnt * 8].view("<u8")
                for j in np.nonzero((sub >= lo) & (sub < hi))[0]:
                    va = p + phase + int(j) * 8
                    hits.append((va, int(sub[j])))
        p += ln
hits.sort()
print("=== %d pointers into [0x%X, 0x%X) ===" % (len(hits), lo, hi))
for va, val in hits[:200]:
    tag = "IMAGE/STATIC" if 0x140000000 <= va < 0x148000000 else ""
    print("0x%012X -> 0x%012X  %s" % (va, val, tag))
