#! /usr/bin/env python3
# Requirements: python3, a git checkout, Xcode command line tools

"""Build, sign and pack the Apple Unity Plug-Ins under a publisher identity of your choosing.

This is the CI entry point. It wraps the three steps that have to agree with each other:

  1. upi_rebrand.py   rewrites package identity (package name, author, display name, bundle id prefix)
  2. build.py         builds the native libraries, signs them, and packs each plug-in into a .tgz
  3. verification     confirms every expected .tgz exists and carries the expected identity, inside and out

The identity itself is declared once, in publisher.toml at the repository root, rather than retyped into every
invocation. Nine packages whose names and author must agree with two C# constants is not something to pass by
hand; a typo in one of them produces a package that installs and then silently links no native libraries.

Step 3 is not redundant. build.py reports a failed pack as a warning and still exits 0, so a green exit code
from it does not mean packages were produced. This script exits non-zero if they were not.

By default nothing in the working tree is modified: the tree is snapshotted into a throwaway git worktree, the
rebrand and build happen there, and the worktree is removed afterwards. That is what makes the rename a build
parameter rather than a repository state, so rebasing onto apple/unityplugins stays a clean rebase.

The keychain password is read from the UPI_KEYCHAIN_PASSWORD environment variable, never from an argument,
because arguments are visible to any process that can run `ps`.

Examples:
    ./release.py -c DCDDB4C3C10818ED43028F311D9B6925D3E3AD2C -o dist
        Every plug-in, every platform, signed, under the identity in publisher.toml. This is the CI invocation.

    ./release.py -p Core -m iOS -c DCDDB4C3C10818ED43028F311D9B6925D3E3AD2C
        One plug-in, one platform, for a quick check.

    ./release.py --no-rebrand -p Core -m iOS
        Apple's own identity, unsigned. For reproducing an upstream result; not redistributable.

    ./release.py --author "Keep Simple Ltd" -c DCDDB4C3C10818ED43028F311D9B6925D3E3AD2C
        Any field of publisher.toml can be overridden for a one-off build without editing the file.
"""

import argparse
import json
import os
import pathlib
import plistlib
import re
import shutil
import subprocess
import sys

REPO_ROOT = pathlib.Path(__file__).resolve().parent
ALL_PLUGINS = ["Accessibility", "BackgroundAssets", "Core", "CoreHaptics", "GameController",
               "GameKit", "PHASE", "SpatialController", "StoreKit"]
KEYCHAIN_PASSWORD_VARIABLE = "UPI_KEYCHAIN_PASSWORD"

sys.path.insert(0, str(REPO_ROOT / "scripts" / "python"))
import upi_publisher  # noqa: E402  -- needs REPO_ROOT above to be importable


def run(command, cwd=None, check=True, capture=False):
    """Runs a command, echoing it first so a CI log shows exactly what was done."""
    print(f"  $ {' '.join(str(part) for part in command)}", flush=True)
    result = subprocess.run(command, cwd=cwd, text=True,
                            stdout=subprocess.PIPE if capture else None,
                            stderr=subprocess.STDOUT if capture else None)
    if check and result.returncode != 0:
        if capture and result.stdout:
            print(result.stdout)
        sys.exit(f"error: command failed with exit code {result.returncode}")
    return result


def git(*args, check=True):
    result = subprocess.run(["git", "-C", str(REPO_ROOT), *args], text=True,
                            stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    if check and result.returncode != 0:
        sys.exit(f"error: git {' '.join(args)} failed: {result.stderr.strip()}")
    return result.stdout.strip()


def snapshot_to_worktree(destination):
    """Checks the working tree out into a throwaway worktree, uncommitted changes included.

    A temporary index is used so the caller's staged changes are untouched. Ignored files are excluded, which is
    what makes the worktree build from clean rather than inheriting stale native output.
    """
    index_file = destination.parent / f".{destination.name}-index"
    if index_file.exists():
        index_file.unlink()

    environment = dict(os.environ, GIT_INDEX_FILE=str(index_file))
    for args in (["read-tree", "HEAD"], ["add", "-A"]):
        result = subprocess.run(["git", "-C", str(REPO_ROOT), *args], env=environment,
                                text=True, capture_output=True)
        if result.returncode != 0:
            sys.exit(f"error: could not snapshot the working tree: {result.stderr.strip()}")

    tree = subprocess.run(["git", "-C", str(REPO_ROOT), "write-tree"], env=environment,
                          text=True, capture_output=True).stdout.strip()
    index_file.unlink()

    commit = git("commit-tree", tree, "-p", git("rev-parse", "HEAD"), "-m", "release.py snapshot")
    git("worktree", "prune")
    if destination.exists():
        shutil.rmtree(destination, ignore_errors=True)
    git("worktree", "add", "--detach", str(destination), commit)
    print(f"  snapshot {commit[:10]} checked out at {destination}")
    return commit


def unlock_keychain(keychain_path):
    """Unlocks a keychain so codesign can reach its identities without a UI prompt."""
    password = os.environ.get(KEYCHAIN_PASSWORD_VARIABLE)
    if password is None:
        sys.exit(f"error: --keychain-path given but {KEYCHAIN_PASSWORD_VARIABLE} is not set.")

    resolved = str(pathlib.Path(keychain_path).expanduser().resolve())
    print(f"  unlocking {resolved}")
    # Not through run(): the password must not be echoed.
    for command in (["security", "unlock-keychain", "-p", password, resolved],
                    ["security", "set-keychain-settings", "-lut", "7200", resolved]):
        if subprocess.run(command, capture_output=True, text=True).returncode != 0:
            sys.exit(f"error: {command[1]} failed for {resolved}")


def signing_identity_name(identity_hash):
    """The human-readable name for a signing identity hash, or None if this machine does not have it."""
    output = subprocess.run(["security", "find-identity", "-v", "-p", "codesigning"],
                            text=True, capture_output=True).stdout
    for match in re.finditer(r'^\s*\d+\)\s+([0-9A-F]{40})\s+"(.+)"\s*$', output, re.MULTILINE):
        if match.group(1).upper() == identity_hash.upper():
            return match.group(2)
    return None


def bundle_identifier(bundle):
    """CFBundleIdentifier from a bundle's Info.plist, or None if it has none.

    Read from the plist rather than from `codesign -d`, which reports an identifier only for a signed bundle.
    An unsigned build still has correct bundle identifiers, and failing its verification over a missing signature
    field would report a rebrand problem that does not exist.
    """
    # Flat bundles (iOS/tvOS frameworks) keep Info.plist at the root; macOS frameworks and .bundle wrappers put it
    # under Contents or Resources, sometimes via a symlink into Versions.
    for relative in ("Info.plist", "Contents/Info.plist", "Resources/Info.plist"):
        candidate = bundle / relative
        if candidate.is_file():
            try:
                return plistlib.loads(candidate.read_bytes()).get("CFBundleIdentifier")
            except (OSError, plistlib.InvalidFileException):
                return None
    return None


def verify_packages(build_output, plugins, expect_identity, expect_bundle_prefix,
                    expect_package_prefix=None, expect_author=None):
    """Confirms a .tgz was produced per plug-in and that its contents carry the expected identity.

    build.py warns and exits 0 when a pack fails, so this is the step that decides whether the release worked.

    Three separate things get checked, because they fail three different ways. A missing .tgz is a build failure.
    A wrong code signature ships a library nothing will load. A wrong package name or author is the quiet one:
    everything builds, everything packs, and the Editor then declines to associate the native libraries with the
    package, so a user installs the plug-in and gets an Xcode project with nothing linked.

    Each archive is extracted into its own directory. Every UPM tarball roots at "package/", so extracting them
    into one place makes them overwrite each other: the manifests collide exactly, leaving a single package.json
    to check out of nine, and the libraries merge into a union whose membership depends on extraction order.
    """
    print("\nVerifying packages")
    archives = sorted(build_output.glob("*.tgz"))
    if not archives:
        sys.exit(f"error: no .tgz packages were produced in {build_output}")

    for archive in archives:
        print(f"  {archive.name}  ({archive.stat().st_size // 1024} KiB)")

    failures = []
    if len(archives) != len(plugins):
        failures.append(f"expected {len(plugins)} package(s), found {len(archives)}")

    if not (expect_identity or expect_bundle_prefix or expect_package_prefix or expect_author):
        print("  nothing further to check: no signing identity and no rebrand to confirm")
        return True

    extracted = build_output / ".verify"
    shutil.rmtree(extracted, ignore_errors=True)
    extracted.mkdir(parents=True)

    manifests_checked = 0
    bundles_checked = 0
    try:
        for archive in archives:
            # One directory per archive, named after the archive, so a failure names the package it came from.
            root = extracted / archive.name[: -len(".tgz")]
            root.mkdir(parents=True)
            subprocess.run(["tar", "-xzf", str(archive), "-C", str(root)], check=True)
            label = root.name

            if expect_package_prefix or expect_author:
                # Only the manifest at the package root counts. Anything deeper is a sample or a test fixture,
                # and holding those to the publisher's identity would fail a release for no reason.
                manifest = root / "package" / "package.json"
                if not manifest.is_file():
                    failures.append(f"{label} has no package/package.json")
                else:
                    manifests_checked += 1
                    try:
                        metadata = json.loads(manifest.read_text(encoding="utf-8"))
                    except (OSError, json.JSONDecodeError) as error:
                        failures.append(f"{label} package.json could not be read: {error}")
                        metadata = None

                    if metadata is not None:
                        name = metadata.get("name", "<none>")
                        author = metadata.get("author") or {}
                        author_name = author.get("name", "<none>") if isinstance(author, dict) else str(author)
                        if expect_package_prefix and not name.startswith(expect_package_prefix + "."):
                            failures.append(f"{label} is named '{name}', expected it to begin with "
                                            f"'{expect_package_prefix}.'")
                        if expect_author and author_name != expect_author:
                            failures.append(f"{label} records author '{author_name}', expected '{expect_author}'")

            if not (expect_identity or expect_bundle_prefix):
                continue

            bundles = [path for path in root.rglob("*")
                       if path.suffix in (".framework", ".bundle")
                       and ".dSYM" not in str(path) and "Release" in path.parts]
            if not bundles:
                # Not every plug-in ships a framework or bundle; PHASE ships static libraries on most platforms,
                # and a .a carries no signature at all. Absence is only a failure when nothing anywhere has one.
                continue

            for bundle in bundles:
                bundles_checked += 1

                if expect_identity:
                    details = subprocess.run(["codesign", "-d", "--verbose=4", str(bundle)],
                                             text=True, capture_output=True)
                    blob = details.stdout + details.stderr
                    if f"Authority={expect_identity}" not in blob:
                        failures.append(f"{label}: {bundle.name} ({bundle.parent.name}) is not signed by "
                                        f"'{expect_identity}'")

                if expect_bundle_prefix:
                    actual = bundle_identifier(bundle)
                    if not actual or not actual.startswith(expect_bundle_prefix + "."):
                        failures.append(f"{label}: {bundle.name} ({bundle.parent.name}) has bundle id "
                                        f"'{actual or '<none>'}', expected it to begin with "
                                        f"'{expect_bundle_prefix}.'")

        if (expect_identity or expect_bundle_prefix) and bundles_checked == 0:
            failures.append("no Release frameworks or bundles found inside any package")

        if expect_package_prefix or expect_author:
            print(f"  checked {manifests_checked} package manifest(s) across {len(archives)} archive(s)")
        if expect_identity or expect_bundle_prefix:
            # Say which of the two was actually checked. Without -c there is no identity to compare against,
            # so the pass reads bundle identifiers only, and calling that a signature check would overstate it.
            what = "signature and bundle identifier" if expect_identity else "bundle identifier"
            print(f"  checked {bundles_checked} Release library {what}(s)")
    finally:
        shutil.rmtree(extracted, ignore_errors=True)

    if failures:
        print("\nVerification failed:")
        for failure in failures:
            print(f"  - {failure}")
        return False

    print("  all checks passed")
    return True


def main():
    parser = argparse.ArgumentParser(description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("-p", "--plugins", nargs="*", default=["all"],
                        help=f"Plug-ins to release. Default 'all'. Choices: {', '.join(ALL_PLUGINS)}")
    parser.add_argument("-m", "--platforms", nargs="*", default=["all"],
                        help="Platforms passed through to build.py. Default 'all'.")
    parser.add_argument("-c", "--codesign-identity", default="",
                        help="Signing identity hash, as 'security find-identity -v -p codesigning' reports it.")
    parser.add_argument("-o", "--output-path", default="Build",
                        help="Where the packaged .tgz files are collected. Default 'Build'.")
    parser.add_argument("--keychain-path",
                        help=f"Keychain to unlock before building. Its password is read from {KEYCHAIN_PASSWORD_VARIABLE}.")
    parser.add_argument("--publisher", metavar="PATH",
                        help=f"Publisher identity file. Default {upi_publisher.DEFAULT_PATH.name} at the repository "
                             "root, when it exists. Every --author/--*-prefix flag below overrides a field in it.")
    parser.add_argument("--no-rebrand", action="store_true",
                        help="Ignore the identity file and build under Apple's own identity. Use this to reproduce "
                             "an upstream result; the output is not redistributable.")
    parser.add_argument("--package-prefix",
                        help="Rebrand: reverse-DNS package namespace you control, e.g. com.example.unityplugin.")
    parser.add_argument("--author", help="Rebrand: publisher name recorded in every package.json.")
    parser.add_argument("--author-email", help="Rebrand: support address recorded in every package.json.")
    parser.add_argument("--author-url", help="Rebrand: publisher URL recorded in every package.json.")
    parser.add_argument("--display-prefix", help="Rebrand: replaces the 'Apple.' displayName prefix.")
    parser.add_argument("--bundle-prefix",
                        help="Native bundle identifier prefix. Applied as a build setting, so it needs no file edit. "
                             "Defaults to --package-prefix when rebranding.")
    parser.add_argument("--in-place", action="store_true",
                        help="Build in the working tree instead of a throwaway snapshot. A rebrand will modify files.")
    args = parser.parse_args()

    plugins = ALL_PLUGINS if "all" in args.plugins else args.plugins
    for plugin in plugins:
        if plugin not in ALL_PLUGINS:
            sys.exit(f"error: unknown plug-in '{plugin}'. Choices: {', '.join(ALL_PLUGINS)}")

    identity_flags = {"--package-prefix": args.package_prefix, "--author": args.author,
                      "--author-email": args.author_email, "--author-url": args.author_url,
                      "--display-prefix": args.display_prefix, "--bundle-prefix": args.bundle_prefix,
                      "--publisher": args.publisher}
    if args.no_rebrand:
        # Silently ignoring these would produce an Apple-identity build from a command line that asks for a
        # rebranded one, which is exactly the mistake worth being loud about.
        conflicting = sorted(flag for flag, value in identity_flags.items() if value)
        if conflicting:
            sys.exit(f"error: --no-rebrand cannot be combined with {', '.join(conflicting)}.")
        publisher = None
    else:
        publisher = upi_publisher.load(args.publisher, required=bool(args.publisher))

    if publisher:
        args.package_prefix = args.package_prefix or publisher.package_prefix
        args.author = args.author or publisher.author_name
        args.author_email = args.author_email or publisher.author_email
        args.author_url = args.author_url or publisher.author_url
        args.display_prefix = args.display_prefix or publisher.display_prefix
        args.bundle_prefix = args.bundle_prefix or publisher.bundle_prefix

    rebranding = bool(args.package_prefix)
    if rebranding and not args.author:
        sys.exit("error: --package-prefix requires --author.")
    if rebranding and not args.bundle_prefix:
        args.bundle_prefix = args.package_prefix

    identity_name = None
    if args.codesign_identity:
        identity_name = signing_identity_name(args.codesign_identity)
        if identity_name is None:
            sys.exit(f"error: no code signing identity on this machine matches {args.codesign_identity}.\n"
                     "       Run 'security find-identity -v -p codesigning' to list them.")

    print("Apple Unity Plug-Ins release")
    print(f"  plug-ins:       {', '.join(plugins)}")
    print(f"  platforms:      {', '.join(args.platforms)}")
    print(f"  identity:       {identity_name or 'none (unsigned)'}")
    print(f"  identity file:  {publisher.source.name if publisher else 'none (--no-rebrand)'}")
    print(f"  package prefix: {args.package_prefix or 'com.apple.unityplugin (unchanged)'}")
    print(f"  author:         {args.author or 'Apple, Inc (unchanged)'}")
    print(f"  bundle prefix:  {args.bundle_prefix or 'unchanged'}")
    print(f"  mode:           {'in place' if args.in_place else 'snapshot worktree'}")

    if args.keychain_path:
        print("\nKeychain")
        unlock_keychain(args.keychain_path)

    final_output = pathlib.Path(args.output_path)
    if not final_output.is_absolute():
        final_output = (REPO_ROOT / final_output).resolve()
    final_output.mkdir(parents=True, exist_ok=True)

    worktree = None
    try:
        if args.in_place:
            build_root = REPO_ROOT
        else:
            print("\nSnapshot")
            worktree = REPO_ROOT / ".release-worktree"
            snapshot_to_worktree(worktree)
            build_root = worktree

        if rebranding:
            print("\nRebrand")
            rebrand = [sys.executable, "scripts/python/upi_rebrand.py",
                       "--package-prefix", args.package_prefix, "--author", args.author, "--apply"]
            for flag, value in (("--author-email", args.author_email),
                                ("--author-url", args.author_url),
                                ("--display-prefix", args.display_prefix),
                                ("--bundle-prefix", args.bundle_prefix)):
                if value:
                    rebrand += [flag, value]
            run(rebrand, cwd=build_root)

        print("\nBuild and pack")
        build_output = build_root / "Build"
        build = [sys.executable, "build.py", "-p", *plugins, "-m", *args.platforms,
                 "-b", "build", "pack", "-o", "Build"]
        if args.codesign_identity:
            build += ["-c", args.codesign_identity]
        # Bundle identifiers come from the xcconfig; overriding the prefix here needs no file edit at all.
        if args.bundle_prefix:
            build += ["-X", f"UPI_BUNDLE_PREFIX={args.bundle_prefix}"]
        run(build, cwd=build_root)

        if not verify_packages(build_output, plugins, identity_name, args.bundle_prefix,
                               args.package_prefix, args.author):
            return 1

        print("\nCollecting")
        for archive in sorted(build_output.glob("*.tgz")):
            shutil.copy2(archive, final_output / archive.name)
            print(f"  {final_output / archive.name}")

    finally:
        if worktree is not None and worktree.exists():
            git("worktree", "remove", "--force", str(worktree), check=False)
            git("worktree", "prune")
            shutil.rmtree(worktree, ignore_errors=True)
            print(f"\nRemoved snapshot worktree {worktree}")

    print("\nRelease complete.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
