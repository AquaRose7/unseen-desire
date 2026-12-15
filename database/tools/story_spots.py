#!/usr/bin/env python3
"""STORY SPOTS (Haru, 2026-11-15: "there are some places that need you to walk on a place to start a scene ... these are a little
confusing to some players"; Madarame's escape window at the top of his Palace, 153_9 hit 9): a field hit with NO prompt (HTB + 0x19 = 0)
whose procedure plays a story scene when Joker walks into its trigger AND that the story NEEDS. The game names them nowhere; the mod lists
them in Bookmarks as "Story spot" while the hit's own flags say its scene is still to come.

A walk-in scene: the developers' scene code in the procedure's own NAME (D02_04_e210_230_START, D00_01_e100_102_START), or a CALL_EVENT in
it or what it calls (three deep), or a FIELD SCRIPT it plays (FLD_SCRIPT_READ) whose messages carry a scene code: Madarame's
D02_TRE_TOP_CHECK_FIRST (153_9 hit 6, by the window) plays FSCR0153_009_130 (e210_230 / e210_231) and sets the flag the crane controls read
- a player's report and Haru, 2026-11-28: it was in no list. Only a script of the field's OWN major: every safe room's D_BRIEFING_SYS plays the
shared FSCR5000_100_000 (the team's talk menu), on only while flag 11131 is - set once in the game, at the end of Kamoshida's first safe-room
tutorial, with Joker already in its trigger; every other safe room clears it on entry. Twelve false spots, out (2026-11-28; NOT_STORY's BRIEFING).

ONE SCENE, SEVERAL TRIGGERS: the third column is the scene's group, the lowest hit of the triggers that are one scene - the same procedure, or two
each switched off by the other's flag (Kamoshida's 151_4 mini-scene has three entrances, Kaneshiro's guard room a left and a right look, Sae's card
room two) - never two scenes in a row (154_15's e246_111 turns 112 on). Bookmarks lists one row a scene, its nearest trigger (Haru, 2026-11-28: the new spots must not confuse). Left out: a puzzle's floor panels and gimmicks (Iweleth's D08_GIM01_PANEL01 ...), a locked door's message
(D02_01_e195_101_LOCK_EV), the map's updates, tutorials, ways on (GOTO / GO_TO: walkin_exits.py), ducts and rat walks. Cover spots (sub-type
14) are never one.

Of those, only the NEEDED (Haru, 2026-11-15, after walking Madarame's: "some of them were only things that trigger a dialog but not important
... no need for the unwanted marks"):
  - a REPEAT sets no flag of its own and plays every time: the game's "not this way" lines (Morgana's "Security's tight at the front
    entrance", Yusuke's "Leaving this way will be impossible", the ..._ng01 / _ng02 ones) — left out;
  - an OPTIONAL one sets a flag nothing else in the Palace reads (Madarame's voice over the Main Treasure Hall, e210_220) — left out;
  - a NEEDED one sets a flag that something else reads — another hit's presence, a BIT_CHK in the field's BOX / DOOR / HIT / INIT / NPC /
    OBJECT_HIT scripts — or raises the Palace's story counter (count 146) to a value one of those scripts GATES on (>=, >, ==; the "<="
    tests are the raises themselves). The escape window: its flag opens Door_EX_0005 and D02_WINDOW_CHECK reads it.
  ⚠ The event scripts are not read, and a field script a spot plays only decides that it IS a scene: a spot needed only through what one of
  those scripts reads is left out.
Counts (2026-11-15): 70 in the Palaces (150 the prologue's escape 5, 151 Kamoshida 13, 152 Kamoshida's first visits 4, 153 Madarame 6,
154 Kaneshiro 3, 155 Futaba 13, 156 Okumura 12, 157 Niijima 2, 159 Shido 7, 160 Qliphoth World 2, 161 Iweleth 2, 162 Maruki 1), Mementos'
first visit 3 (191), field 195 1, the real world 3 (January's meetings); 173 walk-in scenes in all before the needed-only rule.

Writes p5r.accessibility/navmesh/story_spots.txt: "F153_009_00 9" = field stem, hit index.
Usage: python story_spots.py [--write] [--verbose] [filter]     (filter: a stem prefix, e.g. F153; --verbose prints every walk-in scene
with its kind and what reads it)"""
import glob, os, re, struct, subprocess, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from walkin_exits import BF_DECOMPILER, EX, hits, procedures  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "p5r.accessibility", "navmesh", "story_spots.txt")
SCENE_CODE = re.compile(r"e\d{3}_\d{3}", re.I)
# BRIEFING: a safe room's D1xx_51_BRIEFING_HIT, the team's talk menu (D_BRIEFING_SYS) - on only with flag 11131, set once in the game at the end of
# Kamoshida's first safe-room tutorial with the screen kept dark and Joker already in the trigger, cleared by every other safe room's entry (2026-11-28)
NOT_STORY = re.compile(r"minimap|Tutorial|Tuto|GOTO|GO_TO|DUCT|ratwalk|GIM|LOCK|PANEL|BRIEFING", re.I)
COVER = 14
CACHE = os.path.join(os.environ.get("TEMP", "."), "p5r_bfall")
SCRIPT_DIRS = ("BOX", "DOOR", "HIT", "INIT", "NPC", "OBJECT_HIT")
SIZES = [3072, 3072, 5120, 512, 512, 512]       # the game's flag sections (MementosGates.FullId)
PROC = re.compile(r"void (\w+)\(\)\s*\{(.*?)\n\}", re.S)


def events(name, by_name, depth=3, seen=None):
    """The CALL_EVENTs in a procedure and what it calls."""
    seen = set() if seen is None else seen
    if name in seen or depth < 0: return set()
    seen.add(name)
    body = by_name.get(name, "")
    found = set(re.findall(r"CALL_EVENT\((\d+), (\d+)\)", body))
    for callee in re.findall(r"(\w+)\(\);", body):
        found |= events(callee, by_name, depth - 1, seen)
    return found


def tree(name, by_name, depth=3, seen=None):
    """A procedure's body and what it calls (three deep)."""
    seen = set() if seen is None else seen
    if name in seen or depth < 0: return ""
    seen.add(name)
    body = by_name.get(name, "")
    return body + "".join(tree(c, by_name, depth - 1, seen) for c in re.findall(r"(\w+)\(\);", body))


def script_flag(full):
    """A game flag id (section in the top nibble) as the scripts' flag number, or None."""
    s, n = full >> 28, full & 0xFFFFFFF
    return sum(SIZES[:s]) + n if s < len(SIZES) and n < SIZES[s] else None


def flow(path):
    os.makedirs(CACHE, exist_ok=True)
    out = os.path.join(CACHE, os.path.basename(os.path.dirname(path)) + "_" + os.path.basename(path) + ".flow")
    if not os.path.exists(out): subprocess.run([BF_DECOMPILER, path, out], capture_output=True)
    return open(out, encoding="utf-8", errors="replace").read() if os.path.exists(out) else ""


def script_scene(stem, name, by_name):
    """A field script of the field's own major the procedure plays (FLD_SCRIPT_READ, three deep) whose messages carry a scene code."""
    for a, b, c in re.findall(r"FLD_SCRIPT_READ\((\d+), (\d+), (\d+)\)", tree(name, by_name)):
        if int(a) != int(stem[1:4]): continue          # a shared system script (FSCR5000: the safe room's talk menu) is no scene
        path = os.path.join(EX, "EN", "SCRIPT", "FIELD", "FSCR%04d_%03d_%03d.BF" % (int(a), int(b), int(c)))
        if os.path.exists(path) and re.search(r"MSG(?:_MIND)?\(\w*" + SCENE_CODE.pattern, flow(path), re.I): return True
    return False


def walk_ins(stem):
    """The field's walk-in scenes: (hit index, procedure name)."""
    by_index, by_name = procedures(stem)
    out = []
    for i, h in enumerate(hits(stem)):
        if h[0x19] != 0 or h[0x1E] == COVER: continue
        name, _ = by_index.get(h[0x1C], ("", ""))
        if not name or NOT_STORY.search(name): continue
        if SCENE_CODE.search(name) or events(name, by_name) or script_scene(stem, name, by_name):
            out.append((i, name))
    return out


class Palace:
    """What a field group's scripts and hits read: every procedure of its field scripts, and every hit's presence flags."""

    def __init__(self, major, stems):
        self.procs = []                                  # (file, procedure, body)
        for d in SCRIPT_DIRS:
            for p in glob.glob(os.path.join(EX, "EN", "FIELD", d, "*%s_*.BF" % major)):
                self.procs += [(d + "/" + os.path.basename(p), n, b) for n, b in PROC.findall(flow(p))]
        self.presence = {}                               # script flag -> [(stem, hit)]
        for stem in stems:
            for i, h in enumerate(hits(stem)):
                for s in range(6):
                    f = struct.unpack_from("<I", h, s * 4)[0]
                    if f != 0xFFFFFFFF and (n := script_flag(f)) is not None: self.presence.setdefault(n, []).append((stem, i))

    def kind(self, stem, i, name, by_name):
        """("repeat" | "optional" | "needed", what reads it)."""
        body = tree(name, by_name)
        sets = {int(x) for x in re.findall(r"BIT_ON\((\d+)\)", body)}
        if not sets: return "repeat", "sets no flag"
        own = "HIT/FHIT_%s.BF" % stem[1:]
        readers = set()
        for n in sets:
            readers |= {"%s hit %d" % (st[1:8], j) for st, j in self.presence.get(n, []) if (st, j) != (stem, i)}
            readers |= {"%s:%s" % (f.split("/")[1][:-3], p) for f, p, b in self.procs
                        if not (f == own and p == name) and re.search(r"BIT_CHK\(%d\)" % n, b)}
        raised = [int(x) for x in re.findall(r"SET_COUNT\(146, (\d+)\)", body)]
        if raised:
            lo, hi = min(raised), max(raised)
            for f, p, b in self.procs:
                if p == name: continue
                for op, v in re.findall(r"GET_COUNT\(146\)\s*(>=|>|==)\s*(\d+)", b):
                    if lo <= int(v) <= hi and not (op == ">" and int(v) == hi):
                        readers.add("count %s %s: %s:%s" % (op, v, f.split("/")[1][:-3], p))
        if not readers: return "optional", "sets %s, read nowhere else" % sorted(sets)
        return "needed", ", ".join(sorted(readers))


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    flt = args[0] if args else "F"
    stems = {}
    for fbn in sorted(glob.glob(os.path.join(EX, "BASE", "FIELD", "DATA", flt + "*.FBN"))):
        stem = os.path.basename(fbn)[:-4]
        if os.path.exists(os.path.join(EX, "BASE", "FIELD", "HIT", stem + ".HTB")): stems.setdefault(stem[1:4], []).append(stem)
    rows, per, kinds = [], {}, {"repeat": 0, "optional": 0, "needed": 0}
    spots = []                                             # (stem, hit, procedure, what reads it) of the needed ones
    for major, group in sorted(stems.items()):
        found = [(stem, i, name) for stem in group for i, name in walk_ins(stem)]
        if not found: continue
        palace = Palace(major, group)
        for stem, i, name in found:
            kind, why = palace.kind(stem, i, name, procedures(stem)[1])
            kinds[kind] += 1
            if "--verbose" in sys.argv: print("%-8s %s %d %s  %s" % (kind, stem, i, name, why))
            if kind != "needed": continue
            spots.append((stem, i, name, why))
            per[major] = per.get(major, 0) + 1
    # ONE SCENE, SEVERAL TRIGGERS (union-find on the lowest hit): the same procedure in a field, or two whose scenes each switch the other OFF (a flag
    # one sets is in the other's "gone while ON" slots 3 - 5, both ways) - a flag that turns the other ON is a scene after it, not the same one
    group = {(s, i): i for s, i, _, _ in spots}
    def find(k):
        while group[k] != k[1]: k = (k[0], group[k])
        return k[1]
    # each spot's flags read ONCE (a field's scripts and hits were parsed again for every pair: review, 2026-11-28)
    by_field = {s: (procedures(s)[1], hits(s)) for s in {s for s, _, _, _ in spots}}
    sets = {(s, i): {int(x) for x in re.findall(r"BIT_ON\((\d+)\)", tree(n, by_field[s][0]))} for s, i, n, _ in spots}
    gone = {(s, i): {script_flag(f) for f in struct.unpack_from("<3I", by_field[s][1][i], 12) if f != 0xFFFFFFFF} for s, i, _, _ in spots}
    for s, i, n, w in spots:
        for t, j, m, v in spots:
            if t != s or j <= i or not (m == n or sets[(s, i)] & gone[(s, j)] and sets[(s, j)] & gone[(s, i)]): continue
            a, b = find((s, i)), find((s, j))
            if a != b: group[(s, max(a, b))] = min(a, b)
    for s, i, _, _ in spots: rows.append("%s %d %d" % (s, i, find((s, i))))
    print(" ".join("%s:%d" % kv for kv in sorted(per.items())))
    print("%d story spots (%d repeats and %d optional scenes left out)" % (len(rows), kinds["repeat"], kinds["optional"]))
    if "--write" in sys.argv:
        with open(OUT, "w", newline="\n") as f:
            f.write("# STORY SPOTS: a no-prompt hit whose script plays a story scene the story needs (field stem, hit index, the scene's group; database/tools/story_spots.py)\n")
            for r in rows: f.write(r + "\n")
        print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
