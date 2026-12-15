# -*- coding: utf-8 -*-
"""THE GAME'S OWN NAMES IN A LANGUAGE, for the description translators (plan database\\plans\\2026-12-13-descriptions.md): each
message's SPEAKER in the English files beside the same message's speaker in the language (the message scripts' speaker tables: a
dialogue's u16 at + 26 indexes the block's name list), the most common pairing a name. People are named as that language's game names
them (竜司, 惣治郎). Writes database\\tools\\lang\\glossary\\<LANG>.tsv: English <TAB> the language's name <TAB> how many messages agree.
    python -X utf8 database\\tools\\lang\\desc_glossary.py JP
    python -X utf8 database\\tools\\lang\\desc_glossary.py --names JP KR ...   the names of THINGS (NAME.TBL: Personas, enemies, skills,
                                                                          items, outfits) -> glossary\\<LANG>_names.tsv"""
import collections, os, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import glyph_coverage as gc
import game_word as gw

OUT = os.path.join(HERE, "glossary")


def speakers(d, base, table):
    """{message index: speaker name} of one message block (BMD v1, big-endian)."""
    try:
        n = struct.unpack_from(">I", d, base + 0x18)[0]
        if n > 20000: return {}
        hdr = base + 0x20 + n * 8
        names_off, count = struct.unpack_from(">II", d, hdr)
        if count > 2000: return {}
        names = []
        for k in range(count):
            o = struct.unpack_from(">I", d, base + 0x20 + names_off + 4 * k)[0]
            at = base + 0x20 + o
            end = d.find(b"\0", at)
            names.append(gw.decode(d[at:end], table) if end > at else "")
        out = {}
        for i in range(n):
            kind, off = struct.unpack_from(">II", d, base + 0x20 + i * 8)
            if kind != 0: continue
            sid = struct.unpack_from(">H", d, base + 0x20 + off + 26)[0]
            if sid < len(names): out[i] = names[sid]
        return out
    except struct.error:
        return {}


def all_speakers(code):
    table = gc.load(gc.TABLE[code])
    root = os.path.join(gc.EXTRACTED, code)
    out = {}
    for dirpath, _, files in os.walk(root):
        for f in files:
            if not f.upper().endswith((".BMD", ".BF", ".PAK", ".BIN")): continue
            p = os.path.join(dirpath, f)
            try:
                if os.path.getsize(p) > 64 << 20: continue
                d = open(p, "rb").read()
            except OSError:
                continue
            if b"1GSM" not in d: continue
            rel = os.path.relpath(p, root).replace("\\", "/").upper()
            for b, base in enumerate(gw.blocks(d)):
                for m, name in speakers(d, base, table).items():
                    if name: out[(rel, b, m)] = name
    return out


SECTIONS = {0: "arcana", 1: "skill", 3: "enemy", 4: "Persona", 5: "trait", 6: "accessory", 7: "armor", 8: "item", 9: "key item",
            10: "treasure", 11: "melee weapon", 13: "outfit", 18: "ranged weapon"}


def name_table(code):
    """BATTLE\\TABLE\\NAME.TBL's 19 sections (Native\\ItemText): each {u32 size, u16 offsets} then {u32 size, strings}, 16-aligned."""
    d = open(os.path.join(gc.EXTRACTED, code, "BATTLE", "TABLE", "NAME.TBL"), "rb").read()
    table = gc.load(gc.TABLE[code])
    align = lambda x: (x + 15) & ~15
    at, out = 0, []
    while at + 4 <= len(d) and len(out) < 19:
        n = struct.unpack_from(">I", d, at)[0]
        offs = [struct.unpack_from(">H", d, at + 4 + 2 * i)[0] for i in range(n // 2)]
        at = align(at + 4 + n)
        m = struct.unpack_from(">I", d, at)[0]
        strs = d[at + 4:at + 4 + m]
        at = align(at + 4 + m)
        out.append([gw.decode(strs[o:strs.find(b"\0", o)], table) for o in offs])
    return out


def names(lang):
    """The game's names of things (Personas, enemies, skills, items ...) beside the language's, by their place in NAME.TBL."""
    en, other = name_table("EN"), name_table(lang)
    rows, seen = [], set()
    for sec, kind in SECTIONS.items():
        for a, b in zip(en[sec], other[sec]):
            a, b = a.strip(), b.strip()
            if len(a) < 3 or a.upper() == "BLANK" or not b or (a, kind) in seen: continue
            seen.add((a, kind)); rows.append((a, b, kind))
    with open(os.path.join(OUT, f"{lang}_names.tsv"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# The game's names of things in {lang} (NAME.TBL): English <TAB> {lang} <TAB> kind (desc_glossary.py)\n")
        for r in rows: f.write("\t".join(r) + "\n")
    print(f"{len(rows)} names of things -> {os.path.join(OUT, lang + '_names.tsv')}")


def main(lang):
    en, other = all_speakers("EN"), all_speakers(lang)
    pairs = collections.defaultdict(collections.Counter)
    for key, name in en.items():
        if key in other: pairs[name][other[key]] += 1
    os.makedirs(OUT, exist_ok=True)
    rows = []
    for name, c in pairs.items():
        said, n = c.most_common(1)[0]
        if n >= 2 and name != "???": rows.append((name, said, n))
    rows.sort(key=lambda r: -r[2])
    with open(os.path.join(OUT, f"{lang}.tsv"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# The game's own names in {lang}: the English speaker name, the {lang} game's, the messages that agree (desc_glossary.py)\n")
        for r in rows: f.write(f"{r[0]}\t{r[1]}\t{r[2]}\n")
    print(f"{len(rows)} names -> {os.path.join(OUT, lang + '.tsv')}")


if __name__ == "__main__":
    a = sys.argv[1:]
    if a[:1] == ["--names"]:
        for lang in a[1:]: names(lang)
    else: main(a[0] if a else "JP")
