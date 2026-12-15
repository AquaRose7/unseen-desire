#!/usr/bin/env python3
"""A PALACE's MOVES INSIDE ONE FIELD that no room model holds: hits whose script moves Joker to another place in the SAME field. Madarame's
paintings and Sayuri warps (nameless walk-ins, RE_FINDINGS section 117d) and the gallery's picture jumps the game prompts ("Jump In" /
"Jump Out" style actions of its own action table). The walk map and the route planner do not know them; written as route steps for the
mod. The word (Haru, 2026-11-04): a nameless walk-in is "Painting" when the developers named its procedure _PCT (a picture jumped into),
"Warp" otherwise; a prompted one keeps the game's own name ("@" in the file: the mod names it from the hit, as its scanner row).

A hit counts when its procedure (HTB + 0x1C) calls no field and every way through it makes ONE move, of the game's own kinds:
- FLD_PC_MODEL_SET_POS(var), var a position id the procedure sets: 153_7's D2_GMC_015_GOTO_2 { sVar25 = 2; D2_GMC_015_GOTO_N(); } ->
  FLD_PC_MODEL_SET_POS(sVar25). The game looks the id up in the field's FBN block 4 (0x24-byte rows: + 0x08 x y z, + 0x14 the facing,
  + 0x20 u16 the id; FUN_14F066B30 compares the id, not the index: C:\\p5r_re\\scripts\\set_pos_lookup_1104.out);
- FLD_PC_MODEL_REQ_ACTION(FLD_POS_GET_X_POS(var), ...): a jump to that position id (153_7's D02_PICTURE_1_IN { sVar21 = 12;
  D02_INTO_PICTURE(); }), or to literal coordinates;
- inside a hit that is a warp or a prompted action, Joker's model placed by hand (sVarN = FLD_PC_GET_RESHND(0), then
  FLD_MODEL_SET_TRANSLATE(sVarN, x, y, z, frames)): the last such place is where he ends (D02_MOVE_FallShip drops him onto the ship). A
  NAMELESS hit that only places the model by hand is a scene's (a boss battle, a story start) and is left out.
A body that is a chain "if (BIT_CHK(a) == 1 && BIT_CHK(b) == 0) { one move } else if (...) { one move } else { one move }" lands by the
story flags (the Sayuri warps, the gallery's paintings after its lever): every case is written, first match wins. Anything else (two
moves in a row, a move under some other test) is left out: silence beats a wrong way.

Madarame's Palace only by default (F153: Haru's word was for its warps). Other Palaces have prompted jumps of the same kind (Okumura's
arms 156_7 / 156_9, Shido's 159_11, 162_2): run with their filter to see them; they are not written until checked there.

Writes navmesh/palace_warps.txt, LF: field, hit, word, the trigger's centre, then the cases: a condition ("*" = always, or
"7123=1&7124=0") and the landing x y z each.
  "F153_007 0 Painting 591.0 1440.0 -874.0 * 467.9 374.7 -1177.4"
  "F153_007 8 @ -168.0 1166.0 -2094.0 * 36.5 1347.2 -2092.6"
  "F153_008 7 Warp -2702.0 1123.0 -2776.0 7091=1 -881.7 1100.0 -269.6 * 1663.2 523.1 -1618.4"
walktest --door-reach then moves the centre to a place to stand in the trigger and each landing onto the walk map (as for the walk-ins).
Usage: python palace_warps.py [--write] [filter] [--ducts=<prefixes>]     (filter: stem prefixes, comma-separated, default F153;
--write rewrites the whole file, so name every Palace it should keep: F153,F154; --ducts adds only the DUCTS of those Palaces — their
other prompted moves are not checked where they are played. The file as shipped since the night of 2026-11-11:
python palace_warps.py --write F153,F154 --ducts=F151,F152,F155,F156,F157,F158,F159,F160,F161,F162)"""
import glob
import os
import re
import struct
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import BF_DECOMPILER, CACHE, EX, hits, procedures  # noqa: E402
from palace_links import triggers  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "palace_warps.txt")
SET_POS = re.compile(r"FLD_PC_MODEL_SET_POS\((\w+)\)")
POS_GET = re.compile(r"FLD_POS_GET_X_POS\((\w+)\)")
CALL = re.compile(r"(\w+)\(\);")
NUM = r"(-?[\d.]+)f?"
PLACE = re.compile(rf"FLD_MODEL_SET_TRANSLATE\((\w+), {NUM}, {NUM}, {NUM}, \d+\)")
ACTION_AT = re.compile(rf"FLD_PC_MODEL_REQ_ACTION\({NUM}, {NUM}, {NUM}, \d+\)")
SUB_ACTION = 9
# A DUCT (the night of 2026-11-11: Kaneshiro's 154_3 arrival room is left only through two of them, and every route from it said "no walking route").
# Its mouth has two prompted hits, Crawl (13) outside and Emerge (14) inside, and the game moves Joker by one of two script styles:
# - the old helpers SYS_ratwalk_in / SYS_ratwalk_out (Kamoshida's, Futaba's, Okumura's): the hit's own procedure sets literals and calls the helper,
#   which places his model at variables (sfVar4 sfVar5 sfVar6 in, sfVar0 sfVar1 sfVar2 out) — by_hand resolves them from the caller;
# - the rat-walk library (RATWALK_LIGHT_MAIN -> RAT_SETUP_POSITION, Madarame's and later): a position id P of the FBN block 4 with its facing.
#   FLD_SET_DUCT_POS (FUN_14116A8A0, C:\p5r_re\scripts\duct_pos_1111.out) casts a line against the field's collision from WIDTH cm outside P
#   (default 150) to P, 80 cm up, and keeps the point it meets (P itself when it meets nothing): the DUCT POINT. Outside (subject mode 0) the
#   crawl puts him IN_CM (100) along the facing from it at P's height; inside, the emerge OUT_CM (150, or the caller's: 154_2's surveillance duct
#   100) back the other way, onto the ground. Read from RAT_SETUP_POSITION itself (RAT_LIB below), else left out. Measured live in 154_3 (the
#   night of 2026-11-11): duct B in at (-3638, 1008, 4809) twice and out at (-3638, 994, 4559), duct A out at (-4279, 855, 5699) and in at
#   (-4279, 850, 5949) — each within 1 cm of this rule (100 cm off from the script's numbers alone, the duct point being 64 - 99 cm out).
# - the helpers SYS_ratwalk_IN_auto / SYS_ratwalk_OUT_auto (Sae's 157, Shido's 159): the hit calls a setup (DUC_157_005_A_setup: the mouth
#   P, a quarter-turn facing, the out distance) and the helper. The crawl puts him ON P; the emerge runs FLD_SET_DUCT_POS from 100 cm
#   outside (width 0: the builtin's default) and puts him the out distance (default 200) outside the point it finds. Read from the field's
#   own helpers (AUTO_* below), else left out. Not measured live (no save reaches those Palaces).
CRAWL, EMERGE = 13, 14
NUMV = re.compile(r"\b(\w+) = (-?(?:0x[0-9A-Fa-f]+|[\d.]+))f?;")
PLACE_VAR = re.compile(r"FLD_MODEL_SET_TRANSLATE\((\w+), ([\w.-]+), ([\w.-]+), ([\w.-]+), \d+\)")
RAT_LIB = re.compile(
    r"(?P<x>\w+) = FLD_POS_GET_X_POS\((?P<id>\w+)\); (?P<y>\w+) = FLD_POS_GET_Y_POS\((?P=id)\); (?P<z>\w+) = FLD_POS_GET_Z_POS\((?P=id)\); "
    r"(?P<rot>\w+) = FLD_POS_GET_ROT\((?P=id)\); (?P=rot) = FLD_ADJUST_DEG_180\((?P=rot)\); (?P<back>\w+) = FLD_ADJUST_DEG_180\(\((?P=rot) \+ 180\)\); "
    r"if \((?P<wv>\w+) != 0\) \{ (?P<w>\w+) = (?P=wv); \} else \{ (?P=w) = (?P<wd>\d+); \} FLD_SET_DUCT_POS\((?P=x), (?P=y), (?P=z), (?P=back), (?P=w)\); "
    r"(?P<d>\w+) = (?P<incm>\d+); (?P=x) = \(FLD_GET_DUCT_POS\(0\) \+ \((?P=d) \* SIN\((?P=rot)\)\)\); (?P=z) = \(FLD_GET_DUCT_POS\(2\) \+ \((?P=d) \* COS\((?P=rot)\)\)\);"
    r".*?FLD_CHECK_SUBJECT_MODE\(\) == 1\) \{ if \((?P<ov>\w+) != 0\) \{ (?P=d) = (?P=ov); \} else \{ (?P=d) = (?P<od>\d+); \} \} "
    r"(?P<ox>\w+) = \(FLD_GET_DUCT_POS\(0\) \+ \((?P=d) \* SIN\((?P=back)\)\)\); (?P<oy>\w+) = FLD_MODEL_GET_Y_TRANSLATE\(\w+\); "
    r"(?P<oz>\w+) = \(FLD_GET_DUCT_POS\(2\) \+ \((?P=d) \* COS\((?P=back)\)\)\);")


def positions(stem):
    """{id: (x, y, z)} of the field's FBN block 4."""
    path = os.path.join(EX, "BASE", "FIELD", "DATA", stem + ".FBN")
    if not os.path.exists(path):
        return {}
    d = open(path, "rb").read()
    o = 0
    while o + 16 <= len(d):
        t, _, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d):
            break
        if t == 4 and lo:
            n = struct.unpack_from(">i", d, o + 16)[0]
            out = {}
            for i in range(n):
                e = o + 32 + i * 0x24
                if e + 0x24 > o + size:
                    break
                out[struct.unpack_from(">H", d, e + 0x20)[0]] = struct.unpack_from(">3f", d, e + 8)
            return out
        o += size
    return {}


def facings(stem):
    """{id: (dx, dz)} of the field's FBN block 4: the unit facing at + 0x14 / + 0x1C, as FLD_POS_GET_ROT turns it (sin, cos) — every duct mouth of
    154_2 and 154_3 has its Crawl hit behind it and its Emerge hit ahead (the night of 2026-11-11)."""
    path = os.path.join(EX, "BASE", "FIELD", "DATA", stem + ".FBN")
    if not os.path.exists(path):
        return {}
    d = open(path, "rb").read()
    o = 0
    while o + 16 <= len(d):
        t, _, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d):
            break
        if t == 4 and lo:
            n = struct.unpack_from(">i", d, o + 16)[0]
            out = {}
            for i in range(n):
                e = o + 32 + i * 0x24
                if e + 0x24 > o + size:
                    break
                sx, cz = struct.unpack_from(">f", d, e + 0x14)[0], struct.unpack_from(">f", d, e + 0x1C)[0]
                length = (sx * sx + cz * cz) ** 0.5
                if length > 0.5:
                    out[struct.unpack_from(">H", d, e + 0x20)[0]] = (sx / length, cz / length)
            return out
        o += size
    return {}


def assignments(text):
    """{variable: number} of a body's plain assignments (sfVar0 = -7818.33f; sVar178 = 2020; sVar42 = 0x10;), the last of each."""
    return {m.group(1): float(int(m.group(2), 16)) if "x" in m.group(2) else float(m.group(2)) for m in NUMV.finditer(text)}


def top_level(body):
    """A body without its braced blocks: what runs whatever its tests say (153_3's duct sets its id only under BIT_CHK(7133) == 1)."""
    while re.search(r"\{[^{}]*\}", body):
        body = re.sub(r"\{[^{}]*\}", "", body)
    return body


# A ZERO-GRAVITY FLOAT (Okumura's airlocks, 156_5 / 156_6 / 156_12; the night of 2026-11-15): a prompted hit ("Airlock", action 145, prompt sub-type 0)
# sets the position id it floats to and calls the field's ZERO_G_move_SET, which puts the id in COUNT[c] and runs the field's script FSCR0mmm_nnn_kkk;
# that script's first procedure takes the id back (v = GET_COUNT(c)) and floats Joker onto that FBN block 4 position
# (FLD_PC_MODEL_MOVE_FLOATING(FLD_POS_GET_X_POS(v), ...)). Whether one works now is its hit's own presence flags (156_5: the airlock levers' 7994 /
# 7995, "must be on" / "must be off" in the HTB's condition slots), which the mod's list already reads. Measured live in 156_5 (slot 14, F9): 2 -> 3,
# 4 -> 5 and 13 -> 12 landed on their positions to the centimetre; an airlock whose lever stands the other way offered no prompt.
FLOAT_COUNT = re.compile(r"SET_COUNT\((\d+), (\w+)\);")
SCRIPT_READ = re.compile(r"FLD_SCRIPT_READ\((\d+), (\d+), (\d+)\)")
_field_scripts = {}


def field_script(major, minor, k):
    """The field script FSCR0mmm_nnn_kkk (EN), decompiled once into CACHE, or ""."""
    key = (major, minor, k)
    if key not in _field_scripts:
        src = os.path.join(EX, "EN", "SCRIPT", "FIELD", "FSCR%04d_%03d_%03d.BF" % key)
        flow = os.path.join(CACHE, "FSCR%04d_%03d_%03d.flow" % key)
        if os.path.exists(src) and not os.path.exists(flow):
            os.makedirs(CACHE, exist_ok=True)
            subprocess.run([BF_DECOMPILER, src, flow], capture_output=True)
        _field_scripts[key] = open(flow, encoding="utf-8", errors="replace").read() if os.path.exists(flow) else ""
    return _field_scripts[key]


def float_landing(body, by_name, places):
    """Where a zero-gravity float hit puts Joker (its FBN position), or None when the body is no float."""
    consts = assignments(top_level(body))
    for c in CALL.findall(body):
        called = by_name.get(c, "")
        count, read = FLOAT_COUNT.search(called), SCRIPT_READ.search(called)
        if not count or not read or count.group(2) not in consts:
            continue
        first = re.search(r"void \w+\(\)\s*\{(.*?)\n\}", field_script(*(int(v) for v in read.groups())), re.S)
        got = first and re.search(r"(\w+) = GET_COUNT\(%s\);" % count.group(1), first.group(1))
        if got and "FLD_PC_MODEL_MOVE_FLOATING(" in first.group(1) and "FLD_POS_GET_X_POS(%s)" % got.group(1) in first.group(1):
            return places.get(int(consts[count.group(2)]))
    return None


# A LIFT RIDE (Okumura's 156_4, the night of 2026-11-15): a prompted hit (action 140, prompt sub-type 0) runs the field's script with a local flag
# on (one way: D156_04_LIFT_A_GO) or not (the other: _BACK). The script's first procedure sets Joker on the lift's station for that way
# (FLD_MODEL_SET_TRANSLATE of his handle under `if (FLD_LOCAL_FLAG_CHK(f) == 1) { ... } else { ... }`), then a second test of the same flag calls
# the way's ride (LIFT_GIMMICK_OUT / _IN), which steps him with the lift by constants (FLD_MODEL_ADD_TRANSLATE(his handle, dx, dy, dz, frames)):
# the landing is the station plus the step - 156_4: (7335, 1500, 2495) - 7300 in x, (763, 1500, 2500) + 7300.
LOCAL_ON = re.compile(r"FLD_LOCAL_FLAG_ON\((.*?)\);")
ADD_STEP = re.compile(r"FLD_MODEL_ADD_TRANSLATE\((\w+), ([\w.-]+), ([\w.-]+), ([\w.-]+), \w+\)")
PC_HANDLE = re.compile(r"(\w+) = FLD_PC_GET_RESHND\(0\);")


def _branches(text, cond):
    """The (then, else) blocks of the first `if (cond == 1)` in text, or None."""
    i = text.find("if (%s == 1)" % cond)
    if i < 0:
        return None
    then, past = block(text, i)
    if not text[past:].lstrip().startswith("else"):
        return None
    other, _ = block(text, past)
    return then, other


def lift_landing(body):
    """Where a lift-ride hit's body puts Joker (station + the ride's step), or None when the body is no lift ride of this shape."""
    top = top_level(body)
    read = SCRIPT_READ.search(top)
    if not read:
        return None
    on = LOCAL_ON.search(top)
    text = field_script(*(int(v) for v in read.groups()))
    procs = dict(re.findall(r"void (\w+)\(\)\s*\{(.*?)\n\}", text, re.S))
    first = re.search(r"void \w+\(\)\s*\{(.*?)\n\}", text, re.S)
    if not first:
        return None
    gen = first.group(1)
    test = re.search(r"if \((FLD_LOCAL_FLAG_CHK\((.*?)\)) == 1\)", gen)
    if not test or (on and test.group(2) != on.group(1)):
        return None
    cond, pcs = test.group(1), set(PC_HANDLE.findall(gen))
    seats = _branches(gen, cond)
    second = gen.find("if (%s == 1)" % cond, test.end())
    rides = _branches(gen[second:], cond) if second >= 0 else None
    if not seats or not rides:
        return None
    put = [p for p in PLACE.finditer(seats[0] if on else seats[1]) if p.group(1) in pcs]
    called = [c for c in CALL.findall(rides[0] if on else rides[1]) if c in procs]
    if len(put) != 1 or len(called) != 1:
        return None
    ride = procs[called[0]]
    consts, riders = assignments(ride), set(PC_HANDLE.findall(ride))
    steps = [s for s in ADD_STEP.finditer(ride) if s.group(1) in riders]
    if len(steps) != 1:
        return None
    try:
        d = [consts[v] if v in consts else float(v.rstrip("f")) for v in steps[0].groups()[1:]]
    except ValueError:
        return None
    station = [float(v) for v in put[0].groups()[1:]]
    return tuple(station[k] + d[k] for k in range(3)) + (lift_waits(gen, ride, riders),)


OBJ_HANDLE = re.compile(r"\b(\w+) = FLD_OBJ_CNV_RESHND\((\d+)\);")
COLLIS = re.compile(r"FLD_OBJ_MODEL_COLLIS\((\w+), [01]\)")


def lift_waits(gen, ride, riders):
    """The lift's id when it WAITS at one station (a player's log, 2026-11-21: 156_4's far switch stands behind a barrier until the lift comes):
    the ride switches a PLACED object's collision (64000 on: FLD_OBJ_MODEL_COLLIS of 64013 / 64014, the stations' barriers) and steps a laid-out
    model with Joker (FLD_MODEL_ADD_TRANSLATE of a FLD_OBJ_CNV_RESHND handle below 64000: the lift, resId 7). 0 when it rides from either end
    (156_3's LIFT_B switches no barrier)."""
    handles = {v: int(i) for v, i in OBJ_HANDLE.findall(gen + ride)}
    if not any(handles.get(v, 0) >= 64000 for v in COLLIS.findall(ride)):
        return 0
    moved = {handles[s.group(1)] for s in ADD_STEP.finditer(ride) if s.group(1) not in riders and 0 < handles.get(s.group(1), 0) < 64000}
    return moved.pop() if len(moved) == 1 else 0


# A TIMED PRESS CROSSING (Okumura's press room 156_8 and Disposal Line 156_9; RE_FINDINGS 133; a player's log, 2026-11-21: 246 "no walking route"
# in 156_9): an action hit (Cross Over) runs the field's script with a local flag on (one way: D156_09_moveEX01) or not (the way back: _B).
# Its first procedure tests the shift TIMER - `if (((TIMER_GET_VISIBLE() == 1) && (TIMER_GET_TIME() > 0)) [&& (BIT_CHK(n) == 1)])` - then
# the flag picks the way's run (moveEX01_GO / _BACK): FLD_PC_COVER_RUN dashes him onto the press, FLD_MODEL_SET_TRANSLATE carries him across, the
# LAST FLD_PC_COVER_RUN sets him down on the far side (its point from the variables as assigned before it). Else the "can't cross" message.
TIMER_TEST = re.compile(r"if \(\(?\(TIMER_GET_VISIBLE\(\) == 1\) && \(TIMER_GET_TIME\(\) > 0\)\)(?: && \(BIT_CHK\((\d+)\) == 1\)\))?")
RUN_STEP = re.compile(r"\b(\w+) = (-?[\d.]+)f?;|FLD_PC_COVER_RUN\((\w+), ([\w.-]+), ([\w.-]+), ([\w.-]+)\);")


def press_landing(body):
    """(x, y, z, condition) where a timed press crossing's body sets Joker down - the condition "T" (the timer runs) and its story flag - or None
    when the body is no press crossing of this shape."""
    top = top_level(body)
    read = SCRIPT_READ.search(top)
    if not read:
        return None
    on = LOCAL_ON.search(top)
    text = field_script(*(int(v) for v in read.groups()))
    procs = dict(re.findall(r"void (\w+)\(\)\s*\{(.*?)\n\}", text, re.S))
    first = re.search(r"void \w+\(\)\s*\{(.*?)\n\}", text, re.S)
    if not first:
        return None
    gen = first.group(1)
    timer = TIMER_TEST.search(gen)
    if not timer:
        return None
    then, _ = block(gen, timer.end())
    test = re.search(r"if \((FLD_LOCAL_FLAG_CHK\((.*?)\)) == 1\)", then)
    if not test or (on and test.group(2) != on.group(1)):
        return None
    ways = _branches(then, test.group(1))
    if not ways:
        return None
    called = [c for c in CALL.findall(ways[0] if on else ways[1]) if c in procs]
    if len(called) != 1:
        return None
    env, last = {}, None
    for m in RUN_STEP.finditer(procs[called[0]]):
        if m.group(1):
            env[m.group(1)] = float(m.group(2))
            continue
        try:
            last = [env[v] if v in env else float(v.rstrip("f")) for v in m.groups()[3:6]]
        except ValueError:
            return None
    if last is None:
        return None
    when = "T" + (f"&{timer.group(1)}=1" if timer.group(1) else "")
    return last[0], last[1], last[2], when


def rat_library(by_name):
    """The field's rat-walk library, read from its own RAT_SETUP_POSITION: (position id variable, crawl-in distance, emerge-out variable,
    emerge-out default, width variable, width default), or None when it is not the shape the game ships (then no duct of the field is
    written)."""
    flat = re.sub(r"\s+", " ", by_name.get("RAT_SETUP_POSITION", ""))
    m = RAT_LIB.search(flat)
    if not m:
        return None
    # RAT_IN_MOVE puts him at (sfVar7, sfVar8, sfVar9) = P + in along the facing; RAT_OUT_SET_PLAYER at (sfVar11, his y, sfVar13), then to the ground
    put_in = re.sub(r"\s+", " ", by_name.get("RAT_IN_MOVE", ""))
    put_out = re.sub(r"\s+", " ", by_name.get("RAT_OUT_SET_PLAYER", ""))
    if f", {m['x']}, {m['y']}, {m['z']}, 0)" not in put_in or f", {m['ox']}, {m['oy']}, {m['oz']}, 0); FLD_MODEL_ADJUST_GROUND" not in put_out:
        return None
    return m["id"], float(m["incm"]), m["ov"], float(m["od"]), m["wv"], float(m["wd"])


def collision(stem):
    """The field's collision triangles as the mod ships them (navmesh\\Fmmm_nnn.tri), [(9 floats)], or None."""
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", stem[:8] + ".tri")
    if not os.path.exists(path):
        return None
    d = open(path, "rb").read()
    if d[:4] != b"P5NV":
        return None
    return [struct.unpack_from("<9f", d, 8 + t * 36) for t in range(struct.unpack_from("<i", d, 4)[0])]


def first_hit(tris, o, v):
    """The least t in [0, 1] where the segment o + t v meets a triangle (Moller-Trumbore), or None."""
    best = None
    for a in tris:
        if min(a[0], a[3], a[6]) > max(o[0], o[0] + v[0]) or max(a[0], a[3], a[6]) < min(o[0], o[0] + v[0]):
            continue
        if min(a[2], a[5], a[8]) > max(o[2], o[2] + v[2]) or max(a[2], a[5], a[8]) < min(o[2], o[2] + v[2]):
            continue
        e1 = (a[3] - a[0], a[4] - a[1], a[5] - a[2])
        e2 = (a[6] - a[0], a[7] - a[1], a[8] - a[2])
        h = (v[1] * e2[2] - v[2] * e2[1], v[2] * e2[0] - v[0] * e2[2], v[0] * e2[1] - v[1] * e2[0])
        det = e1[0] * h[0] + e1[1] * h[1] + e1[2] * h[2]
        if abs(det) < 1e-9:
            continue
        f = 1.0 / det
        s = (o[0] - a[0], o[1] - a[1], o[2] - a[2])
        u = f * (s[0] * h[0] + s[1] * h[1] + s[2] * h[2])
        if u < 0 or u > 1:
            continue
        q = (s[1] * e1[2] - s[2] * e1[1], s[2] * e1[0] - s[0] * e1[2], s[0] * e1[1] - s[1] * e1[0])
        w = f * (v[0] * q[0] + v[1] * q[1] + v[2] * q[2])
        if w < 0 or u + w > 1:
            continue
        t = f * (e2[0] * q[0] + e2[1] * q[1] + e2[2] * q[2])
        if 0 <= t <= 1 and (best is None or t < best):
            best = t
    return best


AUTO_UNIT = re.compile(r"FLD_MODEL_SET_TRANSLATE\(\w+, (\w+), (\w+), (\w+), 0\); FLD_MODEL_SET_ROTATE")
AUTO_OUT = re.compile(
    r"if \((?P<r>\w+) == 90\) \{ (?P<a>\w+) = 1; (?P<b>\w+) = 0; .*?\} else if \((?P=r) == 180\) \{ (?P=a) = 0; (?P=b) = 1; .*?\} "
    r"else if \((?P=r) == 270\) \{ (?P=a) = -1; (?P=b) = 0; .*?\} else \{ (?P=a) = 0; (?P=b) = -1; .*?\} "
    r".*?else if \((?P<o>\w+) == 0\) \{ (?P=o) = (?P<od>\d+); \} FLD_SET_DUCT_POS\((?P<x>\w+), (?P<y>\w+), (?P<z>\w+), (?P=r), 0\); "
    r"(?P<ox>\w+) = \(FLD_GET_DUCT_POS\(0\) \+ \((?P=a) \* (?P=o)\)\); if \((?P<yv>\w+) == 0\) \{ .*?\} "
    r"(?P<oz>\w+) = \(FLD_GET_DUCT_POS\(2\) \+ \((?P=b) \* (?P=o)\)\);")


def auto_library(by_name):
    """The field's SYS_ratwalk_*_auto helpers, read from their own bodies: (P's variables x y z, the facing variable, the out variable, its default,
    the fixed-height variable), or None when they are not the shape the game ships."""
    flat = lambda n: re.sub(r"\s+", " ", by_name.get(n, ""))
    unit_in, unit_out, setup_out = flat("SYS_ratwalk_IN_move_unit"), flat("SYS_ratwalk_OUT_move_unit"), flat("SYS_ratwalk_OUT_move_setup")
    m, u = AUTO_OUT.search(setup_out), AUTO_UNIT.search(unit_in)
    if not m or not u or u.groups() != (m["x"], m["y"], m["z"]):
        return None
    # the emerge puts him at (ox, the height, oz): the point the setup computed
    if not re.search(rf"FLD_MODEL_SET_TRANSLATE\(\w+, {m['ox']}, \w+, {m['oz']}, 0\)", unit_out):
        return None
    return (m["x"], m["y"], m["z"]), m["r"], m["o"], float(m["od"]), m["yv"]


def calls_auto(name, by_name, depth=2):
    """"IN" or "OUT" when a procedure's chain runs SYS_ratwalk_IN_auto / SYS_ratwalk_OUT_auto, else None."""
    body = by_name.get(name, "")
    for way in ("IN", "OUT"):
        if f"SYS_ratwalk_{way}_auto();" in body:
            return way
    if depth > 0:
        for c in CALL.findall(body):
            if c in by_name and c != name and (way := calls_auto(c, by_name, depth - 1)):
                return way
    return None


def auto_landing(name, by_name, ctx, env, depth=2):
    """Where an SYS_ratwalk_*_auto duct puts Joker from this procedure, (x, y, z), or None: the setup's numbers (the procedures called before the
    helper, then the body's own: 157_011's emerge sets its height after the setup)."""
    if not ctx or not ctx.get("auto"):
        return None
    (xv, yv, zv), rv, ov, od, fixv = ctx["auto"]
    top = top_level(by_name.get(name, ""))
    env = dict(env)
    for c in CALL.findall(top):
        if c.startswith("SYS_ratwalk_") and c.endswith("_auto"):
            env.update(assignments(top[:top.index(c + "();")]))
            way = c[len("SYS_ratwalk_"):-len("_auto")]
            break
        if c in by_name:
            env.update(assignments(top_level(by_name[c])))
    else:
        if depth > 0:
            for c in CALL.findall(top):
                if c in by_name and c != name and calls_auto(c, by_name) and (p := auto_landing(c, by_name, ctx, {**env, **assignments(top)}, depth - 1)):
                    return p
        return None
    if any(v not in env for v in (xv, yv, zv, rv)) or ctx.get("tris") is None:
        return None
    x, y, z = env[xv], env[yv], env[zv]
    if way == "IN":
        return x, y, z
    o = {90: (1.0, 0.0), 180: (0.0, 1.0), 270: (-1.0, 0.0)}.get(int(env[rv]), (0.0, -1.0))
    c0 = (x + 100.0 * o[0], y + 80.0, z + 100.0 * o[1])
    t = first_hit(ctx["tris"], c0, (-100.0 * o[0], 0.0, -100.0 * o[1]))
    px, pz = (c0[0] - t * 100.0 * o[0], c0[2] - t * 100.0 * o[1]) if t is not None else (x, z)
    d = env.get(ov) or od
    return px + d * o[0], env.get(fixv) or y, pz + d * o[1]


def is_rat(name, by_name, depth=2):
    """Whether a procedure's chain runs the rat walk."""
    body = by_name.get(name, "")
    if "RAT_SETUP_POSITION();" in body:
        return True
    return depth > 0 and any(c in by_name and c != name and is_rat(c, by_name, depth - 1) for c in CALL.findall(body))


def rat_landing(name, by_name, ctx, env):
    """Where a rat-walk duct puts Joker from this hit (its action: a Crawl goes in, an Emerge comes out), (x, y, z), or None. The position id and
    the out distance are the variables set before the library runs (the hit's own body, or the procedure it calls: 154_2's DUCT_154_002_C_02)."""
    if not ctx or not ctx.get("rat") or not is_rat(name, by_name):
        return None
    id_v, in_cm, out_v, out_cm, width_v, width_cm = ctx["rat"]
    env = {**env, **assignments(top_level(by_name.get(name, "")))}
    pid = env.get(id_v)
    if pid is None or int(pid) not in ctx["places"] or int(pid) not in ctx["faces"] or ctx.get("tris") is None:
        return None
    (x, y, z), (dx, dz) = ctx["places"][int(pid)], ctx["faces"][int(pid)]
    # the duct point: FLD_SET_DUCT_POS's line from width cm outside to P, 80 cm up, where it first meets the collision
    width = env.get(width_v) or width_cm
    o = (x - width * dx, y + 80.0, z - width * dz)
    t = first_hit(ctx["tris"], o, (width * dx, 0.0, width * dz))
    px, pz = (o[0] + t * width * dx, o[2] + t * width * dz) if t is not None else (x, z)
    if ctx["action"] == CRAWL:
        return px + in_cm * dx, y, pz + in_cm * dz
    if ctx["action"] == EMERGE:
        d = env.get(out_v) or out_cm
        return px - d * dx, y, pz - d * dz
    return None


def id_var(body):
    """The variable a body moves Joker to by position id: SET_POS(var), or a REQ_ACTION fed by FLD_POS_GET_X_POS(var)."""
    if m := SET_POS.search(body):
        return m.group(1)
    if "FLD_PC_MODEL_REQ_ACTION" in body and (m := POS_GET.search(body)):
        return None if m.group(1).isdigit() else m.group(1)
    return None


def moves_by(name, by_name, depth=3):
    """The variable a procedure's chain moves Joker to by position id, or None."""
    body = by_name.get(name, "")
    if v := id_var(body):
        return v
    if depth == 0:
        return None
    for c in CALL.findall(body):
        if c in by_name and c != name and (v := moves_by(c, by_name, depth - 1)):
            return v
    return None


def by_hand(name, by_name, depth=2, env=None):
    """Where a procedure's chain puts Joker by literal coordinates, or None: a REQ_ACTION to them, or his model placed (the last place) — at
    literals, or at variables the caller set to literals (the old duct helpers: DUCT_151_06_A_IN sets sfVar4 … and calls SYS_ratwalk_in)."""
    body = by_name.get(name, "")
    env = {**(env or {}), **assignments(top_level(body))}
    lit = [m for m in ACTION_AT.finditer(body)]
    if len(lit) == 1:
        return tuple(float(lit[0].group(k)) for k in (1, 2, 3))
    pc = re.findall(r"(\w+) = FLD_PC_GET_RESHND\(0\);", body)
    own = [m for m in PLACE.finditer(body) if pc and m.group(1) == pc[0]]
    named = [m for m in PLACE_VAR.finditer(body) if pc and m.group(1) == pc[0]]
    if named and (not own or named[-1].start() > own[-1].start()):
        # the last place is at variables: theirs when every one is known, else nothing (an earlier literal is not where he ends)
        vals = [float(a.rstrip("f")) if re.fullmatch(NUM, a) else env.get(a) for a in named[-1].group(2, 3, 4)]
        return tuple(vals) if all(v is not None for v in vals) else None
    if own:
        return tuple(float(own[-1].group(k)) for k in (2, 3, 4))
    if depth == 0:
        return None
    found = [p for c in CALL.findall(body) if c in by_name and c != name and (p := by_hand(c, by_name, depth - 1, env)) is not None]
    return found[0] if len(found) == 1 else None


def landing_of(name, by_name, places, ctx=None, env=None):
    """Where one procedure puts Joker, (x, y, z), or None."""
    body = by_name.get(name, "")
    var = moves_by(name, by_name)
    if var is not None:
        ids = re.findall(rf"\b{var} = (0x[0-9A-Fa-f]+|\d+);", body)   # the decompiler writes some in hex (153_6: sVar42 = 0x10)
        return places.get(int(ids[0], 0)) if len(ids) == 1 else None
    if (p := by_hand(name, by_name, env=env)) is not None:
        return p
    return rat_landing(name, by_name, ctx, env or {}) or auto_landing(name, by_name, ctx, env or {})


def block(text, start):
    """The text inside the braces that open at or after start, and the index past the closing brace."""
    i = text.index("{", start)
    depth = 0
    for j in range(i, len(text)):
        depth += {"{": 1, "}": -1}.get(text[j], 0)
        if depth == 0:
            return text[i + 1:j], j + 1
    raise ValueError("unbalanced")


def moves_in(text, by_name, places, ctx=None):
    """The landings of the procedures called in a piece of a body, in order (None for a move that cannot be read). Each call sees the
    variables set before it in the piece (153_3's duct: sVar82 = 2000; RATWALK_LIGHT_MAIN();)."""
    out = []
    for m in CALL.finditer(text):
        c = m.group(1)
        if c not in by_name:
            continue
        env = assignments(text[:m.start()])
        if moves_by(c, by_name) is not None or by_hand(c, by_name, env=env) is not None or (ctx and ctx.get("rat") and is_rat(c, by_name)) \
                or (ctx and ctx.get("auto") and calls_auto(c, by_name)):
            out.append(landing_of(c, by_name, places, ctx, env))
    return out


def condition(text):
    """ "(BIT_CHK(7123) == 1) && (BIT_CHK(7124) == 0)" -> "7123=1&7124=0", or None for any other test."""
    out = []
    for p in text.split("&&"):
        m = re.fullmatch(r"\(?BIT_CHK\((\d+)\) == ([01])\)?", p.strip().strip("()").strip())
        if not m:
            return None
        out.append(f"{m.group(1)}={m.group(2)}")
    return "&".join(out)


def cases_of(name, body, by_name, places, ctx=None):
    """[(condition, (x, y, z))], first match wins, the last "*" (or, after a test with no move, the cases with its opposite); or None."""
    # its own move: the id set here and the one call that reads it (D02_PICTURE_1_IN: sVar21 = 12, D02_INTO_PICTURE), nothing else moving
    own = landing_of(name, by_name, places, ctx)
    if own is not None:
        return [("*", own)] if len(moves_in(body, by_name, places, ctx)) <= 1 else None
    # a variable set first (sVar26 = 1: the next move's sound) or declared (154_2's KANSI_IN: int var36;) is no test
    lead = r"\s*(?:(?:int|float) \w+;\s*|\w+ = -?\d+;\s*)*"
    m = re.match(lead + r"if \(", body)
    if m and re.match(lead + r"if \(\(?BIT_CHK", body):
        cases, at, stay = [], m.end() - len("if ("), []

        def held(cond):
            # a case is reached only past the tests before it that make no move: their opposites hold too
            parts = [] if cond == "*" else cond.split("&")
            return "&".join(parts + [s for s in stay if s not in parts]) or "*"
        while True:
            head = re.match(r"\s*(?:else\s+)?if \((.*)\)\s*\{", body[at:])
            if head:
                cond = condition(head.group(1))
                if cond is None:
                    return None
                inner, at = block(body, at + head.start(0) + head.group(0).rindex("{"))
                moves = moves_in(inner, by_name, places, ctx)
                if not moves:
                    # NO MOVE under this test (153_3's duct: "locked" until 7133; 154_2's surveillance duct: its first scene and battle until
                    # 7181): no step while it holds — one flag only, so its opposite can be written on the later cases
                    if "&" in cond:
                        return None
                    flag, value = cond.split("=")
                    stay.append(f"{flag}={1 - int(value)}")
                    continue
                if len(moves) != 1 or moves[0] is None:
                    return None
                cases.append((held(cond), moves[0]))
                continue
            tail = re.match(r"\s*else\s*\{", body[at:])
            if tail:
                inner, at = block(body, at + tail.end() - 1)
                moves = moves_in(inner, by_name, places, ctx)
                if len(moves) != 1 or moves[0] is None:
                    return None
                cases.append((held("*"), moves[0]))
            break
        if moves_in(body[at:], by_name, places, ctx) or not cases or (cases[-1][0] != "*" and not stay):
            return None
        return cases
    # one move at the top, none under a test (D02_08_CLEAR_RETURN_01: GOTO_9, then only text)
    top = body
    while re.search(r"\{[^{}]*\}", top):
        top = re.sub(r"\{[^{}]*\}", "", top)
    found, every = moves_in(top, by_name, places, ctx), moves_in(body, by_name, places, ctx)
    return [("*", found[0])] if len(found) == 1 and len(every) == 1 and found[0] is not None else None


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F153")
    duct_only = next((a.split("=", 1)[1].split(",") for a in sys.argv[1:] if a.startswith("--ducts=")), [])
    rows = []
    # several stems, comma-separated ("F153,F154"): --write rewrites the WHOLE file, so every Palace written must be named
    htbs = sorted({h for f in flt.split(",") + duct_only for h in glob.glob(os.path.join(EX, "BASE", "FIELD", "HIT", f + "*_00.HTB"))})
    for htb in htbs:
        stem = os.path.basename(htb)[:-4]
        major, minor = int(stem[1:4]), int(stem[5:8])
        if not 150 <= major < 190 or minor >= 51:
            continue
        by_index, by_name = procedures(stem)
        if not by_index:
            continue
        hs, pos, places = hits(stem), triggers(stem), positions(stem)
        rat, faces = rat_library(by_name), facings(stem)
        auto = auto_library(by_name)
        tris = collision(stem) if rat is not None or auto is not None else None
        for i, h in enumerate(hs):
            if i >= len(pos) or h[0x1C] not in by_index:
                continue
            text = struct.unpack_from("<h", h, 0x1A)[0]
            prompted = h[0x19] == 2 and h[0x1E] == SUB_ACTION and text > 0
            name, body = by_index[h[0x1C]]
            if "CALL_FIELD" in body or any("CALL_FIELD" in by_name.get(c, "") for c in CALL.findall(body)):
                continue
            # a zero-gravity float (FLOAT_COUNT above): prompted, of sub-type 0; written in every Palace the run names, as the ducts are
            floated = float_landing(body, by_name, places) if h[0x19] == 2 and text > 0 else None
            # a lift ride (LOCAL_ON above): the same kind of prompted hit, its script setting him on a station and stepping him with the lift
            if floated is None and h[0x19] == 2 and text > 0 and (h[0x1E] != SUB_ACTION) and (floated := lift_landing(body)) is not None:
                name += " (a lift ride)"
            # a timed press crossing (TIMER_TEST above): an action hit whose script runs him under the press while the shift timer runs
            if floated is None and h[0x19] == 2 and text > 0 and (floated := press_landing(body)) is not None:
                name += " (a press crossing)"
            if floated is not None:
                x, y, z = pos[i]
                # a lift that waits at one station rides only from there: the case holds while that model stands at this row (WarpRows' L<id>);
                # a press crossing while the timer runs ("T", and its story flag)
                when = floated[3] if len(floated) > 3 and isinstance(floated[3], str) else f"L{floated[3]}" if len(floated) > 3 and floated[3] else "*"
                rows.append(f"{stem[:8]} {i} @ {x:.1f} {y:.1f} {z:.1f} {when} {floated[0]:.1f} {floated[1]:.1f} {floated[2]:.1f}")
                print(f"{stem} hit {i} {name} (action {text}, a float): @ -> {when}: ({floated[0]:.0f}, {floated[1]:.0f}, {floated[2]:.0f})")
                continue
            if text != 0 and not prompted:
                continue
            # the game's own warp or jump: a position id somewhere in it. A nameless hit that only places the model by hand is a scene's
            # (Kaneshiro's and Okumura's boss battles, a story start); a prompted action's hand-placed move is the action itself (JumpShip)
            # a duct's Crawl or Emerge by the rat-walk library (its mouth's id and facing; RAT_LIB)
            ctx = {"rat": rat, "auto": auto, "places": places, "faces": faces, "action": text, "tris": tris} if prompted and text in (CRAWL, EMERGE) else None
            ducted = ctx is not None and (rat is not None and is_rat(name, by_name) or auto is not None and calls_auto(name, by_name) is not None)
            if moves_by(name, by_name) is None and not (prompted and by_hand(name, by_name) is not None) and not ducted:
                continue
            cases = cases_of(name, body, by_name, places, ctx)
            if cases is None:
                print(f"  left out: {stem} hit {i} {name} (a move this tool does not read)")
                continue
            # a duct: the rat walk, or an old helper (SYS_ratwalk_in / _out) its Crawl or Emerge calls
            duct = prompted and text in (CRAWL, EMERGE) and (ducted or "SYS_RATWALK" in (body + "".join(by_name.get(c, "") for c in CALL.findall(body))).upper())
            if not duct and not any(stem.startswith(f) for f in flt.split(",")):
                continue
            word = "@" if prompted else "Painting" if "_PCT" in name.upper() else "Warp"
            # a Sayuri warp's gate light (M053_081) turns from blue to gold when its stage's real painting is found — its first case's flag;
            # the mod says the second word then (WarpRows: "Warp|Golden_warp"; Haru, 2026-11-05: "mark them when they change … to golden")
            if "WARP_SAYURI" in name.upper(): word += "|Golden_warp"
            x, y, z = pos[i]
            rows.append(f"{stem[:8]} {i} {word} {x:.1f} {y:.1f} {z:.1f} " + " ".join(f"{c} {p[0]:.1f} {p[1]:.1f} {p[2]:.1f}" for c, p in cases))
            print(f"{stem} hit {i} {name}{' (action ' + str(text) + ')' if prompted else ''}: {word} -> "
                  + "; ".join(f"{c}: ({p[0]:.0f}, {p[1]:.0f}, {p[2]:.0f})" for c, p in cases))
    print(len(rows), "moves")
    if write:
        with open(OUT, "w", newline="\n") as f:
            f.write("# palace_warps.py --write: field, hit, word (@ = the hit's own name), a place to stand in its trigger (x y z), then the cases, first"
                    " match wins: a condition (* = always, 7123=1&7124=0 = story flags) and where it lands Joker (x y z); walktest --door-reach puts them"
                    " on the walk map\n")
            f.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
