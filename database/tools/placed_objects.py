"""The PLACED OBJECTS of a field (FBN block 18) as collision triangles — chairs, tables, statues, chests — for the walk-map
builders: build_dungeon_navmesh.py (the Palaces, since 2026-09-28) and build_navmesh.py (the overworld, 2026-10-18).
West Building 1F's three armchairs stopped Joker 1.6 m before the walk map's wall (Haru: "I couldn't move closer than
1.5 meters to the wall"); the real world's cafés and classrooms are full of them."""
import contextlib, glob, io, os, struct
import gfs_collision as g

EXTRACT = r"D:\P5R_Extracted\BASE"
OBJECTS = os.path.join(EXTRACT, "MODEL", "FIELD_TEX", "OBJECT")
_object_tris = {}


def object_tris(major, minor):
    """The collision triangles of a placed object model, OBJECT\\Mmmm_nnn.GMD (its `atari` / fldCollisObj meshes), in
    the model's own coordinates; [] when it has none."""
    key = (major, minor)
    if key not in _object_tris:
        tris = []
        p = os.path.join(OBJECTS, "M%03d_%03d.GMD" % key)
        if os.path.exists(p):
            try:
                with contextlib.redirect_stdout(io.StringIO()): nodes = g.load(p)
                for n in nodes:
                    for verts, idx, _ in n["meshes"]:
                        tris += [verts[a] + verts[b] + verts[c] for a, b, c in idx]
            except (SystemExit, Exception):
                pass
        # FURNITURE-sized objects only (chairs, statues, chests, pillars): under 5 m across and over 20 cm tall. The big
        # ones are the puzzles' moving parts — M156_140 (a 10 m x 5 m barrier) cut routes in 3 fields, M162_123 is a thin
        # 6.5 m plate (a platform?) — and the game moves them; the walk map cannot know when.
        if tris:
            xs = [v for t in tris for v in t[0::3]]; ys = [v for t in tris for v in t[1::3]]; zs = [v for t in tris for v in t[2::3]]
            if max(max(xs) - min(xs), max(zs) - min(zs)) >= 500 or max(ys) - min(ys) <= 20: tris = []
        _object_tris[key] = tris
    return _object_tris[key]


def fbn_objects(fbn):
    """FBN block 18 = the field's PLACED OBJECTS, 44-byte entries: u32, u32, position (3 f32), rotation quaternion
    (x, y, z, w), u16 model major, u16 model minor, u16 object id (0xFAnn — the OBL / OBJECT_HIT ids), u16 (RE_FINDINGS
    §57f)."""
    d = open(fbn, "rb").read()
    o, out = 0, []
    while o + 16 <= len(d):
        t, v, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d): break
        if t == 18 and lo:
            n = struct.unpack_from(">i", d, o + 16)[0]
            for i in range(n):
                e = o + 32 + i * 44
                if e + 44 > o + size: break
                pos = struct.unpack_from(">3f", d, e + 8); q = struct.unpack_from(">4f", d, e + 20)
                major, minor = struct.unpack_from(">HH", d, e + 36)
                out.append((major, minor, pos, q))
        o += size
    return out


def fbn_objects_with_ids(fbn):
    """fbn_objects with each entry's u16 object id (+ 0x28): [(major, minor, position, quaternion, object id)]. The game's live door list
    names a door placed here by the id's 14 bits (155_11's 0xFA00 = 14848)."""
    d = open(fbn, "rb").read()
    o, out = 0, []
    while o + 16 <= len(d):
        t, v, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d): break
        if t == 18 and lo:
            n = struct.unpack_from(">i", d, o + 16)[0]
            for i in range(n):
                e = o + 32 + i * 44
                if e + 44 > o + size: break
                pos = struct.unpack_from(">3f", d, e + 8); q = struct.unpack_from(">4f", d, e + 20)
                major, minor, oid = struct.unpack_from(">HHH", d, e + 36)
                out.append((major, minor, pos, q, oid))
        o += size
    return out


def field_object_tris(major, minor):
    """Every placed object of a field (all its divisions; one placement counted once), as world triangles."""
    tris, placed = [], set()
    for fbn in sorted(glob.glob(os.path.join(EXTRACT, "FIELD", "DATA", "F%03d_%03d_*.FBN" % (major, minor)))):
        for om, on, pos, q in fbn_objects(fbn):
            if (om, on, pos) in placed: continue
            placed.add((om, on, pos))
            m = g.qmat(q, pos, (1, 1, 1))
            for t in object_tris(om, on):
                tris.append(g.xf(m, t[0:3]) + g.xf(m, t[3:6]) + g.xf(m, t[6:9]))
    return tris


# The real world's furniture is mostly IN the field model's collision already: of 1,170 "layout of model" nodes over the 164
# real-world field models (layout_models.py), 54 carry collision of their own and 18 of those show always and are not doors /
# events / distant views (vending machines, planters, a chair) — those are added (2026-10-18). Night / rain props and doors
# are left out: the walk map cannot know the hour, and a door's collision would close its doorway.
SKIP_LAYOUT = r"door|event|mission|enkei|window|rain|night"


def field_layout_tris(stem):
    """The always-shown placed models of a real-world field model (layout_models.layout_nodes) with furniture-sized
    collision, as world triangles."""
    import re
    import layout_models as lm
    tris = []
    for name, mj, mn, M, cond in lm.layout_nodes(stem):
        always = all(v not in (0, b"\x00") for v in cond.values()) if cond else True
        if not always or re.search(SKIP_LAYOUT, name, re.I): continue
        for t in object_tris(mj, mn):
            tris.append(g.xf(M, t[0:3]) + g.xf(M, t[3:6]) + g.xf(M, t[6:9]))
    return tris
