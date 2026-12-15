#!/usr/bin/env python3
"""Battle menu state in one line set (read-only) — for mapping which screen is up (BATTLE_PLAN stage 2):
BattleMouseWork (battle node + 0x50) + 0x60..0x80, the CommandPanel, the MouseWork lists, the status page flags,
and the tasks that are not in the field baseline. Usage: python btl_state.py [label]"""
import struct
import sys
from task_dump import find_pid, rpm, k32, task_name, HEADS, OFF_NAME, OFF_WORK
from btl_map import find_task, load_vtables

vt = load_vtables()
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
u32 = lambda a: struct.unpack("<I", rpm(h, a, 4) or b"\0" * 4)[0]
BORING = ("Swordtrack", "ParentSwordtrack", "field", "fld", "bg ", "draw", "Resource", "_pre", "_post", "sound", "update",
          "Peripheral", "Mouse", "PadDis", "clipper", "font", "dungeon", "LOADING", "net", "taskFade", "Image", "spr", "Icon",
          "mdl_sel", "itf", "evt", "dbg", "disconnect", "Prism", "Create", "date", "Event", "GAME_NET", "CMP_BG", "Mission",
          "CalcMsg", "Msg", "bustup", "ITF", "cam_shake", "resrc", "sequence", "FLD", "check", "road", "btlParty", "KeyHelp")
names = []
for head, off_next in HEADS:
    node = q(head); seen = set()
    while node and node not in seen and len(seen) < 500:
        seen.add(node)
        b = rpm(h, node, 0x90)
        if not b: break
        nm = task_name(rpm(h, struct.unpack_from("<Q", b, OFF_NAME)[0], 0x40) or b"")
        if nm and not nm.startswith(BORING): names.append(nm)
        node = struct.unpack_from("<Q", b, off_next)[0]
node, pkg = find_task(h, "battle")
label = sys.argv[1] if len(sys.argv) > 1 else ""
if not node:
    print(label, "NOT IN BATTLE; tasks:", names); sys.exit()
mw = q(node + 0x50)
mode = u32(mw + 0x70)
gui = q(pkg + 0x330)
cp = q(gui + 0x10)
lists = []
for off in range(0, 0x100, 8):
    el = q(mw + off)
    if el and q(el) == 0x14199D560: lists.append(f"slot{off:#x}:rows{u32(el + 0x20)}/cur{u32(el + 0x5C)}")
_, status = find_task(h, "shdPersonaStatusDraw")
sflags = f"{u32(status):08X}" if status else "-"
mwb = rpm(h, mw + 0x60, 0x28)
print(f"{label:14s} mode={mode} cmdpanel={'yes' if cp and q(cp) == 0x14198BA68 else 'no'} lists={lists} status={sflags}"
      f" mw+60..87={[hex(x) for x in struct.unpack('<5Q', mwb)]}")
print("   tasks:", [n for n in names if n not in ("battle",)])
