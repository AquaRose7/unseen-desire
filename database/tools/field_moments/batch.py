r"""Pick a batch of STORY moments and draw them all, field by field (one Blender run per field).

  python -X utf8 batch.py <moments json dir> <out dir> <field glob, e.g. F15[12]_*> [--list]

A story moment = a fixed camera shot, an animation and English lines, and not one of the shared helpers (the General_ wrappers
that inline the specific moments, the safe room / Velvet / exit / elevator procedures, the field inits). --list prints the batch
and draws nothing. Writes <out>\<field>\*.png and <out>\batch.txt (field, script, proc, its first line)."""
import glob, json, os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
SKIP = re.compile(r"^(General_|AZITO|GOTO|PC_SET|D\d+_ELEVATOR|DUNGEON_EXIT|D_VELVET|D\d+_VELVET|AT_|MAIN_PROCEDURE|f\d+_\d+_init|DUCT|"
                  r"event_member|_)")
JAPANESE = re.compile(r"[぀-ヿ一-鿿]")


def story_moments(path):
    out = []
    for m in json.load(open(path, encoding="utf-8")):
        cam = any(s["op"] == "camera" and not s["computed"] for s in m["steps"])
        anim = any(s["op"] == "anim" and s["index"] not in (0, None) for s in m["steps"])
        lines = [s for s in m["steps"] if s["op"] == "msg" and s["text"] and not JAPANESE.search(s["text"])]
        if cam and anim and lines and not SKIP.match(m["proc"]):
            out.append((m["script"], m["proc"], f"{lines[0]['speaker'] or '-'}: {lines[0]['text'][:70]}"))
    return out


def main():
    jdir, out, pattern = sys.argv[1], os.path.abspath(sys.argv[2]), sys.argv[3]
    os.makedirs(out, exist_ok=True)
    rows = []
    for path in sorted(glob.glob(os.path.join(jdir, pattern + ".json"))):
        field = os.path.basename(path)[:-5]
        for script, proc, first in story_moments(path):
            rows.append((field, script, proc, first))
    with open(os.path.join(out, "batch.txt"), "w", encoding="utf-8") as w:
        for r in rows:
            w.write("\t".join(r) + "\n")
    print(len(rows), "story moments in", len({r[0] for r in rows}), "fields")
    if "--list" in sys.argv:
        return
    for field in sorted({r[0] for r in rows}):
        procs = sorted({r[2] for r in rows if r[0] == field})
        res = subprocess.run([sys.executable, "-X", "utf8", os.path.join(HERE, "render_moments.py"), os.path.join(jdir, field + ".json"),
                              os.path.join(out, field), "--proc", ",".join(procs)], capture_output=True, text=True, encoding="utf-8")
        sheets = res.stdout.count("SHEET")
        print(field, len(procs), "moments,", sheets, "sheets", flush=True)


if __name__ == "__main__":
    main()
