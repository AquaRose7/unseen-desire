using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Camp → PERSONA (command 3): "Which Persona do you want to change to?" and its Stats view (X).
/// Handler FUN_140C97960; block = CAMP_MAIN work + 0x4D680 (RE_FINDINGS §43g). The camp's list
/// state (work + 0x04): **4 = the list**, **6 = the Stats view** (LB / RB step through Personas), **8 = its Background**
/// (Haru's Ctrl: the lore, <see cref="PersonaStatusPage.Background"/>; Haru, 2026-10-27).
///
///   block + 0x26  short  cursor (both views)
///   block + 0x12E short  stock slot per row · block + 0x146 short row count
///
/// Everything spoken comes from <see cref="PersonaData"/> (the game's stock and tables).
/// Next skill: <see cref="PersonaData.NextSkill"/>. Not read yet: affinities (not in the static
/// tables — likely UNIT.TBL on the heap), EXP to next level (no stored threshold matches: Cait Sith
/// 1,053 + 193; probably a formula). The "+15% EXP" box is the protagonist's accessory skill.
/// </summary>
internal unsafe class CampPersona
{
    private const string TaskName = "CAMP_MAIN";
    private const int StateCommand = 6, CommandPersona = 3, ListInput = 4, StatsView = 6, Arrange = 7, Background = 8;
    private const int Block = 0x4D680;
    private const int OffShown = 0x42, OffNextExp = 0xAC, OffAffinities = 0x68, PageWaitPolls = 12;   // the status page's (PersonaStatusPage); up to half a second for it to follow
    private const int SubAction = 3, BackgroundAction = 49;                                           // on the Stats view: N, Ctrl (the list's own keys: KeyHelp)
    private static string Key(int action, string fallback) => KeyBindings.Keys(action) ?? fallback;

    private const string Look =
        "Joker's white silhouette lifts a hand to his mask, then a white swoosh sweeps across a dark patterned screen: the " +
        "Personas list at the top left, each with its arcana, level and name, and the highlighted one stands on the right as " +
        "a full 3D model.";

    private readonly Thread _thread;

    internal CampPersona()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampPersona" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x10];
        (int step, int cursor) spoken = (-1, -1);
        bool entering = true;
        int inUseSpoken = -1, pageWait = 0;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x10)
                    || *(int*)w != StateCommand || *(short*)(w + 0x0A) != CommandPersona)
                {
                    spoken = (-1, -1);
                    entering = true;
                    continue;
                }

                int step = *(int*)(w + 0x04);
                if (step == Arrange) continue;      // PersonaSkillCursor reads it; coming back is not news
                if (step == Background)
                {
                    // the lore of the Persona shown (LB / RB step through them here too)
                    if (PersonaStatusPage.Background() is not { } bg || spoken == (step, bg.Key)) continue;
                    spoken = (step, bg.Key);
                    Speech.SayAsync(bg.Line);
                    continue;
                }
                if (step is not (ListInput or StatsView)) { spoken = (-1, -1); continue; }

                nint block = work + Block;
                short cursor = 0, count = 0, slot = 0;
                if (!TryReadRaw(block + 0x26, &cursor, 2) || !TryReadRaw(block + 0x146, &count, 2)) continue;
                // the row chosen is now the one in use: it is said again (it was silent, the night of 2026-11-03)
                int inUseNow = PersonaData.SlotInUse();
                if (inUseNow != inUseSpoken && spoken.step == ListInput) spoken.cursor = -1;
                inUseSpoken = inUseNow;
                if (spoken == (step, cursor) || count <= 0 || count > 32 || (uint)cursor >= (uint)count) continue;
                if (!TryReadRaw(block + 0x12E + cursor * 2, &slot, 2)) continue;
                if (PersonaData.Get(slot) is not { } p) continue;

                string arcana = p.Arcana is null ? "" : $", {p.Arcana}";
                string inUse = slot == PersonaData.SlotInUse() ? ModWords.Get("camp.pe.in_use", ", in use") : "";
                string line;
                if (step == ListInput)
                {
                    line = $"{p.Name}{arcana}, {ScreenWords.Level} {p.Level}{inUse}, {ModWords.Of(cursor + 1, count)}";
                    if (spoken.step != ListInput) line = $"{ScreenWords.Get("camp.q.persona", "Which Persona do you want to change to?")} {line}";
                }
                else
                {
                    // what only the page holds. It follows the cursor a frame or so later, and a line said before it would name another Persona's
                    nint status = PersonaStatusPage.Work;
                    ushort shown = 0;
                    bool onPage = status != 0 && TryReadRaw(status + OffShown, &shown, 2) && shown == p.Id;
                    if (!onPage && ++pageWait < PageWaitPolls) continue;
                    pageWait = 0;
                    string page = "";
                    if (onPage)
                    {
                        uint nextExp = 0;
                        if (TryReadRaw(status + OffNextExp, &nextExp, 4) && nextExp is > 0 and < 10_000_000) page += $" {ScreenWords.NextLevel} {ModWords.Number(nextExp)} {ScreenWords.Exp}.";
                        if (VelvetData.Affinities(status + OffAffinities) is { } aff) page += $" {aff}.";
                    }
                    string next = PersonaData.NextSkill(p.Id, p.Level) is { } n ? $" {ScreenWords.NextSkill} {ScreenWords.Level} {n.Level}: {n.Name}." : "";
                    string trait = PersonaData.TraitLine(PersonaData.TraitOf(p.Id)) is { } t ? $" {t}" : "";
                    line = $"{p.Name}{arcana}, {ScreenWords.Level} {p.Level}{inUse}.{trait}{page} {PersonaData.StatLine(p.Stats)}{Party.AccessorySkill(1)} {PersonaData.SkillLine(p.Skills)}{next}";
                    if (spoken.step != StatsView) line = ModWords.Fill("camp.pe.stats", "Stats. {s1} {s2}: traits and skills. {s3}: Background.", ("s1", line),
            ("s2", Key(SubAction, "N")), ("s3", Key(BackgroundAction, "Ctrl")));
                }
                spoken = (step, cursor);

                bool opened = entering;
                if (entering)
                {
                    entering = false;
                    line = Looks.After(ModWords.Fill("camp.pe.persona", "Persona. {s1}", ("s1", line)), "camp.persona", Look);
                }
                // what the Persona on the right looks like, last of all (Haru, 2026-11-05: "when you move between the personas the
                // description read at last") - and on opening the screen's keys after it (KeyHelp: N Stats - the page's Trait and affinities, found
                // by chance before its keys were said, the night of 2026-11-03 - H Delete)
                string said = PersonaLooks.After(line, PersonaDescriptions.Persona(p.Id));
                Speech.SayAsync(opened ? KeyHelp.WithKeys(said, "camp.persona") : said);
            }
            catch (Exception ex)
            {
                LogError($"[Persona] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
