"""Walk to the row now selected, as a player: Backspace, Enter on each prompt on the way, until the field is the wanted one or the tries run out. Usage: walk_row.py <wanted field like 151_52 or -> <tries>"""
import sys
import time

src = open("guide_test.py", encoding="utf-8").read().split('print("said:", press("vkdown:10')[0]
exec(src)


def field():
    fw = q(q(0x142900BF8) + 0x48)
    if not fw:
        return "?"
    v = rd(fw + 0x1F0, 4)
    if not v:
        return "?"
    ma, mi = struct.unpack("<hh", v)
    return f"{ma}_{mi}"


def free():
    fw = q(q(0x142900BF8) + 0x48)
    v = rd(fw + 0x1E0, 8) if fw else None
    return bool(v and struct.unpack("<Q", v)[0] & 1)


def work_of(wanted):
    for head, nxt in ((0x142530FB0, 0x80), (0x142530FA0, 0x70)):
        n = q(head)
        for _ in range(600):
            if not n:
                break
            name = q(n + 0x18)
            t = rd(name, 32) if name else None
            if t and t.split(b"\0")[0] == wanted:
                return q(n + 0x48)
            n = q(n + nxt)
    return 0


def prompt():
    cd = work_of(b"check draw")
    v = rd(cd + 0xC, 8) if cd else None
    return struct.unpack("<ii", v) if v else (0, 0)


wanted = sys.argv[1]
for t in range(int(sys.argv[2])):
    if field() == wanted:
        print("in", wanted)
        break
    for _ in range(20):
        if free():
            break
        s = press("dik:1C", 900)
        if s:
            print("  scene:", s[0][:90])
    w = press("vk:08", 500)
    print("walk:", w[:2])
    last = None
    for _ in range(60):
        time.sleep(0.5)
        a = state()[:2]
        if a == last and free():
            break
        last = a
    time.sleep(0.7)
    k = prompt()
    print("  stopped at", [round(c) for c in state()[:2]], "prompt", k, "field", field())
    if k[0] > 0 and not (k[0] == 4 and k[1] in (10, 61)) and k[0] not in (10, 12):
        s = press("dik:1C", 2000)
        print("  Enter:", s[:1])
        time.sleep(1.5)
print("end at", field(), [round(c) for c in state()[:2]])
