#!/usr/bin/env python3
"""Claude's TEST settings in the deployed mod_settings.json: `on` sets the hidden ones the tests need (teleport_key: the
Shift + Backspace teleport, hidden from players since 2026-10-18), `off` takes them out again — so Haru's game never keeps
them. The game must be CLOSED (the mod reads the file at start and writes it on a change). Usage: test_settings.py on|off [LANG] [kb=XX]
LANG (on only): "test_language", the game's text language for the test (FR IT DE ES JP KR SC TC; Native\GameLanguageSetup) -
the eight language CPKs must sit in the game's CPK folder. kb=FR|DE|US (on only): "test_keyboard", a written keyboard layout in
place of the real one (Input\KeyLayout, SampleLayouts: the mod reads and names its keys as on that keyboard). `off` takes both out."""
import json, os, sys

PATH = r"D:\H I O\persona 5 royal mods\Mods\p5r.accessibility\mod_settings.json"
TEST = {"teleport_key": True, "event_test": True}   # the teleport (Shift + Backspace), the scene player (F8)

mode = sys.argv[1] if len(sys.argv) > 1 else ""
args = [a for a in sys.argv[2:]]
kb = next((a[3:].upper() for a in args if a.lower().startswith("kb=")), "")
lang = next((a.upper() for a in args if not a.lower().startswith("kb=")), "")
if mode not in ("on", "off"):
    raise SystemExit(__doc__)
d = json.load(open(PATH, encoding="utf-8")) if os.path.exists(PATH) else {}
for k, v in TEST.items():
    if mode == "on":
        d[k] = v
    else:
        d.pop(k, None)
if mode == "on" and lang:
    d["test_language"] = lang
elif mode == "off":
    d.pop("test_language", None)
if mode == "on" and kb:
    d["test_keyboard"] = kb
elif mode == "off":
    d.pop("test_keyboard", None)
with open(PATH, "w", encoding="utf-8") as f:
    json.dump(d, f, indent=2, ensure_ascii=False)
print(mode, {k: d.get(k) for k in list(TEST) + ["test_language", "test_keyboard"]})
