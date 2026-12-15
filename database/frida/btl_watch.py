"""Temporary battle recon: for N seconds, every ~40 ms, BFS (depth 3) from the Package's Gui (+0x330) and the
Package itself; report each NEW object of the text-bearing GUI classes with its container path and any string
it points to in its first 0x100 bytes. Usage: python btl_watch.py <seconds>"""
import struct, sys, time
from collections import deque
from task_dump import find_pid, rpm, k32
from btl_map import find_task, load_vtables, heapish
vt = load_vtables()
WANT = {n for n in set(vt.values()) if any(k in n for k in ("MessageUI", "SkillName", "Balloon", "JyokyoHelp", "Damage@btl", "TargetSelect", "guiWarning", "guiSystem", "guiGeneral", "guiTalk", "guiCooperate", "InfoSupport", "guiOrder", "guiRush", "guiPreemptive"))}
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]
def s(p):
    b = rpm(h, p, 0x80)
    if not b: return None
    t = b.split(b"\0")[0]
    return t.decode("latin-1") if len(t) >= 2 and all(32 <= c < 127 or c >= 0x80 for c in t) else None
_, pkg = find_task(h, "battle")
gui = q(pkg + 0x330)
seen_obj = {}
pending = []
def dump(a, n, tag):
    blob = rpm(h, a, 0x140) or b""
    print(f"   [{tag}] {n} @{a:#x}")
    for k in range(0x8, len(blob), 0x10):
        row = blob[k:k + 0x10]
        print(f"     +{k:#05x} " + " ".join("%08X" % struct.unpack_from("<I", row, j)[0] for j in range(0, len(row) - 3, 4))
              + "  | u16 " + " ".join("%d" % struct.unpack_from("<H", row, j)[0] for j in range(0, len(row) - 1, 2)), flush=True)
t0 = time.time()
while time.time() - t0 < float(sys.argv[1]):
    seen = set(); dq = deque([(gui, "gui", 0), (pkg, "pkg", 0)])
    while dq:
        a, path, d = dq.popleft()
        b = rpm(h, a, 0x200)
        if not b: continue
        for o in range(0, len(b) - 7, 8):
            v = struct.unpack_from("<Q", b, o)[0]
            n = vt.get(v)
            if n in WANT and o == 0 and a not in seen_obj:
                blob = rpm(h, a, 0x100) or b""
                texts = []
                for k in range(0, len(blob) - 7, 8):
                    p = struct.unpack_from("<Q", blob, k)[0]
                    if heapish(p) or 0x140000000 <= p < 0x150000000:
                        t = s(p)
                        if t: texts.append(f"+{k:#x}='{t}'")
                seen_obj[a] = n
                print(f"{time.time()-t0:6.2f}s NEW {n} @{a:#x} via {path}  {' '.join(texts)}", flush=True)
                pending.append((time.time() + 0.3, a, n))
                dump(a, n, "first")
            if d < 3 and heapish(v) and v not in seen:
                seen.add(v); dq.append((v, f"{path}+{o:#x}>", d + 1))
    for item in [x for x in pending if x[0] <= time.time()]:
        pending.remove(item); dump(item[1], item[2], "+0.3s")
    time.sleep(0.04)
