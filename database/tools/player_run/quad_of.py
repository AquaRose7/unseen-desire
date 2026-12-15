"""The mesh of one action node, in the model's coordinates: python quad_of.py F051_051 hit_down050"""
import os
import sys

sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools")
import action_hits as ah
import gfs_collision as g

model, wanted = sys.argv[1], sys.argv[2]
path = os.path.join(ah.MODELS, model + "_0.GFS")
d = open(path, "rb").read()
p = d.find(ah.KEY)
seen = set()
while p >= 0:
    s0 = ah.node_header_before(d, p)
    p = d.find(ah.KEY, p + 1)
    if s0 < 0 or s0 in seen:
        continue
    seen.add(s0)
    top, chain = s0, []
    while (h := ah.parent_header(d, top)) >= 0:
        chain.append(h)
        top = h
    for start in chain[::-1] + [s0]:
        r = g.R(d, start)
        nodes = []
        try:
            g.read_node(r, g.IDENT, nodes)
        except Exception:
            continue
        for n in nodes:
            if n["name"] == wanted and n["meshes"]:
                v = [q for mesh in n["meshes"] for q in mesh[0]]
                xs, ys, zs = [q[0] for q in v], [q[1] for q in v], [q[2] for q in v]
                print(n["name"], n["props"], "verts", len(v))
                print(f"x {min(xs):.1f} .. {max(xs):.1f}  y {min(ys):.1f} .. {max(ys):.1f}  z {min(zs):.1f} .. {max(zs):.1f}")
                print([tuple(round(c, 1) for c in q) for q in v][:8])
                sys.exit(0)
        break
