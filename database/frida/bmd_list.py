# List every message of the BMD behind a message-window slot, with its text (dialogue-reader arithmetic).
#   python bmd_list.py 25
import sys, struct
sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
from slot_info import k32, pid_of, rd

h = k32.OpenProcess(0x0410, False, pid_of())
slot = int(sys.argv[1], 0)
ctx = struct.unpack("<Q", rd(h, 0x142952E78 + slot * 0x40, 8))[0]
bmd = struct.unpack("<Q", rd(h, ctx + 8, 8))[0]
count = struct.unpack("<I", rd(h, bmd + 0x18, 4))[0]
print(f"slot {slot} ctx={ctx:#x} bmd={bmd:#x} count={count}")


def text(a, n=600):
    b = rd(h, a, n) or b""
    out, i = [], 0
    while i < len(b):
        c = b[i]
        if c == 0:
            break
        if c >= 0xF0:                       # control token: len = 2*(c & 0x0F)
            i += 2 * (c & 0x0F); continue
        if c >= 0x80:                        # 2-byte glyph
            out.append("~"); i += 2; continue
        out.append(chr(c) if c != 0x0A else " "); i += 1
    return "".join(out)


for i in range(count):
    entry = bmd + (i + 4) * 8
    kind, off = struct.unpack("<II", rd(h, entry, 8))
    rec = entry + off + 4
    name = (rd(h, rec, 24) or b"").split(b"\0")[0].decode("ascii", "replace")
    if kind == 0:
        pages = struct.unpack("<h", rd(h, rec + 0x18, 2))[0]
        ts = []
        for p in range(max(0, min(pages, 8))):
            ps = rec + 0x1C + p * 4
            rel = struct.unpack("<I", rd(h, ps, 4))[0]
            ts.append(text(ps + rel))
        print(f"  #{i:3d} (0x{i:02X}) msg {name}: {' | '.join(ts)}")
    else:
        print(f"  #{i:3d} (0x{i:02X}) SEL {name}")
