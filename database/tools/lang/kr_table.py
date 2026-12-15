"""THE ROYAL'S KOREAN FONT TABLE (2026-12-10): AtlusScriptTools ships no P5R Korean table; Persona 5's (P5_Korean.tsv) decodes the Hangul of
the Royal's Korean files, but one block of it is wrong for the Royal - indices 2840 - 2990, where the Royal's font holds full-width
SYMBOLS, DIGITS and LETTERS and P5_Korean has hanja (『 』 read as 錨 鋲 in 9,700 lines) - and it ends at 3241, before the five hanja the
Royal added (鳥 烏 飛 卜 金, the shogi lesson E730_001: "비(飛)", "복(卜)", "금(金)").
This writes database\\charsets\\P5R_Korean.tsv = P5_Korean with that block decided from the game's own files:
  - each glyph of the block that a Korean line uses is set from the SAME message in the Japanese files when one symbol / digit / letter
    rides with it in >= 90 % of >= 5 lines;
  - the runs the measured points sit on: full-width digits 0 - 9 at 2929 - 2938, A - Z at 2939 - 2964, a - z at 2965 - 2990 (every
    measured point on them agrees - the tool stops if one does not);
  - P5_Korean's own symbols in the block (… at 2852) stay; every other hanja there becomes EMPTY: silence beats a wrong letter;
  - 3269 - 3273 = 鳥 烏 飛 卜 金 (their lines in E730_001, the same message in Japanese and English).
    python -X utf8 database\\tools\\lang\\kr_table.py            (writes the table, prints each decided cell)"""
import glob, os, sys, unicodedata
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import glyph_coverage as gc

KR, JP = r"D:\P5R_Extracted\KR", r"D:\P5R_Extracted\JP"
BLOCK = range(2840, 2991)
OUT = os.path.join(gc.CHARSETS, "P5R_Korean.tsv")
ROYAL_HANJA = {3269: "鳥", 3270: "烏", 3271: "飛", 3272: "卜", 3273: "金"}
# Too rare for the 5-line rule, settled by READING their lines against the same message in Japanese and English (2026-12-10):
READ = {
    2846: "－",   # "3－C반" (JP 3－C), "피전－－－!" (JP ピジョーーーン!), "맞아－!" (JP その通りー!)
    2848: "/",    # "우와아아아/꺄아아아(신음)" (JP うわぁぁぁ/キャアアア), "『GWAEDO/CHOEGO』" (JP KAITOU/SAIKOU) - 16 lines
    2854: "‘",    # "말하는 ‘잠입로’라는 곳" (JP 『潜入口』), "‘가정부는 보고 말았다’" (EN "The Housekeeper Saw it All")
    2855: "’",    # "You’re right!" (JP You're right!) and the closers of 2854's lines
    2866: "<",    # "<※1>" (JP <※1>), "<인지변화 ...>" (JP <認知変化...>) - its partner > is 2867 (measured)
    2881: "=",    # "『R=C=0 I=1 H=2』" (JP R=C=0 I=1 H=2)
    2899: "%",    # "1%" (JP 1%で構わない), "%@레…" (JP %@れ…)
    2903: "@",    # "『종이있음@시부유키치』" (JP 紙アリ@支部ゆきちさん)
    2911: "□",    # "필드 중□메뉴" (JP フィールド中□メニュー)
    2913: "△",    # "합체표에서 △버튼" (JP △ボタン), "○○××△△" (the TV weather)
    2918: " ",    # "PlayStation Vol.614" (JP PlayStation Vol.614): a space
}
# NOT settled - stays EMPTY: 2890 is 仮 in the developers' leftover labels (【仮】, (仮MSG ...)) but stands for three DIFFERENT rare syllables
# in real Korean lines (설렜어, 꺄~!, 썩은 - syllables outside the font): silence, never 仮 read in a Korean sentence.

# the pairs a Japanese line shows for two neighbouring Korean glyphs -> (opener, closer); quotes as JP writes them, " or “ ”
PAIRS = {frozenset("「」"): ("「", "」"), frozenset("『』"): ("『", "』"), frozenset("【】"): ("【", "】"), frozenset("()"): ("(", ")"),
         frozenset('"“'): ("“", "”"), frozenset('“”'): ("“", "”"), frozenset('"”'): ("“", "”")}
RUNS = {}
for k in range(10): RUNS[2929 + k] = chr(ord("0") + k)
for k in range(26): RUNS[2939 + k] = chr(ord("A") + k); RUNS[2965 + k] = chr(ord("a") + k)


def raw_cells(stem):
    out = []
    for line in open(os.path.join(gc.CHARSETS, stem + ".tsv"), encoding="utf-8"):
        out.extend(c.lstrip("\ufeff") for c in line.rstrip("\r\n").split("\t"))
    return out


def chars(text, table):
    """The characters of a page, function tokens skipped (their argument bytes are no letters)."""
    i, out = 0, []
    while i < len(text):
        c = text[i]
        if c >= 0xF0: i += 2 + max(0, (c & 0x0F) * 2 - 2); continue
        if c >= 0x80:
            if i + 1 < len(text):
                idx = (c - 0x80) * 0x80 + (text[i + 1] - 0x80) + 0x20
                out.append(table[idx] if idx < len(table) else "")
            i += 2; continue
        if 0x20 <= c < 0x7F: out.append(chr(c))
        i += 1
    return out


def indices(text):
    return [(hi - 0x80) * 0x80 + (lo - 0x80) + 0x20 for hi, lo in gc.glyphs_of(text)]


def symbolish(ch):
    if not ch or len(ch) != 1: return False
    cat = unicodedata.category(ch)
    return cat[0] in "SPN" or ch.isascii() and ch.isalnum() or "\uff10" <= ch <= "\uff5a"


def plain(ch):
    """A full-width digit or letter as its ASCII twin (the runs are stored so)."""
    return chr(ord(ch) - 0xFEE0) if "\uff01" <= ch <= "\uff5e" and ch.isalnum() else ch


def all_messages(path):
    d = open(path, "rb").read()
    out, i = [], d.find(b"1GSM")
    while i >= 8:
        out.extend(list(gc.messages(d, i - 8)))
        i = d.find(b"1GSM", i + 4)
    return out


def main():
    p5k = gc.load("P5_Korean")
    jp = gc.load("P5R_Japanese")
    occ, co, order = Counter(), defaultdict(Counter), Counter()
    for p in glob.glob(os.path.join(KR, "**", "*.*"), recursive=True):
        if not os.path.isfile(p) or not p.upper().endswith((".BMD", ".BF")): continue
        q = os.path.join(JP, os.path.relpath(p, KR))
        if not os.path.exists(q): continue
        km, jm = all_messages(p), all_messages(q)
        if len(km) != len(jm): continue
        for a, b in zip(km, jm):
            ks = {i for i in indices(a) if i in BLOCK}
            if not ks or not any("\uac00" <= (p5k[i] if i < len(p5k) else "") <= "\ud7a3" for i in indices(a)): continue
            jchars = {plain(c) for c in chars(b, jp) if symbolish(c)}
            for i in ks:
                occ[i] += 1
                for c in jchars: co[i][c] += 1
            seq = indices(a)
            for i in ks:
                if i + 1 in ks: order[(i, i + 1) if seq.index(i) < seq.index(i + 1) else (i + 1, i)] += 1
    decided, both = {}, {}
    for i in BLOCK:
        if occ[i] < 5: continue
        best = [(c, n) for c, n in co[i].most_common() if n >= 0.9 * occ[i]]
        if len(best) == 1: decided[i] = best[0][0]
        elif best:
            both[i] = {c for c, _ in best}
            print(f"  {i}: more than one symbol rides with it {best[:4]} ({occ[i]} lines)")
    # A BRACKET PAIR (an opener and its closer ride in the same lines): the two neighbouring glyphs that share one pair - the one that
    # comes FIRST in the Korean lines that hold both is the opener (>= 90 % of them)
    for i in sorted(both):
        pair = PAIRS.get(frozenset(both[i]))
        if not pair or i + 1 not in both or PAIRS.get(frozenset(both[i + 1])) != pair: continue
        first, lines = order[(i, i + 1)], order[(i, i + 1)] + order[(i + 1, i)]
        if lines >= 5 and first >= 0.9 * lines:
            decided[i], decided[i + 1] = pair
            print(f"  {i} / {i + 1}: {pair[0]} {pair[1]} (the first of the two in {first} of {lines} lines)")
    for i, c in RUNS.items():
        if i in decided and decided[i] != c: sys.exit(f"STOP: {i} measured {decided[i]!r} but its run says {c!r}")
    cells = raw_cells("P5_Korean")
    while len(cells) < 3274: cells.append("")
    changed = 0
    for i in BLOCK:
        old = cells[i]
        new = RUNS.get(i) or decided.get(i) or READ.get(i)
        if new is None:
            new = old if (old and not ("\u4e00" <= old <= "\u9fff")) else ""
        if new != old:
            changed += 1
            print(f"  {i}: {old!r} -> {new!r}  ({occ[i]} Korean lines)")
        cells[i] = new
    for i, c in ROYAL_HANJA.items(): cells[i] = c
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        for r in range(0, len(cells), 16):
            f.write("\t".join(cells[r:r + 16]) + "\n")
    print(f"wrote {OUT}: {len(cells)} cells, {changed} changed in {BLOCK.start} - {BLOCK.stop - 1}, + {len(ROYAL_HANJA)} hanja at 3269 - 3273")


if __name__ == "__main__":
    main()
