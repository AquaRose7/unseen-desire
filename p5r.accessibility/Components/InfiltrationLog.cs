using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The INFILTRATION LOG shown on leaving a Palace (RE_FINDINGS §51g), checked 2026-09-27 leaving
/// Kamoshida's Palace from Haru's slot 3. Task <c>dungeon result</c> (update FUN_1411CB910, which
/// loads field/panel/dng_result/dngResultData%02d.bin / .bmd and d_result_name%02d.dds):
///
///   work + 0x108 ptr  the Palace's loaded message file (dngResultData%02d.bmd): message i = entry i
///                     ("D01_RESULT_TXT24" = message 23 "Secured a route to the Treasure")
///   work + 0x128 int  the PALACE number (1 Kamoshida)
///   work + 0x9B0 int  entries reached · + 0x9B8 → { u32 message, u32 seen } per entry, NEWEST first;
///                     seen == 0 is drawn with a NEW tag (checked: 22 entries, the 2 oldest seen = 1 and
///                     untagged) · + 0x9C0 int = the NEW count
///
/// The list scrolls by itself. Its heading is spoken once; the entries are I J K L rows (Haru, 2026-11-11: "we want to put IJKL in
/// it, I and K to go message by message, j l and to say new, the first row will be the text log newest first"): row 1 the heading,
/// then one row per entry, newest first, its items the text and "new" when the game tags it NEW. The Palace name is artwork (authored).
/// The teammates' comments afterwards are dialogue.
/// </summary>
internal unsafe class InfiltrationLog
{
    private static readonly Dictionary<int, string> Palaces = new()
    {
        [1] = "Kamoshida's Palace", [2] = "Madarame's Palace", [3] = "Kaneshiro's Palace",
        [4] = "Futaba's Palace", [5] = "Okumura's Palace", [6] = "Niijima's Palace",
        [7] = "Shido's Palace", [10] = "Maruki's Palace",
    };

    private readonly Thread _thread;

    /// <summary>The screen as it opens (a burst leaving Kamoshida's Palace from slot 4, 2026-12-06; Haru: "infertration log, you can load slot 4
    /// and exit the palice from it"); the NEW stickers only when the log holds new entries (Haru: describe what is shown).</summary>
    private static string Look(bool anyNew) => anyNew
        ? Describe.DescWords.Say("Joker's black silhouette leaps in over a red slash and the whole screen turns red; he crouches on the left, masked, under the " +
          "Palace's name in big dark red ransom-note letters, and the entries stack in one by one on a jagged white card at the right, " +
          "under Infiltration Log in white on a black burst, each new one with a yellow NEW sticker; End sits at the bottom right.")
        : Describe.DescWords.Say("Joker's black silhouette leaps in over a red slash and the whole screen turns red; he crouches on the left, masked, under the " +
          "Palace's name in big dark red ransom-note letters, and the entries stack in one by one on a jagged white card at the right, " +
          "under Infiltration Log in white on a black burst; End sits at the bottom right.");

    internal InfiltrationLog()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.InfiltrationLog" };
        _thread.Start();
    }

    private void Poll()
    {
        nint spokenWork = 0;
        while (true)
        {
            Thread.Sleep(60);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("dungeon result"));
                if (work == 0)
                {
                    if (spokenWork != 0) MenuPanel.Clear(this);   // the log went: its rows with it
                    spokenWork = 0;
                    continue;
                }
                if (work == spokenWork) continue;

                int palace = 0, count = 0;
                nint list = 0, bmd = 0;
                if (!TryReadRaw(work + 0x128, &palace, 4) || !TryReadRaw(work + 0x9B0, &count, 4)
                    || !TryReadRaw(work + 0x9B8, &list, 8) || !TryReadRaw(work + 0x108, &bmd, 8)) continue;
                if (count is <= 0 or > 64 || list < 0x10000 || bmd < 0x10000) continue;

                var entries = new List<(string Text, bool New)>();   // newest first, as the game lists them
                for (int i = 0; i < count; i++)
                {
                    ulong entry = 0;                              // u32 message, u32 seen
                    if (!TryReadRaw(list + i * 8, &entry, 8) || (uint)entry > 100) break;
                    if (MessagePanel.ReadMessageAt(bmd, (int)(uint)entry) is { Length: > 0 } text)
                        entries.Add((text.TrimEnd('!', ' '), (entry >> 32) == 0));
                }
                if (entries.Count == 0) continue;
                spokenWork = work;

                // the title, the Palace's name and the NEW tag in the game's language, off its own art (D_RESULT_NAME%02d.DDS,
                // D_RESULT00.SPD 75 79; ScreenWords "infiltration.*", RE §153); the counts are the mod's words
                string name = Palaces.TryGetValue(palace, out var n) ? ScreenWords.Get($"infiltration.palace.{palace}", n) : "Palace";
                string title = ScreenWords.Get("infiltration.title", "Infiltration Log"), newTag = ScreenWords.Get("infiltration.new", "new");
                int fresh = entries.Count(e => e.New);
                string countWords = entries.Count == 1 ? ScreenWords.Get("mod.entries.one", "1 entry") : ScreenWords.Get("mod.entries.many", "{0} entries").Replace("{0}", entries.Count.ToString());   // the mod's words (authored, RE §153)
                string newWords = fresh == 0 ? "" : fresh == entries.Count ? ", " + ScreenWords.Get("mod.allnew", "all new") : ", " + ScreenWords.Get("mod.somenew", "{0} new").Replace("{0}", fresh.ToString());
                string newest = ScreenWords.Get("mod.newestfirst", "newest first");
                string heading = $"{title}, {name}. {countWords}, {newest}{newWords}.";
                var rows = new List<Battle.PanelCursor.Row>
                {
                    new(heading, new[] { title, name, countWords, newest }.Concat(fresh > 0 ? new[] { newWords.TrimStart(',', ' ') } : Array.Empty<string>()).ToList()),
                };
                foreach (var (text, isNew) in entries)
                    rows.Add(new(isNew ? $"{text}, {newTag}." : $"{text}.", isNew ? new[] { text, newTag } : new[] { text }));
                MenuPanel.Set(this, $"infiltration.{work:X}", rows);
                Speech.SayAsync(Looks.After(heading, "infiltration.log", Look(fresh > 0)));
            }
            catch (Exception ex)
            {
                LogError($"[InfiltrationLog] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
