using p5r.accessibility.Native;
using Row = p5r.accessibility.Components.Battle.PanelCursor.Row;

namespace p5r.accessibility.Components;

/// <summary>
/// The I J K L rows of a SHOP (Haru, 2026-10-28, in Takemi's clinic: "put the IJKL/r3 cursor to keep it more readable and to say
/// your money at last … in all the shops that doesn't have it now"), laid out like the Velvet Room's (the player's money the last
/// row): the item's line in parts — its name, price, how many you have and its place first; then its numbers, its effect, its
/// description or whatever else the shop shows; LAST what you have to spend. Shared by <see cref="ShopMenu"/>,
/// <see cref="PublicShop"/>, <see cref="VintageShop"/> and <see cref="MementosShop"/>: each offers its rows while a list is up
/// and withdraws them on every way it ends (closed, unfocused, back to a screen with no item).
/// </summary>
internal static class ShopPanel
{
    /// <summary>A row of items, read whole joined by commas; empty ones left out.</summary>
    internal static Row Items(params string?[] items) => VelvetData.Row(items);

    /// <summary>A row of one text (J / L read it whole), or null for none.</summary>
    internal static Row? Text(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : new(text.Length > 0 && ".!?".Contains(text[^1]) ? text : text + ".", new[] { text });

    /// <summary>The rows in order, the empty ones left out.</summary>
    internal static List<Row> Rows(params Row?[] rows) => rows.Where(r => r is not null).Select(r => r!.Value).ToList();

    /// <summary>One shop's offer: its rows go up when the KEY changes (another item, a new count, the money moved — a new key
    /// starts at the first row), or again once the panel is free or a dialogue's; never over another screen's rows.</summary>
    internal sealed class Offer
    {
        private string _key = "";

        internal void Show(string key, Func<List<Row>> build)
        {
            if (MenuPanel.HeldByAnother(this) || (key == _key && MenuPanel.Owns(this))) return;
            var rows = build();
            if (rows.Count == 0) { Withdraw(); return; }
            MenuPanel.Set(this, key, rows);
            _key = key;
        }

        internal void Withdraw()
        {
            if (_key.Length == 0) return;
            MenuPanel.Clear(this);
            _key = "";
        }
    }
}
