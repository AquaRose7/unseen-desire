r"""A CAPTURE LIST from the battle's cutscene FOLDER, for a script that computes its cutscene numbers (BTL_CUTSCENE_LOAD(648, sVar0):
the Palace gatekeepers, most Mementos targets) - the test script cannot read those numbers from the code, but every cutscene the battle
can play is a folder of its own: BASE\BATTLE\EVENT\BCD\<script hex>\<nnn>\. Each is played with the script's own PLAY arguments, a
computed one made 1 (the leader) or, for the unit, the encounter's first enemy.

  python -X utf8 folder_list.py <decompiled scripts dir> <json dir> SCRIPT_HEX   -> <json dir>\<SCRIPT>_all.json (battle_test_script on)"""
import json, os, re, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
import encounters as e   # noqa: E402


def main():
    src, jdir, script = sys.argv[1], sys.argv[2], sys.argv[3].upper()
    flow = open(os.path.join(src, script + ".flow"), encoding="utf-8").read()
    load = re.search(r"BTL_CUTSCENE_LOAD\((\d+),", flow)
    enc = int(load.group(1)) if load else int(script, 16)
    table = e.sections(open(os.path.join(e.EX, "BASE", "BATTLE", "TABLE", "ENCOUNT.TBL"), "rb").read())[0]
    first = next((x for x in struct.unpack_from(">5H", table, enc * 0x2C + 8) if x), 1)
    play = re.search(r"BTL_CUTSCENE_PLAY\(\w+, ([^)]+)\)", flow)
    args = [a.strip() for a in play.group(1).split(",")] if play else ["1", "1", "2", str(first)]
    lit = [int(a, 0) if re.match(r"^(0x[0-9A-Fa-f]+|\d+)$", a) else None for a in args]
    lit = [v if v is not None else (first if i == 3 else 1) for i, v in enumerate(lit)]
    folder = os.path.join(e.EX, "BASE", "BATTLE", "EVENT", "BCD", script)
    nums = sorted(int(f) for f in os.listdir(folder) if f.isdigit())
    moments = [{"proc": "FOLDER", "enc": enc, "n": n, "play": lit, "cond": [], "lines": [], "sync": True} for n in nums]
    json.dump({"encounter": script, "moments": moments}, open(os.path.join(jdir, script + "_all.json"), "w", encoding="utf-8"),
              indent=1)
    print(f"{script}: {len(nums)} cutscenes from its folder, PLAY{tuple(lit)}")


if __name__ == "__main__":
    main()
