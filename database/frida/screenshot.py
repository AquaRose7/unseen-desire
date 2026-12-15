#!/usr/bin/env python3
"""Capture the P5R window to a PNG so Claude can SEE the screen directly.

Ported from the P4G project's zone_capture.py (Haru's "you look at it yourself"
workflow) — it removes the send-me-a-screenshot round trip entirely.

⚠ The important part is PrintWindow(PW_RENDERFULLCONTENT): it captures the
DWM-composited surface, so it works while the game sits BEHIND the chat window.
That matters doubly here because P5R FREEZES when unfocused — this reads the last
presented frame without needing the game focused or ticking.

Usage:  python screenshot.py [label]
Output: database/screenshots/<n>_<label>.png
"""
import ctypes, os, struct, subprocess, sys
from ctypes import wintypes

u32 = ctypes.windll.user32
gdi = ctypes.windll.gdi32

OUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "screenshots")


def find_pid():
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq P5R.exe", "/FO", "CSV"])
    for line in out.splitlines()[1:]:
        parts = line.split(b'","')
        if len(parts) > 1 and b"P5R" in parts[0]:
            return int(parts[1].strip(b'"'))
    return None


def find_game_window(pid):
    """Largest visible top-level window owned by the game."""
    best = [None, 0]
    Proc = ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)

    def cb(hwnd, _):
        owner = wintypes.DWORD()
        u32.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
        if owner.value != pid or not u32.IsWindowVisible(hwnd):
            return True
        cls = ctypes.create_unicode_buffer(64)
        u32.GetClassNameW(hwnd, cls, 64)
        if cls.value == "ConsoleWindowClass":    # the loader's console belongs to the game too (and can be the larger one)
            return True
        r = wintypes.RECT()
        u32.GetWindowRect(hwnd, ctypes.byref(r))
        area = max(0, r.right - r.left) * max(0, r.bottom - r.top)
        if area > best[1]:
            best[0], best[1] = hwnd, area
        return True

    u32.EnumWindows(Proc(cb), 0)
    return best[0]


def capture(hwnd, path):
    img, why = grab(hwnd)
    if img is None:
        return False, why
    os.makedirs(OUT_DIR, exist_ok=True)
    img.save(path)
    # an all-black frame means the game stopped presenting
    return img.convert("L").getextrema()[1] > 8, why


def grab(hwnd):
    """The window's picture as a PIL image, nothing written (scene_capture.py --at keeps its pictures in memory until the
    scene ends: a save takes longer than the moment it shoots). (None, why) when PrintWindow fails."""
    from PIL import Image
    r = wintypes.RECT()
    try:                                    # real visible rect, no invisible borders
        ctypes.windll.dwmapi.DwmGetWindowAttribute(
            hwnd, 9, ctypes.byref(r), ctypes.sizeof(r))
    except Exception:
        pass
    if r.right - r.left <= 0:
        u32.GetWindowRect(hwnd, ctypes.byref(r))
    w, h = r.right - r.left, r.bottom - r.top
    if w <= 0 or h <= 0:
        return None, "window has no size"

    hdc_win = u32.GetWindowDC(hwnd)
    hdc_mem = gdi.CreateCompatibleDC(hdc_win)
    hbmp = gdi.CreateCompatibleBitmap(hdc_win, w, h)
    gdi.SelectObject(hdc_mem, hbmp)
    ok = u32.PrintWindow(hwnd, hdc_mem, 2)          # PW_RENDERFULLCONTENT

    bmi = struct.pack("<LllHHLLllLL", 40, w, -h, 1, 32, 0, 0, 0, 0, 0, 0)
    buf = ctypes.create_string_buffer(w * h * 4)
    got = gdi.GetDIBits(hdc_mem, hbmp, 0, h, buf, ctypes.c_char_p(bmi), 0)

    gdi.DeleteObject(hbmp)
    gdi.DeleteDC(hdc_mem)
    u32.ReleaseDC(hwnd, hdc_win)

    if not ok or got != h:
        return None, "PrintWindow failed"
    return Image.frombuffer("RGB", (w, h), buf.raw, "raw", "BGRX", 0, 1).copy(), "%dx%d" % (w, h)


def main():
    label = sys.argv[1] if len(sys.argv) > 1 else "shot"
    pid = find_pid()
    if not pid:
        sys.exit("P5R.exe is not running")
    hwnd = find_game_window(pid)
    if not hwnd:
        sys.exit("no visible P5R window found")

    os.makedirs(OUT_DIR, exist_ok=True)
    n = len([f for f in os.listdir(OUT_DIR) if f.endswith(".png")]) + 1
    path = os.path.abspath(os.path.join(OUT_DIR, "%03d_%s.png" % (n, label)))
    good, info = capture(hwnd, path)
    print("%s  (%s)%s" % (path, info, "" if good else "   ⚠ frame looks BLACK"))


if __name__ == "__main__":
    main()
