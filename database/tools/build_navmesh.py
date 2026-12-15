"""Batch: every field model's collision triangles -> p5r.accessibility\navmesh\Fmmm_nnn.tri
  python build_navmesh.py [filter] [--out DIR] [--objects]
  --out: a STAGING folder (sweep it with walktest before copying into the shipped navmesh folder).
  --objects: ALSO the field's placed objects (FBN block 18) and its placed models with their own collision
  (placed_objects.py). NOT used for the shipped maps (2026-10-18): the real world's furniture is in the field's own
  collision already (1,152 of 1,170 placed models carry none), and the 18 that do came out misplaced - a planter 5.7 m up,
  two standing in F002_005's sitting spots (walktest sweep: its entrances on open ground 23 -> 19).
File = b"P5NV", u32 triangleCount, then 9 little-endian f32 per triangle (ax ay az bx by bz cx cy cz),
world coordinates (cm). One file per FIELD (all divisions and floors; the mod separates them by
height at runtime). Source: MODEL\FIELD_TEX\Fmmm_nnn_K.GFS, node with property fldCollisObj
(COLLISION_RESEARCH.md). Prefers the _0 model; falls back to the other suffixes."""
import glob, os, re, struct, sys, io, contextlib
from gfs_collision import load
import placed_objects
SRC = r"D:\P5R_Extracted\BASE\MODEL\FIELD_TEX"
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh")
args = sys.argv[1:]
if "--out" in args: i = args.index("--out"); OUT = args[i + 1]; del args[i:i + 2]
OBJECTS = "--objects" in args
args = [a for a in args if a != "--objects"]
os.makedirs(OUT, exist_ok=True)
flt = args[0] if args else ""
# Fields whose collision is authored Z-up with the -90 deg X turn on an ANCESTOR node gfs_collision.py does not read
# (RE_FINDINGS §57a). Only runtime overworld fields belong here — Palace ROOM models (the F057 set) stay as shipped and
# are turned by build_dungeon_navmesh.py / dungeon_map.TURNED. Evidence 2026-09-28: F005_001 (Kichijoji) 0 of 135 FBN
# positions on floor as shipped, 124 turned; every other overworld field with FBN data tested fine as shipped.
TURNED = {"F005_001"}
fields = {}
for p in glob.glob(os.path.join(SRC, "F*_*_*.GFS")):
    m = re.match(r"(F\d{3}_\d{3})_(\d+)\.GFS$", os.path.basename(p), re.I)
    if m and flt in m.group(1): fields.setdefault(m.group(1).upper(), []).append((int(m.group(2)), p))
done = empty = failed = objects = 0
for name, files in sorted(fields.items()):
    tris = []
    for _, p in sorted(files):
        try:
            with contextlib.redirect_stdout(io.StringIO()): nodes = load(p)
        except SystemExit:
            nodes = []
        except Exception as e:
            nodes = []; failed += 1; print(name, "PARSE FAIL", os.path.basename(p), e)
        for n in nodes:
            for v, tr, mat in n["meshes"]:
                for a, b, c in tr: tris.append(v[a] + v[b] + v[c])
        if tris: break
    if not tris: empty += 1; continue
    if name in TURNED:                              # (x, y, z) -> (x, z, -y)
        tris = [tuple(c for k in range(3) for c in (t[k * 3], t[k * 3 + 2], -t[k * 3 + 1])) for t in tris]
    # placed in WORLD coordinates (the FBN's), so after the turn; the REAL WORLD's own fields only (major < 50): the Palace
    # room models (F050-F062) carry FBN data too, and build_dungeon_navmesh.py adds the objects when it places them
    if OBJECTS and int(name[1:4]) < 50:
        extra = placed_objects.field_object_tris(int(name[1:4]), int(name[5:8])) + placed_objects.field_layout_tris(name)
        objects += bool(extra); tris += extra
    with open(os.path.join(OUT, name + ".tri"), "wb") as f:
        f.write(b"P5NV" + struct.pack("<I", len(tris)))
        for t in tris: f.write(struct.pack("<9f", *t))
    done += 1
print("fields %d: written %d (%d with placed objects), no collision %d, parse failures %d -> %s" % (len(fields), done, objects, empty, failed, os.path.abspath(OUT)))
