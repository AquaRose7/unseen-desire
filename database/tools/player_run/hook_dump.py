"""The hook zones (map slot 0x29F, 0x90 stride) and anchors (slot 0x2A0, 0x50 stride) the game holds now, with what FUN_1410A8EB0 reads of them."""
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
zones, anchors = q(m + 0x29F * 8), q(m + 0x2A0 * 8)
print("zones", hex(zones), "anchors", hex(anchors))
if zones:
    for i in range(u32(zones)):
        r = zones + 0x10 + i * 0x90
        idv = struct.unpack("<h", rd(r + 8, 2))[0]
        shape = rd(r + 5, 1)[0]
        c = struct.unpack("<3f", rd(r + 0x10, 12))
        print(f" zone {i}: id {idv} shape {shape} centre ({c[0]:.0f}, {c[1]:.0f}, {c[2]:.0f}) head {rd(r, 8).hex()}")
if anchors:
    for i in range(u32(anchors)):
        r = anchors + 0x10 + i * 0x50
        idv = struct.unpack("<h", rd(r + 0x34, 2))[0]
        obj = q(r + 0x40)
        fl = u32(obj + 0x2E8) if obj else 0
        head = q(obj) if obj else 0
        pos = struct.unpack("<3f", rd(r + 0x10, 12))
        print(f" anchor {i}: id {idv} at ({pos[0]:.0f}, {pos[1]:.0f}, {pos[2]:.0f}) head {rd(r, 8).hex()} first {u32(r):#x} obj {obj:#x} kind {head >> 58} res {(head >> 36) & 0xFFF} flags+2E8 {fl:#x} off-bit {fl >> 31}")
