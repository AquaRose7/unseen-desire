# walktest_base.py — a copy of walktest compiled against ANOTHER commit's mod files: the OLD side of an old-vs-new sweep of a
# rule in the mod's own navigation code (CorridorRules, RoomRules, WalkMap*), whose walktest builds against the working tree.
# The walktest's own sources come from the working tree (its newest dumps: WT_LINES, WT_SPOTS, the stairs-line count), the
# mod's files from `git show <ref>:<path>`, the .csproj's Include paths rewritten to the copy.
#   python database\tools\walktest_base.py <ref> <out dir>        e.g. main  %TEMP%\wt_base
#   cd <out dir>\walktest ; dotnet run -c Release -- <staging dir> --rooms-stats      (WT_LINES=1: every room's line)
# ⚠ A walktest line that uses a mod member <ref> does not have (WT_STEEP → CorridorRules.SteepCm) fails the build: delete it
# from <out dir>\walktest\Program.cs. 2026-10-27: a first room-line fix changed 91 of 560 lines; a height filter dropped 45
# of 307 stairs lines — this diff showed both.
import os, re, shutil, subprocess, sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ref, base = sys.argv[1], sys.argv[2]
if os.path.isdir(base): shutil.rmtree(base)
dst = os.path.join(base, "walktest")
shutil.copytree(os.path.join(REPO, "database", "tools", "walktest"), dst, ignore=shutil.ignore_patterns("bin", "obj"))
mod = os.path.join(base, "mod")
os.makedirs(mod)
proj = os.path.join(dst, "walktest.csproj")
text = open(proj, encoding="utf-8").read()
prefix = REPO + "\\"
for inc in re.findall(r'Include="([^"]+)"', text):
    if not inc.startswith(prefix): continue
    rel = inc[len(prefix):].replace("\\", "/")
    folder, pattern = rel.rsplit("/", 1)
    names = subprocess.run(["git", "-C", REPO, "ls-tree", "--name-only", ref, folder + "/"], capture_output=True, text=True).stdout.split()
    match = re.compile("^" + re.escape(rel).replace(r"\*", ".*") + "$")
    for f in names:
        if match.match(f):
            data = subprocess.run(["git", "-C", REPO, "show", f"{ref}:{f}"], capture_output=True).stdout
            open(os.path.join(mod, f.rsplit("/", 1)[1]), "wb").write(data)
    text = text.replace(inc, os.path.join(mod, pattern))
open(proj, "w", encoding="utf-8").write(text)
print(f"walktest against {ref}'s mod files: {dst}  ({len(os.listdir(mod))} files in {mod})")
