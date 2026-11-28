namespace Apple.Core
{
    internal static class InteropUtility
    {
#if (UNITY_IOS || UNITY_TVOS || UNITY_VISIONOS) && !UNITY_EDITOR
        public const string DLLName = "__Internal";
#else
        public const string DLLName = "AppleCoreNativeMac";
#endif

        /// <summary>
        /// True when the Apple.Core native library is actually present for the current build target.
        /// </summary>
        /// <remarks>
        /// The <c>DllImport</c> declarations throughout Apple.Core compile on every platform; they only fail when invoked
        /// without the backing library. This assembly builds for all platforms so that game code calling into Apple plug-ins
        /// does not need to be wrapped in platform directives at every call site, which means callers must consult this
        /// constant (or <c>Availability</c>, which does so on their behalf) before entering native code.
        ///
        /// The library is available in three situations:
        ///   - a device/player build for iOS, tvOS, or visionOS, where the code is statically linked (<c>__Internal</c>);
        ///   - a macOS standalone player, which loads the AppleCoreNativeMac bundle;
        ///   - the Editor on macOS, where ApplePlugInEnvironment copies the macOS bundle in for Play mode support.
        /// Notably this excludes the Editor on Windows or Linux even when the active build target is an Apple platform,
        /// since the macOS bundle cannot load there.
        /// </remarks>
#if UNITY_EDITOR_OSX || ((UNITY_IOS || UNITY_TVOS || UNITY_VISIONOS || UNITY_STANDALONE_OSX) && !UNITY_EDITOR)
        public const bool IsNativeLibraryAvailable = true;
#else
        public const bool IsNativeLibraryAvailable = false;
#endif
    }
}
