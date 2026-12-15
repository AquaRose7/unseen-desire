"""SCENE ANCHOR KINDS (2026-11-27): a scene cue fires only on a line DialogueReader sees - the scene's own message file's
[Message] text. The recordings' lines.txt holds every [Say] (reply choices, phone chats, item popups, the mod's own reader lines),
so an anchor picked from it can never fire (E309_602's chat line, Haru's log). Where does each anchored cue's line come from? In the scene's own message file (EN EVENT_DATA MESSAGE Ennn_nnn.BMD): a [Message]
(dialogue: DialogueReader sees it, the cue fires) or only a [Selection] (a reply choice: risky); not found = another file (a phone
chat, an item popup, the mod's own reader line: the cue never fires). python anchor_kind.py <id> ... | --changed <rev>"""
import os, re, subprocess, sys
T = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools"
R = r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access"
sys.path.insert(0, T)
import scene_scripts as ss

def blocks(code):
    t = ss.decompiled("MESSAGE", code)
    out = []
    for m in re.finditer(r"^\[(Message|Selection) ([^\]]*)\]\n(.*?)(?=^\[|\Z)", t, re.S | re.M):
        body = "\n".join(l.strip() for l in m.group(3).splitlines()
                         if l.strip() and not re.match(r"(func_\d+_\d+\(|page \d+:|<new line>|option \d+:)", l.strip()))
        body = re.sub(r"\s+", " ", body.replace("<new line>", " "))
        out.append((m.group(1), body.lower()))
    return out

def check(code):
    p = os.path.join(R, "database", "scenes", code + ".txt")
    bl = blocks(code)
    res = []
    for l in open(p, encoding="utf-8").read().splitlines():
        if l[:1] not in "^@" or "=>" not in l: continue
        frag = re.sub(r"\s+", " ", l[1:].split("=>", 1)[0].strip().lower())
        kinds = {k for k, b in bl if frag in b}
        if not bl: kind = "NO-BMD"
        elif "Message" in kinds: kind = "ok"
        elif kinds: kind = "CHOICE"
        else: kind = "NOT-IN-BMD"
        res.append((kind, l[:90]))
    return res

if __name__ == "__main__":
    if sys.argv[1] == "--changed":
        names = subprocess.run(["git", "-C", R, "diff", "--name-only", sys.argv[2], "HEAD", "--", "database/scenes"],
                               capture_output=True, text=True).stdout.split()
        codes = sorted(os.path.basename(n)[:-4] for n in names)
    else:
        codes = sys.argv[1:]
    bad = 0
    for c in codes:
        for kind, l in check(c):
            if kind != "ok":
                bad += 1; print(c, kind, "|", l)
    print("checked", len(codes), "scenes;", bad, "anchors to look at")
