"""Hunting tool (outside the mod, test game only): a HARDWARE WRITE watchpoint on the "check draw" task's prompt kind (work + 0x0C) —
prints the writing instruction and the return addresses on the stack when a prompt comes up or goes, to find the function that raises a
room-model action's prompt (153_12's crate Climb is never offered: RE_FINDINGS 117). Usage: python prompt_writer_watch.py <seconds>"""
import json, struct, sys, time
import frida

sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
from slot_info import k32, pid_of, rd, find_work

secs = float(sys.argv[1]) if len(sys.argv) > 1 else 60
h = k32.OpenProcess(0x0410, False, pid_of())
work = find_work(h, "check draw")
if not work: sys.exit("no check draw task")
addr = work + 0x0C
print("check draw work", hex(work), "watching", hex(addr), flush=True)

JS = r"""
const a = ptr('%s');
let hits = 0;
Process.setExceptionHandler(details => {
  if (details.type !== 'single-step' && details.type !== 'breakpoint' && details.type !== 'system') return false;
  if (hits >= 12) return true;
  const ctx = details.context;
  let raw = [];
  try {
    for (let i = 0; i < 160; i++) {
      const v = ctx.rsp.add(i * 8).readPointer();
      if (v.compare(ptr('0x140001000')) >= 0 && v.compare(ptr('0x158200000')) < 0) raw.push([i, v.toString()]);
    }
  } catch (e) {}
  let kind = -1, id = -1;
  try { kind = a.readS32(); id = a.add(4).readS32(); } catch (e) {}
  send({ type: details.type, pc: ctx.pc.toString(), kind, id, raw: raw.slice(0, 24) });
  hits++;
  return true;
});
let set = 0;
for (const t of Process.enumerateThreads()) { try { t.setHardwareWatchpoint(0, a, 4, 'w'); set++; } catch (e) {} }
send({ ready: true, set });
rpc.exports = {
  clear() {
    for (const t of Process.enumerateThreads()) { try { t.unsetHardwareWatchpoint(0); } catch (e) {} }
    return hits;
  }
};
""" % hex(addr)

session = frida.attach(pid_of())
script = session.create_script(JS)
script.on("message", lambda m, d: print(time.strftime("%H:%M:%S"), json.dumps(m.get("payload", m)), flush=True))
script.load()
end = time.time() + secs
try:
    while time.time() < end:
        time.sleep(0.5)
finally:
    try: print("hits", script.exports_sync.clear(), flush=True)
    except Exception as e: print("clear failed", e, flush=True)
    try: script.unload()
    except Exception: pass
    session.detach()
    print("detached", flush=True)
