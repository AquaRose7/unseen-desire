r"""WHICH MODEL THE GAME DRAWS for each Persona id and each enemy id (RE_FINDINGS §118; plan
database\plans\2026-11-05-persona-looks.md, Task 1).

- An ENEMY's model: UNIT.TBL section 4, six bytes per enemy id (big-endian u16 x3); the MIDDLE one is the model number. The battle's
  model loader (FUN_14153FEB0, kind 6) remaps the id through it (DAT_1423607E2[id * 3], filled from UNIT.TBL by FUN_140D7A850):
  enemy 730 "Pixie" draws EM0006, enemy 465 (Kamoshida's Challenge copy) EM0201.
- A PERSONA's model: its own id (model/character/persona/%04d/ps%04d.GMD; the loader's only remap is for ids 22000 and up).
  An id with no folder (the party's second ids 220 - 238, 323 - 329, the DLC Personas) is never drawn from the base files.

python database\tools\persona_render\model_ids.py            writes database\gamedata\look_models.txt
python database\tools\persona_render\model_ids.py --worklist  prints each model with the names that use it (for the writing)
"""
import os
import struct
import sys

EXTRACTED = r"D:\P5R_Extracted"
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(REPO, "database", "gamedata", "look_models.txt")
CHARSET = os.path.join(REPO, "database", "charsets", "P5R_EFIGS.tsv")
NOT_NAMES = {"", "RESERVE", "BLANK", "Not Used", "P5 Unused", "P6 Unused", "NULL"}
REGULAR_SHADOWS = 200   # enemy models below this are the Personas' own numbers (enemy 6 "Beguiling Girl" = Pixie); 200 up are bosses


def sections(path):
    """An Atlus .TBL: [u32 BE size][data], each padded to 16."""
    d = open(path, "rb").read()
    pos, out = 0, []
    while pos + 4 <= len(d):
        size = struct.unpack_from(">I", d, pos)[0]
        if size > len(d) - pos - 4:
            break
        out.append(d[pos + 4: pos + 4 + size])
        pos = (pos + 4 + size + 15) & ~15
    return out


def glyphs():
    out = []
    for line in open(CHARSET, encoding="utf-8"):
        for cell in line.rstrip("\r\n").split("\t"):
            out.append(cell.encode().decode("unicode_escape") if cell.startswith("\\u") else cell)
    return out


def decode(raw, table):
    """The game's text (GameText.cs): bytes below 0x80 are ASCII, a byte of 0x80 or more starts a two-byte glyph."""
    s, i = [], 0
    while i < len(raw):
        b = raw[i]
        if b < 0x80:
            s.append(chr(b)); i += 1; continue
        if i + 1 >= len(raw):
            break
        index = (b - 0x80) * 0x80 + (raw[i + 1] - 0x80) + 0x20
        s.append(table[index] if 0 <= index < len(table) else "?")
        i += 2
    return "".join(s)


def names(section_index, table):
    """NAME.TBL: pairs of sections (u16 BE offsets, then the strings); pair n = the n-th list. 3 = enemies, 4 = Personas."""
    d = open(os.path.join(EXTRACTED, "EN", "BATTLE", "TABLE", "NAME.TBL"), "rb").read()
    pos, lists = 0, []
    while pos + 4 <= len(d):
        size = struct.unpack_from(">I", d, pos)[0]
        ptrs = [struct.unpack_from(">H", d, pos + 4 + i * 2)[0] for i in range(size // 2)]
        pos = (pos + 4 + size + 15) & ~15
        if pos + 4 > len(d):
            break
        ssize = struct.unpack_from(">I", d, pos)[0]
        strings = d[pos + 4: pos + 4 + ssize]
        pos = (pos + 4 + ssize + 15) & ~15
        lists.append([decode(strings[p: strings.find(b"\0", p)], table) for p in ptrs])
    return lists[section_index]


def is_persona_shadow(enemy_id):
    """The ids the game names after their Persona (BattleState.EnemyName: below 0xA1, or 0x1A8 - 0x1CF)."""
    return 0 < enemy_id < 0xA1 or 0x1A7 < enemy_id < 0x1D0


def real(name):
    return name.strip() not in NOT_NAMES and not name.strip().isdigit()


def folders(kind):
    root = os.path.join(EXTRACTED, "BASE", "MODEL", "CHARACTER", kind)
    return {int(f) for f in os.listdir(root) if f.isdigit()}


def build():
    table = glyphs()
    personas, enemies = names(4, table), names(3, table)
    unit = sections(os.path.join(EXTRACTED, "BASE", "BATTLE", "TABLE", "UNIT.TBL"))[4]
    enemy_model = [struct.unpack_from(">HHH", unit, i * 6)[1] for i in range(len(unit) // 6)]
    enemy_persona = [struct.unpack_from(">HHH", unit, i * 6)[0] for i in range(len(unit) // 6)]
    have_ps, have_em = folders("PERSONA"), folders("ENEMY")
    rows, missing = [], []
    for i, n in enumerate(personas):
        if not real(n):
            continue
        (rows if i in have_ps else missing).append(("persona", i, f"PS{i:04d}", n))
    for i, n in enumerate(enemies):
        if not real(n) or i >= len(enemy_model):
            continue
        m = enemy_model[i]
        p = enemy_persona[i]
        if is_persona_shadow(i) and 0 < p and p in have_ps and m in have_em:
            # THE GAME'S OWN LINK: BattleState.EnemyName names such an enemy after this Persona once it is registered (ids below 161
            # and 424 - 463; RE §118) — Royal's "Dancer of Death" is Macabre, drawn alike
            rows.append(("enemy", i, f"PS{p:04d}", n))
            continue
        if 0 < m < REGULAR_SHADOWS and m in have_em and m in have_ps:
            # a regular Shadow's model shares its Persona's number and LOOKS like it: the live Pixie of 2026-11-05 (Analyze page) wore
            # the Persona's blue, where EM0006 rendered wrong (its texture alpha is not transparency) — its words are the Persona's
            rows.append(("enemy", i, f"PS{m:04d}", n))
            continue
        (rows if m > 0 and m in have_em else missing).append(("enemy", i, f"EM{m:04d}", n))
    return rows, missing


def main():
    rows, missing = build()
    if "--worklist" in sys.argv:
        by_model = {}
        for kind, i, model, n in rows:
            by_model.setdefault(model, []).append(f"{kind} {i} {n}")
        for model in sorted(by_model):
            print(model, "|", "; ".join(by_model[model]))
        return
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write("# Which model the game draws for each Persona id and enemy id: <persona|enemy> <id> <model>.\n")
        f.write("# Generated by database\\tools\\persona_render\\model_ids.py from NAME.TBL and UNIT.TBL (RE_FINDINGS §118). Do not edit.\n")
        for kind, i, model, _ in rows:
            f.write(f"{kind} {i} {model}\n")
    kinds = lambda k, lst: sum(1 for r in lst if r[0] == k)
    print(f"wrote {OUT}: {kinds('persona', rows)} Personas, {kinds('enemy', rows)} enemies, "
          f"{len({r[2] for r in rows})} models")
    print(f"named but no model on disk: {kinds('persona', missing)} Personas, {kinds('enemy', missing)} enemies")
    for kind, i, model, n in missing:
        print(f"  {kind} {i} {model} {n}")


if __name__ == "__main__":
    main()
