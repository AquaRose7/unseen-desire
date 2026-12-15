"""THE EVENT LINES THE GAME HAS NO VOICE FOR (2026-10-20; Haru: in voice mode "the protagonist and the silent text still don't
read"). A line's voice-play token (vp, F7 61) names a cue; in an in-engine scene the cue is looked up in the scene's own voice
bank (SOUND_E\\SOUND\\EVENT\\E105_001.ACB; a field event's E104_102_00.ACB): 28,413 cued scene lines resolve by that name. Some
scenes carry cues their bank does not hold (E450_101: 2 lines) or have no voice bank at all (E108_001, the principal's lecture:
only an _SE bank): the game plays nothing there, so voice mode must read those lines. This writes them for the mod
(MessageVoice.ParseUnvoiced):
    E450_101 38 39         these cues play nothing in this scene
    E108_001 *             the scene has no voice bank: none of its cued lines is voiced
A cue counts as present when ANY voice bank has it — English, Japanese or the shared BASE ones (either voice language); the
_SE banks are the timeline's sounds, not the lines' (8 cued lines are found only in one). Only a scene the game can PLAY is
listed — it has an event file (BASE\\EVENT\\...\\E108_001.EVT); E395_004's message file has none.

Run: python voice_cues.py            writes database\\gamedata\\event_unvoiced.txt (and prints each scene), then
                                     database\\gamedata\\palace_unvoiced.txt (palace_lines: Palace lines whose clip is not the line)
"""
import glob, os, re, struct

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = r"D:\P5R_Extracted"
OUT = os.path.join(HERE, "..", "gamedata", "event_unvoiced.txt")
BANKS = [os.path.join(GAME, *d.split("/")) for d in ("SOUND_E/SOUND/EVENT", "SOUND_J/SOUND/EVENT", "BASE/SOUND/EVENT")]
SINGLE_WORD_BANK = 2   # vp argument 2 = 2: VOICE_SINGLEWORD.ACB, a grunt (MessageVoice), never the scene's bank


def utf(d, base=0):
    """One CRI @UTF table: (name, rows as dicts). Data columns come back as (absolute offset, size)."""
    assert d[base:base + 4] == b"@UTF"
    o = base + 8
    _, rows_off, str_off, data_off, name_off, ncols, rowlen, nrows = struct.unpack_from(">HHIIIHHI", d, o)
    def s(off):
        p = o + str_off + off
        return d[p:d.index(b"\0", p)].decode("utf-8", "replace")
    sizes = {0: 1, 1: 1, 2: 2, 3: 2, 4: 4, 5: 4, 6: 8, 7: 8, 8: 4, 9: 8, 0xA: 4, 0xB: 8}
    fmts = {0: ">B", 1: ">b", 2: ">H", 3: ">h", 4: ">I", 5: ">i", 6: ">Q", 7: ">q", 8: ">f", 9: ">d"}
    def val(t, q):
        if t == 0xA: return s(struct.unpack_from(">I", d, q)[0])
        if t == 0xB:
            a, n = struct.unpack_from(">II", d, q)
            return (o + data_off + a, n)
        return struct.unpack_from(fmts[t], d, q)[0]
    cols, p = [], o + 24
    for _ in range(ncols):
        flags, nm = d[p], s(struct.unpack_from(">I", d, p + 1)[0])
        p += 5
        const = None
        if flags & 0xF0 == 0x30:
            const = val(flags & 0x0F, p)
            p += sizes[flags & 0x0F]
        cols.append((nm, flags & 0xF0, flags & 0x0F, const))
    rows = []
    for r in range(nrows):
        q, row = o + rows_off + r * rowlen, {}
        for nm, st, t, const in cols:
            if st == 0x50:
                row[nm] = val(t, q)
                q += sizes[t]
            else:
                row[nm] = const
        rows.append(row)
    return s(name_off), rows


def cue_ids(acb):
    d = open(acb, "rb").read()
    off, n = utf(d)[1][0]["CueTable"]
    return {r["CueId"] for r in utf(d, off)[1]} if n else set()


def voice_tokens(bmd):
    """The (bank, cue) of every vp token in a message file (each argument byte is stored + 1)."""
    d, out, i = open(bmd, "rb").read(), [], 0
    while (i := d.find(b"\xf7\x61", i)) >= 0 and i + 14 <= len(d):
        a = [((d[i + 2 + k] - 1) & 0xFF) | (((d[i + 3 + k] - 1) & 0xFF) << 8) for k in range(0, 12, 2)]
        out.append((a[1], a[3]))
        i += 14
    return out


PARTIAL = 0.35   # a voiced page whose clip lasts under 35 % of its text's time (~16 characters a second) says only part of it


def partial_cues(bmd, lengths):
    """Cues whose clip is far shorter than their page's text (Haru, 2026-10-22: a voice that only says "Oh" under a whole
    sentence): voice mode reads those pages too. Measured per page (each page carries its own vp): 4 of 28,775 voiced scene
    pages — Sojiro's 0.4 s under "...You've been coming home late these days." (E244_002), a laugh under a Mementos target's
    speech (E718_071)."""
    d, out, i = open(bmd, "rb").read(), set(), 0
    while (i := d.find(b"\xf7\x61", i)) >= 0 and i + 14 <= len(d):
        a = [((d[i + 2 + k] - 1) & 0xFF) | (((d[i + 3 + k] - 1) & 0xFF) << 8) for k in range(0, 12, 2)]
        bank, cue, j, chars, words, word = a[1], a[3], i + 14, 0, 0, False
        while j < len(d) and d[j] != 0:
            b = d[j]
            if b & 0xF0 == 0xF0:
                n = 2 + max(0, (b & 0x0F) * 2 - 2)
                if b == 0xF2 and j + 1 < len(d) and d[j + 1] == 0x23: break     # the page's [w] (func_1_3): its end
                j += n
                continue
            if b >= 0x80: j += 2; chars += 1; continue
            letter = (0x41 <= b <= 0x5A) or (0x61 <= b <= 0x7A) or b == 0x27
            words += letter and not word
            word = letter
            chars += 1
            j += 1
        ms = lengths.get(cue)
        if bank == 0 and cue and ms and words >= 4 and ms < PARTIAL * chars * 60: out.add(cue)
        i += 14
    return out


def cue_lengths(acb):
    d = open(acb, "rb").read()
    off, n = utf(d)[1][0]["CueTable"]
    return {r["CueId"]: r["Length"] for r in utf(d, off)[1] if r["Length"] < 600000} if n else {}


PALACE_OUT = os.path.join(HERE, "..", "gamedata", "palace_unvoiced.txt")
PALACE_BANK = 1        # vp argument 2 = 1: the Palace's own bank, SOUND_E\SOUND\DUNGEON\PALACE\VOICE_DUNGEON_nn.ACB
# A Palace field's major -> its bank nn (D01 Kamoshida … D07 Shido; the notes' field majors): checked on D02, whose museum
# visitors' cues D02_MB01_000… fit FNPC153's lines (74–174 % of their reading time).
PALACE_OF_MAJOR = {151: 1, 152: 1, 153: 2, 154: 3, 155: 4, 156: 5, 150: 6, 159: 7}
PALACE_PARTIAL = 0.5   # the Palace bank's BOSS barks under Madarame's painting lines: 22–45 %; its voiced lines: 74 % and up


def page_chars(d, j):
    """(characters, words) of the page starting at j, up to its end or the message's (as partial_cues counts them). A field
    script's page ends on F1 21 (FSCR0152: "How dare you imbeciles defy me!?" 0A F1 21, then the next page), a scene's on F2 23."""
    chars = words = 0
    word = False
    while j < len(d) and d[j] != 0:
        b = d[j]
        if b & 0xF0 == 0xF0:
            if j + 1 < len(d) and (b, d[j + 1]) in ((0xF2, 0x23), (0xF1, 0x21)): break
            j += 2 + max(0, (b & 0x0F) * 2 - 2)
            continue
        if b >= 0x80: j += 2; chars += 1; continue
        letter = (0x41 <= b <= 0x5A) or (0x61 <= b <= 0x7A) or b == 0x27
        words += letter and not word
        word = letter
        chars += 1
        j += 1
    return chars, words


def palace_lines():
    """THE PALACE LINES WHOSE CLIP IS NOT THE LINE (Haru, 2026-11-05: Madarame's voice in his paintings — "a dialog that is
    unvoiced but the mod doesn't read it"). A Palace field line with a bank-1 token plays a cue of the Palace's own bank: the
    museum visitors' cues are their whole lines, but Madarame's painting monologues carry his BOSS barks (D02_BOSS_030, 1.2 s
    under a 5 s line; one cue under two different lines). Written as "F153 30 31 33 35 44": in field major 153, these bank-1 cues
    do not voice their line — voice mode reads it (MessageVoice). A cue partial under one line and whole under another in the same
    field is left out (printed): it stays voiced."""
    lengths = {}
    for major, n in PALACE_OF_MAJOR.items():
        acb = os.path.join(GAME, "SOUND_E", "SOUND", "DUNGEON", "PALACE", f"VOICE_DUNGEON_{n:02d}.ACB")
        if os.path.exists(acb): lengths[major] = cue_lengths(acb)
    partial, whole = {}, {}
    files = glob.glob(os.path.join(GAME, "EN", "FIELD", "**", "*.BF"), recursive=True) \
        + glob.glob(os.path.join(GAME, "EN", "SCRIPT", "FIELD", "*.BF"))
    for bf in sorted(files):
        m = re.match(r"(?:FHIT_|FNPC|FSCR0|FINI_|ENPC)(\d{3})", os.path.basename(bf).upper())
        if not m or int(m.group(1)) not in lengths: continue
        major = int(m.group(1))
        d, i = open(bf, "rb").read(), 0
        while (i := d.find(b"\xf7\x61", i)) >= 0 and i + 14 <= len(d):
            a = [((d[i + 2 + k] - 1) & 0xFF) | (((d[i + 3 + k] - 1) & 0xFF) << 8) for k in range(0, 12, 2)]
            bank, cue = a[1], a[3]
            i += 14
            if bank != PALACE_BANK or not cue or (ms := lengths[major].get(cue)) is None: continue
            chars, words = page_chars(d, i)
            if words < 4: continue
            (partial if ms < PALACE_PARTIAL * chars * 60 else whole).setdefault(major, set()).add(cue)
    lines = []
    for major in sorted(partial):
        mixed = partial[major] & whole.get(major, set())
        if mixed: print(f"F{major}: cues {sorted(mixed)} are partial under one line and whole under another — left voiced")
        if cues := sorted(partial[major] - mixed): lines.append(f"F{major} " + " ".join(map(str, cues)))
    with open(PALACE_OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write("# Palace field lines whose voice (a bank-1 cue of the Palace's VOICE_DUNGEON bank) lasts under half of the line:\n"
                "# voice mode reads them (MessageVoice). \"F153 30 31\" = field major 153, those cues. Written by\n"
                "# database\\tools\\voice_cues.py — do not edit.\n")
        f.write("\n".join(lines) + "\n")
    print("\n".join(lines))
    print(f"{len(lines)} Palace fields -> {os.path.normpath(PALACE_OUT)}")


def main():
    banks = {}
    for folder in BANKS:
        for acb in glob.glob(os.path.join(folder, "E*.ACB")):
            if acb.upper().endswith("_SE.ACB"): continue
            name = os.path.basename(acb)[:8]   # E105_001 of E105_001.ACB / E104_102_00.ACB
            banks.setdefault(name, set()).update(cue_ids(acb))
    english = {}                           # the clips' lengths, from the English banks (the voices the player hears)
    for acb in glob.glob(os.path.join(BANKS[0], "E*.ACB")):
        if not acb.upper().endswith("_SE.ACB"):
            english.setdefault(os.path.basename(acb)[:8], {}).update(cue_lengths(acb))
    playable = {os.path.basename(p)[:-4].upper() for p in glob.glob(os.path.join(GAME, "BASE", "EVENT", "**", "E*.EVT"), recursive=True)}
    lines = []
    for bmd in sorted(glob.glob(os.path.join(GAME, "EN", "EVENT_DATA", "MESSAGE", "*", "E*.BMD"))):
        code = os.path.basename(bmd)[:-4]
        if len(code) != 8 or code.upper() not in playable: continue   # E113_001_LIPTEST, E395_004: never played as a scene
        cued = {cue for bank, cue in voice_tokens(bmd) if cue != 0 and bank != SINGLE_WORD_BANK}
        if not cued: continue
        if code not in banks:
            lines.append(f"{code} *")
        elif missing := sorted((cued - banks[code]) | partial_cues(bmd, english.get(code, {}))):
            lines.append(f"{code} " + " ".join(map(str, missing)))
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write("# Scene lines whose voice cue is in none of the scene's voice banks, or whose clip says only part of the line:\n"
                "# voice mode reads them (MessageVoice). \"*\" = the scene has no voice bank. Written by database\\tools\\voice_cues.py\n"
                "# — do not edit.\n")
        f.write("\n".join(lines) + "\n")
    print("\n".join(lines))
    print(f"{len(lines)} scenes -> {os.path.normpath(OUT)}")


if __name__ == "__main__":
    main()
    palace_lines()
