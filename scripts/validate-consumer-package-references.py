#!/usr/bin/env python3
"""Restore, build, and run Memories consumers using the pinned Builds validator."""

import argparse
from pathlib import Path
import subprocess
import sys


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package_directory", type=Path)
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[1]
    runner = root / "references/Hexalith.Builds/Github/lib/product_validation.py"
    if not runner.is_file():
        parser.error("the paired direct Hexalith.Builds checkout with existing-feed validation is required")
    return subprocess.call(
        [sys.executable, "-I", str(runner), "--workspace", str(root),
         "--contract", "tests/tooling/release_packages/consumers/product-validation.json",
         "--existing-feed", str(args.package_directory.absolute()), "--version", "0.0.0-ci-test"],
        cwd=root,
    )


if __name__ == "__main__":
    raise SystemExit(main())
