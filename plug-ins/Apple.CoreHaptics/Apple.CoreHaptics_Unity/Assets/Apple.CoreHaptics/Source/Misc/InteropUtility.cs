namespace Apple.CoreHaptics
{
    internal static class CHInteropUtility
    {
#if (UNITY_IOS || UNITY_TVOS || UNITY_VISIONOS) && !UNITY_EDITOR
        public const string DllName = "__Internal";
#else
        public const string DllName = "CoreHapticsWrapper";
#endif

        /// <summary>
        /// True when the Apple.CoreHaptics native library exists for the current build target.
        /// </summary>
        /// <remarks>
        /// This assembly builds for every platform, so that game code calling into Core Haptics does not need platform
        /// directives at each call site. The DllImport declarations compile anywhere; only invocation fails without the
        /// backing library. Anything that would enter native code must therefore check this first.
        ///
        /// The library is present for Apple player builds, which either link it statically or load the CoreHapticsWrapper
        /// bundle, and in the Editor on macOS, where ApplePlugInEnvironment stages that bundle for Play mode. It is absent
        /// everywhere else, including the Editor on Windows or Linux even when the active build target is an Apple platform.
        /// </remarks>
#if UNITY_EDITOR_OSX || ((UNITY_IOS || UNITY_TVOS || UNITY_VISIONOS || UNITY_STANDALONE_OSX) && !UNITY_EDITOR)
        public const bool IsNativeLibraryAvailable = true;
#else
        public const bool IsNativeLibraryAvailable = false;
#endif

        /// <summary>
        /// The same value as <see cref="IsNativeLibraryAvailable"/>, for use in runtime guards.
        /// </summary>
        /// <remarks>
        /// Testing the const directly in an `if` makes the other branch unreachable, which the compiler reports as CS0162
        /// once per call site and fills the Unity console with warnings. Reading it through a property does not, while
        /// still folding to a constant once the getter is inlined. Use the const for compile-time decisions and this for
        /// guards.
        /// </remarks>
        public static bool NativeLibraryAvailable => IsNativeLibraryAvailable;
    }
}
