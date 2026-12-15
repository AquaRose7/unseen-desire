#!/usr/bin/env python3
"""OPEN DOORS for the walk map (plan database\\plans\\2026-11-13-door-leaves.md; Haru, 2026-11-13: the moving collision's "doors left out" rule
changed - a door's SHUT pose stays out, its OPEN poses go in).

Every door laid out in a Palace field (action_hits.is_door_layout - the moving collision leaves these out), its model's collision in every pose
(movable_collision's reader), placed in field coordinates the way movable_collision.field_moving places a moving model. A pose that differs
from the laid-out (shut) one is an OPEN pose: 151_11's double door m051_106door, pose 4, stands both leaves 2.85 m out of the wall - the
stick walk stopped 42 cm off them four times on the night of 2026-11-13, where the walk map had open floor. Written per door: the laid-out
pose -1 (the mod checks the live door's place against it; never added to the map) and the open poses; a door with no open pose, or whose
animations cannot be read, is not written.

  python door_leaves.py --field D151_011        one field: its doors, their models, the open poses' boxes
  python door_leaves.py --write <door_leaves.bin>   every Palace field

door_leaves.bin (little-endian), as movable.bin with its own magic: "P5DL", u32 entries; entry = u16 field major, u16 minor, u16 id (room key x
1600 + resId, the live door list's), u16 model major, u16 model minor, u16 pose count, then per pose: i32 animation (-1 = as laid out), u32
triangles, 9 f32 each."""
import contextlib, glob, io, os, struct, sys
import gfs_collision as g
import dungeon_map as dm
import action_hits as ah
import movable_collision as mc

OPEN_CM = 5.0   # a pose whose corners all lie within this of the laid-out pose's is shut


def differs(a, b):
    if len(a) != len(b): return True
    return any(abs(x - y) > OPEN_CM for ta, tb in zip(a, b) for x, y in zip(ta, tb))


BODY_LO, BODY_HI = 20.0, 180.0   # the band a body meets, above the door's own floor
HALF_STRIP = 30.0                 # a body-wide strip: 60 cm
CELL = 5.0


def _plan_cells(tris, y0):
    """The 5 cm plan cells a pose's triangles fill at body height (a wall is a line of cells, a leaf a thin box)."""
    cells = set()
    for t in tris:
        ys = (t[1], t[4], t[7])
        if max(ys) < y0 + BODY_LO or min(ys) > y0 + BODY_HI: continue
        a, b, c = t[0:3], t[3:6], t[6:9]
        # sampled by the 3D edges: a tall, narrow wall triangle needs its height covered too, or the band falls between the rows
        edge = max(sum((p[k] - q[k]) ** 2 for k in range(3)) ** 0.5 for p, q in ((a, b), (b, c), (c, a)))
        n = max(1, int(edge / (CELL * 0.8)) + 1)
        for i in range(n + 1):
            for j in range(n + 1 - i):
                u, v = i / n, j / n
                w = 1 - u - v
                y = a[1] * w + b[1] * u + c[1] * v
                if y < y0 + BODY_LO - 1 or y > y0 + BODY_HI + 1: continue
                x = a[0] * w + b[0] * u + c[0] * v
                z = a[2] * w + b[2] * u + c[2] * v
                cells.add((int(x // CELL), int(z // CELL)))
    return cells


def doorway(laid):
    """The doorway of a door as laid out: its centre, its width axis (the plan's long axis), the crossing axis and the depth along it."""
    pts = [(t[k], t[k + 2]) for t in laid for k in (0, 3, 6)]
    cx = sum(p[0] for p in pts) / len(pts); cz = sum(p[1] for p in pts) / len(pts)
    sxx = sum((p[0] - cx) ** 2 for p in pts); szz = sum((p[1] - cz) ** 2 for p in pts); sxz = sum((p[0] - cx) * (p[1] - cz) for p in pts)
    import math
    ang = 0.5 * math.atan2(2 * sxz, sxx - szz)
    w = (math.cos(ang), math.sin(ang)); n = (-w[1], w[0])
    along = [(p[0] - cx) * n[0] + (p[1] - cz) * n[1] for p in pts]
    width = [(p[0] - cx) * w[0] + (p[1] - cz) * w[1] for p in pts]
    # the centre of the box, not of the vertices
    mid_n = (max(along) + min(along)) / 2; mid_w = (max(width) + min(width)) / 2
    c = (cx + n[0] * mid_n + w[0] * mid_w, cz + n[1] * mid_n + w[1] * mid_w)
    return c, w, n, max(along) - min(along)


def doorway_clear(tris, laid, floor_y):
    """Is a body-wide strip straight through the door's middle free of this pose's collision at body height above the FLOOR it stands on (its
    layout node's height)? (The SHUT pose must say no.) Measured from the door's own lowest point first: Kaneshiro's lock doors M054_104 reach 2.88 m
    under the floor, the band fell below it, and pose 10 - a panel from the floor to 4.18 m - passed as open, walling 154_2's way to the Banker
    Passageway in the all-doors-open sweep (2026-11-13)."""
    y0 = floor_y
    c, w, n, depth = doorway(laid)
    cells = _plan_cells(tris, y0)
    reach = depth / 2 + 40
    t = -reach
    while t <= reach:
        for o in (-HALF_STRIP, -HALF_STRIP / 2, 0.0, HALF_STRIP / 2, HALF_STRIP):
            x = c[0] + n[0] * t + w[0] * o; z = c[1] + n[1] * t + w[1] * o
            if (int(x // CELL), int(z // CELL)) in cells: return False
        t += CELL / 2
    return True


_verdict = {}   # (model, animation) -> clear on every door of the model (for --verdicts)
_by_rise = {}   # (model, its lowest point over its floor) -> {animation: clear?}
_shut_clear = []  # doors whose SHUT pose leaves the doorway's middle free (the check's sanity: should be none)

ACTIONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "palace_actions.txt")
_leads = None


def leads_elsewhere(field, door_id):
    """A door that loads another field (palace_actions.txt: the door id in the 11th column only on doors with a destination): the walk map seals it
    already (link_doors), and using it changes the field - its leaves never stand open while he walks this one. Left out: in the all-doors-open sweep
    151_2's door to 152_1 lost every link, its own point boxed in by its leaves."""
    global _leads
    if _leads is None:
        _leads = set()
        for line in open(ACTIONS, encoding="utf-8"):
            p = line.split()
            if len(p) >= 11 and p[10].lstrip("-").isdigit(): _leads.add((p[0], int(p[10])))
    return (field, door_id) in _leads


def walls_only(tris):
    """A leaf is WALLS: a door box's top and bottom faces would be floor to the walk map - in a doorway the static map has no floor, they made new
    walkable cells (151_2's door to 152_1, the sweep of 2026-11-13). Kept: triangles within 45 degrees of upright."""
    out = []
    for t in tris:
        ux, uy, uz = t[3] - t[0], t[4] - t[1], t[5] - t[2]
        vx, vy, vz = t[6] - t[0], t[7] - t[1], t[8] - t[2]
        nx, ny, nz = uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx
        n = (nx * nx + ny * ny + nz * nz) ** 0.5
        if n > 1e-6 and abs(ny) < 0.7071 * n: out.append(t)
    return out


def field_doors(map_name):
    """[(id, (model major, minor), node name, [(-1, laid-out triangles), (animation, open triangles) ...])] for one Palace field (Dmmm_nnn)."""
    rooms, step = dm.read_map(os.path.join(dm.EXTRACT, "FIELD", "MAP", map_name + ".MAP"))
    res = []
    for r in rooms:
        for name, (mj, mn), m, res_id in mc.layout_matrices(r["model"]):
            if mj is None or res_id is None or not ah.is_door_layout(name, (mj, mn)): continue
            with contextlib.redirect_stdout(io.StringIO()):
                try: poses = mc.model_poses(mj, mn)
                except Exception: poses = None      # animations this reader cannot step over
            if not poses:
                # no readable animation: its SHUT shape still (fixed_layouts.laid_out_tris needs none) - a sealed door is a wall while a prompt names
                # it sealed (MovingCollision.SealedDoors): Futaba's "Sealed Large Door" (model 55_022) had no data and routes went through it (2026-11-13)
                import fixed_layouts
                laid0 = fixed_layouts.laid_out_tris(mj, mn)
                if not laid0: continue
                poses = [(-1, laid0)]
            placed = {}
            for anim, tris in poses:                 # field_moving's placement, line for line
                ft = []
                for t in tris:
                    corners = [g.xf(m, t[k * 3:k * 3 + 3]) for k in range(3)]
                    if r["model"] in dm.TURNED: corners = [(x, z, -y) for x, y, z in corners]
                    ft.append(tuple(c for p in corners for c in p))
                placed[anim] = dm.place(ft, r["gx"], r["gy"], r["turns"], 1, step)
            laid = placed.get(-1)
            if not laid: continue
            # the floor it stands on: its layout node's own height, placed as its triangles are
            origin = g.xf(m, (0.0, 0.0, 0.0))
            if r["model"] in dm.TURNED: origin = (origin[0], origin[2], -origin[1])
            floor_y = dm.place([tuple(origin) * 3], r["gx"], r["gy"], r["turns"], 1, step)[0][1]
            # an OPEN pose only where the doorway's middle is free in it: Kamoshida's door M051_100 "opens" by 40 cm in its file, and a pose that
            # still stood across the doorway would wall an open door - the very harm the old rule kept out. Decided per DOOR (a model's doors can
            # stand on different floors relative to their bodies), recorded per model for --verdicts.
            # the same for every door of the model standing as high over its floor (the check is the door's own axes): cached on that
            rise = round(min(min(t[1], t[4], t[7]) for t in laid) - floor_y)
            if (mj, mn, rise) not in _by_rise:
                _by_rise[(mj, mn, rise)] = {a: doorway_clear(t, laid, floor_y) for a, t in placed.items()}
            verdict = _by_rise[(mj, mn, rise)]
            for a, v in verdict.items(): _verdict[(mj, mn, a)] = _verdict.get((mj, mn, a), v) and v
            if verdict.get(-1): _shut_clear.append("%s %s id %d (model %d_%03d)" % (map_name, name, r.get("k", 0) * 1600 + res_id, mj, mn))
            opened = [(a, walls_only(t)) for a, t in placed.items() if a != -1 and differs(t, laid) and verdict[a]]
            door_id = r.get("k", 0) * 1600 + res_id
            # EVERY readable door keeps its shut pose: a walk that ends at a shut door stops outside its body (FieldNavigator.ShutDoorBody) - Kaneshiro's
            # bank door held the stick walk 31 cm short of a stop inside it. Its open poses only where it stays in the field.
            if leads_elsewhere("F" + map_name[1:], door_id): opened = []
            res.append((door_id, (mj, mn), name, [(-1, walls_only(laid))] + sorted(opened)))
    return res


def main():
    a = sys.argv[1:]
    if a[:1] == ["--field"]:
        for rid, mid, name, poses in field_doors(a[1]):
            print("%s id %d model %d_%03d" % (name, rid, *mid))
            for anim, tris in poses: print("  pose %2d: %4d triangles  %s" % (anim, len(tris), mc.box(tris)))
    elif a[:1] == ["--write"]:
        entries = []
        for mp in sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP"))):
            mn = os.path.basename(mp)[:8]
            for rid, mid, name, poses in field_doors(mn):
                entries.append((int(mn[1:4]), int(mn[5:8]), rid, mid, poses))
        with open(a[1], "wb") as f:
            f.write(b"P5DL" + struct.pack("<I", len(entries)))
            for major, minor, rid, (mj, mi), poses in entries:
                f.write(struct.pack("<HHHHHH", major, minor, rid, mj, mi, len(poses)))
                for anim, tris in poses:
                    f.write(struct.pack("<iI", anim, len(tris)))
                    for t in tris: f.write(struct.pack("<9f", *t))
        models = {e[3] for e in entries}
        opening = [e for e in entries if any(k >= 0 for k, _ in e[4])]
        print("%d doors (%d with open poses) in %d fields, %d door models -> %s" % (len(entries), len(opening), len({(e[0], e[1]) for e in entries}), len(models), a[1]))
    elif a[:1] == ["--verdicts"]:
        # every door model's poses: shut (blocks its doorway, as it must), open (the middle free: written), or neither (left out)
        for mp in sorted(glob.glob(os.path.join(dm.EXTRACT, "FIELD", "MAP", "D1[5-8]?_*.MAP"))):
            field_doors(os.path.basename(mp)[:8])
        by_model = {}
        for (mj, mn, anim), clear in sorted(_verdict.items()): by_model.setdefault((mj, mn), []).append((anim, clear))
        for (mj, mn), v in sorted(by_model.items()):
            print("M%03d_%03d  poses with the middle free on every door: %s" % (mj, mn, [p for p, c in v if c and p != -1]))
        print("doors whose SHUT pose leaves the middle free (should be none): %d" % len(_shut_clear))
        for s in _shut_clear: print("   " + s)
    else:
        print(__doc__)


if __name__ == "__main__":
    main()
