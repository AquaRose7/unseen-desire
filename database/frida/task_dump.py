#!/usr/bin/env python3
"""Dump the game's NAMED-TASK REGISTRY from the running P5R process (read-only RPM).

P5R layout, lifted from FindTaskByName FUN_140193d50 (2026-08-08):

    lVar1 = DAT_142530FB0;                       # list A head
    while (lVar1) {
        if (*(lVar1+0x18) && strcmp(lVar1+0x10, name) == 0) return lVar1;
        lVar1 = *(lVar1 + 0x80);                 # list A next
    }
    lVar2 = DAT_142530FA0;                       # list B head
    while (lVar2) {
        if (*(lVar2+0x18) && strcmp(lVar2+0x10, name) == 0) return lVar2;
        lVar2 = *(lVar2 + 0x70);                 # list B next
    }

So: **name is INLINE at node+0x10** (the compare takes node+0x10 as a pointer, it is not
dereferenced first), node+0x18 must be non-zero for a task to be findable — the prime
candidate for the work/handler pointer — and **the two lists use DIFFERENT next offsets**
(+0x80 and +0x70), so they are separate intrusive link fields, not one list type.

⚠ P4G's node layout (name @+0x00, next @+0x50, work @+0x48) does NOT apply here.
⚠ P4G task names ended at a NON-printable byte, not necessarily NUL — the same reader is
kept below since it is the safe superset.

Usage:
  python task_dump.py            # print all task names + candidate work ptrs
  python task_dump.py save X     # also write task_dump_X.txt (for diffing open/closed)

Diff two states:  fc task_dump_open.txt task_dump_closed.txt
"""
import ctypes, struct, sys, subprocess
from ctypes import wintypes

# (head address, next-pointer offset)
HEADS = [(0x142530FB0, 0x80), (0x142530FA0, 0x70)]
# The comparison FUN_140198c20 does `str = *(char**)(arg + 8)` on `node + 0x10`, so the
# NAME POINTER lives at node+0x18 — the field that looked like a work pointer. Verified
# live: the first node's +0x18 resolves to "_pre <GFD>".
OFF_NAME = 0x18
# ✅ WORK STRUCT at node+0x48 — same offset P4G used. Proved from the TITLE_DRAW handler
# FUN_14138e3c0, whose first act is `work = *(ushort**)(param_1 + 0x48)` and which then
# switches on `work[1]` (the ushort at work+0x02) as its state machine.
OFF_WORK = 0x48
OFF_FN0 = 0x30
OFF_FN1 = 0x38
NODE_READ = 0x90
MAX_NODES = 400

PROCESS_QUERY_INFORMATION = 0x0400
PROCESS_VM_READ = 0x0010

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]


def find_pid():
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"])
    for line in out.splitlines()[1:]:
        parts = line.split(b'","')
        if len(parts) > 1 and b"P5R" in parts[0]:
            return int(parts[1].strip(b'"'))
    return None


def rpm(h, addr, size):
    buf = ctypes.create_string_buffer(size)
    n = ctypes.c_size_t()
    if not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, size, ctypes.byref(n)):
        return None
    return buf.raw[:n.value]


def task_name(raw):
    """ASCII prefix up to the first non-printable byte."""
    out = []
    for b in raw:
        if 0x20 <= b < 0x7F:
            out.append(chr(b))
        else:
            break
    return "".join(out)


def main():
    pid = find_pid()
    if not pid:
        sys.exit("P5R.exe is not running")
    h = k32.OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, False, pid)
    if not h:
        sys.exit("OpenProcess failed")

    lines = []
    for hi, (head, off_next) in enumerate(HEADS):
        raw = rpm(h, head, 8)
        node = struct.unpack("<Q", raw)[0] if raw else 0
        seen = set()
        count = 0
        while node and node not in seen and count < MAX_NODES:
            seen.add(node)
            count += 1
            blob = rpm(h, node, NODE_READ)
            if not blob or len(blob) < NODE_READ:
                break
            name_ptr = struct.unpack_from("<Q", blob, OFF_NAME)[0]
            name = ""
            if 0x10000 < name_ptr < 0x7FFFFFFFFFFF:
                nb = rpm(h, name_ptr, 0x40)
                if nb:
                    name = task_name(nb)
            work = struct.unpack_from("<Q", blob, OFF_WORK)[0]
            fn0 = struct.unpack_from("<Q", blob, OFF_FN0)[0]
            nxt = struct.unpack_from("<Q", blob, off_next)[0]

            # work+0x02 is the task's state/phase (the value TITLE_DRAW switches on).
            state = ""
            if 0x10000 < work < 0x7FFFFFFFFFFF:
                wb = rpm(h, work, 4)
                if wb and len(wb) >= 4:
                    state = f" state={struct.unpack_from('<H', wb, 2)[0]}"
            lines.append(f"list{hi} {name or '<unnamed>':32s} node=0x{node:X} "
                         f"work=0x{work:X}{state} fn=0x{fn0:X}")
            node = nxt
        lines.append(f"list{hi} (head 0x{head:X}, next +0x{off_next:X}): {count} node(s)")

    text = "\n".join(lines)
    print(text)
    if len(sys.argv) >= 3 and sys.argv[1] == "save":
        fn = f"task_dump_{sys.argv[2]}.txt"
        with open(fn, "w", encoding="utf-8") as f:
            f.write(text + "\n")
        print(f"\nsaved -> {fn}")


if __name__ == "__main__":
    main()
