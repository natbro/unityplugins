"""
Runtime check: plug-in code must degrade rather than throw when the native library is absent.

The compile matrix proves the code builds for non-Apple targets and that the availability constant is right.
Neither proves the guards actually work, because a guard can be present and still be bypassed. This compiles
the real sources with a non-Apple define set into an executable and runs it, so the answer comes from behaviour
rather than from reading the code.

Runs without Unity, because the paths under test deliberately never reach a Unity API: they check availability
and return.
"""

import argparse
import pathlib
import shutil
import subprocess
import sys
import tempfile

import verify_common as common

# Each case compiles one plug-in's sources together with a probe that exercises it, under defines for a platform
# where the native library does not exist.
CASES = {
    "player-guard": {
        "title": "CoreHaptics player refuses an unusable handle",
        "probe": "PlayerGuardHarness.cs",
        "plugins": ["Apple.CoreHaptics"],
        "defines": ["UNITY_ANDROID"],
    },
}

REFERENCES = [
    "UnityEngine.CoreModule",
    "UnityEngine.ImageConversionModule",
    "UnityEngine.JSONSerializeModule",
    "UnityEngine.InputLegacyModule",
    "UnityEngine.UIModule",
    "UnityEngine",
]

SUPPRESSED = ["CS0436", "CS0649", "CS0169", "CS0414", "CS1591", "CS0067", "CS0162", "CA2200"]


def write_project(work_dir, managed_dir, case, framework):
    sources = "\n".join(
        f'    <Compile Include="{common.plugin_source(p)}/**/*.cs" />' for p in case["plugins"])
    references = "\n".join(
        f'    <Reference Include="{n}"><HintPath>{managed_dir}/{n}.dll</HintPath></Reference>' for n in REFERENCES)

    (work_dir / "probe.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>{framework}</TargetFramework>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <LangVersion>9.0</LangVersion>
    <NoWarn>{';'.join(SUPPRESSED)}</NoWarn>
    <AssemblyName>VerifyRuntime</AssemblyName>
    <DefineConstants>{';'.join(case['defines'])}</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="{work_dir / 'probe.cs'}" />
{sources}
  </ItemGroup>
  <ItemGroup>
{references}
  </ItemGroup>
</Project>
""")


def run_case(key, unity_root, framework, results):
    case = CASES[key]
    probe = common.PROBES_DIR / case["probe"]
    if not probe.is_file():
        raise SystemExit(f"error: missing probe {probe}")

    work_dir = pathlib.Path(tempfile.mkdtemp(prefix="upi-verify-runtime-"))
    try:
        shutil.copy2(probe, work_dir / "probe.cs")
        write_project(work_dir, common.unity_managed_dir(unity_root), case, framework)

        proc = subprocess.run(["dotnet", "run", "--nologo"], cwd=work_dir,
                              capture_output=True, text=True, check=False)
        output = proc.stdout + proc.stderr

        for line in proc.stdout.splitlines():
            if line.strip() and not line.startswith("/"):
                print(f"  {line.strip()}")

        if "error CS" in output:
            errors = sorted({l.split("]")[0].strip() for l in output.splitlines() if "error CS" in l})
            results.add(case["title"], False, f"did not compile: {errors[0][:120] if errors else ''}")
        else:
            results.add(case["title"], proc.returncode == 0,
                        "" if proc.returncode == 0 else f"probe reported {proc.returncode} failure(s)")
    finally:
        shutil.rmtree(work_dir, ignore_errors=True)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--case", choices=sorted(CASES) + ["all"], default="all")
    parser.add_argument("--unity", help="Unity version folder to take reference assemblies from.")
    args = parser.parse_args(argv)

    common.require_dotnet()
    unity_root = common.find_unity(args.unity)
    if unity_root is None:
        raise SystemExit("error: no Unity installation found under /Applications/Unity/Hub/Editor.")

    # Has to match an installed runtime, since unlike the compile checks this actually executes.
    framework = common.newest_installed_runtime()

    common.heading(f"Runtime guards  (Unity {unity_root.name} reference assemblies, {framework})")
    results = common.Results("Behaviour without a native library")

    for key in (sorted(CASES) if args.case == "all" else [args.case]):
        run_case(key, unity_root, framework, results)

    return results.report()


if __name__ == "__main__":
    sys.exit(main())
