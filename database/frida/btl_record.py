#!/usr/bin/env python3
"""BATTLE RECORDER for one of Haru's play sessions — read-only RPM from outside the game, no mod change.

Waits for P5R, then logs with WALL-CLOCK times (to line up with the mod's own [Say] log lines):
  * every task created / destroyed (the victory / result / Hold Up screens show up here) + a dump of a
    new task's work;
  * in a battle (task `battle` = the btl::Package, BATTLE_PLAN §3c):
    - the PHASE object's class at Package + 0x60 (Fight, Victory, HoldUpTransition, …);
    - whose turn (Gui + 0x10 CommandPanel → + 0x28 Participate → datUnit id);
    - the current target list (CommandPanel + 0x58 → + 0x7D8), taken when two polls agree;
    - every PC-port list in the battle task's MouseWork (rows / cursor);
    - every element of the Gui's list (Gui + 0x28): its class; SkillName skill id + name; MessageUI text;
      Damage amount / target / attacker + a full dump at first sight and the bytes that changed by the
      time it disappears (the weak / critical / miss flags are somewhere in there);
    - each unit's datUnit bytes 0..0x80 (HP / SP / ailments + any other byte), and small-integer changes
      in its Participate / Unit objects (the knocked-down flag is expected there), each offset logged at
      most a few times; units that LEAVE the list; each enemy's discovered-affinity bits when they change.
  * screenshots (JPEG) on events, at most one per 1.2 s, plus one every 3 s in a battle and after it.
Output: database\\screenshots\\battle2\\record.txt + NNNN_<ms>_<why>.jpg.  Stop: Ctrl+C, or create STOP there.
"""
import os
import queue
import struct
import sys
import threading
import time

import screenshot as shot
from btl_map import heapish, load_vtables
from task_dump import HEADS, OFF_NAME, OFF_WORK, find_pid, k32, rpm, task_name

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "screenshots", "battle3")
os.makedirs(OUT, exist_ok=True)
LOG = open(os.path.join(OUT, "record.txt"), "a", encoding="utf-8", buffering=1)
VT = load_vtables()
CLS = {v: k for k, v in VT.items()}
PACKAGE, GUI, CMDPANEL = CLS["Package@btl@@"], CLS["Gui@btl@@"], CLS["CommandPanel@btl@@"]
LIST_VTABLE = 0x14199D560
PARTY = {1: "Joker", 2: "Skull", 3: "Mona", 4: "Panther", 5: "Fox", 6: "Queen", 7: "Oracle", 8: "Noir", 9: "Crow", 10: "Violet"}
ELEM = "Phys Gun Fire Ice Elec Wind Psy Nuke Bless Curse Almighty".split()
BORING = ("Swordtrack", "ParentSwordtrack", "field", "fld", "bg ", "draw", "Resource")
T0 = time.time()


def stamp():
    t = time.time()
    return time.strftime("%H:%M:%S", time.localtime(t)) + ".%03d" % int((t % 1) * 1000)


def log(msg):
    LOG.write(f"{stamp()}  {msg}\n")


class Game:
    def __init__(self):
        self.h = None
        self.pid = None

    def attach(self):
        pid = find_pid()
        if not pid:
            return False
        if pid != self.pid:
            self.h = k32.OpenProcess(0x0410, False, pid)
            self.pid = pid
            log(f"=== attached to P5R pid {pid}")
        return True

    def raw(self, a, n):
        return rpm(self.h, a, n) if a else None

    def q(self, a):
        b = self.raw(a, 8)
        return struct.unpack("<Q", b)[0] if b and len(b) == 8 else 0

    def u32(self, a):
        b = self.raw(a, 4)
        return struct.unpack("<I", b)[0] if b and len(b) == 4 else None

    def cstr(self, a, n=0x100):
        b = self.raw(a, n)
        return b.split(b"\0")[0].decode("latin-1") if b else None

    def name(self, off_ptr, str_ptr, idx):
        o, s = self.q(off_ptr), self.q(str_ptr)
        if not o or not s:
            return None
        b = self.raw(o + idx * 2, 2)
        if not b:
            return None
        return self.cstr(s + struct.unpack("<H", b)[0], 0x40)

    def tasks(self):
        out = {}
        for head, off_next in HEADS:
            node = self.q(head)
            seen = set()
            while node and node not in seen and len(seen) < 500:
                seen.add(node)
                b = self.raw(node, 0x90)
                if not b or len(b) < 0x90:
                    break
                np_ = struct.unpack_from("<Q", b, OFF_NAME)[0]
                nm = task_name(self.raw(np_, 0x40) or b"") if np_ else ""
                out[node] = (nm, struct.unpack_from("<Q", b, 0x30)[0], struct.unpack_from("<Q", b, OFF_WORK)[0],
                             struct.unpack_from("<Q", b, 0x50)[0])
                node = struct.unpack_from("<Q", b, off_next)[0]
        return out


def hexdump(b, base=0):
    lines = []
    for k in range(0, len(b), 0x20):
        row = b[k:k + 0x20]
        lines.append(f"      +{base + k:#05x} " + " ".join("%08X" % struct.unpack_from("<I", row, j)[0]
                                                        for j in range(0, len(row) - 3, 4)))
    return "\n".join(lines)


shots = queue.Queue()


def shooter():
    last = 0.0
    while True:
        why = shots.get()
        if why is None:
            return
        if time.time() - last < 1.2:
            continue
        pid = find_pid()
        hwnd = shot.find_game_window(pid) if pid else None
        if not hwnd:
            continue
        n = len([f for f in os.listdir(OUT) if f.endswith(".jpg")]) + 1
        path = os.path.join(OUT, "%04d_%d_%s.jpg" % (n, int((time.time() - T0) * 1000), why))
        try:
            shot.capture(hwnd, path)
            last = time.time()
            log(f"shot {os.path.basename(path)}")
        except Exception as e:  # never let a screenshot stop the recorder
            log(f"shot failed: {e}")


def main():
    g = Game()
    threading.Thread(target=shooter, daemon=True).start()
    log("=== recorder started")
    prev_tasks = {}
    pkg = 0
    battle_node = 0
    last_task_walk = 0.0
    last_periodic = 0.0
    after_battle_until = 0.0
    st = {}
    while not os.path.exists(os.path.join(OUT, "STOP")):
        if not g.pid or g.u32(0x140000000) is None:
            g.pid = None
            if not g.attach():
                time.sleep(2)
                continue
        now = time.time()
        # ---- task timeline (every 250 ms) ----
        if now - last_task_walk > 0.25:
            last_task_walk = now
            cur = g.tasks()
            for node, (nm, fn, work, mw) in cur.items():
                if node not in prev_tasks or prev_tasks[node][0] != nm:
                    if not nm.startswith(BORING):
                        log(f"+ task '{nm}' fn={fn:#x} work={work:#x} mouse={mw:#x}")
                        if heapish(work) and nm not in ("battle",):
                            b = g.raw(work, 0x100)
                            if b:
                                LOG.write(hexdump(b) + "\n")
                        if prev_tasks:
                            shots.put(f"task_{nm.replace(' ', '_')[:20]}")
            for node, (nm, *_rest) in prev_tasks.items():
                if (node not in cur or cur[node][0] != nm) and not nm.startswith(BORING):
                    log(f"- task '{nm}'")
            prev_tasks = cur
            bn = [n for n, v in cur.items() if v[0] == "battle"]
            new_node = bn[0] if bn else 0
            if new_node != battle_node:
                if new_node:
                    log(f"=== BATTLE START node {new_node:#x} package {cur[new_node][2]:#x}")
                    st = {"units": {}, "els": {}, "flags": {}, "turn": None, "target": None, "tcand": None,
                          "lists": {}, "phase": None, "disc": {}}
                else:
                    log("=== BATTLE END")
                    after_battle_until = now + 90
                battle_node = new_node
            pkg = cur[battle_node][2] if battle_node else 0
            mouse = cur[battle_node][3] if battle_node else 0
        # ---- periodic screenshots ----
        if (battle_node or now < after_battle_until) and now - last_periodic > 3:
            last_periodic = now
            shots.put("periodic")
        if not battle_node or g.q(pkg) != PACKAGE:
            time.sleep(0.04)
            continue
        # ---- phase ----
        ph = VT.get(g.q(g.q(pkg + 0x60)), "?")
        if ph != st["phase"]:
            log(f"PHASE {st['phase']} -> {ph}")
            st["phase"] = ph
            shots.put("phase_" + ph.split("@")[0])
        gui = g.q(pkg + 0x330)
        if g.q(gui) != GUI:
            time.sleep(0.04)
            continue
        # ---- whose turn + target ----
        cp = g.q(gui + 0x10)
        turn = None
        if cp and g.q(cp) == CMDPANEL:
            dat = g.q(g.q(g.q(cp + 0x28) + 0x30) + 0x10)
            turn = g.u32(dat + 8)
        if turn != st["turn"]:
            log(f"TURN {PARTY.get(turn, turn)}" if turn else "TURN none (no command panel)")
            st["turn"] = turn
            if turn:
                shots.put(f"turn_{PARTY.get(turn, turn)}")
        tgt = None
        if cp and g.q(cp) == CMDPANEL:
            auth = g.q(cp + 0x58)
            node, out = g.q(auth + 0x7E0), []
            while node and len(out) < 8:
                d = g.q(g.q(g.q(node + 0x28) + 0x30) + 0x10)
                uid = g.u32(d + 8)
                out.append(PARTY.get(uid, uid) if 0x142000000 < d < 0x143000000 else
                           (g.name(0x1428E7A68, 0x1428E7A70, uid) or uid) if uid is not None else "?")
                node = g.q(node)
            tgt = (g.u32(auth + 0x7F0), tuple(out))
        if tgt == st["tcand"] and tgt != st["target"]:
            log(f"TARGET {tgt}")
            st["target"] = tgt
        st["tcand"] = tgt
        # ---- MouseWork lists ----
        mwork = g.q(battle_node + 0x50) if battle_node else 0
        if mwork:
            for off in range(0, 0x100, 8):
                el = g.q(mwork + off)
                if el and heapish(el) and g.q(el) == LIST_VTABLE:
                    v = (g.u32(el + 0x20), g.u32(el + 0x5C))
                    if st["lists"].get(off) != v:
                        log(f"LIST slot {off:#x} rows {v[0]} cursor {v[1]}")
                        st["lists"][off] = v
        # ---- Gui elements ----
        lst = g.q(gui + 0x28)
        node, alive = g.q(lst), set()
        while node and len(alive) < 64:
            el = g.q(node + 0x10)
            node = g.q(node + 0x30)          # node + 0x30 = next (the ctor's own walk, FUN_140A46AB0)
            vt = g.q(el)
            if not el or vt not in VT:       # a node freed under us: skip, never log junk
                continue
            key = (el, vt)
            alive.add(key)
            if key not in st["els"]:
                cls = VT.get(vt, f"{vt:#x}")
                kind = g.u32(el + 8)
                extra = ""
                if cls.startswith("SkillName"):
                    sid = g.u32(el + 0x2C)
                    extra = f"kind {g.u32(el + 0x28)} skill {sid} '{g.name(0x1428E7A40, 0x1428E7A48, sid) if sid is not None and sid < 1000 else '?'}'"
                elif cls.startswith("MessageUI"):
                    extra = f"text '{g.cstr(g.q(el + 0x20))}' dur {g.u32(el + 0x28)}"
                elif cls.startswith("Damage"):
                    def who(unit):
                        d = g.q(unit + 0x10)
                        uid = g.u32(d + 8)
                        if uid is None:
                            return "?"
                        return PARTY.get(uid, uid) if 0x142000000 < d < 0x143000000 else (g.name(0x1428E7A68, 0x1428E7A70, uid) or uid)
                    extra = f"amount {g.u32(el + 0x24)} target {who(g.q(el + 0x78))} attacker {who(g.q(el + 0x98))}"
                log(f"ELEMENT + {cls} kind {kind} @{el:#x} {extra}")
                b = g.raw(el, 0x280) or b""
                if not cls.startswith(("guiHPGauge",)):
                    LOG.write(hexdump(b) + "\n")
                st["els"][key] = b
                shots.put(cls.split("@")[0])
            else:
                st["els"][key + ("last",)] = g.raw(el, 0x280) or b""
        for key in [k for k in st["els"] if len(k) == 2 and k not in alive]:
            first = st["els"].pop(key)
            last = st["els"].pop(key + ("last",), None)
            cls = VT.get(key[1], f"{key[1]:#x}")
            diff = ""
            if last and cls.startswith("Damage"):
                ch = [f"+{o:#x}:{first[o]:02X}->{last[o]:02X}" for o in range(min(len(first), len(last))) if first[o] != last[o]]
                diff = " changed " + " ".join(ch[:60])
            log(f"ELEMENT - {cls} @{key[0]:#x}{diff}")
        # ---- units ----
        seen_units = set()
        entry = g.q(pkg + 0x150)
        while entry and len(seen_units) < 16:
            part = g.q(entry + 0x28)
            unit = g.q(part + 0x30)
            dat = g.q(unit + 0x10)
            entry = g.q(entry)
            b = g.raw(dat, 0x80)
            if not b:
                continue
            uid = struct.unpack_from("<I", b, 8)[0]
            party = 0x142000000 < dat < 0x143000000
            label = PARTY.get(uid, uid) if party else f"{g.name(0x1428E7A68, 0x1428E7A70, uid)}#{part & 0xFFFF:04X}"
            seen_units.add(part)
            objs = {"dat": b, "part": g.raw(part, 0x300) or b"", "unit": g.raw(unit, 0x600) or b""}
            old = st["units"].get(part)
            if old is None:
                hp, sp, ail = struct.unpack_from("<III", b, 0xC)
                log(f"UNIT {label} HP {hp} SP {sp} ail {ail:08X} part {part:#x} unit {unit:#x} dat {dat:#x}")
            else:
                ob = old["objs"]
                for o in range(0, min(len(ob["dat"]), len(b)), 4):
                    x, y = struct.unpack_from("<I", ob["dat"], o)[0], struct.unpack_from("<I", b, o)[0]
                    if x != y:
                        nm = {0xC: "HP", 0x10: "SP", 0x14: "ail"}.get(o, f"dat+{o:#x}")
                        k = (part, "dat", o)
                        st["flags"][k] = st["flags"].get(k, 0) + 1
                        if o in (0xC, 0x10) or st["flags"][k] <= 12:
                            log(f"{label} {nm} {x} -> {y}" if o in (0xC, 0x10) else f"{label} {nm} {x:08X} -> {y:08X}")
                for which in ("part", "unit"):
                    xb, yb = ob[which], objs[which]
                    for o in range(0, min(len(xb), len(yb)) - 3, 4):
                        x, y = struct.unpack_from("<I", xb, o)[0], struct.unpack_from("<I", yb, o)[0]
                        if x != y and x < 0x10000 and y < 0x10000:
                            k = (part, which, o)
                            st["flags"][k] = st["flags"].get(k, 0) + 1
                            if st["flags"][k] <= 6:
                                log(f"{label} {which}+{o:#x} {x} -> {y}")
            st["units"][part] = {"label": label, "objs": objs}
            if not party:
                disc = g.raw(0x14285B540 + (uid * 11 >> 3), 3)
                if disc:
                    v = int.from_bytes(disc, "little") >> ((uid * 11) & 7)
                    known = tuple(ELEM[k] for k in range(11) if v >> k & 1)
                    if st["disc"].get(uid) != known:
                        log(f"DISCOVERED {label}: {', '.join(known) or 'none'}")
                        st["disc"][uid] = known
        for part in [p for p in st["units"] if p not in seen_units]:
            log(f"UNIT GONE {st['units'].pop(part)['label']}")
        time.sleep(0.04)
    log("=== recorder stopped")
    shots.put(None)


if __name__ == "__main__":
    import traceback
    while not os.path.exists(os.path.join(OUT, "STOP")):
        try:
            main()
        except KeyboardInterrupt:
            log("=== recorder stopped (Ctrl+C)")
            break
        except Exception:   # a bug must not end Haru's recording: log it and start over
            log("!!! recorder error, restarting:\n" + traceback.format_exc())
            time.sleep(1)
