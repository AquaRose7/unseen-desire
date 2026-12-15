#!/usr/bin/env python3
"""Watch a named task's WORK STRUCT live and report which fields change.

This is the menu-hunting workhorse: find the task that owns a screen, watch its work
struct while the user moves the cursor, and the changing offset IS the cursor field.
Same idea that found the dialogue choice cursor, but EXTERNAL — read-only RPM from
another process, so no diagnostic code has to be shipped inside the mod (Haru's rule:
don't make the game carry probes).

Registry layout (see task_dump.py / RE_FINDINGS.md §5):
  FindTaskByName @ 0x140193d50; heads 0x142530FB0 (next +0x80) and 0x142530FA0 (next +0x70)
  node+0x18 -> name string,  node+0x48 -> work struct

Usage:
  python watch_work.py TITLE_DRAW            # watch 30 s, span 0x80
  python watch_work.py TITLE_DRAW 45 0x100   # watch 45 s, span 0x100
"""
import ctypes, struct, sys, subprocess, time

HEADS = [(0x142530FB0, 0x80), (0x142530FA0, 0x70)]
OFF_NAME = 0x18
OFF_WORK = 0x48
NODE_READ = 0x90
MAX_NODES = 400

k32 = ctypes.windll.kernel32
u32 = ctypes.windll.user32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]


def game_focused(pid):
    """⚠ P5R FREEZES WHEN IT LOSES FOCUS. A watch taken while the user is reading chat or
    alt-tabbed records a frozen game and reports 'nothing changed', which reads exactly like
    'the field isn't here' — that mis-diagnosis burned three windows on 2026-08-13 before a
    frame counter proved the game was simply paused. So sample focus and say so plainly."""
    hwnd = u32.GetForegroundWindow()
    if not hwnd:
        return False
    owner = ctypes.c_ulong()
    u32.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
    return owner.value == pid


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


def cstr(raw):
    out = []
    for b in raw:
        if 0x20 <= b < 0x7F:
            out.append(chr(b))
        else:
            break
    return "".join(out)


def find_task(h, want):
    for head, off_next in HEADS:
        raw = rpm(h, head, 8)
        node = struct.unpack("<Q", raw)[0] if raw else 0
        seen, count = set(), 0
        while node and node not in seen and count < MAX_NODES:
            seen.add(node)
            count += 1
            blob = rpm(h, node, NODE_READ)
            if not blob or len(blob) < NODE_READ:
                break
            nptr = struct.unpack_from("<Q", blob, OFF_NAME)[0]
            if 0x10000 < nptr < 0x7FFFFFFFFFFF:
                nb = rpm(h, nptr, 0x40)
                if nb and cstr(nb) == want:
                    return node, struct.unpack_from("<Q", blob, OFF_WORK)[0]
            node = struct.unpack_from("<Q", blob, off_next)[0]
    return 0, 0


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    want = sys.argv[1]
    seconds = float(sys.argv[2]) if len(sys.argv) > 2 else 30.0
    span = int(sys.argv[3], 0) if len(sys.argv) > 3 else 0x80

    pid = find_pid()
    if not pid:
        sys.exit("P5R.exe is not running")
    h = k32.OpenProcess(0x0400 | 0x0010, False, pid)
    if not h:
        sys.exit("OpenProcess failed")

    node, work = find_task(h, want)
    if not node:
        sys.exit(f"task '{want}' not found in the registry")
    print(f"task '{want}': node=0x{node:X} work=0x{work:X}  watching {seconds:g}s, span 0x{span:X}")
    if not work:
        sys.exit("work pointer is null — the task is registered but not running")

    prev = rpm(h, work, span)
    if prev is None:
        sys.exit("work struct unreadable")

    # offset -> ordered list of values seen (u16 view; cursors are almost always u16/u32)
    history = {}
    samples = focused_samples = 0
    end = time.time() + seconds
    while time.time() < end:
        time.sleep(0.03)
        samples += 1
        if game_focused(pid):
            focused_samples += 1
        cur = rpm(h, work, span)
        if cur is None or len(cur) < span:
            continue
        for off in range(0, span - 1, 2):
            a = struct.unpack_from("<H", prev, off)[0]
            b = struct.unpack_from("<H", cur, off)[0]
            if a != b:
                history.setdefault(off, []).append(b)
        prev = cur

    print("\n=== fields that changed (most active last) ===")
    for off, vals in sorted(history.items(), key=lambda kv: len(kv[1])):
        seq = " ".join(str(v) for v in vals[:24])
        print(f"  work+0x{off:02X}  {len(vals):3d} change(s)  distinct={len(set(vals)):2d}  {seq}")
    pct = (100.0 * focused_samples / samples) if samples else 0.0
    print(f"\ngame had focus for {pct:.0f}% of the watch")
    if not history:
        if pct < 50:
            print("  ⚠ NOTHING CHANGED, AND THE GAME WAS MOSTLY UNFOCUSED — it was PAUSED, so")
            print("    this run proves nothing. Re-run and stay in the game window throughout.")
        else:
            print("  (nothing changed while the game was running — the field is not in this span,")
            print("   or this task does not own the cursor)")


if __name__ == "__main__":
    main()
