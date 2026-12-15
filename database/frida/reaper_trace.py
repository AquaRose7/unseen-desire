"""Hunting tool (outside the mod): hook the Reaper's chain-sound task creators and print the call stack when it spawns.
Usage: python reaper_trace.py <seconds>"""
import sys, time, json
import frida

sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
from slot_info import pid_of

JS = r"""
const targets = { creatorA: ptr('0x14108A8D0'), creatorB: ptr('0x141003970') };
for (const [name, t] of Object.entries(targets)) {
  Interceptor.attach(t, {
    onEnter(args) {
      let fuzzy = [], accurate = [];
      try { fuzzy = Thread.backtrace(this.context, Backtracer.FUZZY).map(a => a.toString()); } catch (e) {}
      try { accurate = Thread.backtrace(this.context, Backtracer.ACCURATE).map(a => a.toString()); } catch (e) {}
      // the raw stack too: every qword that looks like a return address into the exe
      const sp = this.context.rsp, raw = [];
      for (let i = 0; i < 160; i++) {
        try {
          const v = sp.add(i * 8).readPointer();
          if (v.compare(ptr('0x140001000')) >= 0 && v.compare(ptr('0x158200000')) < 0) raw.push([i, v.toString()]);
        } catch (e) { break; }
      }
      send({ name, time: Date.now(), rcx: this.context.rcx.toString(), fuzzy, accurate, raw });
    }
  });
}
send({ ready: true });
"""

secs = float(sys.argv[1]) if len(sys.argv) > 1 else 600
session = frida.attach(pid_of())
script = session.create_script(JS)
script.on("message", lambda m, d: print(time.strftime("%H:%M:%S"), json.dumps(m.get("payload", m)), flush=True))
script.load()
end = time.time() + secs
try:
    while time.time() < end:
        time.sleep(0.5)
finally:
    try: script.unload()
    except Exception: pass
    session.detach()
    print("detached", flush=True)
