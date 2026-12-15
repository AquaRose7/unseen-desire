#!/usr/bin/env python3
"""Reproduce, from OUTSIDE the game, exactly what ConfigMenu.ReadCursor computes.

When a Settings screen reads nothing, the question is never "is there a cursor somewhere" —
it is "what does the mod's declared path actually return, and at which step does it fail".
This walks each screen's declared path (work -> optional widget pointer -> cursor), prints the
value at every hop and the precise reason it was rejected, and then lists the widget-shaped
alternatives in that work struct so the right path is visible next to the wrong one.

It needs no rebuild and no game restart, and it reports as you walk the menu.

  python verify_paths.py 120

Keep the game focused; P5R pauses when it is not, and a paused game proves nothing.
"""
import ctypes, struct, sys, subprocess, time

HEADS = [(0x142530FB0, 0x80), (0x142530FA0, 0x70)]
OFF_NAME, OFF_WORK, NODE_READ, MAX_NODES = 0x18, 0x48, 0x90, 400
W_COUNT, W_CURSOR = 0x40, 0x5C

# name, cursor offset, widget pointer offset (-1 = direct field), row count
SCREENS = [
    ("ConfigCategoryMenu", 0x5C, 0x090, 5),
    ("ConfigExMenu",       0x5C, 0x0B8, 20),
    ("ConfigSoundMenu",    0x5C, 0x090, 5),
    ("ConfigGraphicsMenu", 0x2C4, -1,   7),
    ("ConfigDisplayMenu",  0x5C, 0x188, 4),
]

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


def focused(pid):
    hwnd = u32d.GetForegroundWindow()
    if not hwnd:
        return False
    got = ctypes.c_ulong()
    u32d.GetWindowThreadProcessId(hwnd, ctypes.byref(got))
    return got.value == pid


def rd(h, a, n):
    b = ctypes.create_string_buffer(n)
    g = ctypes.c_size_t()
    if k32.ReadProcessMemory(h, ctypes.c_void_p(a), b, n, ctypes.byref(g)) and g.value == n:
        return b.raw
    return None


def cstr(raw):
    i = raw.find(b"\x00")
    try:
        return raw[:i if i >= 0 else len(raw)].decode("ascii")
    except UnicodeDecodeError:
        return ""


def live_tasks(h):
    out = {}
    for head, nxt in HEADS:
        raw = rd(h, head, 8)
        node = struct.unpack("<Q", raw)[0] if raw else 0
        seen, n = set(), 0
        while node and node not in seen and n < MAX_NODES:
            seen.add(node); n += 1
            blob = rd(h, node, NODE_READ)
            if not blob:
                break
            np = struct.unpack_from("<Q", blob, OFF_NAME)[0]
            if 0x10000 < np < 0x7FFFFFFFFFFF:
                nb = rd(h, np, 0x40)
                nm = cstr(nb) if nb else ""
                if nm:
                    out[nm] = struct.unpack_from("<Q", blob, OFF_WORK)[0]
            node = struct.unpack_from("<Q", blob, nxt)[0]
    return out


def evaluate(h, work, cur_off, wid_off, rows):
    """Mirror of ConfigMenu.ReadCursor, but explaining every rejection."""
    base = work
    if wid_off >= 0:
        p = rd(h, work + wid_off, 8)
        if not p:
            return None, "work+0x%X unreadable" % wid_off
        obj = struct.unpack("<Q", p)[0]
        if obj < 0x10000:
            return None, "widget pointer at work+0x%X is null/invalid (0x%X)" % (wid_off, obj)
        c = rd(h, obj + W_COUNT, 4)
        if not c:
            return None, "widget+0x40 unreadable"
        visible = struct.unpack("<I", c)[0]
        if visible == 0 or visible > rows:
            return None, "widget+0x40 count=%d REJECTED (need 1..%d)" % (visible, rows)
        base = obj
    v = rd(h, base + cur_off, 4)
    if not v:
        return None, "cursor offset unreadable"
    cursor = struct.unpack("<I", v)[0]
    if cursor >= rows:
        return None, "cursor=%d (0x%X) REJECTED (need < %d)" % (cursor, cursor, rows)
    return cursor, "ok"


def alternatives(h, work, rows):
    blob = rd(h, work, 0x400)
    if not blob:
        return []
    out = []
    for off in range(0, 0x400, 8):
        ptr = struct.unpack_from("<Q", blob, off)[0]
        if not (0x10000 < ptr < 0x7FFFFFFFFFFF):
            continue
        t = rd(h, ptr, 0x80)
        if not t:
            continue
        cnt = struct.unpack_from("<I", t, W_COUNT)[0]
        cur = struct.unpack_from("<i", t, W_CURSOR)[0]
        if 1 <= cnt <= 64 and 0 <= cur < max(cnt, rows):
            out.append((off, cnt, cur))
    return out


def main():
    seconds = float(sys.argv[1]) if len(sys.argv) > 1 else 120.0
    pid = find_pid()
    if not pid:
        sys.exit("P5R.exe is not running")
    h = k32.OpenProcess(0x0400 | 0x0010, False, pid)
    if not h:
        sys.exit("OpenProcess failed")

    print("verifying the mod's declared cursor paths for %gs - walk the menu now\n" % seconds)
    last = None
    samples = foc = 0
    end = time.time() + seconds
    while time.time() < end:
        time.sleep(0.1)
        samples += 1
        if focused(pid):
            foc += 1
        tasks = live_tasks(h)
        lines = []
        for name, cur_off, wid_off, rows in SCREENS:
            if name not in tasks or not tasks[name]:
                continue
            work = tasks[name]
            val, why = evaluate(h, work, cur_off, wid_off, rows)
            path = ("work+0x%X -> widget+0x%X" % (wid_off, cur_off)) if wid_off >= 0 \
                else "work+0x%X" % cur_off
            lines.append("  %-20s %-26s -> %s" %
                         (name, path, ("row %d" % val) if val is not None else why))
            if val is None:
                for off, cnt, cur in alternatives(h, work, rows):
                    lines.append("        alt +0x%03X  count=%-3d cursor=%d" % (off, cnt, cur))
        key = tuple(lines)
        if key == last or not lines:
            continue
        last = key
        print("---- %s ----" % time.strftime("%H:%M:%S"))
        print("\n".join(lines))
        sys.stdout.flush()

    pct = (100.0 * foc / samples) if samples else 0.0
    print("\ngame had focus for %.0f%% of the run" % pct)
    if pct < 50:
        print("  WARNING: mostly unfocused = PAUSED. Nothing here is evidence.")


if __name__ == "__main__":
    main()
