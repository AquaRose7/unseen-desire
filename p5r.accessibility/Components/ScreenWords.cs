using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE GAME'S WORDS DRAWN AS PICTURES, in every language (Haru, 2026-12-10: "the menus that read in english only ... and the warning and
/// other stuff"; RE §153). About 40 screens draw their words as sprites, which the mod cannot read: each carries an English copy typed
/// from screenshots. database\gamedata\screen_words.txt holds the other languages' words, each read off that language's own picture (the
/// language CPKs hold their own sheets: tools\spd_extract.py renders them): KEY TAB LANG TAB words. A screen asks <see cref="Get"/> with
/// its key and its English copy - English is always the code's own, and the fallback for a key not written yet.
/// </summary>
internal static class ScreenWords
{
    private static readonly object Lock = new();
    private static Dictionary<(string Key, string Lang), string>? _table;

    private static Dictionary<(string Key, string Lang), string> Table()
    {
        lock (Lock)
        {
            if (_table != null) return _table;
            try
            {
                string path = DataPath("screen_words.txt", "gamedata");
                _table = File.Exists(path) ? Parse(File.ReadAllText(path)) : new();
                Log($"[ScreenWords] {_table.Count} words of the game's pictures");
            }
            catch (Exception ex)
            {
                LogError($"[ScreenWords] {ex.GetType().Name}: {ex.Message}");
                _table = new();
            }
            return _table;
        }
    }

    /// <summary>KEY TAB LANG TAB words; '#' lines and empty ones skipped.</summary>
    internal static Dictionary<(string Key, string Lang), string> Parse(string text)
    {
        var table = new Dictionary<(string, string), string>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            string[] p = line.Split('\t');
            if (p.Length == 3 && p[2].Length > 0) table[(p[0], p[1])] = p[2];
        }
        return table;
    }

    /// <summary>HP and SP as the game draws them (INIT_P5CAMP 588 589: PV / PC in French, TP in German, PS / PE in Spanish; RE §153).</summary>
    internal static string Hp => Get("term.hp", "HP");
    internal static string Sp => Get("term.sp", "SP");
    /// <summary>The money word as each language's text writes it (DATJYOKYOHELP "Vous avez donné yens", 円, 元).</summary>
    internal static string Yen => Get("term.yen", "yen");
    /// <summary>The Confidant screens' words as drawn (INIT_P5CAMP 476 RANK, 526 NEXT ABILITY, 790 ARCANA; COMMUNITY\EVENT\COP_RANKUP.SPD 1
    /// RANK UP!). English's own lower-case "rank" mid-sentence.</summary>
    internal static string Rank => Get("coop.rank", "Rank");
    internal static string RankLower => GameLanguage.Code == "EN" ? "rank" : Rank;   // lang: id
    internal static string NextAbility => Get("coop.nextability", "Next ability");
    internal static string ArcanaWord => Get("coop.arcana", "Arcana");
    /// <summary>"Fool Arcana" in English; the drawn word first elsewhere ("Arcane Fou").</summary>
    internal static string ArcanaOf(string name) => GameLanguage.Code == "EN" ? $"{name} Arcana" : $"{ArcanaWord} {name}";   // lang: id
    /// <summary>EXP as the results screen draws it (BATTLE\RESULT.PAC rslt_exp.GMD: PE in Italian, EP in German).</summary>
    internal static string Exp => Get("term.exp", "EXP");
    /// <summary>NEXT LEVEL as the status pages draw it (INIT_P5CAMP 336: NIVEAU SUIV. in French) before the EXP still needed.</summary>
    internal static string NextLevel => Get("term.nextlevel", "Next level in");
    internal static string NextLevelLower => GameLanguage.Code == "EN" ? "next level in" : NextLevel;   // lang: id
    /// <summary>TOTAL EXP (INIT_P5CAMP 586).</summary>
    internal static string TotalExp => Get("term.totalexp", "Total EXP");

    /// <summary>"level" in full, the word each language's own text uses (the screens draw LV, NIV., LIV, NV, PLV; RE §153).</summary>
    internal static string Level => Get("term.level", "level");
    internal static string LevelCap => Level.Length > 0 ? char.ToUpperInvariant(Level[0]) + Level[1..] : Level;
    /// <summary>The Persona page's NEXT SKILL (INIT_P5CAMP 338: COMPÉTENCE SUIV. in French) before a level.</summary>
    internal static string NextSkill => Get("persona.nextskill", "Next skill at");

    /// <summary>The five stats in full, as the game's own text writes them (E780_101 "Force, Magie, Endurance, Agilité et Chance"; the
    /// screens draw short forms, INIT_P5CAMP 340 - 344; RE §153).</summary>
    internal static string[] StatNames => new[] { Get("stat.0", "Strength"), Get("stat.1", "Magic"), Get("stat.2", "Endurance"), Get("stat.3", "Agility"), Get("stat.4", "Luck") };

    /// <summary>A date in the game's language, its own order ("Friday, September 23"; "Vendredi 23 septembre"; "9月23日 金曜日"): the
    /// weekday (0 = Sunday) and the month (1 - 12) by number, their English words the fallback (review's live check, 2026-12-11).</summary>
    internal static string Date(int weekday, int day, int month, string englishWeekday, string englishMonth)
        => Get("day.format", "{w}, {m} {d}").Replace("{w}", Get($"day.weekday.{weekday}", englishWeekday))   // lang: id (a template's placeholders)
                                            .Replace("{m}", Get($"day.month.{month}", englishMonth)).Replace("{d}", day.ToString());   // lang: id (a template's placeholders)

    /// <summary>The five tactics (a unit's + 0x292: 0 Act Freely … 4 Direct Commands) in the game's language: the exe's own table,
    /// one per language (RE §153); the camp's Stats and the battle's Order say them.</summary>
    internal static string Tactic(int t) => (uint)t < (uint)Tactics.Length ? Get($"tactic.{t}", Tactics[t]) : "";

    private static readonly string[] Tactics = { "Act Freely", "Full Assault", "Conserve SP", "Heal/Support", "Direct Commands" };

    /// <summary>A screen's words in the game's language - its picture's own - or <paramref name="english"/> (English, or not written yet).</summary>
    internal static string Get(string key, string english) => Get(key, english, Native.GameLanguage.Code, Native.GameLanguage.IsEnglish ? null : Table());

    internal static string Get(string key, string english, string code, IReadOnlyDictionary<(string Key, string Lang), string>? table)
        => code != "EN" && table != null && table.TryGetValue((key, code), out string? words) ? words : english;   // lang: id
}
