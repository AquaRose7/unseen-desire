r"""CHECK a battle's moments file (database\battle_moments\B<script>.txt) against the game, so no description fires in a wrong place
(Haru, 2026-11-29: "check that the boss descriptions won't trigger in weird / wrong places so we get sure"):

  python -X utf8 check_battle.py <B file> <decompiled battle scripts dir> [EN root]

For every "^" / "@" anchor:
  1. EVERY English game file whose text holds the fragment (EN root, default D:\P5R_Extracted\EN): none of the battles' SHARED text
     may (BATTLE\... outside each battle's own EVENT\SCRIPT\<script>.BF and MESSAGE\<script>\: a bark any battle can play) - FAIL
     SHARED BATTLE TEXT. A field's, camp's or another battle's own copy cannot play in this battle: counted, not failed.
  2. the battle script's messages holding it: each place the script SHOWS that message - its procedure, the conditions on its path,
     the cutscene playing with it (number and PLAY's units: 507 = Mishima) and, for "@", the cutscene that plays next.
     A fragment in no message of the script and in no file of the battle: FAIL NOT FOUND.
  3. names: every character name in the description must be named by this battle itself (a speaker or a line), else FAIL NAME.
Out: one block per anchor; the last line "OK" or the count of FAILs (exit 1)."""
import os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "field_moments"))
from moments import read_msgs   # noqa: E402

NAMES = ["Joker", "Ryuji", "Ann", "Morgana", "Yusuke", "Makoto", "Futaba", "Haru", "Akechi", "Sumire", "Kasumi", "Kamoshida",
         "Mishima", "Suzui", "Shiho", "Madarame", "Kaneshiro", "Okumura", "Sae", "Shido", "Maruki", "Takamaki", "Sakamoto"]
PROC = re.compile(r"^void (\w+)\(\)")
LOAD = re.compile(r"(\w+) = BTL_CUTSCENE_LOAD\(([^,]+), ([^)]+)\);")
PLAY = re.compile(r"BTL_CUTSCENE_PLAY\((\w+), ([^)]+)\);")
END = re.compile(r"BTL_CUTSCENE_END\((\w+)\);")
MSG = re.compile(r"\b(?:MSG|MSG_DEVIL|MSG_MIND|MSG_SYSTEM|SEL)\((\w+)")
# a message named by its INDEX plus a global the EXTRA procedure sets per version: Madarame's MSG((2 + sVar5), 0) - sVar5 = 40 in
# Royal's fight (BIT 11521), 0 in the old one; the index is the message's place in the .msg
MSG_AT = re.compile(r"\b(?:MSG|MSG_DEVIL|MSG_MIND|MSG_SYSTEM|SEL)\(\((\d+) \+ (sVar\d+)\)")


def places(flow, order=(), branches=()):
    """{message label: [(proc, conditions, (cutscene n, play args) or None, next cutscene or None)]} - every place the script shows it."""
    out, proc, conds, depth, cond = {}, None, [], 0, None
    handles, open_cut, pending = {}, None, []
    lines = flow.splitlines()
    for i, raw in enumerate(lines):
        line = raw.strip()
        m = PROC.match(line)
        if m:
            proc, conds, depth, cond, handles, open_cut, pending = m.group(1), [], 0, None, {}, None, []
            continue
        if proc is None:
            continue
        if line.startswith(("if ", "if(", "else if", "else")):
            cond = line                                   # its block opens on the next "{"
        for _ in range(line.count("}")):
            depth -= 1
            conds = [c for c in conds if c[0] < depth]
        for _ in range(line.count("{")):
            if cond:
                conds.append((depth, cond))
                cond = None
            depth += 1
        m = LOAD.search(line)
        if m:
            handles[m.group(1)] = m.group(3).strip()
            for p in pending:                          # an "@": what plays next
                p[3] = (handles[m.group(1)], None)
            pending = []
        m = PLAY.search(line)
        if m and m.group(1) in handles:
            open_cut = (handles[m.group(1)], m.group(2))
            for p in out.values():
                for e in p:
                    if e[3] is not None and e[3][1] is None and e[3][0] == open_cut[0]:
                        e[3] = open_cut
        if END.search(line):
            open_cut = None
        for label in MSG.findall(line):
            e = [proc, [c[1] for c in conds], open_cut, None]
            out.setdefault(label, []).append(e)
            pending.append(e)
        for base, var in MSG_AT.findall(line):
            for cond, values in branches:
                if var in values and 0 <= int(base) + values[var] < len(order):
                    e = [proc, [c[1] for c in conds] + [f"version: {cond}"], open_cut, None]
                    out.setdefault(order[int(base) + values[var]], []).append(e)
                    pending.append(e)
    return out


def anchors(path):
    proc, out = None, []
    for raw in open(path, encoding="utf-8").read().splitlines():
        line = raw.strip()
        if line.startswith("=="):
            proc = line[2:].strip()
        elif line[:1] in "^@" and "=>" in line:
            frag, text = (s.strip() for s in line[1:].split("=>", 1))
            out.append((proc, line[0], frag, text))
    return out


def game_files(root, frag):
    """Every file under root holding the fragment as bytes (the game's English text is ASCII), a space matching any line break
    or spaces: a message breaks its lines where the spoken line has a space ("distracted by attackin' / him!")."""
    words = [re.escape(w.encode("latin1", "ignore")) for w in frag.split()]
    needle, first, hits = re.compile(rb"\s+".join(words)), frag.split()[0].encode("latin1", "ignore"), []
    for dp, _, fs in os.walk(root):
        for f in fs:
            p = os.path.join(dp, f)
            try:
                data = open(p, "rb").read()
                if first in data and needle.search(data):
                    hits.append(os.path.relpath(p, root).replace("\\", "/"))
            except OSError:
                pass
    return hits


def main():
    bfile, src = sys.argv[1], sys.argv[2]
    en = sys.argv[3] if len(sys.argv) > 3 else r"D:\P5R_Extracted\EN"
    script = os.path.basename(bfile)[1:5].upper()
    msgs = read_msgs(os.path.join(src, script + ".msg"))
    flow = open(os.path.join(src, script + ".flow"), encoding="utf-8").read()
    from battle_moments import procedures, globals_by_branch
    # the message index counts EVERY entry, the choices too ("[sel SEL_REPORT_999_000 top]", which read_msgs does not take for a
    # header): Madarame's Royal lines were read 4 places off
    order = re.findall(r"^\[(?:msg|sel)\s+(\w+)", open(os.path.join(src, script + ".msg"), encoding="utf-8", errors="replace").read(),
                       re.M)
    where = places(flow, order, globals_by_branch(procedures(flow.splitlines())))
    spoken = " ".join(f"{s} {t}" for s, t in msgs.values())
    # the battle's own message files (its Special Order lines and their speakers: BATTLE\MESSAGE\<script>\*.BMD) name people too
    own_msgs = os.path.join(en, "BATTLE", "MESSAGE", script)
    if os.path.isdir(own_msgs):
        for f in os.listdir(own_msgs):
            spoken += " " + open(os.path.join(own_msgs, f), "rb").read().decode("latin1")
    own = (f"BATTLE/EVENT/SCRIPT/{script}.BF", f"BATTLE/MESSAGE/{script}/")
    fails = 0
    for proc, kind, frag, text in anchors(bfile):
        print(f"\n{kind}{frag}  [{proc}]\n    => {text[:110]}")
        files = game_files(en, frag)
        # only text that can play DURING this battle matters: the battle's shared files (barks, orders, system lines) - not another
        # battle's own script or message folder, nor a field, camp or event file
        other = [f for f in files if not f.startswith(own) and f.startswith("BATTLE/")
                 and not re.match(r"BATTLE/(EVENT/SCRIPT/[0-9A-F]{4}\.BF|MESSAGE/[0-9A-F]{4}/)", f)]
        elsewhere = [f for f in files if not f.startswith(own) and f not in other]
        if other:
            fails += 1
            print(f"    FAIL SHARED BATTLE TEXT: {other}")
        if elsewhere:
            print(f"    also outside this battle (cannot play in it): {len(elsewhere)} files")
        labels = [k for k, (s, t) in msgs.items() if frag.lower() in t.lower()]
        if not labels and not files:
            fails += 1
            print("    FAIL NOT FOUND")
        if not labels:
            print(f"    outside the script's messages: {files}")
        for k in labels:
            if not where.get(k):
                print(f"    {k} ({msgs[k][0]}): not traced (shown by a computed index this check cannot follow, or unused)")
            for p, conds, cut, nxt in where.get(k, []):
                c = " / ".join(conds) if conds else "always"
                print(f"    {k} ({msgs[k][0]}): {p}; {c}")
                print(f"        playing: {'cutscene %s, PLAY(%s)' % cut if cut else 'no cutscene'}"
                      + (f"; next: cutscene {nxt[0]}, PLAY({nxt[1]})" if kind == "@" and nxt else ""))
        for name in NAMES:
            # ASCII letter boundaries: in a decoded binary file the byte before a name can read as a letter ("\xf9Ryuji")
            if re.search(rf"(?<![A-Za-z]){name}(?![A-Za-z])", text) and not re.search(rf"(?<![A-Za-z]){name}(?![A-Za-z])", spoken):
                fails += 1
                print(f"    FAIL NAME: {name} is not named in this battle")
    print("\nOK" if not fails else f"\n{fails} FAIL")
    sys.exit(1 if fails else 0)


if __name__ == "__main__":
    main()
