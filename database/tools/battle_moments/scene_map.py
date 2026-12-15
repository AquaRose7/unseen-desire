"""For a script that plays its cutscenes through helper procedures (LOAD(enc, sVar0), MSG(sVar1)): which cutscene goes with which line.
python -X utf8 scene_map.py SCRIPT_HEX"""
import os, re, sys

SRC = os.environ["LOCALAPPDATA"] + r"\Temp\claude\824f111a6690c36f\13a1101a-1935-43a3-9e17-d0c625ebd7c8\scratchpad\flow_battle\EN\BATTLE\EVENT\SCRIPT"
s = sys.argv[1].upper()
flow = open(os.path.join(SRC, s + ".flow"), encoding="utf-8").read()
msg = open(os.path.join(SRC, s + ".msg"), encoding="utf-8").read()
# the message table in order ([msg] and [sel] both count)
entries = []
for m in re.finditer(r"^\[(msg|sel) (\w+)(?: \[([^\]]*)\])?\]\n(.*?)(?=^\[(?:msg|sel) |\Z)", msg, re.S | re.M):
    text = re.sub(r"\[[^\]]*\]", " ", m.group(4))
    text = re.sub(r"\s+", " ", text).strip()
    entries.append((m.group(2), m.group(3) or "", text))
procs = {m.group(1): m.group(2) for m in re.finditer(r"void (\w+)\(\)\s*\{(.*?)\n\}", flow, re.S)}
helpers = {}
for name, body in procs.items():
    load = re.search(r"BTL_CUTSCENE_LOAD\(\d+, (sVar\d+)\)", body)
    if load:
        helpers[name] = (load.group(1), re.findall(r"MSG\w*\((sVar\d+)", body))
for name, body in procs.items():
    if name in helpers:
        continue
    vals = {}
    for line in body.split("\n"):
        a = re.match(r"\s*(sVar\d+) = (\d+);", line)
        if a:
            vals[a.group(1)] = int(a.group(2))
        c = re.match(r"\s*(\w+)\(\);", line)
        if c and c.group(1) in helpers:
            cut, msgs = helpers[c.group(1)]
            said = []
            for v in msgs:
                i = vals.get(v)
                if i is not None and i < len(entries):
                    said.append(f"{entries[i][1]}: {entries[i][2][:110]}")
            print(f"{name}  cut {vals.get(cut)}  | " + " / ".join(said))
