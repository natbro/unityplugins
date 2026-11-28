// Compile-time assertion on Apple.CoreHaptics' native-availability constant. See AppleCoreNativeAvailability.cs
// for how the assertion works.
namespace Apple.CoreHaptics.VerificationProbe
{
    internal static class NativeAvailabilityProbe
    {
#if EXPECT_NATIVE
        private const int Expected = 1;
#else
        private const int Expected = 0;
#endif
        private const int Actual = CHInteropUtility.IsNativeLibraryAvailable ? 1 : 0;
        private static readonly int[] Assertion = new int[Actual == Expected ? 0 : -1];
    }
}
