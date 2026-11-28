"""Loads the declared publisher identity shared by release.py and upi_rebrand.py.

Both tools need the same answer to "who is publishing this build", and that answer must not live in two places.
The package name, the author name and the constants in AppleUnityPackageIdentity.cs have to agree or the Editor
silently stops associating native libraries with their package. Holding the identity in one declarative file also
keeps it out of long command lines, where a typo in one of nine invocations is invisible until a user reports that
a plug-in built with no native libraries linked.

The file is read, never written. Rebranding happens in a throwaway worktree, so nothing here is applied to the
working tree and rebasing onto apple/unityplugins stays a clean rebase.
"""

import pathlib

try:
    import tomllib
except ModuleNotFoundError as error:  # Python < 3.11
    raise SystemExit("error: reading publisher.toml needs Python 3.11 or newer (tomllib). "
                     "Pass the identity on the command line instead.") from error

REPO_ROOT = pathlib.Path(__file__).resolve().parents[2]
DEFAULT_PATH = REPO_ROOT / "publisher.toml"

# Every field the file may set. package_prefix and author_name are required; the rest are optional, and an empty
# display_prefix means "leave the Apple.* display names alone", which is not the same as "not set".
REQUIRED_FIELDS = ("package_prefix", "author_name")
OPTIONAL_FIELDS = ("bundle_prefix", "author_email", "author_url", "display_prefix")


class Identity:
    """A resolved publisher identity. Attribute names match the fields in publisher.toml."""

    def __init__(self, values, source):
        self.source = source
        for field in REQUIRED_FIELDS + OPTIONAL_FIELDS:
            setattr(self, field, values.get(field) or "")
        # bundle_prefix defaults to the package namespace, matching upi_rebrand.py's own default, and a trailing
        # dot is accepted so "net.keepsimple." and "net.keepsimple" mean the same thing.
        self.bundle_prefix = (self.bundle_prefix or self.package_prefix).rstrip(".")

    def __str__(self):
        return (f"{self.package_prefix}.*  author={self.author_name!r}  bundle={self.bundle_prefix}.*"
                f"  display={'Apple.* (unchanged)' if not self.display_prefix else self.display_prefix + '.*'}")


def load(path=None, required=False):
    """Read a publisher identity, or return None when there is no file and none was demanded.

    Missing is not an error by default: building under Apple's own identity is a legitimate thing to want, and is
    how an upstream result gets reproduced.
    """
    path = pathlib.Path(path) if path else DEFAULT_PATH
    if not path.is_file():
        if required:
            raise SystemExit(f"error: no publisher identity file at {path}.")
        return None

    try:
        values = tomllib.loads(path.read_text(encoding="utf-8"))
    except tomllib.TOMLDecodeError as error:
        raise SystemExit(f"error: {path} is not valid TOML: {error}") from error

    unknown = sorted(set(values) - set(REQUIRED_FIELDS + OPTIONAL_FIELDS))
    if unknown:
        raise SystemExit(f"error: {path} sets unknown field(s): {', '.join(unknown)}. "
                         f"Known fields: {', '.join(REQUIRED_FIELDS + OPTIONAL_FIELDS)}.")

    for field in REQUIRED_FIELDS:
        if not values.get(field):
            raise SystemExit(f"error: {path} must set {field}.")

    for field in ("package_prefix", "bundle_prefix"):
        value = values.get(field) or ""
        if value.startswith("com.apple"):
            raise SystemExit(f"error: {path} sets {field} to '{value}'. The com.apple.* namespace is not "
                             "available to third parties; use one you control.")

    return Identity(values, path)
