#!/usr/bin/env python3
"""Screenshot the Graphics screen AND read its value indices in the same instant.

Option names for P5R's Graphics rows are baked art and only the SELECTED option is ever drawn,
so the only way to learn that 2 means "SMAA" is to see the name and the index together. Haru
steps every row one notch per round; each round pairs a picture with the numbers behind it.

  python gfx_snap.py <label>
"""
import ctypes, struct, subprocess, sys, os
k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_char_p,
                                  ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
HEADS = [(0x142530FB0, 0x80), (0x142530FA0, 0x70)]
LBL = ["Graphic Quality", "Rendering Scale", "Shadow Quality", "Screen Brightness",
       "Framerate Limit", "Anti-aliasing", "Depth of Field"]

out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"])
pid = int(out.splitlines()[1].split(b'","')[1].strip(b'"'))
h = k32.OpenProcess(0x410, False, pid)


def rd(a, n):
    b = ctypes.create_string_buffer(n)
    g = ctypes.c_size_t()
    ok = k32.ReadProcessMemory(h, ctypes.c_void_p(a), b, n, ctypes.byref(g))
    return b.raw if ok and g.value == n else None


def find(name):
    for head, nxt in HEADS:
        r = rd(head, 8)
        node = struct.unpack("<Q", r)[0] if r else 0
        seen = set()
        while node and node not in seen and len(seen) < 400:
            seen.add(node)
            b = rd(node, 0x90)
            if not b:
                break
            np = struct.unpack_from("<Q", b, 0x18)[0]
            if 0x10000 < np < 0x7FFFFFFFFFFF:
                nb = rd(np, 0x40)
                if nb and nb.split(b"\x00")[0] == name.encode():
                    return struct.unpack_from("<Q", b, 0x48)[0]
            node = struct.unpack_from("<Q", b, nxt)[0]
    return 0


w = find("ConfigGraphicsMenu")
if not w:
    sys.exit("ConfigGraphicsMenu not present - are you on Graphics Settings?")
label = sys.argv[1] if len(sys.argv) > 1 else "gfx"
os.system('python screenshot.py %s' % label)
for i in range(7):
    v = rd(w + 0xA0 + i * 4, 4)
    sys.stdout.write("  row %d = %-3d  %s\n" % (i, struct.unpack("<i", v)[0], LBL[i]))
