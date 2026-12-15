"""THE OBJECT PICTURES (plan 2026-12-02-object-descriptions.md, Task 3). Through the background server (a test game: nothing saved), for
each real-world area: its check spots whose name is in SCOPE (the things a player looks at: FBN block 1 triggers + HTB block 5 hits, the
check table's names), one spot per name id; the F9 `goto` the spot, the tester's `state` line read back (prompt=KIND:ID - the game's
prompt for that thing is up: the proof Joker stands at it), four camera turns with a screenshot each, into
database\\screenshots\\objects\\<MMM_NNN>#<ID>_<yaw>.png and objects.txt (area, division, id, name, place, the prompt seen).
The presses are place_light_capture's: by the screen the mod reports, never blind.

Run: python place_object_capture.py [MMM_NNN ...]     (no areas = every real-world area with an object in scope)
     python place_object_capture.py --list            (what would be captured, nothing pressed)
Runs WITHOUT -I (imports place_light_capture beside it)."""
import glob, os, struct, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import place_light_capture as c

ROOT = c.ROOT
GAME = c.GAME
OUT = os.path.join(ROOT, "database", "screenshots", "objects")
# the things a player LOOKS at (the ledger's scope ruling): not room doors, shop fronts (Task 6) or action prompts
SCOPE = {
    "Vending Machine", "Sign", "Bulletin Board", "Ticket Machine", "Ad Stand", "Arcade Machine", "Books", "Equipment", "ID Photo Booth",
    "Pamphlet Stand", "Poster", "Area Map", "Bean Shelf", "Blackboard", "Booth Seat", "Buchiko Statue", "Calligraphy", "Capsule Machine",
    "Cardboard Box", "Cat Bed", "Change Machine", "Coffee Siphon", "Convenience Store Bag", "Crane Game", "Curry Pot", "Dirty Locker",
    "Dirty Sign", "Display", "Dryer", "Fancy Chair", "Fancy Couch", "Fare Adjustment Machine", "Flowerbed", "Fridge", "Graffiti on Wall",
    "Heater", "Houseplant", "Instruments", "Junk-littered Floor", "Kitchen", "Laundry Basket", "Locker", "Merchandise Shelf", "Messy Table",
    "Military Vending Machine", "Nameplate", "Organ", "Painted Car", "Part-Time Job Magazine", "Pay Phone", "Photo Shelf", "Postbox",
    "Reading Table", "Roadside Items", "Shelf", "Sofa", "Sports Bag", "Stacked Items", "Table", "Terrarium", "Trophy Shelf", "TV",
    "Washing Machine", "Work Desk", "Worn Cookware", "Smoking Area", "Study Corner", "View Gallery", "View Sign", "Storage", "Sayuri",
}
# --fronts (Task 6, the shop fronts): every other check-table name - shops, restaurants, bars, a shop you enter (sub-type 12) - but these,
# whose name says what they are: the school's room doors, bathrooms, gates and ways on, and the action prompts
NOT_FRONTS = {
    "AV Prep Room", "Administration Office", "Alleyway", "Art Room", "Biology Room", "Boys' Bathroom", "Girls' Bathroom", "Broadcast Room",
    "Cafeteria", "Calligraphy Classroom", "Check Awards", "Chemistry Room", "Computer Room", "Emergency Exit", "Faculty Office",
    "Go Inside Ticket Gate", "Go Outside Ticket Gate", "Gymnasium", "Hideout", "Home Economics Room", "Inogami Line Corridor", "Library",
    "Music Room", "Nurse's Office", "PE Faculty Office", "Physics Room", "Play Tycoon", "Principal's Office", "Restroom", "Ride Train",
    "Science Prep Room", "Sewing Room", "Start Music Player", "Start Palace Maker", "Storage Room", "Storage Room 1", "Storage Room 2",
    "Student Council Room", "Student Guidance Room", "Study Hall", "Ticket Gate", "Watch Movie", "Commuter Pass Office", "Registry Desk",
    "Reception Desk",
}
FRONTS = "--fronts" in sys.argv


def wanted(name, sub):
    if FRONTS: return name not in SCOPE and name not in NOT_FRONTS
    return name in SCOPE and sub != 12


def names(path):
    d = open(path, "rb").read()
    n = struct.unpack_from(">H", d, 0x0E)[0]
    out = []
    for i in range(n):
        off = struct.unpack_from(">i", d, 0x10 + i * 4)[0]
        if off <= 0 or off + 4 > len(d): out.append(""); continue
        ln = min(d[off], len(d) - off - 4)
        out.append(d[off + 4: off + 4 + ln].split(b"\0")[0].decode("latin-1").strip())
    return out


def entries(data, btype, esize):
    o = 0
    while o + 16 <= len(data):
        typ, _, size, lo = struct.unpack_from(">iiii", data, o)
        if size < 16 or o + size > len(data): break
        if typ == btype and lo != 0:
            cnt = struct.unpack_from(">i", data, o + 16)[0]
            return [data[o + 32 + i * esize: o + 32 + (i + 1) * esize] for i in range(cnt) if o + 32 + (i + 1) * esize <= o + size]
        o += size
    return []


def spots():
    """{(area, div): [(id, name, (x, y, z))]} - one spot per name id, the check table's names in SCOPE."""
    chk = names(os.path.join(GAME, "EN", "FIELD", "FTD", "FLDCHECKNAME.FTD"))
    out = {}
    for htb in sorted(glob.glob(os.path.join(GAME, "BASE", "FIELD", "HIT", "F0*.HTB"))):
        stem = os.path.basename(htb)[:-4]
        major, minor, div = int(stem[1:4]), int(stem[5:8]), int(stem[9:11])
        if major > 22 or f"{major:03d}_{minor:03d}" in c.MINIGAMES: continue
        fbn = os.path.join(GAME, "BASE", "FIELD", "DATA", stem + ".FBN")
        if not os.path.exists(fbn): continue
        trig, hits = entries(open(fbn, "rb").read(), 1, 0x64), entries(open(htb, "rb").read(), 5, 0x3C)
        seen = set()
        for t, h in zip(trig, hits):
            sub, tid = h[0x1E], struct.unpack_from("<h", h, 0x1A)[0]
            if sub in (9, 10, 11) or not (0 < tid < len(chk)) or not chk[tid] or not wanted(chk[tid], sub) or tid in seen: continue
            seen.add(tid)
            x, y, z = struct.unpack_from(">fff", t, 8)
            out.setdefault((f"{major:03d}_{minor:03d}", div), []).append((tid, chk[tid], (int(x), int(y), int(z))))
    return out


PROBE = "--probe" in sys.argv
ONLY = next((set(a.split("=", 1)[1].split(",")) for a in sys.argv if a.startswith("--only=")), None)


def probe(x, y, z, tid):
    """--probe: a trigger's centre is often a step off the zone the game tests, and many prompts want a FACING (RE §112): at the centre
    eight facings (F9 `face`), then points 80 / 160 cm around it facing the centre, until the state line shows this thing's prompt;
    returns that prompt, None when none came up."""
    import math
    def seen():
        return (c.state() or {}).get("prompt", "").endswith(f":{tid}")
    if c.when_free(f"goto {x} {y} {z}", 1800) is None: return None
    for deg in range(0, 360, 45):
        c.f9([f"face {deg}"], 900)
        if seen(): return f"?:{tid}"
    for r in (80, 160):
        for k in range(8):
            a = k * math.pi / 4
            px, pz = int(x + r * math.cos(a)), int(z + r * math.sin(a))
            if c.when_free(f"goto {px} {y} {pz}", 1500) is None: return None
            c.f9([f"face {int(math.degrees(math.atan2(x - px, z - pz)))}"], 900)
            if seen(): return f"?:{tid}"
    return None


def palace_spots():
    """--palace: the set pieces (palace_setpieces.SETPIECES), in the same shape as spots()."""
    import palace_setpieces as ps
    out = {}
    for field, l in ps.spots().items():
        for div, tid, name, p in l:
            out.setdefault((f"{field[1:4]}_{field[5:8]}", div), []).append((tid, name, p))
    return out


def main():
    allspots = palace_spots() if "--palace" in sys.argv else spots()
    if "--list" in sys.argv:
        for (area, div), l in allspots.items():
            print(area, div, ", ".join(f"{n} #{i}" for i, n, _ in l))
        print(sum(len(l) for l in allspots.values()), "objects in", len(allspots), "area divisions")
        return
    want = {a for a in sys.argv[1:] if not a.startswith('--')}
    os.makedirs(OUT, exist_ok=True)
    test_file = os.path.join(c.MOD, "battle_test.txt")
    kept = open(test_file, "rb").read() if os.path.exists(test_file) else None
    log = open(os.path.join(OUT, "objects.txt"), "a", encoding="utf-8")
    try:
        for (area, div), objs in allspots.items():
            if want and area not in want: continue
            if ONLY is not None and not any(f"{area}#{t}" in ONLY for t, _, _ in objs): continue
            major, minor = int(area[:3]), int(area[4:7])
            ent = c.entrance(major, minor)
            if ent is None: continue
            entrance_id = c.ENTRANCES.get(area, ent[0]) if ent[1] == div else None
            if entrance_id is None:   # another division: its own first entrance
                fbn = os.path.join(GAME, "BASE", "FIELD", "DATA", f"F{major:03d}_{minor:03d}_{div:02d}.FBN")
                ents = entries(open(fbn, "rb").read(), 4, 0x24)
                if not ents: continue
                entrance_id = struct.unpack_from(">h", ents[0], 0x20)[0]
            said = c.when_free(f"field {major} {minor} {entrance_id} {div}", 14000)
            if said is None or any("Test stopped" in s for s in said):
                print(f"{area}_{div}: refused, run stopped"); log.write(f"{area}\t{div}\trefused, run stopped\n"); break
            if not c.settle_free():
                print(f"{area}_{div}: held on arrival, skipped"); log.write(f"{area}\t{div}\theld\n"); continue
            for tid, name, (x, y, z) in objs:
                if ONLY is not None and f"{area}#{tid}" not in ONLY: continue
                if c.when_free(f"goto {x} {y} {z}", 2500) is None:
                    print(f"{area}_{div} {name}: never free"); log.write(f"{area}\t{div}\t{tid}\t{name}\tnever free\n"); continue
                s = c.state() or {}
                prompt = s.get("prompt", "?")
                if PROBE and not prompt.endswith(f":{tid}"):
                    prompt = probe(x, y, z, tid) or prompt
                for yaw in (0, 90, 180, 270):
                    c.f9([f"camera {yaw}"], 1800)
                    label = f"obj_{area}_{tid}_{yaw}"
                    subprocess.run([sys.executable, os.path.join(ROOT, "database", "frida", "screenshot.py"), label], capture_output=True, text=True)
                    shots = sorted(glob.glob(os.path.join(ROOT, "database", "screenshots", f"*_{label}.png")))
                    if shots: os.replace(shots[-1], os.path.join(OUT, f"{area}#{tid}_{yaw}.png"))
                ok = prompt.endswith(f":{tid}")
                print(f"{area}_{div} {name} #{tid}: prompt {prompt}{'' if ok else ' (NOT this thing)'}")
                log.write(f"{area}\t{div}\t{tid}\t{name}\t({x}, {y}, {z})\tprompt {prompt}{'' if ok else ' MISSING'}\n"); log.flush()
    finally:
        log.close()
        if kept is not None: open(test_file, "wb").write(kept)


if __name__ == "__main__":
    main()
