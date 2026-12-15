#!/usr/bin/env python3
"""ENCOUNTERS: the game's encounter table (BASE\\BATTLE\\TABLE\\ENCOUNT.TBL, 0x2C bytes a row, big-endian; u32 flags at + 0, five u16
enemy ids at + 8 - RE_FINDINGS §55c) with each enemy's name - to pick the F9 battle tester's `battle E` (an encounter id).

The names are NAME.TBL section 3's, the Shadows' own; the battle may name the Persona instead: in the 2026-11-15 tests 136's "Bringer of
Misfortune" was said "Shiki-Ouji" and 47's "Crypt-dwelling Pyromaniac" "Jack-o'-Lantern" (Haru's own log said "Bringer of Misfortune"). Pick an encounter the LOADED party can win: a game over in an F9
battle hangs on black (`/close`), and Kaneshiro's 275 (Raging Water Demon, Chivalrous Fiend x2) downed half of a level-20 party in two
turns (2026-11-15); 47 (one Crypt-dwelling Pyromaniac) falls to one hit at that level. Ids from about 600 up are story / event battles.

Usage: python encounters.py [name ...]      every row whose Shadows' names contain one of the words (case ignored); no word = all
       python encounters.py --id 136 275    those rows"""
import os, struct, sys

EX = r"D:\P5R_Extracted"


def sections(data):
    """A table file's sections: u32 size (big-endian), the data, padded to 16."""
    o, out = 0, []
    while o + 4 <= len(data):
        n = struct.unpack_from(">I", data, o)[0]
        o += 4
        out.append(data[o:o + n])
        o = (o + n + 15) & ~15
    return out


def enemy_names():
    nm = sections(open(os.path.join(EX, "EN", "BATTLE", "TABLE", "NAME.TBL"), "rb").read())
    ptrs, strs = nm[6], nm[7]                      # section 3: its offsets, then its strings
    names = []
    for j in range(len(ptrs) // 2):
        p = struct.unpack_from(">H", ptrs, j * 2)[0]
        names.append(strs[p:strs.find(b"\0", p)].decode("latin1"))
    return names


def rows():
    names = enemy_names()
    enc = sections(open(os.path.join(EX, "BASE", "BATTLE", "TABLE", "ENCOUNT.TBL"), "rb").read())[0]
    for i in range(len(enc) // 0x2C):
        rec = enc[i * 0x2C:(i + 1) * 0x2C]
        ids = [x for x in struct.unpack_from(">5H", rec, 8) if x]
        yield i, struct.unpack_from(">I", rec, 0)[0], [names[x] if x < len(names) else str(x) for x in ids]


def main():
    args = sys.argv[1:]
    want_ids = {int(a) for a in args[1:]} if args[:1] == ["--id"] else None
    words = [] if want_ids is not None else [a.lower() for a in args]
    for i, flags, shadows in rows():
        if want_ids is not None and i not in want_ids: continue
        if words and not any(w in s.lower() for w in words for s in shadows): continue
        print("%4d  flags %08x  %s" % (i, flags, ", ".join(shadows) or "(none)"))


if __name__ == "__main__":
    main()
