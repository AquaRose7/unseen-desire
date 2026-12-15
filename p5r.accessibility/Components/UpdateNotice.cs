using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE TITLE'S UPDATE NOTICE (Haru, 2026-12-05: "when you go to the main menu and before starting a notification sound plays if a new version
/// came"): once a launch, when the title's menu is up and neither the setup wizard nor the mod menu is open, the site's versions are asked
/// (<see cref="UpdateCheck.Fetch"/>); a newer one on the player's own track (<see cref="UpdateWords.IsNew"/>) plays the chime and says which,
/// queued behind the title's own line. Nothing when the site cannot be read, or the mod menu's "Check for updates at start" is off.
/// </summary>
internal sealed class UpdateNotice
{
    internal UpdateNotice() => new Thread(Run) { IsBackground = true, Name = "P5RAccess.UpdateNotice" }.Start();

    private static bool Quiet() => !SetupWizard.IsOpen && !ModMenu.IsOpen;

    private static void Run()
    {
        try
        {
            // the setup DONE too: on a first launch the wizard opens at this same title, a moment after the menu shows (review, 2026-12-05)
            while (!(TitleMenu.OptionRowUp && Quiet() && ModSettings.GetBool(SetupWizard.DoneKey, false))) Thread.Sleep(500);
            if (!UpdateCheck.AtStart) return;
            string installed = UpdateCheck.InstalledVersion();
            var (stable, testing, testingUnread) = UpdateCheck.Fetch(installed);
            bool isNew = UpdateWords.IsNew(installed, stable, testing);
            Log($"[Update] at the title: installed {installed}, stable {stable ?? "unread"}, testing {testing ?? "none"}{(isNew ? ": new" : "")}");
            if (!isNew) return;
            // the wizard or the mod menu opened meanwhile: said when they close, not over them
            while (!Quiet()) Thread.Sleep(500);
            Audio.MenuSounds.Update?.Play();
            Speech.SayEventAsync(UpdateWords.Line(installed, stable, testing, testingUnread));
        }
        catch (Exception ex) { LogError($"[Update] the title's notice: {ex.GetType().Name}: {ex.Message}"); }
    }
}
