#!/usr/bin/env python3
"""Live map of the widget objects behind each Config screen, as you walk the menu.

P5R menu screens keep their cursor in a "widget" object reached through a pointer in the
task's work struct:  widget+0x40 = item count, widget+0x5C = cursor.

The catch this tool exists to expose: **count is the number of VISIBLE rows, not the number
of rows in the menu.** Sound (5 of 5) and Display (4 of 4) show everything, so count equals
the row count; System has 20 rows but displays about 7, so its widget reports 7 and a reader
that demands count == rows finds nothing and goes silent. This prints every widget-shaped
pointer per screen with its count and cursor, so the real relationship (visible window, scroll
offset, absolute row) can be read off directly instead of guessed.

  python widget_scan.py 120        # follow Config* screens for 2 minutes
  python widget_scan.py 120 Menu   # any task whose name contains "Menu"

Prints only when something changes. WARNING: P5R freezes when unfocused - keep the game in
front, and check the focus line at the end before believing a quiet result.
"""
import ctypes, struct, sys, subprocess, time

HEADS = [(0x142530FB0, 0x80), (0x142530FA0, 0x70)]
OFF_NAME, OFF_WORK, NODE_READ, MAX_NODES = 0x18, 0x48, 0x90, 400
WORK_SCAN = 0x400
W_COUNT, W_CURSOR = 0x40, 0x5C
MAX_COUNT = 64

k32 = ctypes.windll.kernel32
u32d = ctypes.windll.user32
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


def game_focused(pid):
    hwnd = u32d.GetForegroundWindow()
    if not hwnd:
        return False
    got = ctypes.c_ulong()
    u32d.GetWindowThreadProcessId(hwnd, ctypes.byref(got))
    return got.value == pid


def rpm(h, addr, size):
    buf = ctypes.create_string_buffer(size)
    got = ctypes.c_size_t()
    if k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, size, ctypes.byref(got)) \
            and got.value == size:
        return buf.raw
    return None


def cstr(raw):
    i = raw.find(b"\x00")
    try:
        return raw[:i if i >= 0 else len(raw)].decode("ascii")
    except UnicodeDecodeError:
        return ""


def tasks(h, pattern):
    out = []
    for head, off_next in HEADS:
        raw = rpm(h, head, 8)
        node = struct.unpack("<Q", raw)[0] if raw else 0
        seen, n = set(), 0
        while node and node not in seen and n < MAX_NODES:
            seen.add(node); n += 1
            blob = rpm(h, node, NODE_READ)
            if not blob:
                break
            nptr = struct.unpack_from("<Q", blob, OFF_NAME)[0]
            if 0x10000 < nptr < 0x7FFFFFFFFFFF:
                nb = rpm(h, nptr, 0x40)
                name = cstr(nb) if nb else ""
                if name and pattern.lower() in name.lower():
                    out.append((name, struct.unpack_from("<Q", blob, OFF_WORK)[0]))
            node = struct.unpack_from("<Q", blob, off_next)[0]
    return out


def widgets(h, work):
    blob = rpm(h, work, WORK_SCAN)
    if not blob:
        return []
    found = []
    for off in range(0, WORK_SCAN, 8):
        ptr = struct.unpack_from("<Q", blob, off)[0]
        if not (0x10000 < ptr < 0x7FFFFFFFFFFF):
            continue
        t = rpm(h, ptr, 0x80)
        if not t:
            continue
        count = struct.unpack_from("<I", t, W_COUNT)[0]
        cursor = struct.unpack_from("<i", t, W_CURSOR)[0]
        if 1 <= count <= MAX_COUNT and 0 <= cursor < count:
            found.append((off, count, cursor))
    return found


def main():
    seconds = float(sys.argv[1]) if len(sys.argv) > 1 else 120.0
    pattern = sys.argv[2] if len(sys.argv) > 2 else "Config"

    pid = find_pid()
    if not pid:
        sys.exit("P5R.exe is not running")
    h = k32.OpenProcess(0x0400 | 0x0010, False, pid)
    if not h:
        sys.exit("OpenProcess failed")

    print("mapping widgets for '%s' tasks, %gs - walk the menu now\n" % (pattern, seconds))
    last = None
    samples = focused = 0
    end = time.time() + seconds
    while time.time() < end:
        time.sleep(0.15)
        samples += 1
        if game_focused(pid):
            focused += 1
        snap = []
        for name, work in tasks(h, pattern):
            if not work:
                continue
            snap.append((name, work, tuple(widgets(h, work))))
        key = tuple((n, w) for n, w, ws in snap for _ in [0]) , tuple(ws for _, _, ws in snap)
        if key == last:
            continue
        last = key
        print("---- %s ----" % time.strftime("%H:%M:%S"))
        for name, work, ws in snap:
            print("  %-22s work=0x%X" % (name, work))
            if not ws:
                print("      (no widget-shaped pointer)")
            for off, count, cursor in ws:
                print("      +0x%03X  count=%-3d cursor=%d" % (off, count, cursor))
        sys.stdout.flush()

    pct = (100.0 * focused / samples) if samples else 0.0
    print("\ngame had focus for %.0f%% of the run" % pct)
    if pct < 50:
        print("  WARNING: mostly unfocused = PAUSED. A quiet result proves nothing.")


if __name__ == "__main__":
    main()
