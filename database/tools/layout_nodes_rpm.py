"""READ-ONLY (ReadProcessMemory, no injection) — safe on Haru's running game: the laid-out models of the running P5R (kind 13, bucket at 0x1429048C0 + 13*8, chain + 0x2C8),
and for the asked resIds their nodes' world data (nodes at + 0x308; node n at + n * 0x130; + 0x50 = its place). Prints each node's 0x130 bytes as
floats around the place so the matrix can be seen.  Usage: python layout_nodes_rpm.py 3217 3218"""
import ctypes, ctypes.wintypes as w, struct, subprocess, sys

PROCESS_VM_READ, PROCESS_QUERY_INFORMATION = 0x10, 0x400
k32 = ctypes.WinDLL("kernel32", use_last_error=True)
out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True).stdout
pid = int(out.split(",")[1].strip('"'))
h = k32.OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, False, pid)
if not h: sys.exit("no handle")

def rd(addr, n):
    buf = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
    if not k32.ReadProcessMemory(h, ctypes.c_void_p(addr), buf, n, ctypes.byref(got)) or got.value != n: return None
    return buf.raw

want = {int(a) for a in sys.argv[1:]}
m = struct.unpack("<Q", rd(0x1429048C0 + 13 * 8, 8))[0]
n = 0
while m and n < 400:
    head = struct.unpack("<Q", rd(m, 8))[0]
    nxt = struct.unpack("<Q", rd(m + 0x2C8, 8))[0]
    kind, res, mj, mn = head >> 58, (head >> 36) & 0xFFF, (head >> 20) & 0xFFF, head & 0xFFFF
    anim = struct.unpack("<i", rd(m + 0xA8, 4))[0]
    if kind == 13 and (not want or res in want):
        print(f"model {m:#x} resId {res} model {mj}_{mn} anim {anim}")
        if want:
            nodes = struct.unpack("<Q", rd(m + 0x308, 8))[0]
            for i in range(12):
                b = rd(nodes + i * 0x130, 0x130)
                if b is None: break
                f = struct.unpack("<76f", b)
                place = f[0x50 // 4:0x50 // 4 + 3]
                print(f"  node {i}: place ({place[0]:8.1f} {place[1]:8.1f} {place[2]:8.1f})")
                for row in range(0, 0x60 // 4, 4):
                    print("     +%02X" % (row * 4), " ".join(f"{x:9.3f}" for x in f[row:row + 4]))
    m = nxt; n += 1
k32.CloseHandle(h)
