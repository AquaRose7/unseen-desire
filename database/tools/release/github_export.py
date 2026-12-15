"""THE PUBLIC COPY ON GITHUB (Haru, 2026-12-15: public, under the mod's name - "we won't share Saul's"): the committed project
(git HEAD) minus what stays private, written into OUT - a git repository of its own - and committed there as ONE snapshot, "Unseen
Desire <version>". It never pushes: the push is its own step, only on Haru's word (CLAUDE.md, Git).

    python database\\tools\\release\\github_export.py <version> [--out DIR] [--dry]

What stays private (PRIVATE below): the board, the session plans and ledgers (the audio description rules go public), the history and
reference notes, the play log, one game picture, the release tools' private.json, and Saul's thirteen sounds; the sounds file's key
(p5r.accessibility\\Audio\\SoundPackKey.cs) becomes a dummy. Before anything is written, every exported file is SCANNED for the private
words (private_settings.PERSONAL_WORDS: the Windows user name and the rest), the server's login and address, and the real sound key: one
hit stops the export. --dry: the scan and the counts, nothing written."""
import os, re, shutil, subprocess, sys

import private_settings

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = r"D:\GitHub\unseen-desire"

# ---- what stays private -------------------------------------------------------------------------------------------------------------
PRIVATE_FILES = {"NEXT_SESSION.md", "database/log.txt", "database/tools/release/private.json", "database/mementos/floor_191_001_a.png"}
PRIVATE_DIRS = ("database/plans/", "database/history/", "database/reference_mods/",
                "database/frida/snaps/")   # raw game-memory snapshots, tracked before the ignore rule
PUBLIC_IN_PRIVATE_DIRS = {"database/plans/2026-11-27-audio-description-rules.md"}
# Saul's sounds (Haru, 2026-12-15: "we won't share Saul's"; the walls and the rest are fine): the release keeps them, locked in sounds.pak
SAULS_SOUNDS = {"beacon2", "beacon3", "beaconReach", "bump2", "bump3", "categoryFlip", "categoryItem", "itemBeacon", "npcBeacon",
                "thirdEyeBeacon", "thirdEyeSwitch", "goldhand-001", "shadowsound-001"}
KEY_FILE = "p5r.accessibility/Audio/SoundPackKey.cs"


def private(path):
    if path in PRIVATE_FILES: return True
    if path in PUBLIC_IN_PRIVATE_DIRS: return False
    if path.startswith(PRIVATE_DIRS): return True
    if path.startswith("database/sounds/") and os.path.splitext(os.path.basename(path))[0] in SAULS_SOUNDS: return True
    return False


def dummy_key(real: bytes) -> bytes:
    """The public SoundPackKey.cs: the same file with a key of zeros (a sounds file built with it is not the release's)."""
    text = real.decode("utf-8")
    out, n = re.subn(r'FromHexString\("[0-9a-fA-F]{64}"\)', 'FromHexString("' + "0" * 64 + '")', text)
    if n != 1: sys.exit("SoundPackKey.cs: its key was not found - nothing exported")
    return out.replace("internal static class SoundPackKey",
                       "// the public copy: the release's key is not part of it\r\ninternal static class SoundPackKey").encode("utf-8")


def git(*args, cwd=REPO, data=None):
    return subprocess.run(["git", *args], cwd=cwd, input=data, capture_output=True, check=True).stdout


def committed_files():
    """Every file of HEAD, path -> bytes (one git cat-file --batch run)."""
    paths = [p for p in git("ls-tree", "-r", "-z", "--name-only", "HEAD").decode("utf-8").split("\0") if p]
    proc = subprocess.run(["git", "cat-file", "--batch"], cwd=REPO, input="".join(f"HEAD:{p}\n" for p in paths).encode("utf-8"),
                          capture_output=True, check=True)
    out, buf, at = {}, proc.stdout, 0
    for p in paths:
        nl = buf.index(b"\n", at)
        header = buf[at:nl].split()
        if header[1] != b"blob": sys.exit(f"{p}: not a blob ({header[1].decode()})")
        size = int(header[2])
        out[p] = buf[nl + 1: nl + 1 + size]
        at = nl + 1 + size + 1
    return out


def secrets(files):
    """The strings no exported byte may hold: each as UTF-8 and UTF-16, case folded for text."""
    words = list(private_settings.PERSONAL_WORDS)
    login = private_settings.SERVER
    if "@" in login: words += [login, login.split("@", 1)[1]]
    m = re.search(rb'FromHexString\("([0-9a-fA-F]{64})"\)', files.get(KEY_FILE, b""))
    if not m: sys.exit("SoundPackKey.cs: no key found in HEAD - nothing exported")
    words.append(m.group(1).decode())
    return [w for w in words if w and w != "user@your-server"]


def main():
    args = sys.argv[1:]
    dry = "--dry" in args
    out = args[args.index("--out") + 1] if "--out" in args else OUT
    version = next((a for a in args if re.fullmatch(r"\d+\.\d+\.\d+", a)), None)
    if not version: sys.exit(__doc__)
    if git("status", "--porcelain", "--untracked-files=no").strip():
        print("note: the working tree has uncommitted changes - the export takes HEAD, not them")

    files = committed_files()
    kept = {p: d for p, d in files.items() if not private(p)}
    if KEY_FILE in kept: kept[KEY_FILE] = dummy_key(kept[KEY_FILE])
    words = secrets(files)
    pats = [re.compile(re.escape(w).encode("utf-8"), re.I) for w in words] + [re.compile(re.escape(w).encode("utf-16-le"), re.I) for w in words]
    hits = [(p, pat.pattern[:6]) for p, d in kept.items() for pat in pats if pat.search(d)]
    print(f"HEAD {git('rev-parse', '--short', 'HEAD').decode().strip()}: {len(files)} files, {len(kept)} public, {len(files) - len(kept)} private"
          f" ({sum(1 for p in files if p.startswith('database/sounds/') and private(p))} of them sounds); scanned for {len(words)} private strings")
    if hits:
        print("\nPRIVATE STRINGS FOUND - nothing exported:")
        for p, _ in sorted(set(hits)): print("  ", p)
        sys.exit(2)
    print(f"{sum(len(d) for d in kept.values()) / 1e6:.1f} MB to export, the scan clean")
    if dry: return

    if not os.path.isdir(os.path.join(out, ".git")):
        os.makedirs(out, exist_ok=True)
        git("init", "-q", "-b", "main", cwd=out)
        git("config", "core.autocrlf", "false", cwd=out)   # every file byte for byte, as the private project keeps them
        for key in ("user.name", "user.email"):   # the private project's own identity (a GitHub private address)
            git("config", key, git("config", key).decode().strip(), cwd=out)
    for name in os.listdir(out):
        if name == ".git": continue
        target = os.path.join(out, name)
        shutil.rmtree(target) if os.path.isdir(target) else os.remove(target)
    for p, d in kept.items():
        target = os.path.join(out, *p.split("/"))
        os.makedirs(os.path.dirname(target), exist_ok=True)
        open(target, "wb").write(d)
    git("add", "-A", cwd=out)
    if not git("status", "--porcelain", cwd=out).strip():
        print(f"{out}: nothing changed since its last snapshot"); return
    git("commit", "-q", "-m", f"Unseen Desire {version}", cwd=out)
    print(f"{out}: committed \"Unseen Desire {version}\" ({git('rev-parse', '--short', 'HEAD', cwd=out).decode().strip()}) - not pushed")


if __name__ == "__main__":
    main()
