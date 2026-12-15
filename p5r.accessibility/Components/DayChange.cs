using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The DAY CHANGE — "20XX 4" over a grey city, the week's dates sliding to the new day — and the
/// date / time / weather + the mission banner (<see cref="MissionBanner"/>) on demand (the period key). Task <c>cldDayChange</c> (update FUN_140B99FB0, with
/// <c>cldGoodGauge</c>), ~5 s, seen on 4/19 → 4/20 at Leblanc 2026-09-26 (RE_FINDINGS §48c). The date,
/// time slot and weather are the game's own (<see cref="GameCalendar"/>); the panel is artwork.
/// </summary>
internal unsafe class DayChange
{
    /// <summary>How many times the game's goals have changed: Where next offers again what it has tried.</summary>
    internal static int GoalsSeen { get; private set; }

    private const string TaskName = "cldDayChange";
    private const int DayChangeFunction = 0xB99FB0;

    // THE CALLING CARD'S DAY (Haru, 2026-11-11: "the day when we go to tomorrow have a nother sound and a red card come on screen, we want
    // to say at that time x date calling card"; RE_FINDINGS §48c): going to bed with the card sent sets flag 148 (FHIT_003_002, Leblanc's
    // stairs: BIT_ON(148) when 165 is set; also Feb 2), and the panel's setup (FUN_140B9B970, state 1 -> 2) turns it into its CARD mode —
    // + 0x9963 = 5, + 0x9980 = 0xC2 (flag 149 gives 0xC3: not seen) — then clears the flag; mode 5 plays its own sound (0x59) and the red
    // "Take Your Heart" card lands on the new date. Read live on Haru's June 22 -> 23 (scratchpad daychange_watch.py): 5 / 194 from the
    // panel's first state 2 on.
    private const int PanelReady = 2, OffMode = 0x9963, OffCard = 0x9980, CardMode = 5, CallingCard = 0xC2;

    // the panel's look: its two pictures, last night's and today's, chosen by the weather (DayPanelWords; Haru, 2026-11-27: "we only
    // say one"). Work + 0x9962 = last night's picture, + 0x9963 = today's (5 = the calling card's day), + 0x45B0 bit 2 = the heat island.
    private const int OffNight = 0x9962, OffHeat = 0x45B0;
    // the CALLING CARD'S DAY adds what that day's panel draws (Haru, 2026-11-11: "in the panel description for that day let's add the
    // description for the day with calling card on only that date"), its own look id: the card (0xC2's) written from the capture of June 23.
    // The red sun seen behind the skyline that day comes with the PICTURE: the card's day loads the New Year picture (FUN_140B9B970,
    // + 0x9963 = 5; DayPanelWords.Day(5)), so it is said with today's picture, not in the card's words
    private const string PollCardLook = "A small Phan-Site card sits at the bottom right with the poll's bar and an anonymous comment.";
    private const string CardLook = "On this day a red calling card slaps down at a tilt over today's date: black and red rings round the "
                                  + "Phantom Thieves' red top hat with its white grinning mask, and along its edge, Take Your Heart.";

    private readonly Thread _thread;

    internal DayChange()
    {
        // Period (Haru, 2026-10-17: "the date numpad one let's make it ."; Numpad 1 removed 2026-10-18): the date, time and weather, then the
        // field's mission banner (deadline + goals).
        // Shift + . is the wall sounds' switch; while Joker can walk or a dialogue is on screen: silent in menus and the title,
        // where the calendar is not loaded yet ("Friday, April 1" — Haru, 2026-10-19)
        Hotkeys.Register("today", Hotkeys.VkPeriod, () => { if (Field.JokerCanMove() || DialogueReader.DialogueOnScreen) Today(); }, shift: false);
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.DayChange" };
        _thread.Start();
    }

    private static void Today()
    {
        string line = GameCalendar.Line() ?? ModWords.Get("day.no_date", "Date not available.");
        if (MissionBanner.Line() is { } mission) line += " " + mission;
        Speech.SayAsync(line);
    }

    // The goal lines last seen, sorted and joined; null = none yet. A save LOAD (task `load`: the title's Load and the camp's
    // Load Data) and the title start over, so a loaded game's goals are not "updated".
    private static string? _goalsSeen;

    /// <summary>
    /// GOALS UPDATED (Haru, 2026-10-22: "goals updated x y, goal updated x"): the banner's goal lines (the period key's last
    /// part) are said when they change, once Joker can move — the banner is drawn then — queued behind any speech. All the
    /// lines, in the banner's order. An EMPTY banner is never the new baseline: a field's new banner reads empty before its
    /// slots fill, and the same goals coming back would be "updated" after every field change.
    /// </summary>
    private static void WatchGoals()
    {
        if (TaskRegistry.FindNode("load") != 0 || TaskRegistry.FindNode("TITLE_DRAW") != 0) { _goalsSeen = null; return; }
        if (!Field.JokerCanMove() || MissionBanner.Goals() is not { Count: > 0 } goals) return;
        string now = string.Join("\n", goals.Order());
        if (now == _goalsSeen) return;
        bool first = _goalsSeen == null;
        _goalsSeen = now;
        GoalsSeen++;
        LogDebug($"[Day] goals: {string.Join(" | ", goals)}{(first ? " (first seen)" : "")}");
        if (first) return;
        // the mod's words (authored, RE §153)
        string line = goals.Count == 1 ? ScreenWords.Get("mod.goal.one", "Goal updated: {0}").Replace("{0}", goals[0]) : ScreenWords.Get("mod.goal.many", "Goals updated: {0}").Replace("{0}", string.Join(", ", goals));
        Speech.SayEventAsync(line.EndsWith('.') || line.EndsWith('!') || line.EndsWith('?') ? line : line + ".");
    }

    // THE TIME CHANGE (Haru, 2026-11-09: "small load scenes where it says that time is changed like after school, morning, evening …
    // it shows the current time then the changed"): task "Time Change Effect" (update FUN_140BAB380) runs on the field's "date draw"
    // work: + 0x08 the day and + 0x0A the time slot it still draws (the OLD one as the effect starts), + 0x2A4 the slot it slides to;
    // the calendar already holds the new one (read live on 5/31: + 0x0A = 4 After School, + 0x2A4 = 5, calendar slot 5 Evening — the
    // card showed "Evening"). A new day is the day change's calendar (cldDayChange): not said here.
    private const string TimeChangeTask = "Time Change Effect";
    private const int TimeChangeFunction = 0xBAB380;
    private static bool _timeChangeUp;

    private static void WatchTimeChange()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TimeChangeTask, TimeChangeFunction));
        if (work == 0) { _timeChangeUp = false; return; }
        if (_timeChangeUp) return;
        _timeChangeUp = true;
        ushort drawnDay = 0, drawnSlot = 0;
        if (GameCalendar.Now() is not { } now || !TryReadRaw(work + 0x08, &drawnDay, 2) || !TryReadRaw(work + 0x0A, &drawnSlot, 2)) return;
        LogDebug($"[Day] time change: drawn day {drawnDay} slot {drawnSlot}, calendar {now.Day} slot {now.Slot}");
        if (drawnDay != now.Day || TaskRegistry.FindNode(TaskName, DayChangeFunction) != 0) return;   // a new day: the calendar's
        if (now.Day < 8) return;                                                                         // the prologue shows no date
        // only what changed (Haru, 2026-11-09: "if the time changed only it read it, if the weather [too] it read the time change from
        // x to x, then the weather"): the date has not changed; the weather only when the new time's differs from the old one's
        string to = GameCalendar.SlotText(now.Day, now.Slot);
        string from = drawnSlot <= 6 ? GameCalendar.SlotText(now.Day, drawnSlot) : to;
        string line = from != to ? ScreenWords.Get("mod.slotchange", "{0} to {1}").Replace("{0}", from).Replace("{1}", to) + "." : $"{to}.";
        string? weather = GameCalendar.WeatherText(now.Day, now.Slot);
        string? special = GameCalendar.SpecialText(now.Day, now.Slot);
        if (weather != null && drawnSlot <= 6 && GameCalendar.WeatherText(now.Day, drawnSlot) is { } before && before != weather)
        {
            string said = GameCalendar.WeatherSaid(now.Day, now.Slot) ?? weather;   // compared as the English id, said in the game's language
            line += $" {char.ToUpperInvariant(said[0])}{said[1..]}.";
            if (special != null) line += $" {special}.";
        }
        // the same sky with a new label beside it (sunny, then sunny with Heat Wave): the label alone (merge review, 2026-11-27)
        else if (special != null && drawnSlot <= 6 && GameCalendar.SpecialText(now.Day, drawnSlot) != special) line += $" {special}.";
        Speech.SayAsync(line);
    }

    // The calendar's look waits for the Phan-Site poll the day change opens (it settles ~1 s after the date): the date, the poll,
    // then the description (Haru, 2026-11-05: "we want to put the description last after the site"). Without a poll on screen it
    // follows after NoPollMs; never later than MaxWaitMs.
    private const int NoPollMs = 2500, MaxWaitMs = 5000;

    private void Poll()
    {
        nint spokenWork = 0;
        bool lookPending = false;
        string lookText = "";
        int settledAt = 0;
        long dateAt = 0;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                WatchGoals();

                if (lookPending)
                {
                    long waited = Environment.TickCount64 - dateAt;
                    if (PhanSitePoll.Settled != settledAt || !PhanSitePoll.OnScreen && waited >= NoPollMs || waited >= MaxWaitMs)
                    {
                        lookPending = false;
                        // the poll's card showed (the looks recheck, night 2026-12-06: the frames show it at the bottom right; its words: Shift + comma)
                        bool pollCard = PhanSitePoll.OnScreen || PhanSitePoll.Settled != settledAt;
                        Speech.SayEventAsync(pollCard ? $"{lookText} {Describe.DescWords.Say(PollCardLook)}" : lookText);
                    }
                }

                WatchTimeChange();

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, DayChangeFunction));
                if (work == 0) { spokenWork = 0; continue; }
                if (work == spokenWork) continue;
                // the panel chooses its mode once its files have loaded (state 1 -> 2): the calling card's is not set before
                int panelState = 0;
                if (!TryReadRaw(work, &panelState, 4) || panelState < PanelReady) continue;
                spokenWork = work;

                // The panel's own day (work + 0x58, FUN_140B99FB0 derives the month from it) is logged
                // against the calendar's, to settle which one is already the new day.
                int panelDay = -1;
                TryReadRaw(work + 0x58, &panelDay, 4);
                var now = GameCalendar.Now();
                LogDebug($"[Day] change: panel day {panelDay}, calendar {now?.Day} slot {now?.Slot}");

                byte mode = 0, night = 0, heatBits = 0;
                int card = 0;
                bool callingCard = TryReadRaw(work + OffMode, &mode, 1) && TryReadRaw(work + OffCard, &card, 4) && mode == CardMode && card == CallingCard;
                TryReadRaw(work + OffNight, &night, 1);
                TryReadRaw(work + OffHeat, &heatBits, 1);
                bool heat = (heatBits & 2) != 0;
                LogDebug($"[Day] panel pictures: night {night}, day {mode}, heat {heat}");
                string line = GameCalendar.Line() ?? ModWords.Get("day.new_day", "A new day.");
                if (callingCard)
                {
                    // right after the date: "Thursday, June 23. Calling card. Early Morning. Cloudy."
                    int dateEnd = line.IndexOf(". ", StringComparison.Ordinal);
                    // the card's own words too (Haru: "if the game show take your heart let's read it as well")
                    string cardWords = ModWords.Get("day.calling_card", " Calling card: Take Your Heart.");
                    line = dateEnd < 0 ? line + cardWords : line[..(dateEnd + 1)] + cardWords + line[(dateEnd + 1)..];
                    LogDebug($"[Day] the calling card's day (mode {mode}, card 0x{card:X})");
                }
                Speech.SayAsync(line);
                if (Looks.Take(DayPanelWords.LookId(night, mode, heat) + (callingCard ? ".card" : "")))
                {
                    lookPending = true;
                    string look = DayPanelWords.Look(night, mode, heat);
                    lookText = callingCard ? $"{look} {Describe.DescWords.Say(CardLook)}" : look;
                    settledAt = PhanSitePoll.Settled;
                    dateAt = Environment.TickCount64;
                }
            }
            catch (Exception ex)
            {
                LogError($"[Day] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
