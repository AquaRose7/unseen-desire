using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// PERSONA STOCK FULL — after a battle a Persona joins (a negotiation) while the stock is full: "GET!!",
/// the new Persona on top of the protagonist's stock, A deletes one, X / N opens its status page.
/// Found live 2026-09-27 on Haru's Palace save (Pixie joined, Claude driving; BATTLE_PLAN §3c):
///
///   task <c>BTL_PERSONA_STOCK_FULL</c> (fn 0x140B53170)
///   work + 0x02 u16 STATE   10 = the list · 13 = the status page (N / X)
///   work + 0x08 u16 CURSOR  the row (wraps; stepped 4 → 5 → 6 → 0 against the drawn highlight)
///   work + 0x0C u16[rows]   the row MAP: 0xFFFF = the NEW Persona, its record at work + 0x3CC
///                           (stock layout, <see cref="PersonaData.At"/>) · else a stock slot
///   rows = the list element in MouseWork slot 0x20 (7: the new one + a stock of 6)
/// The Persona in use is drawn in blue ("equipped"). A = "Do you wish to release Pixie?" — the red box,
/// <see cref="MessagePanel"/>. The status page is <see cref="PersonaStatusPage"/>.
/// </summary>
internal unsafe class PersonaStockFull
{
    private const short ListState = 10, PageState = 13;
    private const int NewRecord = 0x3CC;

    private readonly Thread _thread;

    internal PersonaStockFull()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.PersonaStockFull" };
        _thread.Start();
    }

    private void Poll()
    {
        string spoken = "";
        bool opened = false;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint node = TaskRegistry.FindNode("BTL_PERSONA_STOCK_FULL");
                nint work = TaskRegistry.WorkOf(node);
                if (work == 0) { spoken = ""; opened = false; continue; }
                short state = 0;
                if (!TryReadRaw(work + 0x02, &state, 2)) continue;

                var said = state switch
                {
                    ListState => Row(node, work),
                    PageState => Page(),
                    _ => null,
                };
                // Any other state (the release question, a fade) forgets the last line, so coming back
                // to the list says the row again.
                if (said is not { } s) { spoken = ""; continue; }
                if (s.Key == spoken) continue;
                spoken = s.Key;
                string line = s.Line;
                if (!opened && state == ListState)
                {
                    opened = true;
                    line = Looks.After(ModWords.Get("persona.stock_full", "Persona stock is full.") + " " + line, "persona.stock.full", Look);
                }
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[StockFull] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private const string Look =
        "GET!! The new Persona's name tops a list of your stock, the one in use in blue; STOCK FULL!! comes up in big red " +
        "letters on jagged black and red strips.";

    /// <summary>"Cait Sith, Magician, level 6, equipped, 2 of 7."</summary>
    private static (string Key, string Line)? Row(nint node, nint work)
    {
        if (VelvetData.MouseList(node, 0x20) is not { } list) return null;
        ushort cursor = 0, map = 0;
        if (!TryReadRaw(work + 0x08, &cursor, 2) || cursor >= list.Count) return null;
        if (!TryReadRaw(work + 0x0C + cursor * 2, &map, 2)) return null;

        bool isNew = map == 0xFFFF;
        if ((isNew ? PersonaData.At(work + NewRecord) : PersonaData.Get(map)) is not { } persona) return null;
        string line = VelvetData.Persona(persona);
        if (isNew) line += ", new";
        else if (map == PersonaData.SlotInUse()) line += ", equipped";
        return ($"row|{cursor}|{persona.Id}", $"{line}, {ModWords.Of(cursor + 1, list.Count)}.");
    }

    /// <summary>N / X: the status page — LB / RB step through the Personas, LT shows the Background.</summary>
    private static (string Key, string Line)? Page()
    {
        nint status = PersonaStatusPage.Work;
        if (PersonaStatusPage.ShownFlags(status) is not { } flags) return null;
        if (PersonaStatusPage.Read(status, flags, accessory: true) is not { } page) return null;
        // what it looks like, last (not on the Background view: the lore is that page)
        bool lore = page.Key.StartsWith("background|");   // lang: mod text
        return ("page|" + page.Key, lore ? page.Line : PersonaLooks.After(page.Line, PersonaDescriptions.OnPage(status, flags)));
    }
}
