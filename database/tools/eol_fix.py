# Restores each changed file's line endings (usage: python database\tools\eol_fix.py [base commit, default main]): a file that existed at the baseline commit gets its baseline style (CRLF or
# LF, by majority); a new file gets the majority style of the baseline files in its folder (else its own). Text files only.
# It also REPORTS the control characters a lost backslash leaves in a changed file (never fixes them blindly).
import os, subprocess, collections
import sys
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
BASE = sys.argv[1] if len(sys.argv) > 1 else "main"
TEXT = (".cs", ".md", ".py", ".json", ".txt", ".csproj", ".ps1", ".tsv", ".targets", ".gitignore")


def git(*a):
    return subprocess.run(["git", *a], capture_output=True).stdout


def style(b):
    crlf = b.count(b"\r\n"); lf = b.count(b"\n") - crlf
    return None if crlf + lf == 0 else ("crlf" if crlf >= lf else "lf")


changed = set(git("diff", "--name-only", BASE).decode().split("\n")) | set(git("ls-files", "--others", "--exclude-standard").decode().split("\n"))
changed = {f for f in changed if f and os.path.isfile(f) and f.endswith(TEXT)}
base_files = git("ls-tree", "-r", "--name-only", BASE).decode().split("\n")
folder_style = collections.defaultdict(collections.Counter)
for f in base_files:
    if f.endswith(".cs"):
        s = style(git("show", f"{BASE}:{f}"))
        if s: folder_style[os.path.dirname(f)][s] += 1

for f in sorted(changed):
    now = open(f, "rb").read()
    old = git("show", f"{BASE}:{f}") if f in base_files else None
    want = style(old) if old else (folder_style[os.path.dirname(f)].most_common(1)[0][0] if folder_style[os.path.dirname(f)] else style(now))
    if want is None: continue
    norm = now.replace(b"\r\n", b"\n")
    fixed = norm.replace(b"\n", b"\r\n") if want == "crlf" else norm
    if fixed != now:
        open(f, "wb").write(fixed)
        print(f"{style(now) or '?':4} -> {want:4}  {f}  ({'baseline' if old else 'new, folder style'})")


# A LOST BACKSLASH: a shell or a heredoc ate it and left a control character — "plans\2026" became an octal escape (a C1
# character), "tools\voice_cues" a vertical tab, "screenshots\014_" a form feed, "database\tools" a tab inside a word. Twelve
# were found over the notes, tools and code on 2026-10-26, written over weeks; reported here so a new one shows at once.
import re
LOST = re.compile(rb"[\x07\x08\x0b\x0c]|\xc2[\x80-\x9f]")
LOST_TAB = re.compile(rb"(?<=[A-Za-z])\t(?=[a-z])")   # not in a .tsv, where tabs are the columns
for f in sorted(changed):
    for n, line in enumerate(open(f, "rb").read().split(b"\n"), 1):
        m = LOST.search(line) or (None if f.endswith(".tsv") else LOST_TAB.search(line))
        if m:
            print(f"LOST BACKSLASH?  {f}:{n}: {line[max(0, m.start() - 40): m.end() + 30]!r}")
