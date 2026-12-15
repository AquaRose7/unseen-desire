"""THE FONT TABLES COVER EVERY LETTER (all the game's languages, 2026-12-10): decodes every message the game's files hold, in each language,
with the mod's own table for it (Native\\GameText: P5R_EFIGS for EN FR IT DE ES, P5R_Japanese, P5R_CHS, P5R_CHT, P5R_Korean), and counts
the glyphs the table has nothing for. Every MSG1 block (a .BMD alone, or inside a .BF, .PAK, .BIN: found by its "1GSM" magic) in the
extracted language folder D:\\P5R_Extracted\\<code>, plus the name tables (FIELD\\FTD\\*NAME*.FTD, their text runs).
A glyph = two bytes 0x80 - 0xEF + any; index = (hi - 0x80) * 0x80 + (lo - 0x80) + 0x20 (the mod's rule).
    python -X utf8 database\\tools\\lang\\glyph_coverage.py [CODE ...]      (default: all nine)
Prints per language: messages read, glyphs, unknown glyphs, and the first unknown byte pairs with a file each."""
import glob, os, struct, sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
CHARSETS = os.path.normpath(os.path.join(HERE, "..", "..", "charsets"))
EXTRACTED = r"D:\P5R_Extracted"
TABLE = {"EN": "P5R_EFIGS", "FR": "P5R_EFIGS", "IT": "P5R_EFIGS", "DE": "P5R_EFIGS", "ES": "P5R_EFIGS",
         "JP": "P5R_Japanese", "SC": "P5R_CHS", "TC": "P5R_CHT", "KR": "P5R_Korean"}


def load(stem):
    """The table as the mod reads it (Native\\GameText.LoadTable): index 0x20 and an escaped U+3000 are a space, other escapes and
    P5R_CHS's "*" placeholders (any "*" but index 42) are empty."""
    out = []
    for line in open(os.path.join(CHARSETS, stem + ".tsv"), encoding="utf-8"):
        for c in line.rstrip("\r\n").split("\t"):
            c = c.lstrip("\ufeff")
            escape = len(c) == 6 and c.startswith("\\u")
            if len(out) == 0x20 or (escape and c[2:] == "3000"): out.append(" ")
            elif escape or (c == "*" and len(out) != 42): out.append("")
            else: out.append(c)
    return out


def messages(d, base):
    """The text of every page / option of the MSG1 block whose header starts at base (big-endian, as the PC files are)."""
    try:
        n = struct.unpack_from(">I", d, base + 0x18)[0]
        if n > 20000: return
        for i in range(n):
            kind, off = struct.unpack_from(">II", d, base + 0x20 + i * 8)
            at = base + 0x20 + off
            if kind == 0: count, first = struct.unpack_from(">H", d, at + 24)[0], at + 28
            else: count, first = struct.unpack_from(">H", d, at + 26)[0], at + 32
            if count > 500: continue
            offs = [base + 0x20 + struct.unpack_from(">I", d, first + 4 * k)[0] for k in range(count)]
            size = struct.unpack_from(">I", d, first + 4 * count)[0] if count else 0
            for k, o in enumerate(offs):
                e = offs[k + 1] if k + 1 < len(offs) else offs[0] + size
                yield d[o:min(e, len(d))]
    except struct.error:
        return


def glyphs_of(text):
    i = 0
    while i < len(text):
        c = text[i]
        if c >= 0xF0: i += 2 + max(0, (c & 0x0F) * 2 - 2); continue
        if c >= 0x80:
            if i + 1 < len(text): yield c, text[i + 1]
            i += 2; continue
        i += 1


def name_runs(d):
    """An FTD name table's text: every run between zero bytes that holds a glyph byte (the tables are rows of short names)."""
    for run in d.split(b"\0"):
        if any(0x80 <= b < 0xF0 for b in run): yield run


def check(code):
    table = load(TABLE[code])
    root = os.path.join(EXTRACTED, code)
    seen, unknown, msgs, where = 0, Counter(), 0, {}
    for path in glob.glob(os.path.join(root, "**", "*"), recursive=True):
        if not os.path.isfile(path): continue
        ext = os.path.splitext(path)[1].upper()
        if ext not in (".BMD", ".BF", ".PAK", ".BIN", ".ARC", ".FTD", ".TBL", ".CTD"): continue
        d = open(path, "rb").read()
        texts = []
        i = d.find(b"1GSM")
        while i >= 8:
            texts.extend(messages(d, i - 8))
            i = d.find(b"1GSM", i + 4)
        if ext == ".FTD" and "NAME" in os.path.basename(path).upper(): texts.extend(name_runs(d))
        for t in texts:
            msgs += 1
            for hi, lo in glyphs_of(t):
                seen += 1
                idx = (hi - 0x80) * 0x80 + (lo - 0x80) + 0x20
                if not (0 <= idx < len(table)) or table[idx] == "":
                    unknown[(hi, lo)] += 1
                    where.setdefault((hi, lo), os.path.relpath(path, root))
    print(f"{code} ({TABLE[code]}): {msgs} texts, {seen} glyphs, {sum(unknown.values())} unknown ({len(unknown)} distinct)")
    for (hi, lo), n in unknown.most_common(5):
        print(f"    {hi:02X} {lo:02X} x{n}  e.g. {where[(hi, lo)]}")
    return sum(unknown.values())


if __name__ == "__main__":
    codes = [c.upper() for c in sys.argv[1:]] or list(TABLE)
    sys.exit(1 if sum(check(c) for c in codes) else 0)
