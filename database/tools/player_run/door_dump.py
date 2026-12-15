"""The game's door models (map + 0x7788) and each one's animation state, the way FUN_154512B20 reads it: 0 or 10 = it can be opened (the prompt comes)."""
import ctypes
import struct
import subprocess

k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"]).decode(errors="replace")
pid = int(out.splitlines()[1].strip('"').split('","')[1])
h = k32.OpenProcess(0x0410, False, pid)


def rd(a, n):
    b = ctypes.create_string_buffer(n)
    got = ctypes.c_size_t()
    return b.raw if a and k32.ReadProcessMemory(h, a, b, n, ctypes.byref(got)) else None


def q(a):
    v = rd(a, 8)
    return struct.unpack("<Q", v)[0] if v else 0


def u32(a):
    v = rd(a, 4)
    return struct.unpack("<I", v)[0] if v else 0


fw = q(q(0x142900BF8) + 0x48)
ma, mi = struct.unpack("<hh", rd(fw + 0x1F0, 4))
x, y, z = struct.unpack("<3f", rd(fw + 0x2A30, 12))
print(f"field {ma}_{mi}, Joker ({x:.0f}, {y:.0f}, {z:.0f})")
m = q(fw + 0x2A0)
lst = q(m + 0x7788)
stride, count, base = u32(lst + 4), u32(lst + 8), q(lst + 0x10)
print("list", hex(lst), "stride", stride, "count", count)
for i in range(count):
    obj = q(base + i * stride)
    head = q(obj)
    kind = head >> 58
    pos = struct.unpack("<3f", rd(q(obj + 0x300) + 0xA0, 12))
    flags = u32(obj + 0x2E8)
    which = rd(obj + 0x371, 1)[0]
    model = q(obj + (0x5E if which == 0 else 0x5F) * 8)
    a = q(model + 0x70) if model else 0
    state = "?"
    if a:
        bits = struct.unpack("<H", rd(a + 100, 2))[0]
        shift = rd(a + 0x66, 1)[0] & 0x1F
        state = struct.unpack("<i", rd(a + 0x20, 4))[0] if bits >> shift & 1 else -1
    print(f"{i:3} kind {kind} res {(head >> 36) & 0xFFF:4} model {(head >> 20) & 0xFFF}_{head & 0xFFFF:<4} at ({pos[0]:7.0f}, {pos[1]:6.0f}, {pos[2]:7.0f}) flags {flags:#x} which {which} state {state} anim(+0xA8) {struct.unpack('<i', rd(obj + 0xA8, 4))[0]}")
