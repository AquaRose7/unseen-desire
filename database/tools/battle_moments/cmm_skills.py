r"""THE CONFIDANT SKILL TABLE, read from a running game (2026-11-30): SKILL_ADD_CMM(arcana, 1) - what each third-awakening scene calls
after PERSONA_EVOLUTION_02 (E701_200 ... E726_200) - adds the skill of the record with key 11 for that arcana (FUN_140C87380,
FUN_140C84A20). The arcana records: *(0x1428C4330) + 0x10 + u32 there, 0xBC each, u16 confidant index at + 0x28; the skill records:
*(0x1428C4120) + 0x10 + u32 there, 8 bytes {u16 member, u16 key, u16 skill, u16 x}, six per confidant from (index - 2) * 6.
Read only (ReadProcessMemory from outside); needs any running P5R.
  python -X utf8 cmm_skills.py"""
import os, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
import encounters as e                       # noqa: E402
from special_skills import names             # noqa: E402
from awaken_owners import pid, reader        # noqa: E402

MEMBERS = {1: "Joker", 2: "Ryuji", 3: "Morgana", 4: "Ann", 5: "Yusuke", 6: "Makoto", 7: "Haru", 8: "Futaba", 9: "Akechi", 10: "Kasumi"}


def main():
    skills = names(e.sections(open(os.path.join(e.EX, "EN", "BATTLE", "TABLE", "NAME.TBL"), "rb").read()), 1)
    read = reader(pid())
    q = lambda a: struct.unpack("<Q", read(a, 8))[0]
    u32 = lambda a: struct.unpack("<I", read(a, 4))[0]
    arc_ptr, sk_ptr = q(0x1428C4330), q(0x1428C4120)
    arc_base = arc_ptr + 0x10 + u32(arc_ptr + 0x10)
    sk_base = sk_ptr + 0x10 + u32(sk_ptr + 0x10)
    for arcana in range(1, 40):
        rec = read(arc_base + arcana * 0xBC, 0xBC)
        if not rec:
            continue
        idx = struct.unpack_from("<h", rec, 0x28)[0]
        if idx < 2:
            continue
        rows = []
        for k in range(6):
            r = read(sk_base + ((idx - 2) * 6 + k) * 8, 8)
            if r:
                member, key, skill, x = struct.unpack("<HHHH", r)
                if skill:
                    rows.append(f"key {key}: {MEMBERS.get(member, member)} {skill} {skills[skill] if skill < len(skills) else '?'}")
        if rows:
            print(f"arcana {arcana} (confidant {idx}): " + " | ".join(rows))


if __name__ == "__main__":
    main()
