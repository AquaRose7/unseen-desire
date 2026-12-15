"""TURN A FILE'S SPOKEN ENGLISH INTO ModWords CALLS (plan database\\plans\\2026-12-12-mod-words.md), line by line, by hand-picked lines:

    python -X utf8 database\\tools\\lang\\mod_words_convert.py FILE --list                 the candidate lines (English literals)
    python -X utf8 database\\tools\\lang\\mod_words_convert.py FILE PREFIX LINES [--dry]   convert the literals on LINES (1-based,
                                                                                      "12,15,30-34") into ModWords calls keyed
                                                                                      PREFIX.<slug>

A plain literal "Not typed." becomes ModWords.Get("prefix.not_typed", "Not typed."); an interpolated one $"Walking to {name}, {d:F1} m"
becomes ModWords.Fill("prefix.walking_to", "Walking to {name}, {d} m", ("name", name), ("d", ModWords.Decimal(d, "F1"))) - a slot is
named after its expression's last identifier, else s1, s2 ...; ":N0" goes in as a number (ModWords writes it), any other format through
ModWords.Decimal. A literal whose holes hold quotes, or a verbatim / raw one, is left alone and reported: convert it by hand. Files outside
the Components namespace get "Components.ModWords". Then: mod_words_check.py --keys PREFIX, the translations, --add."""
import os, re, sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
SRC = os.path.join(ROOT, "p5r.accessibility")
CAND = re.compile(r'(\$?)"((?:[^"\\]|\\.)*)"')


def literals(line):
    """The string literals of a code line, comments left out: (start, end, interpolated, body, complex) - complex = a hole holds a
    quote or a verbatim / raw literal (left alone)."""
    out, i, n = [], 0, len(line)
    while i < n:
        c = line[i]
        if line.startswith("//", i): break
        if c == "'":   # a char literal
            j = line.find("'", i + 2) if line[i + 1:i + 2] == "\\" else i + 2
            i = (j if j > 0 else i + 1) + 1; continue
        interp = c == "$" and line[i + 1:i + 2] == '"'
        verbatim = c == "@" and line[i + 1:i + 2] == '"' or line.startswith('$@"', i) or line.startswith('@$"', i)
        if verbatim:
            j = line.find('"', i + 3)
            while j > 0 and line[j + 1:j + 2] == '"': j = line.find('"', j + 2)
            out.append((i, (j if j > 0 else n - 1) + 1, False, "", True)); i = (j if j > 0 else n - 1) + 1; continue
        if c == '"' or interp:
            start = i
            i += 2 if interp else 1
            depth, cplx, body_start = 0, False, i
            while i < n:
                ch = line[i]
                if depth == 0 and ch == "\\": i += 2; continue
                if interp and ch == "{":
                    if depth == 0 and line[i + 1:i + 2] == "{": i += 2; continue
                    depth += 1; i += 1; continue
                if interp and ch == "}" and depth > 0: depth -= 1; i += 1; continue
                if interp and ch == "}" and depth == 0 and line[i + 1:i + 2] == "}": i += 2; continue
                if ch == '"' and depth > 0:   # a string inside a hole
                    cplx = True
                    k = i + 1
                    while k < n and line[k] != '"': k += 2 if line[k] == "\\" else 1
                    i = k + 1; continue
                if ch == '"' and depth == 0: break
                i += 1
            out.append((start, i + 1, interp, line[body_start:i], cplx))
            i += 1; continue
        i += 1
    return out


def lines_of(spec):
    out = set()
    for part in spec.split(","):
        if "-" in part:
            a, b = part.split("-"); out.update(range(int(a), int(b) + 1))
        elif part: out.add(int(part))
    return out


SAME = {}   # template -> slug, this run: the same English, the same key


def slug(text, used):
    if text in SAME: return SAME[text]
    words = re.findall(r"[a-z0-9]+", re.sub(r"\{[^}]*\}", " ", text.lower()))
    base = "_".join(words[:4]) or "line"
    s, n = base, 2
    while s in used:
        s = f"{base}_{n}"; n += 1
    used.add(s)
    SAME[text] = s
    return s


def split_holes(body):
    """An interpolated literal's body -> (template, [(slot, expr, fmt)]) or None when a hole holds a quote or braces nest."""
    out, holes, i, names = [], [], 0, set()
    while i < len(body):
        c = body[i]
        if body.startswith("{{", i) or body.startswith("}}", i):
            out.append(body[i:i + 2]); i += 2; continue
        if c == "{":
            j, depth = i + 1, 1
            while j < len(body) and depth:
                if body[j] == "{": depth += 1
                elif body[j] == "}": depth -= 1
                j += 1
            inner = body[i + 1:j - 1]
            if '"' in inner or "{" in inner: return None
            expr, fmt = inner, None
            m = re.match(r"^(.*?)(?<![:?]):([A-Za-z0-9.#,]+)$", inner)
            if m and "?" not in inner: expr, fmt = m.group(1), m.group(2)
            name = f"s{len(holes) + 1}"   # by place: the same sentence is one key whatever its holes are called
            names.add(name)
            holes.append((name, expr.strip(), fmt))
            out.append("{" + name + "}")
            i = j
            continue
        out.append(c); i += 1
    return "".join(out), holes


def convert(path, prefix, wanted, dry):
    s = open(path, encoding="utf-8", newline="").read()
    nl = "\r\n" if "\r\n" in s else "\n"
    ns = re.search(r"^namespace ([\w.]+);", s, re.M)
    mw = "ModWords" if ns and ns.group(1).startswith("p5r.accessibility.Components") else "Components.ModWords"
    lines = s.split(nl)
    used = set()
    for m in re.finditer(r'ModWords\.(?:Get|Fill)\("' + re.escape(prefix) + r'\.([a-z0-9_]+)",\s*"((?:[^"\\]|\\.)*)"', s):
        used.add(m.group(1)); SAME[m.group(2)] = m.group(1)   # keys this file has already: the same English reuses its key
    done, skipped = 0, []
    for n in sorted(wanted):
        line = lines[n - 1]
        def repl(m):
            nonlocal done
            dollar, body = m.group(1), m.group(2)
            if not re.search(r"[A-Za-z]{2}", body): return m.group(0)
            if not re.search(r"[A-Z .,!?:]", re.sub(r"\{[^}]*\}", "", body)) and " " not in body.strip():   # a bare lower-case word: a key
                return m.group(0)
            # an identifier-like first argument of a constructor, a register or a dictionary key: leave (the code compares it)
            if re.search(r'(?:new\(|Register\(|Key\(|Add\(\(|\[)\s*$', line[:m.start()]) and not re.search(r"[.!?]$", body.strip()): return m.group(0)
            pre = line[:m.start()]
            if not dollar:
                done += 1
                return f'{mw}.Get("{prefix}.{slug(body, used)}", "{body}")'
            r = split_holes(body)
            if r is None: skipped.append((n, m.group(0))); return m.group(0)
            template, holes = r
            if not re.search(r"[A-Za-z]{2}", re.sub(r"\{[^}]*\}", "", template)): return m.group(0)   # no words: nothing to say
            if not holes:
                done += 1
                return f'{mw}.Get("{prefix}.{slug(template, used)}", "{template}")'
            args = []
            for name, expr, fmt in holes:
                if fmt in (None, "N0"): args.append(f'("{name}", {expr})')
                elif re.fullmatch(r"[XxDd]\d*", fmt): args.append(f'("{name}", ({expr}).ToString("{fmt}"))')   # integral only: Decimal's double would throw
                else: args.append(f'("{name}", {mw}.Decimal({expr}, "{fmt}"))')
            done += 1
            return f'{mw}.Fill("{prefix}.{slug(template, used)}", "{template}", {", ".join(args)})'
        new, last = [], 0
        for start, end, interp, body, cplx in literals(line):
            if cplx: 
                if re.search(r"[A-Za-z]{2}", body): skipped.append((n, line[start:end]))
                continue
            class M:   # the old regex match's shape for repl
                pass
            mm = M(); mm.group = lambda k, a=("$" if interp else ""), b=body, t=line[start:end]: t if k == 0 else (a if k == 1 else b)
            mm.start = lambda st=start: st
            new.append(line[last:start]); new.append(repl(mm)); last = end
        new.append(line[last:])
        lines[n - 1] = "".join(new)
        if dry and lines[n - 1] != line: print(f"{n}: {lines[n - 1].strip()[:220]}")
    if not dry: open(path, "w", encoding="utf-8", newline="").write(nl.join(lines))
    for n, lit in skipped: print(f"SKIPPED {n}: {lit[:120]}")
    print(f"{done} literals converted{' (dry)' if dry else ''}, {len(skipped)} skipped")


def listing(path):
    skip = re.compile(r'Log(?:Debug|Error|Once)?\(|^\s*//|///|ModWords\.|ScreenWords\.Get|nameof\(|FindNode\(|Name = "|"P5RAccess|\[DllImport')
    for n, line in enumerate(open(path, encoding="utf-8").read().split("\n"), 1):
        if skip.search(line): continue
        if any(re.search(r"[a-z]{2}", body) for _, _, _, body, _ in literals(line)):
            print(f"{n:5}: {line.strip()[:200]}")


if __name__ == "__main__":
    a = sys.argv[1:]
    path = a[0] if os.path.isabs(a[0]) else os.path.join(SRC, a[0])
    if a[1] == "--list": listing(path)
    else: convert(path, a[1], lines_of(a[2]), "--dry" in a)
