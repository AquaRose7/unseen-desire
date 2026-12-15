#!/usr/bin/env python3
"""THE NAME BOX AND WINDOWS' INPUT METHOD (2026-12-10, the name picker for every language). In the Japanese game the name box takes no
typed character (WM_CHAR "Ren" and "れん" did nothing; RE §73f): does it read the input method's finished text instead? Hooks imm32's
calls in P5R (each logged with the game's return address) and, with `give <text>`, answers ImmGetCompositionStringW(GCS_RESULTSTR)
with that text and posts the composition messages a finished input-method word sends. Prints the calls and then the name field.
Usage: python ime_probe.py watch [seconds=10] | give <text> [only: the result message without its start and end]"""
import ctypes, ctypes.wintypes as w, json, os, subprocess, sys, time
import frida

HERE = os.path.dirname(os.path.abspath(__file__))
JS = r"""
const imm = Process.getModuleByName('imm32.dll');
let pending = null, calls = 0;
function where(ra) { const m = Process.findModuleByAddress(ra); return m ? m.name + '+0x' + ra.sub(m.base).toString(16) : ra.toString(); }
for (const name of ['ImmGetContext', 'ImmReleaseContext', 'ImmGetOpenStatus', 'ImmSetOpenStatus', 'ImmAssociateContext',
                    'ImmGetCompositionStringW', 'ImmSetCompositionWindow', 'ImmSetCandidateWindow']) {
  const at = imm.findExportByName(name);
  if (!at) continue;
  Interceptor.attach(at, {
    onEnter(args) { this.a = [args[0], args[1], args[2], args[3]]; this.ra = this.returnAddress; },
    onLeave(ret) {
      if (++calls > 400) return;
      let note = '';
      if (name === 'ImmGetCompositionStringW') {
        const index = this.a[1].toInt32();
        note = ' index 0x' + index.toString(16) + ' len ' + this.a[3].toInt32();
        if (pending !== null && index === 0x800) {
          const bytes = pending.length * 2, buf = this.a[2], len = this.a[3].toInt32();
          if (!buf.isNull() && len >= bytes) buf.writeUtf16String(pending);
          ret.replace(ptr(bytes));
          note += ' -> gave ' + JSON.stringify(pending);
        }
      }
      send(name + ' from ' + where(this.ra) + ' = ' + ret + note);
    }
  });
}
rpc.exports = { give(text) { pending = text; }, done() { pending = null; } };
"""


def game_window():
    u32, found = ctypes.windll.user32, []
    @ctypes.WINFUNCTYPE(ctypes.c_bool, w.HWND, w.LPARAM)
    def cb(h, lp):
        buf = ctypes.create_unicode_buffer(64); u32.GetClassNameW(h, buf, 64)
        if buf.value == "P5R": found.append(h)
        return True
    u32.EnumWindows(cb, 0)
    return found[0] if found else 0


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "watch"
    session = frida.attach("P5R.exe")
    script = session.create_script(JS)
    script.on("message", lambda m, d: print(" ", m.get("payload", m), flush=True))
    script.load()
    if mode == "give":
        text = sys.argv[2]
        script.exports_sync.give(text)
        hw, u32 = game_window(), ctypes.windll.user32
        print("posting a finished composition:", text, "to", hex(hw or 0))
        only = len(sys.argv) > 3 and sys.argv[3] == "only"   # the result message alone
        if not only: u32.PostMessageW(hw, 0x010D, 0, 0)    # WM_IME_STARTCOMPOSITION
        u32.PostMessageW(hw, 0x010F, 0, 0x800)             # WM_IME_COMPOSITION, GCS_RESULTSTR
        if not only: u32.PostMessageW(hw, 0x010E, 0, 0)    # WM_IME_ENDCOMPOSITION
        time.sleep(3)
        script.exports_sync.done()
    else:
        time.sleep(float(sys.argv[2]) if len(sys.argv) > 2 else 10)
    session.detach()
    r = subprocess.run([sys.executable, "-X", "utf8", os.path.join(HERE, "name_probe.py"), "read"], capture_output=True)
    print("field:", r.stdout.decode("utf-8", "replace").strip().splitlines()[-1:])


if __name__ == "__main__":
    main()
