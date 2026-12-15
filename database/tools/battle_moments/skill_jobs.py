r"""The skill recordings (2026-11-30, plans/2026-11-30-skill-looks-list.md): night_phases.py jobs that cast the chosen skills in the god of
control's battle (788; its phase test with a step no count reaches, so it stays in its first phase, the party healed after every action).
Joker gets a level-99 Valkyrie (19: Rising Slash and Counterstrike only - six free slots; a Persona he cannot hold at level 33, so no
copy of it is in his stock) with six of the skills (the F9 tester's `persona` and `skill` lines); battle_live --skill-pick casts each in
turn, the others guard.  python -X utf8 skill_jobs.py  -> the job strings, one a line."""
import os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
import encounters as e                       # noqa: E402
from special_skills import names             # noqa: E402

CARRIER = 19
SKILLS = [705, 707, 713, 704, 714, 706, 712, 708, 711, 709, 710, 715, 716, 181, 171, 161, 214, 182, 216, 208, 215, 217, 180, 279, 303,
          212, 237, 203, 213, 176, 121, 177, 222, 130, 131, 120, 202, 72, 226, 140, 198, 197, 227, 150, 141, 231, 151,
          290, 291, 294, 293, 292, 296, 295, 297, 298]


def jobs(skills=SKILLS, per=6, first=()):
    """FIRST: F9 lines before the carrier (`hp+4+0` - Panther knocked out, so Holy Benevolence has someone to revive)."""
    sk = names(e.sections(open(os.path.join(e.EX, "EN", "BATTLE", "TABLE", "NAME.TBL"), "rb").read()), 1)
    out = []
    for i in range(0, len(skills), per):
        group = skills[i:i + per]
        pre = list(first) + [f"persona+{CARRIER}+99+{group[0]}"] + [f"skill+{CARRIER}+{s}" for s in group[1:]]
        pick = "|".join("^" + re.sub(r"[^A-Za-z0-9]", ".", sk[s].rstrip("!")) + "$" for s in group)
        out.append(f"788|0314|0239,--step,100000|--secs 330 --pre {';'.join(pre)} --drive --keys dik:1C --every 1.5 "
                   f"--skill-pick {pick} --guard-who Mona,Panther,Queen,Skull,Fox,Noir,Crow,Violet")
    return out


if __name__ == "__main__":
    # python -X utf8 skill_jobs.py [ID ...] [--first LINE ...]   (no ids: every skill of the list)
    a = sys.argv[1:]
    first = a[a.index("--first") + 1:] if "--first" in a else []
    ids = [int(x) for x in (a[:a.index("--first")] if "--first" in a else a)]
    for j in jobs(ids or SKILLS, first=first):
        print(j)
