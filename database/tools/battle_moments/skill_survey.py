r"""SKILL SURVEY (2026-11-30, Haru: "for each unique skill a one line description ... make for me a list for skills that worth making
descriptions for"): every active skill with an animation of its own, with who uses it, from the game's own tables:
  NAME.TBL section 1 = skill names; SKILL.TBL section 0 = 8 bytes a skill (byte 0 the element: 0 phys ... 10 almighty, 11 - 19 the
      ailments dizzy ... brainwash, 20 healing, 21 support, 22 special); BASE\BATTLE\SKILL\<id>.BED = its own animation;
  PERSONA.TBL section 1 = the compendium Personas' 16 learned skills (+ 8 + k * 4, u16), the PARTY section (3) = records of 0x26E
      (u16 member, u8 99, u8 0, 32 x {u8 level, u8 kind, u16 skill}; kind 1 = a skill);
  UNIT.TBL section 0 = enemies, 8 u16 skills at + 0x16 of each record.
  python -X utf8 skill_survey.py [--all]    (tab-separated: id, name, element, Personas, party members, enemies, described)"""
import os, re, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
sys.path.insert(0, HERE)
import encounters as e                       # noqa: E402
from special_skills import names, family     # noqa: E402

T = lambda *p: os.path.join(e.EX, *p)
ELEM = ["phys", "gun", "fire", "ice", "elec", "wind", "psy", "nuke", "bless", "curse", "almighty", "dizzy", "confuse", "fear",
        "forget", "hunger", "sleep", "rage", "despair", "brainwash", "heal", "support", "special"]
MEMBERS = {2: "Ryuji", 3: "Morgana", 4: "Ann", 5: "Yusuke", 6: "Makoto", 7: "Haru", 8: "Futaba", 9: "Akechi", 10: "Kasumi"}


def load():
    nm = e.sections(open(T("EN", "BATTLE", "TABLE", "NAME.TBL"), "rb").read())
    skills, personas, enemies = names(nm, 1), names(nm, 4), e.enemy_names()
    sk = e.sections(open(T("BASE", "BATTLE", "TABLE", "SKILL.TBL"), "rb").read())
    elem = {i: sk[0][i * 8] for i in range(len(sk[0]) // 8)}
    beds = {int(f[:4]) for f in os.listdir(T("BASE", "BATTLE", "SKILL")) if f[:4].isdigit()}
    ps = e.sections(open(T("BASE", "BATTLE", "TABLE", "PERSONA.TBL"), "rb").read())
    learners = {}
    for p, pname in enumerate(personas):
        if not pname or not pname.isprintable() or pname in ("000", "Not Used") or "Unused" in pname or p * 0x46 + 0x46 > len(ps[1]):
            continue
        for k in range(16):
            kind, s = struct.unpack_from(">BH", ps[1], p * 0x46 + 7 + k * 4)
            if kind == 1 and s:                      # kind 3 = the Royal TRAIT, its id is not a skill's
                learners.setdefault(s, set()).add(family(pname))
    party = {}
    for sec in ps:                                   # the party section: records of 0x26E starting u16 member, u16 99
        if len(sec) >= 0x26E and len(sec) % 0x26E == 0 and struct.unpack_from(">H", sec, 0)[0] in MEMBERS and sec[2] == 99:
            for r in range(len(sec) // 0x26E):
                member, = struct.unpack_from(">H", sec, r * 0x26E)
                for k in range(32):
                    lv, kind, s = struct.unpack_from(">BBH", sec, r * 0x26E + 4 + k * 4)
                    if kind == 1 and s and member in MEMBERS:
                        party.setdefault(s, set()).add(MEMBERS[member])
    un = e.sections(open(T("BASE", "BATTLE", "TABLE", "UNIT.TBL"), "rb").read())
    users = {}
    size = 0x44
    for u in range(len(un[0]) // size):
        for k in range(8):
            s = struct.unpack_from(">H", un[0], u * size + 0x16 + k * 2)[0]
            if s and u < len(enemies) and enemies[u] and enemies[u].isprintable():
                users.setdefault(s, set()).add(enemies[u])
    return skills, elem, beds, learners, party, users


def described():
    p = os.path.join(HERE, "..", "..", "gamedata", "skill_looks.txt")
    return {int(l.split("\t")[0]) for l in open(p, encoding="utf-8") if re.match(r"^\d+\t", l)}


def main():
    skills, elem, beds, learners, party, users = load()
    done = described()
    rows = []
    for s, n in enumerate(skills):
        if s >= 800 or not n or not n.isprintable() or n in ("Not Used",) or "Unused" in n or s not in beds:
            continue
        el = ELEM[elem[s]] if elem.get(s, 255) < len(ELEM) else "?"
        if n == "BLANK":
            continue
        rows.append((s, n, el, sorted(learners.get(s, ())), sorted(party.get(s, ())), sorted(users.get(s, ())), s in done))
    for s, n, el, lp, pm, en, d in rows:
        print(f"{s}\t{n}\t{el}\t{len(lp)}: {', '.join(lp[:6])}\t{', '.join(pm)}\t{len(en)}: {', '.join(en[:4])}\t{'DESCRIBED' if d else ''}")
    print(f"{len(rows)} active skills with their own animation", file=sys.stderr)


if __name__ == "__main__":
    main()
