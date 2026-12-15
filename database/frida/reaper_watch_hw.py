"""Hunting tool (outside the mod): HARDWARE WATCHPOINTS on the Shadow symbol slots' record pointers (fieldWork + 0x69C0 +
slot × 0x700 + 0x698, slots 6 and 7 — where the Reaper appeared) — prints the writing instruction and the stack when one is
written, i.e. when a symbol is created there (the Reaper: 180 s after getting in the car).
Usage: python reaper_watch_hw.py <seconds> [slot slot]"""
import json, struct, sys, time
import frida

sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
from slot_info import k32, pid_of, rd

secs = float(sys.argv[1]) if len(sys.argv) > 1 else 420
slots = [int(s) for s in sys.argv[2:]] or [6, 7]
h = k32.OpenProcess(0x0410, False, pid_of())
q = lambda a: struct.unpack("<Q", rd(h, a, 8) or bytes(8))[0]
fw = q(q(0x142900BF8) + 0x48)
addrs = [fw + 0x69C0 + s * 0x700 + 0x698 for s in slots]
print("fieldWork", hex(fw), "watching", [hex(a) for a in addrs], flush=True)

JS = r"""
const addrs = %s.map(a => ptr(a));
let hits = 0;
Process.setExceptionHandler(details => {
  if (details.type !== 'single-step' && details.type !== 'breakpoint' && details.type !== 'system') return false;
  const ctx = details.context;
  let raw = [];
  try {
    for (let i = 0; i < 120; i++) {
      const v = ctx.rsp.add(i * 8).readPointer();
      if (v.compare(ptr('0x140001000')) >= 0 && v.compare(ptr('0x158200000')) < 0) raw.push([i, v.toString()]);
    }
  } catch (e) {}
  let vals = [];
  try { vals = addrs.map(a => a.readPointer().toString()); } catch (e) {}
  send({ type: details.type, pc: ctx.pc.toString(), address: details.address ? details.address.toString() : null, vals, raw });
  hits++;
  return true;
});
const threads = Process.enumerateThreads();
let set = 0;
for (const t of threads) {
  try {
    addrs.forEach((a, i) => t.setHardwareWatchpoint(i, a, 8, 'w'));
    set++;
  } catch (e) {}
}
send({ ready: true, threads: threads.length, set });
rpc.exports = {
  clear() {
    for (const t of Process.enumerateThreads()) { try { addrs.forEach((a, i) => t.unsetHardwareWatchpoint(i)); } catch (e) {} }
    return hits;
  }
};
""" % json.dumps([hex(a) for a in addrs])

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
