#!/usr/bin/env python3
"""THE RIGHT LEVERS of a lever puzzle (Haru, 2026-11-15: Kamoshida's lever rooms, "let's make it only with third eye"): of a
field's Pull Lever hits, the ones the game's own script makes a RIGHT PAIR - each lever's procedure sets the puzzle's flag only
when the OTHER lever's pulled flag is already on, the other lever doing the same the other way round:

    D151_03_miniEV01_B_START: if (BIT_CHK(6731) == 1) { BIT_ON(6399); } ... BIT_ON(6729);
    D151_03_miniEV01_D_START: if (BIT_CHK(6729) == 1) { BIT_ON(6399); } ... BIT_ON(6731);

(151_3's prison levers B and D; 151_15's dining room GIM_01 and GIM_04 the same way with 10758 / 10755 and 6663). The wrong
levers of such a room set only their own flag (151_3's A and C call the Shadows in through script 110). A hit's procedure is
HTB + 0x1C (walkin_exits.procedures). The mod marks these levers while the Third Eye is held (FieldNavigator: what the eye
shows a sighted player there).

WHAT THE EYE SHOWS IS CHECKED BY PICTURE (the afternoon of 2026-11-15, database/screenshots 2906 - 2914): the glow is in the
levers' own models, no script lights them, so a pair the rule finds ships only with a verdict from the game. 151_3's B and D
glow blue all over in the Third Eye (D's goat head and ring, a trail of blue marks on the floor to B; A stays dark);
151_15's first pair (hits 5, 9) does NOT glow - both pictured with the eye held, dark like the others: its hint is trying
them, and the mod leaves them unmarked as the game does. A pair found and not yet checked is printed, not written.

Writes p5r.accessibility/navmesh/right_levers.txt: "F151_003_00 8" = field stem, hit index.
Usage: python right_levers.py [--write] [filter]     (filter: a stem prefix, e.g. F151)"""
import glob, os, re, struct, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import EX, hits, procedures  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "right_levers.txt")
PULL_LEVER = 15          # FLDACTIONNAME's "Pull Lever"
SUB_ACTION = 9
# the verdicts from the game's own picture, the Third Eye held at each lever (screenshots 2906 - 2914)
CHECKED_GLOW = {("F151_003_00", 8), ("F151_003_00", 10)}
CHECKED_DARK = {("F151_015_00", 5), ("F151_015_00", 9)}

GATED = re.compile(r"if \(BIT_CHK\((\d+)\) == 1\)\s*\{\s*BIT_ON\((\d+)\);\s*\}")
SETS = re.compile(r"BIT_ON\((\d+)\);")


def right_pairs(stem):
    """The hit indices of the field's right-pair levers, and a line per pair for the log."""
    by_index, _ = procedures(stem)
    levers = []
    for i, h in enumerate(hits(stem)):
        if h[0x1E] != SUB_ACTION or struct.unpack_from("<h", h, 0x1A)[0] != PULL_LEVER: continue
        name, body = by_index.get(h[0x1C], ("", ""))
        if not body: continue
        gates = GATED.findall(body)
        sets = set(SETS.findall(body)) - {flag for _, flag in gates}
        levers.append((i, name, gates, sets))
    right, notes = set(), []
    for a in levers:
        for b in levers:
            if a[0] >= b[0]: continue
            for need_a, flag_a in a[2]:
                for need_b, flag_b in b[2]:
                    # the same puzzle flag; each waits for a flag the other lever sets
                    if flag_a == flag_b and need_a in b[3] and need_b in a[3]:
                        right |= {a[0], b[0]}
                        notes.append("%s: hits %d (%s) and %d (%s) set %s" % (stem, a[0], a[1], b[0], b[1], flag_a))
    return sorted(right), notes


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    flt = args[0] if args else "F"
    rows = []
    for fbn in sorted(glob.glob(os.path.join(EX, "BASE", "FIELD", "DATA", flt + "*.FBN"))):
        stem = os.path.basename(fbn)[:-4]
        if not os.path.exists(os.path.join(EX, "BASE", "FIELD", "HIT", stem + ".HTB")): continue
        right, notes = right_pairs(stem)
        for n in notes: print(n)
        for i in right:
            if (stem, i) in CHECKED_GLOW: rows.append("%s %d" % (stem, i))
            elif (stem, i) in CHECKED_DARK: print("  %s hit %d: dark in the Third Eye (checked) - not written" % (stem, i))
            else: print("  %s hit %d: NOT CHECKED in the game - not written until a picture says it glows" % (stem, i))
    print("%d right levers written" % len(rows))
    if "--write" in sys.argv:
        with open(OUT, "w", newline="\n") as f:
            f.write("# THE RIGHT LEVERS of a lever puzzle: field stem, hit index (database/tools/right_levers.py)\n")
            for r in rows: f.write(r + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
