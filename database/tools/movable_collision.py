#!/usr/bin/env python3
"""MOVING COLLISION in the Palaces (RE_FINDINGS §82; plan database\\plans\\2026-10-19-moving-collision.md).

A Palace room model LAYS OUT other models (fldLayoutOfModel_major / _minor / _resId nodes — doors, torches, and COLLISION
models such as the Castle Gate's `m151_002atari`, resId 82 = model M151_002: the floor and walls of the raised right side).
A collision model with ANIMATIONS is moved by the field's script: FINI_151_001 plays the atari's animation 1 while the
shortcut is shut (it moves the floor 50 m north, so the climb onto it has nowhere to land) and animation 0 once it is open.
The static walk maps leave these models out. This tool writes, per Palace field, every such model with its collision
triangles in each POSE — the model as laid out (no animation), and the end of each of its animations — in field
coordinates; the mod adds the pose the game's model plays NOW (model + 0xA8 = its animation, -1 none).

  python movable_collision.py --model M151_002            (one model: its nodes, animations and the pose boxes)
  python movable_collision.py --field D151_001            (a field: each moving model, its poses' boxes)
  python movable_collision.py --write <movable.bin>       (every Palace field)

movable.bin (little-endian): "P5MV", u32 entries; entry = u16 field major, u16 minor, u16 resId, u16 model major,
u16 model minor, u16 pose count, then per pose: i32 animation (-1 = as laid out), u32 triangles, 9 f32 each."""
import contextlib, glob, io, math, os, struct, sys
import gfs_collision as g
import dungeon_map as dm
import action_hits as ah

OBJECTS = os.path.join(dm.EXTRACT, "MODEL", "FIELD_TEX", "OBJECT")
ANIM_CHUNK, SCENE_CHUNK = 0x000100FD, 0x00010003
RX90 = [[1, 0, 0, 0], [0, 0, -1, 0], [0, 1, 0, 0]]      # +90 deg about X: y' = -z, z' = y


def half(h):
    s, e, m = (h >> 15) & 1, (h >> 10) & 0x1F, h & 0x3FF
    v = (m / 1024.0) * 2 ** -14 if e == 0 else float("inf") if e == 31 else (1 + m / 1024.0) * 2 ** (e - 15)
    return -v if s else v


def chunks(d):
    o, out = 0x10, {}
    while o + 16 <= len(d):
        ver, typ, size, _ = struct.unpack_from(">IIII", d, o)
        if size < 16: break
        out[typ] = (o, size)
        o += size
    return out


# ── the model's node tree, LOCAL transforms kept (an animation replaces them) ─────────────────────────────────────
def read_tree(r, collis=False):
    name = r.str(); t = r.f(3); q = r.f(4); s = r.f(3)
    node = {"name": name, "t": t, "q": q, "s": s, "meshes": [], "props": {}, "kids": []}
    for _ in range(r.u32()):
        typ = r.u32()
        if typ == 9:   # a small attachment before a mesh: u32, u32, a name (the drawbridge M052_003's Box05, 2026-10-27)
            r.u32(); r.u32(); r.str(); continue
        if typ != 4: raise ValueError("attachment type %d at %X in %s" % (typ, r.o, name))
        v, tr, _ = g.read_mesh(r)
        node["meshes"].append((v, tr))
    if r.u8(): node["props"] = g.read_props(r)
    r.f(1)
    node["collis"] = collis or node["props"].get("fldCollisObj") is not None
    for _ in range(r.u32()): node["kids"].append(read_tree(r, node["collis"]))
    return node


def scene_root(d):
    """The scene's root node: of the node headers near the scene chunk's start, the one whose subtree parses furthest (inside
    the chunk) — the first that parsed at all was a leaf in the prison's drawbridge M052_003 ("bridge_base", 2026-10-27)."""
    o, size = chunks(d)[SCENE_CHUNK]
    best, best_end = None, -1
    for s0 in range(o + 16, min(o + 16 + 400, o + size)):
        n = (d[s0] << 8) | d[s0 + 1]
        if not 1 <= n <= 64 or not all(32 <= c < 127 for c in d[s0 + 2:s0 + 2 + n]): continue
        try:
            r = g.R(d, s0); root = read_tree(r)
            if r.o <= o + size and r.o > best_end: best, best_end = root, r.o
        except Exception: pass
    if best is None: raise ValueError("no scene root")
    return best


# ── animations: per animation, the END key of each node it moves ─────────────────────────────────────────────────
# key types (bytes per key; half = 2-byte floats, scaled by the layer's PositionScale / ScaleScale for types 26..31, whose
# two scale vectors follow the keys). CONFIRMED: 28 = P half3 + R half4 (M151_002, its pose measured live, §82); 1 PR
# (pos f3, rot q4) and 2 PRS (+ scale f3), whole floats. The other half types' sizes follow the same pattern and are used
# only to step over a layer of a node no collision hangs off — a pose that needs one is refused. Any other type: the
# model is skipped (left out of the walk map, as before). A misread steps out of line: the chunk's exact end catches it.
# 27 = P half3 + R half4 + S half3, 20 bytes (Okumura's robotic arm M156_063, its "rot_fall" node, 2026-11-24: two keys (0.9995 x3 · the layer's
# position (140, 300, -190.7)), (-0.7, 0, 0, 0.7), (0.9995 x3); then (1, 1, 1), the same turn, (1, 1, 1) - and the next controller starts right
# after the 24 bytes of base vectors. At 14 the reader fell out of line and every arm and crane of 156_7 / 156_9 stayed out of the walk map).
POSE_TYPES = {1: ("PR", 28), 2: ("PRS", 40), 28: ("PRh", 14), 27: ("PRSh", 20)}
STEP_TYPES = {3: 14, 4: 20, 5: 14, 6: 6, 7: 8, 8: 6, 26: 20, 29: 6, 30: 8, 31: 6}
# a MATERIAL controller's keys (controller kind 5) are other sizes: type 5 = 4 bytes (the drawbridge M052_003's Box05);
# kind 2, type 12 = 4 bytes (the Training Hall's bridge M052_044, its "search" material: the only size that reads the
# chunk to its exact end, 2026-10-27)
# kind 2, type 13 = 20 bytes (Kaneshiro's machine-room lift M154_023, its "wire" material: the only size of 4 - 28 that reads the chunk to
# its exact end, the night of 2026-11-11 — its collision nodes move by confirmed types 2 and 28)
# THE DOORS' MATERIALS (2026-11-13, door_leaves.py): kind 2, type 14 = 12 bytes (three floats, a colour: Kamoshida's door M051_100's "door_02B",
# 2 keys (0, 0.588, 1) / (0, 0.580, 1), then the animation's bounding box); type 20 = 20 bytes; type 29 = 4 bytes with NO base position / scale after
# it (the node types >= 26 carry those; M051_100's "door_02" material: the next controller starts right after its one 4-byte key). With these, 17
# door models more read their animation chunk to its exact end (door_survey), and every model that read before reads the same (poses_baseline).
# kind 4 (a LIGHT), type 3 = 12 bytes (a colour, three floats): Okumura's infrared release device M156_073's "Omni001" (51 keys) - at 12 its next controller
# "Omni002" starts exactly after it, at no other size of 4 - 42 (2026-11-24)
# kind 2 (a material), types 6 and 7 = 12 bytes, as its 14: M156_073's "replace_0_" (three layers 6 / 7 / 14, two keys each) - the only sizes that put
# its next controller "box" right after them
KIND_STEP = {(5, 5): 4, (2, 12): 4, (2, 13): 20, (2, 14): 12, (2, 20): 20, (2, 29): 4, (4, 3): 12, (2, 6): 12, (2, 7): 12}
NO_BASE = {(2, 29)}
# An animation whose flags carry 0x10000000 or 0x80000000 has data after its controllers that this reader does not know (Kaneshiro's vault
# rings M154_051 - 053: animation 1 = 0x50000001, the list falls out of line after it). PARTIAL_OK keeps the animations read up to there
# (their keys come before the unknown data) and stops; off by default, so a --write rebuild is unchanged (movable_add.py --partial).
UNKNOWN_EXTRA = 0x90000000
PARTIAL_OK = False
# RESYNC (movable_add.py --resync): past an animation's EMBEDDED EFFECT LIST (flags 0x10000000: GFD's EPL entries after its controllers - its node keys
# come before them and are read), the next animation is the header from which the REST of the pack parses to the chunk's end (and no other):
# Futaba's 155_3 puzzle floor M155_037 (5 animations, effects after 1 and 2, ~600 KB each) - animation 4, the one FINI_155_003 plays once BIT 7615
# is set, starts at 0x175F60. A gap with no such header fails the read. Off by default: a --write rebuild is unchanged.
RESYNC = False
RESYNC_FLAGS = 0x0D000000   # bits no animation header seen has
# 0x02000000: ONE FLOAT after the animation's bounding box - the arm M156_063's animations 8 - 10 carry 3.0, 5.0 and 10.0 there (its "10x speed",
# the one its console plays, FSCR0156_009_110), and the next animation starts right after it (2026-11-24)
SPEED_FLAG = 0x02000000


def _anim_end(d, r, end):
    """Step over one animation from r.o (the reader's own key rules); its position after, and whether an effect list followed its controllers."""
    flags = r.u32(); dur = r.f(1)[0]
    if flags & RESYNC_FLAGS or not 0 < dur < 1000: raise ValueError("no animation header")
    n = r.u32()
    if not 0 < n < 400: raise ValueError("no animation header")
    for _ in range(n):
        kind = r.u16(); r.u32(); target = r.str()
        if not target or not all(32 <= ord(c) < 127 for c in target): raise ValueError("no controller")
        for _ in range(r.u32()):
            ktype, kn = r.u32(), r.u32()
            if (kind, ktype) in KIND_STEP: ksize = KIND_STEP[(kind, ktype)]
            elif ktype in POSE_TYPES: ksize = POSE_TYPES[ktype][1]
            elif ktype in STEP_TYPES: ksize = STEP_TYPES[ktype]
            else: raise ValueError("key type %d" % ktype)
            if kn > 100000 or r.o + 4 * kn + kn * ksize > end: raise ValueError("keys")
            r.o += 4 * kn + kn * ksize
            if ktype >= 26 and (kind, ktype) not in NO_BASE: r.f(3); r.f(3)
    if flags & 0x10000000: return r.o, True
    if flags & 0x40000000: r.f(6)
    if flags & SPEED_FLAG: r.f(1)
    if flags & 0x80000000: r.f(1)
    return r.o, False


def _rest_parses(d, start, end, left):
    """From start, `left` animations step over to the chunk's end (an effect list's gap searched again the same way)."""
    r = g.R(d, start)
    for k in range(left):
        o, effects = _anim_end(d, r, end)
        if effects:
            return k < left - 1 and _resync(d, o, end, left - k - 1) is not None
    tail = d[r.o:end]
    if len(tail) <= 16 and not any(tail): return True
    # a SECOND list (a blend list, as read_anims steps over): its count, then animations of the same layout - the arm M156_063 ends with 4
    n = r.u32()
    if not 0 < n < 64: return False
    for _ in range(n):
        if _anim_end(d, r, end)[1]: return False
    tail = d[r.o:end]
    return len(tail) <= 16 and not any(tail)


def _resync(d, start, end, left):
    """The first offset past start where the remaining `left` animations parse to the chunk's end; None when there is none."""
    for s in range(start, end - 12):
        f = struct.unpack_from(">I", d, s)[0]
        # its low byte 0 - 3: Futaba's floor M155_037 has 0 / 1, Okumura's arm M156_063 3 (0x40000003, 0x50000003)
        if f & RESYNC_FLAGS or (f & 0xFF) > 3: continue
        try:
            if _rest_parses(d, s, end, left): return s
        except Exception: continue
    return None


_CHUNK_END = 0


def read_anims(d):
    global _CHUNK_END
    if ANIM_CHUNK not in chunks(d): return None
    o, size = chunks(d)[ANIM_CHUNK]
    _CHUNK_END = o + size
    r = g.R(d, o + 16)
    r.u32()                      # pack flags
    anims, unconfirmed = read_anim_list(d, r)
    if getattr(r, "partial", False): return anims, unconfirmed
    # A SECOND list may follow (a blend list: count, then animations of the same layout — the prison's drawbridge M052_003,
    # 2026-10-27: "animation chunk read to F6DBA"): stepped over; the game's animation numbers are the first list's.
    tail = d[r.o:o + size]
    if len(tail) > 16 and any(tail):
        try: read_anim_list(d, r)
        except Exception: pass
    tail = d[r.o:o + size]                                      # the pack's trailing count(s): zero in every model seen
    if len(tail) > 16 or any(tail): raise ValueError("animation chunk read to %X, ends %X" % (r.o, o + size))
    return anims, unconfirmed


def read_anim_list(d, r):
    anims, unconfirmed = [], set()
    count = r.u32()
    for i in range(count):
        if PARTIAL_OK and anims and last_flags & UNKNOWN_EXTRA:
            r.partial = True                                    # the rest is past data this reader cannot step over
            return anims, unconfirmed
        flags = r.u32(); r.f(1)
        last_flags = flags
        pose = {}
        for _ in range(r.u32()):
            kind = r.u16(); r.u32(); target = r.str()
            for _ in range(r.u32()):
                ktype, kn = r.u32(), r.u32()
                if (kind, ktype) in KIND_STEP: form, ksize = None, KIND_STEP[(kind, ktype)]
                elif ktype in POSE_TYPES: form, ksize = POSE_TYPES[ktype]
                elif ktype in STEP_TYPES: form, ksize = None, STEP_TYPES[ktype]
                else: raise ValueError("key type %d (%s) at %X" % (ktype, target, r.o))
                r.o += 4 * kn                                   # the key times
                last = r.o + (kn - 1) * ksize
                r.o += kn * ksize
                ps = ss = (1.0, 1.0, 1.0)
                if ktype >= 26 and (kind, ktype) not in NO_BASE: ps, ss = r.f(3), r.f(3)
                if kind != 1: continue                          # only NODE controllers move collision
                if form is None: unconfirmed.add(target); continue
                kb, at = d[last:last + ksize], {}
                if form in ("PR", "PRS"):
                    v = struct.unpack(">%df" % (ksize // 4), kb)
                    at["t"], at["q"] = v[0:3], v[3:7]
                    if form == "PRS": at["s"] = v[7:10]
                else:
                    h = [half(x) for x in struct.unpack(">%dH" % (ksize // 2), kb)]
                    at["t"] = tuple(h[k] * ps[k] for k in range(3))
                    at["q"] = tuple(h[3:7])
                    if form == "PRSh": at["s"] = tuple(h[7 + k] * ss[k] for k in range(3))
                pose.setdefault(target, {}).update(at)
        if RESYNC and flags & 0x10000000 and _CHUNK_END:
            anims.append(pose)                                  # its node keys were read; the effect list after them is stepped over
            last_flags = 0
            if i == count - 1: r.o = _CHUNK_END; return anims, unconfirmed
            s = _resync(d, r.o, _CHUNK_END, count - i - 1)
            if s is None: raise ValueError("no animation after the effect list at %X" % r.o)
            r.o = s
            continue
        if flags & 0x40000000: r.f(6)                           # the animation's bounding box
        if flags & SPEED_FLAG: r.f(1)                           # and its one float (SPEED_FLAG)
        anims.append(pose)
    return anims, unconfirmed


def walk_nodes(n):
    yield n
    for k in n["kids"]: yield from walk_nodes(k)


def pose_tris(root, pose):
    """Collision triangles of the model with `pose` (node name -> t / q / s) replacing those nodes' own transforms."""
    out = []
    def walk(n, parent):
        a = pose.get(n["name"], {})
        m = g.mul(parent, g.qmat(a.get("q", n["q"]), a.get("t", n["t"]), a.get("s", n["s"])))
        if n["collis"]:
            for v, tr in n["meshes"]:
                w = [g.xf(m, p) for p in v]
                out.extend(w[i] + w[j] + w[k] for i, j, k in tr)
        for k in n["kids"]: walk(k, m)
    walk(root, g.IDENT)
    return out


def model_poses(major, minor):
    """[(animation or -1, triangles in the model's space)] for an animated collision model, or None."""
    p = os.path.join(OBJECTS, "M%03d_%03d.GMD" % (major, minor))
    if not os.path.exists(p): return None
    d = open(p, "rb").read()
    if b"fldCollisObj" not in d: return None
    got = read_anims(d)
    if not got or not got[0]: return None
    anims, unconfirmed = got
    try: root = scene_root(d)
    except ValueError: root = None
    if root is None or not any(n["collis"] for n in walk_nodes(root)):
        # the whole scene does not parse (a morph mesh outside the collision: the prison's drawbridge M052_003, 2026-10-27):
        # its collision subtrees alone, under an identity root — the scene root is the identity in every model seen
        kids = []
        starts = g.find_collision_roots(d)
        if not starts:
            # no collision ROOT: a mesh-owning node carries fldCollisObj (the vault ring M154_051's en_01_Atari, after a mesh the scene
            # read stops at), found by walking back from the property as gfs_collision.load does — identity ancestors, as above
            key, starts = struct.pack(">H", 12) + b"fldCollisObj", []
            p = d.find(key)
            while p >= 0:
                s0 = g.find_mesh_node_before(d, p)
                if s0 >= 0 and s0 not in starts: starts.append(s0)
                p = d.find(key, p + 1)
        for s0 in starts:
            try: kids.append(read_tree(g.R(d, s0), collis=True))
            except Exception: pass
        if not kids: return None
        root = {"name": "RootNode", "t": (0.0, 0.0, 0.0), "q": (0.0, 0.0, 0.0, 1.0), "s": (1.0, 1.0, 1.0), "meshes": [], "props": {},
                "kids": kids, "collis": False}
    moved = {n["name"] for n in walk_nodes(root) if n["collis"] or any(k["collis"] for k in walk_nodes(n))}
    if unconfirmed & moved: raise ValueError("a collision node moved by an unconfirmed key type: %s" % sorted(unconfirmed & moved))
    at = pose_nodes if NODES else pose_tris
    poses = [(-1, at(root, {}))] + [(i, at(root, a)) for i, a in enumerate(anims)]
    return poses if poses[0][1] else None


# NODES (tools\moving_nodes.py): model_poses gives, instead of the triangles, each COLLISION node's place in the pose - depth first, as the game
# keeps a laid-out model's nodes (its + 0x308 array, LayoutModels.ReadNodes: Madarame's 153_3 shutter M153_004 read live 2026-11-24, node 0
# atari_root, node 1 atari_grill raised 310.5 by its animation 2, node 2 atari_gate) - each as a degenerate triangle (the place three times), so
# field_moving places them exactly as it places the triangles.
NODES = False


def pose_nodes(root, pose):
    """[(x, y, z) * 3] per collision node (fldCollisObj and its subtree's nodes), depth first, with `pose` replacing those nodes' transforms."""
    out = []
    def walk(n, parent):
        a = pose.get(n["name"], {})
        m = g.mul(parent, g.qmat(a.get("q", n["q"]), a.get("t", n["t"]), a.get("s", n["s"])))
        if n["collis"]:
            p = (m[0][3], m[1][3], m[2][3])
            out.append(p + p + p)
        for k in n["kids"]: walk(k, m)
    walk(root, g.IDENT)
    return out


def layout_matrices(model):
    """[(node name, (major, minor), 3x4 matrix in the room model's space, resId)] — the layout node's placement as a matrix."""
    path = os.path.join(ah.MODELS, model + "_0.GFS")
    if not os.path.exists(path): return []
    d = open(path, "rb").read()
    out, groups, spans = [], None, {}
    for name, mid, t, _, res_id in ah.model_layouts(model):
        # find the node again for its rotation / scale (model_layouts kept its translation and facing)
        # the name as the reader decoded it (gfs_collision.R.str: latin-1, one char a byte): a Japanese name re-encoded as UTF-8 was never found, and every
        # model laid out under one was dropped - 154_1's pedestal "m054_030_入口", 153_6's security room door, 582 in all (2026-11-14)
        key = struct.pack(">H", len(name)) + name.encode("latin1")
        p = d.find(key)
        while p >= 0:
            r = g.R(d, p); nm = r.str(); nt = r.f(3); q = r.f(4); s = r.f(3)
            # THE INSTANCE = the layout node's matrix x Rx(+90): the node is authored Z-up (its own -90 deg X), and the
            # laid-out model brings its own (its root node's -90 deg X). Measured live at the Castle Gate (RE_FINDINGS
            # §82): the atari's floor node at (1525.78, 940, -7100.28) turned Rx(-90) = the model's own space (its layout
            # = Rx(-90) at the origin), and the torch m052_020_fire03 = its layout's yaw alone, its root yaw x Rx(-90).
            # The node's matrix is its own times EVERY group above it (translation AND rotation); a node no group holds keeps
            # model_layouts' translation, as before.
            # not in the TURNED rooms (Sae's casino): their own fix (dm.TURNED, field_moving) stands for the frame already
            chain = []
            if model not in dm.TURNED:
                if groups is None: groups = ah.group_headers(d)
                chain = ah.enclosing(d, p, groups, spans)
            if chain:
                m = g.mul(g.mul(ah.chain_matrix(d, chain), g.qmat(q, nt, s)), RX90)
            else:
                m = g.mul(g.qmat(q, t, s), RX90)
            out.append((name, mid, m, res_id)); break
    return out


# Laid-out MODELS whose collision lies on its side, as dungeon_map.TURNED's rooms do (authored Z-up, the -90 deg X turn on a node this reader does
# not read): 155_4's GimmicDummy04 / 06 (models 55_46, 55_49). Read flat, their pieces slid 19.5 m along z between poses; the game moves them 19.5 m
# UP (live, Haru's game 2026-11-14: part 10's node at (550, 0, -5150), part 12's at (2050, 650, -6950)) - turned, pose 0 lies in the pit
# (-1300 / -1350) and pose 2 is the floor Haru walked (0) and the walkway the Jumps stand on (600). Haru: "it's a normal corridor to move to the
# next area" - the walk map had a 27 x 20 m hole there.
TURNED_MODELS = {(55, 46), (55, 49)}


def field_moving(map_name):
    """[(resId, (model major, minor), [(animation, field triangles)])] for one Palace field (Dmmm_nnn)."""
    rooms, step = dm.read_map(os.path.join(dm.EXTRACT, "FIELD", "MAP", map_name + ".MAP"))
    res = []
    for r in rooms:
        for name, (mj, mn), m, res_id in layout_matrices(r["model"]):
            # doors: the locked-door code's (DoorStates, DoorModels), by NAME or by the door MODEL a node lays out: 154_11's "Dummy01" lays out the
            # door model 54_101 (resId 11), and its closed pose walled the doorway: "Card Reader, no walking route" until Haru opened it (2026-11-11)
            if mj is None or res_id is None or ah.is_door_layout(name, (mj, mn)): continue
            with contextlib.redirect_stdout(io.StringIO()):
                try: poses = model_poses(mj, mn)
                except Exception as e: print("  %s %s: %s" % (r["model"], name, e), file=sys.stderr); continue
            if not poses: continue
            placed = []
            for anim, tris in poses:
                ft = []
                for t in tris:
                    local = [t[k * 3:k * 3 + 3] for k in range(3)]
                    if (mj, mn) in TURNED_MODELS: local = [(x, z, -y) for x, y, z in local]
                    corners = [g.xf(m, p) for p in local]
                    if r["model"] in dm.TURNED: corners = [(x, z, -y) for x, y, z in corners]
                    ft.append(tuple(c for p in corners for c in p))
                placed.append((anim, dm.place(ft, r["gx"], r["gy"], r["turns"], 1, step)))
            res.append((r.get("k", 0) * 1600 + res_id, (mj, mn), name, placed))
    return res


def box(tris):
    xs = [t[i] for t in tris for i in (0, 3, 6)]; ys = [t[i] for t in tris for i in (1, 4, 7)]; zs = [t[i] for t in tris for i in (2, 5, 8)]
    return "x %6.0f..%6.0f  y %6.0f..%6.0f  z %7.0f..%7.0f" % (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs))


def main():
    a = sys.argv[1:]
    if a[:1] == ["--model"]:
        mj, mn = int(a[1][1:4]), int(a[1][5:8])
        for anim, tris in model_poses(mj, mn) or []: print("  pose %2d: %4d triangles  %s" % (anim, len(tris), box(tris)))
    elif a[:1] == ["--field"]:
        for res_id, mid, name, poses in field_moving(a[1]):
            print("%s resId %d model %d_%d" % (name, res_id, *mid))
            for anim, tris in poses: print("  pose %2d: %4d triangles  %s" % (anim, len(tris), box(tris)))
    elif a[:1] == ["--write"]:
        entries = []
        for mp in sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP"))):
            mn = os.path.basename(mp)[:8]
            for res_id, mid, name, poses in field_moving(mn):
                entries.append((int(mn[1:4]), int(mn[5:8]), res_id, mid, poses))
        with open(a[1], "wb") as f:
            f.write(b"P5MV" + struct.pack("<I", len(entries)))
            for major, minor, res_id, (mj, mi), poses in entries:
                f.write(struct.pack("<HHHHHH", major, minor, res_id, mj, mi, len(poses)))
                for anim, tris in poses:
                    f.write(struct.pack("<iI", anim, len(tris)))
                    for t in tris: f.write(struct.pack("<9f", *t))
        print("%d moving collision models in %d fields -> %s" % (len(entries), len({(e[0], e[1]) for e in entries}), a[1]))
    else:
        print(__doc__)


if __name__ == "__main__":
    main()
