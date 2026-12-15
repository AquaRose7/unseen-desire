"""THE TESTERS' KIT before the release: the installer with the release beside it (manifest.json + files\\), so it installs
while heavenay.com/unseenDesire/ is still private (the installer reads a release folder beside itself first: Options.cs).

  python database\\tools\\release\\tester_kit.py            builds release\\Unseen-Desire-<version>-tester-kit.zip
  python database\\tools\\release\\tester_kit.py --upload   also puts it in the mirror's random folder and checks it back

Haru and a friend test with it before release day (Haru, 2026-10-29: "send it to a friend to check for everything before the
release date"). Its link is unlisted, not secret: only for testers. go_live.py removes it from the mirror on release day.
Built from release\\site: run build_release.py first.
"""
import hashlib, json, os, subprocess, sys, urllib.parse, zipfile

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
SITE = os.path.join(REPO, "release", "site")
RCLONE = r"D:\rclone-current-windows-amd64\rclone-v1.75.0-windows-amd64\rclone.exe"
BUCKET, MIRROR = "heavenay:fe3h", "https://fe3h.heavenay.com/"
NOTE = """Unseen Desire {v} - tester kit (before the release)

Open "Unseen Desire Installer.exe" in this folder. It installs the mod from the files in this folder,
so keep the folder together: the installer, manifest.json and the files folder.

Everything else works as in the release: the two ways to install (with Reloaded II or without it),
Update and Reinstall, the shortcut, the game data taken from your own copy of the game.

Please do not share this kit: the mod is not released yet.
"""


def sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""): h.update(chunk)
    return h.hexdigest()


def main():
    m = json.load(open(os.path.join(SITE, "manifest.json"), encoding="utf-8"))
    v = m["version"]
    name = f"Unseen-Desire-{v}-tester-kit.zip"
    out = os.path.join(REPO, "release", name)
    top = f"Unseen Desire {v} tester kit"
    with zipfile.ZipFile(out + ".tmp", "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        z.writestr(f"{top}/READ ME FIRST.txt", NOTE.format(v=v).replace("\n", "\r\n"))
        z.write(os.path.join(SITE, "Unseen Desire Installer.exe"), f"{top}/Unseen Desire Installer.exe")
        z.write(os.path.join(SITE, "manifest.json"), f"{top}/manifest.json")
        for h in sorted({f["sha256"] for f in m["files"]}):
            z.write(os.path.join(SITE, "files", h), f"{top}/files/{h}")
    os.replace(out + ".tmp", out)
    print(f"{out}: {os.path.getsize(out):,} bytes, sha256 {sha(out)}")
    if "--upload" not in sys.argv:
        return
    prefix = open(os.path.join(REPO, "release", "mirror_prefix.txt")).read().strip()
    subprocess.run([RCLONE, "copyto", out, f"{BUCKET}/{prefix}/{name}"], check=True)
    url = f"{MIRROR}{prefix}/{urllib.parse.quote(name)}"
    got = hashlib.sha256(subprocess.run(["curl", "-sSf", url], check=True, capture_output=True).stdout).hexdigest()
    print(("OK  " if got == sha(out) else "BAD ") + url)


if __name__ == "__main__":
    main()
