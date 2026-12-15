#!/usr/bin/env python3
"""Find a setting's VALUE by watching for a dword that flips as it is toggled.

Why not bss_snap's find2: that needs a snapshot taken at each state, so it costs one
round-trip through chat per snapshot and depends on Haru and Claude staying in step. This
needs no coordination at all - it samples the whole range about once a second and reports the
dwords that changed many times while never leaving a small range of values. Haru just toggles
one setting over and over for a minute.

The signal a settings toggle leaves is unmistakable: ~15 changes, exactly 2 distinct values,
both small. Animation floats change constantly but are huge; counters climb instead of
alternating; almost nothing else in the game flips between 0 and 1 fifteen times in a minute.

  python flip_hunt.py 90            # watch the EXE's static data for 90s
  python flip_hunt.py 90 8          # also require <= 8 as the largest BYTE value seen
  python flip_hunt.py 90 8 0x5E000000 0x60000000    # watch a HEAP window instead

The heap window matters: P5R's Settings values are in neither the menu work struct nor the
EXE's static data, so they are a heap object. Sweeping all 4.4 GB of private memory at 1 Hz is
hopeless, but every Config task's work struct lives around 0x5E000000, and an object the menus
read is overwhelmingly likely to sit in the same arena - which is only tens of MB.

Reports address, number of changes, and the values observed. Run it twice on two DIFFERENT
settings and the two addresses give the stride of the settings block.

WARNING: P5R freezes when unfocused - it reports focus % and a low-focus run proves nothing.
"""
import ctypes, struct, sys, subprocess, time

try:
    import numpy as np
except ImportError:
    sys.exit("needs numpy")

# The EXE's writable static range (ASLR is off, image base 0x140000000), same window
# bss_snap.py uses. MEM_IMAGE, which cursor_hunt.py's MEM_PRIVATE filter skips entirely.
RANGE_LO = 0x140900000
RANGE_HI = 0x146600000
CHUNK = 0x400000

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


def sample(h):
    """One pass over the range as a BYTE array (unreadable pages read as 0).

    ⚠ Bytes, not dwords. ON/OFF settings are stored as single bytes packed together, so a
    dword spanning four flags reads as e.g. 0x01000101 - and a "values must stay small" filter
    then discards the very thing being hunted. A 75-second, 963-pass run with a dword filter
    found NOTHING for a setting that was being toggled the whole time."""
    out = []
    addr = RANGE_LO
    buf = ctypes.create_string_buffer(CHUNK)
    got = ctypes.c_size_t()
    while addr < RANGE_HI:
        n = min(CHUNK, RANGE_HI - addr)
        if k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) \
                and got.value == n:
            out.append(np.frombuffer(buf.raw[:n], dtype=np.uint8).copy())
        else:
            out.append(np.zeros(n, dtype=np.uint8))
        addr += n
    return np.concatenate(out)


def main():
    global RANGE_LO, RANGE_HI
    seconds = float(sys.argv[1]) if len(sys.argv) > 1 else 90.0
    max_val = int(sys.argv[2]) if len(sys.argv) > 2 else 16
    if len(sys.argv) > 4:
        RANGE_LO = int(sys.argv[3], 0)
        RANGE_HI = int(sys.argv[4], 0)

    pid = find_pid()
    if not pid:
        sys.exit("P5R.exe is not running")
    h = k32.OpenProcess(0x0400 | 0x0010, False, pid)
    if not h:
        sys.exit("OpenProcess failed")

    print("sampling static data for %gs - toggle ONE setting over and over now\n" % seconds)
    # Count only FOCUSED passes, and keep going until `seconds` worth have been collected.
    # P5R freezes when it loses focus, so an unfocused sample is a frozen game - and since a
    # run's instructions are delivered in chat, the player is necessarily reading them (game
    # unfocused, paused) while the run starts. Timing on wall-clock threw away three sessions
    # this way, the last at 28% focus. The clock now advances only while the game is actually
    # in front, so it no longer matters when the player starts playing.
    prev = changes = too_big = None
    passes = skipped = 0
    focused_for = 0.0
    hard_stop = time.time() + max(seconds * 4, seconds + 120)
    last = time.time()
    while focused_for < seconds and time.time() < hard_stop:
        now = time.time()
        dt, last = now - last, now
        if not focused(pid):
            skipped += 1
            time.sleep(0.2)
            continue
        cur = sample(h)
        if prev is None:
            prev = cur
            changes = np.zeros(prev.size, dtype=np.uint16)
            too_big = prev > max_val
            continue
        focused_for += dt
        passes += 1
        changes += (cur != prev)
        too_big |= cur > max_val
        prev = cur

    if prev is None:
        sys.exit("the game never had focus - nothing was sampled")

    good = (changes >= 4) & ~too_big
    idx = np.nonzero(good)[0]
    order = np.argsort(-changes[idx])
    print("=== dwords that flipped, small values only (%d passes) ===" % passes)
    if idx.size == 0:
        print("  (nothing changed that way in this range).")
    for i in order[:40]:
        a = idx[i]
        print("  0x%X   %d change(s)   final=%d" % (RANGE_LO + a, changes[a], prev[a]))

    print("\n%d focused passes over %.0fs of focused play (%d unfocused samples skipped)"
          % (passes, focused_for, skipped))
    if focused_for < seconds * 0.9:
        print("  WARNING: hit the hard stop before collecting enough FOCUSED time.")
        print("  Stay in the game; an empty result here is not evidence.")


if __name__ == "__main__":
    main()
