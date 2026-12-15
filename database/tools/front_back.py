# Hands the front window back from Steam's Big Picture - or from the GAME itself (launch.py attaching to a running game left it
# in front, 2026-10-22) - to the most recent window of the given process, or (no argument) to the most recent visible window
# that is not Steam or the game - where the user was. Big Picture alone may be minimised or get the Alt tap: Alt is the
# game's Assist menu key.
import ctypes, ctypes.wintypes as w, sys
u32, k32 = ctypes.windll.user32, ctypes.windll.kernel32
want = sys.argv[1].lower() if len(sys.argv) > 1 else None
SKIP = ("steamwebhelper.exe", "steam.exe", "p5r.exe", "")
def owner(h):
    pid = w.DWORD(); u32.GetWindowThreadProcessId(h, ctypes.byref(pid))
    hp = k32.OpenProcess(0x1000, False, pid.value); buf = ctypes.create_unicode_buffer(260); n = w.DWORD(260)
    name = buf.value.split("\\")[-1].lower() if hp and k32.QueryFullProcessImageNameW(hp, 0, buf, ctypes.byref(n)) else ""
    if hp: k32.CloseHandle(hp)
    return name
found = []
@ctypes.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)
def each(h, _):
    o = owner(h) if u32.IsWindowVisible(h) and u32.GetWindowTextLengthW(h) > 0 else ""
    if o and (o == want if want else o not in SKIP): found.append(h)
    return True
u32.EnumWindows(each, 0)          # z-order: the first is the most recent
fg = u32.GetForegroundWindow()
print("front was:", owner(fg))
import time
if found and owner(fg) in ("steamwebhelper.exe", "p5r.exe"):
    me = k32.GetCurrentThreadId(); t = u32.GetWindowThreadProcessId(fg, None)
    att = t and t != me and u32.AttachThreadInput(me, t, True)
    u32.SetForegroundWindow(found[0])
    if att: u32.AttachThreadInput(me, t, False)
    if owner(u32.GetForegroundWindow()) in ("steamwebhelper.exe", "p5r.exe"):   # refused: switch, else minimise Big Picture
        u32.SwitchToThisWindow(found[0], True)
        time.sleep(0.3)
    if owner(u32.GetForegroundWindow()) == "steamwebhelper.exe":
        u32.ShowWindow(u32.GetForegroundWindow(), 6)   # SW_MINIMIZE: the front falls back to the window below
        time.sleep(0.3)
    if owner(u32.GetForegroundWindow()) == "steamwebhelper.exe":   # last: one Alt tap unlocks SetForegroundWindow
        u32.keybd_event(0x12, 0, 0, 0); u32.keybd_event(0x12, 0, 2, 0)   # (it reaches Big Picture, which has no menu)
        u32.SetForegroundWindow(found[0])
        time.sleep(0.3)
print("front now:", owner(u32.GetForegroundWindow()), "(handed to %s)" % (owner(found[0]) if found else "nothing found"))
