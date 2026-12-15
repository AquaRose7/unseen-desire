r"""Render one PALACE area (a Metaverse field assembled from room sections) for writing its place descriptions:
  python -X utf8 render_palace.py <Fmmm_nnn> <out dir> [--max N]        (e.g. F151_001)

A Palace field has no model of its own: FIELD\MAP\Dmmm_nnn.MAP places room sections (MODEL\FIELD_TEX\F05x_yyy_*.GFS) on a grid
(dungeon_map.read_map: grid (60, 60) = world (0, 0), one step 800 or 400 units, quarter turns counter-clockwise seen from above:
x' = x cos + z sin, z' = -x sin + z cos). Each section is placed through field_render.py's LAYOUT list, with the models laid out
INSIDE it (doors, statues, furniture: layout_models.layout_nodes of the section) carried by the section's placement.
Spots: walktest --streets with WT_SPOT=1 on the field's walk map (one per region, the biggest N, default 8), as render_area.py;
or --spots "x,y,z;x,y,z" given (walktest --unanchored's room points: the rooms no line covers yet, 2026-11-28 night).
Blender runs at Below Normal priority (Haru felt the PC heavy at full speed, 2026-11-27).
Writes <out>\<field>_plan.png, <field>_spot<k>.png and <field>_spots.txt."""
import glob, json, math, os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.join(HERE, "..")
sys.path.insert(0, TOOLS)
import dungeon_map as dm
import layout_models as lm

REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
EXTRACT = r"D:\P5R_Extracted\BASE"
BLENDER = r"D:\Downloads\persona_render\blender\blender-4.2.23-windows-x64\blender.exe"
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"

field, out = sys.argv[1], os.path.abspath(sys.argv[2])
cap = int(sys.argv[sys.argv.index("--max") + 1]) if "--max" in sys.argv else 8
os.makedirs(out, exist_ok=True)
scratch = os.path.join(out, "_work"); os.makedirs(scratch, exist_ok=True)


def mul(A, B):
    """3x4 game matrices: A @ B (each [[r00 r01 r02 t0], ...])."""
    R = [[sum(A[i][k] * B[k][j] for k in range(3)) for j in range(3)] for i in range(3)]
    t = [sum(A[i][k] * B[k][3] for k in range(3)) + A[i][3] for i in range(3)]
    return [R[i] + [t[i]] for i in range(3)]


rooms, step = dm.read_map(os.path.join(EXTRACT, "FIELD", "MAP", "D" + field[1:] + ".MAP"))
rows = []
for r in rooms:
    a = math.radians(90 * r["turns"])
    c, s = round(math.cos(a), 6), round(math.sin(a), 6)
    P = [[c, 0, s, (r["gx"] - 60) * step], [0, 1, 0, 0], [-s, 0, c, (r["gy"] - 60) * step]]
    for g in sorted(glob.glob(os.path.join(EXTRACT, "MODEL", "FIELD_TEX", r["model"] + "_*.GFS"))):
        rows.append({"name": os.path.basename(g)[:-4], "model": g, "m": P})
    for name, major, minor, M, cond in lm.layout_nodes(r["model"]):
        # the laid-out models as they show by default (a node's flags decide; a flag it does not carry does not hide it)
        if any(v in (0, b"\x00") for k, v in cond.items() if not k.startswith("if_")): continue
        path = os.path.join(lm.MODELS, "OBJECT", "M%03d_%03d.GMD" % (major, minor))
        if os.path.exists(path):
            rows.append({"name": f"{r['model']}:{name}", "model": path, "m": mul(P, [list(M[0]), list(M[1]), list(M[2])])})
layout = os.path.join(scratch, field + "_layout.json")
json.dump(rows, open(layout, "w", encoding="utf-8"))
print(len(rooms), "sections,", len(rows), "models placed")

# spots: the street-region cut of the field's walk map (the staging render_area.py shares)
staging = os.environ.get("PLACE_STAGING") or os.path.join(scratch, "staging")
nav = os.path.join(staging, "navmesh")
if not os.path.exists(os.path.join(nav, field + ".tri")):
    import shutil
    os.makedirs(nav, exist_ok=True)
    src = os.path.join(REPO, "p5r.accessibility", "navmesh")
    for f in glob.glob(os.path.join(src, "*.tri")) + [os.path.join(src, "palace_actions.txt")]:
        shutil.copy(f, nav)
    subprocess.run([sys.executable, "-X", "utf8", os.path.join(TOOLS, "write_entrances.py"), staging], check=True)
res = subprocess.run([DOTNET, "run", "--project", os.path.join(TOOLS, "walktest"), "-c", "Release", "--", staging, "--streets", field],
                     capture_output=True, text=True, encoding="utf-8", env=dict(os.environ, WT_SPOT="1"))
spots, last = [], None
for line in res.stdout.splitlines():
    m = re.match(r"\s+(Street|Crossing|\w+)\s+(\d+) m2 .*'(.*)'", line)
    if m: last = (m.group(3), int(m.group(2))); continue
    m = re.match(r"\s+SPOT (-?\d+),(-?\d+),(-?\d+)", line)
    if m and last: spots.append((last[0], last[1], m.group(1) + "," + m.group(2) + "," + m.group(3))); last = None
spots.sort(key=lambda s: -s[1]); spots = spots[:cap]
if "--spots" in sys.argv:
    spots = [(f"room {k}", 0, s) for k, s in enumerate(sys.argv[sys.argv.index("--spots") + 1].split(";")) if s]
if not spots:
    # no walk map offline (a Mementos floor is generated: no .tri): stand at the centres of the floor's own pieces, spread out
    cells = [((r["gx"] - 60) * step, (r["gy"] - 60) * step, r["model"]) for r in rooms]
    pick = cells[:: max(1, len(cells) // cap)][:cap]
    spots = [(f"piece {m}", 0, f"{x:.0f},{z:.0f}") for x, z, m in pick]
with open(os.path.join(out, field + "_spots.txt"), "w", encoding="utf-8") as w:
    for k, (name, area, s) in enumerate(spots):
        w.write(f"{k}\t{name}\t{area} m2\t{s}\n")
print(len(spots), "spots")

texdir = os.environ.get("PLACE_TEX") or os.path.join(scratch, "tex"); os.makedirs(texdir, exist_ok=True)
log = os.path.join(scratch, field + "_blender.log")
with open(log, "w", encoding="utf-8") as lf:
    subprocess.run([BLENDER, "-b", "--factory-startup", "--python", os.path.join(HERE, "field_render.py"), "--",
                    os.path.join(out, field), texdir, ";".join(s for _, _, s in spots) or "-"], stdout=lf, stderr=subprocess.STDOUT,
                   env=dict(os.environ, LAYOUT=layout), creationflags=getattr(subprocess, "BELOW_NORMAL_PRIORITY_CLASS", 0))
print("".join(l for l in open(log, encoding="utf-8", errors="replace") if l.startswith(("LAYOUT placed", "PLAN", "DONE", "Traceback"))))
