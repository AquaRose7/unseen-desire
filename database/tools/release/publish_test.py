"""publish_update.py's whole path OFFLINE: the server, the mirror and the web are a temporary folder on this PC; nothing leaves it.

  python database\\tools\\release\\publish_test.py

A small made-up site holding Stable 1.0.0, then: --testing (a dry run, then for real), --withdraw, --testing again with --prune,
--promote, --stable. After each step it checks the lists, the zips, the store and the page's links.
"""
import hashlib, json, os, shutil, subprocess, sys, tempfile, urllib.parse

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import publish_update as pu
import site_page as sp

BASH = r"C:\Program Files\Git\bin\bash.exe"


def posix(path):
    drive, rest = os.path.splitdrive(os.path.abspath(path))
    return f"/{drive[0].lower()}{rest.replace(os.sep, '/')}"


def local(path):
    return f"{path[1].upper()}:{path[2:]}".replace("/", os.sep)


class Fake:
    """The server and the mirror as folders."""

    def __init__(self, root):
        self.server, self.mirror = os.path.join(root, "server"), os.path.join(root, "mirror")
        os.makedirs(os.path.join(self.server, "site")); os.makedirs(self.mirror)
        self.live = posix(os.path.join(self.server, "site"))
        pu.LIVE = sp.LIVE = self.live
        pu.STAGED = posix(os.path.join(self.server, "staging"))
        pu.ssh = sp.ssh = self.ssh
        pu.scp = sp.scp = self.scp
        pu.rclone = self.rclone
        pu.sha_url = self.sha_url
        pu.fetch_page = lambda: open(os.path.join(self.server, "site", "index.html"), encoding="utf-8").read()

    def ssh(self, cmd):
        out = subprocess.run([BASH, "-c", cmd], check=True, capture_output=True, text=True).stdout
        return out.replace(" *", "  ") if "sha256sum" in cmd else out   # Git Bash's sha256sum marks binary files; the server's does not

    def scp(self, src, dest):
        shutil.copy2(src, local(dest))

    def rclone(self, verb, *args, check=True):
        if verb == "copy":
            target = os.path.join(self.mirror, args[1].split(":")[1])
            shutil.copytree(args[0], target, dirs_exist_ok=True)
        elif verb == "copyto":
            target = os.path.join(self.mirror, args[1].split(":")[1])
            os.makedirs(os.path.dirname(target), exist_ok=True)
            shutil.copy2(args[0], target)
        elif verb == "deletefile":
            target = os.path.join(self.mirror, args[0].split(":")[1])
            if os.path.exists(target): os.remove(target)
        else:
            raise ValueError(verb)

    def sha_url(self, url):
        url = url.split("?")[0]
        if url.startswith(pu.PUBLIC): path = os.path.join(self.server, "site", urllib.parse.unquote(url[len(pu.PUBLIC):]))
        else: path = os.path.join(self.mirror, "fe3h", urllib.parse.unquote(url[len(pu.MIRROR):]))
        return pu.sha(path)


def release(site, version, contents):
    "A built release in release\\site's shape: contents = {path in the release: bytes}."
    shutil.rmtree(site, ignore_errors=True)
    os.makedirs(os.path.join(site, "files"))
    files = []
    for path, data in contents.items():
        h = hashlib.sha256(data).hexdigest()
        open(os.path.join(site, "files", h), "wb").write(data)
        files.append({"path": path, "size": len(data), "sha256": h})
    json.dump({"version": version, "notes": "", "files": files}, open(os.path.join(site, "manifest.json"), "w", encoding="utf-8"))
    open(os.path.join(site, f"Unseen-Desire-{version}.zip"), "wb").write(f"zip {version}".encode())
    open(os.path.join(site, pu.INSTALLER), "wb").write(f"installer for {version}".encode())


FAILS = []


def check(what, ok):
    print(f"  {'ok  ' if ok else 'FAIL'} {what}")
    if not ok: FAILS.append(what)


def main():
    with tempfile.TemporaryDirectory() as root:
        fake = Fake(root)
        site = os.path.join(root, "release_site")
        pu.SITE = site
        real_argv_page = sp.render
        pages = {}

        def page_only(mode):
            "the real render, its output kept in the temporary folder, so release\\page is not touched"
            block = sp.live_block(preview=False)
            path = os.path.join(root, "index.html")
            open(path, "w", encoding="utf-8").write(block)
            pages["last"] = block
            return path

        sp.render = page_only
        sp.expect_page = lambda: os.path.join(root, "index.html")
        live = os.path.join(fake.server, "site")
        stable_files = {"Mods/mod/a.dll": b"a 1.0.0", "Mods/mod/shared.txt": b"the same in both"}
        testing_files = {"Mods/mod/a.dll": b"a 1.1.0", "Mods/mod/shared.txt": b"the same in both", "Mods/mod/new.txt": b"only in 1.1.0"}
        h = lambda b: hashlib.sha256(b).hexdigest()
        store = lambda b: os.path.exists(os.path.join(live, "files", h(b)))
        version_of = lambda p: json.load(open(os.path.join(live, p), encoding="utf-8"))["version"]

        print("the site holds Stable 1.0.0 (an unused store file too)")
        release(site, "1.0.0", stable_files)
        os.makedirs(os.path.join(live, "files"))
        for f in os.listdir(os.path.join(site, "files")): shutil.copy2(os.path.join(site, "files", f), os.path.join(live, "files", f))
        open(os.path.join(live, "files", h(b"unused")), "wb").write(b"unused")
        for n in ("manifest.json", "Unseen-Desire-1.0.0.zip", pu.INSTALLER): shutil.copy2(os.path.join(site, n), os.path.join(live, n))
        stable_list = open(os.path.join(live, "manifest.json"), "rb").read()

        print("a Testing no newer than Stable is refused")
        try:
            pu.send("testing", False, False)
            check("refused", False)
        except SystemExit as e:
            check("refused: " + str(e)[:40], "not newer" in str(e))

        print("--testing, a dry run")
        release(site, "1.1.0", testing_files)
        pu.send("testing", False, False)
        check("nothing changed", not os.path.exists(os.path.join(live, "testing")) and not os.path.exists(os.path.join(live, "Unseen-Desire-1.1.0.zip")) and not store(b"only in 1.1.0"))

        print("--testing --go")
        pu.send("testing", True, False)
        check("Stable's list is the same bytes", open(os.path.join(live, "manifest.json"), "rb").read() == stable_list)
        check("the Testing list is up", version_of("testing/manifest.json") == "1.1.0")
        check("both zips are on the server", all(os.path.exists(os.path.join(live, f"Unseen-Desire-{v}.zip")) for v in ("1.0.0", "1.1.0")))
        check("Testing's new files are in the store, Stable's stay", store(b"only in 1.1.0") and store(b"a 1.1.0") and store(b"a 1.0.0"))
        check("the mirror has them and the zip", os.path.exists(os.path.join(fake.mirror, "fe3h", "unseenDesire", "files", h(b"only in 1.1.0"))) and os.path.exists(os.path.join(fake.mirror, "fe3h", "Unseen-Desire-1.1.0.zip")))
        check("the installer is the new one", open(os.path.join(live, pu.INSTALLER), "rb").read() == b"installer for 1.1.0")
        check("the page names both", all(s in pages["last"] for s in ("Stable 1.0.0", "Testing 1.1.0", "Unseen-Desire-1.0.0.zip", "Unseen-Desire-1.1.0.zip", "two versions")))

        print("--withdraw --go")
        pu.withdraw(True)
        check("no Testing list", not os.path.exists(os.path.join(live, "testing", "manifest.json")))
        check("Stable's list is the same bytes", open(os.path.join(live, "manifest.json"), "rb").read() == stable_list)
        check("Testing's zip is gone, Stable's stays", not os.path.exists(os.path.join(live, "Unseen-Desire-1.1.0.zip")) and os.path.exists(os.path.join(live, "Unseen-Desire-1.0.0.zip")))
        check("the page names one version", "two versions" not in pages["last"] and "Download the zip instead" in pages["last"] and "1.1.0" not in pages["last"])

        print("--testing --go --prune")
        pu.send("testing", True, True)
        check("the unused file went", not store(b"unused"))
        check("Stable's and Testing's files stayed", store(b"a 1.0.0") and store(b"a 1.1.0") and store(b"the same in both"))

        print("--promote, a dry run")
        pu.promote(False)
        check("nothing changed", version_of("manifest.json") == "1.0.0" and version_of("testing/manifest.json") == "1.1.0")

        print("--promote --go")
        pu.promote(True)
        check("Stable is 1.1.0", version_of("manifest.json") == "1.1.0")
        check("no Testing list", not os.path.exists(os.path.join(live, "testing", "manifest.json")))
        check("the old zip is gone, the new one stays", not os.path.exists(os.path.join(live, "Unseen-Desire-1.0.0.zip")) and os.path.exists(os.path.join(live, "Unseen-Desire-1.1.0.zip")))
        check("the page names one version", "two versions" not in pages["last"] and "Unseen-Desire-1.1.0.zip" in pages["last"] and "1.0.0" not in pages["last"])

        print("--testing 1.2.0, then --stable 1.2.0 --go: the Testing list goes")
        release(site, "1.2.0", {"Mods/mod/a.dll": b"a 1.2.0"})
        pu.send("testing", True, False)
        check("Testing is 1.2.0", version_of("testing/manifest.json") == "1.2.0")
        pu.send("stable", True, False)
        check("Stable is 1.2.0, no Testing", version_of("manifest.json") == "1.2.0" and not os.path.exists(os.path.join(live, "testing", "manifest.json")))
        check("one zip", sorted(n for n in os.listdir(live) if n.endswith(".zip")) == ["Unseen-Desire-1.2.0.zip"])
        sp.render = real_argv_page
    print("\nALL PASS" if not FAILS else f"\n{len(FAILS)} FAILED: {FAILS}")
    sys.exit(1 if FAILS else 0)


if __name__ == "__main__":
    main()
