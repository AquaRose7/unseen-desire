#!/usr/bin/env python3
"""Drive a menu cursor with synthetic arrow keys and find the field that follows the presses.

Why this beats a passive watch: when Claude sends the keys it knows exactly WHEN each press
happened, so it can demand that a candidate field change once per press. A passive watch only
sees "something changed at some point", which is why the Load screen's slot cursor survived
several clean 90%-focus watches - the panels animate constantly and drown the signal.

  python drive_hunt.py TITLE_DRAW 12 0x4000     # 12 DOWN presses, sample 0x4000 of the work
  python drive_hunt.py * 12 0x1000              # sample EVERY registered task's work struct

The "*" mode is the one to reach for when the owning task is unknown: ~68 tasks x 4 KB is only
~270 KB per sample, so it costs nothing and removes the guesswork of picking a task. Several
clean watches of TITLE_DRAW / load / LOADING_PROC found nothing because the field simply is not
in them.

SAFETY - deliberately narrow, because this types into the user's machine:
  * ONLY the Down and Up arrow keys are ever sent. Never Enter/Space/Escape, so a menu can be
    walked but nothing can be confirmed, cancelled, saved or loaded.
  * Refuses to start, and ABORTS mid-run, unless P5R is the foreground window - so if the user
    alt-tabs, input stops instead of going to whatever they switched to.
  * Bounded number of presses, then it stops on its own.
The user should leave the machine alone while it runs; P5R also pauses when unfocused, so
clicking away both stops the run and freezes the game.
"""
import ctypes, struct, sys, subprocess, time

k32 = ctypes.windll.kernel32
u32d = ctypes.windll.user32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]

HEADS = [(0x142530FB0, 0x80), (0x142530FA0, 0x70)]
VK_DOWN, VK_UP = 0x28, 0x26
KEYEVENTF_EXTENDEDKEY, KEYEVENTF_KEYUP = 0x0001, 0x0002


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


SCAN = {VK_DOWN: 0x50, VK_UP: 0x48}


def press(vk):
    # keybd_event with EXTENDEDKEY: SendInput was blocked in P4G's dungeons and arrows need
    # the extended flag or screen readers swallow them (P4G lesson 11).
    # ⚠ The SCANCODE is mandatory: P5R reads the keyboard through DirectInput, which ignores a
    # key sent with scancode 0 — that alone made this script "prove" P5R refuses synthetic
    # input (RE_FINDINGS §11, corrected 2026-09-25).
    u32d.keybd_event(vk, SCAN[vk], KEYEVENTF_EXTENDEDKEY, 0)
    time.sleep(0.03)
    u32d.keybd_event(vk, SCAN[vk], KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, 0)


def rd(h, a, n):
    b = ctypes.create_string_buffer(n)
    g = ctypes.c_size_t()
    ok = k32.ReadProcessMemory(h, ctypes.c_void_p(a), b, n, ctypes.byref(g))
    return b.raw if ok and g.value == n else None


def all_tasks(h):
    """(name, work) for every registered task - so a hunt need not guess the owner."""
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


def find_task(h, name):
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
                if nb and nb.split(b"\x00")[0] == name.encode():
                    return struct.unpack_from("<Q", b, 0x48)[0]
            node = struct.unpack_from("<Q", b, nxt)[0]
    return 0


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    task = sys.argv[1]
    steps = int(sys.argv[2]) if len(sys.argv) > 2 else 12
    span = int(sys.argv[3], 0) if len(sys.argv) > 3 else 0x4000
    steps = max(2, min(steps, 40))

    pid = find_pid()
    if not pid:
        sys.exit("P5R.exe is not running")
    h = k32.OpenProcess(0x0400 | 0x0010, False, pid)
    if not h:
        sys.exit("OpenProcess failed")
    if not focused(pid):
        sys.exit("P5R is not the foreground window - focus the game and re-run")

    if task == "*":
        targets = all_tasks(h)
        print("driving ALL %d tasks: %d DOWN presses, span 0x%X each\n"
              % (len(targets), steps, span))
    else:
        w = find_task(h, task)
        if not w:
            sys.exit("task '%s' is not registered right now" % task)
        targets = [(task, w)]
        print("driving %s (work=0x%X): %d DOWN presses, span 0x%X\n" % (task, w, steps, span))

    samples = []
    for i in range(steps):
        if not focused(pid):
            print("ABORTED at press %d - P5R lost focus" % i)
            break
        shot = {}
        for nm, w in targets:
            b = rd(h, w, span)
            if b is not None:
                shot[nm] = b
        samples.append(shot)
        press(VK_DOWN)
        time.sleep(0.22)          # let the menu settle and any slide animation finish

    print("collected %d samples" % len(samples))
    if len(samples) < 3:
        sys.exit("not enough samples")

    n = len(samples)
    names = set(samples[0])
    for sh in samples[1:]:
        names &= set(sh)
    hits = []
    for nm in sorted(names):
        blobs = [sh[nm] for sh in samples]
        for off in range(0, span - 3, 4):
            vals = [struct.unpack_from("<I", b, off)[0] for b in blobs]
            if any(v > 64 for v in vals):
                continue
            changes = sum(1 for i in range(1, n) if vals[i] != vals[i - 1])
            # A cursor moves on (nearly) every press and never wanders far.
            if changes >= n - 2 and len(set(vals)) >= 3:
                hits.append((changes, nm, off, vals))
    hits.sort(reverse=True)
    print("\n=== fields that changed on almost every press ===")
    if not hits:
        print("  (none) - the cursor is not a small int in any sampled span")
    for changes, nm, off, vals in hits[:15]:
        print("  %-26s +0x%04X  %d/%d  %s" % (nm, off, changes, n - 1, vals))


if __name__ == "__main__":
    main()
