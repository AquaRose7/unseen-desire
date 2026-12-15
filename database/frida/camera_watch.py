#!/usr/bin/env python3
"""The FIELD CAMERA from outside, read-only (RE_FINDINGS §66): the camera keys, snapshots of the camera's work struct and
their float diff - to find the camera's TILT and what changes when the PLAYER turns it (vs the game's own swing).
Path (Native/Field.cs): field task node @ 0x142900BF8 (valid while node+0xB8 == the id @ 0x142900BF0), fieldWork =
node+0x48 -> camera node = *(fieldWork+0x100) -> camWork = *(cameraNode+0x48); mode int @ camWork+0x10.
Usage:
  python camera_watch.py keys [a,b,..]         the keyboard keys of the camera actions (0x1B..0x1F, 0x2D, 0x53, 0x54) or the listed ones
  python camera_watch.py snap <file>           save camWork (0x800 bytes)
  python camera_watch.py diff <a> <b> [min]    floats that changed by more than min (default 0.01), with both values
  python camera_watch.py watch <off,off,...> [seconds]   print those camWork floats every 100 ms
"""
import struct, sys, time
from task_dump import find_pid, rpm, k32

SIZE = 0x800
h = k32.OpenProcess(0x0410, False, find_pid())
q = lambda a: struct.unpack("<Q", rpm(h, a, 8) or b"\0" * 8)[0]


def cam_work():
    node, fid = q(0x142900BF8), q(0x142900BF0)
    if not node or q(node + 0xB8) != fid: return 0
    work = q(node + 0x48)
    cnode = q(work + 0x100) if work else 0
    return q(cnode + 0x48) if cnode else 0


# USB HID usage -> name (the codes the game stores: high word 2, low word = usage); and -> DirectInput scancode
HID = {0x04 + i: chr(ord("A") + i) for i in range(26)}
HID.update({0x1E + i: str((i + 1) % 10) for i in range(10)})
HID.update({0x4F: "Right", 0x50: "Left", 0x51: "Down", 0x52: "Up", 0x2C: "Space", 0x28: "Enter", 0x2B: "Tab", 0x29: "Escape",
            0xE1: "LShift", 0xE0: "LCtrl", 0xE2: "LAlt", 0x4B: "PageUp", 0x4E: "PageDown", 0x4A: "Home", 0x4D: "End"})
DIK = {"Up": 0xC8, "Down": 0xD0, "Left": 0xCB, "Right": 0xCD, "PageUp": 0xC9, "PageDown": 0xD1, "Home": 0xC7, "End": 0xCF,
       "I": 0x17, "J": 0x24, "K": 0x25, "L": 0x26, "Q": 0x10, "E": 0x12, "R": 0x13, "F": 0x21, "U": 0x16, "O": 0x18,
       "Z": 0x2C, "X": 0x2D, "C": 0x2E, "V": 0x2F, "T": 0x14, "G": 0x22, "Y": 0x15, "H": 0x23, "N": 0x31, "M": 0x32}


def keys():
    mgr = q(0x142959770)
    for action in ([int(x, 16) for x in sys.argv[2].split(",")] if len(sys.argv) > 2 else (0x1B, 0x1C, 0x1D, 0x1E, 0x1F, 0x2D, 0x53, 0x54)):
        lst = mgr + 0x1A0 + 0x118 + action * 0x40
        codes, count = q(lst), q(lst + 8)
        names = []
        for i in range(min(count, 6)):
            code = struct.unpack("<I", rpm(h, codes + i * 4, 4))[0]
            n = HID.get(code & 0xFFFF, "usage 0x%X" % (code & 0xFFFF))
            names.append("%s (dik 0x%X)" % (n, DIK[n]) if n in DIK else n)
        print("action 0x%02X: %s" % (action, ", ".join(names) or "-"))


def snap(path):
    w = cam_work()
    if not w: sys.exit("no field camera")
    data = rpm(h, w, SIZE)
    open(path, "wb").write(data)
    print("camWork 0x%X -> %s (mode %d)" % (w, path, struct.unpack("<i", data[0x10:0x14])[0]))


def diff(a, b, minimum):
    A, B = open(a, "rb").read(), open(b, "rb").read()
    for off in range(0, SIZE, 4):
        x, y = struct.unpack("<f", A[off:off + 4])[0], struct.unpack("<f", B[off:off + 4])[0]
        if x != x or y != y or abs(x) > 1e7 or abs(y) > 1e7: continue          # NaN / pointers
        if abs(x - y) > minimum: print("+0x%03X  %12.4f -> %12.4f   (%+.4f)" % (off, x, y, y - x))


def watch(offs, seconds):
    end = time.time() + seconds
    while time.time() < end:
        w = cam_work()
        if w:
            print(time.strftime("%H:%M:%S"), "  ".join("+0x%X %9.3f" % (o, struct.unpack("<f", rpm(h, w + o, 4))[0]) for o in offs), flush=True)
        time.sleep(0.1)


if __name__ == "__main__":
    a = sys.argv[1:]
    if not a or a[0] == "keys": keys()
    elif a[0] == "snap": snap(a[1])
    elif a[0] == "diff": diff(a[1], a[2], float(a[3]) if len(a) > 3 else 0.01)
    elif a[0] == "watch": watch([int(x, 16) for x in a[1].split(",")], float(a[2]) if len(a) > 2 else 5)
