#!/usr/bin/env python3
"""Offline: find qword pointers into [lo,hi) inside a cursor_hunt snapshot.
Usage: python snap_find_ptrs.py <snap.bin> <lo> <hi>"""
import struct, sys

try:
    import numpy as np
except ImportError:
    sys.exit("needs numpy")

path, lo, hi = sys.argv[1], int(sys.argv[2], 0), int(sys.argv[3], 0)
hits = []
with open(path, "rb") as f:
    while True:
        hdr = f.read(16)
        if len(hdr) < 16:
            break
        base, size = struct.unpack("<QQ", hdr)
        blob = f.read(size)
        arr = np.frombuffer(blob, dtype=np.uint8)
        for phase in (0, 4):
            cnt = (len(blob) - phase) // 8
            if cnt <= 0:
                continue
            sub = arr[phase:phase + cnt * 8].view("<u8")
            for j in np.nonzero((sub >= lo) & (sub < hi))[0]:
                hits.append((base + phase + int(j) * 8, int(sub[j])))
hits.sort()
print("=== %d pointers into [0x%X, 0x%X) ===" % (len(hits), lo, hi))
for va, val in hits[:60]:
    tag = "IMAGE/STATIC" if 0x140000000 <= va < 0x148000000 else ""
    print("0x%012X -> 0x%012X  %s" % (va, val, tag))
