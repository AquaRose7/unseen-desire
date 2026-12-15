"""THE TUTORIAL PAGES IN THE GAME'S OTHER LANGUAGES (2026-12-10; the rules: lang\\README.md): reads lang\\<CODE>\\pages.txt, wraps a page
to the language's line width, and checks a translation against English (game_pages.txt, the mod tutorials' .flow / .msg, ModTutorial's
controller pages). Used by build_tutorial.py (--lang, --check-lang)."""
import os, re, unicodedata

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
CODES = ["FR", "IT", "DE", "ES", "JP", "KR", "SC", "TC"]
CJK = {"JP", "KR", "SC", "TC"}
TABLE = {"EN": "P5R_EFIGS", "FR": "P5R_EFIGS", "IT": "P5R_EFIGS", "DE": "P5R_EFIGS", "ES": "P5R_EFIGS",
         "JP": "P5R_Japanese", "SC": "P5R_CHS", "TC": "P5R_CHT", "KR": "P5R_Korean"}
# measured on each language's own tutorial pages (2,000+ lines each): the Western ones run to ~50 letters, the Asian ones to ~25 wide characters
WIDTH = {"FR": 50, "IT": 50, "DE": 50, "ES": 50, "JP": 25, "KR": 25, "SC": 25, "TC": 25}
MAX_LINES = 4
MOD_STEMS = {15: "navigation", 16: "rooms", 17: "map_cursor", 18: "walking"}
NO_LINE_START = set("。、，．・：；？！」』）】〕〉》ー…,.!?:;)")   # a CJK line never begins with these (kinsoku)


_glyphs = {}


def glyphs(code):
    """The characters the language's font table can draw (as the mod reads the table: database\\tools\\lang\\glyph_coverage.load)."""
    if code not in _glyphs:
        import sys
        sys.path.insert(0, os.path.join(REPO, "database", "tools", "lang"))
        import glyph_coverage
        _glyphs[code] = {c for c in glyph_coverage.load(TABLE[code]) if len(c) == 1}
    return _glyphs[code]


def fullwidth(c):
    """A printable ASCII letter's full-width twin (P5R_CHS writes its ASCII rows so: Ａ, ！); a space stays."""
    return chr(ord(c) + 0xFEE0) if "!" <= c <= "~" else c


def drawable(c, code):
    """The language's font draws it: in its table, or a plain ASCII byte whose slot the table writes full-width (the game draws that
    slot's glyph for the byte)."""
    return c in " \t" or c in glyphs(code) or (c.isascii() and fullwidth(c) in glyphs(code))


# THE MOD'S KEYS IN A PAGE (keys by place, 2026-12-10): a page names a mod key as a token (<minus>, <P>, <brackets>; the mod's
# p5r.accessibility\Input\KeyWords.cs). The game's window draws a US keyboard's key, in the page's language (key_words.txt; English's words
# are these, KeyWords.cs's own); the mod says the page with the player's keys when their keyboard prints something else there.
KEY_TOKEN = re.compile(r"<([A-Za-z]+)>")
US_KEYS = {"minus": "-", "equals": "=", "lbracket": "[", "rbracket": "]", "backslash": "\\", "semicolon": ";", "apostrophe": "'",
           "grave": "`", "comma": ",", "period": ".", "slash": "/"}
EN_WORDS = {"-": "minus", "=": "equals", "[": "left bracket", "]": "right bracket", "\\": "backslash", ";": "semicolon", "'": "apostrophe",
            "`": "grave", ",": "comma", ".": "period", "/": "slash"}
EN_PAIRS = {"brackets": "the brackets", "lrbracket": "left and right bracket", "lrbrackets": "left and right brackets",
            "lorrbracket": "left or right bracket", "abracket": "a bracket"}
_key_words = None


def key_words():
    """{code: {key: word}} from key_words.txt (a character, or pair / and / or / space)."""
    global _key_words
    if _key_words is None:
        _key_words = {}
        for raw in open(os.path.join(HERE, "key_words.txt"), encoding="utf-8"):
            line = raw.rstrip("\r\n")
            if not line or line.startswith("#"): continue
            code, key, word = line.split("\t")
            _key_words.setdefault(code, {})[key] = word
    return _key_words


def key_token(name):
    """The token's lower-case name if it is a key token (KeyWords.IsKnown), else None."""
    if len(name) == 1: return name if "A" <= name <= "Z" else None
    low = name[0].lower() + name[1:]
    return low if low in US_KEYS or low in EN_PAIRS else None


def key_tokens(text):
    """The keys a page names, by their tokens' lower-case names, once each, sorted - every bracket phrase as "brackets" (a translation names
    the same keys as English, in its own words and as often as it likes)."""
    names = (key_token(m.group(1)) for m in KEY_TOKEN.finditer(text))
    return sorted({"brackets" if t in EN_PAIRS else t for t in names if t})


def render_keys(text, code):
    """The page as the game draws it: each key token as a US keyboard's key, in the page's language."""
    words = key_words().get(code, {})
    def word(m):
        name = m.group(1)
        low = key_token(name)
        if low is None: return m.group(0)
        if len(name) == 1: return name
        if low in EN_PAIRS: w = words.get("pair") or EN_PAIRS[low]
        else: w = words.get(US_KEYS[low]) or EN_WORDS[US_KEYS[low]]
        return w[0].upper() + w[1:] if name[0].isupper() else w
    return KEY_TOKEN.sub(word, text)


def read_pages(path):
    """{"titles": {entry: title}, "blocks": [(kind, number, [[text, pad or None]])]} - kind "MOD" for the mod's own tutorials."""
    titles, blocks = {}, []
    for raw in open(path, encoding="utf-8"):
        line = raw.rstrip("\r\n")
        if not line.strip() or line.startswith("#"):
            continue
        m = re.match(r"TITLE (\d+) (.+)$", line)
        if m:
            titles[int(m.group(1))] = m.group(2).strip()
            continue
        m = re.match(r"([A-Z]+) (\d+)\s*(#.*)?$", line)
        if m:
            blocks.append((m.group(1), int(m.group(2)), []))
        elif line.startswith("- "):
            blocks[-1][2].append([line[2:].strip(), None])
        elif line.startswith("  pad: "):
            blocks[-1][2][-1][1] = line[7:].strip()
        else:
            raise SystemExit(f"{path}: what is this line? {line!r}")
    return {"titles": titles, "blocks": blocks}


def english():
    """English in the same shape: game_pages.txt + the mod tutorials' pages (their .msg, unwrapped) and their controller pages."""
    blocks = []
    for kind, number, pages in read_pages(os.path.join(HERE, "game_pages.txt"))["blocks"]:
        blocks.append((kind, number, pages))
    pad = mod_pad_pages()
    titles = {}
    for entry, stem in MOD_STEMS.items():
        msg = open(os.path.join(HERE, stem + ".msg"), encoding="utf-8").read()
        pages = []
        for m in re.finditer(r"\[msg (\S+) \[([^\]]+)\]\]\n(.*)", msg):
            titles[entry] = m.group(2)
            text = re.sub(r"\[n\]\[w\]\[e\]$", "", m.group(3).strip())
            text = text.replace("[f 0 5 65278][s]", "").replace("[clr 2][f 1 10 22][clr 27]", "{Confirm}").replace("[n]", " ")
            pages.append([text, pad.get((entry, len(pages) + 1))])
        blocks.append(("MOD", entry, pages))
    return {"titles": titles, "blocks": blocks}


def mod_pad_pages():
    """mod_pad.txt: (entry, page) -> the controller's words of the mod's own tutorials (English)."""
    out = {}
    for raw in open(os.path.join(HERE, "mod_pad.txt"), encoding="utf-8"):
        line = raw.rstrip("\r\n")
        if not line or line.startswith("#"): continue
        key, text = line.split("\t", 1)
        e, p = key.split()
        out[(int(e), int(p))] = text
    return out


def flow_pages(entry):
    flow = open(os.path.join(HERE, MOD_STEMS[entry] + ".flow"), encoding="utf-8").read()
    return len(re.findall(r"^\s*MSG_TUTORIAL\(", flow, re.M))


def units(ch):
    """A character's width on a tutorial line: a wide (East Asian) one fills a whole unit of the Asian width, a narrow one half."""
    return 1.0 if unicodedata.east_asian_width(ch) in "WF" else 0.5


def wrap(text, code):
    """The page in lines: Western languages by words (50 letters, a key picture counts 3), Korean by words, Japanese and Chinese by
    characters (25 wide units, narrow letters half), never starting a line with closing punctuation. None when it needs more than 4 lines."""
    shown = lambda w: re.sub(r"\{\w+\}", "XXX", w)
    if code not in CJK:
        # French spaces its « » ; : ! ? - a lone mark stays on its word's line (« goes with the next word, the others with the one before)
        words = []
        for w in text.split(" "):
            if words and w in ("»", ";", ":", "!", "?", "“"): words[-1] += " " + w
            elif words and words[-1] in ("«", "„"): words[-1] += " " + w
            else: words.append(w)
        lines, cur, n = [], [], 0
        for w in words:
            if cur and n + 1 + len(shown(w)) > WIDTH[code]:
                lines.append(" ".join(cur)); cur, n = [], 0
            cur.append(w); n += len(shown(w)) + (1 if n else 0)
        lines.append(" ".join(cur))
    elif code == "KR":
        lines, cur, n = [], [], 0.0
        for w in text.split(" "):
            wn = sum(units(c) for c in shown(w))
            if cur and n + 0.5 + wn > WIDTH[code]:
                lines.append(" ".join(cur)); cur, n = [], 0.0
            cur.append(w); n += wn + (0.5 if n else 0)
        lines.append(" ".join(cur))
    else:
        # split into atoms: a {Key} token or a run of narrow letters / digits is never broken, every wide character is its own atom
        atoms = re.findall(r"\{\w+\}|[A-Za-z0-9'\-]+|.", text)
        lines, cur, n = [], "", 0.0
        for a in atoms:
            an = 1.5 if a.startswith("{") else sum(units(c) for c in a)
            if cur and n + an > WIDTH[code] and not (a[0] in NO_LINE_START):
                lines.append(cur.rstrip()); cur, n = "", 0.0
                if a == " ": continue
            cur += a; n += an
        lines.append(cur.rstrip())
    return lines if len(lines) <= MAX_LINES else None


def check(code):
    """Every problem a script can see in a translation against English, as lines; empty = fine."""
    path = os.path.join(HERE, "lang", code, "pages.txt")
    if not os.path.exists(path): return [f"{code}: no {path}"]
    tr, en = read_pages(path), english()
    problems = []
    for entry in MOD_STEMS:
        if not tr["titles"].get(entry): problems.append(f"{code}: no TITLE {entry}")
    tb = {(k, n): p for k, n, p in tr["blocks"]}
    for kind, number, pages in en["blocks"]:
        where = f"{code} {kind} {number}"
        if (kind, number) not in tb: problems.append(f"{where}: missing"); continue
        tp = tb[(kind, number)]
        if len(tp) != len(pages): problems.append(f"{where}: {len(tp)} pages, English {len(pages)}"); continue
        if kind == "MOD" and len(tp) != flow_pages(number): problems.append(f"{where}: {len(tp)} pages, its .flow {flow_pages(number)}")
        for i, ((t, p), (et, ep)) in enumerate(zip(tp, pages), 1):
            at = f"{where} page {i}"
            if sorted(re.findall(r"\{\w+\}", t)) != sorted(re.findall(r"\{\w+\}", et)): problems.append(f"{at}: key pictures differ from English")
            if key_tokens(t) != key_tokens(et): problems.append(f"{at}: mod keys {key_tokens(t)}, English {key_tokens(et)}")
            t = render_keys(t, code)
            if bool(p) != bool(ep): problems.append(f"{at}: a controller line {'missing' if ep else 'English has none of'}")
            for s in (t, p or ""):
                if re.search(r"\bmod\b", s, re.I) and not re.search(r"\bmod\b", et + (ep or ""), re.I):
                    problems.append(f"{at}: says 'mod' where English does not")
            if wrap(t, code) is None: problems.append(f"{at}: more than {MAX_LINES} lines at {WIDTH[code]}: {t}")
            for m in re.finditer(r"(?<![A-Za-z])(?:LT|RT|LB|RB|A|B|X|Y|Start)(?![A-Za-z])", p or ""):
                before = p[m.start() - 1] if m.start() else " "
                after = p[m.end()] if m.end() < len(p) else " "
                if any(not c.isascii() and c.isalnum() for c in (before, after)):
                    problems.append(f"{at}: the button {m.group()} is glued to a letter (PadWords will not see it): {p}")
            missing = sorted({c for c in t + (p or "") if not drawable(c, code)} - set("{}"))
            if missing: problems.append(f"{at}: letters the {TABLE[code]} table cannot draw: {''.join(missing)}")
            if p and code in ("ES", "FR", "IT") and re.search(r"(?:^|[.:;!?] )(?:A|Y) [a-zà-ü]", p) \
                    and not re.search(r"(?:^|[.:;!?] )(?:A|Y) [a-z]", ep or ""):   # English opens a sentence with the button too: it IS the button
                problems.append(f"{at}: a sentence opens with a lone capital A or Y (PadWords would read it as a button): {p}")
    extra = set(tb) - {(k, n) for k, n, _ in en["blocks"]}
    if extra: problems.append(f"{code}: blocks English does not have: {sorted(extra)}")
    return problems
