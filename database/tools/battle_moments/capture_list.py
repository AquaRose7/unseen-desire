r"""A boss's CAPTURE LIST for battle_test_script.py: battle_moments.py's JSON with the boss's death cutscene added - the 999 its ENCOUNT
procedure loads (BTL_CUTSCENE_LOAD(enc, 999)) and its BTLEND plays (BTL_CUTSCENE_BOSS999_PLAY(h, a, b, c, d), with the script's
globals) - so one launch captures every cutscene of the battle and its end.

  python -X utf8 capture_list.py <decompiled scripts dir> <json dir> SCRIPT_HEX   -> <json dir>\<SCRIPT>_all.json"""
import json, os, re, sys


def main():
    src, jdir, script = sys.argv[1], sys.argv[2], sys.argv[3].upper()
    d = json.load(open(os.path.join(jdir, script + ".json"), encoding="utf-8"))
    flow = open(os.path.join(src, script + ".flow"), encoding="utf-8").read()
    d["moments"] = [m for m in d["moments"] if m["play"]]
    load = re.search(r"BTL_CUTSCENE_LOAD\((\d+), 999\)", flow)
    play = re.search(r"BTL_CUTSCENE_BOSS999_PLAY\(\w+, ([^)]+)\)", flow)
    # the boss's own unit: sVar0 when the script sets it, else the unit its cutscenes play most (Akechi's 030B: 217)
    units = [m["play"][3] for m in d["moments"] if len(m["play"]) == 4 and isinstance(m["play"][3], int) and m["play"][3] > 1]
    boss = "sVar0" if re.search(r"\bsVar0 = ", flow) else max(set(units), key=units.count) if units else 1
    if load and not any(m["n"] == 999 for m in d["moments"]):
        args = [a.strip() for a in play.group(1).split(",")] if play else ["1", "1", "2", "sVar0"]
        args = [int(a) if a.isdigit() else a for a in args]
        if any(isinstance(a, str) and re.match(r"^var\d+$", a) for a in args):
            args = [1, 1, 2, "sVar0"]                  # a computed unit: the boss's own instead
        args = [boss if a == "sVar0" else a for a in args]
        d["moments"].append({"proc": "BTLEND", "enc": int(load.group(1)), "n": 999, "play": args, "cond": [], "lines": [],
                             "sync": True})
    json.dump(d, open(os.path.join(jdir, script + "_all.json"), "w", encoding="utf-8"), indent=1)
    print(f"{script}: {len(d['moments'])} calls, death {'added' if load else 'none'}")


if __name__ == "__main__":
    main()
