using p5r.accessibility.Template.Configuration;
using System.ComponentModel;

namespace p5r.accessibility.Configuration;
public class Config : Configurable<Config>
{
    [DisplayName("Debug Mode")]
    [Description("Logs additional information to the console that is useful for debugging.")]
    [DefaultValue(true)]
    public bool DebugEnabled { get; set; } = true;   // early dev: diagnostics AND every [Say] line must land in the log

    [DisplayName("Extracted game data folder")]
    [Description("Leave empty: the installer extracts the game files the mod reads (field placements, maps, name tables) from your own game into the mod's GameData folder. A folder set here is used instead.")]
    [DefaultValue("")]
    public string ExtractedDataRoot { get; set; } = "";
}

/// <summary>
/// Allows you to override certain aspects of the configuration creation process (e.g. create multiple configurations).
/// Override elements in <see cref="ConfiguratorMixinBase"/> for finer control.
/// </summary>
public class ConfiguratorMixin : ConfiguratorMixinBase
{
    //
}
