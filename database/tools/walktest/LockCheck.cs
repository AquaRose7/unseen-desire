using System.Reflection;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --locks : THE BUILD MUST NOT WAIT ON THE CACHE LOCK (the session review, 2026-12-15). WalkMap.For holds _cacheLock and then takes _buildLock for
// a field's first map; a build under _buildLock (BuildAsideNow, WithPoses) that then asked for _cacheLock - MovingIn / DoorsIn did - froze both threads for good.
// One thread holds _cacheLock; another asks for the moving and door tables, as Load does: they must answer at once. PASS / FAIL.
internal static class LockCheck
{
    internal static void Run()
    {
        var cacheLock = typeof(WalkMap).GetField("_cacheLock", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = new Thread(() => { lock (cacheLock) { held.Set(); release.Wait(5000); } }) { IsBackground = true };
        holder.Start();
        held.Wait();
        var asker = Task.Run(() => { WalkMap.MovingIn(153, 3); WalkMap.DoorsIn(153, 3); });
        bool answered = asker.Wait(1500);
        release.Set();
        holder.Join();
        Console.WriteLine(answered ? "PASS: the tables answer while the cache lock is held" : "FAIL: the tables wait on the cache lock (a build under _buildLock would deadlock with WalkMap.For)");
    }
}
