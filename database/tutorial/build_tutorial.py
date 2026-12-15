# Builds the mod's tutorial files (RE_FINDINGS §81) for EVERY language of the game (2026-12-10, all the game's languages) into
# p5r.accessibility\GameFiles\Tutorials\<CODE>\ (EN FR IT DE ES JP KR SC TC), which the build copies into the mod; the mod's own bind
# callback (Components\TutorialBinds.cs) hands the game's language's set to CriFs at R2\... - CriFs IGNORES the folder name under
# P5REssentials\CPK (EN.CPK\ files reached every language), and the PAK emulator's route merged one TTRTABLE into all of them.
#   Tutorials\<CODE>\TUTORIAL\SCRIPTTUTORIAL_<KIND>_<NNN>.BF   the game's tutorial scripts of that language with our pages after theirs,
#                                                               and our own tutorials SYSTEM 15 - 18 (BfCompiler --encoding <its table>)
#   Tutorials\<CODE>\INIT\TTRTABLE.BIN                         that language's own table: page counts raised, our entries 15 - 18
#                                                               (SEEN flags, page counts), their rows in the camp's list, their titles
# TTRTABLE.BIN is a PAK (u32 BE count, then {name[32], u32 BE size, data}). A chunk: "0DTF" header, + 8 = the footer's offset; at
# + 0x20: u32 0, u32 data size, u32 count, u32 0, then the entries; the data ends 16-aligned and the 16-byte footer repeats the header's
# first 16 bytes. English's pages: game_pages.txt + the four .flow / .msg here; the other languages': lang\<CODE>\pages.txt (lang_pages.py).
#   python -X utf8 database\tutorial\build_tutorial.py                  every language (and Components\GameTutorialPages.cs)
#   python -X utf8 database\tutorial\build_tutorial.py --lang FR        one language (no C# table written)
#   python -X utf8 database\tutorial\build_tutorial.py --check-lang     the translations against English (lang_pages.check)
import os, re, shutil, struct, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import lang_pages

REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
EXTRACTED = r"D:\P5R_Extracted"
COMPILER = os.path.join(REPO, r"database\tools\BfCompiler\bin\Release\net9.0\BfCompiler.exe")
DECOMPILER = os.path.join(REPO, r"database\tools\BfDecompiler\bin\Release\net9.0\BfDecompiler.exe")
CHARSETS = os.path.join(REPO, r"database\charsets")
OUT = os.path.join(REPO, r"p5r.accessibility\GameFiles")
LANGS = ["EN"] + lang_pages.CODES
TABLE = lang_pages.TABLE
KINDS = ["BATTLE", "COMBINE", "DAILY", "DUNGEON", "SYSTEM", "STORY", "MYPALACE"]   # the viewer's category numbers
GLYPHS = {"Confirm": "[clr 2][f 1 10 22][clr 27]", "Dash": "[clr 2][f 1 10 57][clr 27]"}   # darts' own "Hold down [Dash]" picture
WIDTH, MAX_LINES = 50, 4   # English's own wrap (the other languages': lang_pages.WIDTH)
PAD_CS = os.path.join(REPO, r"p5r.accessibility\Components\GameTutorialPages.cs")
WORK = os.path.join(HERE, "work")   # decompiled game scripts and generated .msg (ignored by git)

# The mod's tutorials: SYSTEM entries 15 and on (ModTutorial opens them). Each SEEN flag is a DEAD game tutorial's own
# (section 0, where the game's tutorial flags are saved): DAILY 75–78 are placeholders ("Tutorial to be displayed at the
# beginning of Okumura's Palace.") outside the camp's lists, opened by no script (every CALL_TUTORIAL scanned) and by none
# of the exe's native callers, their flags referenced by no script — nothing else ever sets or reads them (RE_FINDINGS §81).
TUTORIALS = [
    # (entry, English title, script stem, seen flag)
    (15, "Navigation", "navigation", 0xF8),   # DAILY 75's flag
    (16, "Rooms", "rooms", 0xF9),             # DAILY 76's
    (17, "Map Cursor", "map_cursor", 0xFA),   # DAILY 77's
    (18, "Sounds and Auto Walk", "walking", 0xFB),   # DAILY 78's: the LAST dead tutorial flag (see RE_FINDINGS §81)
]
FIRST = TUTORIALS[0][0]


def pak_chunks(pak):
    """[(raw 32-byte name, data)] in file order (written back unchanged they make the same file - checked on EN, JP, SC)."""
    n, o, out = struct.unpack_from(">I", pak, 0)[0], 4, []
    for _ in range(n):
        size = struct.unpack_from(">I", pak, o + 32)[0]
        out.append((pak[o:o + 32], pak[o + 36:o + 36 + size]))
        o += 36 + size
    return out


def pak_write(chunks):
    return struct.pack(">I", len(chunks)) + b"".join(name + struct.pack(">I", len(data)) + data for name, data in chunks)


def entries(chunk):
    size, count = struct.unpack_from("<II", chunk, 0x24)
    return count, size // count if count else 0, chunk[0x30:0x30 + size]


def rebuild(chunk, count, size, data):
    body = data + b"\0" * (-(0x30 + len(data)) % 16)
    footer = 0x30 + len(body)
    head = bytearray(chunk[:0x30])
    struct.pack_into("<I", head, 8, footer)
    struct.pack_into("<II", head, 0x24, size, count)
    tail = bytearray(chunk[:16])
    struct.pack_into("<I", tail, 8, footer)
    return bytes(head) + body + bytes(tail)


_encoders = {}


def encoder(code):
    """char -> bytes as AtlusScriptLibrary encodes with the language's table (AtlusEncoding: an escape cell is its character; the first
    cell of a character wins; cells 0 - 127 one byte, the rest two: n = index + 96, hi = 0x80 | (n // 128 - 1), lo = n % 128 + 128 * ...)."""
    if code not in _encoders:
        cells = []
        for line in open(os.path.join(CHARSETS, TABLE[code] + ".tsv"), encoding="utf-8"):
            for c in line.rstrip("\r\n").split("\t"):
                cells.append(chr(int(c[2:], 16)) if c.startswith("\\u") else c)
        m = {}
        for i, c in enumerate(cells):
            if c in m: continue
            if i < 128: m[c] = bytes([i])
            else:
                n = i + 96
                hi = n // 128 - 1
                m[c] = bytes([0x80 | hi, n - hi * 128])
        _encoders[code] = m
    return _encoders[code]


def compilable(text, code):
    """The text in characters the compiler can encode for the language: a plain ASCII letter the table writes only full-width (P5R_CHS,
    parts of P5R_CHT) becomes its full-width twin - the same one-byte slot; a space the table lacks an ideographic space."""
    m, out = encoder(code), []
    for c in text:
        if c in m: out.append(c)
        elif c.isascii() and lang_pages.fullwidth(c) in m: out.append(lang_pages.fullwidth(c))
        elif c == " " and "\u3000" in m: out.append("\u3000")
        else: sys.exit(f"{code}: the {TABLE[code]} table cannot encode {c!r} in: {text}")
    return "".join(out)


def compilable_msg(msg, code):
    """A decompiled message file in characters the compiler encodes (Chinese: the decompiler writes a one-byte slot as plain ASCII, which
    P5R_CHS / P5R_CHT name full-width): the text and the titles converted, every [token] and message name kept as written."""
    if code not in ("SC", "TC"): return msg
    out, i = [], 0
    while i < len(msg):
        m = re.match(r"\[msg (\S+) \[([^\]]*)\]\]", msg[i:])
        if m:
            out.append(f"[msg {m.group(1)} [{compilable(m.group(2), code)}]]"); i += m.end(); continue
        if msg[i] == "[":
            j = msg.index("]", i) + 1
            out.append(msg[i:j]); i = j; continue
        out.append(msg[i] if msg[i] in "\r\n" else compilable(msg[i], code)); i += 1
    return "".join(out)


def title_bytes(title, code):
    return b"".join(encoder(code)[c] for c in compilable(title, code))


def wrap_en(text):
    """English's page: lines of at most WIDTH letters (a key picture counts 3), at most MAX_LINES (unchanged since 2026-11-26)."""
    words, lines, cur, n = text.split(" "), [], [], 0
    for w in words:
        shown = re.sub(r"\{\w+\}", "XXX", w)
        if cur and n + 1 + len(shown) > WIDTH:
            lines.append(" ".join(cur)); cur, n = [], 0
        cur.append(w); n += len(shown) + (1 if n else 0)
    lines.append(" ".join(cur))
    if len(lines) > MAX_LINES:
        sys.exit(f"a page needs {len(lines)} lines (at most {MAX_LINES}): {text}")
    body = "[n]".join(lines)
    return re.sub(r"\{(\w+)\}", lambda m: GLYPHS[m.group(1)], body)


def page_body(text, code):
    """A page's message text: its key tokens drawn as a US keyboard's keys in the page's language (lang_pages.render_keys), its lines
    joined by [n], the key pictures written out, every character one the compiler encodes."""
    text = lang_pages.render_keys(text, code)
    if code == "EN": return wrap_en(text)
    lines = lang_pages.wrap(text, code)
    if lines is None: sys.exit(f"{code}: a page needs more than {lang_pages.MAX_LINES} lines: {text}")
    parts = []
    for line in lines:
        bits = re.split(r"(\{\w+\})", line)
        parts.append("".join(GLYPHS[b[1:-1]] if re.fullmatch(r"\{\w+\}", b) else compilable(b, code) for b in bits))
    return "[n]".join(parts)


def run(cmd):
    r = subprocess.run(cmd, capture_output=True)
    if r.returncode != 0:
        sys.exit(" ".join(cmd) + "\n" + r.stdout.decode("utf-16-le", "replace") + r.stderr.decode("utf-8", "replace"))


def same_text(a, b, code):
    """The game's own script recompiled reads back the same - in Chinese a mark the game wrote two-byte and the compiler one-byte is the
    same glyph of the font (the table's one-byte slot holds the full-width mark): compared with plain ASCII made full-width."""
    if code not in ("SC", "TC"): return a == b
    norm = lambda s: re.sub(r"[!-~]", lambda m: lang_pages.fullwidth(m.group()), s)   # both sides alike, the tokens' digits too
    return norm(a) == norm(b)


def game_tutorial(code, kind, number, pages, bf_dir):
    """Our pages after the game's own in the language's SCRIPTTUTORIAL_<KIND>_<NNN>.BF; returns how many were added."""
    work = os.path.join(WORK, code)
    os.makedirs(work, exist_ok=True)
    src = os.path.join(EXTRACTED, code, "TUTORIAL", f"SCRIPTTUTORIAL_{kind}_{number:03d}.BF")
    stem = os.path.join(work, f"{kind}_{number:03d}")
    enc = ["--encoding", TABLE[code]]
    run([DECOMPILER, src, stem + ".flow"] + enc)
    msg_path = next(p for p in (stem + ".flow.msg", stem + ".msg") if os.path.exists(p))
    original = open(msg_path, encoding="utf-8").read()
    # the decompiler hides each page's F2 05 FF FF inside [s]; written out, the page start is kept (RE_FINDINGS §81)
    msg = compilable_msg(re.sub(r"(\[msg [^\n]*\]\]\n)\[s\]", r"\1[f 0 5 65278][s]", original), code)
    open(msg_path, "w", encoding="utf-8").write(msg)
    flow = open(stem + ".flow", encoding="utf-8").read()
    # the toolchain checked on this script before it is changed: recompiled unchanged and decompiled again, the same text. Not byte for byte:
    # the message file's relocation table comes out encoded otherwise than the game's own compiler did (DUNGEON 2: "07 16" against "02 02 16"),
    # the messages and names identical - our own tutorials, compiled the same way, run in the game.
    check = stem + ".check"
    run([COMPILER, stem + ".flow", check + ".bf"] + enc)
    run([DECOMPILER, check + ".bf", check + ".flow"] + enc)
    again = open(next(p for p in (check + ".flow.msg", check + ".msg") if os.path.exists(p)), encoding="utf-8").read()
    again_flow = open(check + ".flow", encoding="utf-8").read().replace(os.path.basename(check), os.path.basename(stem))
    if not same_text(again, original, code) or again_flow != flow:
        sys.exit(f"{code} {kind} {number}: the game's own script does not come back the same through the compiler - not touched")
    title = re.search(r"\[msg \S+ \[([^\]]+)\]\]", msg).group(1)
    added = []
    for i, (text, _) in enumerate(pages, 1):
        name = f"MOD_{kind}_{number:03d}_{i:02d}"
        msg += f"\n[msg {name} [{title}]]\n[f 0 5 65278][s]{page_body(text, code)}[n][w][e]\n"
        added.append(f"    MSG_TUTORIAL({name}, 0, 0);\n")
    assert flow.count("    MSG_WND_CLS();\n") == 1, f"{code} {kind} {number}: not one window close"
    flow = flow.replace("    MSG_WND_CLS();\n", "".join(added) + "    MSG_WND_CLS();\n")
    open(msg_path, "w", encoding="utf-8").write(msg)
    open(stem + ".flow", "w", encoding="utf-8").write(flow)
    run([COMPILER, stem + ".flow", os.path.join(bf_dir, f"SCRIPTTUTORIAL_{kind}_{number:03d}.BF")] + enc)
    return len(pages)


def mod_tutorial(code, entry, stem, title, pages, bf_dir):
    """Our own tutorial SYSTEM <entry>: a .msg written from the language's pages (the same message names as English's .msg here, in order;
    English's pages are that .msg's own, their key tokens drawn and wrapped like every language's) beside a copy of the .flow."""
    bf = os.path.join(bf_dir, f"SCRIPTTUTORIAL_SYSTEM_{entry:03d}.BF")
    work = os.path.join(WORK, code, "mod")
    os.makedirs(work, exist_ok=True)
    names = re.findall(r"\[msg (\S+) \[", open(os.path.join(HERE, stem + ".msg"), encoding="utf-8").read())
    assert len(names) == len(pages), (code, entry, len(names), len(pages))
    t = title if code == "EN" else compilable(title, code)
    msg = "".join(f"[msg {n} [{t}]]\n[f 0 5 65278][s]{page_body(text, code)}[n][w][e]\n\n" for n, (text, _) in zip(names, pages))
    open(os.path.join(work, stem + ".msg"), "w", encoding="utf-8").write(msg)
    flow = os.path.join(work, stem + ".flow")
    shutil.copyfile(os.path.join(HERE, stem + ".flow"), flow)
    run([COMPILER, flow, bf, "--encoding", TABLE[code]])
    return os.path.getsize(bf)


def language_pages(code):
    """(titles {entry: title}, the game tutorials' blocks [(kind, number, pages)], the mod tutorials' {entry: pages}) of a language."""
    src = lang_pages.english() if code == "EN" else lang_pages.read_pages(os.path.join(HERE, "lang", code, "pages.txt"))
    game = [(k, n, p) for k, n, p in src["blocks"] if k != "MOD"]
    mod = {n: p for k, n, p in src["blocks"] if k == "MOD"}
    titles = {e: t for e, t, _, _ in TUTORIALS} if code == "EN" else src["titles"]
    return titles, game, mod


def build(code):
    """One language's files; returns its rows [(category, entry, page, controller words, keyboard template or None, where)] - the
    template for a page naming a mod key (lang_pages.key_tokens), said with the player's keys."""
    titles, game, mod = language_pages(code)
    out = os.path.join(OUT, "Tutorials", code)
    if os.path.isdir(out): shutil.rmtree(out)
    bf_dir, init_dir = os.path.join(out, "TUTORIAL"), os.path.join(out, "INIT")
    os.makedirs(bf_dir); os.makedirs(init_dir)
    pak = pak_chunks(open(os.path.join(EXTRACTED, code, "INIT", "TTRTABLE.BIN"), "rb").read())
    ch = {name.split(b"\0")[0].decode(): data for name, data in pak}
    rows_out = []

    # the game's tutorials: our pages after theirs, their page counts raised
    tables, counts = {}, {}
    for kind, number, pages in game:
        if kind not in tables:
            count, stride, rows = entries(ch[f"ttrDataTable_{kind}.ttd"])
            tables[kind] = [count, stride, bytearray(rows)]
        count, stride, rows = tables[kind]
        assert stride == 0xC and number < count, (code, kind, number)
        counts[(kind, number)] = rows[number * stride + 8]
        added = game_tutorial(code, kind, number, pages, bf_dir)
        rows[number * stride + 8] += added
        for i, (text, pad) in enumerate(pages, 1):
            keys = text if lang_pages.key_tokens(text) else None
            if pad or keys: rows_out.append((KINDS.index(kind), number, counts[(kind, number)] + i, pad, keys, f"{kind} {number}"))
    new = {}
    for kind, (count, stride, rows) in tables.items():
        if kind != "SYSTEM":
            new[f"ttrDataTable_{kind}.ttd"] = rebuild(ch[f"ttrDataTable_{kind}.ttd"], count, len(rows), bytes(rows))

    # our own tutorials: SYSTEM entries 15 - 18
    flow_pages = {entry: lang_pages.flow_pages(entry) for entry, *_ in TUTORIALS}
    data = ch["ttrDataTable_SYSTEM.ttd"]
    count, stride, rows = entries(data)
    if "SYSTEM" in tables: rows = bytes(tables["SYSTEM"][2])   # the game's SYSTEM tutorials with our pages counted
    assert count == FIRST and stride == 0xC, (code, count, stride)
    for entry, _, _, flag in TUTORIALS:
        assert entry == count, (code, entry, count)            # entries follow the game's, one after another
        rows += struct.pack("<IIB3x", flag, 0, flow_pages[entry])
        count += 1
    new["ttrDataTable_SYSTEM.ttd"] = rebuild(data, count, len(rows), rows)

    sort = ch["ttrSortTable_SYSTEM.ttd"]
    count, stride, rows = entries(sort)
    assert stride == 4 and not set(t[0] for t in TUTORIALS) & set(struct.unpack(f"<{count}I", rows)), code
    for entry, *_ in TUTORIALS:
        rows += struct.pack("<I", entry)                       # the camp's System list, at the end, in order
    new["ttrSortTable_SYSTEM.ttd"] = rebuild(sort, count + len(TUTORIALS), len(rows), rows)

    title = ch["ttrTitleName_SYSTEM.ttd"]
    count, stride, rows = entries(title)
    assert stride == 0x40 and count == FIRST + 1, (code, stride, count)   # slot 15 is a spare ("Saving" in English), unused by the data table
    if code == "EN": assert rows[FIRST * 0x40:FIRST * 0x40 + 7] == b"Saving\0"
    rows = bytearray(rows[:FIRST * 0x40])
    for entry, *_ in TUTORIALS:
        name = title_bytes(titles[entry], code)
        assert len(name) < 0x40, (code, entry, titles[entry])
        rows += name.ljust(0x40, b"\0")
    new["ttrTitleName_SYSTEM.ttd"] = rebuild(title, FIRST + len(TUTORIALS), len(rows), bytes(rows))

    pak = [(name, new.get(name.split(b"\0")[0].decode(), data)) for name, data in pak]
    open(os.path.join(init_dir, "TTRTABLE.BIN"), "wb").write(pak_write(pak))

    for entry, _, stem, _ in TUTORIALS:
        size = mod_tutorial(code, entry, stem, titles[entry], mod[entry], bf_dir)
        for i, (text, pad) in enumerate(mod[entry], 1):
            keys = text if lang_pages.key_tokens(text) else None
            if pad or keys: rows_out.append((KINDS.index("SYSTEM"), entry, i, pad, keys, f"SYSTEM {entry}"))
    print(f"{code}: {len(game)} game tutorials + {len(TUTORIALS)} of ours, {len(os.listdir(bf_dir))} scripts -> {out}")
    return rows_out


def cs_string(text):
    return '"' + text.replace("\\", "\\\\").replace('"', '\\"') + '"'


def write_pad_table(per_language):
    """GameTutorialPages.cs: per language, (category, entry, page) -> the controller's words of a page of ours - in the game's tutorials
    (the page numbers after the game's own) and our own SYSTEM 15 - 18; the keyboard template of a page that names a mod key; each
    language's key words (key_words.txt); the key pictures' glyph numbers."""
    def table(column):
        blocks = []
        for code in LANGS:
            rows = [f'            [({cat}, {entry}, {page})] = {cs_string(row[column])},   // {where}'
                    for row in per_language[code] for cat, entry, page, where in [(row[0], row[1], row[2], row[5])] if row[column]]
            blocks.append(f'        ["{code}"] = new()\n        {{\n' + "\n".join(rows) + "\n        },")
        return "\n".join(blocks)
    body, keyboard = table(3), table(4)
    words = []
    for code in lang_pages.CODES:
        pairs = ", ".join(f"[{cs_string(k)}] = {cs_string(w)}" for k, w in lang_pages.key_words().get(code, {}).items())
        words.append(f'        ["{code}"] = new() {{ {pairs} }},')
    numbers = {name: re.search(r"f 1 10 (\d+)", code).group(1) for name, code in GLYPHS.items()}
    glyphs = ", ".join(f'["{name}"] = {n}' for name, n in numbers.items())
    cs = f"""// GENERATED by database\\tutorial\\build_tutorial.py from database\\tutorial\\game_pages.txt, the mod tutorials' sources and
// database\\tutorial\\lang\\<CODE>\\pages.txt - edit those, not this file.
namespace p5r.accessibility.Components;

/// <summary>The controller's words for the pages of ours (ModTutorial.PadPage), per language of the game (Native.GameLanguage): (the viewer's
/// category, the entry, the page, 1-based - in the game's tutorials counted after the game's own pages; our own tutorials are SYSTEM 15 - 18).</summary>
internal static class GameTutorialPages
{{
    internal static readonly Dictionary<string, Dictionary<(int Category, int Entry, int Page), string>> Pad = new()
    {{
{body}
    }};

    /// <summary>The page's controller words in the language (a GameLanguage code); null for a page with none, or a language with no table.</summary>
    internal static string? For(string code, int category, int entry, int page)
        => Pad.TryGetValue(code, out var pages) && pages.TryGetValue((category, entry, page), out var text) ? text : null;

    /// <summary>A page that names a mod key, as a template (Input.KeyWords tokens; {{Confirm}} a key picture): said with the player's keys.</summary>
    internal static readonly Dictionary<string, Dictionary<(int Category, int Entry, int Page), string>> Keyboard = new()
    {{
{keyboard}
    }};

    /// <summary>The page's keyboard template in the language; null for a page that names no mod key.</summary>
    internal static string? KeyboardFor(string code, int category, int entry, int page)
        => Keyboard.TryGetValue(code, out var pages) && pages.TryGetValue((category, entry, page), out var text) ? text : null;

    /// <summary>Each language's words for the keys (database\\tutorial\\key_words.txt); English's are Input.KeyWords' own.</summary>
    internal static readonly Dictionary<string, Dictionary<string, string>> Words = new()
    {{
{chr(10).join(words)}
    }};

    /// <summary>The key pictures a page may hold, by their glyph number ([f 1 10 n]: Native.ButtonGlyphs).</summary>
    internal static readonly Dictionary<string, int> Glyphs = new() {{ {glyphs} }};
}}
"""
    open(PAD_CS, "w", encoding="utf-8", newline="\n").write(cs)   # the Components folder's style (eol_fix)


def check_lang():
    """--check-lang: every translation in lang\\<CODE>\\pages.txt against English (lang_pages.check); exits 1 on any problem."""
    problems = [p for code in lang_pages.CODES for p in lang_pages.check(code)]
    for p in problems: print(p)
    print(f"{len(lang_pages.CODES)} languages checked: {len(problems)} problems")
    sys.exit(1 if problems else 0)


def main():
    if "--check-lang" in sys.argv: check_lang()
    pick = sys.argv[sys.argv.index("--lang") + 1].upper() if "--lang" in sys.argv else "ALL"
    codes = LANGS if pick == "ALL" else [pick]
    per_language = {code: build(code) for code in codes}
    if pick == "ALL":
        write_pad_table(per_language)
        # the old routes reached every language (CriFs ignores the CPK folder's name; the PAK route merged into every table): gone
        for old in (os.path.join(OUT, r"P5REssentials\CPK\EN.CPK"), os.path.join(OUT, "FEmulator")):
            if os.path.isdir(old): shutil.rmtree(old); print(f"removed {old}")
    print(f"-> {OUT}")


if __name__ == "__main__":
    main()
