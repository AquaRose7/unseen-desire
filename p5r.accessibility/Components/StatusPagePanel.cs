using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The Persona STATUS PAGE on I J K L outside battle — wherever the game shows it (task <c>shdPersonaStatusDraw</c>, RE_FINDINGS
/// §44d: the camp's Persona view, Stats → a member's Persona page, skill cards, the Velvet Room's fusion preview and compendium,
/// the stock-full list). Its rows are the battle Persona panel's (<see cref="Battle.BattlePanels.PersonaRows"/>): name, arcana,
/// level, next level · affinities · stats · skills (cost and description on J / L) · the next skill with its description.
/// Silent until a key — each screen's own reader says the page; the fusion preview adds its tab head and the Confidant bonus
/// (<see cref="FusionScreens.StatusContext"/>). Haru, 2026-10-20: "in the persona menu in the camp menu and a few other places
/// IJKL doesn't work" (it lived in the Velvet Room's reader only). In a battle the battle's own panel has the keys.
/// </summary>
internal sealed class StatusPagePanel
{
    private const uint BackgroundPage = 0x08000000, Unregistered = 0x10000000;
    private readonly Thread _thread;

    internal StatusPagePanel()
    {
        MenuPanel.Init();                                           // the shared I J K L (MenuPanel)
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.StatusPagePanel" };
        _thread.Start();
    }

    private void Poll()
    {
        string built = "";                                          // the page the rows were built for, and when
        long builtAt = 0;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                // a skill cursor on the page (Arrange, a skill card, Skills) offers its own rows meanwhile
                if (PersonaSkillCursor.Active) { built = ""; continue; }
                // Lockdown's incense list keeps the keys: its rows say the incense and what it adds (Haru, 2026-11-09)
                if (FusionScreens.IncenseUp) { built = ""; continue; }
                nint status = BattleState.InBattle ? 0 : PersonaStatusPage.Work;
                // shown and not browsing skills (PersonaSkillCursor speaks then); the Background page is one line of lore
                if (PersonaStatusPage.ShownFlags(status) is not { } flags || (flags & BackgroundPage) != 0)
                {
                    if (built.Length > 0) { MenuPanel.Clear(this); built = ""; }
                    continue;
                }
                var context = FusionScreens.StatusContext;
                var f = PersonaStatusPage.Fields(status);
                string key = $"{status}|{f?.Id}|{f?.Level}|{f?.Skills.Count}|{flags & Unregistered}|{context?.Head}";
                long now = Environment.TickCount64;
                if (key == built && now - builtAt < 500) continue;
                // in the Velvet Room a Persona above Joker's level is drawn as a silhouette: no Description row - except on the
                // Compendium's page, which draws every registered Persona whole (FusionScreens.LookShown, the page line's own rule)
                bool look = context == null || FusionScreens.LookShown(status);
                if (Battle.BattlePanels.PersonaRows(status, flags, context?.Head ?? "", context?.Extra, context?.AfterLevel, look) is { Count: > 0 } rows)
                {
                    MenuPanel.Set(this, key, rows);
                    built = key;
                    builtAt = now;
                }
            }
            catch (Exception ex)
            {
                LogError($"[StatusPagePanel] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
