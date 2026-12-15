"""Hunting tool (outside the mod, test game only): a HARDWARE WRITE watchpoint on the field work's room ACTION id (+ 0x2670 + 0x804 =
+ 0x2E74; FUN_14110D790 returns it for the prompt) — prints only NON-ZERO writes (it is cleared every frame) with the writer and the stack:
found FUN_141124610, the room action search, and its Climb test FUN_141127EF0 (RE_FINDINGS 117e).
⚠ Written every frame: run the host with `--parts query,wndproc,keyboard,pad,keys,tolk` and `/close` the game BEFORE this detaches — a
detach while the game ran killed it (2026-11-04). Usage: python action_id_watch.py <seconds>"""
import json, struct, sys, time
import frida

sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
from slot_info import k32, pid_of, rd, find_work

secs = float(sys.argv[1]) if len(sys.argv) > 1 else 60
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or bytes(8))[0]
work = q(q(0x142900BF8) + 0x48)
if not work: sys.exit("no field work")
addr = work + 0x2670 + 0x804
print("field work", hex(work), "watching", hex(addr), flush=True)

JS = r"""
const a = ptr('%s');
let hits = 0;
Process.setExceptionHandler(details => {
  if (details.type !== 'single-step' && details.type !== 'breakpoint' && details.type !== 'system') return false;
  if (hits >= 12) return true;
  const ctx = details.context;
  let kind = -1, id = -1;
  try { kind = a.readS32(); id = a.add(4).readS32(); } catch (e) {}
  if (kind === 0) return true;
  let raw = [];
  try {
    for (let i = 0; i < 160; i++) {
      const v = ctx.rsp.add(i * 8).readPointer();
      if (v.compare(ptr('0x140001000')) >= 0 && v.compare(ptr('0x158200000')) < 0) raw.push([i, v.toString()]);
    }
  } catch (e) {}
  if (kind === 0) return true;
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
