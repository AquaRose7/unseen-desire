r"""Render one whole AREA (a field) for writing its place descriptions, in one command:
  python -X utf8 render_area.py <Fmmm_nnn> <out dir> [--max N] [time=houkago weather=fine season=spring]

1. a walktest staging dir (scratch\staging: the walk maps + entrances.txt; the field's own FBN entrances added if missing),
2. walktest --streets with WT_SPOT=1: one standing spot per street region (the biggest N, default 16),
3. layout_dump.py: the laid-out furniture as it shows at the time / weather / season asked,
4. field_render.py in Blender: every model section of the field + the furniture -> <out>\<field>_plan.png and
   <out>\<field>_spot<k>.png, and <out>\<field>_spots.txt (k, region name, area, spot) to know what each sheet shows.
Needs tex_index.py run once (tex_index.tsv beside field_render.py). Spots can land outside the town (an entrance in a walled lot):
check the plan, skip such sheets."""
import glob, json, os, re, shutil, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
TOOLS = os.path.join(REPO, "database", "tools")
EXTRACT = r"D:\P5R_Extracted\BASE"
BLENDER = r"D:\Downloads\persona_render\blender\blender-4.2.23-windows-x64\blender.exe"
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"

field, out = sys.argv[1], os.path.abspath(sys.argv[2])
rest = sys.argv[3:]
cap = 16
if "--max" in rest:
    i = rest.index("--max"); cap = int(rest[i + 1]); rest = rest[:i] + rest[i + 2:]
os.makedirs(out, exist_ok=True)
scratch = os.path.join(out, "_work"); os.makedirs(scratch, exist_ok=True)

# 1. staging
staging = os.environ.get("PLACE_STAGING") or os.path.join(scratch, "staging"); nav = os.path.join(staging, "navmesh")   # shared by a batch
if not os.path.exists(os.path.join(nav, "entrances.txt")):
    os.makedirs(nav, exist_ok=True)
    src = os.path.join(REPO, "p5r.accessibility", "navmesh")
    for f in glob.glob(os.path.join(src, "*.tri")) + [os.path.join(src, "palace_actions.txt")]:
        shutil.copy(f, nav)
    subprocess.run([sys.executable, "-X", "utf8", os.path.join(TOOLS, "write_entrances.py"), staging], check=True)
ent_path = os.path.join(nav, "entrances.txt")
if not any(l.startswith(field + " ") for l in open(ent_path, encoding="utf-8")):
    sys.path.insert(0, TOOLS)
    lines = []
    for fbn in sorted(glob.glob(os.path.join(EXTRACT, "FIELD", "DATA", field + "_0*.FBN"))):
        dump = subprocess.run([sys.executable, "-X", "utf8", os.path.join(TOOLS, "fbn_dump.py"), fbn], capture_output=True,
                              text=True, encoding="utf-8").stdout
        for m in re.finditer(r"entr\[\d+\].*?pos=\(([-0-9.]+), ([-0-9.]+), ([-0-9.]+)\)", dump):
            lines.append(f"{field} {m.group(1)} {m.group(2)} {m.group(3)}\n")
    open(ent_path, "a", encoding="utf-8").writelines(lines)
    print(len(lines), "entrances added for", field)

# 2. spots
env = dict(os.environ, WT_SPOT="1")
res = subprocess.run([DOTNET, "run", "--project", os.path.join(TOOLS, "walktest"), "-c", "Release", "--", staging, "--streets", field],
                     capture_output=True, text=True, encoding="utf-8", env=env)
spots, last = [], None
for line in res.stdout.splitlines():
    m = re.match(r"\s+(Street|Crossing|\w+)\s+(\d+) m2 .*'(.*)'", line)
    if m: last = (m.group(3), int(m.group(2))); continue
    m = re.match(r"\s+SPOT (-?\d+),(-?\d+),(-?\d+)", line)
    if m and last: spots.append((last[0], last[1], m.group(1) + "," + m.group(2) + "," + m.group(3))); last = None
spots.sort(key=lambda s: -s[1]); spots = spots[:cap]
with open(os.path.join(out, field + "_spots.txt"), "w", encoding="utf-8") as w:
    for k, (name, area, s) in enumerate(spots):
        w.write(f"{k}\t{name}\t{area} m2\t{s}\n")
print(len(spots), "spots")

# 3. layout
layout = os.path.join(scratch, field + "_layout.json")
subprocess.run([sys.executable, "-X", "utf8", os.path.join(HERE, "layout_dump.py"), field, layout] + rest, check=True)

# 4. render
sections = sorted(glob.glob(os.path.join(EXTRACT, "MODEL", "FIELD_TEX", field + "_*.GFS")))
texdir = os.environ.get("PLACE_TEX") or os.path.join(scratch, "tex"); os.makedirs(texdir, exist_ok=True)   # a shared texture cache
spot_arg = ";".join(s for _, _, s in spots) or "-"
log = os.path.join(scratch, field + "_blender.log")
with open(log, "w", encoding="utf-8") as lf:
    subprocess.run([BLENDER, "-b", "--factory-startup", "--python", os.path.join(HERE, "field_render.py"), "--",
                    os.path.join(out, field), texdir, spot_arg] + sections, stdout=lf, stderr=subprocess.STDOUT,
                   env=dict(os.environ, LAYOUT=layout))
print("".join(l for l in open(log, encoding="utf-8", errors="replace") if l.startswith(("LAYOUT placed", "PLAN", "DONE", "Traceback"))))
