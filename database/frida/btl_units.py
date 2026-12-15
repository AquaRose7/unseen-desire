#!/usr/bin/env python3
"""Live battle roster (read-only): the Package's unit lists -> Participate -> Unit -> datUnit, with names,
HP / SP, ailments, and what the player has DISCOVERED of each enemy's affinities (bitfield 0x14285B540,
enemy id N owns bits N*11 .. N*11+10: Phys Gun Fire Ice Elec Wind Psy Nuke Bless Curse Almighty).
Temporary recon helper for the battle prep. Usage: python btl_units.py"""
import struct
from task_dump import find_pid, rpm, k32
from btl_map import find_task, load_vtables
vt = load_vtables()
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8))[0]
ELEM = "Phys Gun Fire Ice Elec Wind Psy Nuke Bless Curse Almighty".split()

def name(section, idx):
    offs = q(0x1428e7a28 + 0) if False else None
    tab = {1: (0x1428e7a40, 0x1428e7a48), 3: (0x1428e7a68, 0x1428e7a70), 4: (0x1428e7a78, 0x1428e7a80), 15: (0x1428e7b58, 0x1428e7b60)}
    o, s = tab[section]
    off = struct.unpack("<H", rpm(h, q(o) + idx * 2, 2))[0]
    raw = rpm(h, q(s) + off, 0x40)
    return raw.split(b"\0")[0].decode("latin-1")

node, pkg = find_task(h, "battle")
print(f"package 0x{pkg:X}  encounter {struct.unpack('<I', rpm(h, pkg + 0x278, 4))[0]}  field {struct.unpack('<HH', rpm(h, pkg + 0x280, 4))}  advantage {struct.unpack('<I', rpm(h, pkg + 0x28C, 4))[0]}")
disc = rpm(h, 0x14285B540, 0x800)
for label, head in (("ALLIES", 0x110), ("ENEMIES", 0x130), ("ALL", 0x150)):
    e = q(pkg + head); n = 0
    print(label)
    while e and n < 16:
        part = q(e + 0x28); unit = q(part + 0x30); dat = q(unit + 0x10)
        b = rpm(h, dat, 0x30)
        t = struct.unpack_from("<H", b, 0)[0]; uid = struct.unpack_from("<I", b, 8)[0]
        hp, sp, ail = struct.unpack_from("<III", b, 0xC)
        who = ""
        if label != "ALLIES" and dat < 0x140000000 or dat > 0x160000000:
            who = name(3, uid)
            bits = [ELEM[k] for k in range(11) if disc[(uid * 11 + k) >> 3] >> ((uid * 11 + k) & 7) & 1]
            who += f"  discovered: {', '.join(bits) or 'none'}"
        print(f"  part 0x{part:X} unit 0x{unit:X} dat 0x{dat:X} type {t} id {uid} HP {hp} SP {sp} ail {ail:08X}  {who}")
        e = q(e); n += 1
