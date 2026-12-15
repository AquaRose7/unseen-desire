# -*- coding: utf-8 -*-
"""THE DESCRIPTIONS' ENGLISH LINES AND THEIR TRANSLATIONS (plan database\\plans\\2026-12-13-descriptions.md). A line is the text the mod
says, cut as the mod cuts it (SceneScript.Parse + its conditions; LookTable.Parse's values); its key is the FNV-1a 64 fingerprint of
that English (Components\\Describe\\DescWords), the table database\\gamedata\\desc_<LANG>.txt holds "FP<TAB>translation".
    python -X utf8 database\\tools\\lang\\desc_lines.py --lines <out.tsv> [--scenes <list file>|all] [--looks speaker,place,...|all]
                                                         English lines of a scope, once each: "FP<TAB>English"
    python -X utf8 database\\tools\\lang\\desc_lines.py --check <LANG> <tsv>      a translator's output: tokens, English left, FPs
    python -X utf8 database\\tools\\lang\\desc_lines.py --add <LANG> <tsv>        checked lines into the table (refuses a failing one)
    python -X utf8 database\\tools\\lang\\desc_lines.py --status <LANG> [scope]   how much of a scope has a current translation
    python -X utf8 database\\tools\\lang\\desc_lines.py --todo <LANG> <out.tsv>    every line still without a current translation
    python -X utf8 database\\tools\\lang\\desc_lines.py --raw [src dir]          look constants the code says without DescWords (must be 0)
  (--moments adds the field and battle moments to a scope)"""
import glob, os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
SCENES = os.path.join(ROOT, "database", "scenes")
GAMEDATA = os.path.join(ROOT, "database", "gamedata")
LOOKS = {"attic", "hook", "object", "outfit", "painting", "persona", "piece", "place", "shadow", "skill", "speaker"}
LANGS = ["FR", "IT", "DE", "ES", "JP", "KR", "SC", "TC"]
ASIAN = {"JP", "KR", "SC", "TC"}
TIME = re.compile(r"^(\d+):(\d{1,2}(?:\.\d+)?)\s+(\S.*)$")
TOKEN = re.compile(r"\{[a-z]+\}")
VARIANT = re.compile(r"\[[^\[\]|]*\{player\}[^\[\]|]*\|[^\[\]|]*\]")   # as SceneScript.Variant: words may stand beside {player} ("[à {player}|au garçon]")


def fp(text):
    h = 0xcbf29ce484222325
    for ch in text:
        for unit in ([ord(ch)] if ord(ch) < 0x10000 else [0xD800 + ((ord(ch) - 0x10000) >> 10), 0xDC00 + ((ord(ch) - 0x10000) & 0x3FF)]):
            h ^= unit
            h = (h * 0x100000001B3) & 0xFFFFFFFFFFFFFFFF
    return f"{h:016x}"


# the same vector as DescWordsTests.Fingerprint_MatchesThePythonTool_NonAscii
assert fp("a") == "af63dc4c8601ec8c" and fp("Café — 日本 😀 Señor") == "e0216f55a3528420", "fp() no longer matches DescWords.Fingerprint"


def unconditioned(text):
    """SceneScript.Conditioned without the flags: the text after its "?n" / "!n" conditions."""
    rest = text
    while len(rest) > 1 and rest[0] in "?!" and rest[1].isdigit():
        end = 1
        while end < len(rest) and rest[end].isdigit(): end += 1
        rest = rest[end:].lstrip()
    return rest


def scene_texts(path):
    """SceneScript.Parse: an anchored line's text after "=>", a timed line's after its time; then its conditions."""
    out = []
    for raw in open(path, encoding="utf-8").read().split("\n"):
        line = raw.strip()
        if not line or line[0] == "#": continue
        if line[0] in "@^":
            arrow = line.find("=>")
            if arrow < 0: continue
            at, say = line[1:arrow].strip(), line[arrow + 2:].strip()
            if at and say: out.append(unconditioned(say))
            continue
        m = TIME.match(line)
        if m: out.append(unconditioned(m.group(3).strip()))
    return [t for t in out if t]


def look_texts(path):
    """LookTable.Parse: the value after the first tab, trimmed (anchor keys too); the Shadows' table its name and look
    (ShadowLookText.Parse: SYM<model> TAB name TAB look), the grappling hook's its fourth column (HookLookText.Parse, said through
    SceneCues.Render: after its conditions)."""
    base = os.path.basename(path)
    if base == "shadow_looks.txt":
        out = []
        for raw in open(path, encoding="utf-8").read().split("\n"):
            p = raw.rstrip("\r").split("\t")
            if len(p) < 3 or not p[0].startswith("SYM") or not p[0][3:].isdigit(): continue
            out += [t for t in (p[1].strip(), p[2].strip()) if t]
        return out
    if base == "hook_looks.txt":
        out = []
        for raw in open(path, encoding="utf-8").read().split("\n"):
            p = raw.rstrip("\r").split("\t")
            if len(p) < 4 or not p[0].strip().lstrip("-").isdigit(): continue
            try: int(p[2].strip(), 16)
            except ValueError: continue
            if p[3].strip(): out.append(unconditioned(p[3].strip()))
        return out
    out = []
    for raw in open(path, encoding="utf-8").read().split("\n"):
        line = raw.rstrip("\r")
        if not line or line[0] == "#": continue
        tab = line.find("\t")
        if tab <= 0 or tab == len(line) - 1: continue
        if not line[:tab].strip(): continue
        value = line[tab + 1:].strip()
        if value: out.append(value)
    return out


def moment_texts(path):
    """FieldMomentText.Parse: each "== proc" section's scene lines (SceneScript.Parse), its "end => text" lines and its
    "start count|flag N -> V [if count|flag N = V] => text" line (said when the script's state changes: 2026-12-14) and its
    "pose R -> V [if pose R = V] => text" lines (said each time a part's animation turns: 2026-12-15)."""
    out = scene_texts(path)
    for raw in open(path, encoding="utf-8").read().split("\n"):
        line = raw.strip()
        if line.startswith("end") and line[3:].lstrip().startswith("=>") or (re.match(r"^(start\s+(count|flag)|pose)\s+\d+\s*->", line) and "=>" in line):
            say = line[line.find("=>") + 2:].strip()
            if say: out.append(say)
    return out


SRC = os.path.join(ROOT, "p5r.accessibility")
LIT = r'"((?:[^"\\]|\\.)*)"'
CONCAT = r'((?:"(?:[^"\\]|\\.)*"\s*\+?\s*)+)'


def unescape(t):
    return re.sub(r'\\(u[0-9a-fA-F]{4}|.)', lambda m: chr(int(m.group(1)[1:], 16)) if m.group(1)[0] == "u" and len(m.group(1)) == 5
                  else {"n": "\n", "t": "\t", "\\": "\\", '"': '"'}.get(m.group(1), m.group(1)), t)


def code_texts():
    """Descriptions written in the code: the literal template of every DescWords.Say / Fill call (a concatenation of literals only:
    one with a variable in it is not readable, and says its English), and the look CONSTANTS given to Looks.After / FirstBefore."""
    out = []
    for p in sorted(glob.glob(os.path.join(SRC, "**", "*.cs"), recursive=True)):
        if any(x in p for x in ("legacy", os.sep + "obj" + os.sep, os.sep + "bin" + os.sep, "BattleTest", "SceneTest")): continue
        s = "\n".join(l for l in open(p, encoding="utf-8").read().split("\n") if not l.lstrip().startswith("//"))
        for m in re.finditer(r"DescWords\.(?:Say|Fill|En)\(\s*" + CONCAT, s):
            rest = s[m.end():].lstrip()
            if rest[:1] not in (",", ")"): continue   # a variable joined on: not a literal
            out.append(unescape("".join(re.findall(LIT, m.group(1)))))
        used = set(re.findall(r"Looks\.(?:After|FirstBefore)\([^;]*?,\s*\"[^\"]*\",\s*(\w+)\s*\)", s))
        for m in re.finditer(r"const string (\w+)\s*=\s*" + CONCAT + r"\s*;", s):
            if m.group(1) in used or "Look" in m.group(1):
                out.append(unescape("".join(re.findall(LIT, m.group(2)))))
    return [t for t in out if t.strip()]


MOMENTS = [os.path.join(ROOT, "database", "field_moments"), os.path.join(ROOT, "database", "battle_moments")]


def scope_lines(scenes=None, looks=None, moments=False):
    lines = []
    if moments:
        for folder in MOMENTS:
            for p in sorted(glob.glob(os.path.join(folder, "*.txt"))): lines += moment_texts(p)
    if scenes:
        if scenes == "all": codes = [os.path.basename(p)[:-4] for p in sorted(glob.glob(os.path.join(SCENES, "*.txt")))]
        else: codes = [l.strip() for l in open(scenes, encoding="utf-8") if l.strip()]
        for c in codes:
            p = os.path.join(SCENES, c + ".txt")
            if os.path.exists(p): lines += scene_texts(p)
    if looks:
        names = sorted(LOOKS) if looks == "all" else looks.split(",")
        for n in names: lines += look_texts(os.path.join(GAMEDATA, f"{n}_looks.txt"))
    seen, out = set(), []
    for t in lines:
        if t not in seen: seen.add(t); out.append(t)
    return out


def table_path(lang): return os.path.join(GAMEDATA, f"desc_{lang}.txt")


def read_table(lang):
    t = {}
    p = table_path(lang)
    if os.path.exists(p):
        for raw in open(p, encoding="utf-8").read().split("\n"):
            if len(raw) > 17 and raw[16] == "\t" and raw[0] != "#": t[raw[:16]] = raw[17:]
    return t


def problems(english, said, lang):
    """What is wrong with a translation (empty: nothing)."""
    out = []
    if not said.strip(): out.append("empty")
    if "\t" in said or "\n" in said: out.append("a tab or a line break")
    if sorted(TOKEN.findall(english)) != sorted(TOKEN.findall(said)): out.append(f"tokens {TOKEN.findall(said)} vs {TOKEN.findall(english)}")
    if len(VARIANT.findall(english)) != len(VARIANT.findall(said)): out.append("a [{player}|...] lost or added")
    if said.strip() == english.strip() and len(TOKEN.sub("", english).split()) > 2: out.append("left in English")
    plain = said   # a colon or semicolon makes a voice pause oddly; one inside English copied from the English line is drawn text
    for m in re.finditer(r"[A-Za-z][A-Za-z']*[:;] [A-Za-z][A-Za-z']*", said):
        if m.group(0) in english: plain = plain.replace(m.group(0), "")
    if re.search(r"[:;：；]", plain): out.append("a colon or semicolon: use the comma or a full stop")
    if lang == "KR" and re.search(r"[}\]](이|가|을|를|은|는|와|과|으로|로)(?!\()", said):   # the name is the player's: 이(가), 을(를) ...
        out.append("a particle right after a slot must be its either-form (이(가), 을(를), 은(는), 와(과), (으)로)")   # a line of slots alone is the same in every language
    if lang in ASIAN:   # mostly English letters = not translated; a sign or a logo DRAWN in English stays English (Haru, 2026-12-13)
        bare = VARIANT.sub("", TOKEN.sub("", said))
        drawn = set(w.lower() for w in re.findall(r"[A-Za-z]+", english))
        bare = re.sub(r"[A-Za-z]+", lambda m: "" if m.group(0).lower() in drawn else m.group(0), bare)   # copied from the English: drawn
        latin = len(re.findall(r"[A-Za-z]", bare))
        letters = len(re.findall(r"[^\W\d_]", bare))
        if letters and latin / letters > 0.5: out.append(f"mostly English letters ({latin} of {letters})")
    return out


def read_tsv(path):
    rows = []
    for raw in open(path, encoding="utf-8").read().split("\n"):
        raw = raw.rstrip("\r")
        if not raw or raw.startswith("#"): continue
        p = raw.split("\t")
        if len(p) >= 2: rows.append((p[0].strip(), p[-1]))
    return rows


def corpus():
    c = {fp(t): t for t in scope_lines("all", "all", moments=True)}
    for t in code_texts(): c.setdefault(fp(t), t)
    return c


def check(lang, path, quiet=False):
    eng = corpus()
    bad = 0
    rows = read_tsv(path)
    for key, said in rows:
        if key not in eng:
            print(f"NO SUCH LINE {key}"); bad += 1; continue
        for p in problems(eng[key], said, lang):
            print(f"{key}: {p}\n   EN {eng[key][:140]}\n   {lang} {said[:140]}"); bad += 1
    print(f"{len(rows)} lines, {bad} problems")
    return bad


def add(lang, path):
    eng = corpus()
    table = read_table(lang)
    added = refused = 0
    for key, said in read_tsv(path):
        if key not in eng or problems(eng[key], said, lang): refused += 1; continue
        table[key] = said; added += 1
    with open(table_path(lang), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# THE DESCRIPTIONS IN {lang} (Components\\Describe\\DescWords): FP of the English line <TAB> its translation; desc_lines.py\n")
        for k in sorted(table): f.write(f"{k}\t{table[k]}\n")
    print(f"{added} lines added, {refused} refused; the table holds {len(table)}")
    return 1 if refused else 0


def status(lang, scenes=None, looks=None):
    lines = scope_lines(scenes, looks) if (scenes or looks) else list(corpus().values())
    table = read_table(lang)
    have = sum(1 for t in lines if fp(t) in table)
    words = sum(len(t.split()) for t in lines)
    print(f"{lang}: {have} of {len(lines)} lines translated ({words} English words in the scope); the table holds {len(table)}")


WRAPS = re.compile(r"(?:DescWords\.(?:Say|Fill)|Looks\.(?:After|FirstBefore))\s*\(")


def wrapped_spans(s):
    """The argument spans of every translating call in s (DescWords.Say / Fill, Looks.After / FirstBefore): (start, end), by
    parentheses alone (a description's text holds none that are unbalanced)."""
    out = []
    for m in WRAPS.finditer(s):
        depth, i = 1, m.end()
        while i < len(s) and depth:
            depth += {"(": 1, ")": -1}.get(s[i], 0); i += 1
        out.append((m.end(), i))
    return out


def raw_uses(src=None):
    """Look constants the code says RAW (Haru, 2026-12-14: "why this still english?" - the boot logos, the title, the Den and
    Metaverse trips were English in every language: their sites spoke the constant without DescWords). Every use of a
    `const string ...Look...` or a `string[] ...Looks` must sit inside DescWords.Say / Fill or Looks.After / FirstBefore (which
    translate). A Dictionary of looks is not followed: say its value through DescWords.Say; a use handed on (a tuple, a variable) carries
    `// desc: <where it is translated>` on its line. Prints each raw use; must be 0."""
    bad = 0
    for p in sorted(glob.glob(os.path.join(src or SRC, "**", "*.cs"), recursive=True)):
        if any(x in p for x in ("legacy", os.sep + "obj" + os.sep, os.sep + "bin" + os.sep)): continue
        s = "\n".join("" if l.lstrip().startswith("//") else l for l in open(p, encoding="utf-8").read().split("\n"))
        names = set(re.findall(r"const string (\w*Look\w*)\s*=", s)) | set(re.findall(r"string\[\]\s+(\w*Look\w*)\s*=", s))
        if not names: continue
        spans = wrapped_spans(s)
        for name in sorted(names):
            for m in re.finditer(r"\b" + name + r"\b", s):
                if re.search(r"(const string|string\[\])\s+$", s[max(0, m.start() - 24): m.start()]): continue   # its definition
                if s[m.start() - 1: m.start()] == ".": continue   # another type's member of the same name
                eol = s.find("\n", m.start())
                if "// desc:" in s[m.start(): eol if eol >= 0 else len(s)]: continue   # handed on to a translating call (said why)
                if any(a <= m.start() < b for a, b in spans): continue
                print(f"RAW {os.path.relpath(p, ROOT)}:{s.count(chr(10), 0, m.start()) + 1}  {name}"); bad += 1
    print(f"{bad} look constants said without DescWords")
    return bad

if __name__ == "__main__":
    a = sys.argv[1:]
    opt = lambda name: a[a.index(name) + 1] if name in a and a.index(name) + 1 < len(a) else None
    if a[:1] == ["--lines"]:
        lines = scope_lines(opt("--scenes"), opt("--looks"), "--moments" in a)
        with open(a[1], "w", encoding="utf-8", newline="\n") as f:
            for t in lines: f.write(f"{fp(t)}\t{t}\n")
        print(f"{len(lines)} lines, {sum(len(t.split()) for t in lines)} words -> {a[1]}")
    elif a[:1] == ["--check"]: sys.exit(1 if check(a[1], a[2]) else 0)
    elif a[:1] == ["--add"]: sys.exit(add(a[1], a[2]))
    elif a[:1] == ["--status"]: status(a[1], opt("--scenes"), opt("--looks"))
    elif a[:1] == ["--todo"]:   # every line of the corpus the language has no current translation for: "FP<TAB>English"
        table = read_table(a[1])
        todo = [(k, t) for k, t in corpus().items() if k not in table]
        with open(a[2], "w", encoding="utf-8", newline="\n") as f:
            for k, t in todo: f.write(f"{k}\t{t}\n")
        print(f"{len(todo)} lines, {sum(len(t.split()) for _, t in todo)} words to translate -> {a[2]}")
    elif a[:1] == ["--raw"]: sys.exit(1 if raw_uses(a[1] if len(a) > 1 else None) else 0)
    else: print(__doc__)
