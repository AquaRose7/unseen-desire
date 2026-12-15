#!/usr/bin/env python3
"""One line of the battle MENU PHASE candidates (read-only): BattleMouseWork + 0x14 / + 0x1C / + 0x70 and the
CommandPanel's AuthenticCommand + 0x848 / + 0x858. Usage: python btl_phase.py [label]"""
import struct, sys
from task_dump import find_pid, rpm, k32
from btl_map import find_task

h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
i32 = lambda a: struct.unpack("<i", rpm(h, a, 4) or b"\0" * 4)[0]
node, pkg = find_task(h, "battle")
mw = q(node + 0x50)
cp = q(q(pkg + 0x330) + 0x10)
au = q(cp + 0x58) if cp else 0
print(f"{sys.argv[1] if len(sys.argv) > 1 else '':12} mw+14={i32(mw + 0x14)} mw+1c={i32(mw + 0x1C)} mw+70={i32(mw + 0x70)} "
      f"au+848={i32(au + 0x848) if au else '-'} au+858={i32(au + 0x858) if au else '-'} au+7f0={i32(au + 0x7F0) if au else '-'}")
