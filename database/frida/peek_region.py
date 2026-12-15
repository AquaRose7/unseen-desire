#!/usr/bin/env python3
# Dump bytes around an address from the live P5R, as hex + u16/u32 views.
import ctypes, sys, subprocess
k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]

def pid_of(name="P5R.exe"):
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq %s" % name, "/FO", "CSV"])
    for line in out.splitlines()[1:]:
        p = line.split(b'","')
        if len(p) > 1 and name.encode() in p[0]:
            return int(p[1].strip(b'"'))
    return None

center = int(sys.argv[1], 16)
before = int(sys.argv[2]) if len(sys.argv) > 2 else 0x80
after = int(sys.argv[3]) if len(sys.argv) > 3 else 0x80
start = center - before
size = before + after
h = k32.OpenProcess(0x0410, False, pid_of())
buf = ctypes.create_string_buffer(size); got = ctypes.c_size_t()
if not k32.ReadProcessMemory(h, ctypes.c_void_p(start), buf, size, ctypes.byref(got)):
    sys.exit("read failed")
data = buf.raw[:got.value]
print("center=0x%X start=0x%X len=%d" % (center, start, len(data)))
for o in range(0, len(data), 16):
    row = data[o:o+16]
    hexs = " ".join("%02x" % b for b in row)
    u16 = " ".join("%5d" % int.from_bytes(row[i:i+2], "little") for i in range(0, len(row), 2))
    mark = "  <== center" if start+o <= center < start+o+16 else ""
    print("+0x%03X 0x%X | %-47s | %s%s" % (o-before, start+o, hexs, u16, mark))
