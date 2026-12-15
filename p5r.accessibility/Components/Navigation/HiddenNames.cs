using System.Text;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE NAMES THE GAME HIDES, as its nine languages write them (FLDPLACENAME 250, 439, 441, 443, 446, 479, 567 - 569): "???", "??? Entryway",
/// "???・入口", "???·입구" - but the Spanish table writes "¿¿??" and puts the mark at the end ("Entrada ???", "Salón de entrada ¿¿??"), and the
/// Chinese tables write it full-width ("？？？・入口"). A StartsWith("???") test missed all three: Maruki's October visit read its real name there
/// (2026-12-14). Pure (the unit tests).
/// </summary>
internal static class HiddenNames
{
    /// <summary>A name the game shows hidden: a run of question marks anywhere in it.</summary>
    internal static bool IsHidden(string name) => Plain(name).Contains("??", StringComparison.Ordinal);

    /// <summary>A table row that names nothing: blank, NULL, a number ("013", "０３２") or the bare hidden word ("???", "¿¿??", "？？？").</summary>
    internal static bool IsBlank(string name)
    {
        string n = Plain(name);
        return n.Length == 0 || n == "NULL" || n.All(c => char.IsDigit(c) || c == '?');   // lang: id (the tables' placeholder rows, ＮＵＬＬ in Chinese)
    }

    private static string Plain(string name) => name.Normalize(NormalizationForm.FormKC).Replace('¿', '?');
}
