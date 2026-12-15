"""Find the CHECK PROMPT state ("Examine / Talk / Jump" + the target's name).

Read-only, from outside the game. Haru walks INTO a prompt and OUT of it a few times while this
runs; it prints every small-valued change inside the field's hit manager (the object the hit
builtins use: *(fieldWork+0x2A0), RE_FINDINGS 19/34) and inside the field work struct, with a
timestamp and Joker's position, so the fields that flip exactly when the prompt appears stand out.

    python prompt_watch.py [seconds=60]

Field task: node @ 0x142900BF8 (valid while node+0xB8 == *(0x142900BF0)), work @ node+0x48.
"""
import struct, sys, time
from slot_info import k32, pid_of, rd

SECONDS = int(sys.argv[1]) if len(sys.argv) > 1 else 60
SPANS = [("hitmgr", 0x0000, 0x9000), ("fieldwork", 0x0000, 0x3000)]

def u64(h, a):
    b = rd(h, a, 8)
    return struct.unpack("<Q", b)[0] if b and len(b) == 8 else 0

def field_work(h):
    node, ident = u64(h, 0x142900BF8), u64(h, 0x142900BF0)
    if not node or not ident or u64(h, node + 0xB8) != ident: return 0
    return u64(h, node + 0x48)

def player_pos(h, work):
    for slot in (0x2A8, 0x2B8, 0x4C0, 0x4C8):
        model = u64(h, work + slot)
        if not model: continue
        kind = u64(h, model) >> 0x3A
        off = {1: 0x2E8, 2: 0x2E8, 6: 0x2E8, 0x1E: 0x2E8, 3: 0x2E0, 4: 0x2E0, 7: 0x2E0, 0xD: 0x300}.get(kind)
        if not off: continue
        node = u64(h, model + off)
        b = rd(h, node + 0xA0, 12) if node else None
        if b and len(b) == 12: return struct.unpack("<3f", b)
    return None

def main():
    pid = pid_of()
    if not pid: print("P5R.exe is not running"); return
    h = k32.OpenProcess(0x0410, False, pid)
    work = field_work(h)
    if not work: print("no field loaded"); return
    mgr = u64(h, work + 0x2A0)
    print("field work %X, hit manager %X (kind %X)" % (work, mgr, (u64(h, mgr) >> 0x3A) if mgr else -1))
    bases = {"hitmgr": mgr, "fieldwork": work}
    prev = {name: rd(h, bases[name] + lo, hi - lo) for name, lo, hi in SPANS if bases[name]}
    noisy = {}
    t0 = time.time()
    while time.time() - t0 < SECONDS:
        time.sleep(0.05)
        if field_work(h) != work: print("field changed - stopping"); break
        pos = player_pos(h, work)
        for name, lo, hi in SPANS:
            if name not in prev: continue
            cur = rd(h, bases[name] + lo, hi - lo)
            if not cur or len(cur) != len(prev[name]): continue
            old = prev[name]
            if cur != old:
                for o in range(0, len(cur) - 3, 4):
                    if cur[o:o+4] == old[o:o+4]: continue
                    key = (name, o)
                    noisy[key] = noisy.get(key, 0) + 1
                    if noisy[key] > 12: continue                      # a counter / timer / animation: not a state
                    a, b = struct.unpack_from("<i", old, o)[0], struct.unpack_from("<i", cur, o)[0]
                    if -4 <= a <= 4096 and -4 <= b <= 4096:           # small values only: flags, indexes, ids
                        print("%6.2fs %-9s +0x%04X  %5d -> %-5d  pos %s" % (time.time() - t0, name, lo + o, a, b,
                              "(%.0f, %.0f, %.0f)" % pos if pos else "?"), flush=True)
                prev[name] = cur
    quiet = sorted(k for k, n in noisy.items() if n <= 12)
    print("\nfields that changed a FEW times (state-like):", ", ".join("%s+0x%04X(x%d)" % (k[0], k[1], noisy[k]) for k in quiet) or "none")

if __name__ == "__main__": main()
