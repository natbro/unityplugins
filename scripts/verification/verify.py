#!/usr/bin/env python3
"""
Run the verification checks for the Apple Unity Plug-Ins.

    python3 scripts/verification/verify.py             # everything that needs no Unity license
    python3 scripts/verification/verify.py interop     # just the fast static audit
    python3 scripts/verification/verify.py --unity 6000.2.6f2

Exits non-zero if any check fails, so this is usable as a gate. See README.md in this folder for what each
check proves and, more importantly, what it does not.
"""

import argparse
import sys

import verify_common as common
import verify_compile
import verify_interop
import verify_runtime

CHECKS = {
    "interop": ("Static audit of native call guards (fast, no dependencies)", verify_interop),
    "compile": ("Compile every plug-in under each platform's defines (needs .NET SDK + Unity refs)", verify_compile),
    "runtime": ("Run guarded code with no native library present (needs .NET SDK + Unity refs)", verify_runtime),
}

ORDER = ["interop", "compile", "runtime"]


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("checks", nargs="*", choices=ORDER + [[]], default=[],
                        help="Checks to run. Defaults to all of them.")
    parser.add_argument("--unity", help="Unity version folder to use, e.g. 6000.2.6f2. Defaults to the newest "
                                        "install that has managed reference assemblies.")
    parser.add_argument("--list", action="store_true", help="List the available checks and exit.")
    args = parser.parse_args()

    if args.list:
        print("Available checks:\n")
        for name in ORDER:
            print(f"  {name:<9} {CHECKS[name][0]}")
        return 0

    selected = args.checks or ORDER
    failures = []

    for name in selected:
        argv = ["--unity", args.unity] if (args.unity and name != "interop") else []
        if CHECKS[name][1].main(argv) != 0:
            failures.append(name)

    common.heading("Summary")
    for name in selected:
        print(f"  {name:<9} {'FAIL' if name in failures else 'pass'}")

    if failures:
        print(f"\n{len(failures)} check group(s) failed: {', '.join(failures)}")
        return 1

    print(f"\nAll {len(selected)} check group(s) passed.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
