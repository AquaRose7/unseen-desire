#!/usr/bin/env python3
"""NAMELESS WAYS OUT: hits with no name (text id 0) whose script takes Joker to another field — Shibuya's subway platform
has two (F001_002_01 hits 4 / 5, walk-in triggers up to the Underground Walkway: no name, no prompt, so the scanner never
listed them; 2026-10-19). A hit's procedure is HTB + 0x1C, an index into the field's FIELD/HIT/FHIT_<stem>.BF
(RE_FINDINGS section 57); a hit leads somewhere when its procedure, or one it calls, holds exactly one CALL_FIELD
destination (major, minor, DIVISION: the 4th argument — the walkway calls the platform with 1, the platform the walkway
with 0). Two different destinations (a story branch) = left out: silence beats a wrong name.
THE RULE (survey 2026-10-19, every nameless hit that calls a field): in the REAL WORLD the ways on are the procedures the
developers named ...GOTO... (MAIN_GOTO_STATION_HIKA, AC_GOTO_2F_S_AUTO — Shujin's stairs between floors, GOTO_SCHOOL_GATE:
28 of 28); every other one is a story or menu event (CHK_CallOfVelvetRoom, Main_YellowTel_Kawakami, Main_LastDungeonShop,
a tutorial reloading its own field). A call back into the hit's own field and division is never a way out. The Palaces'
nameless calls mix ways on (GOTO_160_01_01) with story starts (D08_e454_025_START, FinalBossConfirmation); checked one by
one (2026-11-04, every Palace's list in RE_FINDINGS section 117b): the GOTO ones are the ways on there too, and Futaba's
Palace spells them GO_TO (D04_155_002_GO_TO_155_007_01). Madarame's way from 153_12 to 153_3 is one (GOTO_153_03_00, a
walk-in at the end of the upper floor): left out, U said "Nothing new here" with the way on unlisted. So a Palace's
nameless GOTO / GO_TO counts as well; the other names stay out (D04_03_OUT, ChangeTo09: not checked).

Writes navmesh/walkin_exits.txt: "F001_002_01 4 1 2 0" = field stem, hit index, the field it leads to (major minor div).
Usage: python walkin_exits.py [--write] [filter]     (filter: a stem prefix, e.g. F001)"""
import glob, os, re, struct, subprocess, sys

EX = r"D:\P5R_Extracted"
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "walkin_exits.txt")
BF_DECOMPILER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "BfDecompiler", "bin", "Release", "net9.0", "BfDecompiler.exe")
CACHE = os.path.join(os.environ.get("TEMP", "."), "p5r_fhit")


def hits(stem):
    """The HTB's hit entries (block 5, 0x3C bytes each)."""
    d = open(os.path.join(EX, "BASE", "FIELD", "HIT", stem + ".HTB"), "rb").read()
    o = 0
    while o + 16 <= len(d):
        t, v, size, lo = struct.unpack_from(">IIII", d, o)
        if size < 16 or o + size > len(d): break
        if t == 5 and lo:
            n = struct.unpack_from(">i", d, o + 16)[0]
            return [d[o + 32 + i * 0x3C:o + 32 + (i + 1) * 0x3C] for i in range(n) if o + 32 + (i + 1) * 0x3C <= o + size]
        o += size
    return []


def procedures(stem):
    """{procedure index: (name, body)} and {name: body} of the field's hit script, decompiled once into CACHE."""
    src = os.path.join(EX, "EN", "FIELD", "HIT", "FHIT_" + stem[1:] + ".BF")
    if not os.path.exists(src): return {}, {}
    os.makedirs(CACHE, exist_ok=True)
    flow = os.path.join(CACHE, "FHIT_" + stem[1:] + ".flow")
    if not os.path.exists(flow):
        subprocess.run([BF_DECOMPILER, src, flow], capture_output=True)
    if not os.path.exists(flow): return {}, {}
    text = open(flow, encoding="utf-8", errors="replace").read()
    by_name = dict(re.findall(r"void (\w+)\(\)\s*\{(.*?)\n\}", text, re.S))
    by_index = {int(i): (n, by_name.get(n, "")) for i, n in re.findall(r"// Procedure Index: (\d+)\s*\n\s*void (\w+)\(\)", text)}
    return by_index, by_name


def destinations(name, body, by_name):
    def calls(b): return {(int(a), int(c), int(dv)) for a, c, dv in re.findall(r"CALL_FIELD\((\d+), (\d+), \d+, (\d+)\)", b)}
    dest = calls(body)
    for callee in re.findall(r"(\w+)\(\);", body):
        if callee in by_name and callee != name: dest |= calls(by_name[callee])
    return dest


def is_way_on(major, name):
    """A nameless hit's procedure that is a way on, by the developers' own name: GOTO in the real world, GOTO, GO_TO or MOVE in a Palace
    (Kaneshiro's: D03_MOVE_154_11_00 is 154_3's way on to 154_11, D03_002_MOVE_EV_003 154_2's upper floor into 154_3 — the Palace list had
    neither, the night of 2026-11-11; 154_4's D03_MOVE_154_005 is the other nameless one. Sae's MOVE_157_006_EV hits are named prompts,
    listed before)."""
    upper = name.upper()
    if major < 100: return "GOTO" in upper
    # Futaba's Palace names its walk-in ways ..._OUT / ..._IN (Haru walked 155_3's D04_03_OUT into the Great Corridor, 2026-11-14: "the exit, the one
    # left of me wasn't listed at all"; 155_4's D04_04_OUT, 155_6's D04_06_IN / D04_06_OUT the same) - no other nameless Palace call ends so
    return 150 <= major < 190 and ("GOTO" in upper or "GO_TO" in upper or "MOVE" in upper or upper.endswith("_OUT") or upper.endswith("_IN"))


def main():
    write = "--write" in sys.argv
    flt = next((a for a in sys.argv[1:] if not a.startswith("--")), "F")
    rows, mixed = [], 0
    for htb in sorted(glob.glob(os.path.join(EX, "BASE", "FIELD", "HIT", flt + "*.HTB"))):
        stem = os.path.basename(htb)[:-4]
        hs = hits(stem)
        if not any(struct.unpack_from("<h", h, 0x1A)[0] == 0 for h in hs): continue
        by_index, by_name = procedures(stem)
        for i, h in enumerate(hs):
            if struct.unpack_from("<h", h, 0x1A)[0] != 0 or h[0x1C] not in by_index: continue
            name, body = by_index[h[0x1C]]
            if not stem[1:4].isdigit() or not is_way_on(int(stem[1:4]), name): continue
            dest = destinations(name, body, by_name)
            if len(dest) > 1: mixed += 1; print("  (two ways)", stem, i, name, sorted(dest))
            if len(dest) != 1: continue
            major, minor, div = dest.pop()
            if (major, minor, div) == (int(stem[1:4]), int(stem[5:8]), int(stem[9:11])): continue
            rows.append(f"{stem} {i} {major} {minor} {div}")
            print(f"{stem} hit {i} prompt {h[0x19]} sub {h[0x1E]} proc {h[0x1C]} {name} -> {major}_{minor} div {div}")
    print(len(rows), "nameless hits lead to another field;", mixed, "lead to more than one (left out)")
    if write:
        with open(OUT, "w", newline="\n") as f:
            f.write("# walkin_exits.py --write: field stem, hit index, the field it leads to (major minor division)\n")
            f.write("\n".join(rows) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
