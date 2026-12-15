"""AN UPDATE: put a release built by build_release.py on the server and the mirror — only what is new. Run ONLY with Haru's yes.

TWO VERSIONS (Haru, 2026-11-03: "who want to test and who want to go with the Guaranteed"): manifest.json is Stable, the list every
installer reads, the old ones too; testing/manifest.json is Testing, read only by installers since 0.1.1, and offered while it is
newer than Stable. Both draw on the one store files/<sha256>, so a version adds only what changed. Say which one every time:

  publish_update.py --testing [--go]    release\\site goes up as Testing; Stable is not touched
  publish_update.py --promote [--go]    the site's Testing becomes Stable; nothing is built or sent but the page
  publish_update.py --withdraw [--go]   the site's Testing is taken down, its zip with it; Stable is not touched
  publish_update.py --stable [--go]     release\\site goes up as Stable directly (a fix that cannot wait), as before

Without --go it only shows what it would do. What --testing and --stable do (after the version in ModConfig.json was raised and
build_release.py --notes "…" was run):
  1. the server's folder: heavenay.com/unseenDesire/ once it holds manifest.json (/opt/heavenay/site/unseenDesire), the private
     staging folder before (/opt/heavenay/staging/unseenDesire);
  2. files\\<sha256>: only the hashes the server does not hold INTACT (checked with sha256sum there: the store is by content,
     an unchanged file is never sent again), in one archive, unpacked, then checked — a damaged one stops everything here;
  3. the installer and the zip, when they differ from the server's;
  then the mirror (R2 bucket "fe3h", fe3h.heavenay.com): the store under unseenDesire/files (the installer tries it first),
     the installer and the zip under their public names once live (the random folder of release\\mirror_prefix.txt before);
  4. the list LAST, as .new then moved over: a player's installer never sees a list naming files that are not there yet; once
     live, the page (site_page.py live) with the links of what the lists now name;
  5. a zip neither list names removed from the server and the mirror (each version keeps one, as FE3H's releases);
  7. every changed link downloaded back and compared with release\\site's SHA-256, and the page's links checked.
Old store files are kept (an installer mid-update may still fetch them); --prune removes the ones no list uses, Stable's and
Testing's both counted. Tested offline by publish_test.py.
"""
import hashlib, json, os, subprocess, sys, tarfile, tempfile, urllib.parse

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
SITE = os.path.join(REPO, "release", "site")
from private_settings import SERVER   # the ssh login: private.json, never in the public copy
LIVE, STAGED = "/opt/heavenay/site/unseenDesire", "/opt/heavenay/staging/unseenDesire"
RCLONE = r"D:\rclone-current-windows-amd64\rclone-v1.75.0-windows-amd64\rclone.exe"
BUCKET = "heavenay:fe3h"
PUBLIC, MIRROR = "https://heavenay.com/unseenDesire/", "https://fe3h.heavenay.com/"
INSTALLER = "Unseen Desire Installer.exe"
STABLE_LIST, TESTING_LIST = "manifest.json", "testing/manifest.json"


def ssh(cmd):
    return subprocess.run(["ssh", "-o", "BatchMode=yes", SERVER, cmd], check=True, capture_output=True, text=True).stdout


def scp(src, dest):
    subprocess.run(["scp", "-q", "-o", "BatchMode=yes", src, f"{SERVER}:{dest}"], check=True)


def rclone(*args, check=True):
    subprocess.run([RCLONE, *args], check=check, capture_output=not check)


def sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""): h.update(chunk)
    return h.hexdigest()


def sha_url(url):
    return hashlib.sha256(subprocess.run(["curl", "-sSf", url], check=True, capture_output=True).stdout).hexdigest()


def fetch_page():
    return subprocess.run(["curl", "-sSf", PUBLIC], check=True, capture_output=True, text=True).stdout


def put_page():
    import site_page
    site_page.upload(site_page.render("live"))


def verified(remote):
    """The store files on the server whose content matches their name (sha256sum on the server, ~1 s)."""
    out = ssh(f"cd {remote}/files 2>/dev/null && find . -maxdepth 1 -type f -print0 | xargs -0 -r sha256sum || true")
    return {name[2:] for s, name in (line.split("  ", 1) for line in out.splitlines() if "  " in line) if name[2:] == s}


def site_list(remote, path):
    text = ssh(f"cat {remote}/{path} 2>/dev/null || true")
    return json.loads(text) if text.strip() else None


def version_key(v):
    return tuple(int(p) for p in v.split("-")[0].split("."))


def zip_of(version):
    return f"Unseen-Desire-{version}.zip"


def zips_on_site(remote):
    return dict(line.split("  ", 1)[::-1] for line in ssh(f"cd {remote} && sha256sum *.exe *.zip 2>/dev/null || true").splitlines() if "  " in line)


def remove_zips(remote, names, prefix=""):
    for n in names: ssh(f"rm -f '{remote}/{n}'")
    for n in names: rclone("deletefile", f"{BUCKET}/{prefix}{n}", check=False)


def check_page(names):
    page = fetch_page()
    ok = all(urllib.parse.quote(n) in page for n in names)
    print(f"{'OK ' if ok else 'BAD'} the page links {', '.join(names)}")
    return not ok


def send(channel, go, prune):
    manifest = json.load(open(os.path.join(SITE, "manifest.json"), encoding="utf-8"))
    version = manifest["version"]
    zip_name = zip_of(version)
    # live = the public folder holds the release (it holds the mod's page before release day too: site_page.py)
    live = ssh(f"test -e {LIVE}/manifest.json && echo yes || echo no").strip() == "yes"
    remote = LIVE if live else STAGED
    prefix = "" if live else open(os.path.join(REPO, "release", "mirror_prefix.txt")).read().strip() + "/"
    stable, testing = site_list(remote, STABLE_LIST), site_list(remote, TESTING_LIST)
    if channel == "testing" and stable and version_key(version) <= version_key(stable["version"]):
        sys.exit(f"Testing {version} is not newer than Stable {stable['version']}: installers would not offer it. Raise the version and build again.")
    list_path = TESTING_LIST if channel == "testing" else STABLE_LIST
    # the other version stays as it is, with its zip; a Testing no newer than a new Stable has no reason left to stay
    drop_testing = channel == "stable" and testing is not None and version_key(testing["version"]) <= version_key(version)
    other = stable if channel == "testing" else (None if drop_testing else testing)
    keep_zips = {zip_name} | ({zip_of(other["version"])} if other else set())
    # what the server holds INTACT: a file's name is its SHA-256, so one cut short by a broken upload is sent again (review,
    # 2026-10-30: "the name is there" let a truncated file stay forever)
    have = verified(remote)
    want = {f["sha256"] for f in manifest["files"]}
    in_use = want | ({f["sha256"] for f in other["files"]} if other else set())
    new = sorted(want - have)
    remote_sums = zips_on_site(remote)
    to_send = [n for n in (INSTALLER, zip_name) if remote_sums.get(n) != sha(os.path.join(SITE, n))]
    old_zips = [n for n in remote_sums if n.endswith(".zip") and n not in keep_zips]
    print(f"{'LIVE' if live else 'STAGED (not public)'}: {remote}\n"
          f"on the site now: Stable {stable['version'] if stable else 'none'}, Testing {testing['version'] if testing else 'none'}\n"
          f"{version} goes up as {channel.upper()}: {len(new)} new store files of {len(want)}, "
          f"to send: {to_send or 'nothing else'}, zips to remove: {old_zips or 'none'}\nmirror: {BUCKET}/{prefix}...")
    if prune: print(f"--prune: {len(have - in_use)} store files no list uses would be removed")
    if not go:
        print("\n(nothing sent: add --go, with Haru's yes)")
        return

    # 2. the new store files, in one archive
    ssh(f"mkdir -p {remote}/files")
    if new:
        with tempfile.TemporaryDirectory() as tmp:
            tar = os.path.join(tmp, "store.tar.gz")
            with tarfile.open(tar, "w:gz") as t:
                for h in new: t.add(os.path.join(SITE, "files", h), arcname=h)
            scp(tar, f"{remote}/store.tar.gz")
        ssh(f"cd {remote}/files && tar -xzf ../store.tar.gz && rm ../store.tar.gz")
        broken = set(new) - verified(remote)
        if broken:
            ssh(f"cd {remote}/files && rm -f " + " ".join(sorted(broken)))
            sys.exit(f"{len(broken)} store file(s) arrived damaged and were removed; NOTHING else was changed: run again.")
    # 3. the installer and the zip
    for n in to_send:
        scp(os.path.join(SITE, n), f"{remote}/{n}.new")
        ssh(f"mv '{remote}/{n}.new' '{remote}/{n}'")
    # the mirror before the list and the page: the store, which the installer tries first (release day 2026-10-30: the server
    # sent 0.5 MB/s), and the installer and the zip the page links
    if live:
        rclone("copy", os.path.join(SITE, "files"), f"{BUCKET}/unseenDesire/files", "--transfers", "16")
    for n in to_send: rclone("copyto", os.path.join(SITE, n), f"{BUCKET}/{prefix}{n}")
    # 4. the list, last
    ssh(f"mkdir -p {remote}/{os.path.dirname(list_path) or '.'}")
    scp(os.path.join(SITE, "manifest.json"), f"{remote}/{list_path}.new")
    ssh(f"mv {remote}/{list_path}.new {remote}/{list_path}")
    if drop_testing: ssh(f"rm -f {remote}/{TESTING_LIST}")
    # the page's links name this version's zip: put up before an old zip goes (review, 2026-10-30)
    if live: put_page()
    # 5. the zip no list names, on the server and the mirror
    remove_zips(remote, old_zips, prefix)
    if prune:
        for h in sorted(have - in_use): ssh(f"rm -f {remote}/files/{h}")
    # 7. the links (the mirror's with a query: Cloudflare keeps a fixed name's old copy up to 4 h, the query reads the bucket)
    bad = 0
    if live:
        local = {list_path: "manifest.json", **{n: n for n in to_send}}
        for n, source in local.items():
            for base in [PUBLIC] + ([MIRROR] if not n.endswith("manifest.json") else []):
                q = f"?check={sha(os.path.join(SITE, source))[:8]}" if base == MIRROR else ""
                ok = sha_url(base + urllib.parse.quote(n) + q) == sha(os.path.join(SITE, source))
                bad += not ok
                print(f"{'OK ' if ok else 'BAD'} {base}{n}")
        bad += check_page([INSTALLER] + sorted(keep_zips))
    else:
        sums = dict(line.split("  ", 1)[::-1] for line in ssh(f"cd {remote} && sha256sum {list_path} *.exe *.zip").splitlines())
        for n, s in sums.items():
            if n in keep_zips and n != zip_name: continue
            ok = s == sha(os.path.join(SITE, "manifest.json" if n == list_path else n))
            bad += not ok
            print(f"{'OK ' if ok else 'BAD'} {remote}/{n}")
    print("\nDONE." if not bad else f"\n{bad} file(s) do not match: check before telling anyone.")


def promote(go):
    stable, testing = site_list(LIVE, STABLE_LIST), site_list(LIVE, TESTING_LIST)
    if not testing: sys.exit("The site has no Testing version to promote.")
    old_zips = [n for n in zips_on_site(LIVE) if n.endswith(".zip") and n != zip_of(testing["version"])]
    print(f"Testing {testing['version']} becomes Stable, in place of {stable['version'] if stable else 'none'}; zips to remove: {old_zips or 'none'}")
    if not go:
        print("\n(nothing changed: add --go, with Haru's yes)")
        return
    ssh(f"cp {LIVE}/{TESTING_LIST} {LIVE}/{STABLE_LIST}.new && mv {LIVE}/{STABLE_LIST}.new {LIVE}/{STABLE_LIST} && rm -f {LIVE}/{TESTING_LIST}")
    put_page()
    remove_zips(LIVE, old_zips)
    now = site_list(LIVE, STABLE_LIST)
    bad = now["version"] != testing["version"] or site_list(LIVE, TESTING_LIST) is not None
    print(f"{'BAD' if bad else 'OK '} the site's Stable is {now['version']}, no Testing")
    bad += check_page([INSTALLER, zip_of(testing["version"])])
    print("\nDONE." if not bad else "\nSomething does not match: check before telling anyone.")


def withdraw(go):
    stable, testing = site_list(LIVE, STABLE_LIST), site_list(LIVE, TESTING_LIST)
    if not testing: sys.exit("The site has no Testing version to take down.")
    print(f"Testing {testing['version']} comes down; Stable {stable['version']} stays. Players on it are offered to go back.")
    if not go:
        print("\n(nothing changed: add --go, with Haru's yes)")
        return
    ssh(f"rm -f {LIVE}/{TESTING_LIST}")
    put_page()
    remove_zips(LIVE, [zip_of(testing["version"])])
    bad = site_list(LIVE, TESTING_LIST) is not None
    print(f"{'BAD' if bad else 'OK '} no Testing on the site")
    bad += check_page([INSTALLER, zip_of(stable["version"])])
    print("\nDONE." if not bad else "\nSomething does not match: check before telling anyone.")


def main():
    go, prune = "--go" in sys.argv, "--prune" in sys.argv
    chosen = [a for a in ("--testing", "--stable", "--promote", "--withdraw") if a in sys.argv]
    if len(chosen) != 1: sys.exit(__doc__)
    if chosen[0] == "--testing": send("testing", go, prune)
    elif chosen[0] == "--stable": send("stable", go, prune)
    elif chosen[0] == "--promote": promote(go)
    else: withdraw(go)


if __name__ == "__main__":
    main()
