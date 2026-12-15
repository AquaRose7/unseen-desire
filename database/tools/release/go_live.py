"""RELEASE DAY: make the staged release public — run ONLY with Haru's yes (it publishes).

  python database\\tools\\release\\go_live.py            shows what it would do
  python database\\tools\\release\\go_live.py --go       does it

Before release day everything waits where nobody can reach it (Haru, 2026-10-29: "we won't send links till the release date …
I don't want someone to get the mod"):
  · the server: /opt/heavenay/staging/unseenDesire/ (outside every Caddy root: heavenay.com/... answers 404),
  · the R2 mirror (FE3H's bucket "fe3h", fe3h.heavenay.com): the installer and the zip under a random folder name kept in
    release\\mirror_prefix.txt (git-ignored; the bucket's address does not list its contents).
--go: moves the staged files into /opt/heavenay/site/unseenDesire/ (heavenay.com/unseenDesire/ — the installer's address, and
the mod's page since 2026-10-30), the list (manifest.json) last; moves the two mirror files to their public names, removes the
random folder with the testers' kit left in it, puts up the page WITH the download links (site_page.py live), then downloads
each file back and compares its SHA-256 with release\\site's.
"""
import hashlib, os, subprocess, sys, urllib.parse

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
SITE = os.path.join(REPO, "release", "site")
from private_settings import SERVER   # the ssh login: private.json, never in the public copy
STAGED, LIVE = "/opt/heavenay/staging/unseenDesire", "/opt/heavenay/site/unseenDesire"
RCLONE = r"D:\rclone-current-windows-amd64\rclone-v1.75.0-windows-amd64\rclone.exe"
BUCKET = "heavenay:fe3h"
MIRROR = "https://fe3h.heavenay.com/"
PUBLIC = "https://heavenay.com/unseenDesire/"
FILES = ["Unseen Desire Installer.exe", "Unseen-Desire-0.1.0.zip"]


def sh(args):
    print(">", " ".join(args), flush=True)
    return subprocess.run(args, check=True, capture_output=True, text=True).stdout


def sha_local(name):
    return hashlib.sha256(open(os.path.join(SITE, name), "rb").read()).hexdigest()


def sha_url(url):
    out = subprocess.run(["curl", "-sSf", url], check=True, capture_output=True).stdout
    return hashlib.sha256(out).hexdigest()


def main():
    go = "--go" in sys.argv
    prefix = open(os.path.join(REPO, "release", "mirror_prefix.txt")).read().strip()
    print(f"server: {STAGED} -> {LIVE}\nmirror: {BUCKET}/{prefix}/<file> -> {BUCKET}/<file>\nfiles: {FILES}")
    if not go:
        print("\n(nothing done: add --go, with Haru's yes)")
        return
    names = " ".join(f"'{f}'" for f in FILES)
    sh(["ssh", "-o", "BatchMode=yes", SERVER, f"test -e {STAGED}/manifest.json && test ! -e {LIVE}/manifest.json && mkdir -p {LIVE} "
        f"&& cd {STAGED} && mv files {names} {LIVE}/ && mv manifest.json {LIVE}/ && cd / && rmdir {STAGED} && ls {LIVE}"])
    for f in FILES:
        sh([RCLONE, "moveto", f"{BUCKET}/{prefix}/{f}", f"{BUCKET}/{f}"])
    # the testers' kit (tester_kit.py) goes: the real installer replaces it
    sh([RCLONE, "purge", f"{BUCKET}/{prefix}"])
    # the page with the download links
    import site_page
    site_page.upload(site_page.render("live"))
    page = subprocess.run(["curl", "-sSf", PUBLIC], check=True, capture_output=True, text=True).stdout
    bad = 0 if all(urllib.parse.quote(f) in page for f in FILES) else 1
    print(f"{'OK ' if not bad else 'BAD'} the page has the download links")
    for f in FILES + ["manifest.json"]:
        want = sha_local(f)
        for base in ([PUBLIC, MIRROR] if f in FILES else [PUBLIC]):
            url = base + urllib.parse.quote(f)
            got = sha_url(url)
            ok = got == want
            bad += not ok
            print(f"{'OK ' if ok else 'BAD'} {url}")
    print("\nLIVE." if not bad else f"\n{bad} link(s) do not match: check before telling anyone.")


if __name__ == "__main__":
    main()
