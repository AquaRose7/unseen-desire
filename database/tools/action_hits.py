#!/usr/bin/env python3
"""PALACE ACTION SPOTS from the ROOM MODELS (RE_FINDINGS §57d). A Palace room model (MODEL\\FIELD_TEX\\F05x_nnn_0.GFS)
carries nodes with the user property `fldActionHitObject` = an FLDACTIONNAME id (2 Climb, 3 Jump Down, 4 Jump,
16 Open Door, 13 Crawl, 14 Emerge, 64 Grappling Hook, 10/61 Hide, 9/62 Open Chest …). Their mesh is a flat quad: the zone
where the game raises that action's prompt. They are NESTED: a top-level node (hit_up01, Climb, at the foot of a ledge)
holds a child (hit_down01, Jump Down, at the top) placed relative to it — the two ends of one traversal.
Verified live: Castle Gate hit_up06 (Climb) centre (-1762, 0, -2954), Haru's prompt "Climb" (kind 4 id 2) with Joker at
(-1752, -3008).

The node tree is only parsed from each TOP-LEVEL action node down (read_node, identity parent): the top-level nodes sit
at the scene root, so their own TRS is their world placement; children inherit it.

Usage: python action_hits.py F051_010             (one room model: every action node, world coords of the model)
       python action_hits.py --palace D151_001     (a Palace field: its rooms placed and turned as the .MAP says)
       python action_hits.py --stats               (counts per action id over every Palace room model)
       python action_hits.py --write <file>        (every Palace field -> "F151_001 id x y z parent" lines)"""
import glob, math, os, re, struct, sys, collections
import gfs_collision as g
import dungeon_map as dm

MODELS = r"D:\P5R_Extracted\BASE\MODEL\FIELD_TEX"
KEY = struct.pack(">H", 18) + b"fldActionHitObject"


def node_header_before(d, p, limit=200000):
    """The node that OWNS the property at p: a node header whose forward parse runs past p."""
    for s0 in range(p - 60, max(0, p - limit), -1):
        n = (d[s0] << 8) | d[s0 + 1]
        if not 1 <= n <= 64 or not all(32 <= c < 127 for c in d[s0 + 2:s0 + 2 + n]): continue
        a = s0 + 2 + n + 4 + 40
        if a + 8 > p or struct.unpack_from(">I", d, a)[0] > 8: continue
        try:
            r = g.R(d, s0); r.str(); r.f(10)
            for _ in range(r.u32()):
                if r.u32() != 4: raise ValueError
                g.read_mesh(r)
            if r.u8() and r.o <= p and "fldActionHitObject" in g.read_props(r): return s0
        except Exception: pass
    return -1


def parent_header(d, s0):
    """The GROUP node whose FIRST child starts at s0: a header with no attachments and no properties ends exactly there
    (name, hash, TRS, attach 0, props 0, float, child count >= 1 = name length + 59 bytes). F051_020 keeps its action nodes
    under `hit_root` (t (0, 0, -6900), -90 deg X — Z-up authoring); without it they came out at heights of -9851."""
    for n in range(1, 65):
        h = s0 - (n + 59)
        if h < 0 or ((d[h] << 8) | d[h + 1]) != n or not all(32 <= c < 127 for c in d[h + 2:h + 2 + n]): continue
        o = h + 2 + n + 4 + 40
        if struct.unpack_from(">I", d, o)[0] == 0 and d[o + 4] == 0 and struct.unpack_from(">I", d, o + 9)[0] >= 1:
            return h
    return -1


def owner_node(d, s0, reach=3_000_000):
    """The node whose FIRST child starts at s0, whatever it carries — meshes, properties — unlike parent_header (empty
    groups only). West Building 1F's stair gate door `m051_115_door05` sits at (0, 0, 0) inside `stair_gate` (a mesh
    node at -1112.9 in F051_032); the game's prompt targets (-1113, 70, 0). Slow (a backward scan with trial parses):
    used only for the door nodes that sit at their room's origin."""
    for o in range(s0 - 60, max(0, s0 - reach), -1):
        n = (d[o] << 8) | d[o + 1]
        if not 1 <= n <= 64 or not all(32 <= c < 127 for c in d[o + 2:o + 2 + n]): continue
        try:
            r = g.R(d, o); r.str(); r.f(10)
            for _ in range(r.u32()):
                if r.u32() != 4: raise ValueError
                g.read_mesh(r)
            if r.u8(): g.read_props(r)
            r.f(1)
            if r.o + 4 == s0 and r.u32() >= 1: return o
        except Exception: pass
    return -1


def model_actions(model, quads=None):
    """[(name, action id, centre (x, y, z), parent index or -1)] in the MODEL's coordinates. The parent is the nearest
    ACTION ancestor: the other end of the same traversal (Climb at the foot -> Jump Down at the top).
    quads: a list to receive each row's ZONE - the action mesh's corners (x, y, z), placed as the centre is - in row order (RE_FINDINGS §117e:
    the game offers the action only with Joker over that quad; navmesh\\action_zones.txt)."""
    path = os.path.join(MODELS, model + "_0.GFS")
    if not os.path.exists(path): return []
    d = open(path, "rb").read()
    heads = []
    p = d.find(KEY)
    while p >= 0:
        s0 = node_header_before(d, p)
        if s0 >= 0 and s0 not in heads: heads.append(s0)
        p = d.find(KEY, p + 1)
    spans, out = [], []
    groups, encl_spans = None, {}
    for s0 in sorted(heads):
        if any(a < s0 < b for a, b in spans): continue          # a child: parsed with its parent
        top, chain = s0, []
        while (h := parent_header(d, top)) >= 0: chain.append(h); top = h   # up through the group nodes that place them
        # The outermost group that parses; the groups outside it are applied after. ⚠ Falling back to the action node ALONE lost
        # the group's transform for it and for every sibling (parent_header finds a group only from its first child): the
        # Annex's 110 climbs and jumps had no floor under them, because a Camera01 elsewhere in F051_051 did not parse (a tester's
        # log, 2026-11-01: "a climb that doesn't appear in the pathfinder").
        tries, parsed, outer = chain[::-1] + [s0], False, []
        for k, start in enumerate(tries):
            r = g.R(d, start); nodes = []
            try: g.read_node(r, g.IDENT, nodes)
            except Exception: continue
            top, parsed, outer = start, True, tries[:k][::-1]      # innermost first
            break
        if not parsed: continue
        spans.append((top, r.o))
        # and EVERY node above the parsed one that holds it (enclosing): parent_header finds a group only from its first child, so
        # 153_7's duct climbs — later children of `DM_duct` (t (-1610, 405, -296), -90 deg X) — were placed 16 m off and on their
        # side, and the Climb the game offered there was in no list (Haru, 2026-11-05: "this jump doesn't appear in the pathfinder")
        # (not in the TURNED rooms: put() turns those, as model_layouts leaves them)
        above, above_m = [], None
        if model not in dm.TURNED:
            if groups is None: groups = group_headers(d)
            above = [h for h in enclosing(d, top, groups, encl_spans) if h not in outer]
            above_m = chain_matrix(d, above) if above else None
        index_of = {}
        for n in nodes:
            aid = n["props"].get("fldActionHitObject")
            if aid is None or not n["meshes"]: continue
            v = [q for mesh in n["meshes"] for q in mesh[0]]
            c = tuple((min(q[i] for q in v) + max(q[i] for q in v)) / 2 for i in range(3))
            corners = list({tuple(round(x, 2) for x in q) for q in v})
            for hh in outer:
                rr = g.R(d, hh); rr.str(); gt = rr.f(3); gq = rr.f(4); gs = rr.f(3)
                c = tuple(g.xf(g.qmat(gq, gt, gs), c))
                corners = [tuple(g.xf(g.qmat(gq, gt, gs), q)) for q in corners]
            if above_m is not None:
                c = tuple(g.xf(above_m, c))
                corners = [tuple(g.xf(above_m, q)) for q in corners]
            if quads is not None: quads.append(corners)
            path_up, parent = n["path"].rsplit("/", 1)[0], -1
            while path_up:
                if path_up in index_of: parent = index_of[path_up]; break
                path_up = path_up.rsplit("/", 1)[0]
            index_of[n["path"]] = len(out)
            out.append((n["name"], aid, c, parent))
    return out


LAYOUT = struct.pack(">H", 22) + b"fldLayoutOfModel_major"


def group_headers(d):
    """Offsets of every node of a GFS that may hold others: a header with a unit rotation and no attachments (its properties
    and children are found by parsing it: 153_3's group `03` carries properties, which parent_header passes over)."""
    out = []
    for h in range(len(d) - 64):
        n = (d[h] << 8) | d[h + 1]
        if not 1 <= n <= 64 or h + 2 + n + 49 > len(d) or not all(32 <= c < 127 for c in d[h + 2:h + 2 + n]): continue
        o = h + 2 + n + 4
        if struct.unpack_from(">I", d, o + 40)[0] != 0 or d[o + 44] > 1: continue
        q = struct.unpack_from(">4f", d, o + 12)
        if all(math.isfinite(x) for x in q) and abs(sum(x * x for x in q) - 1) < 0.01: out.append(h)
    return out


def enclosing(d, s0, groups, spans):
    """The nodes whose subtree holds the node at s0, OUTERMOST first: each candidate before it parsed forward (read_node) for its
    span. parent_header finds a group only when the node is its FIRST child and the group has no properties: 153_3's glass trap
    walls and its security room's door are later children of `03` (t (324.2, 1150, 950.2), -90 deg X). Without it the walls lay
    flat 3 m off and the door stood 21 m east of its doorway, a door no one could reach, the real one missing (Haru's play,
    2026-11-04; the walls read live: exactly where `03` puts them)."""
    chain = []
    for h in groups:
        if h >= s0: break
        if h not in spans:
            try:
                r = g.R(d, h); g.read_node(r, g.IDENT, []); spans[h] = r.o
            except Exception:
                spans[h] = -1
        if spans[h] > s0: chain.append(h)
    return chain


def chain_matrix(d, chain):
    """The world matrix of a chain of nodes, outermost first."""
    world = g.IDENT
    for h in chain:
        rr = g.R(d, h); rr.str(); gt = rr.f(3); gq = rr.f(4); gs = rr.f(3)
        world = g.mul(world, g.qmat(gq, gt, gs))
    return world


def model_layouts(model):
    """[(node name, (layout major, minor), world (x, y, z))] — every model the room PLACES (fldLayoutOfModel_*):
    doors (m051_100_doorNN = model 51_100, m051_130_lock_door), props. Placement = the node's own translation
    (these nodes sit at the scene root: Kamoshida's lock door (F051_020) matched the live prompt's target to the unit)."""
    path = os.path.join(MODELS, model + "_0.GFS")
    if not os.path.exists(path): return []
    d = open(path, "rb").read()
    out, p, seen = [], d.find(LAYOUT), set()
    groups, spans = None, {}
    while p >= 0:
        s0 = -1
        for back in range(p - 60, max(0, p - 4000), -1):
            n = (d[back] << 8) | d[back + 1]
            # a name may be part Japanese (UTF-8): 153_6's security room door is "m053_103_セキュリティルーム", passed over when only ASCII
            # counted — a door the game opened and no list held (Haru, 2026-11-04: "there is a door here that doesn't appear")
            if not 1 <= n <= 64 or not all(c >= 32 and c != 127 for c in d[back + 2:back + 2 + n]): continue
            a = back + 2 + n + 4 + 40
            if a + 8 > p or struct.unpack_from(">I", d, a)[0] != 0 or d[a + 4] != 1: continue
            try:
                r = g.R(d, back); r.str(); r.f(10); r.u32(); r.u8()
                props = g.read_props(r)
                if r.o > p and "fldLayoutOfModel_major" in props: s0 = back; break
            except Exception: pass
        if s0 >= 0 and s0 not in seen:
            seen.add(s0)
            r = g.R(d, s0); name = r.str(); t = r.f(3); q = r.f(4); r.f(3); r.u32(); r.u8(); props = g.read_props(r)
            # a door's FACING: its local Y axis (Z-up authoring: X = the door's width, Z = up) — Kamoshida's lock door
            # faces east-west, the way Joker walks up to it
            m = g.qmat(q, (0, 0, 0), (1, 1, 1)); n = (m[0][1], m[1][1], m[2][1])
            # under a group node (hit_root style)? then its placement goes through the group's transform
            origin = is_door(name) and all(abs(v) < 0.01 for v in t)   # placed by an enclosing node (stair_gate)
            # EVERY node above it (enclosing), not only the groups it is the first child of; not for a door at its room's origin (its
            # owner is a mesh node, owner_node) nor in the TURNED rooms (put() turns those)
            full = []
            if not origin and model not in dm.TURNED:
                if groups is None: groups = group_headers(d)
                full = enclosing(d, s0, groups, spans)
            if full:
                world = chain_matrix(d, full)
                t = g.xf(world, t)
                n = tuple(world[k][0] * n[0] + world[k][1] * n[1] + world[k][2] * n[2] for k in range(3))
            top, chain = s0, []
            while not full and ((hh := parent_header(d, top)) >= 0 or (origin and (hh := owner_node(d, top)) >= 0)): chain.append(hh); top = hh
            for hh in chain:                               # innermost group first
                rr = g.R(d, hh); rr.str(); gt = rr.f(3); gq = rr.f(4); gs = rr.f(3)
                t = g.xf(g.qmat(gq, gt, gs), t)
                gm = g.qmat(gq, (0, 0, 0), (1, 1, 1)); n = tuple(gm[k][0] * n[0] + gm[k][1] * n[1] + gm[k][2] * n[2] for k in range(3))
            out.append((name, (props.get("fldLayoutOfModel_major"), props.get("fldLayoutOfModel_minor")), t, n,
                        props.get("fldLayoutOfModel_resId")))
        p = d.find(LAYOUT, p + 1)
    return out


def hihou_marker(model):
    """The room's DM_hihou_room marker (its own translation, a scene-root node), or None — where a Will Seed room's door stands."""
    path = os.path.join(MODELS, model + "_0.GFS")
    if not os.path.exists(path): return None
    d = open(path, "rb").read()
    key = struct.pack(">H", 13) + b"DM_hihou_room"
    p = d.find(key)
    while p >= 0:
        try:
            r = g.R(d, p); r.str(); t = r.f(3); q = r.f(4)
            if any(abs(v) > 0.01 for v in t) and abs(sum(v * v for v in q) - 1) < 0.01: return tuple(t)
        except Exception: pass
        p = d.find(key, p + 1)
    return None


def is_door(name):
    """A placed DOOR model, by the developers' node name (m051_100_door03, m051_130_lock_door, m154_200_safedoor,
    m051_221hihou_door, DoorDummy07 …). ⚠ `m151_010hide_door` — the ONLY "hide" door in the game — is an ordinary door
    model (51_100, resId 64) and Kamoshida's Central Hall way to West Building 1F (the game's prompt there: "Go to, West
    Building 1F", kind 6 id 263, target (-4850, 70, 600)); leaving it out made that way silent and unlisted (Haru).
    A SAFE ROOM's entrance is a door too, whatever its name says: m051_200safety, m053_210_saferoom, m156_200_safe …
    (30 fields; the door script sends it to the safe room — West Building 1F's m051_200safety = door 0x11 → CALL_FIELD(151, 51)).
    Named only "safety" it was left out: no door sound, not listed (Haru, 2026-09-28); the game's prompt there: "Go to, Safe
    Room" (kind 6 id 259), target (-1050, 70, -4450) = that node."""
    low = name.lower()
    # the later Palaces name their doors in JAPANESE (read here as Latin-1 bytes): ドア "door" (内鍵ドア, 汎用ドア, 客室ドア …) and
    # セーフルーム "safe room" — 224 doors no list held, 153_6's security room door among the ones found by their model (2026-11-04)
    jp = name.encode("latin1", "replace").decode("utf-8", "replace")
    return "door" in low or "safe" in low or "ドア" in jp or "セーフルーム" in jp


def is_door_layout(name, mid):
    """A door by its name, or a node that lays out a DOOR MODEL under another name (153_6's "m053_103_セキュリティルーム", the
    Dummy nodes) — not a fence, which lays out a door model once named a door but does not open."""
    return is_door(name) or ((mid in door_models() or has_door_object(mid)) and "fence" not in name.lower())


def has_door_object(mid):
    """The model's OWN file exists and holds `fldDoorObject`, the node the game's door test looks for: a node laying it out is a door whatever
    the node is called. 155_8's three doors are "Dummy03" / "Dummy04" / "Dummy005" laying out 55_101, a model no room lays out under a
    door's name - none was listed (Haru, 2026-11-14: "I found 2 other doors that weren't listed"; the game's live door list holds them,
    ids 4, 5, 6), nor 155_3's id 1602 (55_103). A missing file is NOT one here (unlike is_door_object): a speaker or a sign board whose file
    the extraction lacks is no door."""
    if None in mid: return False
    path = os.path.join(OBJECTS, "M%03d_%03d.GMD" % mid)
    return os.path.exists(path) and is_door_object(mid)


_door_models = None


def door_models():
    """Every model a Palace room lays out as a DOOR somewhere (a node is_door names), {(major, minor)}: a node laying out one of
    them is a door whatever its own name says — 153_6's "m053_103_セキュリティルーム" lays out 53_103, the model of m053_103_door01.
    From the game's rooms, once per run (the names only, no placement)."""
    global _door_models
    if _door_models is not None: return _door_models
    found = set()
    models = sorted({r["model"] for mp in glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP")) for r in dm.read_map(mp)[0]})
    for model in models:
        path = os.path.join(MODELS, model + "_0.GFS")
        if not os.path.exists(path): continue
        d = open(path, "rb").read()
        p = d.find(LAYOUT)
        while p >= 0:
            for back in range(p - 60, max(0, p - 4000), -1):
                n = (d[back] << 8) | d[back + 1]
                if not 1 <= n <= 64 or not all(c >= 32 and c != 127 for c in d[back + 2:back + 2 + n]): continue
                a = back + 2 + n + 4 + 40
                if a + 8 > p or struct.unpack_from(">I", d, a)[0] != 0 or d[a + 4] != 1: continue
                try:
                    r = g.R(d, back); name = r.str(); r.f(10); r.u32(); r.u8()
                    props = g.read_props(r)
                    if r.o > p and "fldLayoutOfModel_major" in props:
                        if is_door(name): found.add((props.get("fldLayoutOfModel_major"), props.get("fldLayoutOfModel_minor")))
                        break
                except Exception: pass
            p = d.find(LAYOUT, p + 1)
    _door_models = found
    return found


DOOR_ACTION = 16          # FLDACTIONNAME "Open Door": what the game's prompt says at a door
ZONE_ACTIONS = (2, 3, 4)  # Climb, Jump Down, Jump: their zones go to action_zones.txt


def zone_line(field, index, corners):
    """A zone row: the quad's corners in perimeter order as PromptZone wants them (C0 C1 C3 C2 round the edge: triangles C0 C1 C2, C1 C3 C2)."""
    cx = sum(c[0] for c in corners) / len(corners); cz = sum(c[2] for c in corners) / len(corners)
    ring = sorted(corners, key=lambda c: math.atan2(c[2] - cz, c[0] - cx))
    if len(ring) > 4:   # more than a quad's corners: its four extremes round the centre
        ring = [max(ring, key=lambda c: (c[0] - cx) * dx + (c[2] - cz) * dz) for dx, dz in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
        ring = sorted(ring, key=lambda c: math.atan2(c[2] - cz, c[0] - cx))
    while len(ring) < 4: ring.append(ring[-1])
    p0, p1, p2, p3 = ring[:4]
    y = sum(c[1] for c in corners) / len(corners)
    return "%s %d %.1f %.1f %.1f %.1f %.1f %.1f %.1f %.1f %.1f" % (field, index, p0[0], p0[2], p1[0], p1[2], p3[0], p3[2], p2[0], p2[2], y)
OBJECTS = os.path.join(MODELS, "OBJECT")
_door_object = {}


def is_door_object(mid):
    """The game OPENS this model as a door: its own file has a `fldDoorObject` node — the door prompt's test (FUN_1410A64E0, `door_object_1114.out`)
    looks for that node on the door model and offers nothing without it. Futaba's 55_076 (`fldSixSenceObject` instead: a door seen by the Third Eye)
    was listed as Door 8 and Door 10 in 155_11, walls with no prompt (Haru, 2026-11-14: "there are fake doors, like the mod is taking me to doors
    but there are none"); the game's live door list there held only its 55_100s. A model whose file is not found counts as a door (as before)."""
    if mid not in _door_object:
        path = os.path.join(OBJECTS, "M%03d_%03d.GMD" % mid) if None not in mid else ""
        _door_object[mid] = not os.path.exists(path) or b"fldDoorObject" in open(path, "rb").read()
    return _door_object[mid]
BF_DECOMPILER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "BfDecompiler", "bin", "Release", "net9.0", "BfDecompiler.exe")
DOOR_CACHE = os.path.join(os.environ.get("TEMP", "."), "p5r_fdoor")


def door_destinations(major, minor):
    """{door id: (major, minor)} — where each door of a Palace field LEADS (RE_FINDINGS §57f). The field's door script
    FIELD/DOOR/FDOOR<major>_<minor>.BF has one procedure per special door, door_%04X (the door id in hex; id = the room's
    k * 1600 + the door model's resId, dungeon_map.read_map): door_0040() { SET_FADEOUT(); CALL_FIELD(151, 14, 0, 0); }
    is Kamoshida's hidden door into West Building 1F (the game's prompt there: "Go to, West Building 1F"). A door leads
    somewhere when its procedure, or one it calls, holds exactly one CALL_FIELD. Doors with no procedure just open."""
    src = os.path.join(dm.EXTRACT.replace("BASE", "EN"), "FIELD", "DOOR", "FDOOR%d_%03d.BF" % (major, minor))
    if not os.path.exists(src): return {}
    os.makedirs(DOOR_CACHE, exist_ok=True)
    flow = os.path.join(DOOR_CACHE, "FDOOR%d_%03d.flow" % (major, minor))
    if not os.path.exists(flow):
        import subprocess
        subprocess.run([BF_DECOMPILER, src, flow], capture_output=True)
    if not os.path.exists(flow): return {}
    text = open(flow, encoding="utf-8", errors="replace").read()
    bodies = dict(re.findall(r"void (\w+)\(\)\s*\{(.*?)\n\}", text, re.S))
    def calls(body): return {(int(a), int(b)) for a, b in re.findall(r"CALL_FIELD\((\d+), (\d+),", body)}
    out = {}
    for name, body in bodies.items():
        m = re.fullmatch(r"door_([0-9A-Fa-f]{4})", name)
        if not m: continue
        dest = calls(body)
        for callee in re.findall(r"(\w+)\(\);", body):
            if callee in bodies and callee != name: dest |= calls(bodies[callee])
        if len(dest) == 1: out[int(m.group(1), 16)] = dest.pop()
    return out


def palace_actions(map_name, quads=None):
    """Every action spot AND door of a Palace field in world coordinates: (name, action id, (x, y, z), parent).
    quads: a dict to receive each ACTION row's zone corners in world coordinates, by row index (doors have none)."""
    rooms, step = dm.read_map(os.path.join(dm.EXTRACT, "FIELD", "MAP", map_name + ".MAP"))
    late = []
    dests = door_destinations(int(map_name[1:4]), int(map_name[5:8]))
    res = []
    def put(x, y, z, r):
        if r["model"] in dm.TURNED: x, y, z = x, z, -y
        return tuple(dm.place([(x, y, z, 0, 0, 0, 0, 0, 0)], r["gx"], r["gy"], r["turns"], 1, step)[0][:3])
    for r in rooms:
        base = len(res)
        room_quads = []
        for k, (name, aid, (x, y, z), parent) in enumerate(model_actions(r["model"], room_quads)):
            if quads is not None and k < len(room_quads): quads[len(res)] = [put(qx, qy, qz, r) for qx, qy, qz in room_quads[k]]
            res.append((r["model"] + "/" + name, aid, put(x, y, z, r), -1 if parent < 0 else base + parent))
        for name, mid, (x, y, z), (nx, ny, nz), res_id in model_layouts(r["model"]):
            if not is_door_layout(name, mid): continue
            # 14 of 385 door nodes sit at their room's ORIGIN (m051_115_door05, the treasure rooms' hihou doors,
            # DoorDummyNN …): the door's real place is in its own model's mesh, not read here. Listed at the origin it was
            # a door in the middle of West Building 1F's floor (Haru: "a door in the pathfinder that wasn't a real door").
            if abs(x) < 0.01 and abs(y) < 0.01 and abs(z) < 0.01:
                # A WILL SEED room's door (m051_221hihou_door …) sits at the origin like those, its model built round its own
                # origin: the game puts it where the room's DM_hihou_room marker stands (Kamoshida's tower top, 151_6: 1 m from
                # where Joker stood at it — Haru, 2026-10-28: "I found it but its door doesn't apear"). 17 of the 19 rooms with
                # one have the marker; the floor test of --write settles its axes like any door's. Its facing is not known.
                mk = hihou_marker(r["model"]) if "hihou" in name.lower() else None
                if mk is None: continue
                (x, y, z), (nx, ny, nz) = mk, (0.0, 0.0, 0.0)
            # the facing turned like the room (place() turns (x, z) by the room's quarter turns; at grid (60, 60) no offset)
            def facing(nx, ny, nz):
                if r["model"] in dm.TURNED: nx, ny, nz = nx, nz, -ny
                fx, _, fz = dm.place([(nx, 0, nz, 0, 0, 0, 0, 0, 0)], 60, 60, r["turns"], 1, step)[0][:3]
                ln = math.hypot(fx, fz) or 1
                return fx / ln, fz / ln
            dest = dests.get(r["k"] * 1600 + res_id) if res_id is not None else None
            # a model the game never opens as a door is no door ROW — unless the door script sends it somewhere (kept as it was). Its doorway keeps
            # its THRESHOLD floor (door_thresholds.txt, WalkMap.Thresholds): a gimmick door the script opens (153_050, 154_031, the sealed 55_022s)
            # needs it once open, and a fake one's sits in its wall's blocked cells, as before
            threshold_only = dest is None and not is_door_object(mid)
            # the same door as if its room were authored Z-UP — (x, y, z) -> (x, z, -y), as dm.TURNED rooms are: the safe room
            # interior F051_050 keeps its furniture and its root-level door nodes Z-up while its collision node carries its own
            # -90 deg turn, so the Annex's door back to 3F read (-50, 2400, 700) and was dropped as "no floor near" (Haru,
            # 2026-10-28: "the door to go back isn't listing"); turned it is (-50, 700, -2400), 1 m from the minimap's door mark.
            # --write takes it only when the door as read has no floor near and this one has.
            # (not for a dm.TURNED room: put() turns those already — turning again gave (x, -y, -z): review, 2026-10-28)
            zup = None if r["model"] in dm.TURNED else (put(x, z, -y, r), facing(nx, nz, -ny))
            # the door's id (the room's k x 1600 + resId): the game's live door list knows it, and a door the game moves at run time (Kaneshiro's vault
            # doors ride its rotating rings, 154_5: "Dummy04" laid out 20 m from where the game has it) is taken where the game has it (2026-11-11)
            door_id = r["k"] * 1600 + res_id if res_id is not None else -1
            row = (r["model"] + "/" + name, DOOR_ACTION, put(x, y, z, r), -1, facing(nx, ny, nz), dest, zup, door_id, threshold_only)
            # a door known only by its model's fldDoorObject (has_door_object: 155_8's "Dummy03" ...) goes after the field's other rows, so no
            # row index (pairs, action_zones.txt) moves
            (late if not is_door(name) and mid not in door_models() else res).append(row)
    # DOORS THE FIELD PLACES (FBN block 18), not a room's layout: 155_11's deep door at (-3110, 600, -2160) gave its "Open Door" prompt and no list
    # had it (Haru, 2026-11-14: "here is a door that the mod doesn't see"). 7 over the Palaces (155_11, 156_3, 156_13). After the rooms' rows, so
    # no row index (pairs, action_zones.txt) moves; the live door list names each by its object id's 14 bits, the door script by the whole id
    # (155_11's door_FA00 leads to 155_8).
    import placed_objects as po
    placed = set()
    for fbn in sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "DATA", "F%s_*.FBN" % map_name[1:8]))):
        for om, on, pos, q, oid in po.fbn_objects_with_ids(fbn):
            key = (om, on, round(pos[0]), round(pos[1]), round(pos[2]))
            if key in placed or not is_door_object((om, on)): continue
            placed.add(key)
            door_id = oid & 0x3FFF
            res.append(("FBN/M%03d_%03d" % (om, on), DOOR_ACTION, tuple(pos), -1, placed_door_facing(om, on, q), dests.get(oid, dests.get(door_id)), None, door_id, False))
    res.extend(late)
    return res


def placed_door_facing(major, minor, q):
    """A placed door's way through: its model's THIN horizontal axis (55_100: 4.3 m wide along x, 1.6 m deep along z) turned by its placement,
    as placed_objects places its collision; (0, 0) when the model has no collision to tell (a facing not known, as a Will Seed door's)."""
    import placed_objects as po
    tris = po.object_tris(major, minor)
    if not tris: return (0.0, 0.0)
    xs = [v for t in tris for v in t[0::3]]; zs = [v for t in tris for v in t[2::3]]
    axis = (0.0, 0.0, 1.0) if max(zs) - min(zs) < max(xs) - min(xs) else (1.0, 0.0, 0.0)
    fx, _, fz = g.xf(g.qmat(q, (0.0, 0.0, 0.0), (1, 1, 1)), axis)
    ln = math.hypot(fx, fz) or 1
    return fx / ln, fz / ln


def action_names():
    d = open(os.path.join(os.path.dirname(__file__), "..", "gamedata", "FLDACTIONNAME.FTD"), "rb").read()
    n = struct.unpack_from(">H", d, 0x0E)[0]
    out = []
    for i in range(n):
        off = struct.unpack_from(">i", d, 0x10 + i * 4)[0]
        out.append(bytes(b for b in d[off + 4:off + 4 + d[off]] if 32 <= b < 127).decode().strip() if 0 < off < len(d) else "")
    return out


if __name__ == "__main__":
    names = action_names()
    a = sys.argv[1:]
    if a[:1] == ["--stats"]:
        c = collections.Counter()
        models = sorted({r["model"] for mp in glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP")) for r in dm.read_map(mp)[0]})
        for m in models:
            for _, aid, _, _ in model_actions(m): c[aid] += 1
        for aid, k in sorted(c.items()): print("%3d %-22s %5d" % (aid, names[aid] if aid < len(names) else "?", k))
    elif a[:1] == ["--write"]:
        # The mod's file (p5r.accessibility\navmesh\palace_actions.txt): "F151_002 16 -3150.0 0.0 1450.0 -1" = field,
        # FLDACTIONNAME id, position, index (within the field's lines) of the OTHER END of the same traversal or -1.
        # A door is kept only when the field's floor is within reach of it (Castle Gate's door09 stands 12 m past the
        # walkable area); traversal spots always stand on a floor or ledge.
        kept = dropped = turned = 0
        zones, thresholds = [], []
        with open(a[1], "w") as f:
            for mp in sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP"))):
                field = "F" + os.path.basename(mp)[1:8]
                rooms, step = dm.read_map(mp)
                floor = []
                for r in rooms:
                    t = dm.load_tri(r["model"])
                    if t: floor += dm.place(t, r["gx"], r["gy"], r["turns"], 1, step)
                field_quads = {}
                rows = palace_actions(os.path.basename(mp)[:-4], field_quads)
                # A door with no destination where a door WITH one stands is the same door read twice (Kaneshiro's bank doors, 154_1 / 154_2: a second
                # hit): the scanner listed it as a second door ("Door 12", the night of 2026-11-11) and its walk stopped inside the door's body. One row.
                def leads(r): return len(r) > 5 and r[5]
                twins = {i for i, r in enumerate(rows) if r[1] == DOOR_ACTION and not leads(r)
                         and any(j != i and o[1] == DOOR_ACTION and leads(o) and abs(o[2][0] - r[2][0]) < 50 and abs(o[2][2] - r[2][2]) < 50
                                 and abs(o[2][1] - r[2][1]) < 100 for j, o in enumerate(rows))}
                keep, old_to_new = [], {}
                near = ((0, 0), (150, 0), (-150, 0), (0, 150), (0, -150), (250, 0), (-250, 0), (0, 250), (0, -250))
                def floored(x, y, z): return any(dm.on_floor(floor, x + dx, y, z + dz) for dx, dz in near)
                for i_old, row in enumerate(rows):
                    name, aid, (x, y, z), parent = row[:4]
                    if i_old in twins: dropped += 1; continue
                    if aid == DOOR_ACTION and parent < 0 and not floored(x, y, z):
                        if len(row) < 7 or row[6] is None: dropped += 1; continue
                        (zx, zy, zz), zf = row[6]
                        if not floored(zx, zy, zz): dropped += 1; continue
                        row = (name, aid, (zx, zy, zz), parent, zf, row[5], None, row[7], row[8] if len(row) > 8 else False); turned += 1   # a Z-up room's door (palace_actions)
                    if len(row) > 8 and row[8]:
                        thresholds.append("%s %d %.1f %.1f %.1f -1 %.3f %.3f" % (field, aid, row[2][0], row[2][1], row[2][2], row[4][0], row[4][1]))
                        continue                                  # not listed: no row index of its own
                    old_to_new[i_old] = len(keep)
                    keep.append(row)
                new_to_old = {v: k for k, v in old_to_new.items()}
                for new_i, row in enumerate(keep):
                    q = field_quads.get(new_to_old.get(new_i, -1))
                    if q is not None and row[1] in ZONE_ACTIONS and len(q) >= 3:
                        zones.append(zone_line(field, new_i, q))
                for row in keep:
                    name, aid, (x, y, z), parent = row[:4]
                    facing = " %.3f %.3f" % row[4] if len(row) > 4 else ""      # doors: the facing, for "walked through"
                    if len(row) > 5 and row[5]:
                        facing += " %d %d" % row[5]                                    # doors: the field it LEADS to
                        # and its id, which the game's live door list names it by (a door with no destination keeps 8 columns: walktest's
                        # DoorReach and link_doors.py read 10+ columns as "leads somewhere")
                        if len(row) > 7 and row[7] >= 0: facing += " %d" % row[7]
                    f.write("%s %d %.1f %.1f %.1f %d%s\n" % (field, aid, x, y, z, old_to_new.get(parent, -1), facing))
                    kept += 1
        print("written", a[1], "rows", kept, "doors dropped (no floor near)", dropped, "doors placed by the Z-up turn", turned)
        zpath = os.path.join(os.path.dirname(os.path.abspath(a[1])), "action_zones.txt")
        with open(zpath, "w", encoding="utf-8", newline="\n") as zf:
            zf.write("# action_hits.py --write: a Climb / Jump Down / Jump row's ZONE - field, its row index in the field's palace_actions.txt lines, "
                     "the quad's corners C0 C1 C2 C3 (x z; triangles C0 C1 C2 and C1 C3 C2) and its height y (RE_FINDINGS §117e)\n")
            zf.write("\n".join(zones) + "\n")
        print("wrote", zpath, len(zones), "zones")
        tpath = os.path.join(os.path.dirname(os.path.abspath(a[1])), "door_thresholds.txt")
        with open(tpath, "w", encoding="utf-8", newline="\r\n") as tf:
            tf.write("# action_hits.py --write: the doorways of door models the game never opens as doors (no fldDoorObject, no destination): not listed, "
                     "but their threshold floor stays (WalkMap.Thresholds) - field, 16, position, -1, facing\n")
            tf.write("\n".join(thresholds) + "\n")
        print("wrote", tpath, len(thresholds), "door thresholds")
    elif a[:1] == ["--palace"]:
        for i, (name, aid, (x, y, z), parent, *facing) in enumerate(palace_actions(a[1])):
            print("%3d %-28s %2d %-16s (%.0f, %.0f, %.0f)%s" % (i, name, aid, names[aid] if aid < len(names) else "?", x, y, z, "" if parent < 0 else "  <- end of %d" % parent))
    else:
        for i, (name, aid, (x, y, z), parent) in enumerate(model_actions(a[0])):
            print("%3d %-12s %2d %-16s (%.0f, %.0f, %.0f)%s" % (i, name, aid, names[aid] if aid < len(names) else "?", x, y, z, "" if parent < 0 else "  <- end of %d" % parent))
