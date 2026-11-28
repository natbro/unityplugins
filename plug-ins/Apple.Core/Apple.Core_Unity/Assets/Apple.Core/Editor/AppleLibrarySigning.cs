#if UNITY_EDITOR_OSX
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Apple.Core
{
    /// <summary>
    /// Re-signs the native libraries already shipped inside installed Apple plug-in packages, without a full rebuild.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The signature a library carries is replaced when Xcode embeds it into an app -- on iOS, tvOS and visionOS it must
    /// be, or the app will not install -- so for a player build this is not needed. It is needed when something loads a
    /// library directly and the signature is evaluated as-is: Play Mode in the Editor loading the macOS bundle, or a
    /// locally built library that needs a different identity than the one <c>build.py -c</c> was given.
    /// </para>
    /// <para>
    /// The command issued is deliberately identical to the one <c>build.py</c> uses (see <c>upi_toolchain.Codesign</c>),
    /// so a library signed here is indistinguishable from one signed by a full build.
    /// </para>
    /// </remarks>
    public static class AppleLibrarySigning
    {
        /// <summary>
        /// A code signing identity as reported by <c>security find-identity</c>.
        /// </summary>
        public readonly struct SigningIdentity
        {
            public SigningIdentity(string hash, string name)
            {
                Hash = hash;
                Name = name;
            }

            public string Hash { get; }
            public string Name { get; }

            public override string ToString() => $"{Name} [{Hash}]";
        }

        /// <summary>
        /// One signable native library found in an installed plug-in package.
        /// </summary>
        public readonly struct SignableLibrary
        {
            public SignableLibrary(string packageName, string config, string platform, string path)
            {
                PackageName = packageName;
                Config = config;
                Platform = platform;
                Path = path;
            }

            public string PackageName { get; }
            public string Config { get; }
            public string Platform { get; }
            public string Path { get; }

            public string FileName => System.IO.Path.GetFileName(Path);
        }

        // 'security find-identity -v -p codesigning' emits lines of the form:
        //   1) ABC123... "Apple Development: Some Person (TEAMID)"
        private static readonly Regex IdentityPattern = new Regex(@"^\s*\d+\)\s+([0-9A-F]{40})\s+""(.+)""\s*$",
                                                                  RegexOptions.Multiline);

        /// <summary>
        /// Code signing identities available on this machine, in the order <c>security</c> reports them.
        /// </summary>
        public static List<SigningIdentity> FindSigningIdentities()
        {
            var identities = new List<SigningIdentity>();

            int exitCode = ShellCommandRunner.Run("security find-identity -v -p codesigning", null,
                                                  out string output, out string error);
            if (exitCode != 0)
            {
                Debug.LogError($"[Apple Unity Plug-ins] 'security find-identity' failed with exit code {exitCode}.\n{error}");
                return identities;
            }

            if (string.IsNullOrEmpty(output))
            {
                return identities;
            }

            foreach (Match match in IdentityPattern.Matches(output))
            {
                identities.Add(new SigningIdentity(match.Groups[1].Value, match.Groups[2].Value));
            }

            return identities;
        }

        /// <summary>
        /// Every signable native library in every installed Apple plug-in package.
        /// </summary>
        /// <remarks>
        /// Scans the packages' <c>NativeLibraries~</c> folders rather than reading <c>ApplePlugInEnvironment</c>'s
        /// cache, so it reports what is on disk now -- which is the point, when the question is what got signed.
        /// Static libraries are excluded: a <c>.a</c> has no signature.
        /// </remarks>
        public static List<SignableLibrary> FindSignableLibraries()
        {
            var libraries = new List<SignableLibrary>();

            foreach (UnityEditor.PackageManager.PackageInfo package in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
            {
                if (!AppleUnityPackageIdentity.Matches(package) || string.IsNullOrEmpty(package.resolvedPath))
                {
                    continue;
                }

                string[] roots;
                try
                {
                    roots = Directory.GetDirectories(package.resolvedPath,
                                                     AppleNativeLibraryUtility.SourceNativeLibraryFolderName,
                                                     SearchOption.AllDirectories);
                }
                catch (IOException exception)
                {
                    Debug.LogWarning($"[Apple Unity Plug-ins] Could not scan '{package.displayName}' for native libraries: {exception.Message}");
                    continue;
                }

                foreach (string root in roots)
                {
                    foreach (string configPath in Directory.GetDirectories(root))
                    {
                        foreach (string platformPath in Directory.GetDirectories(configPath))
                        {
                            foreach (string entry in Directory.GetDirectories(platformPath))
                            {
                                string extension = Path.GetExtension(entry);
                                if (extension == ".framework" || extension == ".bundle")
                                {
                                    libraries.Add(new SignableLibrary(package.displayName,
                                                                      Path.GetFileName(configPath),
                                                                      Path.GetFileName(platformPath),
                                                                      entry));
                                }
                            }
                        }
                    }
                }
            }

            return libraries.OrderBy(library => library.PackageName)
                            .ThenBy(library => library.Config)
                            .ThenBy(library => library.Platform)
                            .ToList();
        }

        /// <summary>
        /// Signs one library with the given identity. Returns codesign's exit code.
        /// </summary>
        public static int Sign(SignableLibrary library, string identityHash)
        {
            return new CodesignCommand()
                .WithForce()
                .WithSigningIdentity(identityHash)
                .WithoutSecureTimestamp()
                .WithPreserveMetaData("identifier,entitlements,flags")
                .WithGenerateEntitlementDer()
                .WithTarget(library.Path)
                .Run();
        }

        /// <summary>
        /// Signs every library found, reporting a summary. Returns the number that failed.
        /// </summary>
        /// <remarks>
        /// Callable from a batch-mode Editor invocation, which is why it takes plain strings and returns a count rather
        /// than throwing:
        /// <c>Unity -batchmode -quit -executeMethod Apple.Core.AppleLibrarySigning.SignAllFromCommandLine</c>
        /// </remarks>
        public static int SignAll(string identityHash, string keychainPath = null, string keychainPassword = null)
        {
            if (string.IsNullOrEmpty(identityHash))
            {
                Debug.LogError("[Apple Unity Plug-ins] No signing identity given; nothing was signed.");
                return 1;
            }

            if (!string.IsNullOrEmpty(keychainPath))
            {
                int unlockResult = new KeychainCommand()
                    .WithKeychainPath(keychainPath)
                    .WithKeychainPassword(keychainPassword)
                    .Unlock();

                if (unlockResult != 0)
                {
                    Debug.LogError($"[Apple Unity Plug-ins] Failed to unlock keychain '{keychainPath}' (exit code {unlockResult}); nothing was signed.");
                    return 1;
                }
            }

            List<SignableLibrary> libraries = FindSignableLibraries();
            if (libraries.Count == 0)
            {
                Debug.LogWarning("[Apple Unity Plug-ins] No native libraries found to sign. If plug-in packages are installed, "
                                 + "they may not have been built yet (see build.py).");
                return 0;
            }

            int failures = 0;
            foreach (SignableLibrary library in libraries)
            {
                if (Sign(library, identityHash) != 0)
                {
                    ++failures;
                    Debug.LogError($"[Apple Unity Plug-ins] Failed to sign {library.PackageName} {library.Config}/{library.Platform}/{library.FileName}");
                }
            }

            string summary = $"[Apple Unity Plug-ins] Signed {libraries.Count - failures} of {libraries.Count} native libraries with {identityHash}.";
            if (failures > 0)
            {
                Debug.LogError(summary);
            }
            else
            {
                Debug.Log(summary);
            }

            return failures;
        }

        /// <summary>
        /// Batch-mode entry point. Reads <c>-appleSigningIdentity</c>, and optionally <c>-appleKeychainPath</c> and
        /// <c>-appleKeychainPassword</c>, from the Editor's command line.
        /// </summary>
        public static void SignAllFromCommandLine()
        {
            string[] args = System.Environment.GetCommandLineArgs();

            string Value(string flag)
            {
                int index = System.Array.IndexOf(args, flag);
                return (index >= 0 && index + 1 < args.Length) ? args[index + 1] : null;
            }

            int failures = SignAll(Value("-appleSigningIdentity"),
                                   Value("-appleKeychainPath"),
                                   Value("-appleKeychainPassword"));

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(failures == 0 ? 0 : 1);
            }
        }
    }
}
#endif // UNITY_EDITOR_OSX
