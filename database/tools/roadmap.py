"""The game's MINIMAP data, decoded (RE_FINDINGS §64): every field's map sheet, floors, fog areas and icons in WORLD units.

  python roadmap.py field 151 14 [div]   floors (height bands + the minimap's own title), fog areas, icons of one field
  python roadmap.py sheet 151 2          the raw records of one map sheet (PARTS / ICON), in sheet pixels
  python roadmap.py stats                icon types over every Palace
  python roadmap.py chests               every treasure-chest icon, resolved to its field and world position

Sources (little-endian unless noted):
  EN\\FIELD\\PANEL\\ROADMAP\\ROADMAP.TBL   a container (u32 BE count; entries = name[32] + u32 BE size + data):
    roadmap.bin  16-byte FIELD ROWS {s16 major, u8 minor, u8 div, s16 x, s16 y, s16 group, s16 a, u32 flags}: (x, y) = the
                 map pixel of the field's world ORIGIN on its sheet; group = which texpack group describes the sheet.
    texpack.bin  0x48-byte MAP RECORDS in groups (a record whose first s16 < 0 ends a group; the game takes the LAST record
                 of the group whose flag +0xC is -1 or set): s16 sheet major, s16 sheet minor, s32 floor count, f32 scale
                 (23.44), s32 flag, f32[8] floor thresholds, s32 flag2 (+0x30), s16[10] texelem index per floor (+0x34).
    texelem.bin  16-byte {s16 group, s16 variant, s16 palace, s16 title, s32 flag, s32 packed} — title = the floor's name.
    texlist.bin  24 s16 texelem indices per Palace (the Palace-map area list); fld_texpack_title.ftd = the titles (FTD0, BE).
  BASE\\FIELD\\PANEL\\ROADMAP\\{PARTS,ICON,DISP}_%03d_%d.BIN per SHEET: 0x48-byte records {s16 type, …, f32 w +0x0C, h +0x10,
    x +0x14, y +0x18 (sheet pixels), s32 flag +0x1C (-1 none, -2 = end of a floor's group), s16 want +0x20}; RMAP_%03d_%d_<floor>.DDS
    = the floor drawings (black floor, white walls, yellow doors).
Transform (FUN_1412A07C0: work + 0x1F0 = scale * 2/3 = 15.627): px = row.x + X / (scale*2/3), py = row.y + Z / (scale*2/3);
north up, no rotation. Floor = the first threshold t with Y + 100 < t (FUN_1412AC7B0), clamped to the floor count.
PARTS types 18 (rectangle) / 27 (quad, 4 corners at +0x28) = FOG: drawn while their flag is CLEAR (want 0) — one flag = one
explorable AREA, revealed by a hidden sub-type-14 hit spot (FHIT `…_minimap_NN() { BIT_ON(n) }`, n = 6144 + flag & 0xFFFF);
types 1 / 2 = overlay sprites (source u, v at +0x04 / +0x08 in the sheet texture) drawn when flag == want.
ICON: shown when flag == want; type -> sprite of P5MINIMAP_01.SPD via the table at 0x1424575A0 (stride 0x14), named by the
developers' own sprite comments (TYPE_NAMES)."""
import os, struct, sys, glob, collections
EN = r"D:\P5R_Extracted\EN\FIELD\PANEL\ROADMAP"
BASE = r"D:\P5R_Extracted\BASE\FIELD\PANEL\ROADMAP"
NAV = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh")

TYPE_NAMES = {3: "Entrance", 4: "Safe Room", 5: "Objective", 6: "Suspicious Spot", 7: "Treasure Point", 8: "Objective (B)",
              9: "Morgana Key", 10: "Key Lock", 11: "Key Lock (B)", 12: "Sealed Door", 13: "Arrow Up", 14: "Arrow Right",
              15: "Arrow Down", 16: "Arrow Left", 17: "Chest", 19: "Fast Travel Pin", 20: "Velvet Room", 21: "Save Point",
              22: "Opened Chest", 23: "Treasure", 24: "EXIT", 25: "EXIT (B)", 26: "Chest (B)", 28: "Player Mark",
              29: "Stairs Up", 30: "Stairs Down", 31: "Mid-Boss", 32: "Down", 33: "Down (B)", 34: "Up", 35: "Up (B)",
              36: "Arrow Up Left", 37: "Arrow Up Right", 38: "Arrow Down Left", 39: "Arrow Down Right", 40: "Treasure (Mementos)",
              43: "Check", 44: "Mementos Shop", 45: "Stamp", 97: "Will Seed", 105: "Info", 108: "Jose", 109: "Stamp (B)"}

_tbl = open(os.path.join(EN, "ROADMAP.TBL"), "rb").read()
def _sections():
    n = struct.unpack_from(">I", _tbl, 0)[0]; o = 4; out = {}
    for _ in range(n):
        name = _tbl[o:o + 32].split(b"\0")[0].decode(); size = struct.unpack_from(">I", _tbl, o + 32)[0]
        out[name] = _tbl[o + 36:o + 36 + size]; o += 36 + size
    return out
SEC = _sections()

def rows():
    d = SEC["roadmap.bin"]; out = []
    for o in range(0, len(d) - 15, 16):
        maj, mnr, dv, x, y, grp, a, fl = struct.unpack_from("<hBBhhhhI", d, o)
        if maj < 0: break
        out.append(dict(major=maj, minor=mnr, div=dv, x=x, y=y, group=grp, a=a, flags=fl))
    return out

def groups():
    d = SEC["texpack.bin"]; g = 0; out = {0: []}
    for o in range(0, len(d) - 0x47, 0x48):
        a, b, n = struct.unpack_from("<hhi", d, o)
        if a < 0: g += 1; out[g] = []; continue
        sc, fl = struct.unpack_from("<fi", d, o + 8)
        out[g].append(dict(major=a, minor=b, floors=n, scale=sc, flag=fl, thresholds=list(struct.unpack_from("<8f", d, o + 0x10)),
                           flag2=struct.unpack_from("<i", d, o + 0x30)[0], elems=list(struct.unpack_from("<10h", d, o + 0x34))))
    return out

def titles():
    d = SEC["fld_texpack_title.ftd"]; n = struct.unpack_from(">I", d, 0x0C)[0]; out = []
    for i in range(n):
        off = struct.unpack_from(">I", d, 0x10 + 4 * i)[0]; ln = struct.unpack_from(">I", d, off + 4)[0]
        out.append(d[off + 0x10: off + 0x10 + ln].split(b"\0")[0].decode("latin1"))
    return out

def texelems():
    d = SEC["texelem.bin"]
    return [dict(zip(("group", "variant", "palace", "title", "flag", "packed"), struct.unpack_from("<hhhhii", d, o))) for o in range(0, len(d) - 15, 16)]

G, T, E = groups(), titles(), texelems()

def record_for(row, flag_set=None):
    """The map record the game uses: the LAST of the group whose flag is -1 or set (flag_set(flag) -> bool; None = only -1)."""
    recs = [r for r in G.get(row["group"], []) if r["flag"] == -1 or (flag_set and flag_set(r["flag"] & 0xFFFFFFFF))]
    return recs[-1] if recs else None

def floor_of(rec, y):
    for i, t in enumerate(rec["thresholds"]):
        if y + 100 < t: return max(0, min(i, rec["floors"] - 1))
    return 0

def floor_band(rec, f):
    """World height band of floor f: [threshold(f-1) - 100, threshold(f) - 100)."""
    lo = -1e9 if f == 0 else rec["thresholds"][f - 1] - 100
    hi = 1e9 if f >= rec["floors"] - 1 else rec["thresholds"][f] - 100
    return lo, hi

def floor_title(rec, f):
    i = rec["elems"][f] if f < len(rec["elems"]) else 0
    return T[E[i]["title"]] if 0 < i < len(E) and 0 <= E[i]["title"] < len(T) else ""

def sheet_records(kind, a, b):
    p = os.path.join(BASE, "%s_%03d_%d.BIN" % (kind, a, b))
    if not os.path.exists(p): return []
    d = open(p, "rb").read(); floor = 0; out = []
    for o in range(0, len(d) - 0x47, 0x48):
        t = struct.unpack_from("<h", d, o)[0]; fl = struct.unpack_from("<i", d, o + 0x1C)[0]
        if fl == -2: floor += 1; continue
        w, h, x, y = struct.unpack_from("<4f", d, o + 0x0C)
        r = dict(type=t, floor=floor, x=x, y=y, w=w, h=h, flag=fl & 0xFFFFFFFF if fl != -1 else -1, want=struct.unpack_from("<h", d, o + 0x20)[0])
        if t == 27: r["quad"] = [struct.unpack_from("<2f", d, o + 0x28 + 8 * k) for k in range(4)]
        out.append(r)
    return out

def to_world(row, rec, px, py):
    s = rec["scale"] * 2 / 3
    return (px - row["x"]) * s, (py - row["y"]) * s

_floor_cache = {}
def on_floor(major, minor, X, Z, lo, hi, reach=150):
    """Is there walk-map floor within `reach` cm of (X, Z) in the height band? (shared sheets: which field owns an icon)"""
    k = (major, minor)
    if k not in _floor_cache:
        p = os.path.join(NAV, "F%03d_%03d.tri" % k); pts = []
        if os.path.exists(p):
            d = open(p, "rb").read(); n = struct.unpack_from("<I", d, 4)[0]
            for i in range(n):
                v = struct.unpack_from("<9f", d, 8 + 36 * i)
                ax, ay, az, bx, by, bz, cx, cy, cz = v
                nx = (by - ay) * (cz - az) - (bz - az) * (cy - ay); ny = (bz - az) * (cx - ax) - (bx - ax) * (cz - az); nz = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax)
                L = (nx * nx + ny * ny + nz * nz) ** 0.5
                if L > 1e-3 and abs(ny) > 0.7 * L: pts.append(((ax + bx + cx) / 3, (ay + by + cy) / 3, (az + bz + cz) / 3, v))
        _floor_cache[k] = pts
    for cx, cy, cz, v in _floor_cache[k]:
        if not (lo - 50 <= cy <= hi + 50): continue
        xs, zs = (v[0], v[3], v[6]), (v[2], v[5], v[8])
        if min(xs) - reach <= X <= max(xs) + reach and min(zs) - reach <= Z <= max(zs) + reach: return True
    return False

def field(major, minor, div=0):
    row = next((r for r in rows() if (r["major"], r["minor"], r["div"]) == (major, minor, div)), None)
    if not row: print("no ROADMAP row for", major, minor, div); return
    rec = record_for(row)
    print("field %d_%d div %d: sheet %d_%d, origin at sheet pixel (%d, %d), %.2f cm per pixel, %d floor(s)" % (
        major, minor, div, rec["major"], rec["minor"], row["x"], row["y"], rec["scale"] * 2 / 3, rec["floors"]))
    for f in range(rec["floors"]):
        lo, hi = floor_band(rec, f)
        print("  floor %d: heights %s .. %s  title %r" % (f, "-inf" if lo < -1e8 else int(lo), "inf" if hi > 1e8 else int(hi), floor_title(rec, f)))
    areas = collections.OrderedDict()
    for r in sheet_records("PARTS", rec["major"], rec["minor"]):
        if r["type"] in (18, 27) and r["flag"] != -1: areas.setdefault((r["floor"], r["flag"]), []).append(r)
    print("  fog areas (world bbox; revealed when the flag is set):")
    for (f, fl), rs in areas.items():
        x0, z0 = to_world(row, rec, min(r["x"] for r in rs), min(r["y"] for r in rs))
        x1, z1 = to_world(row, rec, max(r["x"] + r["w"] for r in rs), max(r["y"] + r["h"] for r in rs))
        lo, hi = floor_band(rec, f)
        mine = on_floor(major, minor, (x0 + x1) / 2, (z0 + z1) / 2, lo, hi, reach=max(abs(x1 - x0), abs(z1 - z0)) / 2)
        if mine: print("    floor %d  flag %08X  %2d pieces  x %6d..%6d  z %6d..%6d" % (f, fl, len(rs), x0, x1, z0, z1))
    print("  icons (on this field's floor):")
    for r in sheet_records("ICON", rec["major"], rec["minor"]):
        if r["type"] == 2: continue
        X, Z = to_world(row, rec, r["x"], r["y"]); lo, hi = floor_band(rec, r["floor"])
        if on_floor(major, minor, X, Z, lo, hi):
            print("    floor %d  %-16s (%6.0f, %6.0f)  flag %s  shown when %s" % (r["floor"], TYPE_NAMES.get(r["type"], "type %d" % r["type"]), X, Z,
                  "%08X" % r["flag"] if r["flag"] != -1 else "none", "set" if r["want"] else "clear"))

def owner(sheet, r):
    """The field (row, rec) whose walk map has floor under an icon of this sheet."""
    for row in rows():
        rec = record_for(row)
        if not rec or (rec["major"], rec["minor"]) != sheet or not (150 <= row["major"] <= 162): continue
        X, Z = to_world(row, rec, r["x"], r["y"]); lo, hi = floor_band(rec, r["floor"])
        if on_floor(row["major"], row["minor"], X, Z, lo, hi): return row, X, Z
    return None

FTD_DIR = r"D:\P5R_Extracted\BASE\FIELD\FTD"
DATA_DIR = r"D:\P5R_Extracted\BASE\FIELD\DATA"

def fbn_chests(major, minor):
    """FBN block 9 = the field's TREASURE CHESTS, 40-byte BE entries: u32 0, f32 x, y, z, quaternion (4 f32), u16 model major
    (351 Kamoshida … the chest model M<major>_<minor>), u16 model minor (1 = common, 2 = rare: needs a lockpick), u16 object id
    (0xFAnn), u16 0. The entry's ORDER is the chest's index (the model's + 0x336, FLD_GET_TBOX_FLAG's third argument)."""
    out = []
    for div in range(0, 4):
        p = os.path.join(DATA_DIR, "F%03d_%03d_%02d.FBN" % (major, minor, div))
        if not os.path.exists(p): continue
        d = open(p, "rb").read(); o = 0
        while o + 16 <= len(d):
            t, v, size, lo = struct.unpack_from(">IIII", d, o)
            if size < 16 or o + size > len(d): break
            if t == 9:
                n = struct.unpack_from(">i", d, o + 16)[0]
                for i in range(n):
                    e = o + 32 + i * 40
                    if e + 40 > o + size: break
                    x, y, z = struct.unpack_from(">3f", d, e + 4)
                    mj, mn, oid = struct.unpack_from(">HHH", d, e + 32)
                    out.append(dict(index=i, div=div, x=x, y=y, z=z, model=(mj, mn), rare=mn == 2, object=oid))
            o += size
        if out: break
    return out

def chest_flags(major, minor):
    """Each chest's OPENED flag (FLD_GET_TBOX_FLAG = FUN_141067E40 -> FUN_141066C20): FLDDNGPACK.FTD (Palaces 150+; loaded at
    static 0x1429008F8) lists per (major - 150) an entry per minor at list + (minor + 1) * 0x10 whose u16 at +2 indexes a 0xA0-byte
    record of FLDOBJFLAG.FTD (static 0x1429008B8): 10 x {u32 flag, u16 contents (DATTBOX.FTD row), …}. BE on disk."""
    pack = open(os.path.join(FTD_DIR, "FLDDNGPACK.FTD"), "rb").read()
    obj = open(os.path.join(FTD_DIR, "FLDOBJFLAG.FTD"), "rb").read()
    u = major - 150
    if not 0 <= u < struct.unpack_from(">H", pack, 0x0E)[0]: return []
    lst = struct.unpack_from(">I", pack, 0x10 + u * 4)[0]
    if minor >= struct.unpack_from(">I", pack, lst + 8)[0]: return []
    idx = struct.unpack_from(">H", pack, lst + (minor + 1) * 0x10 + 2)[0]
    rec = struct.unpack_from(">I", obj, 0x10)[0] + 0x10 + idx * 0xA0
    return [dict(flag=struct.unpack_from(">I", obj, rec + i * 16)[0], contents=struct.unpack_from(">H", obj, rec + i * 16 + 4)[0]) for i in range(10)]

if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "stats"
    if cmd == "field": field(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]) if len(sys.argv) > 4 else 0)
    elif cmd == "sheet":
        for kind in ("PARTS", "ICON"):
            for r in sheet_records(kind, int(sys.argv[2]), int(sys.argv[3])): print(kind, r)
    elif cmd == "stats":
        c = collections.Counter()
        for p in glob.glob(os.path.join(BASE, "ICON_1[5-6]?_*.BIN")):
            a, b = map(int, os.path.basename(p)[5:-4].split("_"))
            for r in sheet_records("ICON", a, b): c[TYPE_NAMES.get(r["type"], "type %d" % r["type"])] += 1
        for k, v in c.most_common(): print("%5d  %s" % (v, k))
    elif cmd == "chests":
        total = 0
        for r in rows():
            if not (150 <= r["major"] <= 169) or r["div"]: continue
            cs = fbn_chests(r["major"], r["minor"])
            if not cs: continue
            fl = chest_flags(r["major"], r["minor"])
            for c in cs:
                f = fl[c["index"]]["flag"] if c["index"] < len(fl) else 0
                total += 1
                print("F%d_%d chest %d  %-6s (%6.0f, %5.0f, %6.0f)  model %d_%d  object %04X  opened flag %08X" % (
                    r["major"], r["minor"], c["index"], "rare" if c["rare"] else "common", c["x"], c["y"], c["z"], *c["model"], c["object"], f))
        print(total, "chests in the Palaces (FBN block 9)")
    elif cmd == "chest-icons":
        n = found = 0
        for p in sorted(glob.glob(os.path.join(BASE, "ICON_1[5-6]?_*.BIN"))):
            a, b = map(int, os.path.basename(p)[5:-4].split("_"))
            for r in sheet_records("ICON", a, b):
                if r["type"] not in (17, 26): continue
                n += 1; o = owner((a, b), r)
                if o: found += 1
                print("sheet %d_%d floor %d (%4.0f, %4.0f) flag %08X -> %s" % (a, b, r["floor"], r["x"], r["y"], r["flag"],
                      "F%d_%d (%.0f, %.0f)" % (o[0]["major"], o[0]["minor"], o[1], o[2]) if o else "no field floor there"))
        print(found, "of", n, "chest icons placed on a field's floor")
