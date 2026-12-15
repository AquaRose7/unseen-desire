#!/usr/bin/env python3
"""The scenes still to describe, as a WORK LIST in the order to record them (plan 2026-10-23-scenes-gap).

Reads `database\\plans\\2026-10-22-scene-gap.tsv` (the game's shipped EVT list minus the scenes with a file: group, scene,
text language) and drops every scene that has a file in `database\\scenes` by now. Orders:
  1. Confidant RANKS (E7NN_xxx; NN = the arcana's number) — Confidant by Confidant in the game's own ARCANA order (the
     calendar calls only a few rank scenes; the rest go through the Confidant table, so no story date is known for them),
     Akechi's third semester (E726) last; rank by rank (_010 rank 1 … _090 the rank-9 question, _100 / _101 the two rank-10
     versions);
  2. Confidant SPOTS / group (E8xx), 3. holidays and dates (E749-E754), 4. hangouts / outings (E73x-E748),
  5. daily life (E755-E799), 6. story gaps (E1xx-E4xx), 7. third semester / endings (E5xx), 8. test / system (E0xx, E9xx).
Marks: JP = Japanese text only (probably cut: written briefly with timed cues), AKECHI-3RD = a third-semester scene with
Akechi (hangs out of order: opening only).
Usage: python scene_worklist.py [--write]   (--write saves plans\\2026-10-23-scenes-gap-worklist.tsv)"""
import os, re, sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
GAP = os.path.join(ROOT, "database", "plans", "2026-10-22-scene-gap.tsv")
SCENES = os.path.join(ROOT, "database", "scenes")
OUT = os.path.join(ROOT, "database", "plans", "2026-10-23-scenes-gap-worklist.tsv")

ARCANA = {1: "Magician (Morgana)", 2: "Priestess (Makoto)", 3: "Empress (Haru)", 4: "Emperor (Yusuke)", 5: "Hierophant (Sojiro)",
          6: "Lovers (Ann)", 7: "Chariot (Ryuji)", 8: "Justice (Akechi)", 9: "Hermit (Futaba)", 10: "Fortune (Chihaya)",
          11: "Strength (Caroline and Justine)", 12: "Hanged Man (Iwai)", 13: "Death (Takemi)", 14: "Temperance (Kawakami)",
          15: "Devil (Ohya)", 16: "Tower (Shinya)", 17: "Star (Hifumi)", 18: "Moon (Mishima)", 19: "Sun (Yoshida)",
          20: "Judgement (Sae)", 22: "Faith (Kasumi)", 23: "Councillor (Maruki)", 26: "Justice, third semester (Akechi)",
          29: "the twins' requests"}
GROUP_ORDER = ["E8xx Confidant spots / group", "E749-E754 Christmas / Valentine / White Day / dates", "E73x-E748 hangouts / outings",
               "E755-E799 daily life", "E1xx-E4xx story", "E5xx third semester / endings", "E0xx system / test / battle",
               "E9xx test / unused?"]




def main():
    have = {f[:-4] for f in os.listdir(SCENES) if f.endswith(".txt")}
    rows = []
    for line in open(GAP, encoding="utf-8"):
        parts = line.rstrip("\n").split("\t")
        if len(parts) < 3: continue
        group, scene, lang = parts[0], parts[1], parts[2]
        if scene in have: continue
        rows.append((group, scene, lang))
    out = []
    # 1. Confidant ranks
    ranks = [r for r in rows if r[0].startswith("E70x-E72x")]
    by_conf = {}
    for g, s, lang in ranks:
        nn = int(s[2:4])
        by_conf.setdefault(nn, []).append((s, lang))
    for nn in sorted(by_conf, key=lambda n: (n == 26, n)):
        for s, lang in sorted(by_conf[nn]):
            minor = int(s[5:])
            rank = "rank 10, second version" if minor == 101 else f"rank {minor // 10}" if 10 <= minor <= 100 else f"_{minor:03d}"
            note = "JP" if lang == "JP" else ""
            if nn == 26: note = (note + " AKECHI-3RD").strip()
            out.append(("1 Confidant ranks", s, f"{ARCANA.get(nn, f'arcana {nn}')}: {rank}", lang, note))
    # 2.. the other groups, by scene number (story order inside a group is checked against the calendar while recording)
    for gi, group in enumerate(GROUP_ORDER, 2):
        for g, s, lang in sorted(r for r in rows if r[0] == group):
            note = "JP" if lang == "JP" else ""
            if s.startswith("E5") and "Akechi" in g: note += " AKECHI-3RD"
            out.append((f"{gi} {group}", s, "", lang, note.strip()))
    rest = [r for r in rows if not r[0].startswith("E70x-E72x") and r[0] not in GROUP_ORDER]
    for g, s, lang in sorted(rest):
        out.append(("9 other: " + g, s, "", lang, "JP" if lang == "JP" else ""))
    counts = {}
    for o in out: counts[o[0]] = counts.get(o[0], 0) + 1
    for k in sorted(counts, key=lambda k: int(k.split()[0])): print(f"{counts[k]:4d}  {k}")
    print(f"{len(out):4d}  in all ({sum(1 for o in out if o[3] == 'EN')} with English text)")
    if "--write" in sys.argv:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write("step\tscene\twho / rank\ttext\tnote\n")
            for o in out: f.write("\t".join(o) + "\n")
        print("written", OUT)


if __name__ == "__main__":
    main()
