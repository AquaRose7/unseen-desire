#!/usr/bin/env python3
"""The PLACED MODELS of a real-world field (2026-10-18): the field model's "layout of model" nodes (m003_065_isu = Leblanc's
chairs, m003_026_icebox, m003_034_tv, m001_131karaoke …) — the overworld's furniture, the way FBN block 18 is the Palaces'.
Each node carries user properties fldLayoutOfModel_major / _minor / _resId (the object model, MODEL\\FIELD_TEX\\OBJECT\\
Mmmm_nnn.GMD, whose `atari` meshes are its collision) and fldLayoutOfModel_if_* (the times and weathers it shows in).
A node is found by its property, its header by walking back from it (as action_hits / palace_objects do), its world
transform by composing its parents' headers.

  python layout_models.py F003_002 [-v]      one field: every layout node — name, model, position, conditions
  (imported by build_navmesh.py / palace_objects.py)"""
import os, re, struct, sys
import gfs_collision as g
import action_hits as ah

MODELS = r"D:\P5R_Extracted\BASE\MODEL\FIELD_TEX"
KEY = b"fldLayoutOfModel_major"


def node_header_before(d, p):
    """The header of the node whose properties contain the one at p: name(u16 len, bytes, u32 hash) + TRS(40) +
    attachCount(u32) + hasProps(u8) + propCount(u32) — the first plausible one walking back."""
    for back in range(p - 4, max(0, p - 6000), -1):
        n = struct.unpack_from(">H", d, back)[0] if back + 2 <= len(d) else 0
        if not 3 <= n <= 64: continue
        name = d[back + 2: back + 2 + n]
        if not all(32 <= c < 127 for c in name): continue
        a = back + 2 + n + 4 + 40
        if a + 9 > p: continue
        attach = struct.unpack_from(">I", d, a)[0]
        if attach != 0 or d[a + 4] != 1: continue
        count = struct.unpack_from(">I", d, a + 5)[0]
        if not 1 <= count <= 80: continue
        try:
            r = g.R(d, a + 5); props = g.read_props(r)
        except Exception:
            continue
        if "fldLayoutOfModel_major" in props:
            return back, name.decode("latin1"), props
    return -1, "", {}


def world_matrix(d, s0):
    """The node's world transform: its own TRS composed under every parent's (action_hits.parent_header)."""
    chain, top = [s0], s0
    while (hh := ah.parent_header(d, top)) >= 0: chain.append(hh); top = hh
    M = g.IDENT
    for hh in reversed(chain):
        r = g.R(d, hh); r.str(); t = r.f(3); q = r.f(4); sc = r.f(3)
        M = g.mul(M, g.qmat(q, t, sc))
    return M


def layout_nodes(stem):
    """[(name, major, minor, matrix, conditions {if_*: value})] of a field model Fmmm_nnn_0.GFS."""
    path = os.path.join(MODELS, stem + "_0.GFS")
    if not os.path.exists(path): return []
    d = open(path, "rb").read()
    out, seen = [], set()
    p = d.find(KEY)
    while p >= 0:
        s0, name, props = node_header_before(d, p)
        if s0 >= 0 and s0 not in seen:
            seen.add(s0)
            major, minor = props.get("fldLayoutOfModel_major"), props.get("fldLayoutOfModel_minor")
            if isinstance(major, int) and isinstance(minor, int):
                cond = {k[len("fldLayoutOfModel_"):]: v for k, v in props.items() if k.startswith("fldLayoutOfModel_if_")}
                out.append((name, major, minor, world_matrix(d, s0), cond))
        p = d.find(KEY, p + 1)
    return out


if __name__ == "__main__":
    stem = sys.argv[1] if len(sys.argv) > 1 else "F003_002"
    for name, major, minor, M, cond in layout_nodes(stem):
        pos = g.xf(M, (0, 0, 0))
        always = all(v not in (0, b"\x00") for v in cond.values()) if cond else True
        on = sorted(k for k, v in cond.items() if v not in (0, b"\x00"))
        print("%-28s M%03d_%03d  at (%6.0f, %5.0f, %6.0f)  %s" % (name, major, minor, *pos,
              "always" if always else ("only " + ",".join(on)) if "-v" in sys.argv else ("conditional (%d of %d)" % (len(on), len(cond)))))
