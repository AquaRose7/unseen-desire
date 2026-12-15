#!/usr/bin/env python3
"""NAMED OBJECTS of the Palaces — sofas, chairs, desks, pillars, statues, stairs … (Haru, 2026-09-28: "the maps has objects
e.g. chairs sofa … next to object it'll say sofa"). RE_FINDINGS §64f.

Two sources, both the developers' own names:
  1. the ROOM MODELS a Palace field is assembled from (FIELD\\MAP\\Dmmm_nnn.MAP -> MODEL\\FIELD_TEX\\Fmmm_nnn_0.GFS): mesh
     nodes named sofa01, chair_B15, desk02, f040_005_piller, SpiralStair, kaidan … — found by name, each node's subtree parsed
     (meshes only) with the empty group nodes above it composed (action_hits.parent_header); ONE node often holds several
     copies (sofa01 = a row of sofas 13 m long): the vertices are split into clusters 50 cm apart, one object each.
  2. the field's PLACED OBJECTS (FBN block 18): the model's own node names (M051_250 = "sofa"); loot objects (serch_*) are the
     Treasures list's, left out.
Kept: an object at body height beside open floor of the field's walk map (navmesh\\F1mm_nnn.tri): its height range meets
[floor - 50, floor + 200] with floor found within 1.5 m. Names are the developers' words translated (NAMES); walls, floors,
lights, signs, railings, collision and camera nodes never count (EXCLUDE).

  python palace_objects.py F151_014            one field: every object kept (and why others were dropped, with -v)
  python palace_objects.py --write <file>      every Palace field -> "F151_014 Sofa x0 x1 y0 y1 z0 z1" (world bounds, cm)
  python palace_objects.py --stats             names and counts over every Palace
  python palace_objects.py --world-stats       the same over the REAL WORLD's fields (2026-10-18; --write writes both)

The REAL WORLD (2026-10-18, Haru's list "objects by name in town"): its field model IS the field (Fmmm_nnn_0.GFS, world
coordinates; F005_001 stood up as build_navmesh.TURNED), named by the same NAMES from (1) its mesh nodes and (2) its
"layout of model" nodes (layout_models.py: m003_065_isu = a Leblanc chair) — the always-shown ones, at their node's
position. Kept by the same floor test. Left out in the real world: pillars (the streets' poles and railings: 3,909
pieces) and trees (the avenues) — said every few steps they would drown the street labels."""
import collections, glob, math, os, re, struct, sys
import gfs_collision as g
import dungeon_map as dm
import action_hits as ah

MODELS = r"D:\P5R_Extracted\BASE\MODEL\FIELD_TEX"
OBJ_MODELS = os.path.join(MODELS, "OBJECT")
DATA = r"D:\P5R_Extracted\BASE\FIELD\DATA"
NAV = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh")

# the developers' words -> what is said; the FIRST pattern that matches a node's name wins
NAMES = [
    (r"sofa|couch", "Sofa"), (r"book_?shelf|hondana|bookcase", "Bookshelf"), (r"shelf|(^|_)tana", "Shelf"),
    (r"desk|tukue|tsukue", "Desk"), (r"roulette", "Roulette Table"), (r"cardgame|card_table", "Card Table"),
    (r"(^|_)dice", "Dice Table"), (r"slot_?machine|(^|_)slot(_|$)", "Slot Machine"), (r"table", "Table"),
    (r"chair|(^|_)isu(_|$)|stool", "Chair"), (r"(^|_)bench", "Bench"), (r"(^|_)bed(_|$)", "Bed"),
    (r"pill?[ae]rs?|pllr|hashira", "Pillar"), (r"statu|(^|_)zou(_|$)|sculpt|(^|_)bust(_|$)", "Statue"),
    (r"stair|kaidan", "Stairs"), (r"elevator", "Elevator"), (r"barrel|(^|_)taru(_|$)", "Barrel"),
    (r"coffin|hitsugi|sarcoph", "Coffin"), (r"counter", "Counter"), (r"monitor|(^|_)tv(_|$)", "Monitor"),
    (r"machine", "Machine"), (r"(^|_)cage", "Cage"), (r"clock", "Clock"), (r"mirror", "Mirror"), (r"piano", "Piano"),
    (r"throne|gyokuza", "Throne"), (r"fountain|funsui", "Fountain"), (r"(^|_)tree", "Tree"), (r"planter|(^|_)plant", "Plant"),
    (r"truck", "Truck"), (r"(^|_)car(_|$)", "Car"), (r"(^|_)cart(_|$)", "Cart"), (r"(^|_)tank", "Tank"), (r"altar", "Altar"),
    (r"armor|yoroi|knight", "Armor"), (r"sword|weapon|wepon", "Weapons"),
]
EXCLUDE = re.compile(r"atari|hit|shadow|light|lamp|glow|wall|floor|ceiling|tenzyo|yuka|rail|tesuri|gate|frame|carpet|dummy|dm_|"
                     r"camera|target|effect|sign|poster|board|fence|saku|glass|crack|trap|reflect|picture|painted|(^|_)pic|\.dds|\.tga")
NAME_RX = [(re.compile(p), n) for p, n in NAMES]
TALL = {"Stairs", "Pillar", "Statue", "Tree", "Elevator", "Fountain", "Throne", "Bookshelf", "Shelf", "Armor", "Cage", "Tank", "Truck", "Machine"}


def name_of(node_name):
    n = node_name.lower()
    if EXCLUDE.search(n): return None
    for rx, say in NAME_RX:
        if rx.search(n): return say
    return None


def clusters(verts, cell=25.0, gap=2):
    """Split a node's vertices into the separate objects it draws (XZ grid, cells within `gap` of each other join)."""
    grid = collections.defaultdict(list)
    for v in verts: grid[(int(v[0] // cell), int(v[2] // cell))].append(v)
    seen, out = set(), []
    for start in grid:
        if start in seen: continue
        stack, comp = [start], []
        seen.add(start)
        while stack:
            c = stack.pop(); comp += grid[c]
            for dx in range(-gap, gap + 1):
                for dz in range(-gap, gap + 1):
                    k = (c[0] + dx, c[1] + dz)
                    if k in grid and k not in seen: seen.add(k); stack.append(k)
        out.append(comp)
    return out


_model_cache = {}
def model_objects(model):
    """[(name, [cluster vertex lists])] of one room model, in its own coordinates."""
    if model in _model_cache: return _model_cache[model]
    path = os.path.join(MODELS, model + "_0.GFS")
    out = []
    if os.path.exists(path):
        d = open(path, "rb").read()
        spans = []
        for m in re.finditer(rb"\x00([\x03-\x30])([a-zA-Z][a-zA-Z0-9_\-\.]{2,47})", d):
            n = m.group(1)[0]
            if len(m.group(2)) < n: continue
            node_name = m.group(2)[:n].decode("latin1")
            say = name_of(node_name)
            if not say: continue
            s0 = m.start()
            if any(a <= s0 < b for a, b in spans): continue          # inside an object already read
            try:
                r = g.R(d, s0); nodes = []; g.read_node(r, g.IDENT, nodes)
            except Exception:
                continue
            spans.append((s0, r.o))
            top, chain = s0, []
            while (hh := ah.parent_header(d, top)) >= 0: chain.append(hh); top = hh
            M = g.IDENT
            for hh in reversed(chain):
                rr = g.R(d, hh); rr.str(); gt = rr.f(3); gq = rr.f(4); gs = rr.f(3)
                M = g.mul(M, g.qmat(gq, gt, gs))
            verts = [g.xf(M, p) for nd in nodes for mesh in nd["meshes"] for p in mesh[0]]
            if verts: out.append((say, clusters(verts)))
    _model_cache[model] = out
    return out


_obj_cache = {}
def object_name(major, minor):
    """A placed object model's name from its own node names (MODEL\\FIELD_TEX\\OBJECT\\Mmmm_nnn.GMD); None = not a named
    object, or loot (serch_* nodes: the Treasures list's)."""
    k = (major, minor)
    if k in _obj_cache: return _obj_cache[k]
    p = os.path.join(OBJ_MODELS, "M%03d_%03d.GMD" % k); say = None
    if os.path.exists(p):
        d = open(p, "rb").read()
        names = [m.group(2)[:m.group(1)[0]].decode("latin1") for m in re.finditer(rb"\x00([\x03-\x30])([a-zA-Z][a-zA-Z0-9_\-\.]{2,47})", d)
                 if len(m.group(2)) >= m.group(1)[0]]
        if not any("serch" in n.lower() for n in names):
            for n in names:
                if (say := name_of(n)): break
    _obj_cache[k] = say
    return say


def fbn_block18(path):
    d = open(path, "rb").read(); o = 0; out = []
    while o + 16 <= len(d):
        t, v, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d): break
        if t == 18 and lo:
            n = struct.unpack_from(">i", d, o + 16)[0]
            for i in range(n):
                e = o + 32 + i * 44
                if e + 44 > o + size: break
                out.append((struct.unpack_from(">3f", d, e + 8), struct.unpack_from(">HH", d, e + 36)))
        o += size
    return out


class Floor:
    """The walk map's flat floor, bucketed per 1 m cell: the heights of floor within reach of a spot."""
    def __init__(self, tri_path):
        self.cells = collections.defaultdict(list)
        d = open(tri_path, "rb").read(); n = struct.unpack_from("<I", d, 4)[0]
        for i in range(n):
            ax, ay, az, bx, by, bz, cx, cy, cz = struct.unpack_from("<9f", d, 8 + 36 * i)
            nx = (by - ay) * (cz - az) - (bz - az) * (cy - ay); ny = (bz - az) * (cx - ax) - (bx - ax) * (cz - az)
            nz = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax); L = math.sqrt(nx * nx + ny * ny + nz * nz)
            if L < 1e-3 or abs(ny) < 0.7 * L: continue
            y = (ay + by + cy) / 3
            for gx in range(int(min(ax, bx, cx) // 100), int(max(ax, bx, cx) // 100) + 1):
                for gz in range(int(min(az, bz, cz) // 100), int(max(az, bz, cz) // 100) + 1):
                    self.cells[(gx, gz)].append(y)
    def near(self, x0, x1, z0, z1, reach=150):
        ys = set()
        for gx in range(int((x0 - reach) // 100), int((x1 + reach) // 100) + 1):
            for gz in range(int((z0 - reach) // 100), int((z1 + reach) // 100) + 1):
                ys.update(round(y) for y in self.cells.get((gx, gz), ()))
        return ys


def field_objects(map_name, verbose=False):
    """[(name, x0, x1, y0, y1, z0, z1)] of one Palace field in world units."""
    stem = "F" + map_name[1:]
    tri = os.path.join(NAV, stem + ".tri")
    if not os.path.exists(tri): return []
    floor = Floor(tri)
    rooms, step = dm.read_map(os.path.join(dm.EXTRACT, "FIELD", "MAP", map_name + ".MAP"))
    def put(p, r):
        x, y, z = p
        if r["model"] in dm.TURNED: x, y, z = x, z, -y
        return tuple(dm.place([(x, y, z, 0, 0, 0, 0, 0, 0)], r["gx"], r["gy"], r["turns"], 1, step)[0][:3])
    cands = []
    for r in rooms:
        for say, comps in model_objects(r["model"]):
            for comp in comps:
                w = [put(v, r) for v in comp]
                cands.append((say, min(p[0] for p in w), max(p[0] for p in w), min(p[1] for p in w), max(p[1] for p in w),
                              min(p[2] for p in w), max(p[2] for p in w), r["model"]))
    for fbn in glob.glob(os.path.join(DATA, stem + "_*.FBN"))[:1]:
        for (x, y, z), (mj, mn) in fbn_block18(fbn):
            say = object_name(mj, mn)
            if say:
                pts = [p for t in ah_object_tris(mj, mn) for p in t] if say else []
                half = 60.0
                cands.append((say, x - half, x + half, y, y + 100, z - half, z + half, "M%03d_%03d" % (mj, mn)))
    # parts of ONE object (a counter's legs, a statue's plinth) drawn as separate clusters: same name, bounds within 60 cm
    merged = True
    while merged:
        merged = False
        for i in range(len(cands)):
            for j in range(i + 1, len(cands)):
                a, b = cands[i], cands[j]
                if a[0] != b[0]: continue
                if a[1] - 60 <= b[2] and b[1] - 60 <= a[2] and a[5] - 60 <= b[6] and b[5] - 60 <= a[6] and a[3] - 60 <= b[4] and b[3] - 60 <= a[4]:
                    cands[i] = (a[0], min(a[1], b[1]), max(a[2], b[2]), min(a[3], b[3]), max(a[4], b[4]), min(a[5], b[5]), max(a[6], b[6]), a[7])
                    del cands[j]; merged = True; break
            if merged: break
    kept = []
    for c in cands:
        say, x0, x1, y0, y1, z0, z1, src = c
        if max(x1 - x0, z1 - z0) > 3000 or (x1 - x0) < 5 and (z1 - z0) < 5:
            if verbose: print("  drop size   ", c)
            continue
        if say not in TALL and y1 - y0 > 400:
            if verbose: print("  drop tall   ", c)
            continue
        ys = floor.near(x0, x1, z0, z1)
        if not any(y0 <= fy + 200 and y1 >= fy - 50 for fy in ys):
            if verbose: print("  drop height ", say, src, "y %d..%d" % (y0, y1), "floors", sorted(ys)[:6])
            continue
        kept.append((say, x0, x1, y0, y1, z0, z1))
    return kept


WORLD_SKIP = {"Pillar", "Tree"}
WORLD_TURNED = {"F005_001"}


def world_objects(stem, verbose=False):
    """[(name, x0, x1, y0, y1, z0, z1)] of one REAL-WORLD field (Fmmm_nnn, major < 50) in world units."""
    import layout_models as lm
    tri = os.path.join(NAV, stem + ".tri")
    if not os.path.exists(tri): return []
    floor = Floor(tri)
    turn = (lambda p: (p[0], p[2], -p[1])) if stem in WORLD_TURNED else (lambda p: p)
    cands = []
    for say, comps in model_objects(stem):
        if say in WORLD_SKIP: continue
        for comp in comps:
            w = [turn(v) for v in comp]
            cands.append([say, min(p[0] for p in w), max(p[0] for p in w), min(p[1] for p in w), max(p[1] for p in w),
                          min(p[2] for p in w), max(p[2] for p in w), stem])
    for name, mj, mn, M, cond in lm.layout_nodes(stem):
        say = name_of(name)
        if say == "Monitor" and re.search(r"(^|_)tv(_|$)", name.lower()): say = "TV"   # the real world says TV (Leblanc's)
        if not say or say in WORLD_SKIP: continue
        if cond and not all(v not in (0, b"\x00") for v in cond.values()): continue   # night / rain props
        x, y, z = turn(g.xf(M, (0, 0, 0)))
        half = 50.0
        cands.append([say, x - half, x + half, y, y + 100, z - half, z + half, "M%03d_%03d" % (mj, mn)])
    return keep(cands, floor, verbose)


def keep(cands, floor, verbose):
    """The merge (parts of one object) and the size / height / floor tests field_objects applies."""
    cands = [tuple(c) for c in cands]
    merged = True
    while merged:
        merged = False
        for i in range(len(cands)):
            for j in range(i + 1, len(cands)):
                a, b = cands[i], cands[j]
                if a[0] != b[0]: continue
                if a[1] - 60 <= b[2] and b[1] - 60 <= a[2] and a[5] - 60 <= b[6] and b[5] - 60 <= a[6] and a[3] - 60 <= b[4] and b[3] - 60 <= a[4]:
                    cands[i] = (a[0], min(a[1], b[1]), max(a[2], b[2]), min(a[3], b[3]), max(a[4], b[4]), min(a[5], b[5]), max(a[6], b[6]), a[7])
                    del cands[j]; merged = True; break
            if merged: break
    kept = []
    for c in cands:
        say, x0, x1, y0, y1, z0, z1, src = c
        if max(x1 - x0, z1 - z0) > 3000 or (x1 - x0) < 5 and (z1 - z0) < 5:
            if verbose: print("  drop size   ", c)
            continue
        if say not in TALL and y1 - y0 > 400:
            if verbose: print("  drop tall   ", c)
            continue
        ys = floor.near(x0, x1, z0, z1)
        if not any(y0 <= fy + 200 and y1 >= fy - 50 for fy in ys):
            if verbose: print("  drop height ", say, src, "y %d..%d" % (y0, y1), "floors", sorted(ys)[:6])
            continue
        kept.append((say, x0, x1, y0, y1, z0, z1))
    return kept


def world_fields():
    return sorted(os.path.basename(p)[:8] for p in glob.glob(os.path.join(MODELS, "F0[0-4]?_*_0.GFS"))
                  if os.path.exists(os.path.join(NAV, os.path.basename(p)[:8] + ".tri")))


def ah_object_tris(major, minor):
    return []   # sizes of placed objects: a fixed 1.2 m footprint (their collision is already in the walk map)


def palace_maps():
    return sorted(os.path.basename(p)[:-4] for p in glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[56]?_*.MAP")))


if __name__ == "__main__":
    a = sys.argv[1:]
    if a and a[0] == "--write":
        lines = []
        for mp in palace_maps():
            for say, x0, x1, y0, y1, z0, z1 in field_objects(mp):
                lines.append("F%s %s %.0f %.0f %.0f %.0f %.0f %.0f" % (mp[1:], say.replace(" ", "_"), x0, x1, y0, y1, z0, z1))
        for stem in world_fields():
            for say, x0, x1, y0, y1, z0, z1 in world_objects(stem):
                lines.append("%s %s %.0f %.0f %.0f %.0f %.0f %.0f" % (stem, say.replace(" ", "_"), x0, x1, y0, y1, z0, z1))
        open(a[1], "w", newline="\n").write("\n".join(lines) + "\n")
        print(len(lines), "objects written to", a[1])
    elif a and a[0] == "--world-stats":
        c = collections.Counter(); per = {}
        for stem in world_fields():
            objs = world_objects(stem); per[stem] = len(objs); c.update(o[0] for o in objs)
        for k, v in c.most_common(): print("%5d  %s" % (v, k))
        print("fields:", len(per), "with objects:", sum(1 for v in per.values() if v), "max per field:", max(per.items(), key=lambda kv: kv[1]))
    elif a and a[0] == "--stats":
        c = collections.Counter(); per = {}
        for mp in palace_maps():
            objs = field_objects(mp); per[mp] = len(objs); c.update(o[0] for o in objs)
        for k, v in c.most_common(): print("%5d  %s" % (v, k))
        print("fields:", len(per), "max per field:", max(per.items(), key=lambda kv: kv[1]))
    else:
        mp = "D" + a[0][1:] if a else "D151_014"
        objs = world_objects(a[0], verbose="-v" in a) if a and int(a[0][1:4]) < 50 else field_objects(mp, verbose="-v" in a)
        for o in objs:
            print("%-14s x %6.0f..%6.0f  y %5.0f..%5.0f  z %6.0f..%6.0f" % o)
