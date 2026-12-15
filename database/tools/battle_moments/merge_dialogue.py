r"""Put the battle's own lines into a recording's timeline when the dialogue reader was OFF (voice mode: a voiced line is not [Say]):
the mod's log still has each line as "[Dialogue] text mode=1 '...'" and its speaker (the first 300 a session), with its second.

  python -X utf8 merge_dialogue.py <record folder> <game log>   -> <record folder>.txt gets the lines, "Speaker: text", in place

The recording's 0 ms is the second of its "Test: battle N." line minus that line's own ms in the timeline (one second's error)."""
import re, sys

TS = re.compile(r"^\[(\d\d):(\d\d):(\d\d)\] \[Unseen Desire\] (.*)$")


def secs(m):
    return int(m.group(1)) * 3600 + int(m.group(2)) * 60 + int(m.group(3))


def main():
    folder, log = sys.argv[1].rstrip("\\/"), sys.argv[2]
    timeline = [l.split("\t", 1) for l in open(folder + ".txt", encoding="utf-8").read().splitlines() if "\t" in l]
    start = next(int(ms) for ms, t in timeline if t.startswith("Test: battle "))
    lines = open(log, encoding="utf-8", errors="replace").read().splitlines()
    t0 = next(secs(m) for l in lines if (m := TS.match(l)) and "[Say] Test: battle " in m.group(4)) - start / 1000
    said = {t for _, t in timeline}
    added, pending = [], None
    for l in lines:
        m = TS.match(l)
        if not m:
            continue
        body = m.group(4)
        t = re.match(r"\[Dialogue\] text mode=1 '(.*)'$", body)
        if t:
            pending = (secs(m), t.group(1))
            if secs(m) >= t0:
                added.append([int((secs(m) - t0) * 1000), t.group(1)])
            continue
        s = re.match(r"\[Dialogue\] speaker id=\S+ name='(.*?)'", body)
        if s and pending and added and added[-1][1] == pending[1] and s.group(1):
            added[-1][1] = f"{s.group(1)}: {pending[1]}"
    new = [(ms, t) for ms, t in added if t not in said and t.split(": ", 1)[-1] not in said]
    merged = sorted([(int(ms), t) for ms, t in timeline] + new)
    open(folder + ".txt", "w", encoding="utf-8").write("".join(f"{ms:07d}\t{t}\n" for ms, t in merged))
    print(f"{len(new)} lines added")


if __name__ == "__main__":
    main()
