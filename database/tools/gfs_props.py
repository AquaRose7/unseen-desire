"""Named PROPS in a field model with their positions: python gfs_props.py <file.GFS> > props.txt
Scans node headers (u16 len + name + u32 hash + translation(3f) + quaternion(4f) + scale(3f)).
The tree is not parsed, so each node's translation is LOCAL: a node under a Z-up group (the
same -90 deg X rotation as atari_root) reads (x, depth, height); a node under a Y-up group reads
(x, height, z). BOTH readings are printed; the consumer keeps the one that lands on walkable
ground (walkgrid / WalkMap). Effects, masks, positions markers and generic names are dropped."""
import struct, re, math, sys
d = open(sys.argv[1], "rb").read()
SKIP = re.compile(r"^(rain_mask|fe0|ffect|odel|e_pos|Box\d|Plane\d|Line\d|Sky|gw|Dm_|Dummy|cam_|atari|coarm|obj_hit|ground|floor|road|line|main_road|shadow|far_|edge|rf_|mw_|mr_|m009_|m500|f009_002_0$)", re.I)
seen = set()
for m in re.finditer(rb"[A-Za-z][A-Za-z0-9_\-]{2,40}", d):
    s0 = m.start() - 2
    if s0 < 0 or struct.unpack_from(">H", d, s0)[0] != m.end() - m.start(): continue
    o = m.end() + 4
    if o + 40 > len(d): continue
    t = struct.unpack_from(">3f", d, o); q = struct.unpack_from(">4f", d, o+12); sc = struct.unpack_from(">3f", d, o+28)
    if not all(math.isfinite(v) for v in t+q+sc) or abs(sum(v*v for v in q) - 1) > 0.01 or not all(0.01 < abs(v) < 1000 for v in sc): continue
    name = m.group().decode()
    if SKIP.match(name) or (name, t) in seen: continue
    seen.add((name, t))
    # candidate A: Y-up (x, y, z) as is; candidate B: Z-up local -> world (x, z, -y)
    print("%s\t%.0f\t%.0f\t%.0f\t%.0f\t%.0f\t%.0f" % (name, t[0], t[1], t[2], t[0], t[2], -t[1]))
