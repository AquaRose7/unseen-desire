#!/usr/bin/env python3
"""Watch EVERY task matching a name pattern, automatically, as screens come and go.

Why this exists (read before reaching for an in-mod probe):
`watch_work.py` watches ONE task that must already be on screen, so using it means timing a
command to the moment Haru is inside a menu. That timing problem is what once pushed a
diagnostic INTO the mod - costing a build + game restart per question and shipping probe code
in the game, against the project rule that hunting tools stay outside it. This tool removes
the excuse: it WAITS, notices each matching task as it appears, watches it while it is open,
and prints a report when it closes. Haru just plays; the whole Settings menu gets mapped in a
single pass with no rebuild and no restart.

  python watch_menu.py Config 300       # watch every Config* screen for 5 minutes
  python watch_menu.py Config 300 0x800

For each screen it reports:
  * fields whose value STEPS as the cursor moves - the cursor is the one that walks
    0,1,2,... and wraps. The cursor always shows up as an adjacent PAIR (e.g. 0x3EC/0x3F0);
    the LOWER one is the cursor, the other is the slide animation.
  * every work-struct qword that points at ASCII, plus the string 0x40 further along -
    a hit whose neighbour reads as the NEXT row name is the screen's own LABEL TABLE,
    which beats hard-coding a slice of CMPTABLE.BIN by hand.

WARNING: P5R FREEZES WHEN UNFOCUSED, so this reports focus % and refuses to conclude from an
unfocused run. Keep the game focused; this tool reads from outside the process.
"""
import ctypes, struct, sys, subprocess, time

HEADS = [(0x142530FB0, 0x80), (0x142530FA0, 0x70)]
OFF_NAME, OFF_WORK, NODE_READ, MAX_NODES = 0x18, 0x48, 0x90, 400
PLAUSIBLE_CURSOR = 63          # menu indices are small; above this it is a timer/animation
# Settings VALUES are bytes; comparing only u32 buries a single-byte flag inside a
# large dword, which is the other half of why the value hunts failed.
CHILD_SCAN = 0x400             # how far into the work struct to look for child objects
CHILD_SPAN = 0x800             # how much of each child object to watch
# ⚠ 0x200 was too shallow and it HID a real answer: System's setting values live at
# child+0x388, so four separate hunts came back empty against a search that could not
# reach them. Ghidra found them instead. Keep this deep enough to cover the whole
# object, and treat 'nothing changed' as suspect until the span is known to cover it.
MAX_CHILDREN = 48              # cap the RPM cost of a 30 ms sample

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
    if k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, size, ctypes.byref(got)):
        return buf.raw[:got.value]
    return None


def cstr(raw):
    i = raw.find(b"\x00")
    try:
        return raw[:i if i >= 0 else len(raw)].decode("ascii")
    except UnicodeDecodeError:
        return ""


def printable(s):
    return len(s) >= 4 and all(32 <= ord(c) < 127 for c in s)


def enumerate_tasks(h):
    """All (name, node, work) currently registered."""
    out = []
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
                name = cstr(nb) if nb else ""
                if name:
                    out.append((name, node, struct.unpack_from("<Q", blob, OFF_WORK)[0]))
            node = struct.unpack_from("<Q", blob, off_next)[0]
    return out


def dump_string_pointers(h, work, span):
    """Any qword pointing at ASCII - how the screen's own label table gets found."""
    blob = rpm(h, work, span)
    if not blob or len(blob) < span:
        return
    print("    --- pointers into text ---")
    hits = 0
    for off in range(0, span - 8, 8):
        ptr = struct.unpack_from("<Q", blob, off)[0]
        if not (0x10000 < ptr < 0x7FFFFFFFFFFF):
            continue
        nb = rpm(h, ptr, 0x40)
        if not nb:
            continue
        text = cstr(nb)
        if not printable(text):
            continue
        nxt = rpm(h, ptr + 0x40, 0x40)
        nxt_s = cstr(nxt) if nxt else ""
        tail = '   | +0x40 "%s"' % nxt_s if printable(nxt_s) else ""
        print('    +0x%03X -> "%s"%s' % (off, text, tail))
        hits += 1
    if not hits:
        print("    (none)")


def child_pointers(h, work):
    """Heap pointers near the top of the work struct, so their objects can be watched too.

    Not optional: the Settings TAB cursor does not live in the work struct at all, it lives
    at work+0x90 -> widget+0x5C. A watcher that only samples the work struct simply cannot
    see a cursor of that shape, and reports 'nothing changed' - which reads exactly like
    'this screen has no cursor'. ConfigDisplayMenu / ConfigKeyConfigMenu look like that shape.
    """
    blob = rpm(h, work, CHILD_SCAN)
    if not blob or len(blob) < CHILD_SCAN:
        return []
    kids = []
    for off in range(0, CHILD_SCAN - 8, 8):
        ptr = struct.unpack_from("<Q", blob, off)[0]
        if not (0x10000 < ptr < 0x7FFFFFFFFFFF):
            continue
        if rpm(h, ptr, CHILD_SPAN) is None:
            continue
        kids.append((off, ptr))
        if len(kids) >= MAX_CHILDREN:
            break
    return kids


def report(name, history, seconds, moves):
    print("\n=== %s - fields that changed (screen open %.1fs) ===" % (name, seconds))
    if not history:
        print("  (nothing changed while this screen was open)")
        if seconds < 2.0:
            print("  NOTE: open under 2s - too short to have moved a cursor at all.")
        return
    if moves < 6:
        print("  NOTE: only %d change events in total. If you moved more than that, the" % moves)
        print("  cursor is somewhere this watch did not reach (deeper pointer, or past the")
        print("  span) - do NOT read the fields below as 'the cursor is not here'.")
    cursors = {o: v for o, v in history.items() if all(x <= PLAUSIBLE_CURSOR for x in v)}
    others = {o: v for o, v in history.items() if o not in cursors}
    for title, group in (("CURSOR CANDIDATES (small values)", cursors), ("other churn", others)):
        if not group:
            continue
        print("  -- %s --" % title)
        for off, vals in sorted(group.items(), key=lambda kv: -len(kv[1]))[:20]:
            seq = " ".join(str(v) for v in vals[:28])
            label = ("work+0x%03X" % off if not isinstance(off, tuple)
                     else "work+0x%03X ->child+0x%03X" % (off[1], off[2]))
            print("    %-26s %3d change(s)  distinct=%2d  %s"
                  % (label, len(vals), len(set(vals)), seq))


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    pattern = sys.argv[1]
    seconds = float(sys.argv[2]) if len(sys.argv) > 2 else 300.0
    span = int(sys.argv[3], 0) if len(sys.argv) > 3 else 0x800

    pid = find_pid()
    if not pid:
        sys.exit("P5R.exe is not running")
    h = k32.OpenProcess(0x0400 | 0x0010, False, pid)
    if not h:
        sys.exit("OpenProcess failed")

    print("watching tasks matching '%s' for %gs, span 0x%X" % (pattern, seconds, span))
    print("navigate the menus now - each screen is reported as you leave it\n")

    live = {}                       # name -> {"work":.., "prev":bytes, "history":{}}
    samples = focused = 0
    last_scan = 0.0
    end = time.time() + seconds
    while time.time() < end:
        time.sleep(0.03)
        samples += 1
        if game_focused(pid):
            focused += 1

        # Rescanning the whole registry every sample would be wasteful; screens do not
        # appear and vanish in 30 ms.
        now = time.time()
        if now - last_scan > 0.25:
            last_scan = now
            present = {n: w for (n, _node, w) in enumerate_tasks(h)
                       if pattern.lower() in n.lower() and w}
            for name, work in present.items():
                if name not in live:
                    print("[ENTER] %s  work=0x%X" % (name, work))
                    sys.stdout.flush()
                    dump_string_pointers(h, work, span)
                    kids = child_pointers(h, work)
                    if kids:
                        print("    watching %d child object(s)" % len(kids))
                    live[name] = {"work": work, "prev": rpm(h, work, span), "history": {},
                                  "kids": [(o, p, rpm(h, p, CHILD_SPAN)) for o, p in kids],
                                  "t0": time.time(), "moves": 0}
            for name in [n for n in live if n not in present]:
                print("[LEAVE] %s" % name)
                st = live.pop(name)
                report(name, st["history"], time.time() - st["t0"], st["moves"])
                sys.stdout.flush()

        for name, st in live.items():
            cur = rpm(h, st["work"], span)
            if cur is None or len(cur) < span or st["prev"] is None or len(st["prev"]) < span:
                st["prev"] = cur
                continue
            for off in range(0, span - 3, 4):
                a = struct.unpack_from("<I", st["prev"], off)[0]
                b = struct.unpack_from("<I", cur, off)[0]
                if a != b:
                    st["history"].setdefault(off, []).append(b)
                    st["moves"] += 1
            st["prev"] = cur

            fresh = []
            for koff, kptr, kprev in st["kids"]:
                kcur = rpm(h, kptr, CHILD_SPAN)
                if kcur is not None and kprev is not None and len(kcur) == len(kprev):
                    for off in range(0, CHILD_SPAN - 3, 4):
                        a = struct.unpack_from("<I", kprev, off)[0]
                        b = struct.unpack_from("<I", kcur, off)[0]
                        if a != b:
                            st["history"].setdefault(("k", koff, off), []).append(b)
                            st["moves"] += 1
                fresh.append((koff, kptr, kcur))
            st["kids"] = fresh

    for name, st in list(live.items()):
        print("[STILL OPEN] %s" % name)
        report(name, st["history"], time.time() - st["t0"], st["moves"])

    pct = (100.0 * focused / samples) if samples else 0.0
    print("\ngame had focus for %.0f%% of the watch" % pct)
    if pct < 50:
        print("  WARNING: THE GAME WAS MOSTLY UNFOCUSED, SO IT WAS PAUSED. An empty result")
        print("  here means 'nothing ran', NOT 'the field is not there'. Re-run in front.")


if __name__ == "__main__":
    main()
