"""WHERE A WORD IS GAME TEXT, IN EVERY LANGUAGE (2026-12-12, Haru: "make the game work in all the players langs"): finds an English
word or phrase in every message the game's English files hold (every MSG1 block - a .BMD alone or inside a .BF, .PAK, .BIN - by its
"1GSM" magic) and prints the SAME message (the same file, block, message and page) in the other languages, decoded with each one's own
font table (glyph_coverage.load). The first run indexes each language's messages into a cache beside this script's output folder.
    python -X utf8 database\\tools\\lang\\game_word.py "Master Volume" "Camera Auto" ...      (substring, case ignored)
    python -X utf8 database\\tools\\lang\\game_word.py --exact "Weak" ...                    (the whole page equal)
    python -X utf8 database\\tools\\lang\\game_word.py --file INIT/CMPTABLE.BIN              (every message of one file, nine languages)
Each hit: <file> #block/msg/page <message name> then one line a language."""
import os, pickle, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import glyph_coverage as gc

LANGS = ["EN", "FR", "IT", "DE", "ES", "JP", "KR", "SC", "TC"]
CACHE = os.environ.get("GAME_WORD_CACHE", os.path.join(os.environ.get("TEMP", HERE), "game_word_cache"))


def decode(b, table):
    out, i = [], 0
    while i < len(b):
        c = b[i]
        if c == 0: break
        if c >= 0xF0:
            n = (c & 0x0F) * 2
            if c == 0xF1 and i + 1 < len(b) and b[i + 1] == 0x41: pass          # page / line codes
            i += max(2, n); continue
        if c >= 0x80:
            if i + 1 < len(b):
                k = (c - 0x80) * 0x80 + (b[i + 1] - 0x80) + 0x20
                out.append(table[k] if 0 <= k < len(table) else "?")
            i += 2; continue
        out.append(" " if c == 0x0A else chr(c))
        i += 1
    return " ".join("".join(out).split())


def blocks(d):
    at = d.find(b"1GSM")
    while at >= 0:
        base = at - 8
        if base >= 0: yield base
        at = d.find(b"1GSM", at + 4)


def message_names(d, base):
    try:
        n = struct.unpack_from(">I", d, base + 0x18)[0]
        if n > 20000: return []
        names = []
        for i in range(n):
            kind, off = struct.unpack_from(">II", d, base + 0x20 + i * 8)
            names.append(d[base + 0x20 + off:base + 0x20 + off + 24].split(b"\0")[0].decode("ascii", "replace"))
        return names
    except struct.error:
        return []


def pages(d, base):
    """(message index, page index, bytes) for every page of the block, in order (glyph_coverage.messages with indexes)."""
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
                yield i, k, d[o:min(e, len(d))]
    except struct.error:
        return


def index(code):
    path = os.path.join(CACHE, code + ".pkl")
    if os.path.exists(path):
        return pickle.load(open(path, "rb"))
    table = gc.load(gc.TABLE[code])
    root = os.path.join(gc.EXTRACTED, code)
    out = {}
    for dirpath, _, files in os.walk(root):
        for f in files:
            p = os.path.join(dirpath, f)
            try:
                if os.path.getsize(p) > 64 << 20: continue
                d = open(p, "rb").read()
            except OSError:
                continue
            if b"1GSM" not in d: continue
            rel = os.path.relpath(p, root).replace("\\", "/").upper()
            for b, base in enumerate(blocks(d)):
                names = message_names(d, base)
                for m, k, raw in pages(d, base):
                    out[(rel, b, m, k)] = (names[m] if m < len(names) else "", decode(raw, table))
    os.makedirs(CACHE, exist_ok=True)
    pickle.dump(out, open(path, "wb"))
    return out


def main():
    args = sys.argv[1:]
    exact = "--exact" in args
    one_file = None
    if "--file" in args:
        one_file = args[args.index("--file") + 1].replace("\\", "/").upper()
    words = [a for a in args if not a.startswith("--") and a.replace("\\", "/").upper() != one_file]
    idx = {c: index(c) for c in LANGS}
    en = idx["EN"]
    shown = 0
    for key, (name, text) in en.items():
        if one_file:
            hit = key[0] == one_file
        elif exact:
            hit = any(text.lower() == w.lower() for w in words)
        else:
            hit = any(w.lower() in text.lower() for w in words)
        if not hit: continue
        print(f"{key[0]} #{key[1]}/{key[2]}/{key[3]} {name}")
        for c in LANGS:
            print(f"  {c}  {idx[c].get(key, ('', '-'))[1][:160]}")
        shown += 1
        if shown >= int(os.environ.get("GAME_WORD_MAX", "40")): print("... (GAME_WORD_MAX)"); break


if __name__ == "__main__":
    main()
