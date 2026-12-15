using p5r.accessibility.Components.Battle;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// What a Persona, a Shadow or a boss LOOKS like, for the readers (Haru, 2026-11-05; plan
/// <c>database\plans\2026-11-05-persona-looks.md</c>): a row "Description" on every Persona panel and enemy panel, and the same words
/// said LAST when the panel opens. The data is <see cref="PersonaLooks"/>, loaded once from the mod's folder; the mod menu's
/// "Persona descriptions" turns all of it off. Spoilers: a reader asks only for what the game shows — never for an unregistered
/// compendium entry (its name is "?????").
/// </summary>
internal static class PersonaDescriptions
{
    internal const string EnabledKey = "persona_descriptions";
    internal static bool Enabled => ModSettings.GetBool(EnabledKey, Defaults.PersonaDescriptions);

    private static readonly Lazy<PersonaLooks> Data = new(Load);

    internal static string? Persona(int id) => Enabled ? Data.Value.Persona(id) : null;
    internal static string? Enemy(int id) => Enabled ? Data.Value.Enemy(id) : null;

    /// <summary>The Persona the status page shows (its + 0x42), null for an unregistered entry or when the page cannot be read.</summary>
    internal static unsafe string? OnPage(nint status, uint flags)
    {
        ushort shown = 0;
        return status != 0 && !PersonaStatusPage.Unregistered(flags) && TryReadRaw(status + 0x42, &shown, 2) && shown > 0 ? Persona(shown) : null;
    }

    /// <summary>The I J K L row: "Description. …", its sentences on J / L; null without a description.</summary>
    internal static PanelCursor.Row? Row(string? look) =>
        look is { Length: > 0 } ? new PanelCursor.Row(ModWords.Fill("persona.description", "Description. {s1}", ("s1", look)), PersonaLooks.Sentences(look)) : null;

    private static PersonaLooks Load()
    {
        string looks = DataPath("persona_looks.txt", "gamedata"), models = DataPath("look_models.txt", "gamedata");
        try
        {
            if (!File.Exists(looks) || !File.Exists(models))
            {
                Log("[PersonaLooks] persona_looks.txt or look_models.txt missing — no Persona descriptions");
                return PersonaLooks.Parse("", "");
            }
            var data = PersonaLooks.Parse(File.ReadAllText(looks), File.ReadAllText(models), Describe.DescWords.Say);   // the looks in the game's language
            if (data.Skipped > 0) Log($"[PersonaLooks] {data.Skipped} lines not understood");
            return data;
        }
        catch (Exception ex)
        {
            LogError($"[PersonaLooks] load failed: {ex.GetType().Name}: {ex.Message}");
            return PersonaLooks.Parse("", "");
        }
    }
}
