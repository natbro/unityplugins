// Compile-time assertion on Apple.Core's native-availability constant.
//
// The harness defines EXPECT_NATIVE for configurations where the Apple.Core native library should be considered
// present. If the constant disagrees, the array length below is negative, which the compiler rejects with CS0248
// and the build fails. That turns a wrong answer into a failed check rather than something that passes silently.
namespace Apple.Core.VerificationProbe
{
    internal static class NativeAvailabilityProbe
    {
#if EXPECT_NATIVE
        private const int Expected = 1;
#else
        private const int Expected = 0;
#endif
        private const int Actual = InteropUtility.IsNativeLibraryAvailable ? 1 : 0;
        private static readonly int[] Assertion = new int[Actual == Expected ? 0 : -1];
    }
}
