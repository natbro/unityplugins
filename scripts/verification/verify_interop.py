"""
Static audit: every call into native code must sit behind a guard.

These assemblies build for every Unity target, which means a DllImport declaration compiles on Android and
Windows even though the library it names does not exist there. Nothing stops that at compile time; the failure
is a DllNotFoundException the first time the call runs. The only cheap defence is the convention that every
call site checks something first, and the only way to keep that convention is to check it.

Two guard styles count, because the plug-ins use both:

  - a runtime check, such as an early return on CanCallNative or on a handle still being IntPtr.Zero;
  - a preprocessor fence, where the calling code is compiled out entirely on platforms without the library.

This is a lint, not a proof. It looks for a guard anywhere in the enclosing method rather than tracing which
paths actually reach the call, so an unusual arrangement can still fool it. It is fast, needs nothing installed, and catches the realistic regression: someone adds an
interop call and forgets the check.
"""

import argparse
import re
import sys

import verify_common as common

# A DllImport attribute followed, possibly after other attributes, by the extern declaration it applies to.
# The C# method name is what call sites use, so that is what gets collected; EntryPoint only matters to the
# native linker.
DLLIMPORT = re.compile(r"\[\s*DllImport\b")
EXTERN_DECL = re.compile(r"\bextern\s+[\w<>\[\],.\s]+?\s(\w+)\s*\(")

# Preprocessor conditions that establish the native library exists. An #else on one of these is the branch
# where it does not, which is tracked separately.
NATIVE_CONDITION = re.compile(
    r"NATIVE_AVAILABLE|UNITY_IOS|UNITY_TVOS|UNITY_VISIONOS|UNITY_STANDALONE_OSX|UNITY_EDITOR_OSX")

# Runtime guards: an availability check, a handle known to be non-null, or a catch for what a missing library raises.
RUNTIME_GUARDS = ("CanCallNative", "IsNativeLibraryAvailable", "NativeLibraryAvailable",
                  "IntPtr.Zero", "DllNotFoundException", "EntryPointNotFoundException",
                  "IsSupportedOnThisPlatform", "IsSupported")

# Blocks that are part of a method's internals rather than its boundary. The scope search expands out through
# these so that a guard at the top of a method still covers a call nested inside a loop or a conditional, and so
# that a call inside a try is covered by the catch that follows it.
CONTROL_FLOW = re.compile(
    r"^\s*(?:\}\s*)?(?:if|else|for|foreach|while|do|switch|case|default|try|catch|finally|using|lock|fixed|unsafe)\b")


def _brace_depths(lines):
    depths, depth = [], 0
    for line in lines:
        code = re.sub(r"//.*$", "", line)
        code = re.sub(r'"(?:\\.|[^"\\])*"', '""', code)  # string literals can contain braces
        depths.append(depth)
        depth += code.count("{") - code.count("}")
    return depths


def _block_start(lines, depths, index, target):
    """The first line of the block that `index` sits in, including the line that opens it."""
    start = 0
    for i in range(index - 1, -1, -1):
        if depths[i] < target:
            start = i
            break

    # The line that drops a level is usually the bare `{`. With Allman bracing the thing that opens the block --
    # `if (handle != IntPtr.Zero)`, or a method signature -- sits above it at the same depth, and that is where
    # the guard lives. Walk back over those so the condition is inside the scope rather than just outside it.
    opener = depths[start]
    while start > 0:
        previous = lines[start - 1].strip()
        if depths[start - 1] != opener or previous.startswith("}") or not previous:
            break
        start -= 1

    return start


def enclosing_scope(lines, index):
    """
    The line range of the member containing `lines[index]`.

    Scoping matters more than it sounds, in both directions. A fixed window of surrounding lines finds guards
    belonging to the method next door and calls the site guarded, which lets an unguarded call through. Scoping
    to the innermost block is the opposite error: it excludes the `catch` that protects a call inside a `try`,
    and excludes a guard at the top of a method from a call nested in a loop.

    So the search starts at the innermost block and expands outward while the thing opening it is control flow,
    stopping at the member boundary.
    """
    depths = _brace_depths(lines)
    target = depths[index]
    start = _block_start(lines, depths, index, target)

    while depths[start] > 0 and CONTROL_FLOW.match(lines[start]):
        target = depths[start]
        start = _block_start(lines, depths, start, target)

    end = len(lines)
    for i in range(index + 1, len(lines)):
        if depths[i] < target:
            end = i
            break

    return start, end

PLUGINS_TO_AUDIT = ["Apple.Core", "Apple.CoreHaptics", "Apple.GameController"]

# Files whose unguarded native calls are known and accepted, keyed by plug-in and listed relative to that
# plug-in's source root. Listing a file here does not make the calls safe; it records that the gap was
# considered and left, so that the check still fails on anything new.
#
# Apple.Core's NS* types are thin bridges over Foundation objects. They are reached through an NSObject handle
# that only native code can produce, and their callers are the Apple-only plug-ins rather than game code, so in
# practice they are not reachable on a platform without the library. They were left unguarded because guarding
# roughly 100 call sites buys little over guarding the paths that game code actually touches, which is what
# Availability does. Revisit if any of them becomes part of a cross-platform API.
KNOWN_GAPS = {
    "Apple.Core": {
        "AppleLogger.cs",
        "NSArray.cs", "NSData.cs", "NSDateComponents.cs", "NSDictionary.cs", "NSError.cs",
        "NSException.cs", "NSMutableArray.cs", "NSMutableDictionary.cs", "NSNull.cs",
        "NSNumber.cs", "NSObject.cs", "NSString.cs",
    },
}


TYPE_DECL = re.compile(r"\b(?:class|struct)\s+(\w+)")


def collect_externs(source_root):
    """
    Every native entry point in this plug-in, as (declaring_type, method_name).

    The declaring type matters. A plug-in commonly wraps an extern in a public method of the same name --
    CHHapticEngine.HardwareSupportsHaptics wraps CHHapticEngineInterface.HardwareSupportsHaptics -- and matching
    on the bare name would report every call to the safe wrapper as an unguarded native call.

    Collected across the whole plug-in rather than per file, because the declaration and the call are usually in
    different files: CoreHaptics declares them in its *Interface types, Apple.Core declares and calls in place.
    """
    externs = set()
    for path in sorted(source_root.rglob("*.cs")):
        lines = path.read_text(encoding="utf-8-sig", errors="replace").splitlines()
        current_type, pending = None, False

        for line in lines:
            type_match = TYPE_DECL.search(line)
            if type_match and not line.strip().startswith("//"):
                current_type = type_match.group(1)

            if DLLIMPORT.search(line):
                pending = True
            if pending:
                match = EXTERN_DECL.search(line)
                if match:
                    externs.add((current_type, match.group(1)))
                    pending = False
                elif line.strip().endswith(";") and "extern" not in line and not line.strip().startswith("["):
                    pending = False

    return externs


def preprocessor_states(lines):
    """
    For each line, whether it sits inside a preprocessor branch that implies the native library is present.

    Tracks #if/#elif/#else/#endif so that the #else of an Apple-only #if is correctly treated as the branch
    where the library is absent, not as guarded.
    """
    states = []
    stack = []  # each entry: (condition_is_native, currently_in_else)

    for line in lines:
        stripped = line.strip()

        if stripped.startswith("#if"):
            stack.append([bool(NATIVE_CONDITION.search(stripped)), False])
        elif stripped.startswith("#elif") and stack:
            stack[-1] = [bool(NATIVE_CONDITION.search(stripped)), False]
        elif stripped.startswith("#else") and stack:
            # Inside the else of "#if <native>", the library is the thing that is absent.
            stack[-1][1] = True
        elif stripped.startswith("#endif") and stack:
            stack.pop()

        states.append(any(is_native and not in_else for is_native, in_else in stack))

    return states


def is_declaration(line):
    stripped = line.strip()
    return (stripped.startswith("//")
            or stripped.startswith("[DllImport")
            or " extern " in line)


def build_call_pattern(externs, local_types):
    """
    Matches only a real entry into native code, for one file.

    Two forms count, mirroring how C# resolves the name:
      - qualified by the declaring type, `CHHapticEngineInterface.Start(`, valid from anywhere;
      - unqualified, `Start(`, but only inside the file that declares the type it belongs to.

    A call qualified by some other type is a wrapper rather than an entry point and must not match. That
    distinction is the whole point: CHHapticEngine.HardwareSupportsHaptics is the safe public wrapper around
    CHHapticEngineInterface.HardwareSupportsHaptics, and conflating them reports the guard itself as unguarded.
    """
    alternatives = []
    for declaring_type, method in sorted(externs, key=lambda e: (e[0] or "", e[1])):
        name = re.escape(method)
        if declaring_type:
            alternatives.append(rf"\b{re.escape(declaring_type)}\s*\.\s*{name}\s*\(")
            if declaring_type in local_types:
                alternatives.append(rf"(?<![.\w]){name}\s*\(")
        else:
            alternatives.append(rf"(?<![.\w]){name}\s*\(")

    return re.compile("|".join(alternatives)) if alternatives else None


def audit_file(path, externs):
    """Returns (guarded, unguarded) call-site line numbers for one file."""
    if not externs:
        return [], []

    lines = path.read_text(encoding="utf-8-sig", errors="replace").splitlines()
    fenced = preprocessor_states(lines)

    types_here = {m.group(1) for line in lines
                  for m in [TYPE_DECL.search(line)] if m and not line.strip().startswith("//")}
    call = build_call_pattern(externs, types_here)
    if call is None:
        return [], []

    guarded, unguarded = [], []
    for index, line in enumerate(lines):
        if not call.search(line) or is_declaration(line):
            continue

        if fenced[index]:
            guarded.append(index + 1)
            continue

        start, end = enclosing_scope(lines, index)
        window = lines[start:end]
        if any(guard in w for w in window for guard in RUNTIME_GUARDS):
            guarded.append(index + 1)
        else:
            unguarded.append(index + 1)

    return guarded, unguarded


def audit_plugin(name):
    source = common.plugin_source(name)
    externs = collect_externs(source)
    known = KNOWN_GAPS.get(name, set())
    total_guarded, findings, accepted = 0, [], 0

    for path in sorted(source.rglob("*.cs")):
        guarded, unguarded = audit_file(path, externs)
        total_guarded += len(guarded)
        if not unguarded:
            continue

        if path.name in known or str(path.relative_to(source)) in known:
            accepted += len(unguarded)
            continue

        for line in unguarded:
            findings.append((path.relative_to(common.REPO_ROOT), line))

    return externs, total_guarded, accepted, findings


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--plugin", action="append", choices=sorted(common.PLUGIN_SOURCES),
                        help="Audit only this plug-in. Repeatable; defaults to the ones with an interop layer.")
    parser.add_argument("--list-externs", action="store_true",
                        help="Also print the native entry points discovered, to sanity check detection.")
    args = parser.parse_args(argv)

    common.heading("Native call-site audit")
    results = common.Results("Every interop call behind a guard")

    for name in (args.plugin or PLUGINS_TO_AUDIT):
        externs, guarded, accepted, findings = audit_plugin(name)
        total = guarded + accepted + len(findings)

        if not externs:
            # Distinguish "nothing to guard" from "detection failed", which would otherwise both read as a pass.
            results.add(name, True, "no native entry points declared")
            continue

        detail = f"{guarded}/{total} guarded, {len(externs)} entry points"
        if accepted:
            detail += f", {accepted} in known gaps"
        results.add(name, not findings, detail)

        if args.list_externs:
            print(f"      externs: {', '.join(sorted(externs))}")
        for path, line in findings:
            print(f"      unguarded: {path}:{line}")

    return results.report()


if __name__ == "__main__":
    sys.exit(main())
