#!/usr/bin/env python3
"""THE MENU ART INSIDE ARCHIVES (2026-12-06, the looks' art pass): every .SPD packed in a .PAK (Atlus PAK: v1 = 252-byte names,
v2 / v3 = 32-byte names; sizes little- or big-endian), written out as its own .SPD for spd_extract.py.

  python pak_spd_scan.py <folder> [<folder> ...] --out <folder>   (default database/screenshots/spd_pak)

Nested PAKs are opened too (a BIN that is a PAK as well). Prints each sheet found: <pak path> :: <name inside>.
"""
import os, re, struct, sys


def entries(d):
    """A PAK's (name, bytes) by whichever layout parses to the end; [] when none does."""
    for name_len, count_first in ((252, False), (32, True), (24, True)):
        for endian in ("<", ">"):
            out, pos = [], 0
            try:
                if count_first:
                    n = struct.unpack_from(endian + "I", d, 0)[0]
                    if not 0 < n < 5000:
                        continue
                    pos = 4
                    for _ in range(n):
                        name = d[pos:pos + name_len].split(b"\0")[0]
                        size = struct.unpack_from(endian + "I", d, pos + name_len)[0]
                        pos += name_len + 4
                        if size > len(d) - pos or not name or any(c < 32 or c > 126 for c in name):
                            raise ValueError
                        out.append((name.decode("ascii"), d[pos:pos + size]))
                        pos += size
                    if out:
                        return out
                else:
                    while pos + name_len + 4 <= len(d):
                        name = d[pos:pos + name_len].split(b"\0")[0]
                        if not name:
                            break
                        size = struct.unpack_from(endian + "I", d, pos + name_len)[0]
                        pos += name_len + 4
                        if size > len(d) - pos or any(c < 32 or c > 126 for c in name):
                            raise ValueError
                        out.append((name.decode("ascii"), d[pos:pos + size]))
                        pos += (size + 63) & ~63
                    if out and (pos >= len(d) - 64 or not d[pos:].strip(bytes(1))):   # the end, or zero padding after it
                        return out
            except (ValueError, struct.error, UnicodeDecodeError):
                continue
    return []


def scan(label, d, out_dir, depth=0):
    found = 0
    for index, (name, data) in enumerate(entries(d)):
        if data[:4] == b"SPR0":
            # names come from the archive: only safe characters, short enough for Windows, and its place in the archive so two
            # entries of one name are kept apart (review 31)
            safe = re.sub(r"[^\w.-]", "_", label + "__" + name)[:180]
            if safe.upper().endswith(".SPD"):
                safe = safe[:-4]
            target = os.path.join(out_dir, f"{safe}_{index}.SPD" if os.path.exists(os.path.join(out_dir, safe + ".SPD")) else safe + ".SPD")
            try:
                open(target, "wb").write(data)
            except OSError as ex:
                print(f"  {label} :: {name}: not written ({ex})")
                continue
            print(f"{label} :: {name}")
            found += 1
        elif depth < 3 and len(data) > 64:
            found += scan(label + "__" + os.path.basename(name), data, out_dir, depth + 1)
    return found


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    out_dir = (sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv
               else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "screenshots", "spd_pak"))
    if "--out" in sys.argv:
        args.remove(out_dir)
    os.makedirs(out_dir, exist_ok=True)
    total = 0
    for a in args:
        for root, _, files in os.walk(a):
            for fn in files:
                if not fn.upper().endswith((".PAK", ".BIN", ".ARC", ".PAC")):
                    continue
                p = os.path.join(root, fn)
                if os.path.getsize(p) > 200_000_000:   # the Velvet Room's CMBFILE.PAK is 89 MB
                    continue
                rel = os.path.relpath(p, a)
                total += scan(rel, open(p, "rb").read(), out_dir)
    print(f"{total} sheets")


if __name__ == "__main__":
    main()
