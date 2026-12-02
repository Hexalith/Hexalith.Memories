#!/usr/bin/env python3
"""Pack the release inventory for the shared CI consumer check."""

import argparse
import os
from pathlib import Path
import subprocess


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output_directory", type=Path)
    parser.add_argument("version")
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[1]
    if ".." in args.output_directory.parts:
        parser.error("output_directory must not contain parent traversal")
    output = Path(os.path.abspath(args.output_directory))
    if output.exists() or output.is_symlink():
        parser.error("output_directory must not exist; the release packer replaces its output")
    return subprocess.call(
        ["pwsh", "-NoLogo", "-NoProfile", "-File", str(root / "tools/pack-release.ps1"),
         "-Version", args.version, "-OutputDirectory", str(output), "-PackageOnly", "-PrivateConsumerValidation"],
        cwd=root,
    )


if __name__ == "__main__":
    raise SystemExit(main())
