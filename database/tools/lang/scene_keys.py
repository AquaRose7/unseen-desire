"""THE SCENE CUES' KEYS (all the game's languages, 2026-12-10; RE_FINDINGS §151): a line-bound cue (^ / @ in database\\scenes\\*.txt and
database\\field_moments\\*.txt) waits for a piece of an ENGLISH line, which never comes in another language. Its key is the game's own
MESSAGE NAME and PAGE ("MSG_001_0_0#0"), the same in all nine languages (measured: every message the cues anchor on has the same pages
everywhere). This finds each anchor's message in the English files and writes database\\gamedata\\scene_keys.txt:
    <file stem> TAB <anchor text> TAB <occurrence of that text in the file, 0 first> TAB <NAME#page>[,<NAME#page> ...]
The mod attaches a key to an anchor only when stem, text and occurrence agree (Components\\SceneKeys.cs): a scene file edited since is
never given a stale key - it falls back to its English text. Where an anchor looks:
  a scene E<nnn>_<nnn>: its own message file (EVENT_DATA\\MESSAGE\\E<n>00\\<stem>.BMD) first - in more than one message, the first at or
    after the previous anchor's (scene order); else every English message the game has, when exactly one NAME#page holds it;
  a field moment F<nnn>_<nnn> / a battle moment B<script>: the field's own scripts (any file naming <nnn>_<nnn>) / the battle script's
    (BATTLE\EVENT\SCRIPT\<script>.BF) first, then every English message alike.
    python -X utf8 database\\tools\\lang\\scene_keys.py            (writes the file, prints what stayed without a key)
    python -X utf8 database\\tools\\lang\\scene_keys.py --check    (exit 1 when the file is not what the scenes give now)"""
import glob, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import glyph_coverage as gc

DB = os.path.normpath(os.path.join(HERE, "..", ".."))
EN = os.path.join(gc.EXTRACTED, "EN")
OUT = os.path.join(DB, "gamedata", "scene_keys.txt")
TABLE = gc.load("P5R_EFIGS")


def messages(path):
    """[(name, [page text])] of every MSG1 block in a file (a .BMD, or inside a .BF / .PAK)."""
    import struct
    d = open(path, "rb").read()
    out, i = [], d.find(b"1GSM")
    while i >= 8:
        base = i - 8
        try:
            n = struct.unpack_from(">I", d, base + 0x18)[0]
            for k in range(min(n, 20000)):
                kind, off = struct.unpack_from(">II", d, base + 0x20 + k * 8)
                at = base + 0x20 + off
                name = d[at:at + 24].split(b"\0")[0].decode("ascii", "replace")
                if kind == 0: count, first = struct.unpack_from(">H", d, at + 24)[0], at + 28
                else: count, first = struct.unpack_from(">H", d, at + 26)[0], at + 32
                if count > 500: continue
                offs = [base + 0x20 + struct.unpack_from(">I", d, first + 4 * j)[0] for j in range(count)]
                size = struct.unpack_from(">I", d, first + 4 * count)[0] if count else 0
                pages = [decode(d[o:(offs[j + 1] if j + 1 < len(offs) else offs[0] + size)]) for j, o in enumerate(offs)]
                out.append((name, pages))
        except struct.error:
            pass
        i = d.find(b"1GSM", i + 4)
    return out


def decode(b):
    s, i = [], 0
    while i < len(b):
        c = b[i]
        if c == 0: break
        if c >= 0xF0: i += 2 + max(0, (c & 0x0F) * 2 - 2); continue
        if c >= 0x80:
            if i + 1 < len(b):
                idx = (c - 0x80) * 0x80 + (b[i + 1] - 0x80) + 0x20
                s.append(TABLE[idx] if idx < len(TABLE) else "")
            i += 2; continue
        s.append(" " if c == 0x0A else chr(c)); i += 1
    return norm("".join(s))


def norm(t):
    return re.sub(r"\s+", " ", t).strip().lower()


def anchors(path):
    """[(text, occurrence)] of a scene / moments file's ^ and @ lines, in file order."""
    seen, out = {}, []
    for raw in open(path, encoding="utf-8"):
        line = raw.strip()
        if line[:1] not in ("^", "@") or "=>" not in line: continue
        text = line[1:line.index("=>")].strip()
        if not text: continue
        out.append((text, seen.get(text, 0)))
        seen[text] = seen.get(text, 0) + 1
    return out


_all = None


def everything():
    """{key: set of texts} over every English message file - the fallback search."""
    global _all
    if _all is None:
        _all = []
        for p in glob.glob(os.path.join(EN, "**", "*.*"), recursive=True):
            if os.path.isfile(p) and p.upper().endswith((".BMD", ".BF", ".PAK")):
                for name, pages in messages(p):
                    for j, t in enumerate(pages):
                        if t: _all.append((os.path.relpath(p, EN), f"{name}#{j}", t))
    return _all


def keys_for(frag, pool, limit=4):
    """The NAME#page keys of every message holding the text, comma-separated, when there are 1 - limit of them (the twins' same line in two
    messages: either starts the cue); None for none or more (a common phrase: no key, English text only)."""
    keys = sorted({k for _, k, t in pool if frag in t})
    return ",".join(keys) if 1 <= len(keys) <= limit else None


def resolve(stem, items):
    """[(text, occurrence, key or None)] of one file's anchors."""
    out = []
    if stem.startswith("E"):
        own = os.path.join(EN, "EVENT_DATA", "MESSAGE", f"E{stem[1]}00", f"{stem}.BMD")
        msgs = messages(own) if os.path.exists(own) else []
        at = (0, 0)
        for text, occ in items:
            frag = norm(text)
            hits = [(m, j) for m, (_, pages) in enumerate(msgs) for j, t in enumerate(pages) if frag and frag in t]
            later = [h for h in hits if h >= at]
            pick = (later or hits or [None])[0]
            if pick is not None:
                at = pick
                out.append((text, occ, f"{msgs[pick[0]][0]}#{pick[1]}"))
            else:
                out.append((text, occ, keys_for(frag, everything())))
    else:
        field = stem[1:]   # a field "010_003" (FHIT_010_003_00.BF ...) or a battle script "0282" (BATTLE\EVENT\SCRIPT\0282.BF)
        local = [x for x in everything() if field in os.path.basename(x[0])]
        for text, occ in items:
            frag = norm(text)
            out.append((text, occ, keys_for(frag, local) or keys_for(frag, everything())))
    return out


def build():
    rows, missing = [], []
    files = sorted(glob.glob(os.path.join(DB, "scenes", "E*.txt"))) + sorted(glob.glob(os.path.join(DB, "field_moments", "F*.txt"))) \
        + sorted(glob.glob(os.path.join(DB, "battle_moments", "B*.txt")))
    for path in files:
        stem = os.path.basename(path)[:-4]
        items = anchors(path)
        if not items: continue
        for text, occ, key in resolve(stem, items):
            if key: rows.append(f"{stem}\t{text}\t{occ}\t{key}")
            else: missing.append(f"{stem}\t{text}")
    head = ["# THE SCENE CUES' KEYS - GENERATED by database\\tools\\lang\\scene_keys.py from database\\scenes, field_moments and battle_moments",
            "# and the English message files; edit those, not this file. stem TAB anchor text TAB occurrence TAB NAME#page[,NAME#page] (RE_FINDINGS §151).",
            "# The mod matches a keyed cue by the game's message name and page in every language, an unkeyed one by its English text in English only."]
    return head + rows, missing


def main():
    lines, missing = build()
    text = "\n".join(lines) + "\n"
    if "--check" in sys.argv:
        old = open(OUT, encoding="utf-8").read() if os.path.exists(OUT) else ""
        if old != text:
            print("scene_keys.txt is not what the scenes give now: run scene_keys.py"); sys.exit(1)
        print("scene_keys.txt is current"); return
    open(OUT, "w", encoding="utf-8", newline="\n").write(text)
    scenes = sum(1 for l in lines if l[:1] == "E")
    moments = sum(1 for l in lines if l[:1] == "F")
    battles = sum(1 for l in lines if l[:1] == "B")
    print(f"{scenes} scene cues, {moments} field-moment and {battles} battle-moment cues keyed; {len(missing)} without a key (English text only):")
    for m in missing: print("   ", m)


if __name__ == "__main__":
    main()
