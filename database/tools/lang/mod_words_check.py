"""THE MOD'S OWN WORDS, CHECKED (plan database\\plans\\2026-12-12-mod-words.md). The code says its English through
ModWords.Get("key", "English") / ModWords.Fill("key", "English {slot}", ...) / ModWords.Plural("key", n, "one", "other");
database\\gamedata\\mod_words.txt holds the other languages, each line with the fingerprint (FNV-1a 32) of the English it was written from.

    python -X utf8 database\\tools\\lang\\mod_words_check.py            the report: out-of-date lines, missing languages, slots a
                                                                       translation lost or added, keys no code asks for; exit 1 on
                                                                       an out-of-date line or a slot error
    python -X utf8 database\\tools\\lang\\mod_words_check.py --add F     F = lines KEY<TAB>LANG<TAB>text: written into the table with
                                                                       the FP of the code's English for KEY (a line for the same
                                                                       KEY and LANG is replaced); a KEY no code asks for is refused
    python -X utf8 database\\tools\\lang\\mod_words_check.py --todo      English still spoken outside the tables, by file (a heuristic:
                                                                       the count that drives to 0)
    python -X utf8 database\\tools\\lang\\mod_words_check.py --keys PREFIX   the code's keys and English under a prefix
                                                                       (help. = the mod menu's help, help_content.json: keyed by
                                                                       "help." + the fingerprint of each text's English)"""
import os, re, sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
SRC = os.path.join(ROOT, "p5r.accessibility")
TABLE = os.path.join(ROOT, "database", "gamedata", "mod_words.txt")
LANGS = ["FR", "IT", "DE", "ES", "JP", "KR", "SC", "TC"]
LIT = r'"((?:[^"\\]|\\.)*)"'


def fingerprint(text):
    h = 2166136261
    for ch in text:
        for unit in ([ord(ch)] if ord(ch) < 0x10000 else [0xD800 + ((ord(ch) - 0x10000) >> 10), 0xDC00 + ((ord(ch) - 0x10000) & 0x3FF)]):
            h ^= unit
            h = (h * 16777619) & 0xFFFFFFFF
    return f"{h:08x}"


# the same vector as ModWordsTests.Fingerprint_MatchesThePythonChecker_NonAscii: the two must never drift apart
assert fingerprint("Café — 日本 😀 Señor") == "5e4d47e0", "fingerprint() no longer matches ModWords.Fingerprint"


def strip_comment(line):
    """The line without a trailing // comment: the first // with an even count of quotes before it (outside a string; a heuristic)."""
    i = 0
    while True:
        i = line.find("//", i)
        if i < 0: return line
        if len(re.findall(r'(?<!\\)"', line[:i])) % 2 == 0: return line[:i]
        i += 2


def unescape(s):
    return re.sub(r'\\(.)', lambda m: {"n": "\n", "t": "\t", "\\": "\\", '"': '"'}.get(m.group(1), m.group(1)), s)


CONFLICTS = []
UNREADABLE = []


def code_keys():
    """key -> (english, where) for every ModWords call with literal arguments."""
    keys = {}

    def register(key, en, rel):   # one key, one English: a second English under the same key is a CONFLICT, whatever the call
        if key in keys and keys[key][0] != en: CONFLICTS.append((key, keys[key][0], en, rel))
        keys[key] = (en, rel)

    pat_get = re.compile(r'ModWords\.(?:Get|Fill)\(\s*' + LIT + r'\s*,\s*' + LIT)
    pat_plural = re.compile(r'ModWords\.Plural\(\s*' + LIT + r'\s*,[^,]+,\s*' + LIT + r'\s*,\s*' + LIT)
    for dp, _, files in os.walk(SRC):
        if "legacy" in dp or os.sep + "obj" in dp or os.sep + "bin" in dp: continue
        for f in files:
            if not f.endswith(".cs"): continue
            path = os.path.join(dp, f)
            # a call inside a comment (a whole line or a trailing one) asks for nothing
            text = "\n".join(strip_comment(l) for l in open(path, encoding="utf-8").read().split("\n") if not l.lstrip().startswith("//"))
            if f == "ModWords.cs": text = re.sub(r'(?<![.\w])(Get|Fill|Plural)\(', r'ModWords.\1(', text)
            rel = os.path.relpath(path, SRC)
            for m in pat_get.finditer(text):
                register(m.group(1), unescape(m.group(2)), rel)
            for m in pat_plural.finditer(text):
                register(m.group(1) + ".one", unescape(m.group(2)), rel)
                register(m.group(1) + ".other", unescape(m.group(3)), rel)
            if f != "ModWords.cs":   # a key the scan cannot read, or an English split over literals: its fingerprint would never match
                for m in re.finditer(r'ModWords\.(Get|Fill|Plural|List)\(', text):
                    rest = text[m.end():m.end() + 600]
                    unreadable = not re.match(r'\s*"', rest) \
                        or (m.group(1) in ("Get", "Fill") and re.match(r'\s*' + LIT + r'\s*,\s*(?:\$|' + LIT + r'\s*\+|[^"\s])', rest)) \
                        or (m.group(1) == "Plural" and not pat_plural.match("ModWords.Plural(" + rest))   # its English not two literals
                    if unreadable: UNREADABLE.append((rel, rest.strip().split("\n")[0][:80]))
            for m in re.finditer(r'ModWords\.List\(\s*' + LIT + r'\s*,', text):   # List("key", "a", "b", ...) -> key.0, key.1 ...
                end = text.find(")", m.end())
                for i, w in enumerate(re.findall(LIT, text[m.end():end])):
                    register(f"{m.group(1)}.{i}", unescape(w), rel)
    for en in help_texts():   # the mod menu's help (ModWords.Help): each text keyed by its own English
        keys["help." + fingerprint(en)] = (en, "help_content.json")
    return keys


HELP = os.path.join(ROOT, "database", "help_content.json")


def help_texts():
    """Every name and text of help_content.json, in the file's order, each once."""
    import json
    seen = []
    def walk(x):
        if isinstance(x, str):
            if x and x not in seen: seen.append(x)
        elif isinstance(x, dict):
            for k in ("name", "text", "items"):
                if k in x: walk(x[k])
            for k, v in x.items():
                if k not in ("name", "text", "items"): walk(v)
        elif isinstance(x, list):
            for v in x: walk(v)
    walk(json.load(open(HELP, encoding="utf-8")))
    return seen


def read_table():
    rows = []
    if os.path.exists(TABLE):
        for line in open(TABLE, encoding="utf-8").read().split("\n"):
            rows.append(line)
    return rows


def slots(text):
    return sorted(set(re.findall(r"\{[a-z0-9_]+\}", text)))


def report():
    keys = code_keys()
    bad = 0
    have = {}
    orphans = set()
    for line in read_table():
        if not line or line.startswith("#"): continue
        p = line.split("\t")
        if len(p) != 4:
            print("MALFORMED", line); bad += 1; continue
        key, lang, fp, text = p
        have.setdefault(key, set()).add(lang)
        if key not in keys:
            print(f"ORPHAN    {key} {lang}: no code asks for it (--prune drops it)"); bad += 1; orphans.add(key); continue
        english = keys[key][0]
        if fp != fingerprint(english):
            print(f"OUTDATED  {key} {lang}: the English is now \"{english}\""); bad += 1
        if slots(text) != slots(english):
            print(f"SLOTS     {key} {lang}: {slots(text)} vs English {slots(english)}"); bad += 1
        tokens = lambda t: sorted(re.findall(r"<[A-Za-z]+>", t))
        if tokens(text) != tokens(english):
            print(f"KEYS      {key} {lang}: {tokens(text)} vs English {tokens(english)}"); bad += 1
        # a space the English has at an end, lost (a word glued to the next); the languages written without spaces (JP, SC, TC) may drop it
        lost = (english[:1] == " " and text[:1] != " " and lang in ("FR", "IT", "DE", "ES")) \
            or (english[-1:] == " " and text[-1:] != " " and lang in ("FR", "IT", "DE", "ES", "KR"))
        if lost:
            print(f"SPACE     {key} {lang}: the English \"{english}\" starts or ends with a space, \"{text}\" lost it"); bad += 1
    missing = [(k, [l for l in LANGS if l not in have.get(k, set())]) for k in sorted(keys)]
    missing = [(k, ls) for k, ls in missing if ls]
    for k, ls in missing:
        print(f"MISSING   {k}: {' '.join(ls)}   ({keys[k][1]})"); bad += 1
    old_help = [k for k in orphans if k.startswith("help.")]
    new_help = [k for k, _ in missing if k.startswith("help.")]
    if old_help and new_help:   # a help text is keyed by its own English: an edit shows as an orphan and a new key, not OUTDATED
        print(f"HELP      {len(new_help)} help text(s) new or edited and {len(old_help)} no longer in help_content.json: write the new "
              f"ones (--keys help.), then --prune drops the old")
    for where, what in UNREADABLE:
        print(f"UNREADABLE {where}: {what}  (the key and the English must be plain literals)"); bad += 1
    for k, a, b, where in CONFLICTS:
        print(f"CONFLICT  {k}: \"{a}\" and \"{b}\" ({where})"); bad += 1
    print(f"{len(keys)} keys in the code, {sum(len(v) for v in have.values())} lines, {len(missing)} keys missing a language, "
          f"{bad} errors")
    return 1 if bad else 0


def prune(dry=False):
    """Drops the lines no code asks for (ORPHAN): a key removed from the code, a help text edited. --dry lists them, writes nothing
    (the leftovers review, 2026-12-13: a key built at run time would read as ORPHAN and go)."""
    keys = code_keys()
    rows = read_table()
    kept = [r for r in rows if not r or r.startswith("#") or len(r.split("\t")) != 4 or r.split("\t")[0] in keys]
    if dry:
        for r in rows:
            if r not in kept: print("WOULD DROP", r.split("\t")[0], r.split("\t")[1])
        print(f"{len(rows) - len(kept)} lines would be dropped (nothing written)")
        return 0
    text = "\n".join(kept)
    if not text.endswith("\n"): text += "\n"
    open(TABLE, "w", encoding="utf-8", newline="\n").write(text)
    print(f"{len(rows) - len(kept)} lines dropped")
    return 0


def add(path):
    keys = code_keys()
    rows = read_table()
    index = {}
    for i, line in enumerate(rows):
        p = line.split("\t")
        if len(p) == 4 and not line.startswith("#"): index[(p[0], p[1])] = i
    refused = 0
    added = 0
    for raw in open(path, encoding="utf-8").read().split("\n"):
        raw = raw.rstrip("\r")
        if not raw or raw.startswith("#"): continue
        p = raw.split("\t")
        if len(p) != 3 or p[1] not in LANGS:
            print("BAD LINE", raw); refused += 1; continue
        key, lang, text = p
        if key not in keys:
            print("NO CODE ASKS FOR", key); refused += 1; continue
        if slots(text) != slots(keys[key][0]):
            print(f"SLOTS {key} {lang}: {slots(text)} vs {slots(keys[key][0])}"); refused += 1; continue
        line = f"{key}\t{lang}\t{fingerprint(keys[key][0])}\t{text}"
        if (key, lang) in index: rows[index[(key, lang)]] = line
        else:
            if rows and rows[-1] == "": rows.insert(len(rows) - 1, line); index[(key, lang)] = len(rows) - 2
            else: rows.append(line); index[(key, lang)] = len(rows) - 1
        added += 1
    text = "\n".join(rows)
    if not text.endswith("\n"): text += "\n"
    open(TABLE, "w", encoding="utf-8", newline="\n").write(text)
    print(f"{added} lines written, {refused} refused")
    return 1 if refused else 0


SPOKEN = re.compile(r'"([A-Za-z][^"{}]*[a-z][^"{}]*)"')


# a hotkey's name (the log's and F2's internal one; F2 says KeyHelp's words), a task's name, an English word a table is looked up by
KEY_NAME = re.compile(r"\b(?:Hotkeys\.Register|ListKey|CursorKey|MapKey|Register)\(\s*\"|TaskRegistry\.|const string \w*Task\b")


def todo():
    """English still spoken outside the tables: string literals with a lower-case word, in lines that are not logs, comments,
    looks or table calls (a heuristic; the count drives to 0)."""
    skip_line = re.compile(r'Log(?:Debug|Error|Once)?\(|^\s*//|///|ModWords\.|ScreenWords\.Get|nameof\(|\[DllImport|FindNode\(|Thread|Name = "|'
                           r'Look\s*=|Looks?\.|KeyLayout|"P5RAccess')
    counts = {}
    for dp, _, files in os.walk(SRC):
        if "legacy" in dp or "Template" in dp or os.sep + "obj" in dp or os.sep + "bin" in dp: continue
        for f in files:
            if not f.endswith(".cs") or f in ("ModWords.cs", "ScreenWords.cs", "GameTutorialPages.cs", "BattleTest.cs"): continue
            path = os.path.join(dp, f)
            n = 0
            within = False   # a statement that started on a skipped line (a ModWords.List over several lines, a Log's tail) runs to its ';'
            for line in open(path, encoding="utf-8"):
                code = strip_comment(line).rstrip()
                if within:
                    within = not code.endswith(";")
                    continue
                if skip_line.search(line) or KEY_NAME.search(line) or re.search(r"//.*\blang:", line):
                    within = bool(code) and not code.endswith((";", "{", "}")) and not line.lstrip().startswith("//")
                    continue
                n += len([m for m in SPOKEN.finditer(code) if " " in m.group(1) or m.group(1)[0].isupper()])
            if n: counts[os.path.relpath(path, SRC)] = n
    for k, v in sorted(counts.items(), key=lambda kv: -kv[1]): print(f"{v:5}  {k}")
    print(f"{sum(counts.values())} English literals in {len(counts)} files")
    print()
    found = interpolated()
    for where, outside, line in found: print(f"{where}: {outside}  ::  {line[:120]}")
    print(f"{len(found)} interpolated strings with English words outside their holes (logs, ids and file names left out; a")
    print("line marked // lang: is settled) - each is spoken English or an internal key: look")


SKIP_INTERP = ("legacy", "BattleTest", "SceneTest", os.sep + "Describe" + os.sep, "Showtimes", "AllOutLooks", "PicturePuzzleRules",
               "GameTutorialPages", "ModWords.cs", "ScreenWords.cs", "Utils.cs", "ModSettings.cs", "Template", "DayPanelWords",
               "SayuriPaintings")   # the descriptions (Describe, the looks): their own step
# a call whose text goes to the LOG only: the walk's and the drive's stop reasons (End's first argument), the map screen's why,
# a replan's why, a wall rule's untold reason; a statement that starts on such a line is skipped until its ';'
LOG_ONLY = re.compile(r"\b(?:Log|LogDebug|LogError|LogOnce|WriteLine|End|Unread|Replan)\(|NotTold\.Add\(|Exception\(|problem = \$")


def interp_literals(line):
    """The bodies of the $"..." strings on a line, holes kept ({x}), strings inside a hole skipped."""
    i = 0
    while True:
        i = line.find('$"', i)
        if i < 0: return
        if i > 0 and line[i - 1] not in " \t(,=?:+[{!@":   # a regex's "$" at a verbatim string's end ("...evt$"), not a string
            i += 2; continue
        j, depth, body = i + 2, 0, []
        while j < len(line):
            c = line[j]
            if c == '\\' and depth == 0: body.append(line[j:j + 2]); j += 2; continue
            if c == '{':
                if j + 1 < len(line) and line[j + 1] == '{' and depth == 0: body.append("{{"); j += 2; continue
                depth += 1
            elif c == '}':
                if depth == 0 and j + 1 < len(line) and line[j + 1] == '}': body.append("}}"); j += 2; continue
                depth -= 1
            elif c == '"' and depth == 0: break
            elif c == '"' and depth > 0:
                k = line.find('"', j + 1)
                if k < 0: break
                body.append(line[j:k + 1]); j = k + 1; continue
            body.append(c); j += 1
        yield "".join(body)
        i = j + 1


def interpolated():
    out = []
    for dp, _, files in os.walk(SRC):
        if os.sep + "obj" in dp or os.sep + "bin" in dp: continue
        for f in files:
            path = os.path.join(dp, f)
            if not f.endswith(".cs") or any(x in path for x in SKIP_INTERP): continue
            in_log = False
            for n, line in enumerate(open(path, encoding="utf-8"), 1):
                t = line.strip()
                code = strip_comment(line).rstrip()
                if in_log:
                    in_log = not code.endswith(";")
                    continue
                if LOG_ONLY.search(code):
                    in_log = not code.endswith(";") and not code.endswith("{")
                    continue
                if t.startswith("//") or re.search(r"//.*\blang:", line): continue
                for body in interp_literals(strip_comment(line)):
                    outside = re.sub(r"\{[^{}]*(\{[^{}]*\}[^{}]*)*\}", "\u2022", body)
                    if re.search(r"\.(FBN|BIN|DDS|tri|txt|json)\b", outside): continue   # a file name
                    if re.fullmatch(r"[a-z0-9_.|#:\u2022 ,()-]*", outside) and " " not in outside.strip("\u2022 ,"): continue   # an id
                    if re.search(r"[A-Za-z]{3,}", outside):
                        out.append((f"{os.path.relpath(path, SRC)}:{n}", outside[:70], t))
                    # English INSIDE a hole too: a conditional's literal ({(isNew ? ", new" : "")}) is said as it stands unless a
                    # table call takes it (2026-12-14: ", new", ", bonus", ", fitted" ... were English in every language)
                    for hole in re.findall(r"\{((?:[^{}]|\{[^{}]*\})*)\}", body):
                        for lit in re.finditer(r'"((?:[^"\\]|\\.)*)"', hole):
                            words = lit.group(1)
                            if not re.search(r"[A-Za-z]{3,}", words) or re.fullmatch(r"[A-Za-z0-9_.#:-]*", words): continue   # no word / an id
                            before = hole[:lit.start()]
                            if re.search(r"(ModWords\.\w+|ScreenWords\.\w+|DescWords\.\w+|NavNames\.\w+|Compass\.\w+|Keys\w*)\([^()]*$", before):
                                continue                                           # the table call's own English
                            out.append((f"{os.path.relpath(path, SRC)}:{n}", f"in a hole: \"{words[:50]}\"", t))
    return out


def show(prefix):
    for k, (en, where) in sorted(code_keys().items()):
        if k.startswith(prefix): print(f"{k}\t{en}\t({where})")


if __name__ == "__main__":
    a = sys.argv[1:]
    if a[:1] == ["--add"]: sys.exit(add(a[1]))
    if a[:1] == ["--todo"]: todo(); sys.exit(0)
    if a[:1] == ["--prune"]: sys.exit(prune(dry="--dry" in a))
    if a[:1] == ["--keys"]: show(a[1] if len(a) > 1 else ""); sys.exit(0)
    sys.exit(report())
