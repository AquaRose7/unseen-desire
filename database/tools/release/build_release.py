"""Build a release of the mod: the package (the mod + the Reloaded II mods it needs), its file list, the per-file store the
installer's updater fetches from, a full zip for a manual install, and the published installer.

  python database\\tools\\release\\build_release.py [--notes "what changed"]

Output (release\\ in the repo, git-ignored):
  release\\staging\\Mods\\<mod>\\...           the package as it installs (Reloaded's Mods folder)
  release\\site\\manifest.json                 version, notes, Reloaded II's pinned build, every file + size + SHA-256
  release\\site\\files\\<sha256>               each file once, named by its hash (an update downloads only changed ones)
  release\\site\\<Name> Installer.exe          the installer (self-contained, one file)
  release\\site\\<Name>-<version>.zip          the whole package for a manual install
The site folder is what goes to heavenay.com/unseenDesire/ — uploaded only with Haru's yes.

Before anything is written to site\\ every staged file is SCANNED for the developer's personal paths and names (Haru,
2026-10-29: "if you can hide my pc location from them"); one hit stops the build.
"""
import private_settings
import hashlib, json, os, re, shutil, subprocess, sys, zipfile

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(REPO, "release")
STAGING = os.path.join(OUT, "staging")
SITE = os.path.join(OUT, "site")
DOTNET = r"C:\Program Files\dotnet\dotnet.exe"
DEV_MODS = r"D:\H I O\persona 5 royal mods\Mods"          # the dependency mods are taken from the developer's Reloaded
MOD_ID = "p5r.accessibility"
NAME = "Unseen Desire"                                       # keep in step with installer\P5RAccessInstaller\Product.cs
EXPECT = f"{NAME} - what to expect.txt"
RELOADED_VERSION = "1.31.0"
RELOADED_URL = f"https://github.com/Reloaded-Project/Reloaded-II/releases/download/{RELOADED_VERSION}/Release.zip"

# never shipped: the developer's settings and tests, debug symbols, the extracted game data, caches built at run time
SKIP_FILES = {"mod_settings.json", "mod_settings.json.tmp", "battle_test.txt", "event_test.txt", "installed_release.json",
              "installer_options.json"}   # the installer's note in the mod folder: never shipped, or a new player's boxes start wrong
SKIP_EXT = {".pdb", ".log", ".exp", ".lib"}
SKIP_DIRS = {"GameData", "Cache", "Bind"}

# the scan: any of these in any staged file (as ASCII / UTF-8 or UTF-16) stops the build
# (not "C:\Users\" alone: NAudio's and Reloaded's own DLLs carry THEIR authors' build paths)
PERSONAL = [re.escape(w) for w in private_settings.PERSONAL_WORDS] + [r"H I O", r"Downloads\\Release", r"P5R_Extracted", r"D:\\Downloads",
            r"Program Files \(x86\)\\Steam\\steamapps\\common\\P5R\\Persona 5 Royal Access"]


def sh(*args):
    print(">", " ".join(f'"{a}"' if " " in a else a for a in args), flush=True)
    subprocess.run(args, check=True)


def deps_closure():
    info = {}
    for d in os.listdir(DEV_MODS):
        p = os.path.join(DEV_MODS, d, "ModConfig.json")
        if os.path.exists(p):
            c = json.load(open(p, encoding="utf-8-sig"))
            info[c["ModId"]] = (d, c.get("ModDependencies", []))
    need, todo = [], list(info[MOD_ID][1])
    while todo:
        m = todo.pop(0)
        if m in need: continue
        if m not in info: sys.exit(f"dependency {m} is not in {DEV_MODS}")
        need.append(m)
        todo += info[m][1]
    return [(m, info[m][0]) for m in need]


def copy_tree(src, dst):
    for root, dirs, files in os.walk(src):
        dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
        for f in files:
            if f in SKIP_FILES or os.path.splitext(f)[1].lower() in SKIP_EXT: continue
            s = os.path.join(root, f)
            t = os.path.join(dst, os.path.relpath(s, src))
            os.makedirs(os.path.dirname(t), exist_ok=True)
            shutil.copy2(s, t)


def scan(root):
    pats = [re.compile(p.encode(), re.I) for p in PERSONAL] + [re.compile(p.encode("utf-16-le"), re.I) for p in PERSONAL]
    hits = []
    for r, _, files in os.walk(root):
        for f in files:
            b = open(os.path.join(r, f), "rb").read()
            for p in pats:
                m = p.search(b)
                if m: hits.append(f"{os.path.relpath(os.path.join(r, f), root)}: {m.group(0)[:60]!r}")
    return hits


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""): h.update(chunk)
    return h.hexdigest()


def reloaded_sha256():
    """The pinned Reloaded II zip's SHA-256 (the installer checks its download against it): fetched once into release\\cache."""
    cache = os.path.join(OUT, "cache", f"Reloaded-II-{RELOADED_VERSION}-Release.zip")
    if not os.path.exists(cache):
        os.makedirs(os.path.dirname(cache), exist_ok=True)
        print("fetching", RELOADED_URL, flush=True)
        # curl (Windows' certificate store): Python's own SSL here lacks GitHub's issuer
        subprocess.run(["curl", "-sSfL", "-o", cache + ".part", RELOADED_URL], check=True)
        os.replace(cache + ".part", cache)
    return sha256(cache)


def render_readme(version):
    """installer\\README-template.txt with the name, the version and the key lists of the mod menu's own Help (help_content.json:
    one list, so the README never disagrees with what the mod says)."""
    sys.path.insert(0, os.path.join(REPO, "database", "tools"))
    from help_json import load
    help_ = load()

    def keys(group):
        out = []
        for g in help_[group]:
            out.append(f"{g['name']}:")
            out += [f"- {i['name']}: {i['text']}" for i in g.get("items", [])]
            out.append("")
        return "\n".join(out).rstrip()

    t = open(os.path.join(REPO, "installer", "README-template.txt"), encoding="utf-8").read()
    return (t.replace("{NAME}", NAME).replace("{VERSION}", version)
             .replace("{KEYS_KEYBOARD}", keys("help")).replace("{KEYS_CONTROLLER}", keys("controller")))


def main():
    notes = sys.argv[sys.argv.index("--notes") + 1] if "--notes" in sys.argv else ""
    version = json.load(open(os.path.join(REPO, MOD_ID, "ModConfig.json"), encoding="utf-8-sig"))["ModVersion"]
    for d in (STAGING, SITE): shutil.rmtree(d, ignore_errors=True)
    mods = os.path.join(STAGING, "Mods")

    # 1. the mod: a Release build with no debug symbols and no build paths inside
    built = os.path.join(OUT, "modbuild")
    shutil.rmtree(built, ignore_errors=True)
    sh(DOTNET, "build", os.path.join(REPO, MOD_ID, f"{MOD_ID}.csproj"), "-c", "Release", "-o", built, "--nologo", "-v", "minimal",
       "-p:DebugType=none", "-p:Deterministic=true", f"-p:PathMap={REPO}=.")
    copy_tree(built, os.path.join(mods, MOD_ID))
    # the sounds locked in one file (Haru: "encrypt the sounds file that my friend uses"); no loose .wav ships
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import sound_pack
    moddir = os.path.join(mods, MOD_ID)
    wavs = [(f, os.path.join(moddir, f)) for f in os.listdir(moddir) if f.lower().endswith(".wav")]
    pak = os.path.join(moddir, "sounds.pak")
    sound_pack.pack(wavs, pak)
    back = sound_pack.unpack(pak)
    assert all(back[n] == open(p, "rb").read() for n, p in wavs) and len(back) == len(wavs), "the sound pack does not read back"
    for _, p in wavs: os.remove(p)
    print(f"sounds: {len(wavs)} locked in sounds.pak ({os.path.getsize(pak) / 1048576:.1f} MB)")
    shutil.copy2(os.path.join(REPO, "installer", "THIRD-PARTY.txt"), os.path.join(mods, MOD_ID, "THIRD-PARTY.txt"))
    shutil.copy2(os.path.join(REPO, "LICENSE"), os.path.join(mods, MOD_ID, "LICENSE.txt"))
    # Haru's page on the mod's status and limits (written with Haru, 2026-10-29), beside the README
    shutil.copy2(os.path.join(REPO, "installer", "WHAT-TO-EXPECT.txt"), os.path.join(mods, MOD_ID, EXPECT))
    readme = render_readme(version)
    open(os.path.join(mods, MOD_ID, "README.txt"), "w", encoding="utf-8", newline="\r\n").write(readme)

    # 2. the Reloaded II mods it needs, as they run on the developer's PC (their caches and run-time folders left out)
    for mod_id, folder in deps_closure():
        copy_tree(os.path.join(DEV_MODS, folder), os.path.join(mods, folder))
        print("  +", folder)

    # 3. the scan
    hits = scan(STAGING)
    if hits:
        print("\nPERSONAL PATHS FOUND — nothing published:"); [print("  ", h) for h in hits]
        sys.exit(2)
    print("scan: no personal paths")

    # 4. the file list and the store
    files = []
    store = os.path.join(SITE, "files")
    os.makedirs(store, exist_ok=True)
    for r, _, fs in os.walk(STAGING):
        for f in fs:
            p = os.path.join(r, f)
            rel = os.path.relpath(p, STAGING).replace("\\", "/")
            h = sha256(p)
            files.append({"path": rel, "size": os.path.getsize(p), "sha256": h})
            t = os.path.join(store, h)
            if not os.path.exists(t): shutil.copy2(p, t)
    files.sort(key=lambda x: x["path"].lower())
    # each mod folder's version: the installer keeps a player's NEWER copy of a dependency (review, 2026-10-29)
    mod_versions = {}
    for d in os.listdir(mods):
        cfg = os.path.join(mods, d, "ModConfig.json")
        if os.path.exists(cfg): mod_versions[d] = json.load(open(cfg, encoding="utf-8-sig")).get("ModVersion", "")
    manifest = {"version": version, "notes": notes, "reloadedUrl": RELOADED_URL, "reloadedVersion": RELOADED_VERSION,
                "reloadedSha256": reloaded_sha256(), "mods": mod_versions, "files": files}
    json.dump(manifest, open(os.path.join(SITE, "manifest.json"), "w", encoding="utf-8"), indent=2)

    # 5. the MANUAL zip: the README, the licence and the notice on top (as the P4G release's README.md), then Reloaded's Mods
    #    folder; the mod extracts its game data itself on the first start
    z = os.path.join(SITE, f"{NAME.replace(' ', '-')}-{version}.zip")
    top = os.path.join(mods, MOD_ID)
    with zipfile.ZipFile(z, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for name in ("README.txt", EXPECT, "LICENSE.txt", "THIRD-PARTY.txt"): zf.write(os.path.join(top, name), name)
        for f in files: zf.write(os.path.join(STAGING, f["path"].replace("/", os.sep)), f["path"])

    # 6. the installer
    pub = os.path.join(OUT, "installer")
    shutil.rmtree(pub, ignore_errors=True)
    sh(DOTNET, "publish", os.path.join(REPO, "installer", "P5RAccessInstaller", "P5RAccessInstaller.csproj"), "-c", "Release", "-o", pub,
       "--nologo", "-v", "minimal")
    exe = f"{NAME} Installer.exe"
    shutil.copy2(os.path.join(pub, exe), os.path.join(SITE, exe))
    hits = scan(pub)
    if hits: print("\nPERSONAL PATHS IN THE INSTALLER:"); [print("  ", h) for h in hits]; sys.exit(2)

    total = sum(f["size"] for f in files)
    print(f"\n{NAME} {version}: {len(files)} files, {total / 1048576:.1f} MB; zip {os.path.getsize(z) / 1048576:.1f} MB; "
          f"installer {os.path.getsize(os.path.join(SITE, exe)) / 1048576:.1f} MB\n-> {SITE}")


if __name__ == "__main__":
    main()
