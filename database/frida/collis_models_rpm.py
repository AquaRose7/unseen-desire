"""READ-ONLY (ReadProcessMemory, no injection): the laid-out models of the running field that the game's COLLISION casts test - kind 13 in the model
table's bucket 13 (0x1429048C0 + 13 * 8, chain + 0x2C8), their collision object at + 0x4A8 and flag word + 0x2E8 (bit 1 = collision on: FUN_1411A47F0,
RE_FINDINGS §129), their resId / model and node 0's place - and the field's own object lists (map qwords 0xEF1 / 0xEF2: + 8 count, + 4 stride,
+ 0x10 base). The pedestal hunt (154_1): which laid-out model with collision stands near a point.
Usage: python collis_models_rpm.py [x z radius]"""
import ctypes, struct, subprocess, sys

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
pid = int(out.split(",")[1].strip('"'))
h = k32.OpenProcess(0x10 | 0x400, False, pid)
if not h: sys.exit("no handle")


def rd(addr, n):
    buf = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    if not addr or not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) or got.value != n: return None
    return buf.raw


def q(a):
    b = rd(a, 8); return struct.unpack("<Q", b)[0] if b else 0


def u32(a):
    b = rd(a, 4); return struct.unpack("<I", b)[0] if b else 0


X, Z, R = (float(sys.argv[1]), float(sys.argv[2]), float(sys.argv[3])) if len(sys.argv) > 3 else (0.0, 0.0, 1e9)
work = q(q(0x140000000 + 0x2900BF8) + 0x48)
print("field", struct.unpack("<H", rd(work + 0x1F0, 2))[0], struct.unpack("<H", rd(work + 0x1F2, 2))[0],
      "Joker", [round(v) for v in struct.unpack("<3f", rd(work + 0x2A30, 12))])
mp = q(work + 0x2A0)
in_lists = {}
for slot in (0xEF1, 0xEF2):
    lst = q(mp + slot * 8)
    if not lst: continue
    stride, count, base = struct.unpack("<i", rd(lst + 4, 4))[0], struct.unpack("<i", rd(lst + 8, 4))[0], q(lst + 0x10)
    for i in range(max(0, min(count, 512))):
        m = q(base + i * stride)
        if m: in_lists[m] = slot
print("object lists:", {hex(k): sum(1 for v in in_lists.values() if v == k) for k in (0xEF1, 0xEF2)})
m = q(0x1429048C0 + 13 * 8); n = 0
while m and n < 600:
    head = q(m); nxt = q(m + 0x2C8)
    kind, res, mj, mn = head >> 58, (head >> 36) & 0x3FFF, (head >> 20) & 0xFFF, head & 0xFFFF
    nodes = q(m + 0x308)
    place = struct.unpack("<3f", rd(nodes + 0x50, 12)) if nodes and rd(nodes + 0x50, 12) else (0, 0, 0)
    col, flags = q(m + 0x4A8), u32(m + 0x2E8)
    if kind == 13 and abs(place[0] - X) <= R and abs(place[2] - Z) <= R:
        print(f"model {m:#x} resId {res:5d} model {mj}_{mn:03d} place ({place[0]:.0f}, {place[1]:.0f}, {place[2]:.0f}) collision {'built' if col else '-'} "
              f"flags {flags:#x} (on {bool(flags & 2)}) {'in list ' + hex(in_lists[m]) if m in in_lists else ''}")
    m = nxt; n += 1
k32.CloseHandle(h)
