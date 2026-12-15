"""Watch the CHECK PROMPT task ("check draw") while Haru walks in and out of prompts.

Found by code, not by diffing (RE_FINDINGS 38): the prompt's name resolver FUN_141206780 takes
the task's work struct: kind int @+0x0C, name id int @+0x10, field work ptr @+0x210, and picks a
loaded name table by kind (FUN_1412068b0). This prints every change of the first 0x60 bytes
with the name the GAME would draw, so the "prompt is up" state and the verb field can be read off.

    python check_watch.py [seconds=60]
"""
import struct, sys, time
from slot_info import k32, pid_of, rd, find_work

TABLES = {0: 0x142900950, 1: 0x1429008D0, 2: 0x142900948, 6: 0x142900948, 4: 0x142900938, 3: 0x142900950, 8: 0x142900950}
KIND_TO_TYPE = {2: 4, 3: 4, 4: 4, 5: 2, 0xD: 2, 6: 1, 7: 6, 0xE: 6, 9: 3, 10: 5, 0xB: 8, 0xC: 9}

def u64(h, a):
    b = rd(h, a, 8); return struct.unpack("<Q", b)[0] if b else 0

def name_of(h, kind, ident, major):
    if ident <= 0: return ""
    typ = KIND_TO_TYPE.get(kind, 0)
    static = 0x1429009F0 if kind == 8 else (0x142900A08 if typ in (0, 3, 8) and 100 <= major < 200 else TABLES.get(typ))
    table = u64(h, static) if static else 0
    if not table: return "?"
    off = rd(h, table + 0x10 + (ident & 0xFFFF) * 4, 4)
    if not off: return "?"
    raw = rd(h, table + struct.unpack("<I", off)[0] + 4, 48) or b""
    return raw.split(b"\0")[0].decode("latin1")

def main():
    seconds = int(sys.argv[1]) if len(sys.argv) > 1 else 60
    h = k32.OpenProcess(0x0410, False, pid_of())
    work = find_work(h, "check draw")
    if not work: print("no 'check draw' task"); return
    field = u64(h, work + 0x210)
    major = struct.unpack("<H", rd(h, field + 0x1F0, 2))[0] if field else 0
    print("check draw work %X, field major %d" % (work, major))
    prev = rd(h, work, 0x60); t0 = time.time()
    while time.time() - t0 < seconds:
        time.sleep(0.03)
        cur = rd(h, work, 0x60)
        if not cur or cur == prev: continue
        changes = []
        for o in range(0, 0x60, 4):
            if cur[o:o+4] != prev[o:o+4] and o not in (0x20, 0x24, 0x28, 0x48, 0x50):   # floats that animate
                changes.append("+0x%02X %d->%d" % (o, struct.unpack_from("<i", prev, o)[0], struct.unpack_from("<i", cur, o)[0]))
        if changes:
            kind, ident = struct.unpack_from("<ii", cur, 0x0C)
            print("%6.2fs  %-60s | kind %d id %d = '%s'" % (time.time() - t0, "  ".join(changes), kind, ident, name_of(h, kind, ident, major)), flush=True)
        prev = cur

main()
