# Driven cursor hunt: read chosen tasks' work structs (and one pointer level) around pad presses,
# report fields whose value follows the presses (A -> B -> A ...).
#   python press_diff.py "TASK1,TASK2" span "up,down,up,down"
import sys, struct, subprocess, time
sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
from slot_info import k32, pid_of, rd, HEADS

PAD = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
names = sys.argv[1].split(",")
span = int(sys.argv[2], 0)
presses = sys.argv[3].split(",")
h = k32.OpenProcess(0x0410, False, pid_of())


def tasks():
    out = [(n, int(n, 16)) for n in names if n.startswith("0x")]
    for head, nxt in HEADS:
        r = rd(h, head, 8)
        node = struct.unpack("<Q", r)[0] if r else 0
        seen = set()
        while node and node not in seen and len(seen) < 400:
            seen.add(node)
            b = rd(h, node, 0x90)
            if not b:
                break
            np_ = struct.unpack_from("<Q", b, 0x18)[0]
            nb = rd(h, np_, 0x40) if 0x10000 < np_ < 0x7FFFFFFFFFFF else None
            nm = nb.split(b"\0")[0].decode("ascii", "replace") if nb else "?"
            w = struct.unpack_from("<Q", b, 0x48)[0]
            if (names == ["*"] or nm in names) and w:
                out.append((nm, w))
            node = struct.unpack_from("<Q", b, nxt)[0]
    return out


def regions():
    regs = []
    for nm, w in tasks():
        regs.append((nm, w))
        b = rd(h, w, span)
        if not b:
            continue
        for o in range(0, span - 7, 8):          # one pointer level
            p = struct.unpack_from("<Q", b, o)[0]
            if 0x10000 < p < 0x7FFFFFFFFFFF and p % 8 == 0 and rd(h, p, 8):
                regs.append((f"{nm}->+{o:#x}", p))
    return regs


def snap(regs):
    s = {}
    for nm, a in regs:
        b = rd(h, a, span)
        if b:
            s[nm] = b
    return s


regs = regions()
print(f"{len(regs)} regions")
snaps = [snap(regs)]
for p in presses:
    subprocess.run([PAD, p, "wait:500"], capture_output=True)
    snaps.append(snap(regs))

for nm in snaps[0]:
    if not all(nm in s for s in snaps):
        continue
    for o in range(0, span - 1):
        for width, fmt in ((1, "<B"), (2, "<H"), (4, "<I")):
            if o % width:
                continue
            vals = [struct.unpack_from(fmt, s[nm], o)[0] for s in snaps]
            if all(v == vals[0] for v in vals) or max(vals) > 64:
                continue
            # must change on EVERY press, and return to the same value two presses later
            ok = all(vals[i] != vals[i + 1] for i in range(len(vals) - 1))
            ok = ok and all(vals[i] == vals[i + 2] for i in range(len(vals) - 2))
            if ok:
                print(f"  {nm:40s} +{o:#06x} w{width}: {vals}")
