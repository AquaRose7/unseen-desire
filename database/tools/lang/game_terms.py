"""THE GAME'S OWN WORDS IN A LANGUAGE (the tutorial translations, 2026-12-10): our translated tutorial pages name game things (Third Eye,
Safe Room, Treasure Demon, Grappling Hook ...) as the game itself does in that language. This lists every tutorial TITLE of the game in
English beside the same entry's title in the language (INIT\\TTRTABLE.BIN's ttrTitleName_<KIND>.ttd, one 0x40-byte row an entry, the
language's own letters), and, with words given, every page of the game's tutorials holding them in English beside the same page in the
language (the tutorial scripts' messages, the same message names in every language).
    python -X utf8 database\\tools\\lang\\game_terms.py FR                 (the titles)
    python -X utf8 database\\tools\\lang\\game_terms.py FR "Third Eye" ... (+ the pages that hold each word)"""
import glob, os, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import glyph_coverage as gc
import kr_table as kt

KINDS = ["BATTLE", "COMBINE", "DAILY", "DUNGEON", "SYSTEM", "STORY", "MYPALACE"]


def chunks(pak):
    n, o, out = struct.unpack_from(">I", pak, 0)[0], 4, {}
    for _ in range(n):
        name = pak[o:o + 32].split(b"\0")[0].decode()
        size = struct.unpack_from(">I", pak, o + 32)[0]
        out[name] = pak[o + 36:o + 36 + size]
        o += 36 + size
    return out


def titles(code):
    table = gc.load(gc.TABLE[code])
    ch = chunks(open(os.path.join(gc.EXTRACTED, code, "INIT", "TTRTABLE.BIN"), "rb").read())
    out = {}
    for kind in KINDS:
        data = ch.get(f"ttrTitleName_{kind}.ttd")
        if not data: continue
        size, count = struct.unpack_from("<II", data, 0x24)
        rows = data[0x30:0x30 + size]
        for i in range(count):
            raw = rows[i * 0x40:(i + 1) * 0x40].split(b"\0")[0]
            out[(kind, i)] = "".join(kt.chars(raw, table))
    return out


def pages(code):
    table = gc.load(gc.TABLE[code])
    out = {}
    for p in sorted(glob.glob(os.path.join(gc.EXTRACTED, code, "TUTORIAL", "SCRIPTTUTORIAL_*.BF"))):
        for k, t in enumerate(kt.all_messages(p)):
            out[(os.path.basename(p), k)] = " ".join("".join(kt.chars(x, table)) for x in t.split(b"\n")).strip()
    return out


def main():
    code = sys.argv[1].upper()
    en, other = titles("EN"), titles(code)
    for key in sorted(en, key=lambda k: (KINDS.index(k[0]), k[1])):
        if en[key].strip(): print(f"{key[0]} {key[1]}\t{en[key]}\t{other.get(key, '')}")
    words = sys.argv[2:]
    if words:
        ep, op = pages("EN"), pages(code)
        for w in words:
            print(f"\n=== {w}")
            shown = 0
            for key, text in ep.items():
                if w.lower() in text.lower() and shown < 3:
                    print(f"  EN {key[0]} {key[1]}: {text[:160]}\n  {code}: {op.get(key, '')[:160]}")
                    shown += 1


if __name__ == "__main__":
    main()
