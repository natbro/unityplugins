"""Shared plumbing for the verification checks: locating Unity, locating plug-in sources, and reporting results."""

import os
import pathlib
import re
import shutil
import subprocess
import sys

REPO_ROOT = pathlib.Path(__file__).resolve().parents[2]
PLUGINS_ROOT = REPO_ROOT / "plug-ins"
PROBES_DIR = pathlib.Path(__file__).resolve().parent / "probes"

# Where each plug-in keeps the C# that ships in its package. Paths differ because not every plug-in puts its
# package.json in the same place; see the note in upi_unity_native_plugin_manager.GeneratePlugInPackages.
PLUGIN_SOURCES = {
    "Apple.Core": "Apple.Core/Apple.Core_Unity/Assets/Apple.Core/Runtime",
    "Apple.CoreHaptics": "Apple.CoreHaptics/Apple.CoreHaptics_Unity/Assets/Apple.CoreHaptics/Source",
    "Apple.GameController": "Apple.GameController/Apple.GameController_Unity/Assets/Apple.GameController/Source",
    "Apple.GameKit": "Apple.GameKit/Apple.GameKit_Unity/Assets/Apple.GameKit/Source",
    "Apple.Accessibility": "Apple.Accessibility/Apple.Accessibility_Unity/Assets/Apple.Accessibility",
    "Apple.PHASE": "Apple.PHASE/Apple.PHASE_Unity/Assets/Runtime",
}


def plugin_source(name):
    """Absolute path to a plug-in's runtime C# sources."""
    if name not in PLUGIN_SOURCES:
        raise KeyError(f"unknown plug-in {name!r}; known: {', '.join(sorted(PLUGIN_SOURCES))}")
    return PLUGINS_ROOT / PLUGIN_SOURCES[name]


# --------------------------------------------------------------------------------------------------------------------
# Unity discovery
# --------------------------------------------------------------------------------------------------------------------

UNITY_HUB_EDITORS = pathlib.Path("/Applications/Unity/Hub/Editor")


def _version_key(name):
    """Sorts Unity version folder names newest-last, so 6000.2.6f2 beats 2022.3.62f2."""
    return [int(part) for part in re.findall(r"\d+", name)] or [0]


def find_unity_installs():
    """Every Unity install the Hub knows about, oldest first."""
    if not UNITY_HUB_EDITORS.is_dir():
        return []
    installs = [p for p in UNITY_HUB_EDITORS.iterdir() if (p / "Unity.app").is_dir()]
    return sorted(installs, key=lambda p: _version_key(p.name))


def has_reference_assemblies(install):
    """
    Whether an install can actually be compiled against.

    Being present in the Hub folder is not enough: an interrupted install, or one whose layout this does not
    recognize, yields a reference path that does not exist. That fails every source file with CS0246 rather
    than saying the references are missing, which is a confusing way to find out.
    """
    return unity_managed_dir(install) is not None


def find_unity(preferred=None, require_references=True):
    """
    Pick a Unity install. Honors an explicit version, then UNITY_VERSION, then the newest usable one.

    Returns the version folder, not the executable, because callers need both the binary and the managed
    reference assemblies beside it.
    """
    installs = find_unity_installs()
    if not installs:
        return None

    wanted = preferred or os.environ.get("UNITY_VERSION")
    if wanted:
        for install in installs:
            if install.name == wanted:
                if require_references and not has_reference_assemblies(install):
                    raise SystemExit(
                        f"error: no managed reference assemblies found for Unity {wanted}. Looked for "
                        f"UnityEngine.CoreModule.dll under: {', '.join(MANAGED_DIR_CANDIDATES)}. The install may "
                        "be incomplete, or this Unity version may use a layout this script does not know about.")
                return install
        raise SystemExit(
            f"error: Unity {wanted} is not installed. Available: {', '.join(i.name for i in installs)}")

    usable = [i for i in installs if has_reference_assemblies(i)] if require_references else installs
    if not usable:
        raise SystemExit(
            "error: no Unity install has managed reference assemblies. Checked: "
            + ", ".join(i.name for i in installs))

    return usable[-1]


# Where Unity keeps the managed reference assemblies the compile checks build against instead of running Unity.
# Unity 6000.3 moved them; both layouts are in use depending on the installed version.
MANAGED_DIR_CANDIDATES = [
    "Unity.app/Contents/Managed/UnityEngine",                      # through Unity 6000.2
    "Unity.app/Contents/Resources/Scripting/Managed/UnityEngine",  # Unity 6000.3 and later
]


def unity_managed_dir(unity_root):
    """
    The managed reference assemblies for an install, or None if no known layout matches.

    Returning None rather than a guess is deliberate: a path that does not exist produces CS0246 on every
    source file, which reads like the plug-in is broken rather than like the references are missing.
    """
    for candidate in MANAGED_DIR_CANDIDATES:
        directory = unity_root / candidate
        if (directory / "UnityEngine.CoreModule.dll").is_file():
            return directory
    return None


def unity_executable(unity_root):
    return unity_root / "Unity.app/Contents/MacOS/Unity"


# --------------------------------------------------------------------------------------------------------------------
# dotnet
# --------------------------------------------------------------------------------------------------------------------

def require_dotnet():
    if shutil.which("dotnet") is None:
        raise SystemExit("error: the .NET SDK is required. Install it from https://dotnet.microsoft.com/download")


def newest_installed_runtime():
    """
    The newest Microsoft.NETCore.App available, as a TargetFramework moniker.

    The runtime check has to execute code, so it must target a framework that is actually installed rather than
    whatever this file was written against.
    """
    result = subprocess.run(["dotnet", "--list-runtimes"], capture_output=True, text=True, check=False)
    versions = []
    for line in result.stdout.splitlines():
        match = re.match(r"Microsoft\.NETCore\.App (\d+)\.(\d+)\.", line)
        if match:
            versions.append((int(match.group(1)), int(match.group(2))))
    if not versions:
        raise SystemExit("error: no Microsoft.NETCore.App runtime found; install the .NET runtime.")
    major, minor = max(versions)
    return f"net{major}.{minor}"


def escape_defines(defines):
    """
    MSBuild property values treat ';' as a list separator, so a define set passed on the command line has to
    escape it or only the first define survives.
    """
    return "%3B".join(defines)


# --------------------------------------------------------------------------------------------------------------------
# Reporting
# --------------------------------------------------------------------------------------------------------------------

class Results:
    """Collects pass/fail rows and renders them as an aligned table."""

    def __init__(self, title):
        self.title = title
        self.rows = []

    def add(self, name, passed, detail=""):
        self.rows.append((name, passed, detail))
        return passed

    @property
    def failed(self):
        return [row for row in self.rows if not row[1]]

    def report(self):
        print(f"\n{self.title}")
        print("-" * max(len(self.title), 60))
        width = max((len(r[0]) for r in self.rows), default=10)
        for name, passed, detail in self.rows:
            status = "PASS" if passed else "FAIL"
            print(f"  {name:<{width}}  {status}" + (f"  {detail}" if detail else ""))
        if self.failed:
            print(f"\n  {len(self.failed)} of {len(self.rows)} checks failed.")
        else:
            print(f"\n  All {len(self.rows)} checks passed.")
        return 0 if not self.failed else 1


def heading(text):
    print(f"\n{'=' * 78}\n{text}\n{'=' * 78}")
