# Print every change of chosen fields of a task's work struct, with wall-clock time.
#   python task_watch.py TASK seconds "4:h,6:h,0x10:b,0x2c:b"      (h=u16 b=u8 i=u32 f=float)
import sys, struct, time, datetime
sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
from slot_info import k32, pid_of, rd, find_work

task, secs = sys.argv[1], float(sys.argv[2])
fields = []
for f in sys.argv[3].split(","):
    o, t = f.split(":")
    fields.append((int(o, 0), t))
fmt = {"h": ("<H", 2), "b": ("<B", 1), "i": ("<I", 4), "f": ("<f", 4)}
h = k32.OpenProcess(0x0410, False, pid_of())
last = None
t0 = time.time()
while True:
    if last is not None and time.time() - t0 >= secs:
        break
    if last is None and time.time() - t0 >= max(secs, 0.05):
        break
    w = find_work(h, task)
    cur = None
    if w:
        b = rd(h, w, max(o for o, _ in fields) + 8)
        if b:
            cur = tuple(round(struct.unpack_from(fmt[t][0], b, o)[0], 2) for o, t in fields)
    if cur != last:
        now = datetime.datetime.now().strftime("%H:%M:%S.%f")[:-3]
        desc = "absent" if cur is None else " ".join(f"+{o:#x}={v}" for (o, _), v in zip(fields, cur))
        print(f"{now}  {task} {desc}", flush=True)
        last = cur
    time.sleep(0.02)
