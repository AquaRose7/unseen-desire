#!/usr/bin/env python3
"""THE TRIGGER-LIST CLIMBS AND JUMPS -> navmesh\\hit_actions.txt (the mod's route steps: FieldTargets.HitLandings).

Most of a Palace's climbs and jumps are the room models' (palace_actions.txt, each with its pair). A few are HITS of the field's trigger list
(FBN block 1 + HTB block 5, sub-type 9, the action table's Climb / Jump Down / Jump): their landing is in their SCRIPT, not in a pair, and the
routes could not take them - 153_3's trap: Climb 4 onto the crates is its only way out, and every row said "no walking route" (a player's
log, 2026-12-13). This reads each one's procedure in FIELD\\HIT\\FHIT_<field>_00.BF (decompiled with database\\tools\\BfDecompiler) and the
procedures it calls, and takes the landing from what the script moves Joker to:
  FLD_PC_MODEL_REQ_ACTION(x, y, z, ...)              written in (159_11)
  FLD_PC_MODEL_ACTION(... FLD_POS_GET_X_POS(n) ...)  the field's position n: FBN block 4, 0x24-byte records, place at + 8, id (s16) at + 0x20
                                                      (n a literal, or a variable set to one in the procedure or its caller: 153_3, 162_15, 162_16)
  FLD_PC_COVER_RUN(<Joker>, x, y, z)                 the last run of Joker's handle (153_7's ship painting)
A hit whose landing cannot be read is printed and left out (no step: as before) - and so is one whose landing does not fit its action (a Climb
lands higher, a Jump Down lower, a Jump within +- 1 m of height; all within 10 m: SANE), one read through a variable its procedures set to
two values (a branch: which one is not known), and a file whose procedure indexes are not 0 .. n - 1 in order (the decompiler's comment is
the only index).
    python -X utf8 database\\tools\\hit_actions.py [--write]      (prints the table; --write writes p5r.accessibility\\navmesh\\hit_actions.txt)"""
import glob, os, re, struct, subprocess, sys, tempfile

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
EX = r"D:\P5R_Extracted"
DECOMPILER = os.path.join(REPO, "database", "tools", "BfDecompiler", "bin", "Release", "net9.0", "BfDecompiler.exe")
OUT = os.path.join(REPO, "p5r.accessibility", "navmesh", "hit_actions.txt")
ACTIONS = {2: "Climb", 3: "Jump Down", 4: "Jump"}   # FLDACTIONNAME ids (the game's check prompt: kind 4 id 2 = 'Climb' ...)
FLOAT = r"(-?\d+(?:\.\d+)?)f?"


def blocks(d, want, size):
    o = 0
    while o + 16 <= len(d):
        t, _, length, lo = struct.unpack_from(">IIII", d, o)
        if length < 16 or o + length > len(d): break
        if t == want and lo:
            n = struct.unpack_from(">i", d, o + 16)[0]
            return [d[o + 32 + i * size: o + 32 + (i + 1) * size] for i in range(n) if o + 32 + (i + 1) * size <= o + length]
        o += length
    return []


def positions(stem):
    """The field's position table: id -> (x, y, z)."""
    out = {}
    for rec in blocks(open(os.path.join(EX, "BASE", "FIELD", "DATA", stem + ".FBN"), "rb").read(), 4, 0x24):
        out[struct.unpack_from(">h", rec, 0x20)[0]] = struct.unpack_from(">fff", rec, 8)
    return out


def procedures(flow):
    """name -> body, and index -> name (the decompiler's "// Procedure Index: n" before each); the index empty when those are not
    0 .. n - 1 in order."""
    bodies, index, name, idx = {}, {}, None, None
    for line in flow.splitlines():
        m = re.match(r"// Procedure Index: (\d+)", line)
        if m: idx = int(m.group(1)); continue
        m = re.match(r"void (\w+)\(\)", line)
        if m:
            name = m.group(1); bodies[name] = []
            if idx is not None: index[idx] = name; idx = None
            continue
        if name: bodies[name].append(line)
    if sorted(index) != list(range(len(index))):
        print(f"  procedure indexes not 0 .. {len(index) - 1}: {sorted(index)[:12]} - the file is left out")
        index = {}
    return {k: "\n".join(v) for k, v in bodies.items()}, index


def landing(bodies, start, pos):
    """The landing the procedure (and those it calls, two levels) moves Joker to; None when not read."""
    seen, order, frontier = set(), [], [(start, {})]
    for _ in range(3):
        nxt = []
        for name, inherited in frontier:
            if name in seen or name not in bodies: continue
            seen.add(name)
            body = bodies[name]
            env = dict(inherited)
            own = {}
            for var, val in re.findall(r"(\w+) = (\d+);", body): own.setdefault(var, set()).add(int(val))
            # its own value overrides the caller's; set to two values here (two branches), which one is not known: None, no landing through it
            env.update({var: (next(iter(vals)) if len(vals) == 1 else None) for var, vals in own.items()})
            order.append((name, body, env))
            for called in re.findall(r"^\s*(\w+)\(\);", body, re.M): nxt.append((called, env))
        frontier = nxt
    for name, body, env in order:
        m = re.search(rf"FLD_PC_MODEL_REQ_ACTION\({FLOAT}, {FLOAT}, {FLOAT},", body)
        if m: return tuple(float(v) for v in m.groups()), f"{name}: FLD_PC_MODEL_REQ_ACTION"
        if "FLD_PC_MODEL_ACTION(" in body:
            for arg in re.findall(r"FLD_POS_GET_X_POS\((\w+)\)", body):
                n = int(arg) if arg.isdigit() else env.get(arg)
                if n is not None and n in pos: return pos[n], f"{name}: FLD_PC_MODEL_ACTION to position {n}"
        runs = re.findall(rf"FLD_PC_COVER_RUN\((\w+), {FLOAT}, {FLOAT}, {FLOAT}\)", body)
        pc = set(re.findall(r"(\w+) = FLD_PC_GET_RESHND\(0\);", body)) | set(re.findall(r"(\w+) = FLD_PC_GET_CURRENT_RESHND\(0\);", body))
        runs = [r for r in runs if r[0] in pc]
        if runs: return tuple(float(v) for v in runs[-1][1:]), f"{name}: FLD_PC_COVER_RUN"
    return None, None


SANE_CM = 1000


def sane(tid, at, land):
    """Does the landing fit the action: a Climb ends higher, a Jump Down lower, a Jump about level; all within SANE_CM."""
    dy, d = land[1] - at[1], ((land[0] - at[0]) ** 2 + (land[2] - at[2]) ** 2) ** 0.5
    return d <= SANE_CM and (dy > 50 if tid == 2 else dy < -50 if tid == 3 else abs(dy) <= 100)


def main():
    rows, tmp = [], tempfile.mkdtemp(prefix="hit_actions_")
    for fbn in sorted(glob.glob(os.path.join(EX, "BASE", "FIELD", "DATA", "F1[5-6]?_*_00.FBN"))):
        stem = os.path.basename(fbn)[:-4]
        htb = os.path.join(EX, "BASE", "FIELD", "HIT", stem + ".HTB")
        if not os.path.exists(htb): continue
        found = []
        for i, (t, h) in enumerate(zip(blocks(open(fbn, "rb").read(), 1, 0x64), blocks(open(htb, "rb").read(), 5, 0x3C))):
            tid = struct.unpack_from("<h", h, 0x1A)[0]
            if h[0x1E] == 9 and tid in ACTIONS: found.append((i, tid, struct.unpack_from(">fff", t, 8), h[0x1C]))
        if not found: continue
        bf = os.path.join(EX, "EN", "FIELD", "HIT", "FHIT_" + stem[1:] + ".BF")
        local = os.path.join(tmp, os.path.basename(bf))
        open(local, "wb").write(open(bf, "rb").read())
        subprocess.run([DECOMPILER, local], capture_output=True)
        bodies, index = procedures(open(local[:-3] + ".flow", encoding="utf-8", errors="replace").read())
        pos = positions(stem)
        for i, tid, at, proc in found:
            name = index.get(proc)
            land, how = landing(bodies, name, pos) if name else (None, None)
            if land is None:
                print(f"{stem[:8]} hit {i} {ACTIONS[tid]} at ({at[0]:.0f}, {at[1]:.0f}, {at[2]:.0f}) proc {proc} {name}: NO LANDING READ - left out")
                continue
            if not sane(tid, at, land):
                print(f"{stem[:8]} hit {i} {ACTIONS[tid]} at ({at[0]:.0f}, {at[1]:.0f}, {at[2]:.0f}) -> ({land[0]:.0f}, {land[1]:.0f}, {land[2]:.0f})   [{how}]: "
                      f"does not fit a {ACTIONS[tid]} - left out")
                continue
            rows.append(f"{stem[:8]} {i} {land[0]:.1f} {land[1]:.1f} {land[2]:.1f} {at[0]:.1f} {at[1]:.1f} {at[2]:.1f} {tid}")
            print(f"{stem[:8]} hit {i} {ACTIONS[tid]} at ({at[0]:.0f}, {at[1]:.0f}, {at[2]:.0f}) -> ({land[0]:.0f}, {land[1]:.0f}, {land[2]:.0f})   [{how}]")
    if "--write" in sys.argv:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write("# hit_actions.py --write: a trigger-list climb / jump's field, hit index, where its script lands Joker (x y z), the hit's own place (x y z) and its action (2 Climb, 3 Jump Down, 4 Jump) - FieldTargets.HitLandings, walktest\n")
            f.write("\n".join(rows) + "\n")
        print(len(rows), "rows ->", OUT)


if __name__ == "__main__":
    main()
