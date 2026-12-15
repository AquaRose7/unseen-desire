#!/usr/bin/env python3
"""SKILL INHERITANCE probe (temporary, 2026-10-21: the reader went wrong after a few picks): SHD_PERSONA_SKILL_ADD's work —
+ 0x18 rows (0xC each, skill id + 2), + 0x30 count, + 0x34 to choose, + 0x4A u16[] chosen, + 0x5C chosen count, + 0x6A u16
"cursor" — and every small short in + 0x60 .. + 0x80, to find the scroll. Read-only.
  python inherit_probe.py [save LABEL]"""
import os, struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task

h = k32.OpenProcess(0x0410, False, find_pid())
found = find_task(h, "SHD_PERSONA_SKILL_ADD")
if not found or not found[1]:
    sys.exit("SHD_PERSONA_SKILL_ADD: not open")
node, work = found
b = rpm(h, work, 0x3B8)
rows = struct.unpack_from("<Q", b, 0x18)[0]
count, choose, chosen_n = (struct.unpack_from("<i", b, o)[0] for o in (0x30, 0x34, 0x5C))
chosen = [struct.unpack_from("<H", b, 0x4A + 2 * i)[0] for i in range(max(0, min(chosen_n, 8)))]
skills = [struct.unpack_from("<H", rpm(h, rows + i * 0xC + 2, 2))[0] for i in range(max(0, min(count, 64)))]
print(f"work 0x{work:X} count {count} choose {choose} chosen {chosen_n} {chosen}")
print("skills", skills)
print("+0x40..+0x90:", " ".join(f"{o:X}:{struct.unpack_from('<H', b, o)[0]}" for o in range(0x40, 0x90, 2)))
if len(sys.argv) > 2 and sys.argv[1] == "save":
    d = os.path.join(os.path.dirname(os.path.abspath(__file__)), "snaps")
    os.makedirs(d, exist_ok=True)
    open(os.path.join(d, f"work_inh_{sys.argv[2]}.bin"), "wb").write(struct.pack("<Q", work) + b)
