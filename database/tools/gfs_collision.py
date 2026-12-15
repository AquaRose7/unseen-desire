"""Extract a P5R field's COLLISION meshes from its field model (MODEL\FIELD_TEX\Fmmm_nnn_0.GFS).

Collision lives in the GFS node tree under a node carrying the user property `fldCollisObj`
(conventionally named `atari_root`; "atari" = hit). This parser does NOT read the whole GFD file:
it finds that node by its property and parses the node subtree from there (big-endian, GFD v0x01105100).

  python gfs_collision.py <file.GFS> [--obj out.obj] [--test x,z ...]

World transform: node-local TRS composed down the tree. atari_root carries a -90 deg X rotation
(Z-up authoring -> Y-up world).
"""
import struct, sys, math

class R:
    def __init__(s, d, o): s.d, s.o = d, o
    def u8(s):  v = s.d[s.o]; s.o += 1; return v
    def u16(s): v = struct.unpack_from(">H", s.d, s.o)[0]; s.o += 2; return v
    def u32(s): v = struct.unpack_from(">I", s.d, s.o)[0]; s.o += 4; return v
    def f(s, n=1): v = struct.unpack_from(">%df" % n, s.d, s.o); s.o += 4*n; return v
    def str(s):
        n = s.u16(); v = s.d[s.o:s.o+n].decode("latin1"); s.o += n
        if n: s.o += 4          # name hash
        return v

def qmat(q, t, sc):
    x, y, z, w = q
    m = [[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
         [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
         [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]]
    return [[m[r][c]*sc[c] for c in range(3)] + [t[r]] for r in range(3)]
def mul(a, b):
    out = []
    for r in range(3):
        row = [sum(a[r][k]*b[k][c] for k in range(3)) for c in range(3)]
        row.append(sum(a[r][k]*b[k][3] for k in range(3)) + a[r][3]); out.append(row)
    return out
def xf(m, p): return tuple(m[r][0]*p[0]+m[r][1]*p[1]+m[r][2]*p[2]+m[r][3] for r in range(3))
IDENT = [[1,0,0,0],[0,1,0,0],[0,0,1,0]]

ATTR = [(1<<1, 12), (1<<4, 12), (1<<28, 12), (1<<29, 12), (1<<6, 4), (1<<8, 8), (1<<9, 8), (1<<10, 8),
        (1<<11, 8), (1<<12, 8), (1<<13, 8), (1<<14, 8), (1<<15, 8), (1<<30, 4)]

def read_mesh(r):
    flags = r.u32(); vaf = r.u32()
    tri_n = idx_t = 0
    if flags & 4: tri_n = r.u32(); idx_t = r.u16()
    vn = r.u32(); r.u32()                       # vertex count, Field14
    known = sum(b for b, _ in ATTR)
    assert vaf & ~known == 0, "unknown vertex attribute flags %X at %X" % (vaf, r.o)
    stride = sum(sz for b, sz in ATTR if vaf & b) + (20 if flags & 1 else 0)
    verts = []
    for i in range(vn):
        verts.append(struct.unpack_from(">3f", r.d, r.o)); r.o += stride
    assert not flags & (1 << 6), "morph targets not handled"
    tris = []
    for i in range(tri_n):
        tris.append(struct.unpack_from(">3H" if idx_t == 1 else ">3I", r.d, r.o)); r.o += 6 if idx_t == 1 else 12
    mat = r.str() if flags & 2 else ""
    if flags & 8: r.f(6)
    if flags & 16: r.f(4)
    if flags & 0x1000: r.f(2)
    return verts, tris, mat

def read_props(r):
    props = {}
    for _ in range(r.u32()):
        typ = r.u32(); name = r.str(); size = r.u32()
        raw = r.d[r.o:r.o+size]; r.o += size
        props[name] = struct.unpack(">i", raw)[0] if typ == 1 else struct.unpack(">f", raw)[0] if typ == 2 else raw
    return props

def skip_camera(r):
    """A camera attachment (GFD type 5): matrix (4 x 4), near, far, field of view, aspect, one more float. Measured: F053_010's
    Camera02 is 84 bytes, then the node's tail."""
    r.f(21)

def skip_light(r):
    """A light attachment (GFD type 6): flags, kind, three colours (vec4), five floats. Measured over every Palace room model: all 58
    lights that parse are flags 3, kind 2 or 3. Any other raises: action_hits then reads the tree from a group inside it."""
    flags = r.u32(); kind = r.u32()
    if flags != 3 or kind not in (2, 3): raise ValueError("light flags %d kind %d at %X" % (flags, kind, r.o))
    r.f(12 + 5)

def read_node(r, parent, out, depth=0, path=""):
    name = r.str(); t = r.f(3); q = r.f(4); sc = r.f(3)
    world = mul(parent, qmat(q, t, sc))
    node = {"name": name, "path": path + "/" + name, "meshes": [], "props": {}}
    for _ in range(r.u32()):
        typ = r.u32()
        if typ == 4:
            v, tr, mat = read_mesh(r)
            node["meshes"].append(([xf(world, p) for p in v], tr, mat))
        elif typ == 5: skip_camera(r)
        elif typ == 6: skip_light(r)
        else:
            raise ValueError("attachment type %d at %X in %s (only meshes, cameras and lights handled)" % (typ, r.o, name))
    if r.u8(): node["props"] = read_props(r)
    r.f(1)
    out.append(node)
    for _ in range(r.u32()): read_node(r, world, out, depth+1, node["path"])

def find_collision_roots(d):
    """Offsets of nodes that carry `fldCollisObj` as their FIRST property and have no attachments
    (the collision root: `atari_root` in most fields, other names elsewhere). A node is
    name(u16 len, bytes, u32 hash) + TRS(40) + attachCount(u32) + hasProps(u8) + propCount(u32) + props."""
    key = struct.pack(">H", 12) + b"fldCollisObj"; roots = []; p = d.find(key)
    while p >= 0:
        rec = p - 4                                      # property = type(u32) + name...
        for n in range(1, 65):
            s0 = rec - 4 - 1 - 4 - 40 - 4 - n - 2
            if s0 >= 0 and struct.unpack_from(">H", d, s0)[0] == n and d[rec-5] == 1                and struct.unpack_from(">I", d, rec-9)[0] == 0                and all(32 <= c < 127 for c in d[s0+2:s0+2+n]):
                roots.append(s0); break
        p = d.find(key, p + 1)
    return roots

def find_mesh_node_before(d, p, limit=4_000_000):
    """The property sits on a node that OWNS a mesh (F001_001 style): walk back to a plausible
    node header (printable name, attachCount 1..8, first attachment type 4) whose forward parse
    runs past the property."""
    for s0 in range(p - 60, max(0, p - limit), -1):
        n = (d[s0] << 8) | d[s0+1]
        if not 1 <= n <= 64: continue
        a = s0 + 2 + n + 4 + 40
        if a + 8 > p or d[a:a+3] != b"\x00\x00\x00" or not 1 <= d[a+3] <= 8 or d[a+4:a+8] != b"\x00\x00\x00\x04": continue
        if not all(32 <= c < 127 for c in d[s0+2:s0+2+n]): continue
        try:
            r = R(d, s0); nodes = []; read_node(r, IDENT, nodes)
            if r.o > p and nodes[0]["props"].get("fldCollisObj") is not None: return s0
        except Exception: pass
    return -1

def load(path):
    """Every node subtree marked fldCollisObj. NOTE: a mesh-owning node found by walk-back is
    parsed with an IDENTITY parent transform (its ancestors are not read) - check the result
    against a known player position before trusting such a field."""
    d = open(path, "rb").read()
    key = struct.pack(">H", 12) + b"fldCollisObj"
    nodes, spans = [], []
    for s0 in find_collision_roots(d):
        if any(a <= s0 < b for a, b in spans): continue
        r = R(d, s0); read_node(r, IDENT, nodes); spans.append((s0, r.o))
    p = d.find(key)
    while p >= 0:
        if not any(a <= p < b for a, b in spans):
            s0 = find_mesh_node_before(d, p)
            if s0 >= 0:
                r = R(d, s0); read_node(r, IDENT, nodes); spans.append((s0, r.o))
        p = d.find(key, p + 1)
    if not nodes: raise SystemExit("no fldCollisObj node parsed in %s" % path)
    return nodes

def inside(p, a, b, c):
    def s(u, v, w): return (u[0]-w[0])*(v[1]-w[1]) - (v[0]-w[0])*(u[1]-w[1])
    d1, d2, d3 = s(p, a, b), s(p, b, c), s(p, c, a)
    return not ((d1 < 0 or d2 < 0 or d3 < 0) and (d1 > 0 or d2 > 0 or d3 > 0))

if __name__ == "__main__":
    nodes = load(sys.argv[1])
    for n in nodes:
        for v, tr, mat in n["meshes"]:
            xs = [p[0] for p in v]; ys = [p[1] for p in v]; zs = [p[2] for p in v]
            print("%-40s verts %5d tris %5d mat %-12s x[%.0f..%.0f] y[%.0f..%.0f] z[%.0f..%.0f] %s" %
                  (n["path"], len(v), len(tr), mat, min(xs), max(xs), min(ys), max(ys), min(zs), max(zs), n["props"] or ""))
        if not n["meshes"]: print("%-40s (no mesh) %s" % (n["path"], n["props"] or ""))
    args = sys.argv[2:]
    if "--test" in args:
        for s in args[args.index("--test")+1:]:
            if s.startswith("--"): break
            x, z = map(float, s.split(","))
            hits = []
            for n in nodes:
                for v, tr, mat in n["meshes"]:
                    for a, b, c in tr:
                        A, B, C = v[a], v[b], v[c]
                        if inside((x, z), (A[0], A[2]), (B[0], B[2]), (C[0], C[2])):
                            ny = abs((B[2]-A[2])*(C[0]-A[0]) - (B[0]-A[0])*(C[2]-A[2]))
                            hits.append("%s y~%.0f %s" % (n["name"], (A[1]+B[1]+C[1])/3, "FLAT" if ny > 1 else "vertical"))
            print("(%g, %g):" % (x, z), hits[:8] or "NO TRIANGLE ABOVE/BELOW")
    if "--obj" in args:
        with open(args[args.index("--obj")+1], "w") as f:
            base = 1
            for n in nodes:
                for v, tr, mat in n["meshes"]:
                    f.write("o %s\n" % n["name"])
                    for p in v: f.write("v %f %f %f\n" % p)
                    for a, b, c in tr: f.write("f %d %d %d\n" % (a+base, b+base, c+base))
                    base += len(v)
