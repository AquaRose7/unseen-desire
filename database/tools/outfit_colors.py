# -*- coding: utf-8 -*-
"""OUTFIT COLORS (2026-12-13, Haru: "check a conflict in any other character outfit"). Every "color + garment" a scene or movie description gives a named character, grouped by (character, season or thief
outfit, garment); prints the groups whose colors disagree (2026-12-13, Haru: "check a conflict in any other character outfit")."""
import collections, glob, os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SCENES = os.path.join(ROOT, "database", "scenes")

NAMES = {
    "Ann": "Ann", "Ryuji": "Ryuji", "Makoto": "Makoto", "Yusuke": "Yusuke", "Futaba": "Futaba", "Haru": "Haru", "Akechi": "Akechi",
    "{kasumi}": "Kasumi", "Kasumi": "Kasumi", "Sumire": "Kasumi", "[{player}|the boy]": "Joker", "[{player}|The boy]": "Joker",
    "Sojiro": "Sojiro", "Sae": "Sae", "Takemi": "Takemi", "Tae": "Takemi", "Kawakami": "Kawakami", "Iwai": "Iwai", "Ohya": "Ohya",
    "Chihaya": "Chihaya", "Hifumi": "Hifumi", "Shinya": "Shinya", "Mishima": "Mishima", "Yoshida": "Yoshida", "Maruki": "Maruki",
    "Kamoshida": "Kamoshida", "Madarame": "Madarame", "Kaneshiro": "Kaneshiro", "Okumura": "Okumura", "Shido": "Shido",
    "Lavenza": "Lavenza", "Caroline": "Caroline", "Justine": "Justine", "Igor": "Igor", "Shiho": "Shiho", "Wakaba": "Wakaba",
    "Kobayakawa": "Kobayakawa", "Akane": "Akane",
}
THIEF = {"Joker": "Joker", "Skull": "Ryuji", "Panther": "Ann", "Queen": "Makoto", "Fox": "Yusuke", "Oracle": "Futaba",
         "Noir": "Haru", "Crow": "Akechi", "Violet": "Kasumi"}
GARMENTS = ("swimsuit|bikini|trunks|swim shorts|shirt|t-shirt|tee|blouse|jacket|blazer|coat|overcoat|trench coat|hoodie|sweater|"
            "cardigan|vest|waistcoat|dress|skirt|trousers|pants|shorts|jeans|tie|necktie|bow tie|scarf|hat|cap|beret|boots|shoes|"
            "sneakers|sandals|uniform|apron|gloves|tights|stockings|kimono|yukata|glasses|headphones|ribbon|hairband|headband|"
            "choker|backpack|bag|mask|tracksuit|top|turtleneck|suit|overalls|leggings|socks|parka|robe|bodysuit|catsuit|cape|"
            "collar|belt|bow|hair clip|hairclip|scrunchie|lab coat|leotard|sash|jumpsuit|fedora|tank top|camisole")
COLORS = ("white|black|gray|grey|red|blue|navy|green|yellow|orange|pink|purple|violet|lilac|lavender|brown|beige|tan|cream|teal|"
          "turquoise|maroon|crimson|scarlet|gold|golden|silver|khaki|olive|burgundy|indigo|cyan|magenta|ivory|charcoal|mint|"
          "sky-blue|dark blue|light blue|pale blue|dark green|light green|dark red|wine")
FAMILY = {"grey": "gray", "charcoal": "gray", "silver": "gray", "navy": "blue", "indigo": "blue", "dark blue": "blue",
          "light blue": "blue", "pale blue": "blue", "sky-blue": "blue", "cyan": "blue", "crimson": "red", "scarlet": "red",
          "maroon": "red", "burgundy": "red", "dark red": "red", "wine": "red", "violet": "purple", "lilac": "purple",
          "lavender": "purple", "magenta": "pink", "tan": "beige", "cream": "white", "ivory": "white", "golden": "gold",
          "teal": "green", "turquoise": "green", "mint": "green", "olive": "green", "khaki": "beige", "dark green": "green",
          "light green": "green"}
PAIR = re.compile(r"\b(" + COLORS + r")(?:[- ](?:and[- ](?:" + COLORS + r")|[a-z]+(?:-[a-z]+)?)){0,2}[- ](" + GARMENTS + r")s?\b",
                  re.IGNORECASE)
MONTHS = "January|February|March|April|May|June|July|August|September|October|November|December"
NAME_RE = re.compile("|".join(re.escape(n) for n in sorted(list(NAMES) + list(THIEF), key=len, reverse=True)))


def season(header):
    m = re.search(r"\b(" + MONTHS + r") (\d{1,2})\b", header)
    if not m: return "?"
    mo = MONTHS.split("|").index(m.group(1)) + 1
    d = int(m.group(2))
    if mo in (1, 2): return "midwinter"
    if (mo, d) >= (6, 6) and mo <= 9: return "summer"
    return "winter"


groups = collections.defaultdict(lambda: collections.defaultdict(list))
for path in sorted(glob.glob(os.path.join(SCENES, "*.txt"))):
    code = os.path.basename(path)[:-4]
    lines = open(path, encoding="utf-8").read().split("\n")
    header = " ".join(l for l in lines[:4] if l.startswith("#"))
    sea = season(header)
    for n, line in enumerate(lines, 1):
        if line.startswith("#") or not line.strip(): continue
        text = line.split("=>", 1)[1] if "=>" in line else re.sub(r"^\S+\s", "", line)
        for clause in re.split(r"[;.:]", text):
            hits = list(NAME_RE.finditer(clause))
            for i, h in enumerate(hits):
                seg = clause[h.start():hits[i + 1].start() if i + 1 < len(hits) else len(clause)]
                nm = h.group(0)
                who, ctx = (THIEF[nm], "thief") if nm in THIEF and nm not in NAMES else (NAMES[nm], sea)
                if nm == "Joker" and sea != "?" : who, ctx = "Joker", "thief"
                for m in PAIR.finditer(seg):
                    color = m.group(1).lower()
                    garment = m.group(2).lower().replace("grey", "gray")
                    garment = {"t-shirt": "shirt", "tee": "shirt", "necktie": "tie", "pants": "trousers", "sneakers": "shoes",
                               "bikini": "swimsuit", "overcoat": "coat", "hairclip": "hair clip"}.get(garment, garment)
                    groups[(who, ctx, garment)][FAMILY.get(color, color)].append(f"{code}:{n} \"{m.group(0)}\"")

out = []
for (who, ctx, garment), colors in sorted(groups.items()):
    if len(colors) < 2: continue
    total = sum(len(v) for v in colors.values())
    out.append((who, ctx, garment, colors, total))
for who, ctx, garment, colors, total in out:
    print(f"== {who} / {ctx} / {garment}  ({total} mentions)")
    for c, refs in sorted(colors.items(), key=lambda kv: -len(kv[1])):
        print(f"   {c:8} x{len(refs):<3} {'; '.join(refs[:4])}{' ...' if len(refs) > 4 else ''}")
print(f"\n{len(out)} groups with more than one color; {len(groups)} groups in all")
