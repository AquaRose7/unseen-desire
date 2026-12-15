#!/usr/bin/env python3
"""Scan RUNNING P5R private memory for ASCII keywords. Usage: python scan_text.py word [word...]"""
import ctypes, struct, sys
from ctypes import wintypes

MEM_COMMIT = 0x1000
MEM_PRIVATE = 0x20000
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


# "hex:43616684" searches raw bytes — game text encodes accented letters as 2-byte glyphs
# (Café = 43 61 66 84 9E), so the ASCII form never matches them.
words = [bytes.fromhex(w[4:]) if w.startswith("hex:") else w.encode() for w in sys.argv[1:]]
regions, addr, mbi = [], 0, MBI()
while addr < 0x7FFFFFFF0000:
    if not k32.VirtualQueryEx(h, ctypes.c_void_p(addr), ctypes.byref(mbi), ctypes.sizeof(mbi)):
        break
    base = mbi.BaseAddress or 0
    size = mbi.RegionSize
    if (mbi.State == MEM_COMMIT and mbi.Type == MEM_PRIVATE
            and (mbi.Protect & READ_MASK)
            and not (mbi.Protect & (PAGE_GUARD | PAGE_NOACCESS))):
        regions.append((base, size))
    addr = base + size

for base, size in regions:
    p, end = base, base + size
    while p < end:
        ln = int(min(0x400000, end - p))
        blob = rpm(p, ln)
        if blob:
            for kw in words:
                pos = 0
                while True:
                    i = blob.find(kw, pos)
                    if i < 0:
                        break
                    s = max(0, i - 24)
                    e = min(len(blob), i + 56)
                    ctx = blob[s:e]
                    txt = "".join(chr(c) if 32 <= c < 127 else "." for c in ctx)
                    print("0x%012X  %s" % (p + i, txt))
                    pos = i + 1
        p += max(ln - 16, 1)
