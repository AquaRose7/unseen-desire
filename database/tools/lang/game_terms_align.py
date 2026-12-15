"""THE GAME'S OWN WORD FOR A TERM, IN EVERY LANGUAGE (2026-12-14, the descriptions' translators): for each English term, every game page
whose English holds it, and in each other language the phrase (1 - 4 words, or 2 - 8 characters for JP / KR / SC / TC) found on most
of those pages and rarely elsewhere - the game's own rendering, by its use, not a translation.
    python -X utf8 database\\tools\\lang\\game_terms_align.py FR,DE,ES "Phantom Thieves" "calling card" ...
Prints per term and language the best three candidates with their share of the term's pages. Uses game_word.py's cached index."""
import collections, math, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import game_word as gw

CJK = {"JP", "KR", "SC", "TC"}


def grams(text, lang):
    text = text.replace("\n", " ")
    if lang in CJK:
        t = re.sub(r"\s+", "", text)
        return {t[i:i + n] for n in range(2, 9) for i in range(len(t) - n + 1)}
    w = re.findall(r"[\w'’-]+", text.lower())
    return {" ".join(w[i:i + n]) for n in range(1, 5) for i in range(len(w) - n + 1)}


def main():
    langs = sys.argv[1].split(",")
    terms = sys.argv[2:]
    en = gw.index("EN")
    idx = {c: gw.index(c) for c in langs}
    for c in langs:
        df = collections.Counter()
        pages = list(idx[c].values())
        sample = pages[:: max(1, len(pages) // 20000)]
        for _, t in sample: df.update(grams(t, c))
        n_all = len(sample)
        for term in terms:
            keys = [k for k, (_, t) in en.items() if term.lower() in t.replace("\n", " ").lower()]
            if not keys: print(f"{c} {term}: no page"); continue
            cnt = collections.Counter()
            for k in keys:
                if k in idx[c]: cnt.update(grams(idx[c][k][1], c))
            n = len(keys)
            scored = []
            for g, v in cnt.items():
                if v < max(2, n * 0.25): continue
                bg = df.get(g, 0) / n_all
                scored.append((v / n / math.sqrt(bg + 1e-4), v, g))
            scored.sort(reverse=True)
            best = ", ".join(f"{g} ({v}/{n})" for _, v, g in scored[:3])
            print(f"{c} {term}: {best}")


if __name__ == "__main__":
    main()
