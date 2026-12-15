#!/usr/bin/env python3
"""Record what a screen's task does WHILE IT OPENS — to find its "ready" signal.

  python open_watch.py <task> [watch_seconds=6] [wait_seconds=180] [span=0x2000]

Waits for <task> to be ABSENT, then for it to APPEAR, then samples its work struct as fast as
RPM allows and logs every dword change with a timestamp relative to the task's appearance.
Report: the change timeline for "state-like" fields (few changes, small values), which is
where a ready flag / state machine shows up. Extra derived probes are sampled alongside:

  load               : window cursor, scroll, slot-1 state, header node type + text
  ConfigCategoryMenu : tab cursor behind work+0x90 -> +0x5C

Read-only, external. Output also saved to open_watch_<task>.txt.
"""
import struct, sys, time
import slot_info as s


def q(h, a):
    r = s.rd(h, a, 8)
    return struct.unpack("<Q", r)[0] if r else 0


def i32(h, a):
    r = s.rd(h, a, 4)
    return struct.unpack("<i", r)[0] if r else None


def derived(h, task, w):
    d = {}
    if task == "load":
        root = q(h, w + 0xFC8)
        node = q(h, root + 0x2C8) if root > 0x10000 else 0
        d["hdr.root"] = 1 if root > 0x10000 else 0
        d["hdr.type"] = i32(h, node) if node > 0x10000 else None
        t = s.rd(h, node + 0x9C, 0x30) if node > 0x10000 else None
        d["hdr.text"] = t.split(b"\0")[0].decode("utf-8", "replace")[:24] if t else None
        d["slot1.state"] = i32(h, w + 0x30)
        d["slot16.state"] = i32(h, w + 0x30 + 15 * 0xE0)
    if task == "ConfigCategoryMenu":
        wid = q(h, w + 0x90)
        d["tab.cursor"] = i32(h, wid + 0x5C) if wid > 0x10000 else None
    return d


def main():
    task = sys.argv[1]
    watch = float(sys.argv[2]) if len(sys.argv) > 2 else 6.0
    wait = float(sys.argv[3]) if len(sys.argv) > 3 else 180.0
    span = int(sys.argv[4], 0) if len(sys.argv) > 4 else 0x2000
    out = open(f"open_watch_{task}.txt", "w", encoding="utf-8")

    def say(*a):
        line = " ".join(str(x) for x in a)
        print(line); out.write(line + "\n"); out.flush()

    pid = s.pid_of()
    if not pid:
        say("P5R.exe is not running"); return
    h = s.k32.OpenProcess(0x0410, False, pid)

    t_end = time.time() + wait
    while s.find_work(h, task) and time.time() < t_end:
        time.sleep(0.05)
    w = 0
    while not w and time.time() < t_end:
        w = s.find_work(h, task)
        if not w:
            time.sleep(0.002)
    if not w:
        say(f"{task}: never appeared within {wait}s"); return

    t0 = time.time()
    say(f"{task} appeared, work={w:#x}")
    prev = None; prevd = None
    changes = {}          # offset -> [(t, old, new)]
    dlog = []
    samples = 0
    while time.time() - t0 < watch:
        b = s.rd(h, w, span)
        t = (time.time() - t0) * 1000
        if b is None:
            if not s.find_work(h, task):
                say(f"  {t:7.0f} ms  task gone"); break
            continue
        samples += 1
        cur = struct.unpack(f"<{span // 4}I", b)
        if prev is not None:
            for k in range(len(cur)):
                if cur[k] != prev[k]:
                    changes.setdefault(k * 4, []).append((t, prev[k], cur[k]))
        else:
            first = cur
        prev = cur
        d = derived(h, task, w)
        if d != prevd:
            dlog.append((t, dict(d))); prevd = d
    say(f"samples={samples} over {watch}s")

    say("\n=== derived probes (timeline) ===")
    for t, d in dlog:
        say(f"  {t:7.0f} ms  {d}")

    say("\n=== state-like fields: <= 8 changes, all values < 0x10000 ===")
    for off in sorted(changes):
        ch = changes[off]
        if len(ch) > 8:
            continue
        if any(o >= 0x10000 or n >= 0x10000 for _, o, n in ch):
            continue
        seq = f"{ch[0][1]}" + "".join(f" -({t:.0f}ms)-> {n}" for t, _, n in ch)
        say(f"  +0x{off:04X}: {seq}")

    busy = sorted((len(c), o) for o, c in changes.items() if len(c) > 8)
    say(f"\n({len(busy)} busy/animating fields omitted)")
    say(f"last change overall at {max((c[-1][0] for c in changes.values()), default=0):.0f} ms")


if __name__ == "__main__":
    main()
