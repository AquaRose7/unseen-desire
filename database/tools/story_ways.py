#!/usr/bin/env python3
"""STORY WAYS (a player's report and Haru, 2026-11-27: the first school morning's Shibuya walkway - nothing says which exit leads to the
Ginza Line, and the game puts no Objective there). On a GUIDED story day the game's flag 96 is on and every hit of the real world's
scripts first calls its SUB_KFEVT_* procedure, which branches on the story event COUNT[16] / 100 (1092 = the first school morning).
Each branch either plays the story's next scene (CALL_KF_EVENT / CALL_EVENT, SET_COUNT), or REFUSES the way with a "wrong way" line
(an _NG_ message, Position_TurnBack), or only remarks.

Writes p5r.accessibility/navmesh/story_ways.txt:
  refuse <event> <stem> <hit>   every refused way of every guided event (52 events, 2026-11-27): routes do not go through it (a
                                through-exit, Shibuya's ticket gates: the Inogami side's "Go Outside Ticket Gate" says "I'm on the
                                wrong side" that morning)
  mark <event> <stem> <hit>     a BOOKMARK for that event: only the ways Haru chose (MARKS below) - a way on whose exit does not name
                                the goal. Each is checked to be a scene branch in the script, or the tool stops.
Haru, 2026-11-27: only the confusing ones ("when the game says go to the faculty office it's so clear to find it, but few places like
this one are the confusing"); the next morning has no such event.
Usage: python story_ways.py [--write]"""
import glob, os, re, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import EX, hits, procedures  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "story_ways.txt")

# (event, stem): hits to bookmark. 1092 = the first school morning: in Shibuya's underground walkway the way on to the Ginza Line is the
# "Station Square" exit hit 0 (AC_SIBUYA_HIROBA_BUTTON -> SUB_KFEVT_SibuyaU_HIROBA, event 109_207). Hit 1 (AC_YAMANOTE_BUTTON -> _JR_H)
# plays the same scene in its own script, but that morning's scene layer (FIELD\KF_EVENT\HIT\EHIT_109_206_00: e10920600_Crowd_Yamanote,
# _Tokyu, _Inokasira, _Central) turns Joker back before it ("The JL ticket gates are just past here." - Haru's walk, 2026-11-27: "1 work,
# 2 I couldn't exit from it"). This tool reads the fields' own scripts only: a mark is checked in the game.
MARKS = {(1092, "F001_002_00"): [0]}


def block_after(src, i):
    s = src.index("{", i); depth = 0
    for k in range(s, len(src)):
        if src[k] == "{": depth += 1
        elif src[k] == "}":
            depth -= 1
            if depth == 0: return src[s + 1:k]
    return src[s + 1:]


def classify(body, whole):
    refuse = "Position_TurnBack" in body or re.search(r"MSG(?:_MIND)?\(\w*_NG\w*", body)
    # a scene: called in the branch, or the branch sets (non-zero) the variable the procedure later hands CALL_KF_EVENT / CALL_EVENT as the
    # event's major - not any number set: a turn-back sets its direction too (sVar203 = 270), and read as a scene every refusal went "mixed"
    majors = set(re.findall(r"CALL_(?:KF_)?EVENT\((\w+),", whole))
    scene = re.search(r"CALL_KF_EVENT|CALL_EVENT|SET_COUNT", body) or any(
        re.search(r"\b" + re.escape(v) + r" = [1-9]\d*;", body) for v in majors)
    # a branch that turns back on one path and plays a scene on another (a stage test inside it) is no whole-day refusal (review, 2026-11-27)
    if refuse and scene: return "mixed"
    if refuse: return "refuse"
    if scene: return "scene"
    return "other"


def branches(stem):
    """{(event, hit): set of kinds} for a field division's hits."""
    out = {}
    by_index, by_name = procedures(stem)
    for i, h in enumerate(hits(stem)):
        name, body = by_index.get(h[0x1C], (None, ""))
        m = re.search(r"if \(BIT_CHK\(96\) == 1\)\s*\{", body)
        if not m: continue
        for sub in re.findall(r"(SUB_KFEVT_\w+)\(", block_after(body, m.end() - 1)):
            sb = by_name.get(sub, "")
            vm = re.search(r"(\w+) = \((\w+) / 100\);", sb)
            if not vm: continue
            for cm in re.finditer(r"if \(" + re.escape(vm.group(1)) + r" == (\d+)\)", sb):
                out.setdefault((int(cm.group(1)), i), set()).add(classify(block_after(sb, cm.end()), sb))
    return out


def main():
    lines, refused = [], 0
    stems = sorted(os.path.basename(p)[5:-3] for p in glob.glob(os.path.join(EX, "EN", "FIELD", "HIT", "FHIT_*.BF"))
                   if b"KFEVT" in open(p, "rb").read())
    found = {}
    for s in stems:
        stem = "F" + s
        if not os.path.exists(os.path.join(EX, "BASE", "FIELD", "HIT", stem + ".HTB")): continue
        for (event, hit), kinds in sorted(branches(stem).items()):
            found[(event, stem, hit)] = kinds
            if "refuse" in kinds and "scene" not in kinds:
                lines.append(f"refuse {event} {stem} {hit}"); refused += 1
    for (event, stem), hs in MARKS.items():
        for hit in hs:
            kinds = found.get((event, stem, hit), set())
            if "scene" not in kinds: sys.exit(f"MARK {event} {stem} {hit}: not a scene branch in the script ({kinds or 'no branch'})")
            lines.append(f"mark {event} {stem} {hit}")
    events = len({k[0] for k in found})
    print(f"{len(stems)} scripts, {events} guided events, {refused} refused ways, {sum(len(v) for v in MARKS.values())} bookmarks")
    if "--write" in sys.argv:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write("# tools\\story_ways.py: a guided story day's refused ways and bookmarks (event = COUNT[16] / 100 while flag 96 is on)\n")
            f.write("\n".join(lines) + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
