"""Every Palace door (the game's laid-out door models, as door_leaves.py finds them) against the scanner's door rows (palace_actions.txt):
  - a scanner door with no frame within 100 cm: the mod cannot read its state live (the old learning only; a walk never stops at it shut)
  - a frame with no scanner door within 100 cm: a door the lists do not have
  - a model whose own origin (where the game's door list puts it) is over 300 cm from its frame's middle: DoorMatch.Same cannot pair them
  - wide doors (half width over 120 cm): crossed only through their own width now
Run from database\\tools (imports its neighbours). Usage: python door_audit.py [D153] (a prefix filter)"""
import contextlib, glob, io, math, os, sys
sys.path.insert(0, os.getcwd())
import gfs_collision as g
import dungeon_map as dm
import action_hits as ah
import movable_collision as mc
import fixed_layouts

REPO = os.path.dirname(os.path.dirname(os.getcwd()))
DOOR_ACTIONS = {16, 37, 39, 43, 45, 46}
flt = sys.argv[1] if len(sys.argv) > 1 else "D1"
RADIUS = float(sys.argv[2]) if len(sys.argv) > 2 else 150.0

rows = {}
for line in open(os.path.join(REPO, "p5r.accessibility", "navmesh", "palace_actions.txt"), encoding="utf-8"):
    p = line.split()
    if len(p) < 6 or not p[0].startswith("F") or int(p[1]) not in DOOR_ACTIONS: continue
    rows.setdefault(p[0], []).append((float(p[2]), float(p[3]), float(p[4]), int(p[1])))

totals = dict(fields=0, frames=0, rows=0, row_unmatched=0, frame_unlisted=0, far_origin=0, wide=0)
problems = []
for mp in sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-6]?_*.MAP"))):
    name = os.path.basename(mp)[:8]
    if not name.startswith(flt): continue
    field = "F" + name[1:]
    try:
        rooms, step = dm.read_map(mp)
    except Exception as e:
        problems.append(f"{field}: map unreadable ({e})"); continue
    frames = []
    for r in rooms:
        for nm, (mj, mn), m, res_id in mc.layout_matrices(r["model"]):
            if mj is None or res_id is None or not ah.is_door_layout(nm, (mj, mn)): continue
            with contextlib.redirect_stdout(io.StringIO()):
                tris = fixed_layouts.laid_out_tris(mj, mn)
            if not tris: continue
            ft = []
            for t in tris:
                corners = [g.xf(m, t[k * 3:k * 3 + 3]) for k in range(3)]
                if r["model"] in dm.TURNED: corners = [(x, z, -y) for x, y, z in corners]
                ft.append(tuple(c for pt in corners for c in pt))
            laid = dm.place(ft, r["gx"], r["gy"], r["turns"], 1, step)
            origin = g.xf(m, (0.0, 0.0, 0.0))
            if r["model"] in dm.TURNED: origin = (origin[0], origin[2], -origin[1])
            o = dm.place([tuple(origin) * 3], r["gx"], r["gy"], r["turns"], 1, step)[0]
            xs = [t[k] for t in laid for k in (0, 3, 6)]; zs = [t[k] for t in laid for k in (2, 5, 8)]; ys = [t[k] for t in laid for k in (1, 4, 7)]
            mid = ((min(xs) + max(xs)) / 2, min(ys), (min(zs) + max(zs)) / 2)
            half = max(max(xs) - min(xs), max(zs) - min(zs)) / 2
            frames.append(dict(id=r.get("k", 0) * 1600 + res_id, model=f"{mj}_{mn:03d}", node=nm, mid=mid, half=half, origin=(o[0], o[1], o[2])))
    if not frames and field not in rows: continue
    totals["fields"] += 1
    totals["frames"] += len(frames)
    fr = rows.get(field, [])
    totals["rows"] += len(fr)
    for (x, y, z, act) in fr:
        if not any(abs(f["mid"][0] - x) < RADIUS and abs(f["mid"][2] - z) < RADIUS and abs(f["origin"][1] - y) < 300 for f in frames):
            totals["row_unmatched"] += 1
            near = min(frames, key=lambda f: math.hypot(f["mid"][0] - x, f["mid"][2] - z), default=None)
            d = math.hypot(near["mid"][0] - x, near["mid"][2] - z) if near else -1
            problems.append(f"{field}: scanner door (action {act}) at ({x:.0f},{y:.0f},{z:.0f}) has no frame within 1 m (nearest {d:.0f} cm{', ' + near['node'] if near else ''})")
    for f in frames:
        if not any(abs(f["mid"][0] - x) < RADIUS and abs(f["mid"][2] - z) < RADIUS for (x, y, z, _) in fr):
            totals["frame_unlisted"] += 1
            problems.append(f"{field}: door model {f['node']} id {f['id']} at ({f['mid'][0]:.0f},{f['mid'][1]:.0f},{f['mid'][2]:.0f}) is in no scanner door row")
        od = math.hypot(f["origin"][0] - f["mid"][0], f["origin"][2] - f["mid"][2])
        if od > 400:
            totals["far_origin"] += 1
            problems.append(f"{field}: door {f['node']} id {f['id']}: the model's origin is {od:.0f} cm from its frame's middle (DoorMatch.Same allows 300)")
        if f["half"] > 120: totals["wide"] += 1

print(totals)
for p in problems: print(p)
