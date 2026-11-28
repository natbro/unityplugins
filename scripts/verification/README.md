# Verification

Checks that the plug-ins still hold the properties the cross-platform work gave them. These exist because the
properties in question fail quietly: a plug-in can compile everywhere and still throw the first time a
non-Apple build touches it, and nothing in an ordinary build catches that.

```bash
python3 scripts/verification/verify.py            # all checks
python3 scripts/verification/verify.py interop    # one check
python3 scripts/verification/verify.py --list
```

Exits non-zero if anything fails, so it works as a gate. Nothing here needs a Unity license, and nothing needs
Unity build modules for the platforms being checked, which matters because a Mac typically has only the Apple
targets installed and the interesting cases are Android and Windows.

| Check | Needs | Runtime |
| :--- | :--- | :--- |
| `interop` | nothing | instant |
| `compile` | .NET SDK, one Unity install | ~1 min |
| `runtime` | .NET SDK, one Unity install | ~15 s |

## What each check proves

### `interop` — every native call sits behind a guard

These assemblies build for every Unity target, so a `DllImport` declaration compiles on Android even though the
library it names does not exist there. Nothing catches that at compile time; the failure is a
`DllNotFoundException` the first time the call runs. The convention is that every call site checks something
first, and this verifies the convention holds.

It finds native entry points by locating `[DllImport]` externs and recording the type that declares each one,
then looks for calls to them. Two guard styles count: a runtime check (`CanCallNative`, a handle still being
`IntPtr.Zero`, a `catch` for `DllNotFoundException`) and a preprocessor fence where the calling code is compiled
out entirely.

**This is a lint, not a proof.** It accepts a guard anywhere in the enclosing member rather than tracing which
paths actually reach the call, so a sufficiently odd arrangement can still fool it. It catches the realistic
regression: someone adds an interop call and forgets the check.

Two details are load-bearing, and both were wrong in the first version:

- Calls are matched by declaring type, not by bare name. `CHHapticEngine.HardwareSupportsHaptics` is the safe
  public wrapper around `CHHapticEngineInterface.HardwareSupportsHaptics`; matching on the name alone reports
  the guard itself as unguarded.
- The search is scoped to the enclosing member. A fixed window of nearby lines finds guards belonging to the
  method next door and lets unguarded calls through; scoping to the innermost block is the opposite error,
  excluding the `catch` that protects a call inside a `try` and excluding a method-level guard from a call
  nested inside a loop.

### `compile` — the plug-ins build for every target, with the right availability answer

Compiles the real sources against Unity's managed reference assemblies once per platform define set. A probe
file asserts the expected value of each plug-in's native-availability constant at compile time, using an array
length that goes negative on a mismatch, so a wrong answer fails the build instead of passing silently.

The configuration worth keeping is *Editor on Windows targeting iOS*: the active build target is an Apple
platform, but the macOS bundle cannot load in a Windows editor, so availability has to be false.

The check also fails on any `CS0162` unreachable-code warning. Testing a `const bool` directly in an `if` makes
the other arm unreachable and emits that warning at every call site, which would put warnings in the Unity
console on every build. Guards read the constant through a property instead, which folds the same way without
the diagnostic.

### `runtime` — guarded code degrades instead of throwing

The compile check proves the code builds and the constant is right. Neither proves a guard works, since a guard
can be present and still be bypassed. This compiles the real sources with non-Apple defines into an executable
and runs it.

Currently one case: a `CHHapticPatternPlayer` constructed with a handle that cannot be real must refuse it and
leave `PlayerId` at `IntPtr.Zero`, after which every method does nothing. To see the check earn its keep, revert
the guard in the constructor and run it again — the id is adopted, `Start()` enters a library that is not there,
and the probe reports a `DllNotFoundException`.

## Known gaps

`verify_interop.py` carries a `KNOWN_GAPS` allowlist. Listing a file there does not make its calls safe; it
records that the gap was looked at and left, so the check still fails on anything new.

Apple.Core's `NS*` types are on that list — roughly 100 unguarded call sites. They are thin bridges over
Foundation objects, reached through a handle only native code can produce, and their callers are the Apple-only
plug-ins rather than game code, so they are not reachable on a platform without the library. Guarding them buys
little over guarding the paths game code actually touches, which is what `Availability` does. Revisit if any of
them becomes part of a cross-platform API.

## Not covered here

- **The plug-ins' own test suites.** Unity's `-runTests` needs a license that batch mode did not have when this
  was written; it exits 198. The CoreHaptics tests are device-hardware integration tests and want a real device
  regardless.
- **`build.py` end to end.** Native library checks during this work used stub `.bundle` directories rather than
  real Xcode output. `AppleUnityPackage` finds `NativeLibraries~` with ordinary file system calls and a
  `.bundle` is just a directory, so `NativeLibraries~/Release/macOS/Name.bundle/Contents/MacOS/Name` containing
  anything is enough to exercise discovery.
- **Anything inside Unity.** Package discovery, the glyph importer, and the optional Input System assembly were
  verified by driving the editor in batch mode (`-batchmode -nographics -quit -executeMethod`). Those runs are
  not scripted here because they need a licensed editor. Two traps if you write one: licensing errors appear in
  the log even on successful runs, so the line that matters is `No valid Unity Editor license found`; and grep
  for `error CS` rather than `error`, which matches licensing noise.

## Adding a check

`verify_common.py` has the shared pieces: locating a usable Unity install, resolving plug-in source paths,
escaping defines for MSBuild, and the results table. A new check is a module with a `main(argv)` returning an
exit code, registered in `CHECKS` in `verify.py`.

Note `common.find_unity` skips installs whose managed reference assemblies it cannot locate. Unity moved these
in 6000.3, from `Contents/Managed/UnityEngine` to `Contents/Resources/Scripting/Managed/UnityEngine`, so
`MANAGED_DIR_CANDIDATES` carries both; add to it if a future version moves them again. Getting this wrong is
worth avoiding because referencing a directory that does not exist fails every source file with `CS0246`, which
reads like the plug-in is broken rather than like the references are missing.
