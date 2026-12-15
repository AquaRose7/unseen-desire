import struct, sys
def names(path):
    d = open(path, "rb").read()
    n = struct.unpack_from(">H", d, 0x0E)[0] if False else struct.unpack_from(">I", d, 0x0C)[0] & 0xFFFF
    out = []
    for i in range(n):
        off = struct.unpack_from(">I", d, 0x10 + i*4)[0]
        if off == 0 or off >= len(d): out.append(""); continue
        ln = d[off]; s = d[off:off+64]
        # entry: try plain cstring after a small header
        e = d[off+4:off+4+d[off]]
        z = e.find(b"\0", 0)
        txt = e.split(b"\0")[0].decode("latin1")
        out.append(txt)
    return out
nm = names(sys.argv[1])
print(len(nm))
for i in map(int, sys.argv[2:]): print(i, repr(nm[i]) if i < len(nm) else "?")
