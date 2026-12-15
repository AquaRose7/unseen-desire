"""List every PC-port list element of a task: which MouseWork slot holds it, rows, highlighted row.

    python mouse_lists.py <task name> [span]

The PC port draws many lists with its own element class (vtable 0x14199D560): task node + 0x50 =
the screen's MouseWork, whose pointer slots hold the elements; element + 0x20 int rows, + 0x5C int
the highlighted row. Which slot holds THE list is per screen (RE_FINDINGS §51b) — run this, move
the cursor once, run it again. Read-only (RPM).
"""
import struct, sys
from slot_info import k32, pid_of, rd, HEADS

LIST_VTABLE = 0x14199D560


def find_node(h, want):
    for head, nxt in HEADS:
        r = rd(h, head, 8)
        node = struct.unpack("<Q", r)[0] if r else 0
        seen = set()
        while node and node not in seen and len(seen) < 400:
            seen.add(node)
            b = rd(h, node, 0x90)
            if not b:
                break
            np_ = struct.unpack_from("<Q", b, 0x18)[0]
            nb = rd(h, np_, 0x40) if 0x10000 < np_ < 0x7FFFFFFFFFFF else None
            if nb and nb.split(b"\0")[0] == want.encode():
                return node, struct.unpack_from("<Q", b, 0x48)[0]
            node = struct.unpack_from("<Q", b, nxt)[0]
    return 0, 0


def main():
    want = sys.argv[1]
    span = int(sys.argv[2], 0) if len(sys.argv) > 2 else 0x200
    h = k32.OpenProcess(0x410, False, pid_of())
    node, work = find_node(h, want)
    if not node:
        print(f"no task {want}")
        return
    mw = struct.unpack("<Q", rd(h, node + 0x50, 8))[0]
    print(f"{want}: node {node:#x} work {work:#x} MouseWork {mw:#x}")
    b = rd(h, mw, span) if mw else None
    if not b:
        return
    for off in range(0, span, 8):
        p = struct.unpack_from("<Q", b, off)[0]
        if not 0x10000 < p < 0x7FFFFFFFFFFF:
            continue
        e = rd(h, p, 0x68)
        if not e or struct.unpack_from("<Q", e, 0)[0] != LIST_VTABLE:
            continue
        rows, cur, cur2 = struct.unpack_from("<i", e, 0x20)[0], struct.unpack_from("<i", e, 0x5C)[0], struct.unpack_from("<i", e, 0x60)[0]
        print(f"  slot {off:#05x}: element {p:#x} rows {rows} cursor {cur} ({cur2})")


if __name__ == "__main__":
    main()
