# Kills a stalled P5R and, for 12 s, hands the front window back if Steam's Big Picture takes it (as the host's /close does).
import ctypes, ctypes.wintypes as w, subprocess, sys, time

u32, k32 = ctypes.windll.user32, ctypes.windll.kernel32


def owner(h):
    pid = w.DWORD()
    u32.GetWindowThreadProcessId(h, ctypes.byref(pid))
    hp = k32.OpenProcess(0x1000, False, pid.value)
    buf = ctypes.create_unicode_buffer(260)
    n = w.DWORD(260)
    name = buf.value.split("\\")[-1].lower() if hp and k32.QueryFullProcessImageNameW(hp, 0, buf, ctypes.byref(n)) else ""
    if hp: k32.CloseHandle(hp)
    return name


def front(target):
    fg = u32.GetForegroundWindow()
    me = k32.GetCurrentThreadId()
    t = u32.GetWindowThreadProcessId(fg, None)
    attached = t and t != me and u32.AttachThreadInput(me, t, True)
    u32.SetForegroundWindow(w.HWND(target))
    if attached:
        u32.AttachThreadInput(me, t, False)


home = u32.GetForegroundWindow()
print("home:", owner(home))
subprocess.run(["taskkill", "/F", "/PID", sys.argv[1]])
end = time.time() + 12
while time.time() < end:
    fg = u32.GetForegroundWindow()
    name = owner(fg) if fg else ""
    if name in ("steamwebhelper.exe", "p5r.exe"):
        print("front taken by", name, "- handing back")
        front(home)
    elif fg and fg != home:
        home = fg
    time.sleep(0.05)
print("done; front:", owner(u32.GetForegroundWindow()))
