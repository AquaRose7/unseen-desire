using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The "GET!!" panel — "Goho-M ×2  (A) OK" after crafting, and the same panel for field pickups,
/// money and Personas. Task <c>got search object(FLD)</c> (FUN_1412BAE10 fills it; update
/// FUN_1412BB5F0, draw FUN_1412BC5D0), confirmed after crafting 2 Goho-M on 2026-09-27
/// (RE_FINDINGS §50b):
///
///   work + 0x00  int   state   3 = shown, waiting for OK
///   work + 0x30 + i*8  one ENTRY per line (at most 4): u32 KIND, then
///                      kind 1 ITEM:    u16 item id, u8 amount, u8 flag
///                      kind 2 MONEY:   u32 yen (GET_MONEY_WINDOW)
///                      kind 4 PERSONA: u16 Persona id (GET_PERSONA_WINDOW)
///                      kinds 3 (u16) and 5 (u32): not identified yet — logged, not guessed
///   work + 0x50  int   entries
/// </summary>
internal unsafe class ItemGetPanel
{
    private const string TaskName = "got search object(FLD)";
    private const int PanelFunction = 0x12BB5F0;
    private const int StateShown = 3;

    private readonly Thread _thread;

    internal ItemGetPanel()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ItemGetPanel" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x58];
        nint spokenWork = 0;
        string spokenKey = "";

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, PanelFunction));
                if (work == 0 || !TryReadRaw(work, w, 0x58)) { spokenWork = 0; continue; }
                if (*(int*)w != StateShown) continue;
                int n = *(int*)(w + 0x50);
                if (n is <= 0 or > 4) continue;

                // The task is reused when a second pickup follows at once: key on the contents too.
                string key = Convert.ToHexString(new ReadOnlySpan<byte>(w + 0x30, n * 8));
                if (work == spokenWork && key == spokenKey) continue;
                spokenWork = work;
                spokenKey = key;

                var got = new List<string>();
                for (int i = 0; i < n; i++)
                {
                    byte* e = w + 0x30 + i * 8;
                    int kind = *(int*)e;
                    string? what = kind switch
                    {
                        1 => Item(*(ushort*)(e + 4), e[6]),
                        2 => $"{*(uint*)(e + 4):N0} {ScreenWords.Yen}",
                        4 => ItemText.Name(ItemText.SectionPersona, *(ushort*)(e + 4)) is { } p ? ModWords.Fill("itemget.persona", "Persona {s1}", ("s1", p)) : null,
                        _ => null,
                    };
                    if (what == null) Log($"[ItemGet] entry {i}: kind {kind}, raw {Convert.ToHexString(new ReadOnlySpan<byte>(e, 8))}");
                    else got.Add(what);
                }
                string word = ScreenWords.Get("itemget.got", "Got");   // the banner's GET!! (FIELD\PANEL\SEARCH_OBJ\P5_GET_BONUS_01.SPD 3 + 11)
                Speech.SayAsync(got.Count > 0 ? word + " " + string.Join(", ", got) + "." : word + "!");
            }
            catch (Exception ex)
            {
                LogError($"[ItemGet] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static string Item(int id, int amount)
    {
        string name = ItemText.ItemName(id) ?? $"item {id:X4}";
        return amount > 1 ? ModWords.Fill("itemget.times", "{s1} times {s2}", ("s1", name), ("s2", amount)) : name;
    }
}
