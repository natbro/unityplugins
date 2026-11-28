# Release notes template

The recurring half of a GitHub release body for these plug-ins: how to install the packages, and the two
platform notes that generate most of the support questions. Copy this into the release, replace the
version table, and add whatever is actually new in that release above it.

| [Home](../README.md) | [Quick Start Guide](Quickstart.md) | [Build Script](BuildScript.md) | [Redistribution](Redistribution.md) |
| :---: | :---: | :---: | :---: |

These are the same packages published free on the Unity Asset Store, kept in sync with it. If you are
already installing from the store, there is nothing here you need.

## Packages in this release

Each plug-in carries its own version; the release tag is a date, not a plug-in version.

| Package | Version |
| :--- | :--- |
| `net.keepsimple.unityplugin.core` | 3.3.0 |
| `net.keepsimple.unityplugin.gamekit` | 4.1.0 |
| `net.keepsimple.unityplugin.storekit` | 1.0.0 |
| `net.keepsimple.unityplugin.corehaptics` | 1.3.2 |
| `net.keepsimple.unityplugin.gamecontroller` | 1.2.5 |
| `net.keepsimple.unityplugin.phase` | 1.2.8 |
| `net.keepsimple.unityplugin.accessibility` | 1.2.0 |
| `net.keepsimple.unityplugin.backgroundassets` | 1.0.0 |
| `net.keepsimple.unityplugin.spatialcontroller` | 1.0.6 |

`Apple.Core` is a dependency of all the others, so install it even if you only want one.

## Installing

In Unity, **Window > Package Manager > + > Install package from tarball**, and pick the `.tgz`. Install
`Apple.Core` first. Do not extract the archives yourself — Package Manager unpacks them, and an
already-extracted folder is not what it expects.

## macOS: extract with Package Manager, not by double-clicking

A file downloaded with a browser gets macOS's `com.apple.quarantine` flag. Letting Package Manager open
the `.tgz` is clean, and so is `tar -xzf` at a terminal: neither passes the flag on to the files inside,
which we verified on these archives. Unpacking the same download by double-clicking it in Finder does
propagate it, and a quarantined native library can then fail to load in the Editor.

If you have already done that, clear the flag and reimport:

```
xattr -dr com.apple.quarantine <the extracted folder>
```

## macOS: sign the plug-in libraries before notarizing a Mac build

Only for shipping a macOS player, and only when you notarize. iOS, tvOS and visionOS builds need nothing
here.

The native libraries ship unsigned on device slices and ad-hoc signed for macOS and the simulators,
which is the same state Apple's own build of the upstream project produces. For a player build the
plug-in rewrites that signature anyway: `Apple.Core` adds a Run Script phase to the generated Xcode
project that re-signs each library with your identity before embedding it, so your signature is the one
that ships. Nothing to do.

The gap is a macOS build where Unity does not generate an Xcode project. That phase never runs, the
ad-hoc signature survives into your `.app`, and notarization rejects it, because notarization requires
every nested binary to be signed with a Developer ID. Three ways out, in order of least effort:

1. Build macOS through a generated Xcode project, so the re-signing phase runs as it does for iOS.
2. Sign the bundle inside the finished `.app` before you notarize:
   `codesign --force --sign <identity> "YourGame.app/Contents/PlugIns/AppleCoreNativeMac.bundle"`,
   once per plug-in bundle, then sign the app itself.
3. For CI, re-sign the installed packages in place before building, with the Editor's batch entry point:
   `-executeMethod Apple.Core.AppleLibrarySigning.SignAllFromCommandLine -appleSigningIdentity <hash>`.
   It issues the same `codesign` command a full build would.

Ad-hoc signatures are also why `spctl` reports these libraries as rejected if you check them directly.
That is the notarization gate for applications a user launches, not for library content you add to a
project, and it is not a problem to fix.

## License

Apache 2.0, unmodified. Every package carries `LICENSE.txt` and a `NOTICE.txt` recording what was
changed from the upstream project. Built from Apple's open-source Apple Unity Plug-Ins project; not
affiliated with, endorsed by, or sponsored by Apple Inc.
