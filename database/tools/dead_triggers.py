#!/usr/bin/env python3
"""DEAD TRIGGERS: real-world hits whose trigger lies on ground no arrival reaches (Haru, 2026-11-15: "for the room we want to remove the
fake exit" - Leblanc's attic, F003_002_01 hit 1 "Inside", its box on a strip a wall shuts off; hit 0 on the stairs is the way down). Nobody
can stand in such a trigger, so the game never offers it; the mod leaves it out of every list (FieldTargets, navmesh\\dead_triggers.txt).

Writes, for every real-world field with a walk map (F001 - F022), where the game sets Joker down (every division's FBN entrances, block 4)
and every trigger box (FBN block 1: the four corners at + 0x2C), with the through-exits (navmesh\\through_exits.txt), then asks walktest
(--dead-triggers) which boxes hold no reached open ground.

Usage: python dead_triggers.py <walktest staging dir> [--write]     (the staging: the navmesh folder copied, as for every walktest run)
--write rewrites navmesh\\dead_triggers.txt whole: "F003_002_01 1" = the hit's file stem and index."""
import glob, os, struct, subprocess, sys

EX = r"D:\P5R_Extracted\BASE\FIELD\DATA"
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
NAV = os.path.join(REPO, "p5r.accessibility", "navmesh")
OUT = os.path.join(NAV, "dead_triggers.txt")
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"

# CHECKED IN THE GAME (Haru's word, the morning of 2026-11-15: "yes do it"), over the walk-map rule:
# - DEAD: Yongen-Jaya Backstreets' dead end (CHK_DEADEND, Morgana's "Are we lost? I think we've reached a dead end.") lies past the street's
#   edge - the game's wall stopped Joker walking at it from each side, only the test teleport reached it (RE_FINDINGS §132). Its box has no
#   floor, so the rule does not judge it.
# - DEAD: Kichijoji's dead end (Main_DeadEnd_Seacret, "I have nothing to do past this area.") - its box (x 1222 - 1366, z 498 - 717) lies
#   1.5 m past the end wall of the alley south of the shopping street (z about 350): set there by the test teleport the game offered "Examine",
#   and he roamed an open area with no floor and no walls outside the street, which the street's edge wall keeps apart (the morning of 2026-11-15).
# - KEPT LISTED: Shinjuku's host club board (MAIN_HostClubBoard, Morgana's evening line) - the rule calls it dead (its box over a raised strip
#   no arrival reaches), but in the game the walk to "Sign" stopped 1 m short of the box's centre and the game offered "Examine, Sign"
#   (slot 14, the morning of 2026-11-15): the game's prompt reaches past the box the rule tests. Real; listed.
CHECKED_DEAD = [("F009_002_00", "9"), ("F005_001_00", "76")]
KEEP_LISTED = {("F006_001_00", "23")}


def blocks(d):
    o = 0
    while o + 16 <= len(d):
        typ, ver, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d): break
        if lo:
            yield typ, d[o + 16:o + size]
        o += size


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    if not args: sys.exit(__doc__)
    write = "--write" in sys.argv
    lines = []
    for tri in sorted(glob.glob(os.path.join(NAV, "F0[0-2][0-9]_*.tri"))):
        field = os.path.basename(tri)[:8]
        if int(field[1:4]) > 22: continue
        for fbn in sorted(glob.glob(os.path.join(EX, field + "_*.FBN"))):
            stem = os.path.basename(fbn)[:-4]
            for typ, body in blocks(open(fbn, "rb").read()):
                n = struct.unpack_from(">i", body, 0)[0]
                if typ == 4:
                    for i in range(n):
                        x, y, z = struct.unpack_from(">fff", body, 16 + i * 0x24 + 8)
                        lines.append(f"E {field} {x:.1f} {y:.1f} {z:.1f}")
                elif typ == 1:
                    for i in range(n):
                        c = struct.unpack_from(">12f", body, 16 + i * 0x64 + 0x2C)
                        lines.append(f"T {stem} {i} " + " ".join(f"{v:.1f}" for v in c))
    for line in open(os.path.join(NAV, "through_exits.txt"), encoding="utf-8"):
        p = line.split()
        if p and not p[0].startswith("#"): lines.append("X " + " ".join(p))
    feed = os.path.join(os.environ.get("TEMP", "."), "dead_triggers_feed.txt")
    open(feed, "w", encoding="utf-8").write("\n".join(lines) + "\n")
    r = subprocess.run([DOTNET, "run", "--project", os.path.join(REPO, "database", "tools", "walktest"), "-c", "Release", "--no-build", "--",
                        args[0], "--dead-triggers", feed], capture_output=True, text=True, encoding="utf-8", errors="replace")
    out = r.stdout.splitlines()
    # no TOTAL line = walktest did not run (never built in Release, or built before --dead-triggers): stop, before --write keeps only CHECKED_DEAD
    # and the rule's rows are lost without a word (the review, 2026-11-15)
    if not any(l.startswith("TOTAL") for l in out):
        sys.stderr.write(r.stdout[-2000:] + r.stderr[-2000:] + "\nwalktest gave no TOTAL line: build it in Release first. Nothing written.\n")
        sys.exit(1)
    for l in out:
        if l.startswith(("DEAD", "TOTAL", "NOFLOOR")) or "not judged" in l: print(l)
    dead = [tuple(l.split()[1:3]) for l in out if l.startswith("DEAD")]
    # what a check IN THE GAME decided (CHECKED below) over the rule
    dead = sorted((set(dead) - KEEP_LISTED) | set(CHECKED_DEAD), key=lambda d: (d[0], int(d[1])))
    if write:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write("# dead_triggers.py --write: a real-world hit whose trigger no arrival reaches (file stem, hit index); the mod lists it nowhere\n")
            f.write("\n".join(f"{s} {i}" for s, i in dead) + "\n")
        print("->", OUT, len(dead), "rows")


if __name__ == "__main__":
    main()
