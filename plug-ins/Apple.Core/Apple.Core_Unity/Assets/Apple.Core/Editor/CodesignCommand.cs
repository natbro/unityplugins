#if UNITY_EDITOR_OSX
using System.Collections.Generic;
using System.IO;

namespace Apple.Core
{
    public class CodesignCommand
    {
        private List<string> _parameters;
        private List<string> _targets;

        public CodesignCommand()
        {
            _parameters = new List<string>();
            _targets = new List<string>();
        }

        public CodesignCommand WithForce()
        {
            _parameters.Add("--force");
            return this;
        }

        public CodesignCommand WithVerify()
        {
            _parameters.Add("--verify");
            return this;
        }

        public CodesignCommand WithDeep()
        {
            _parameters.Add("--deep");
            return this;
        }

        public CodesignCommand WithVerbose()
        {
            _parameters.Add("--verbose");
            return this;
        }

        public CodesignCommand WithKeychainPath(string keychainPath)
        {
            _parameters.Add($"--keychain '{Path.GetFullPath(keychainPath)}'");
            return this;
        }

        /// <summary>
        /// Adds <c>--timestamp=none</c>. A secure timestamp requires reaching Apple's timestamp server, which a library
        /// signed for local development neither needs nor should depend on.
        /// </summary>
        public CodesignCommand WithoutSecureTimestamp()
        {
            _parameters.Add("--timestamp=none");
            return this;
        }

        /// <summary>
        /// Adds <c>--generate-entitlement-der</c>, required for entitlements to be honoured on current OS versions.
        /// </summary>
        public CodesignCommand WithGenerateEntitlementDer()
        {
            _parameters.Add("--generate-entitlement-der");
            return this;
        }

        public CodesignCommand WithPreserveMetaData(string metaData)
        {
            _parameters.Add($"--preserve-metadata={metaData}");
            return this;
        }

        public CodesignCommand WithSigningIdentity(string signingIdentityName)
        {
            _parameters.Add($"--sign '{signingIdentityName}'");
            return this;
        }

        public CodesignCommand WithEntitlementsPath(string entitlementsPath)
        {
            _parameters.Add($"--entitlements '{entitlementsPath}'");
            return this;
        }

        public CodesignCommand WithTarget(string targetPath)
        {
            _targets.Add(targetPath);
            return this;
        }

        public CodesignCommand WithTargets(IEnumerable<string> targetPaths)
        {
            _targets.AddRange(targetPaths);
            return this;
        }

        public int Run()
        {
            var commands = new List<string>();

            foreach(var target in _targets)
            {
                var command = $"codesign {string.Join(" ", _parameters)} '{target}'";
                commands.Add(command);
            }

            var compoundCommand = string.Join(" && ", commands);

            return ShellCommandRunner.Run(compoundCommand);
        }
    }
}
#endif // UNITY_EDITOR_OSX
