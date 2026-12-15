"""help_json.py — edit the mod menu's help (database\\help_content.json) as DATA and write it back in its own layout: CRLF,
one item per line ({ "name": …, "text": … }), the groups "help" (the keyboard's mod keys: the key and what it does),
"controller" (the pad's) and "tips" (how things work). A regex edit on the raw text breaks the JSON or its line endings.

  python database\\tools\\help_json.py check     # the file round-trips byte for byte (run before trusting dumps())

In a script:
  import sys; sys.path.insert(0, r"…\\database\\tools"); from help_json import load, dumps, PATH
  d = load(); …edit d["help"] / d["controller"] / d["tips"]…; open(PATH, "wb").write(dumps(d).encode("utf-8"))
The build copies the file into the mod folder (no rebuild needed for the text, but a build = a deploy)."""
import json, os, sys

PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "help_content.json")


def load():
    return json.load(open(PATH, encoding="utf-8"))


def dumps(d):
    q = lambda s: json.dumps(s, ensure_ascii=False)
    out = ["{"]
    groups = list(d.items())
    for gi, (g, secs) in enumerate(groups):
        out.append(f"  {q(g)}: [")
        for si, s in enumerate(secs):
            out.append("    {")
            out.append(f'      "name": {q(s["name"])},')
            out.append('      "items": [')
            items = s["items"]
            for ii, it in enumerate(items):
                fields = ", ".join(f"{q(k)}: {q(v)}" for k, v in it.items())
                out.append(f"        {{ {fields} }}" + ("," if ii < len(items) - 1 else ""))
            out.append("      ]")
            out.append("    }" + ("," if si < len(secs) - 1 else ""))
        out.append("  ]" + ("," if gi < len(groups) - 1 else ""))
    out.append("}")
    return "\r\n".join(out) + "\r\n"


if __name__ == "__main__":
    if sys.argv[1:] != ["check"]:
        raise SystemExit(__doc__)
    raw = open(PATH, "rb").read().decode("utf-8")
    again = dumps(load())
    if raw == again:
        print(f"round trip identical ({len(raw)} characters)")
    else:
        for i, (a, b) in enumerate(zip(raw.split("\r\n"), again.split("\r\n"))):
            if a != b:
                print(f"line {i + 1} differs:\n  file:  {a[:120]!r}\n  dumps: {b[:120]!r}")
                break
        raise SystemExit(1)
