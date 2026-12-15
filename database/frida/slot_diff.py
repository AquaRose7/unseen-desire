#!/usr/bin/env python3
"""Snapshot every task's work struct, then diff after the user moves one menu step.

Fully deterministic: capture, ONE step is made, capture again, and report the small-valued
fields that changed. Since 2026-09-25 Claude can make that step itself with
`database\tools\PadDriver` (RE_FINDINGS §11); before that Haru made every move. A passive time-based
watch drowns in animation; a two-point diff around ONE known movement does not.

  python slot_diff.py snap        # before moving
  python slot_diff.py diff        # after moving one step
"""
import ctypes, struct, subprocess, sys, json, os

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
HEADS = [(0x142530FB0, 0x80), (0x142530FA0, 0x70)]
SPAN = int(os.environ.get("SPAN","0x2000"),0)
STORE = "slot_diff_snap.json"


def rd(h, a, n):
    b = ctypes.create_string_buffer(n)
    g = ctypes.c_size_t()
    ok = k32.ReadProcessMemory(h, ctypes.c_void_p(a), b, n, ctypes.byref(g))
    return b.raw if ok and g.value == n else None


def tasks(h):
    out = []
    for head, nxt in HEADS:
        r = rd(h, head, 8)
        node = struct.unpack("<Q", r)[0] if r else 0
        seen = set()
        while node and node not in seen and len(seen) < 400:
            seen.add(node)
            b = rd(h, node, 0x90)
            if not b:
                break
            np = struct.unpack_from("<Q", b, 0x18)[0]
            if 0x10000 < np < 0x7FFFFFFFFFFF:
                nb = rd(h, np, 0x40)
                nm = nb.split(bytes([0]))[0].decode("ascii", "replace") if nb else ""
                w = struct.unpack_from("<Q", b, 0x48)[0]
                if nm and 0x10000 < w < 0x7FFFFFFFFFFF:
                    out.append((nm, w))
            node = struct.unpack_from("<Q", b, nxt)[0]
    return out


def capture(h):
    shot = {}
    for nm, w in tasks(h):
        b = rd(h, w, SPAN)
        if b is None:
            continue
        shot[nm] = [struct.unpack_from("<I", b, o)[0] for o in range(0, SPAN, 4)]
    return shot


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "snap"
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"])
    lines = out.splitlines()
    if len(lines) < 2:
        sys.exit("P5R.exe is not running")
    pid = int(lines[1].split(b'","')[1].strip(b'"'))
    h = k32.OpenProcess(0x0400 | 0x0010, False, pid)

    now = capture(h)
    if mode == "snap":
        json.dump(now, open(STORE, "w"))
        print("snapped %d tasks" % len(now))
        return

    before = json.load(open(STORE))
    print("=== small-valued fields that changed across ONE menu step ===")
    hits = 0
    for nm in sorted(set(before) & set(now)):
        a, b = before[nm], now[nm]
        for i in range(min(len(a), len(b))):
            if a[i] == b[i]:
                continue
            if a[i] <= 32 and b[i] <= 32:
                print("  %-26s +0x%04X : %d -> %d" % (nm, i * 4, a[i], b[i]))
                hits += 1
    if not hits:
        print("  (nothing) - the cursor is not a small int in any task's first 0x2000")


if __name__ == "__main__":
    main()
