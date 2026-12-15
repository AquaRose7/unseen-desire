#!/usr/bin/env python3
"""ALL-OUT watch (read-only): from a Hold Up to the results, every 30 ms — the talk context's state / choice / negotiator,
each enemy's datUnit (HP, ailments) and the WORDS of its btl::Unit (first 0x600 bytes) that change, the battle phase
(Package + 0x60 vtable) and the tasks that come and go. Finds what marks the All-Out FINISH (the leader's pose + card) and
the leader, so the mod can describe them in time. Usage: python allout_watch.py <seconds> [outfile]"""
import struct, sys, time
from slot_info import k32, pid_of, rd, find_work, HEADS

secs = float(sys.argv[1]) if len(sys.argv) > 1 else 30
out = open(sys.argv[2] if len(sys.argv) > 2 else "allout_watch.txt", "w", encoding="utf-8")
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or b"\0" * 8)[0]
d32 = lambda a: struct.unpack("<I", rd(h, a, 4) or b"\0" * 4)[0]
t0 = time.time()


def say(msg):
    line = f"{(time.time() - t0) * 1000:7.0f} ms  {msg}"
    print(line, flush=True); out.write(line + "\n"); out.flush()


def task_names():
    names = set()
    for head, nxt in HEADS:
        node, seen = q(head), set()
        while node and node not in seen and len(seen) < 400:
            seen.add(node)
            b = rd(h, node, 0x90)
            if not b: break
            np_ = struct.unpack_from("<Q", b, 0x18)[0]
            nb = rd(h, np_, 0x40) if 0x10000 < np_ < 0x7FFFFFFFFFFF else None
            names.add(nb.split(b"\0")[0].decode("latin-1") if nb else "?")
            node = struct.unpack_from("<Q", b, nxt)[0]
    return names


def enemies(pkg):
    res, node, n = [], q(pkg + 0x130), 0
    while node and n < 8:
        part = q(node + 0x28)
        unit = q(part + 0x30) if part else 0
        dat = q(unit + 0x10) if unit else 0
        if dat: res.append((part, unit, dat))
        node = q(node); n += 1
    return res


prev_tasks, prev_units, prev_dat, prev_phase, prev_talk = task_names(), {}, {}, None, None
say(f"start; tasks {len(prev_tasks)}")
while time.time() - t0 < secs:
    pkg = find_work(h, "battle")
    talk = find_work(h, "enemytalk")
    if talk:
        ctx = q(talk + 0x20)
        st = (q(ctx + 0x88), d32(ctx + 0xA0), q(ctx + 0x20), q(ctx + 0x10)) if ctx else None
        if st != prev_talk: say(f"talk ctx {ctx:#x}: fn {st[0]:#x} choice {st[1]} negotiator {st[2]:#x} +0x10 {st[3]:#x}" if st else "talk ctx 0"); prev_talk = st
    elif prev_talk is not None:
        say("enemytalk gone"); prev_talk = None
    if pkg:
        ph = q(q(pkg + 0x60)) if q(pkg + 0x60) else 0
        if ph != prev_phase: say(f"phase vtable {ph:#x}"); prev_phase = ph
        for part, unit, dat in enemies(pkg):
            b = rd(h, dat, 0x40)
            if b and b != prev_dat.get(dat):
                hp, sp, ail = struct.unpack_from("<iiI", b, 0xC)
                say(f"enemy {part:#x}: id {struct.unpack_from('<i', b, 8)[0]} HP {hp} ail {ail:#x} +0x28 {struct.unpack_from('<I', b, 0x28)[0]:#x}")
                prev_dat[dat] = b
            u = rd(h, unit, 0x600)
            if u:
                old = prev_units.get(unit)
                if old:
                    ch = [(o, struct.unpack_from("<I", old, o)[0], struct.unpack_from("<I", u, o)[0]) for o in range(0, 0x600, 4)
                          if old[o:o + 4] != u[o:o + 4]]
                    # floats that drift every frame (positions, timers) flood the log: keep the first 12 changes
                    if ch: say(f"unit {unit:#x} " + " ".join(f"+{o:#x}:{a:#x}>{b_:#x}" for o, a, b_ in ch[:12]) + (" …" if len(ch) > 12 else ""))
                prev_units[unit] = u
    tn = task_names()
    for n in sorted(tn - prev_tasks): say(f"+ task {n}")
    for n in sorted(prev_tasks - tn): say(f"- task {n}")
    prev_tasks = tn
    time.sleep(0.03)
say("end")
