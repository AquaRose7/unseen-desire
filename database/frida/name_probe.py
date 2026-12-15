"""Read the name entry task (+0x14 outer, +0x18 inner, +0x27 box open, +0x24D8 given, +0x26D8 family, +0x28D8 group) and optionally post
WM_CHAR letters to the game window. Usage: python name_probe.py read | char <text> | cr (a typed carriage return: the box's finish) | key <vk> (WM_KEYDOWN + UP)"""
import ctypes, struct, sys, time
from ctypes import wintypes
sys.path.insert(0, r"C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\frida")
import task_dump as td
pid = td.find_pid()
h = td.k32.OpenProcess(td.PROCESS_QUERY_INFORMATION | td.PROCESS_VM_READ, False, pid)
u32 = ctypes.windll.user32

def q(a):
    r = td.rpm(h, a, 8); return struct.unpack("<Q", r)[0] if r and len(r) == 8 else 0

def find_task(name):
    for head, off in td.HEADS:
        node, seen = q(head), set()
        while node and node not in seen and len(seen) < 400:
            seen.add(node)
            np_ = q(node + td.OFF_NAME)
            if np_:
                nb = td.rpm(h, np_, 0x40)
                if nb and td.task_name(nb) == name: return q(node + td.OFF_WORK)
            node = q(node + off)
    return 0

def text(a):
    raw = td.rpm(h, a, 0x40) or b""
    s = raw.decode("utf-16-le", "replace")
    out = "".join(chr(ord(c) - 0xFEE0) if 0xFF01 <= ord(c) <= 0xFF5E else ("" if c in "\u3000\0" else c) for c in s)
    return out

def show():
    w = find_task("name_entry")
    if not w: print("no name_entry task"); return
    b = td.rpm(h, w, 0x30)
    outer, inner = struct.unpack_from("<ii", b, 0x14)
    print(f"outer {outer} inner {inner} past {b[0x24]} box {b[0x27]} group {struct.unpack('<i', td.rpm(h, w + 0x2D1C, 4))[0]} "
          f"given '{text(w + 0x24D8)}' family '{text(w + 0x26D8)}' groupname '{text(w + 0x28D8)}'")

def game_hwnd():
    found = []
    @ctypes.WINFUNCTYPE(ctypes.c_bool, wintypes.HWND, wintypes.LPARAM)
    def cb(hwnd, lp):
        p = wintypes.DWORD(); u32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid and u32.IsWindowVisible(hwnd):
            buf = ctypes.create_unicode_buffer(256); u32.GetClassNameW(hwnd, buf, 256)
            if buf.value != "ConsoleWindowClass": found.append((hwnd, buf.value))
        return True
    u32.EnumWindows(cb, 0)
    return found

mode = sys.argv[1] if len(sys.argv) > 1 else "read"
if mode == "read": show()
elif mode == "windows": print(game_hwnd())
elif mode == "char":
    hw = game_hwnd()[0][0]
    for c in sys.argv[2]:
        u32.PostMessageW(hw, 0x0102, ord(c), 1); time.sleep(0.15)
    time.sleep(0.4); show()
elif mode == "cr":
    hw = game_hwnd()[0][0]
    u32.PostMessageW(hw, 0x0102, 0x0D, 1); time.sleep(0.8); show()
elif mode == "key":
    hw = game_hwnd()[0][0]; vk = int(sys.argv[2], 16)
    u32.PostMessageW(hw, 0x0100, vk, 1); time.sleep(0.05); u32.PostMessageW(hw, 0x0101, vk, 0xC0000001); time.sleep(0.4); show()
