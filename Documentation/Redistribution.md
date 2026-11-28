# Redistributing the Apple Unity Plug-Ins

Notes for anyone building these plug-ins and republishing them, for example as prebuilt packages on the
Unity Asset Store, so that developers do not have to build from source on a Mac.

This is engineering documentation, not legal advice. Get a lawyer's review before you publish.

| [Home](../README.md) | [Quick Start Guide](Quickstart.md) | [Build Script](BuildScript.md) |
| :---: | :---: | :---: |

## What the license allows

`LICENSE.txt` is the unmodified Apache License 2.0, with no added terms. Section 2 grants a perpetual,
worldwide, irrevocable, royalty-free right to reproduce, prepare derivative works of, sublicense, and
distribute the work **in Source or Object form**. Compiled native libraries are Object form, so shipping
prebuilt packages is inside the grant, including commercially.

The same license file is already vendored into all seven packages, so each distributed `.tgz` satisfies
section 4(a) without any extra work.

### What you must do

| Section | Requirement | Status |
| :------ | :---------- | :----- |
| 4(a) | Include a copy of the license | Already in each package |
| 4(b) | Give prominent notice on files you changed | **Yours to do.** Record changes in `NOTICE` or each `CHANGELOG.md` |
| 4(c) | Retain existing copyright, patent, trademark, and attribution notices | **Yours to do.** Do not strip the `Copyright © … Apple, Inc.` headers |
| 4(d) | Propagate the `NOTICE` file | `NOTICE` collects the third-party attributions; carry it forward |

### Third-party code inside the packages

All MIT, all redistributable, all requiring their notices to survive. See `NOTICE` for details.

| Component | Ships inside | License |
| :-------- | :----------- | :------ |
| SimpleJSON | Apple.CoreHaptics | MIT |
| UnityPickers | Apple.CoreHaptics, Apple.PHASE | MIT |
| xNode | Apple.PHASE | MIT |

No prebuilt binaries are committed to this repository; everything is compiled from source, so you are not
redistributing any Apple binary.

There is no contributor license agreement, but Apache 2.0 section 5 makes contributions inbound under the
same license by default, so the external contributions in this repository are covered.

## What the license does not allow

**Trademarks.** Section 6 grants no rights to Apple's marks. You must not name your product after Apple,
use Apple logos in store artwork, or imply endorsement. Describing compatibility is fine and is how you
should write your listing: "for Apple's GameKit framework", not "Apple GameKit for Unity".

**The `com.apple.*` package namespace.** Unity locks a package namespace to a verified publisher account.
You cannot publish under `com.apple.unityplugin.*`; rename to a namespace you control.

## Packaging

Publish these as UPM packages (`.tgz`), which is what `build.py` already produces in `Build/`. Unity's
Asset Store supports UPM publishing for tools, extensions, and SDKs through a separate publisher portal,
which requires identity verification.

**Do not ship these as `.unitypackage`.** Native libraries are staged in a `NativeLibraries~` folder, and
the trailing `~` hides that folder from Unity's asset database. A classic `.unitypackage` export only
carries assets the asset database knows about, so the native libraries would be silently dropped and the
resulting Xcode project would link nothing. The UPM `.tgz` path has no such problem: the packer tars the
whole package directory, and `AppleUnityPackage` finds `NativeLibraries~` through ordinary file system
calls rather than the asset database.

If you ever do need a `.unitypackage`, the native libraries have to move to a folder without the `~` and
`ApplePlugInEnvironment.SourceNativeLibraryFolderName` has to change with them.

Also confirm that `Assets/TextMesh Pro/` in the Apple.GameController development project stays outside the
packed package root. It is Unity-licensed and must not be redistributed. It is excluded today because the
packer works from the directory containing `package.json`, and TextMesh Pro is a sibling of that directory.

## Renaming the packages

Several strings have to agree or native library discovery fails **silently**, producing a build whose Xcode
project has no plug-in libraries linked:

- `package.json` `name` must match `AppleUnityPackageIdentity.PackageNamePrefix`
- `package.json` `author.name` must match `AppleUnityPackageIdentity.PackageAuthorName`
- `package.json` `displayName` must match the plug-in's `AppleBuildStep.DisplayName` override, and must
  start with `AppleUnityPackage.ApplePackageDisplayNamePrefix`
- inter-package `dependencies` keys, and the keys in each development project's `Packages/manifest.json`

Use the script rather than doing this by hand. Your identity is declared once, in `publisher.toml` at the
repository root:

```toml
package_prefix = "net.example.unityplugin"
bundle_prefix  = "net.example"
author_name    = "Example Co"
author_email   = "support@example.com"
author_url     = "https://example.com"
display_prefix = ""
```

```bash
python3 scripts/python/upi_rebrand.py           # print the plan, change nothing
python3 scripts/python/upi_rebrand.py --apply   # write it
```

Any field can be overridden on the command line for a one-off build, and with no `publisher.toml` the two
core fields become required flags: `--package-prefix` and `--author`.

`display_prefix` is worth a word. Empty means the `Apple.Core`, `Apple.GameController` display names are
kept. That is deliberate: in a display name `Apple` names the platform these plug-ins target, not the
publisher of the package, and section 6 withholds trademark rights for identifying *your* product rather
than for stating what a package is compatible with. Set it if you would rather ship `Example.Core`.

Point support contacts at yourself: under section 9 you may offer support, but only on your own behalf, and
you must indemnify Apple for liability arising from doing so.

After applying, open a project that consumes the renamed packages and confirm the Editor lists them with
their native libraries found rather than warning that a macOS library is missing.

## Releasing

`release.py` at the repository root is the entry point that runs the rename, the build, the signing and the
packing together, and then verifies the result:

```bash
./release.py -c <signing-identity-hash> -o dist
```

It snapshots the working tree into a throwaway git worktree and renames *that*, so nothing in your checkout
is modified. Keeping the rename a build parameter rather than a repository state is what lets a fork rebase
onto `apple/unityplugins` cleanly.

The verification step is not redundant. `build.py` reports a failed pack as a warning and still exits `0`,
so its exit code does not tell you whether packages were produced. `release.py` exits non-zero if they were
not, and also opens each `.tgz` to confirm the package name, the author, the native bundle identifiers and
the code signature are the ones you asked for -- the first two being the pair that fails silently.

Add `--no-rebrand` to build under Apple's own identity, which is how you reproduce an upstream result. That
output is not redistributable.

## Support expectations

Sections 7 and 8 disclaim all warranty and liability. The Asset Store expects you to support what you
publish. That support burden, not the license, is the real cost of redistributing this.
