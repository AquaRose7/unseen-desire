namespace p5r.accessibility.Components;

/// <summary>
/// Whether a line is VOICED: its message text holds the voice-play function — table 3, function 1, "vp" ("Plays a voice sound
/// cue", AtlusScriptLibrary's P5R message library) — AND that token plays the LINE. Voice mode silences only these (Haru,
/// 2026-10-19: "the pop out like load and save etc are not reading when dialog is off"; 2026-10-20: "the protagonist and the
/// silent text still don't read").
/// The tokens (P5R message binary, byte-level, so the loader's byte swap leaves them alone): 0xF0 | n = a function, its id byte
/// (table &lt;&lt; 5 | index) and n * 2 - 2 argument bytes (vp = F7 61 + six arguments, each byte stored + 1); 0x80–0xEF = a
/// two-byte glyph; anything else one byte.
/// What a vp plays (measured on the game's files and sound banks, 2026-10-20; the tool: database\tools\voice_cues.py):
///   argument 4 = the CUE. 0 plays nothing: Joker's thoughts (vp 1 0 0 0 0 0, vp 8 2 65535 0 0 0), unvoiced scene lines and
///                most field talk (the April 9 officer: vp 8 2 1 0 850 0, every one of his lines alike).
///   argument 2 = the BANK. 2 = VOICE_SINGLEWORD.ACB, short grunts shared by many lines — a passer-by's chatter (vp 9 2 65535
///                45401 0 0, 0.9 s for "The police are so lazy... They're practically stealing our taxes."), Joker's "Hm":
///                not the line. 0 = the scene's own voice bank (E105_001.ACB: cue 3 = "How frightening.", 2.8 s).
/// A scene whose bank lacks a cue (or that has no voice bank at all, E108_001) plays nothing for it either: the shipped list
/// event_unvoiced.txt (ParseUnvoiced) names those, checked while that scene plays.
///   argument 2 = 1: the PALACE's bank (SOUND_E\SOUND\DUNGEON\PALACE\VOICE_DUNGEON_nn.ACB). Its visitors' and guards' cues are
///                their lines, but a ruler's field monologue can carry a BOSS bark of a second (Madarame's painting lines: D02_BOSS_031,
///                1.6 s under "The gods, even in their dormancy, are worshipped constantly." — Haru, 2026-11-05: "unvoiced but the
///                mod doesn't read it"): the shipped list palace_unvoiced.txt (ParsePalaceUnvoiced) names those, by field major.
/// </summary>
internal static class MessageVoice
{
    private const byte VoicePlay = (3 << 5) | 1;
    private const int SingleWordBank = 2;
    private const int SceneBank = 0;
    private const int PalaceBank = 1;

    /// <param name="cueMissing">The scene playing now: true for a cue its voice bank does not hold (null: no such list).</param>
    /// <param name="palaceCueShort">The Palace field Joker is in: true for a bank-1 cue that does not voice its line.</param>
    internal static bool HasVoice(ReadOnlySpan<byte> text, Func<int, bool>? cueMissing = null, Func<int, bool>? palaceCueShort = null)
    {
        int i = 0;
        while (i < text.Length)
        {
            byte b = text[i];
            if ((b & 0xF0) == 0xF0)
            {
                int len = 2 + Math.Max(0, (b & 0x0F) * 2 - 2);
                if (b == 0xF7 && i + 1 < text.Length && text[i + 1] == VoicePlay && i + len <= text.Length)
                {
                    int bank = Arg(text, i + 2, 1), cue = Arg(text, i + 2, 3);
                    if (cue != 0 && bank != SingleWordBank && !(bank == SceneBank && cueMissing != null && cueMissing(cue))
                        && !(bank == PalaceBank && palaceCueShort != null && palaceCueShort(cue)))
                        return true;
                }
                i += len;
            }
            else i += b >= 0x80 ? 2 : 1;
        }
        return false;
    }

    /// <summary>THE PAGE ON SCREEN by its own voice token (Haru, 2026-11-15: Mishima's Shadow, E718_071 - "its lines aren't voiced but the mod
    /// doesn't read them"): each of its messages opens on a voiced page (cues 1 - 6, ~1 s clips) and goes on in pages whose own vp has cue 0,
    /// which the game plays nothing for; the whole message counted as voiced, so voice mode kept them all silent. 637 such pages in the game's
    /// files. A page with a vp is judged by it; a page with none returns null - the message's verdict stands (795 pages follow a voiced page with
    /// no vp of their own, where a clip from the page before may still be playing).</summary>
    internal static bool? PageVoice(ReadOnlySpan<byte> page, Func<int, bool>? cueMissing = null, Func<int, bool>? palaceCueShort = null)
        => HasVoicePlay(page) ? HasVoice(page, cueMissing, palaceCueShort) : null;

    /// <summary>Any voice-play token at all, whatever it plays.</summary>
    private static bool HasVoicePlay(ReadOnlySpan<byte> text)
    {
        int i = 0;
        while (i < text.Length)
        {
            byte b = text[i];
            if ((b & 0xF0) == 0xF0)
            {
                int len = 2 + Math.Max(0, (b & 0x0F) * 2 - 2);
                if (b == 0xF7 && i + 1 < text.Length && text[i + 1] == VoicePlay && i + len <= text.Length) return true;
                i += len;
            }
            else i += b >= 0x80 ? 2 : 1;
        }
        return false;
    }

    /// <summary>Argument n (0-based) of a function whose arguments start at <paramref name="at"/>: two bytes, each stored + 1.</summary>
    private static int Arg(ReadOnlySpan<byte> t, int at, int n)
        => ((t[at + n * 2] - 1) & 0xFF) | (((t[at + n * 2 + 1] - 1) & 0xFF) << 8);

    /// <summary>The shipped list (database\gamedata\event_unvoiced.txt): "E108_001 *" = the scene has no voice bank, "E450_101
    /// 38 39" = these cues play nothing in it. Key: (major, minor); value: the cues, or null for every cue.</summary>
    internal static Dictionary<(int Major, int Minor), HashSet<int>?> ParseUnvoiced(string text)
    {
        var map = new Dictionary<(int, int), HashSet<int>?>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts[0].Length != 8 || parts[0][0] != 'E' || parts[0][4] != '_'
                || !int.TryParse(parts[0].AsSpan(1, 3), out int major) || !int.TryParse(parts[0].AsSpan(5, 3), out int minor)) continue;
            if (parts.Length == 2 && parts[1] == "*") { map[(major, minor)] = null; continue; }
            var cues = new HashSet<int>();
            for (int k = 1; k < parts.Length; k++)
                if (int.TryParse(parts[k], out int cue)) cues.Add(cue);
            map[(major, minor)] = cues;
        }
        return map;
    }

    /// <summary>The shipped list (database\gamedata\palace_unvoiced.txt): "F153 30 31 33 35 44" = in field major 153 these bank-1
    /// cues do not voice their line. Key: the field major; value: the cues.</summary>
    internal static Dictionary<int, HashSet<int>> ParsePalaceUnvoiced(string text)
    {
        var map = new Dictionary<int, HashSet<int>>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts[0].Length != 4 || parts[0][0] != 'F' || !int.TryParse(parts[0].AsSpan(1), out int major)) continue;
            var cues = new HashSet<int>();
            for (int k = 1; k < parts.Length; k++)
                if (int.TryParse(parts[k], out int cue)) cues.Add(cue);
            if (cues.Count > 0) map[major] = cues;
        }
        return map;
    }
}
