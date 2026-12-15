r"""Do the field moments' descriptions NAME people as their own scene does? (Haru, 2026-11-28: "few of them are in the first day ... where
Joker doesn't have this nickname yet and in the first day Ryuji also doesn't appear as Ryuji"; CLAUDE.md: a scene description names a
character as that scene's own game text does.)

  python -X utf8 check_names.py <moments json dir> <decompiled flow root> <database\field_moments dir>

For every description, each name it holds (real name, codename or nickname of a party member, a written-in "Joker") is checked against the
speaker labels of its procedure's own messages ([msg LABEL [Name]] in the .msg): a name of a person whose scene calls them otherwise (Ryuji
where the scene says "Sakamoto", "Ryuji" where it says "Skull") is BAD; a name the scene never shows is UNSEEN (checked by eye). {player} is
the protagonist's given name, right on every day. Exits 1 on BAD."""
import glob, json, os, re, sys

PEOPLE = {   # every name a person goes by: real first / family name, codename
    "ryuji": ["Ryuji", "Sakamoto", "Skull"], "ann": ["Ann", "Takamaki", "Panther"], "morgana": ["Morgana", "Mona"],
    "yusuke": ["Yusuke", "Kitagawa", "Fox"], "makoto": ["Makoto", "Niijima", "Queen"], "futaba": ["Futaba", "Sakura", "Oracle"],
    "haru": ["Haru", "Okumura", "Noir"], "akechi": ["Akechi", "Goro", "Crow"], "kasumi": ["Kasumi", "Yoshizawa", "Violet"],
    "joker": ["Joker"],
}
ANCHOR = re.compile(r"^([\^@]|end\b|start\b)(.*?)=>(.*)$")


def speakers(flow_root, script, labels):
    """label -> speaker name of the script's messages."""
    path = os.path.join(flow_root, "EN", "SCRIPT", "FIELD", script + ".msg")
    out = {}
    if os.path.exists(path):
        for m in re.finditer(r"\[msg (\w+) \[([^\]]+)\]\]", open(path, encoding="utf-8", errors="replace").read()):
            out[m.group(1)] = m.group(2)
    return {lab: out[lab] for lab in labels if lab in out}


def main():
    jdir, flow, tdir = sys.argv[1], sys.argv[2], sys.argv[3]
    bad = 0
    for path in sorted(glob.glob(os.path.join(tdir, "F*.txt"))):
        field = os.path.basename(path)[:-4]
        jp = os.path.join(jdir, field + ".json")
        moments = json.load(open(jp, encoding="utf-8")) if os.path.exists(jp) else []
        proc = None
        for raw in open(path, encoding="utf-8"):
            line = raw.strip()
            if line.startswith("=="):
                proc = line[2:].strip()
                continue
            m = ANCHOR.match(line)
            if not m or not proc:
                continue
            said, texts = set(), ""
            for mo in (x for x in moments if x["proc"] == proc):
                labels = {s.get("label") for s in mo["steps"] if s["op"] == "msg" and s.get("label")}
                said |= set(speakers(flow, mo["script"], labels).values())
                texts += " ".join(s.get("text") or "" for s in mo["steps"] if s["op"] == "msg")
            text = m.group(3)
            for person, names in PEOPLE.items():
                used = [n for n in names if re.search(rf"\b{n}\b", text)]
                if not used:
                    continue
                shown = [n for n in names if any(n == s or s.startswith(n + " ") for s in said)]
                if person == "joker":
                    if "joker" in texts.lower():
                        continue                    # the scene's own text calls him Joker (the prologue: his name is signed later)
                    print(f"BAD {field} {proc}: a written-in \"Joker\" - {{player}} says the protagonist's own name")
                    bad += 1
                elif shown and not set(used) <= set(shown):
                    print(f"BAD {field} {proc}: says {used}, the scene names them {shown}: {text[:70]}")
                    bad += 1
                elif not shown:
                    # a party member named where the scene never shows a name for them (or its speakers could not be read: a wrong .msg
                    # path) - a FAIL, not a note: it passed silently before (the end review, 2026-11-29)
                    print(f"UNSEEN {field} {proc}: says {used}, the scene's own lines never show this person's name (speakers: {sorted(said)}): {text[:60]}")
                    bad += 1
    print("NAMES OK" if bad == 0 else f"{bad} BAD")
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
