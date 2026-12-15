using CriFs.V2.Hook.Interfaces;
using Reloaded.Mod.Interfaces;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE TUTORIALS IN THE GAME'S LANGUAGE (2026-12-10, all the game's languages; RE_FINDINGS §151): CriFs.V2.Hook binds a mod's files under
/// P5REssentials\CPK\&lt;any folder&gt;\ for EVERY language (it replaces the folder's name by R2), so our English tutorial scripts and the
/// PAK emulator's TTRTABLE chunks reached a French or Japanese game too. Instead the mod hands CriFs, in its own bind callback (after
/// p5rpc.modloader's, which registered first), the set built for the game's language (<see cref="TutorialFiles"/>,
/// Native.GameLanguage.Code): each file replaces the game's at its route, as p5rpc.modloader's MergeUtils does.
/// </summary>
internal static class TutorialBinds
{
    private static ICriFsRedirectorApi? _api;   // rooted: CriFs keeps our callback, the mod keeps its api
    private static Action<ICriFsRedirectorApi.BindContext>? _callback;

    internal static void Initialise(IModLoader loader, string modDir)
    {
        try
        {
            var controller = loader.GetController<ICriFsRedirectorApi>();
            if (controller == null || !controller.TryGetTarget(out _api))
            {
                LogError("[Tutorials] no CriFs redirector: the tutorials stay the game's own");
                return;
            }
            _callback = context => Bind(context, modDir);
            _api.AddBindCallback(_callback);
        }
        catch (Exception ex) { LogError($"[Tutorials] {ex.GetType().Name}: {ex.Message}"); }
    }

    private static void Bind(ICriFsRedirectorApi.BindContext context, string modDir)
    {
        try
        {
            string code = Native.GameLanguage.Code;
            int n = 0;
            foreach (var (route, path) in TutorialFiles.Routes(modDir, code))
            {
                context.RelativePathToFileMap[route] = new List<ICriFsRedirectorApi.BindFileInfo>
                {
                    new() { FullPath = path, ModId = "p5r.accessibility", LastWriteTime = File.GetLastWriteTimeUtc(path) },
                };
                n++;
            }
            Log($"[Tutorials] {n} files bound for {code}");
        }
        catch (Exception ex) { LogError($"[Tutorials] bind: {ex.GetType().Name}: {ex.Message}"); }
    }
}
