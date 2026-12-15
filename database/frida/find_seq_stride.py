#!/usr/bin/env python3
"""Find consecutive table entries holding a known value sequence at some stride.
  python find_seq_stride.py <start> <len> "4,8,12,10,16,22" [width=2]"""
import struct, sys
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
start, length = int(sys.argv[1], 0), int(sys.argv[2], 0)
seq = [int(x, 0) for x in sys.argv[3].split(",")]
w = int(sys.argv[4]) if len(sys.argv) > 4 else 2
fmt = {1: "<B", 2: "<H", 4: "<I"}[w]
blob = b""
for off in range(0, length, 0x100000):
    blob += rd(h, start + off, min(0x100000, length - off)) or b"\0" * min(0x100000, length - off)
first = struct.pack(fmt, seq[0])
pos = blob.find(first)
n = 0
while pos >= 0 and n < 30:
    for stride in range(w, 0x81, w if w > 1 else 1):
        end = pos + stride * (len(seq) - 1) + w
        if end > len(blob):
            continue
        if all(struct.unpack_from(fmt, blob, pos + i * stride)[0] == v for i, v in enumerate(seq)):
            print(f"{start + pos:#x} stride {stride:#x}")
            n += 1
    pos = blob.find(first, pos + 1)
