#!/usr/bin/env python3
"""HOLD keyboard keys by SCANCODE, several at once (DirectInput ignores scancode 0) — for what PadDriver cannot do in one
step: the Third Eye held WHILE walking. ⚠ The pad's LT plus keyboard keys did NOT move Joker (2026-09-28); keyboard Ctrl +
WASD together did. The game must be in front (PadDriver.exe front first).

    python keyhold.py <steps>      a step = down:<scan> | up:<scan> | wait:<ms>
    e.g. python keyhold.py down:1D wait:1200 down:20 down:11 wait:6000 up:11 up:20 wait:1500 up:1D
         (Third Eye on, walk right + forward 6 s, stop, Third Eye off)

Scancodes: LCtrl 0x1D (Third Eye), W 0x11, A 0x1E, S 0x1F, D 0x20."""
import ctypes, sys, time
from ctypes import wintypes

user32 = ctypes.windll.user32
ULONG_PTR = ctypes.c_size_t


class KEYBDINPUT(ctypes.Structure):
    _fields_ = [("wVk", wintypes.WORD), ("wScan", wintypes.WORD), ("dwFlags", wintypes.DWORD), ("time", wintypes.DWORD),
                ("dwExtraInfo", ULONG_PTR)]


class MOUSEINPUT(ctypes.Structure):
    _fields_ = [("dx", wintypes.LONG), ("dy", wintypes.LONG), ("mouseData", wintypes.DWORD), ("dwFlags", wintypes.DWORD),
                ("time", wintypes.DWORD), ("dwExtraInfo", ULONG_PTR)]


class _U(ctypes.Union):
    _fields_ = [("ki", KEYBDINPUT), ("mi", MOUSEINPUT)]


class INPUT(ctypes.Structure):
    _fields_ = [("type", wintypes.DWORD), ("u", _U)]


SCANCODE, KEYUP = 0x0008, 0x0002


def send(scan, up):
    i = INPUT(type=1)
    i.u.ki = KEYBDINPUT(0, scan, SCANCODE | (KEYUP if up else 0), 0, 0)
    user32.SendInput(1, ctypes.byref(i), ctypes.sizeof(INPUT))


buf = ctypes.create_unicode_buffer(256)
user32.GetWindowTextW(user32.GetForegroundWindow(), buf, 256)
print("foreground:", buf.value)   # must be "Persona 5 Royal", not the game's console window
for step in sys.argv[1:]:
    k, v = step.split(":")
    if k == "wait": time.sleep(int(v) / 1000)
    else: send(int(v, 16), k == "up")
print("done")
