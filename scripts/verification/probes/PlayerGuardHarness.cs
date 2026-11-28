// Runtime check: on a platform with no Core Haptics library, a pattern player must refuse a player id it cannot
// have been given legitimately, and every one of its methods must then do nothing rather than enter native code.
//
// Compiled with UNITY_ANDROID, so CHInteropUtility.IsNativeLibraryAvailable is false. A valid player id can only
// come from native code, so the constructor is expected to discard the one below and leave PlayerId at Zero,
// which is what the guards on every other member key off.
//
// Reverting the constructor guard and re-running this is the A/B: without it the id is adopted, Start() calls
// into a library that is not there, and the process takes a DllNotFoundException.

using System;
using Apple.CoreHaptics;

public static class PlayerGuardHarness
{
    public static int Main()
    {
        var failures = 0;
        var bogus = new IntPtr(0xDEADBEEF);
        var player = new CHHapticPatternPlayer(bogus, null);

        Console.WriteLine($"  PlayerId after construction = 0x{player.PlayerId.ToInt64():X} (want 0)");
        if (player.PlayerId != IntPtr.Zero)
        {
            Console.WriteLine("  FAIL: the player adopted an id that cannot be real");
            failures++;
        }

        try
        {
            player.Start();
            player.Stop();
            player.SendParameters(new[] { new CHHapticParameter() });
            player.ScheduleParameterCurve(new CHHapticParameterCurve());
            var muted = player.Muted;
            player.Muted = true;
            player.Destroy();
            Console.WriteLine($"  every player method returned without throwing (Muted read as {muted})");
        }
        catch (Exception exception)
        {
            Console.WriteLine($"  FAIL: {exception.GetType().Name}: {exception.Message.Split('\n')[0]}");
            failures++;
        }

        Console.WriteLine(failures == 0 ? "  RESULT: PASS" : $"  RESULT: FAIL ({failures})");
        return failures;
    }
}
