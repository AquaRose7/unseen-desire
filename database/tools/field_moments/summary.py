r"""A moment as TEXT, in its own order, for writing its description beside its drawings (render_moments.py's sheets):

  python -X utf8 summary.py <Fmmm_nnn.json> <PROC> [<PROC> ...]

Each step on one line: [shot k] at a camera, who plays which animation (a pack's file and action, or the base set's index), each
line with its speaker, fades, waits of a second or more, events; the flags a step needs in brackets. A description of what the
picture shows BEFORE a line is "^<fragment of that line> => ..."; of what plays after a line's window CLOSES, "@<fragment> => ...";
of what plays after the moment's last line, "end => ..." (database\field_moments, FieldMomentText)."""
import json, sys


def who(actors, var):
    a = actors.get(var, {})
    w = a.get("who", "?")
    if w.startswith("clone:"):
        return f"{a.get('of', '?')} (pack {a.get('pack')})"
    return w


def main():
    path, procs = sys.argv[1], sys.argv[2:]
    for m in json.load(open(path, encoding="utf-8")):
        if m["proc"] not in procs:
            continue
        print(f"== {m['proc']}   ({m['script']})")
        shot = -1
        for s in m["steps"]:
            when = f" [{', '.join(x for x in s['when'] if x != '?')}]" if any(x != "?" for x in s["when"]) else ""
            op = s["op"]
            if op == "camera" and not s["computed"]:
                shot += 1
                print(f"  [shot {shot}] camera at {[round(v) for v in s['pos']]}{when}")
            elif op == "anim" and s["index"] not in (0, None):
                print(f"    anim {who(m['actors'], s['actor'])} #{s['index']}{' loop' if s.get('loop') == '1' else ''}{when}")
            elif op == "msg":
                print(f"    LINE {s['speaker'] or '(no name)'}{' (thought)' if s.get('mind') else ''}: {s['text']}{when}")
            elif op == "sel":
                print(f"    CHOICE {s['label']}{when}")
            elif op == "fade":
                print(f"    fade {s['dir']}{when}")
            elif op == "wait" and isinstance(s.get("frames"), float) and s["frames"] >= 30:
                print(f"    wait {s['frames'] / 30:.1f} s{when}")
            elif op == "event":
                print(f"    EVENT {s['id']} (a scene described on its own){when}")
            elif op == "move":
                print(f"    {who(m['actors'], s['actor'])} moves ({s['how']}){when}")
            elif op == "free":
                print("    camera free")
        print()


if __name__ == "__main__":
    main()
