#!/usr/bin/env python3
"""FIXED PARTS OF A PALACE ROOM in the walk map (2026-11-13; the stick walk's sweep: 151_11's Wooden Box walk stood on the Throne Room's STAGE,
y 101, and stopped - the walk map had floor at y 0 through it, and the rail went through it).

A room LAYS OUT models (fldLayoutOfModel). The static walk map holds the room's own collision and the field's placed objects (FBN block 18);
the moving collision (movable.bin) holds the ANIMATED ones in the pose the game plays. A laid-out model with collision of its own, NO animations
and not a door is neither: m051_113_stage, 9.8 x 9.8 m, steps up to 3.24 m. It is fixed - unless a script switches it (a laid-out model's
collision can be turned off by FLD_OBJ_MODEL_COLLIS, which is why the moving collision never adds a laid-out pose up front). So a model is
written only when NO script of its field (FIELD\\INIT\\FINI_mmm_nnn.BF, SCRIPT\\FIELD\\FSCR0mmm_nnn_*.BF; EN and BASE) names its id, whole
(room key x 1600 + resId) or bare, in FLD_OBJ_CNV_RESHND - decompiled with tools\\BfDecompiler.

  python fixed_layouts.py --survey                 every candidate and its verdict
  python fixed_layouts.py --write <fixed_layouts.txt>   "F151_011 40 51 113 m051_113_stage" per fixed model (build_dungeon_navmesh.py adds them)"""
import contextlib, glob, io, os, re, shutil, struct, subprocess, sys, tempfile
import gfs_collision as g
import dungeon_map as dm
import action_hits as ah
import movable_collision as mc

HERE = os.path.dirname(os.path.abspath(__file__))
DECOMPILER = glob.glob(os.path.join(HERE, "BfDecompiler", "bin", "Release", "*", "BfDecompiler.exe"))
SCRIPT_DIRS = [os.path.join(dm.EXTRACT, "..", lang, sub) for lang in ("EN", "BASE") for sub in (os.path.join("FIELD", "INIT"), os.path.join("SCRIPT", "FIELD"))]
LIST = os.path.join(HERE, "..", "..", "p5r.accessibility", "navmesh", "fixed_layouts.txt")


def laid_out_tris(major, minor):
    """A model's collision as laid out (no animation), in the model's space - model_poses' pose -1, also for a model with no animations."""
    p = os.path.join(mc.OBJECTS, "M%03d_%03d.GMD" % (major, minor))
    if not os.path.exists(p): return []
    d = open(p, "rb").read()
    if b"fldCollisObj" not in d: return []
    try: root = mc.scene_root(d)
    except ValueError: root = None
    if root is None or not any(n["collis"] for n in mc.walk_nodes(root)):
        kids = []
        for s0 in g.find_collision_roots(d) or []:
            try: kids.append(mc.read_tree(g.R(d, s0), collis=True))
            except Exception: pass
        if not kids: return []
        root = {"name": "RootNode", "t": (0.0, 0.0, 0.0), "q": (0.0, 0.0, 0.0, 1.0), "s": (1.0, 1.0, 1.0), "meshes": [], "props": {},
                "kids": kids, "collis": False}
    return mc.pose_tris(root, {})


def animated(major, minor):
    """True when the model has animations (movable_collision's, read or not): the moving collision's business, not this tool's."""
    p = os.path.join(mc.OBJECTS, "M%03d_%03d.GMD" % (major, minor))
    if not os.path.exists(p): return False
    return mc.ANIM_CHUNK in mc.chunks(open(p, "rb").read())


def placed(r, m, step, tris):
    """field_moving's placement, line for line."""
    ft = []
    for t in tris:
        corners = [g.xf(m, t[k * 3:k * 3 + 3]) for k in range(3)]
        if r["model"] in dm.TURNED: corners = [(x, z, -y) for x, y, z in corners]
        ft.append(tuple(c for p in corners for c in p))
    return dm.place(ft, r["gx"], r["gy"], r["turns"], 1, step)


def candidates(map_name):
    """[(id, (model major, minor), node name)] - laid out, collision of its own, no animations, not a door."""
    rooms, step = dm.read_map(os.path.join(dm.EXTRACT, "FIELD", "MAP", map_name + ".MAP"))
    out = []
    for r in rooms:
        for name, (mj, mn), m, res_id in mc.layout_matrices(r["model"]):
            if mj is None or res_id is None or ah.is_door_layout(name, (mj, mn)) or animated(mj, mn): continue
            if not laid_out_tris(mj, mn): continue
            out.append((r.get("k", 0) * 1600 + res_id, (mj, mn), name))
    return out


_scripts = {}


def script_text(map_name):
    """Every script of the field, decompiled, as one text."""
    if map_name not in _scripts:
        stem = map_name[1:]                                   # 151_011
        files = []
        for d in SCRIPT_DIRS:
            files += glob.glob(os.path.join(d, "FINI_%s.BF" % stem)) + glob.glob(os.path.join(d, "FSCR0%s_*.BF" % stem))
        text = []
        work = tempfile.mkdtemp(prefix="fixed_layouts_")
        try:
            for f in sorted(set(os.path.normcase(os.path.abspath(x)) for x in files)):
                dst = os.path.join(work, os.path.basename(f))
                shutil.copy(f, dst)
                subprocess.run([DECOMPILER[0], dst, dst + ".flow"], capture_output=True)
                if os.path.exists(dst + ".flow"): text.append(open(dst + ".flow", encoding="utf-8", errors="replace").read())
        finally:
            shutil.rmtree(work, ignore_errors=True)
        _scripts[map_name] = ("\n".join(text), len(files))
    return _scripts[map_name]


def named_by_script(map_name, rid):
    text, _ = script_text(map_name)
    return any(re.search(r"CNV_RESHND\(\s*%d\s*\)" % i, text) for i in {rid, rid % 1600})


def fixed(map_name):
    return [(rid, mid, name) for rid, mid, name in candidates(map_name) if not named_by_script(map_name, rid)]


_listed = None


def fixed_tris(map_name):
    """The listed fixed models of one field (navmesh\\fixed_layouts.txt), placed in field coordinates - for build_dungeon_navmesh.py."""
    global _listed
    if _listed is None:
        _listed = {}
        if os.path.exists(LIST):
            for line in open(LIST, encoding="utf-8"):
                p = line.split()
                if len(p) >= 4 and not line.startswith("#"): _listed.setdefault("D" + p[0][1:], set()).add(int(p[1]))
    want = _listed.get(map_name)
    if not want: return []
    rooms, step = dm.read_map(os.path.join(dm.EXTRACT, "FIELD", "MAP", map_name + ".MAP"))
    tris = []
    for r in rooms:
        for name, (mj, mn), m, res_id in mc.layout_matrices(r["model"]):
            if mj is None or res_id is None or r.get("k", 0) * 1600 + res_id not in want: continue
            tris += placed(r, m, step, laid_out_tris(mj, mn))
    return tris


def main():
    a = sys.argv[1:]
    maps = sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP")))
    if a[:1] in (["--survey"], ["--write"]):
        if not DECOMPILER: sys.exit("BfDecompiler not built (database\\tools\\BfDecompiler)")
        lines = []
        for mp in maps:
            mn = os.path.basename(mp)[:8]
            for rid, (mj, mi), name in candidates(mn):
                scripted = named_by_script(mn, rid)
                if a[0] == "--survey":
                    print("%s %-28s id %5d model %d_%03d: %s (%d scripts read)" % (mn, name, rid, mj, mi, "NAMED by a script - left out" if scripted else "fixed", script_text(mn)[1]))
                if not scripted: lines.append("F%s %d %d %d %s" % (mn[1:], rid, mj, mi, name))
        if a[0] == "--write":
            with open(a[1], "w", newline="\n") as f:
                f.write("# fixed parts of Palace rooms the static walk map adds (tools\\fixed_layouts.py; build_dungeon_navmesh.py)\n")
                f.write("\n".join(lines) + "\n")
            print("%d fixed models -> %s" % (len(lines), a[1]))
    else:
        print(__doc__)


if __name__ == "__main__":
    main()
