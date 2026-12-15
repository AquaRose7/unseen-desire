"""THE MOD'S CHECKS ON ENGLISH WORDS (all the game's languages, 2026-12-10): a check that compares text the GAME wrote with an English word
("Open Door", StartsWith("Day of")) works only in an English game. This lists every comparison with a string literal holding a letter -
== / != / Equals / StartsWith / EndsWith / Contains / IndexOf / Replace / Regex / switch case - in p5r.accessibility\\**\\*.cs (not legacy), with
file:line. A line (or the line above it) carrying a settling comment is counted as settled:
    // lang: mod text   - it compares the MOD's own words (its English lines), never the game's
    // lang: id         - it compares an id / a file name / a key, the same in every language
    // lang: English    - the game's English text on purpose: the check is gated on GameLanguage.IsEnglish (what other languages lose: ledger)
    python -X utf8 database\\tools\\lang\\english_checks.py [--all]      (the unsettled ones; --all every one)
Exit 1 while any is unsettled."""
import glob, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.normpath(os.path.join(HERE, "..", "..", "..", "p5r.accessibility"))
PATTERN = re.compile(
    r'(?:==|!=)\s*"[^"]*[A-Za-z][^"]*"'                                   # == "Open Door"
    r'|"[^"]*[A-Za-z][^"]*"\s*(?:==|!=)'                                  # "Open Door" ==
    r'|\.(?:Equals|StartsWith|EndsWith|Contains|IndexOf|LastIndexOf|Replace)\(\s*"[^"]*[A-Za-z][^"]*"'
    r'|\bcase\s+"[^"]*[A-Za-z][^"]*"\s*:'
    r'|\bnew\s+Regex\(\s*@?"'
    r'|Regex\.(?:IsMatch|Match|Matches|Replace)\([^,]+,\s*@?"')
SETTLED = re.compile(r"(?://|;)\s*lang:\s*(mod text|id|English)", re.I)   # "// lang: id", or "; lang: id" after a comment


def main():
    rows, settled = [], 0
    for path in sorted(glob.glob(os.path.join(SRC, "**", "*.cs"), recursive=True)):
        rel = os.path.relpath(path, SRC)
        if rel.startswith("legacy") or os.sep + "legacy" + os.sep in rel or rel.startswith(("bin", "obj")): continue
        lines = open(path, encoding="utf-8").read().split("\n")
        for i, line in enumerate(lines):
            code = line.split("//")[0] if '"' not in line.split("//")[0][-1:] else line
            if not PATTERN.search(code): continue
            if SETTLED.search(line) or (i and SETTLED.search(lines[i - 1])): settled += 1; continue
            rows.append(f"{rel}:{i + 1}: {line.strip()[:150]}")
    show = "--all" in sys.argv
    for r in rows: print(r)
    print(f"{len(rows)} unsettled, {settled} settled")
    sys.exit(1 if rows else 0)


if __name__ == "__main__":
    main()
