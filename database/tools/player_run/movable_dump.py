"""movable.bin: each model of a field, each pose's box. Usage: movable_dump.py 151 2 [path]; with a third '-' arg, a summary of every pose the fields have over how many triangles."""
import struct
import sys

path = sys.argv[3] if len(sys.argv) > 3 else r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\p5r.accessibility\navmesh\movable.bin"
d = open(path, "rb").read()
assert d[:4] == b"P5MV"
n = struct.unpack_from("<I", d, 4)[0]
o = 8
want = (int(sys.argv[1]), int(sys.argv[2]))
for _ in range(n):
    ma, mi, res, mma, mmi, poses = struct.unpack_from("<6H", d, o)
    o += 12
    out = []
    for _ in range(poses):
        anim, tris = struct.unpack_from("<iI", d, o)
        o += 8
        v = struct.unpack_from(f"<{tris * 9}f", d, o)
        o += tris * 36
        if tris:
            xs, ys, zs = v[0::3], v[1::3], v[2::3]
            out.append(f"   pose {anim}: {tris} tris x {min(xs):.0f}..{max(xs):.0f} y {min(ys):.0f}..{max(ys):.0f} z {min(zs):.0f}..{max(zs):.0f}")
        else:
            out.append(f"   pose {anim}: none")
    if (ma, mi) == want:
        print(f"res {res} model {mma}_{mmi}")
        print("\n".join(out))
