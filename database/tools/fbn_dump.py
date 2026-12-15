import struct, sys
def blocks(d):
    o = 0
    while o + 16 <= len(d):
        typ, ver, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16: break
        yield typ, ver, d[o+16:o+size] if lo else b""
        o += size
def v3(b, k): return struct.unpack_from(">fff", b, k)
def parse(path):
    d = open(path, "rb").read()
    for typ, ver, body in blocks(d):
        if not body: continue
        n = struct.unpack_from(">i", body, 0)[0]; o = 16
        print("block type %d ver %X count %d bodylen %d" % (typ, ver, n, len(body)))
        if typ in (1, 19, 22):
            for i in range(n):
                f = struct.unpack_from(">hhhh", body, o); c = v3(body, o+8)
                print("   trig[%d] f=%s center=(%.1f, %.1f, %.1f)" % (i, f, *c)); o += 0x64
        elif typ == 4:
            for i in range(n):
                p = v3(body, o+8); r = v3(body, o+0x14); id_ = struct.unpack_from(">h", body, o+0x20)[0]
                print("   entr[%d] id=%d pos=(%.1f, %.1f, %.1f) rot=(%.2f, %.2f, %.2f)" % (i, id_, *p, *r)); o += 0x24
        elif typ == 14:
            for i in range(n):
                a = v3(body, o+4); id_ = struct.unpack_from(">h", body, o+0x1C)[0]; pn = struct.unpack_from(">h", body, o+0x2C)[0]
                nodes = [v3(body, o+0x30+k*12) for k in range(pn)]
                print("   npc[%d] id=%d nodes=%d first=%s" % (i, id_, pn, "(%.1f, %.1f, %.1f)" % nodes[0] if nodes else "-")); o += 0x30 + pn*12
        elif typ == 5:
            for i in range(n):
                e = body[o:o+0x3C]; pt = e[0x19]; tid, pid = struct.unpack_from("<hh", e, 0x1A)
                print("   hit[%d] prompt=%d text=%d proc=%d sub=%d" % (i, pt, tid, pid, e[0x1E])); o += 0x3C
        else:
            print("   (unparsed) entry~%.1f" % ((len(body)-4)/max(n,1)))
for p in sys.argv[1:]: print("=====", p); parse(p)
