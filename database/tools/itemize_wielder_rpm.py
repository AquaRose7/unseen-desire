"""READ-ONLY: the Electric Chair's "known wielder" test (FUN_140E732A0) replayed from the running game's memory."""
import ctypes, struct, subprocess, sys

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
pid = int(out.split(",")[1].strip('"'))
h = k32.OpenProcess(0x10 | 0x400, False, pid)


def rd(addr, n):
    buf = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    if not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) or got.value != n: return None
    return buf.raw


u16 = lambda a: struct.unpack("<H", rd(a, 2))[0]
u32 = lambda a: struct.unpack("<I", rd(a, 4))[0]
u64 = lambda a: struct.unpack("<Q", rd(a, 8))[0]


def bit(flag):
    if flag == 0xFFFFFFFF: return True
    for i in range(16):
        if u32(0x14188E4E0 + i * 8) == flag:
            return (u32(0x14188E4E4 + i * 8) & u32(0x1428DF270)) != 0
    sec = u64(0x142511310 + (flag >> 28) * 16)
    return (u32(sec + ((flag >> 5) & 0x7FFFFF) * 4) >> (flag & 31)) & 1 == 1


ring = [u16(0x141897180 + i * 2) for i in range(9)]
ringflag = [u32(0x141897198 + i * 4) for i in range(9)]
print("ring:", [(r, hex(f), bit(f)) for r, f in zip(ring, ringflag)])
for unit in range(1, 11):
    rec = 0x142851A90 + unit * 0x2A0
    print(f"unit {unit}: +4 = {u16(rec + 4)}, +8 = {u32(rec + 8)}")

TABLES = {0: (0x1428DF2E8, 0x30), 1: (0x1428DF2B8, 0x30), 2: (0x1428DF2B0, 0x40), 7: (0x1428DF2F8, 0x20), 8: (0x1428DF310, 0x84)}


def record(item):
    t = item >> 12
    if t not in TABLES: return None
    p, size = TABLES[t]
    return u64(p) + (item & 0xFFF) * size


def category(item):
    r = record(item)
    if r is None: return 9
    f = u32(r)
    if f & 0x1FF: return 0
    if f & 0x7FC00: return 1
    if f >> 20 & 1: return 2
    if f >> 21 & 1: return 3
    return (~(f >> 25) & 1) | 4


def wielder(item):
    unit = 1
    t = item >> 12
    while True:
        if (t < 3 or t - 7 < 2) and t in TABLES:
            rec = 0x142851A90 + unit * 0x2A0
            if u16(rec + 4) == 1 and (u32(record(item) + 8) >> (u32(rec + 8) & 31)) & 1:
                return unit
        i = ring.index(unit) if unit in ring else 0
        for _ in range(9):
            i = (i + 1) % 9
            if bit(ringflag[i]): break
        unit = ring[i]
        if unit == 1: return 0


for item in [int(a, 0) for a in sys.argv[1:]]:
    r = record(item)
    print(f"item {item:#x}: category {category(item)}, flags {u32(r):#x}, mask {u32(r + 8):#x}, wielder {wielder(item)}" if r else f"item {item:#x}: no record")

if not sys.argv[1:]:
    table = u64(0x1428FFCA0)
    from collections import Counter
    hidden, shown = Counter(), Counter()
    for pid in range(1, 0x1D0):
        item = u16(table + pid * 0xC)
        if item == 0 or record(item) is None: continue
        cat, w = category(item), wielder(item)
        key = (item >> 12, hex(u32(record(item) + 8)))
        (hidden if cat < 3 and w == 0 else shown)[key] += 1
    print("hidden (type, mask):", dict(hidden))
    print("shown (type, mask):", dict(shown))
