#!/usr/bin/env python3
"""Rewrite the package identity of the Apple Unity Plug-Ins for redistribution under another publisher.

Republishing these plug-ins requires renaming them. The Unity Asset Store locks a package namespace to a verified
publisher, and the `com.apple.*` namespace is not available to third parties. Apache 2.0 grants the right to
redistribute, including in compiled form, but section 6 grants no trademark rights, so the Apple name must not be used
to identify a third-party product.

Renaming by hand is error-prone because several strings must agree or native library discovery fails silently, leaving
a build that produces an Xcode project with no plug-in libraries linked:

  package.json `name`         <-> AppleUnityPackageIdentity.PackageNamePrefix
  package.json `author.name`  <-> AppleUnityPackageIdentity.PackageAuthorName
  package.json `displayName`  <-> each AppleBuildStep's DisplayName override
                              <-> AppleUnityPackage.ApplePackageDisplayNamePrefix
  package.json `dependencies` keys and each development project's Packages/manifest.json

It also rewrites the package prefix where C# names it in a string or a doc comment -- the test builders' console
output and AppleUnityPackage's parameter documentation -- so a redistributed package does not ship documentation
and log lines naming a publisher it did not come from. CHANGELOG files are deliberately left alone: they are a
historical record of what Apple released, and rewriting history to claim it is not what section 4(b) asks for.

It also rewrites PRODUCT_BUNDLE_IDENTIFIER in every native Xcode project. Those identifiers are not part of the
discovery chain above -- nothing reads them back -- but they are compiled into the framework you sign and ship, so a
redistributed binary would otherwise carry Apple's name in its CFBundleIdentifier while being signed by your team.

This script rewrites all of them together. It prints a plan and changes nothing unless --apply is passed.

What this script does NOT do, and you still must:
  - satisfy Apache 2.0 section 4(b) by marking the files you changed as changed (see NOTICE and Documentation/Redistribution.md);
  - keep every existing copyright header in place, per section 4(c);
  - remove Apple branding from store artwork and listing copy.

Identity comes from publisher.toml at the repository root, so the usual invocation carries no identity at all:

    python3 scripts/python/upi_rebrand.py                 # plan, using publisher.toml
    python3 scripts/python/upi_rebrand.py --apply         # write it

Any field can be overridden for a one-off build, and with no identity file the two core fields are required:

    python3 scripts/python/upi_rebrand.py --package-prefix com.example.unityplugin --author "Example Co" \
        --author-email support@example.com --author-url https://example.com --display-prefix Example --apply
"""

import argparse
import json
import re
import sys
from pathlib import Path

import upi_publisher

REPO_ROOT = Path(__file__).resolve().parents[2]
PLUGINS_ROOT = REPO_ROOT / "plug-ins"

CURRENT_PACKAGE_PREFIX = "com.apple.unityplugin"
CURRENT_AUTHOR_NAME = "Apple, Inc"
CURRENT_DISPLAY_PREFIX = "Apple."

# Bundle identifiers are inconsistent upstream: most native targets sit under com.apple-plugins, but
# Apple.SpatialController uses a bare com.apple. Longest prefix first so com.apple- wins over com.apple.
CURRENT_BUNDLE_PREFIXES = ("com.apple-plugins.", "com.apple.")

# pbxproj leaves a value bare only when it is entirely [A-Za-z0-9_.$/]; anything else, a hyphen above all, needs quotes.
PBXPROJ_BARE_VALUE = re.compile(r"\A[A-Za-z0-9_.$/]+\Z")

IDENTITY_FILE = PLUGINS_ROOT / "Apple.Core/Apple.Core_Unity/Assets/Apple.Core/Editor/AppleUnityPackageIdentity.cs"
UNITY_PACKAGE_FILE = PLUGINS_ROOT / "Apple.Core/Apple.Core_Unity/Assets/Apple.Core/Editor/AppleUnityPackage.cs"


class Edit:
    """A single pending file change, rendered for review before anything is written."""

    def __init__(self, path, new_text, notes):
        self.path = path
        self.new_text = new_text
        self.notes = notes


def find_package_json_files():
    """Every shipped package manifest: the package.json at each plug-in's packed root."""
    results = []
    for path in sorted(PLUGINS_ROOT.glob("*/*_Unity/**/package.json")):
        if "PackageCache" in path.parts or "Library" in path.parts:
            continue
        results.append(path)
    return results


def find_project_manifests():
    return sorted(PLUGINS_ROOT.glob("*/*_Unity/Packages/manifest.json"))


def find_xcode_projects():
    """Every native Xcode project. Build output under Native/build is ignored; it is regenerated, not shipped."""
    results = []
    for path in sorted(PLUGINS_ROOT.glob("*/Native/*.xcodeproj/project.pbxproj")):
        if "build" in path.parts:
            continue
        results.append(path)
    return results


def rename_package(name, args):
    if not name.startswith(CURRENT_PACKAGE_PREFIX):
        return name
    return args.package_prefix + name[len(CURRENT_PACKAGE_PREFIX):]


def rename_display(display, args):
    if not args.display_prefix or not display.startswith(CURRENT_DISPLAY_PREFIX):
        return display
    return args.display_prefix + "." + display[len(CURRENT_DISPLAY_PREFIX):]


def rename_bundle_id(value, args):
    """Swap an Apple bundle prefix for the publisher's, keeping the product half so targets stay recognisable."""
    for prefix in CURRENT_BUNDLE_PREFIXES:
        if value.startswith(prefix):
            return args.bundle_prefix + "." + value[len(prefix):]
    return value


def plan_xcode_project(path, args):
    """Rewrite any PRODUCT_BUNDLE_IDENTIFIER still written literally into a project.

    Plug-ins that compose the identifier in their xcconfig are handled by plan_bundle_xcconfig and have nothing here to
    match. This covers the ones that do not, so a plug-in contributed without an xcconfig still gets renamed.

    Matching on the setting rather than on the string matters: a pbxproj is full of Apple-owned identifiers that must
    not move, productType = "com.apple.product-type.framework" among them, and a blind substitution corrupts the project.
    """
    original = path.read_text(encoding="utf-8")
    notes = []

    def substitute(match):
        lead, raw, tail = match.group(1), match.group(2), match.group(3)
        value = raw[1:-1] if raw.startswith('"') else raw
        renamed = rename_bundle_id(value, args)
        if renamed == value:
            return match.group(0)
        notes.append(f"bundle id: {value} -> {renamed}")
        quoted = renamed if PBXPROJ_BARE_VALUE.match(renamed) else '"' + renamed + '"'
        return lead + quoted + tail

    updated = re.sub(
        r'(PRODUCT_BUNDLE_IDENTIFIER\s*=\s*)("[^"\n]*"|[^;\s]+)(\s*;)',
        substitute,
        original,
    )

    if not notes:
        return None

    return Edit(path, updated, notes)


def find_bundle_xcconfigs():
    """Plug-in xcconfigs that define UPI_BUNDLE_PREFIX."""
    results = []
    for path in sorted(PLUGINS_ROOT.glob("*/Native/*.xcconfig")):
        if "UPI_BUNDLE_PREFIX" in path.read_text(encoding="utf-8"):
            results.append(path)
    return results


def plan_bundle_xcconfig(path, args):
    """Retarget a plug-in's bundle identifier prefix.

    Where a plug-in composes PRODUCT_BUNDLE_IDENTIFIER from UPI_BUNDLE_PREFIX, this one setting is the whole rename,
    and the per-target identifiers do not exist to be rewritten. CI that would rather not edit files at all can skip
    this and pass the same setting to the build instead:

        build.py -X UPI_BUNDLE_PREFIX=com.example ...
    """
    original = path.read_text(encoding="utf-8")
    notes = []

    def substitute(match):
        current = match.group(2).strip()
        if current == args.bundle_prefix:
            return match.group(0)
        notes.append(f"UPI_BUNDLE_PREFIX: {current} -> {args.bundle_prefix}")
        return match.group(1) + args.bundle_prefix

    updated = re.sub(r'(?m)^(UPI_BUNDLE_PREFIX\s*=\s*)(.*)$', substitute, original)

    if not notes:
        return None

    return Edit(path, updated, notes)


def plan_package_json(path, args):
    original = path.read_text(encoding="utf-8")
    data = json.loads(original)
    notes = []

    new_name = rename_package(data.get("name", ""), args)
    if new_name != data.get("name"):
        notes.append(f"name: {data['name']} -> {new_name}")
        data["name"] = new_name

    new_display = rename_display(data.get("displayName", ""), args)
    if new_display != data.get("displayName"):
        notes.append(f"displayName: {data['displayName']} -> {new_display}")
        data["displayName"] = new_display

    author = data.get("author")
    if isinstance(author, dict):
        if author.get("name") != args.author:
            notes.append(f"author.name: {author.get('name')} -> {args.author}")
            author["name"] = args.author
        if args.author_email and author.get("email") != args.author_email:
            notes.append(f"author.email: {author.get('email')} -> {args.author_email}")
            author["email"] = args.author_email
        if args.author_url and author.get("url") != args.author_url:
            notes.append(f"author.url: {author.get('url')} -> {args.author_url}")
            author["url"] = args.author_url

    dependencies = data.get("dependencies")
    if isinstance(dependencies, dict):
        renamed = {}
        for key, value in dependencies.items():
            new_key = rename_package(key, args)
            if new_key != key:
                notes.append(f"dependency: {key} -> {new_key}")
            renamed[new_key] = value
        data["dependencies"] = renamed

    if not notes:
        return None

    return Edit(path, json.dumps(data, indent=4) + "\n", notes)


def plan_project_manifest(path, args):
    """Development projects refer to sibling plug-ins by package name, so those keys move too."""
    original = path.read_text(encoding="utf-8")
    if CURRENT_PACKAGE_PREFIX not in original:
        return None

    data = json.loads(original)
    notes = []

    dependencies = data.get("dependencies")
    if isinstance(dependencies, dict):
        renamed = {}
        for key, value in dependencies.items():
            new_key = rename_package(key, args)
            if new_key != key:
                notes.append(f"dependency: {key} -> {new_key}")
            renamed[new_key] = value
        data["dependencies"] = renamed

    testables = data.get("testables")
    if isinstance(testables, list):
        new_testables = [rename_package(entry, args) for entry in testables]
        if new_testables != testables:
            notes.append(f"testables: {testables} -> {new_testables}")
        data["testables"] = new_testables

    if not notes:
        return None

    return Edit(path, json.dumps(data, indent=2) + "\n", notes)


def plan_identity_file(args):
    if not IDENTITY_FILE.exists():
        sys.exit(f"error: cannot find {IDENTITY_FILE}. Run this from a checkout that includes AppleUnityPackageIdentity.cs.")

    original = IDENTITY_FILE.read_text(encoding="utf-8")
    updated = re.sub(
        r'(PackageNamePrefix\s*=\s*")[^"]*(")',
        lambda m: m.group(1) + args.package_prefix + m.group(2),
        original,
    )
    updated = re.sub(
        r'(PackageAuthorName\s*=\s*")[^"]*(")',
        lambda m: m.group(1) + args.author + m.group(2),
        updated,
    )

    if updated == original:
        return None

    return Edit(IDENTITY_FILE, updated, [
        f"PackageNamePrefix -> {args.package_prefix}",
        f"PackageAuthorName -> {args.author}",
    ])


def find_source_references():
    """C# that names the package prefix in a string or a doc comment, rather than in the identity constants.

    None of these are read by anything, so a stale one cannot break a build. They are still worth rewriting: the
    doc comments on AppleUnityPackage tell a reader what a package name should look like, and the test builders
    prefix their console output with it, so a redistributed package otherwise ships documentation and log lines
    naming a publisher it did not come from.

    The identity file is excluded because plan_identity_file rewrites it precisely, by setting name; a blind
    textual pass over the same file would collide with that.
    """
    results = []
    for path in sorted(PLUGINS_ROOT.glob("*/*_Unity/**/*.cs")):
        if "PackageCache" in path.parts or "Library" in path.parts or path == IDENTITY_FILE:
            continue
        if CURRENT_PACKAGE_PREFIX in path.read_text(encoding="utf-8"):
            results.append(path)
    return results


def plan_source_reference(path, args):
    original = path.read_text(encoding="utf-8")
    updated = original.replace(CURRENT_PACKAGE_PREFIX, args.package_prefix)
    if updated == original:
        return None

    count = original.count(CURRENT_PACKAGE_PREFIX)
    return Edit(path, updated, [
        f"{count} reference(s): {CURRENT_PACKAGE_PREFIX} -> {args.package_prefix}",
    ])


def plan_display_name_sites(args):
    """Build step DisplayName overrides and the display-name prefix must move with package.json displayName."""
    if not args.display_prefix:
        return []

    edits = []
    pattern = re.compile(r'(DisplayName\s*=>\s*")' + re.escape(CURRENT_DISPLAY_PREFIX) + r'([^"]*)(")')

    for path in sorted(PLUGINS_ROOT.glob("*/*_Unity/**/*BuildStep.cs")):
        if "PackageCache" in path.parts:
            continue
        original = path.read_text(encoding="utf-8")
        updated = pattern.sub(lambda m: m.group(1) + args.display_prefix + "." + m.group(2) + m.group(3), original)
        if updated != original:
            names = [m.group(2) for m in pattern.finditer(original)]
            edits.append(Edit(path, updated, [f"DisplayName: {CURRENT_DISPLAY_PREFIX}{n} -> {args.display_prefix}.{n}" for n in names]))

    if UNITY_PACKAGE_FILE.exists():
        original = UNITY_PACKAGE_FILE.read_text(encoding="utf-8")
        updated = re.sub(
            r'(ApplePackageDisplayNamePrefix\s*=>\s*")[^"]*(")',
            lambda m: m.group(1) + args.display_prefix + "." + m.group(2),
            original,
        )
        if updated != original:
            edits.append(Edit(UNITY_PACKAGE_FILE, updated, [f"ApplePackageDisplayNamePrefix -> {args.display_prefix}."]))

    return edits


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--publisher", metavar="PATH",
                        help=f"Identity file to read defaults from. Default {upi_publisher.DEFAULT_PATH.name} at the "
                             "repository root, when it exists. Every field below overrides it.")
    parser.add_argument("--package-prefix",
                        help='Reverse-DNS package namespace you control, e.g. "com.example.unityplugin".')
    parser.add_argument("--author",
                        help='Publisher name recorded in every package.json, e.g. "Example Co".')
    parser.add_argument("--author-email", help="Support address recorded in every package.json.")
    parser.add_argument("--author-url", help="Publisher URL recorded in every package.json.")
    parser.add_argument("--bundle-prefix",
                        help="Reverse-DNS prefix for native framework bundle identifiers, e.g. \"com.example\" yields "
                             "com.example.AppleCoreNative-iOS. Defaults to --package-prefix. Worth setting separately "
                             "when your UPM namespace is deeper than where you want bundle identifiers to live.")
    parser.add_argument("--display-prefix",
                        help='Replace the "Apple." displayName prefix, e.g. "Example" yields "Example.GameController". '
                             'Also rewrites every AppleBuildStep DisplayName and the display-name prefix constant, which '
                             'must agree or native libraries stop being associated with their package.')
    parser.add_argument("--apply", action="store_true", help="Write the changes. Without this the plan is printed only.")
    args = parser.parse_args()

    # The identity file supplies defaults; anything passed explicitly outranks it. Requiring the flags only when
    # there is no file lets a checkout carry its publisher identity without putting it in every command line.
    identity = upi_publisher.load(args.publisher, required=bool(args.publisher))
    if identity:
        if not args.package_prefix:
            args.package_prefix = identity.package_prefix
        if not args.author:
            args.author = identity.author_name
        if not args.author_email:
            args.author_email = identity.author_email
        if not args.author_url:
            args.author_url = identity.author_url
        if not args.bundle_prefix:
            args.bundle_prefix = identity.bundle_prefix
        if not args.display_prefix:
            args.display_prefix = identity.display_prefix
        print(f"Defaults from {identity.source.name}; command-line flags override individual fields.")

    if not args.package_prefix or not args.author:
        sys.exit("error: --package-prefix and --author are required when there is no publisher identity file. "
                 f"Expected one at {upi_publisher.DEFAULT_PATH}.")

    if args.package_prefix.startswith("com.apple"):
        sys.exit("error: --package-prefix must be a namespace you control; com.apple.* is not available to third parties.")

    if not args.bundle_prefix:
        args.bundle_prefix = args.package_prefix
    args.bundle_prefix = args.bundle_prefix.rstrip(".")
    if args.bundle_prefix.startswith("com.apple"):
        sys.exit("error: --bundle-prefix must be a namespace you control; com.apple.* is not available to third parties.")

    # Report the merged result, not the file's contents. Overriding only --author leaves the file's contact
    # details in place, which is correct per-field behaviour but worth seeing stated before it is written.
    print(f"Applying identity: {args.package_prefix}.*  author={args.author!r}  bundle={args.bundle_prefix}.*\n"
          f"                   email={args.author_email or '(unchanged)'}  "
          f"url={args.author_url or '(unchanged)'}  "
          f"display={'Apple.* (unchanged)' if not args.display_prefix else args.display_prefix + '.*'}")

    edits = []
    for path in find_package_json_files():
        edit = plan_package_json(path, args)
        if edit:
            edits.append(edit)
    for path in find_project_manifests():
        edit = plan_project_manifest(path, args)
        if edit:
            edits.append(edit)
    identity_edit = plan_identity_file(args)
    if identity_edit:
        edits.append(identity_edit)
    for path in find_source_references():
        edit = plan_source_reference(path, args)
        if edit:
            edits.append(edit)
    edits.extend(plan_display_name_sites(args))
    for path in find_bundle_xcconfigs():
        edit = plan_bundle_xcconfig(path, args)
        if edit:
            edits.append(edit)
    for path in find_xcode_projects():
        edit = plan_xcode_project(path, args)
        if edit:
            edits.append(edit)

    if not edits:
        print("Nothing to change; the tree already carries this identity.")
        return 0

    for edit in edits:
        print(f"\n{edit.path.relative_to(REPO_ROOT)}")
        for note in edit.notes:
            print(f"    {note}")

    print(f"\n{len(edits)} file(s) affected.")

    if not args.apply:
        print("\nDry run. Re-run with --apply to write these changes.")
        return 0

    for edit in edits:
        edit.path.write_text(edit.new_text, encoding="utf-8")

    print("\nApplied. Remaining manual steps:")
    print("  1. Mark changed files as changed, per Apache 2.0 section 4(b). See Documentation/Redistribution.md.")
    print("  2. Rebuild and confirm the Editor logs your packages under the new names with their native libraries found.")
    print("  3. Remove Apple branding from store artwork and listing copy; describe compatibility, do not imply endorsement.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
