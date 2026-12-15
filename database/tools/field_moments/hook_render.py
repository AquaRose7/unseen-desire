r"""Draw the SPECIAL grappling hooks (special_hooks.py's JSON) for writing their descriptions.

  python -X utf8 hook_render.py <hooks.json> <out dir> [--id 101,403] [--bare]

Each hook: Joker (the thief, C0001_051) at its zone's centre (where he stands to fire it; else 3 m before the anchor), turned toward the
anchor, plays his own pack for it (AF0001_<n>, action 0 = MDL_ANIM 60) in the Palace field (render_moments.field_rows: the room sections,
their laid-out models, the placed objects). No camera file is known for these: the drawing's camera stands to the SIDE of the line from
Joker to the anchor, far enough back to hold both, looking at its middle - the motion is what a description needs."""
import json, math, os, sys
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.argv_saved = sys.argv
import render_moments as rm

CHAR = rm.CHAR


def look_quat(eye, target):
    """The game-space quaternion (x, y, z, w) of a camera at eye looking at target (it looks down its local -Z, up +Y)."""
    f = [target[i] - eye[i] for i in range(3)]
    n = math.sqrt(sum(v * v for v in f)) or 1.0
    Z = [-v / n for v in f]
    up = [0.0, 1.0, 0.0]
    X = [up[1] * Z[2] - up[2] * Z[1], up[2] * Z[0] - up[0] * Z[2], up[0] * Z[1] - up[1] * Z[0]]
    xn = math.sqrt(sum(v * v for v in X)) or 1.0
    X = [v / xn for v in X]
    Y = [Z[1] * X[2] - Z[2] * X[1], Z[2] * X[0] - Z[0] * X[2], Z[0] * X[1] - Z[1] * X[0]]
    m00, m01, m02 = X[0], Y[0], Z[0]
    m10, m11, m12 = X[1], Y[1], Z[1]
    m20, m21, m22 = X[2], Y[2], Z[2]
    tr = m00 + m11 + m22
    if tr > 0:
        s = math.sqrt(tr + 1.0) * 2
        return [(m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25 * s]
    if m00 > m11 and m00 > m22:
        s = math.sqrt(1.0 + m00 - m11 - m22) * 2
        return [0.25 * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s]
    if m11 > m22:
        s = math.sqrt(1.0 + m11 - m00 - m22) * 2
        return [(m01 + m10) / s, 0.25 * s, (m12 + m21) / s, (m02 - m20) / s]
    s = math.sqrt(1.0 + m22 - m00 - m11) * 2
    return [(m02 + m20) / s, (m12 + m21) / s, 0.25 * s, (m10 - m01) / s]


def shot_of(h):
    a = h["anchor"]
    z = h["zone"] or [a[0], a[1] - 800, a[2] + 300]
    dx, dz = a[0] - z[0], a[2] - z[2]
    yaw = math.degrees(math.atan2(dx, dz))                 # turned toward the anchor (the model faces +z at 0)
    mid = [(a[i] + z[i]) / 2 for i in range(3)]
    span = math.sqrt(dx * dx + dz * dz + (a[1] - z[1]) ** 2)
    hx, hz = dx / (math.hypot(dx, dz) or 1), dz / (math.hypot(dx, dz) or 1)
    side = [-hz, 0, hx]                                     # perpendicular, on the floor
    back = max(700.0, span * 1.1)
    eye = [mid[0] + side[0] * back, mid[1] + 150, mid[2] + side[2] * back]
    return {"name": f"hook_{h['id']}_{h['field']}", "camera": eye + look_quat(eye, mid), "fovy": 60.0, "together": True, "auto_frame": True, "follow": True,
            "people": {"joker": {"gmd": os.path.join(CHAR, "0001", "C0001_051_00.GMD"), "pos": z, "roty": yaw}},
            "plays": [{"who": "joker", "pack": h["pack"], "index": 60}], "residents": []}


def main():
    args = sys.argv[1:]
    hooks = json.load(open(args[0], encoding="utf-8"))
    out = os.path.abspath(args[1])
    want = set(int(x) for x in args[args.index("--id") + 1].split(",")) if "--id" in args else None
    by_field = defaultdict(list)
    for h in hooks:
        if h["anchor"] and h["pack"] and (want is None or h["id"] in want):
            by_field[h["field"]].append(h)
    bare = "--bare" in args          # Joker alone (no field): the Palace's walls can stand between any side camera and him
    for field, hs in sorted(by_field.items()):
        rows = [] if bare else rm.field_rows(field)[0]
        os.makedirs(os.path.join(out, field), exist_ok=True)
        rm.run_blender([], [shot_of(h) for h in hs], os.path.join(out, field), rows)


if __name__ == "__main__":
    main()
