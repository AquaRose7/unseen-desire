r"""The furniture a field LAYS OUT apart from its room model (layout_models.py's "layout of model" nodes), as it shows at one time,
weather and season, written as JSON for field_render.py (env LAYOUT=<json>).
python -X utf8 layout_dump.py <Fmmm_nnn> <out.json> [time=houkago] [weather=fine] [season=spring]
The game's own condition names: times asa, gozen, hiruyasumi, gogo, houkago, yoru, shinya; weathers fine, cloud, rain, snow,
thunder, squall, steadyrain, typhoon; seasons spring, summer, autumn, winter. A node shows when each named flag it carries is set;
a flag it does not carry does not hide it."""
import json, os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import layout_models as lm

stem, out = sys.argv[1], sys.argv[2]
want = {"time": "houkago", "weather": "fine", "season": "spring"}
for a in sys.argv[3:]:
    k, v = a.split("="); want[k] = v
rows = []
for name, major, minor, M, cond in lm.layout_nodes(stem):
    keys = {k: v for k, v in cond.items()}
    shown = all(keys.get("if_" + v, 1) for v in want.values())
    path = os.path.join(lm.MODELS, "OBJECT", "M%03d_%03d.GMD" % (major, minor))
    if shown and os.path.exists(path):
        rows.append({"name": name, "model": path, "m": M})
json.dump(rows, open(out, "w", encoding="utf-8"))
print(len(rows), "laid-out models shown at", want, "->", out)
