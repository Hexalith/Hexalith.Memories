#!/usr/bin/env python3
"""Validate release package inventory and pack built Release outputs without rebuilding."""

from __future__ import annotations

import json
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path


CI_TEST_VERSION = "0.0.0-ci-test"
REPO_ROOT = Path(__file__).resolve().parent.parent
INVENTORY_PATH = REPO_ROOT / "tools" / "release-packages.json"


def _local(tag: str) -> str:
    return tag.rsplit("}", 1)[-1]


def _single_unconditional_property(project_path: Path, name: str) -> str | None:
    root = ET.parse(project_path).getroot()
    matches: list[tuple[ET.Element, ET.Element]] = []
    for group in root:
        if _local(group.tag) != "PropertyGroup":
            continue
        for child in group:
            if _local(child.tag) == name:
                matches.append((group, child))
    if not matches:
        return None
    if len(matches) > 1:
        raise ValueError(f"{project_path}: declares <{name}> multiple times")
    group, child = matches[0]
    if group.attrib.get("Condition") is not None or child.attrib.get("Condition") is not None:
        raise ValueError(f"{project_path}: declares conditional <{name}>")
    return (child.text or "").strip()


def _first_property(project_path: Path, name: str) -> str | None:
    root = ET.parse(project_path).getroot()
    for group in root:
        if _local(group.tag) != "PropertyGroup":
            continue
        for child in group:
            if _local(child.tag) == name:
                value = (child.text or "").strip()
                if value:
                    return value
    return None


def _validate_inventory() -> list[dict[str, str]]:
    data = json.loads(INVENTORY_PATH.read_text(encoding="utf-8"))
    packages = data.get("packages")
    non_packable = data.get("nonPackableProjects")
    if not isinstance(packages, list) or not packages or not isinstance(non_packable, list):
        raise ValueError("tools/release-packages.json must declare packages and nonPackableProjects")

    expected_packable = {entry["project"] for entry in packages}
    expected_non_packable = set(non_packable)
    if expected_packable & expected_non_packable:
        raise ValueError("project listed as both packable and nonPackable")

    actual_src = sorted(
        path.relative_to(REPO_ROOT).as_posix()
        for path in (REPO_ROOT / "src").rglob("*.csproj")
    )
    declared_src = sorted(expected_packable | expected_non_packable)
    if actual_src != declared_src:
        missing = sorted(set(actual_src) - set(declared_src))
        extra = sorted(set(declared_src) - set(actual_src))
        raise ValueError(f"src project inventory mismatch: undeclared={missing}, extra={extra}")

    for entry in packages:
        rel = entry["project"]
        proj = REPO_ROOT / rel
        is_packable = _single_unconditional_property(proj, "IsPackable")
        if is_packable is not None and is_packable.lower() != "true":
            raise ValueError(f"{rel}: declared packable but <IsPackable> is {is_packable!r}")
        package_id = _first_property(proj, "PackageId") or proj.stem
        if package_id != entry["id"]:
            raise ValueError(f"{rel}: PackageId {package_id!r} != declared {entry['id']!r}")

    for rel in non_packable:
        proj = REPO_ROOT / rel
        is_packable = _single_unconditional_property(proj, "IsPackable")
        if is_packable is None or is_packable.lower() != "false":
            raise ValueError(f"{rel}: nonPackable project must declare unconditional <IsPackable>false</IsPackable>")

    return packages


def _read_nuspec(package_path: Path) -> dict[str, object]:
    with zipfile.ZipFile(package_path) as archive:
        nuspecs = [name for name in archive.namelist() if name.endswith(".nuspec") and "/" not in name]
        if len(nuspecs) != 1:
            raise ValueError(f"{package_path.name}: expected one root .nuspec, found {nuspecs}")
        root = ET.fromstring(archive.read(nuspecs[0]))
    meta = next((child for child in root if _local(child.tag) == "metadata"), None)
    if meta is None:
        raise ValueError(f"{package_path.name}: missing <metadata>")

    def text(tag: str) -> str:
        node = next((child for child in meta if _local(child.tag) == tag), None)
        return (node.text or "").strip() if node is not None else ""

    repo = next((child for child in meta if _local(child.tag) == "repository"), None)
    repo_url = (repo.attrib.get("url") or "").strip() if repo is not None else ""
    deps: list[tuple[str, str]] = []
    deps_node = next((child for child in meta if _local(child.tag) == "dependencies"), None)
    if deps_node is not None:
        for elem in deps_node.iter():
            if _local(elem.tag) == "dependency":
                deps.append((elem.attrib.get("id", ""), elem.attrib.get("version", "")))

    return {
        "id": text("id"),
        "version": text("version"),
        "description": text("description"),
        "authors": text("authors"),
        "license": text("license"),
        "projectUrl": text("projectUrl"),
        "repositoryUrl": repo_url,
        "tags": text("tags"),
        "readme": text("readme"),
        "dependencies": deps,
    }


def _validate_nupkgs(package_dir: Path, expected_ids: set[str], version: str) -> None:
    nupkgs = sorted(
        path for path in package_dir.iterdir()
        if path.is_file() and not path.is_symlink() and path.suffix.lower() == ".nupkg"
    )
    if not nupkgs:
        raise ValueError(f"no .nupkg files generated in {package_dir}")

    items = [_read_nuspec(pkg) for pkg in nupkgs]
    actual_ids = [str(item["id"]) for item in items]
    if len(actual_ids) != len(set(actual_ids)):
        raise ValueError(f"duplicate generated package IDs: {actual_ids}")
    if set(actual_ids) != expected_ids:
        raise ValueError(
            f"generated package inventory mismatch: missing={sorted(expected_ids - set(actual_ids))}, "
            f"unexpected={sorted(set(actual_ids) - expected_ids)}"
        )

    range_pattern = re.compile(r"^\s*\[\s*" + re.escape(version) + r"\s*,\s*\)\s*$")
    by_id = {str(item["id"]): item for item in items}

    for item in items:
        pkg_id = str(item["id"])
        if item["version"] != version:
            raise ValueError(f"package {pkg_id}: version {item['version']!r} != {version!r}")
        for field in ("description", "authors", "license", "projectUrl", "repositoryUrl", "tags", "readme"):
            if not item[field]:
                raise ValueError(f"package {pkg_id}: empty nuspec metadata {field!r}")
        for dep_id, dep_ver in item["dependencies"]:
            if dep_id.lower().startswith("hexalith.memories."):
                if dep_id not in expected_ids:
                    raise ValueError(f"package {pkg_id}: unexpected internal dependency {dep_id!r}")
                if dep_ver.strip() != version and not range_pattern.match(dep_ver):
                    raise ValueError(
                        f"package {pkg_id}: internal dependency {dep_id} version {dep_ver!r} "
                        f"must match {version!r} or '[{version}, )'"
                    )

    redis_deps = [
        dep_id for dep_id, _ in by_id["Hexalith.Memories.Redis"]["dependencies"]
        if dep_id.lower().startswith("hexalith.memories.")
    ]
    if redis_deps:
        raise ValueError(f"Hexalith.Memories.Redis must not reference internal packages: {redis_deps}")

    sd_unexpected_pre = [
        f"{dep_id}@{dep_ver}"
        for dep_id, dep_ver in by_id["Hexalith.Memories.ServiceDefaults"]["dependencies"]
        if "-" in dep_ver
        and dep_id != "OpenTelemetry.Instrumentation.StackExchangeRedis"
        and dep_id not in expected_ids
    ]
    if sd_unexpected_pre:
        raise ValueError(
            f"Hexalith.Memories.ServiceDefaults has unexpected prerelease dependencies: {sd_unexpected_pre}"
        )

    mcp_sd_deps = [
        dep_id for dep_id, _ in by_id["Hexalith.Memories.Mcp"]["dependencies"]
        if dep_id == "Hexalith.Memories.ServiceDefaults"
    ]
    if len(mcp_sd_deps) != 1:
        raise ValueError("Hexalith.Memories.Mcp must reference Hexalith.Memories.ServiceDefaults exactly once")


def main() -> int:
    packages = _validate_inventory()
    expected_ids = {entry["id"] for entry in packages}
    with tempfile.TemporaryDirectory(prefix="hexalith-memories-packages-") as temp:
        output_dir = Path(temp) / "nupkg"
        output_dir.mkdir()
        for entry in packages:
            subprocess.run(
                [
                    "dotnet",
                    "pack",
                    entry["project"],
                    "--configuration",
                    "Release",
                    "--no-build",
                    "--no-restore",
                    "--disable-build-servers",
                    f"-p:Version={CI_TEST_VERSION}",
                    f"-p:PackageVersion={CI_TEST_VERSION}",
                    "-p:ContinuousIntegrationBuild=true",
                    "--output",
                    str(output_dir),
                ],
                check=True,
            )
        _validate_nupkgs(output_dir, expected_ids, CI_TEST_VERSION)
    print(f"Validated {len(packages)} built Release NuGet packages without rebuilding.")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as exc:
        print(f"Built package validation failed: {exc}", file=sys.stderr)
        raise SystemExit(1)
