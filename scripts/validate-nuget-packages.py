#!/usr/bin/env python3
"""Validate the shared CI archives with the canonical release topology check."""

import argparse
from pathlib import Path
import subprocess


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package_directory", type=Path)
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[1]
    return subprocess.call(
        ["pwsh", "-NoLogo", "-NoProfile", "-File", str(root / "tools/validate-release-packages.ps1"),
         "-PackageDirectory", str(args.package_directory.absolute()), "-Version", "0.0.0-ci-test",
         "-PrivateConsumerValidation"],
        cwd=root,
    )


if __name__ == "__main__":
    raise SystemExit(main())
