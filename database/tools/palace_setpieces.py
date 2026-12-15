"""THE PALACE SET PIECES (phase 4; Haru, 2026-12-02: "do you think it'll be worth it to write for each palice opject" - agreed: the ~50
set pieces a player stops to look at, from offline renders, not every check). Lists each Palace field's check spots whose Palace check
name (FLDDNGCHECKNAME) is in SETPIECES, one per (field, name id): field, division, id, name, place. --render runs
place_render\\render_palace.py for each field with those spots (four eye-level views each, at the trigger).
Left out on purpose: doors, ducts, lifts, airlocks, stairs, return points (the name says it); switches, panels, card readers, consoles
(a look adds little and could hint at a puzzle); the puzzles' own pieces (the paintings, the murals, the pedestals, the coloured coffins),
which have their own readers; notes and pamphlets (the game shows their text).
Run: python -X utf8 palace_setpieces.py [--render <out dir>]      Runs WITHOUT -I (imports place_object_capture beside it)."""
import glob, os, struct, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import place_object_capture as po

SETPIECES = {
    "Giant Portrait", "Goat Decoration", "Kamoshida Statue", "Gears", "Castle Map",
    "Prison Cell", "Barrel", "Broken Bridge", "Drawbridge", "Dirty Bed", "Wall with Chains",
    "Giant Madarame Statue", "Giant Painting", "Infinite Spring", "Golden Vase", "Painting of Nakanohara", "Painting of Yusuke",
    "Golden Pig", "Mountain of Cash", "Golden Vault Door", "Bank Entrance",
    "Anubis Statue", "Stone Coffin", "Large Door",
    "Hologram", "Outside the Window", "Inside the Factory",
    "Slot Machine", "Giant Slot Machine", "Present Box", "Dice Game", "Counter",
    "Shido Statue", "Restaurant Sign", "VIP Guest Room",
    "Decorated Railing", "Depths",
    "Old TV", "Mysterious Enclosure", "Reception",
}


def spots():
    dng = po.names(os.path.join(po.GAME, "EN", "FIELD", "FTD", "FLDDNGCHECKNAME.FTD"))
    out = {}
    for htb in sorted(glob.glob(os.path.join(po.GAME, "BASE", "FIELD", "HIT", "F1*.HTB"))):
        stem = os.path.basename(htb)[:-4]
        major = int(stem[1:4])
        if not 150 <= major < 190: continue
        fbn = os.path.join(po.GAME, "BASE", "FIELD", "DATA", stem + ".FBN")
        if not os.path.exists(fbn): continue
        seen = set()
        for t, h in zip(po.entries(open(fbn, "rb").read(), 1, 0x64), po.entries(open(htb, "rb").read(), 5, 0x3C)):
            sub, tid = h[0x1E], struct.unpack_from("<h", h, 0x1A)[0]
            if sub in (9, 10, 11) or not (0 < tid < len(dng)) or dng[tid] not in SETPIECES or tid in seen: continue
            seen.add(tid)
            x, y, z = struct.unpack_from(">fff", t, 8)
            out.setdefault(stem[:8], []).append((int(stem[9:11]), tid, dng[tid], (int(x), int(y), int(z))))
    return out


def main():
    allspots = spots()
    total = 0
    for field, l in allspots.items():
        total += len(l)
        print(field, "; ".join(f"{n} #{i} div {d} at {p}" for d, i, n, p in l))
    print(total, "set pieces in", len(allspots), "fields")
    if "--render" in sys.argv:
        out = sys.argv[sys.argv.index("--render") + 1]
        for field, l in allspots.items():
            arg = ";".join(f"{x},{y},{z}" for _, _, _, (x, y, z) in l)
            print("render", field, flush=True)
            subprocess.run([sys.executable, "-X", "utf8", os.path.join(HERE, "place_render", "render_palace.py"), field, out, "--spots", arg])


if __name__ == "__main__":
    main()
