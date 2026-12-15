#!/usr/bin/env python3
"""A PALACE's SCRIPTED BARRIERS: placed objects (FBN block 18) too big for the walk map (placed_objects.object_tris leaves out the
puzzles' moving parts) whose collision a field script takes away and, in the same block, sets a flag — Kaneshiro's electric fences
(the night of 2026-11-11, RE_FINDINGS §122): D03_09_ELEC_OFF_01 / 02 lower the posts 64105 - 64108 (FLD_OBJ_MODEL_COLLIS(…, 0),
FLD_MODEL_ANIM) and set 10912, or 64101 - 64104 and set 10913; the field loads them lowered by those flags. 154_8's sensors: the hit's
procedure sets 7458 and calls the two that lower twelve panels (taken() follows the calls). While its flag is clear such
an object is a WALL (FieldNavigator.MapFor): the walk map had the vault's fence open, and the auto walk railed Joker through it to the
Golden Pig — inside, every way out was the fence.

Each object's wall is the footprint of its own collision (OBJECT\\Mmmm_nnn.GMD's atari meshes: M200_008 is a 540 x 40 cm panel), placed
by its position and rotation. Writes navmesh/fences.txt, LF: "F154_009 10912 ax az bx bz cx cz dx dz y" (corners A B C D: A-B one long
side, C-D the other; y its floor).
Usage: python fences.py [--write] [filter]     (filter: stem prefixes, comma-separated; as shipped: --write F154_003,F154_008,F154_009 --layouts=F154_003:92 — 154_3's lattice gate
(a laid-out model, opened by the card reader behind it, 7466; Haru stood at it, 2026-11-11), the vault's three fences, 154_8's sensor
panels (7458) and 154_3's two guard-room panels, which its trap event RAISES (FSCR0154_003_160, 7260; read from the event scripts too) and
the second camera box lowers (7265 / 7266): every state walked live. Found, not checked: 155_4, 155_7, 156_7.)"""
import contextlib
import glob
import io
import math
import os
import re
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gfs_collision as g  # noqa: E402
from placed_objects import object_tris, OBJECTS  # noqa: E402
from walkin_exits import EX, procedures  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "fences.txt")
HANDLE = re.compile(r"\b(\w+) = FLD_OBJ_CNV_RESHND\((\d+)\);")
OFF = re.compile(r"FLD_OBJ_MODEL_COLLIS\((\w+), 0\)")
OFF_INLINE = re.compile(r"FLD_OBJ_MODEL_COLLIS\(FLD_OBJ_CNV_RESHND\((\d+)\), 0\)")
CALL = re.compile(r"(\w+)\(\);")
RAISE = re.compile(r"FLD_MODEL_ANIM\((\w+), 1, ")
LOWER = re.compile(r"FLD_MODEL_ANIM\((\w+), 0, ")
RAISE_INLINE = re.compile(r"FLD_MODEL_ANIM\(FLD_OBJ_CNV_RESHND\((\d+)\), 1, ")
SCRIPTS = os.path.join(os.environ.get("TEMP", "."), "p5r_fscr")


def event_procedures(major, minor):
    """{name: body} of the field's EVENT scripts (SCRIPT\\FIELD\\FSCRmmmm_nnn_*.BF, BASE and EN): 154_3's trap events raise its guard-room
    panels there (FSCR0154_003_160: FLD_MODEL_ANIM(…, 1, …), BIT_ON(7260))."""
    from walkin_exits import BF_DECOMPILER
    out = {}
    os.makedirs(SCRIPTS, exist_ok=True)
    for src in sorted(glob.glob(os.path.join(EX, "*", "SCRIPT", "FIELD", "FSCR%04d_%03d_*.BF" % (major, minor)))):
        flow = os.path.join(SCRIPTS, os.path.basename(src)[:-3] + ".flow")
        if not os.path.exists(flow):
            import subprocess
            subprocess.run([BF_DECOMPILER, src, flow], capture_output=True)
        if os.path.exists(flow):
            text = open(flow, encoding="utf-8", errors="replace").read()
            out.update(re.findall(r"void (\w+)\(\)\s*\{(.*?)\n\}", text, re.S))
    return out


def raised(text, handles):
    """The PLACED object ids (64000 on) a piece of script RAISES (animation 1: the guard-room panels going up; 0 lowers them). Not a laid-out
    model's resId: 154_3's lattice gate OPENS with animation 1 (D03_FENCES_BACK)."""
    return {o for o in {handles[v] for v in RAISE.findall(text) if v in handles} | {int(i) for i in RAISE_INLINE.findall(text)} if o >= 64000}


def layout_objects(major, minor):
    """{resId: ((model major, minor), world (x, y, z), facing (nx, nz))} of the field's LAID-OUT models (fldLayoutOfModel), placed and turned
    with their rooms as palace_actions places its doors. A script names one by its resId (FLD_OBJ_CNV_RESHND(92): 154_3's lattice gate) — the
    room's index x 1600 + the node's own resId, as movable_collision keys it: 154_5's vault wall is FLD_OBJ_CNV_RESHND(3200) = room 2's resId 0."""
    import math
    import action_hits as ah
    import dungeon_map as dm
    mp = os.path.join(dm.EXTRACT, "FIELD", "MAP", "D%03d_%03d.MAP" % (major, minor))
    if not os.path.exists(mp):
        return {}
    rooms, step = dm.read_map(mp)
    out = {}
    for r in rooms:
        for name, mid, (x, y, z), (nx, ny, nz), res in ah.model_layouts(r["model"]):
            if res is None:
                continue
            if r["model"] in dm.TURNED:
                x, y, z, nx, ny, nz = x, z, -y, nx, nz, -ny
            wx, wy, wz = dm.place([(x, y, z, 0, 0, 0, 0, 0, 0)], r["gx"], r["gy"], r["turns"], 1, step)[0][:3]
            fx, _, fz = dm.place([(nx, 0, nz, 0, 0, 0, 0, 0, 0)], 60, 60, r["turns"], 1, step)[0][:3]
            ln = math.hypot(fx, fz) or 1
            out.setdefault(r.get("k", 0) * 1600 + res, (mid, (wx, wy, wz), (fx / ln, fz / ln)))
    return out


def taken(text, by_name, handles, depth=2):
    """The object ids whose collision a piece of script takes away: by a handle set in its procedure, inline, or in a procedure it calls
    (154_8's SENSOR_OFF_01 calls SENSOR_OFF_PROC_01 / 02, which lower the panels, and sets 7458 itself)."""
    up = raised(text, handles)
    out = [o for o in [handles[v] for v in OFF.findall(text) if v in handles] + [int(i) for i in OFF_INLINE.findall(text)] if o not in up]
    # LOWERED by its animation 0 (a placed panel: 154_3's camera-room pair 64121 / 64122, D03_03_CAMERA_OFF_03 - their collision rebuilt in the lowered
    # pose, never taken away; raised with animation 1 by the trap event e259_045, 7258). Haru, 2026-11-24: "the blue laser ... prevent the player from moving"
    out += [o for o in {handles[v] for v in LOWER.findall(text) if v in handles} if o >= 64000 and o not in up and o not in out]
    if depth > 0:
        for c in CALL.findall(text):
            body = by_name.get(c)
            if body is not None:
                out += taken(body, by_name, {v: int(i) for v, i in HANDLE.findall(body)}, depth - 1)
    return out
FLAG = re.compile(r"BIT_ON\((\d+)\)")


def placed(stem):
    """{object id: (major, minor, position, quaternion)} of the field's FBN block 18 (44-byte rows; + 0x28 u16 the object id)."""
    path = os.path.join(EX, "BASE", "FIELD", "DATA", stem + ".FBN")
    if not os.path.exists(path):
        return {}
    d = open(path, "rb").read()
    o, out = 0, {}
    while o + 16 <= len(d):
        t, _, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d):
            break
        if t == 18 and lo:
            n = struct.unpack_from(">i", d, o + 16)[0]
            for i in range(n):
                e = o + 32 + i * 44
                if e + 44 > o + size:
                    break
                major, minor, oid = struct.unpack_from(">HHH", d, e + 36)
                out[oid] = (major, minor, struct.unpack_from(">3f", d, e + 8), struct.unpack_from(">4f", d, e + 20))
        o += size
    return out


def raw_tris(major, minor):
    """The model's collision triangles, unfiltered (object_tris drops the big ones)."""
    p = os.path.join(OBJECTS, "M%03d_%03d.GMD" % (major, minor))
    if not os.path.exists(p):
        return []
    try:
        with contextlib.redirect_stdout(io.StringIO()):
            nodes = g.load(p)
    except (SystemExit, Exception):
        return []
    return [verts[a] + verts[b] + verts[c] for n in nodes for verts, idx, _ in n["meshes"] for a, b, c in idx]


def blocks(body):
    """Every braced block of a body, and the body's own top level, as text."""
    out, stack = [], []
    for i, ch in enumerate(body):
        if ch == "{":
            stack.append(i)
        elif ch == "}" and stack:
            s = stack.pop()
            inner = body[s + 1:i]
            while re.search(r"\{[^{}]*\}", inner):
                inner = re.sub(r"\{[^{}]*\}", "", inner)
            out.append(inner)
    top = body
    while re.search(r"\{[^{}]*\}", top):
        top = re.sub(r"\{[^{}]*\}", "", top)
    return out + [top]


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F1")
    # laid-out models are written only where checked: "F154_003:92" (the lattice gate Haru stood at, 2026-11-11; its card reader is behind it)
    layouts_ok = set(next((a.split("=", 1)[1].split(",") for a in sys.argv[1:] if a.startswith("--layouts=")), []))
    rows = []
    for htb in sorted({h for f in flt.split(",") for h in glob.glob(os.path.join(EX, "BASE", "FIELD", "HIT", f + "*_00.HTB"))}):
        stem = os.path.basename(htb)[:-4]
        major, minor = int(stem[1:4]), int(stem[5:8])
        if not 150 <= major < 190 or minor >= 51:
            continue
        by_index, by_name = procedures(stem)
        objects = placed(stem)
        if not by_name or not objects:
            continue
        by_name = {**event_procedures(major, minor), **by_name}
        laid = None
        # what RAISES each object, and with which flag: a barrier with none stands from the start (the vault's fences)
        ups = {}
        for name, body in by_name.items():
            handles = {v: int(i) for v, i in HANDLE.findall(body)}
            for blk in blocks(body):
                flags = set(FLAG.findall(blk))
                if len(flags) == 1:
                    for oid in raised(blk, handles):
                        ups.setdefault(oid, set()).add(int(next(iter(flags))))
        seen = set()
        for name, body in by_name.items():
            handles = {v: int(i) for v, i in HANDLE.findall(body)}
            every = blocks(body)
            for blk in every:
                flags = FLAG.findall(blk)
                gone = taken(blk, by_name, handles)
                # a block that lowers with no flag of its own: the flag its procedure sets at its top (154_3's CAMERA_OFF_03 lowers its pair inside
                # `if (BIT_CHK(7258) == 1)` and sets 7268 after it)
                if not flags and gone and blk is not every[-1]:
                    flags = FLAG.findall(every[-1])
                if len(set(flags)) != 1 or not gone:
                    continue
                flag = int(flags[0])
                for oid in gone:
                    if (oid, flag) in seen:
                        continue
                    if oid < 64000:
                        # a LAID-OUT model by its resId (154_3's lattice gate, 92): its collision across the facing, placed with its room
                        laid = laid if laid is not None else layout_objects(major, minor)
                        if oid not in laid:
                            continue
                        (lm, ln_), (x, y, z), (fx, fz) = laid[oid]
                        tris = raw_tris(lm, ln_)
                        if not tris:
                            continue
                        seen.add((oid, flag))
                        xs = [v for t in tris for v in t[0::3]]; zs = [v for t in tris for v in t[2::3]]
                        wx, wz = -fz, fx          # its width: the model's x, across the facing; its thickness the model's z, along it
                        corners = [(x + wx * cx + fx * cz, 0, z + wz * cx + fz * cz) for cx, cz in
                                   ((min(xs), min(zs)), (max(xs), min(zs)), (min(xs), max(zs)), (max(xs), max(zs)))]
                        allowed = f"{stem[:8]}:{oid}" in layouts_ok
                        if allowed:
                            rows.append(f"{stem[:8]} {flag} " + " ".join(f"{c[0]:.0f} {c[2]:.0f}" for c in corners) + f" {y:.0f}")
                        print(f"{stem} {name}: LAID-OUT resId {oid} M{lm:03d}_{ln_:03d} at ({x:.0f}, {y:.0f}, {z:.0f}) gone with {flag}: "
                              + " ".join(f"({c[0]:.0f}, {c[2]:.0f})" for c in corners) + ("" if allowed else "  (not written: --layouts)"))
                        continue
                    if oid not in objects:
                        continue
                    om, on, (x, y, z), q = objects[oid]
                    if object_tris(om, on):
                        continue          # already in the walk map
                    tris = raw_tris(om, on)
                    if not tris:
                        continue
                    seen.add((oid, flag))
                    xs = [v for t in tris for v in t[0::3]]; zs = [v for t in tris for v in t[2::3]]
                    m = g.qmat(q, (x, y, z), (1, 1, 1))
                    corners = [g.xf(m, (cx, 0, cz)) for cx, cz in ((min(xs), min(zs)), (max(xs), min(zs)), (min(xs), max(zs)), (max(xs), max(zs)))]
                    # one row per flag that raises it (none: up from the start) — a wall while one of them is set and its own flag clear
                    for up in sorted(ups.get(oid, {0})):
                        rows.append(f"{stem[:8]} {flag} " + " ".join(f"{c[0]:.0f} {c[2]:.0f}" for c in corners) + f" {y:.0f}" + (f" {up}" if up else ""))
                    print(f"{stem} {name}: object {oid} M{om:03d}_{on:03d} at ({x:.0f}, {y:.0f}, {z:.0f}) gone with {flag}"
                          + (f", raised with {sorted(ups[oid])}" if oid in ups else "") + ": " + " ".join(f"({c[0]:.0f}, {c[2]:.0f})" for c in corners))
    print(len(rows), "barrier walls")
    if write:
        with open(OUT, "w", newline="\n") as f:
            f.write("# fences.py --write: field, the flag that takes the barrier away, its wall's corners A B C D (x z; A-B one long side, C-D the"
                    " other), its floor y, and the flag that RAISES it if one does — a wall while that one is set (or there is none) and the first"
                    " is clear (FieldNavigator.MapFor)\n")
            f.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
