#!/usr/bin/env python3
"""Every qword in a task's work struct (or any address) that points at text, one level deep.
  python work_strings.py <TASK NAME | 0xaddr> [span=0x400] [depth=1]
Prints offset -> pointer -> the text (game glyph bytes >= 0x80 shown as '~')."""
import struct, sys
from slot_info import k32, pid_of, rd, HEADS

h = k32.OpenProcess(0x0410, False, pid_of())
arg = sys.argv[1]
span = int(sys.argv[2], 0) if len(sys.argv) > 2 else 0x400
depth = int(sys.argv[3]) if len(sys.argv) > 3 else 1


def find_work(name):
    for head, nxt in HEADS:
        node = struct.unpack("<Q", rd(h, head, 8) or b"\0" * 8)[0]
        seen = 0
        while node and seen < 400:
            seen += 1
            np = struct.unpack("<Q", rd(h, node + 0x18, 8) or b"\0" * 8)[0]
            nm = (rd(h, np, 40) or b"").split(b"\0")[0].decode("ascii", "replace") if np else ""
            if nm == name:
                return struct.unpack("<Q", rd(h, node + 0x48, 8))[0]
            node = struct.unpack("<Q", rd(h, node + nxt, 8) or b"\0" * 8)[0]
    return 0


def text_at(a):
    b = rd(h, a, 64)
    if not b:
        return None
    out, i = [], 0
    while i < len(b) and b[i] != 0:
        c = b[i]
        if c >= 0x80:
            out.append("~"); i += 2; continue
        if c < 0x20 and c != 0x0A:
            return None
        out.append(chr(c)); i += 1
    s = "".join(out)
    return s if len(s) >= 3 and sum(ch.isalpha() for ch in s) >= 3 else None


def walk(base, span, level, prefix):
    blob = rd(h, base, span) or b""
    for o in range(0, len(blob) - 7, 8):
        p = struct.unpack_from("<Q", blob, o)[0]
        if p < 0x10000 or p > 0x7FFFFFFFFFFF:
            continue
        t = text_at(p)
        if t:
            print(f"{prefix}+{o:#06x} -> {p:#x}  {t!r}")
        elif level < depth:
            walk(p, 0x200, level + 1, f"{prefix}+{o:#x}>")


base = int(arg, 0) if arg.startswith("0x") else find_work(arg)
print(f"base {base:#x}")
walk(base, span, 0, "")
