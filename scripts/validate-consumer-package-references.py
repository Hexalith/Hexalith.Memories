#!/usr/bin/env python3
"""Restore, build, and run Memories consumers using the pinned Builds validator."""

from __future__ import annotations

import argparse
import os
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path

sys.dont_write_bytecode = True

REPO_ROOT = Path(__file__).resolve().parents[1]
TOOLS_DIR = REPO_ROOT / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from validate_built_packages import read_nuspec, validate_inventory  # noqa: E402


CONTRACT_PATH = "tests/tooling/release_packages/consumers/product-validation.json"
DEFAULT_RUNNER_RELPATH = Path("references/Hexalith.Builds/Github/lib/product_validation.py")
SEMVER_RE = re.compile(
    r"(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?\Z"
)


def resolve_feed_version(
    package_directory: Path,
    expected_version: str | None = None,
    *,
    root: Path = REPO_ROOT,
) -> tuple[Path, str]:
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
            raise ValueError(f"existing feed must not contain symlinks: {entry.name}")
        if not entry.is_file():
            raise ValueError(f"existing feed must contain only regular files: {entry.name}")
        if entry.suffix.lower() != ".nupkg":
            raise ValueError(f"existing feed contains unexpected non-.nupkg file: {entry.name}")
        nupkgs.append(entry)

    if not nupkgs:
        raise ValueError(f"no .nupkg files found in {feed}")

    packages = validate_inventory(root)
    expected_ids = {entry["id"] for entry in packages}

    actual_ids: list[str] = []
    versions: set[str] = set()
    for pkg in nupkgs:
        metadata = read_nuspec(pkg)
        pkg_id = str(metadata["id"])
        pkg_version = str(metadata["version"])
        if not pkg_id or not SEMVER_RE.fullmatch(pkg_version):
            raise ValueError(f"{pkg.name}: invalid package id or version in .nuspec")
        expected_name = f"{pkg_id}.{pkg_version}.nupkg"
        if pkg.name != expected_name:
            raise ValueError(
                f"{pkg.name}: filename does not match .nuspec identity/version {expected_name!r}"
            )
        actual_ids.append(pkg_id)
        versions.add(pkg_version)

    if len(actual_ids) != len(set(actual_ids)):
        raise ValueError(f"existing feed contains duplicate package IDs: {actual_ids}")
    if set(actual_ids) != expected_ids:
        missing = sorted(expected_ids - set(actual_ids))
        unexpected = sorted(set(actual_ids) - expected_ids)
        raise ValueError(
            f"existing feed inventory mismatch: missing={missing}, unexpected={unexpected}"
        )
    if len(versions) != 1:
        raise ValueError(f"existing feed contains mixed versions: {sorted(versions)}")

    feed_version = next(iter(versions))
    if expected_version is not None:
        if not SEMVER_RE.fullmatch(expected_version):
            raise ValueError(f"invalid expected version: {expected_version!r}")
        if expected_version != feed_version:
            raise ValueError(
                f"requested version {expected_version!r} does not match feed version {feed_version!r}"
            )

    return feed, feed_version


def run_consumer_validation(
    package_directory: Path,
    expected_version: str | None = None,
    *,
    root: Path = REPO_ROOT,
    runner_path: Path | None = None,
) -> int:
    runner = runner_path if runner_path is not None else root / DEFAULT_RUNNER_RELPATH
    if not runner.is_file():
        raise ValueError(
            "the paired direct Hexalith.Builds checkout with existing-feed validation is required"
        )
    feed, resolved_version = resolve_feed_version(
        package_directory,
        expected_version=expected_version,
        root=root,
    )
    return subprocess.call(
        [
            sys.executable,
            "-I",
            str(runner),
            "--workspace",
            str(root),
            "--contract",
            CONTRACT_PATH,
            "--existing-feed",
            str(feed),
            "--version",
            resolved_version,
        ],
        cwd=root,
    )


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package_directory", type=Path)
    parser.add_argument(
        "--version",
        default=None,
        help="Optional expected version; auto-detected from the feed when omitted.",
    )
    args = parser.parse_args(argv)
    try:
        return run_consumer_validation(
            args.package_directory,
            expected_version=args.version,
        )
    except (ValueError, OSError, zipfile.BadZipFile, ET.ParseError) as exc:
        print(f"Consumer package validation failed: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
