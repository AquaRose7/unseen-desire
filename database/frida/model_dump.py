"""READ-ONLY (ReadProcessMemory): every model in the running P5R's model table, all kinds (bucket 0x1429048C0 + kind * 8, chain + 0x2C8),
as "kind resId major_minor anim". Usage: python model_dump.py [out.txt]"""
import ctypes, struct, subprocess, sys

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
pid = int(out.split(",")[1].strip('"'))
h = k32.OpenProcess(0x10 | 0x400, False, pid)
if not h:
    sys.exit("no handle")


def rd(addr, n):
    buf = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    if not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) or got.value != n:
        return None
    return buf.raw


rows = []
for kind in range(16):
    raw = rd(0x1429048C0 + kind * 8, 8)
    m = struct.unpack("<Q", raw)[0] if raw else 0
    n = 0
    while m and n < 600:
        hb = rd(m, 8); nb = rd(m + 0x2C8, 8); ab = rd(m + 0xA8, 4); fb = rd(m + 0x18, 8)
        if not hb or not nb:
            break
        head = struct.unpack("<Q", hb)[0]
        rows.append(f"{head >> 58:2d} res {(head >> 36) & 0xFFF:4d} model {(head >> 20) & 0xFFF:04d}_{head & 0xFFFF:03d} anim {struct.unpack('<i', ab)[0] if ab else -1} flags {struct.unpack('<Q', fb)[0] if fb else 0:#x}")
        m = struct.unpack("<Q", nb)[0]; n += 1
text = "\n".join(rows)
print(text)
if len(sys.argv) > 1:
    open(sys.argv[1], "w").write(text + "\n")
