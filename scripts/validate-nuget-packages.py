#!/usr/bin/env python3
"""Validate a packed NuGet package feed using the canonical release topology rules."""

from __future__ import annotations

import argparse
import os
import sys
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path

sys.dont_write_bytecode = True

REPO_ROOT = Path(__file__).resolve().parents[1]
TOOLS_DIR = REPO_ROOT / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from validate_built_packages import read_nuspec, validate_inventory, validate_nupkgs  # noqa: E402


ALLOWED_OPTIONAL_FILES = frozenset({"release-artifacts.sha256"})


def validate_package_directory(
    package_directory: Path,
    expected_version: str | None = None,
    *,
    root: Path = REPO_ROOT,
) -> tuple[str, int]:
    if ".." in package_directory.parts:
        raise ValueError("package_directory must not contain parent traversal")
    feed = Path(os.path.abspath(package_directory))
    if feed.is_symlink() or any(parent.is_symlink() for parent in feed.parents):
        raise ValueError("package_directory must not be or traverse a symlink")
    if not feed.is_dir():
        raise ValueError(f"package_directory does not exist or is not a directory: {feed}")

    nupkgs: list[Path] = []
    for entry in sorted(feed.iterdir()):
        if entry.is_symlink():
            raise ValueError(f"package feed must not contain symlinks: {entry.name}")
        if not entry.is_file():
            raise ValueError(f"package feed must contain only regular files: {entry.name}")
        if entry.name in ALLOWED_OPTIONAL_FILES:
            continue
        if entry.suffix.lower() != ".nupkg":
            raise ValueError(f"package feed contains unexpected non-.nupkg file: {entry.name}")
        nupkgs.append(entry)

    if not nupkgs:
        raise ValueError(f"no .nupkg files found in {feed}")

    packages = validate_inventory(root)
    expected_ids = {entry["id"] for entry in packages}

    versions: set[str] = set()
    for pkg in nupkgs:
        metadata = read_nuspec(pkg)
        pkg_id = str(metadata["id"])
        pkg_version = str(metadata["version"])
        if not pkg_id or not pkg_version:
            raise ValueError(f"{pkg.name}: missing package id or version in .nuspec")
        expected_name = f"{pkg_id}.{pkg_version}.nupkg"
        if pkg.name != expected_name:
            raise ValueError(
                f"{pkg.name}: filename does not match .nuspec identity/version {expected_name!r}"
            )
        versions.add(pkg_version)

    if len(versions) != 1:
        raise ValueError(f"package feed contains mixed versions: {sorted(versions)}")
    feed_version = next(iter(versions))
    if expected_version is not None and feed_version != expected_version:
        raise ValueError(
            f"package feed version {feed_version!r} does not match expected {expected_version!r}"
        )

    validate_nupkgs(feed, expected_ids, feed_version)
    return feed_version, len(nupkgs)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package_directory", type=Path)
    parser.add_argument(
        "--version",
        default=None,
        help="Optional expected version; fails if the feed version disagrees.",
    )
    args = parser.parse_args(argv)
    try:
        feed_version, count = validate_package_directory(
            args.package_directory,
            expected_version=args.version,
        )
    except (ValueError, OSError, zipfile.BadZipFile, ET.ParseError) as exc:
        print(f"NuGet archive validation failed: {exc}", file=sys.stderr)
        return 1
    print(f"Validated {count} NuGet archives at version {feed_version}.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
