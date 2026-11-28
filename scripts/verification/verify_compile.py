"""
Compiles plug-in sources against Unity's reference assemblies under each platform's defines.

This exists because the plug-ins are expected to build for every Unity target, not only Apple ones, and because
that expectation is easy to break without noticing. A DllImport declaration compiles anywhere; only calling it
fails. So a change can leave a non-Apple build compiling cleanly and throwing DllNotFoundException at runtime,
and only a per-platform compile plus an assertion on the native-availability constant catches it.

Running this needs no Unity build modules and no Unity license, which matters: a machine typically has only the
Apple build targets installed, and this still checks Android, Windows, Linux and WebGL.
"""

import argparse
import pathlib
import shutil
import subprocess
import sys
import tempfile

import verify_common as common

# The define sets Unity uses for each target, plus EXPECT_NATIVE where the plug-in's native library should be
# considered present. Editor-on-Windows is the interesting case: the build target is an Apple platform, but the
# macOS bundle cannot load on a Windows editor, so availability must be false.
PLATFORMS = [
    ("iOS player",              ["UNITY_IOS"],                                              True),
    ("tvOS player",             ["UNITY_TVOS"],                                             True),
    ("visionOS player",         ["UNITY_VISIONOS"],                                         True),
    ("macOS player",            ["UNITY_STANDALONE_OSX"],                                   True),
    ("Editor on macOS / iOS",   ["UNITY_EDITOR", "UNITY_EDITOR_OSX", "UNITY_IOS"],          True),
    ("Android player",          ["UNITY_ANDROID"],                                          False),
    ("Windows player",          ["UNITY_STANDALONE_WIN"],                                   False),
    ("Linux player",            ["UNITY_STANDALONE_LINUX"],                                 False),
    ("WebGL player",            ["UNITY_WEBGL"],                                            False),
    ("Editor on Windows / iOS", ["UNITY_EDITOR", "UNITY_EDITOR_WIN", "UNITY_IOS"],          False),
]

# Which sources to compile together, and which probe asserts the native-availability constant for them.
# GameController's InputSystem folder is a separate assembly gated on a versionDefine, so it is excluded here and
# covered by the Unity check instead.
SUITES = {
    "core": {
        "title": "Apple.Core",
        "sources": [("Apple.Core", None)],
        "probe": "AppleCoreNativeAvailability.cs",
    },
    "haptics-controller": {
        "title": "Apple.CoreHaptics + Apple.GameController",
        "sources": [("Apple.CoreHaptics", None), ("Apple.GameController", "InputSystem")],
        "probe": "CoreHapticsNativeAvailability.cs",
    },
}

# Unity reference assemblies the plug-in sources need. UnityEditor.CoreModule is required for editor-define runs;
# do not also reference UnityEditor.dll, which redeclares AssetDatabase and produces CS0433.
REFERENCES = [
    "UnityEngine.CoreModule",
    "UnityEngine.ImageConversionModule",
    "UnityEngine.JSONSerializeModule",
    "UnityEngine.InputLegacyModule",
    "UnityEngine.UIModule",
    "UnityEditor.CoreModule",
    "UnityEngine",
]

# Noise from sources this repo does not own, plus warnings that say nothing about correctness here.
SUPPRESSED = ["CS0436", "CS0649", "CS0169", "CS0414", "CS1591", "CS0067"]


def write_project(work_dir, managed_dir, suite):
    compile_items = [f'    <Compile Include="{(work_dir / "probe.cs")}" />']
    for plugin, exclude in suite["sources"]:
        source = common.plugin_source(plugin)
        item = f'    <Compile Include="{source}/**/*.cs"'
        if exclude:
            item += f' Exclude="{source}/{exclude}/**/*.cs"'
        compile_items.append(item + " />")

    references = "\n".join(
        f'    <Reference Include="{name}"><HintPath>{managed_dir}/{name}.dll</HintPath></Reference>'
        for name in REFERENCES)

    project = f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <LangVersion>9.0</LangVersion>
    <NoWarn>{';'.join(SUPPRESSED)}</NoWarn>
    <AssemblyName>VerifyCompile</AssemblyName>
    <DefineConstants>$(ExtraDefines)</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
{chr(10).join(compile_items)}
  </ItemGroup>
  <ItemGroup>
{references}
  </ItemGroup>
</Project>
"""
    (work_dir / "verify.csproj").write_text(project)


def run_suite(suite_key, unity_root, results):
    suite = SUITES[suite_key]
    managed_dir = common.unity_managed_dir(unity_root)
    probe_source = common.PROBES_DIR / suite["probe"]
    if not probe_source.is_file():
        raise SystemExit(f"error: missing probe {probe_source}")

    work_dir = pathlib.Path(tempfile.mkdtemp(prefix="upi-verify-compile-"))
    try:
        shutil.copy2(probe_source, work_dir / "probe.cs")
        write_project(work_dir, managed_dir, suite)

        for label, defines, expect_native in PLATFORMS:
            all_defines = list(defines) + (["EXPECT_NATIVE"] if expect_native else [])
            proc = subprocess.run(
                ["dotnet", "build", "--nologo", f"-p:ExtraDefines={common.escape_defines(all_defines)}"],
                cwd=work_dir, capture_output=True, text=True, check=False)

            succeeded = "Build succeeded" in proc.stdout
            # CS0162 means a guard was written against a const in a way that makes the other arm unreachable,
            # which puts a warning in the Unity console at every call site.
            unreachable = len({l for l in proc.stdout.splitlines() if "warning CS0162" in l})

            detail = ""
            if not succeeded:
                errors = sorted({l.split("]")[0].strip() for l in proc.stdout.splitlines() if "error CS" in l})
                detail = errors[0][:150] if errors else "build failed"
            elif unreachable:
                succeeded = False
                detail = f"{unreachable} CS0162 unreachable-code warning(s)"

            expectation = "native available" if expect_native else "native unavailable"
            results.add(f"{suite['title']}: {label} ({expectation})", succeeded, detail)
    finally:
        shutil.rmtree(work_dir, ignore_errors=True)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--suite", choices=sorted(SUITES) + ["all"], default="all")
    parser.add_argument("--unity", help="Unity version folder to take reference assemblies from, e.g. 6000.2.6f2.")
    args = parser.parse_args(argv)

    common.require_dotnet()
    unity_root = common.find_unity(args.unity)
    if unity_root is None:
        raise SystemExit("error: no Unity installation found under /Applications/Unity/Hub/Editor.")

    common.heading(f"Compile matrix  (reference assemblies from Unity {unity_root.name})")
    results = common.Results("Platform define matrix")

    for key in (sorted(SUITES) if args.suite == "all" else [args.suite]):
        run_suite(key, unity_root, results)

    return results.report()


if __name__ == "__main__":
    sys.exit(main())
