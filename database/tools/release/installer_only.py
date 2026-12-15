"""A NEW INSTALLER ALONE, the mod's release unchanged: publishes installer\\P5RAccessInstaller as build_release.py does (scanned for
personal paths) into release\\site. A full build_release.py would rebuild the mod's DLL too, and the DLL carries its git commit:
every player would download a "new" DLL with the same code (release day 2026-10-30: the installer got the mirror and eight
downloads at once). Then publish_update.py sends the installer alone (the store and the list are unchanged).

  python database\\tools\\release\\installer_only.py
"""
import os, shutil, sys

sys.path.insert(0, os.path.dirname(__file__))
import build_release as br


def main():
    pub = os.path.join(br.OUT, "installer")
    shutil.rmtree(pub, ignore_errors=True)
    br.sh(br.DOTNET, "publish", os.path.join(br.REPO, "installer", "P5RAccessInstaller", "P5RAccessInstaller.csproj"), "-c", "Release",
          "-o", pub, "--nologo", "-v", "minimal")
    hits = br.scan(pub)
    if hits:
        print("\nPERSONAL PATHS IN THE INSTALLER:"); [print("  ", h) for h in hits]; sys.exit(2)
    exe = f"{br.NAME} Installer.exe"
    shutil.copy2(os.path.join(pub, exe), os.path.join(br.SITE, exe))
    print(f"-> {os.path.join(br.SITE, exe)} ({os.path.getsize(os.path.join(br.SITE, exe)) / 1048576:.1f} MB)")


if __name__ == "__main__":
    main()
