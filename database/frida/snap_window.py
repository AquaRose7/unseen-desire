#!/usr/bin/env python3
"""Print a VA window from cursor_hunt snapshot file(s), u32 view (default) or u16.
Usage: python snap_window.py <va> <span> [u16] <snap.bin> [more snaps...]"""
import struct, sys

va, span = int(sys.argv[1], 0), int(sys.argv[2], 0)
args = sys.argv[3:]
u16mode = ""
if args and args[0] in ("u16", "ascii"):
    u16mode = args[0]
    args = args[1:]
for path in args:
    print("=== %s ===" % path)
    with open(path, "rb") as f:
        while True:
            hdr = f.read(16)
            if len(hdr) < 16:
                break
            base, size = struct.unpack("<QQ", hdr)
            if base <= va and va + span <= base + size:
                f.seek(va - base, 1)
                blob = f.read(span)
                for o in range(0, len(blob), 0x20):
                    row = blob[o:o + 0x20]
                    if u16mode == "u16":
                        txt = " ".join("%5d" % v for v in struct.unpack("<%dH" % (len(row) // 2), row[:len(row) // 2 * 2]))
                    elif u16mode == "ascii":
                        txt = "".join(chr(c) if 32 <= c < 127 else "." for c in row)
                    else:
                        txt = " ".join("%10d" % v for v in struct.unpack("<%dI" % (len(row) // 4), row[:len(row) // 4 * 4]))
                    print("0x%X: %s" % (va + o, txt))
                break
            f.seek(size, 1)
