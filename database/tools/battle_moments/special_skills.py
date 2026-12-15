r"""SPECIAL SKILLS: the Persona skills worth a look line (Haru, 2026-11-29: "only unique skills, like some of the DLC skills, and others
like Morning Star and Die For Me!, not all of them"), from the game's own tables:
  PERSONA.TBL section 1 (0x46 a Persona, its NAME.TBL section 4 index): + 8 + k * 4 = u16 skill, k < 16 (+ 6 level, + 7 flags)
  a skill with an animation of its own: BASE\BATTLE\SKILL\<id>.BED
A skill is a candidate when at most 2 Persona FAMILIES learn it ("X" and "X Picaro" are one family).

  python -X utf8 special_skills.py            -> the list: id, name, the Personas that learn it"""
import os, re, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
import encounters as e   # noqa: E402


def names(nm, k):
    ptrs, strs, out = nm[2 * k], nm[2 * k + 1], []
    for j in range(len(ptrs) // 2):
        p = struct.unpack_from(">H", ptrs, j * 2)[0]
        out.append(strs[p:strs.find(b"\0", p)].decode("latin1"))
    return out


def family(name):
    return re.sub(r"\s+(Picaro|Pic\.)$", "", name)


def main():
    secs = e.sections(open(os.path.join(e.EX, "BASE", "BATTLE", "TABLE", "PERSONA.TBL"), "rb").read())
    nm = e.sections(open(os.path.join(e.EX, "EN", "BATTLE", "TABLE", "NAME.TBL"), "rb").read())
    personas, skills = names(nm, 4), names(nm, 1)
    beds = {int(f[:4]) for f in os.listdir(os.path.join(e.EX, "BASE", "BATTLE", "SKILL")) if f[:4].isdigit()}
    learners = {}
    for p, pname in enumerate(personas):
        if not pname or not pname.isprintable() or pname in ("000", "Not Used") or p * 0x46 + 0x46 > len(secs[1]):
            continue
        for k in range(16):
            kind, s = struct.unpack_from(">BH", secs[1], p * 0x46 + 7 + k * 4)
            if kind == 1 and s:                      # kind 3 = the Royal TRAIT, its id is not a skill's
                learners.setdefault(s, set()).add(pname)
    rows = []
    for s, who in learners.items():
        fams = {family(w) for w in who}
        if s in beds and len(fams) <= 2 and s < len(skills) and skills[s].isprintable():
            rows.append((s, skills[s], sorted(who)))
    for s, n, who in sorted(rows, key=lambda r: r[1]):
        print(f"{s}\t{n}\t{', '.join(who)}")
    print(f"{len(rows)} skills", file=sys.stderr)


if __name__ == "__main__":
    main()
