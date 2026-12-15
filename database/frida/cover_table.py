#!/usr/bin/env python3
"""The field's RUNTIME cover tables (read-only; RE_FINDINGS §70): fieldWork + 0x2A0 -> [0x8D + t] -> [99] -> u32 count,
0xF0-byte entries from + 0x10 (a = + 0x10, b = + 0x20). Prints each table's entries with their runtime id (table << 17 |
index, as fieldWork + 0x2CB0 holds it) and every non-zero word, to match runtime ids to the FBN's block 10 entries
(tools: database\\tools\\walktest --covers, the scratch cover_dump). Usage: python cover_table.py [table ...]"""
import struct, sys
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
u = lambda a: struct.unpack("<Q", rd(h, a, 8) or bytes(8))[0]
w = u(u(0x142900BF8) + 0x48)
root = u(w + 0x2A0)
tables = [int(t, 0) for t in sys.argv[1:]] or range(0, 0x100)
for t in tables:
    o = u(root + (0x8D + t) * 8)
    arr = u(o + 99 * 8) if o else 0
    if not arr:
        continue
    n = struct.unpack("<I", rd(h, arr, 4) or bytes(4))[0]
    if not 0 < n < 500:
        continue
    print(f"table {t:#x}: {n} entries (id {t << 17 | 0x10000000:#x} | index)")
    for i in range(n):
        e = rd(h, arr + 0x10 + i * 0xF0, 0xF0) or bytes(0xF0)
        a = struct.unpack_from("<3f", e, 0x10); b = struct.unpack_from("<3f", e, 0x20)
        rest = []
        for k in range(0, 0xF0, 4):
            if 0x10 <= k < 0x2C:
                continue
            v = struct.unpack_from("<I", e, k)[0]
            if v == 0:
                continue
            f = struct.unpack_from("<f", e, k)[0]
            rest.append(f"{k:02x}:{f:.1f}" if 1e-3 < abs(f) < 1e6 else f"{k:02x}:#{v:x}")
        print(f"  [{i:2}] {(t << 17) | i:#x} a ({a[0]:.0f}, {a[1]:.0f}, {a[2]:.0f}) b ({b[0]:.0f}, {b[1]:.0f}, {b[2]:.0f})  " + " ".join(rest))
