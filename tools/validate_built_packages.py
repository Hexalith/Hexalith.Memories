#!/usr/bin/env python3
"""Validate release package/container inventories and pack built Release outputs without rebuilding."""

from __future__ import annotations

import argparse
from concurrent.futures import ThreadPoolExecutor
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
CONTAINER_INVENTORY_PATH = REPO_ROOT / "tools" / "release-containers.json"
EXPECTED_CONTAINER_PLATFORMS = ["linux/amd64", "linux/arm64"]
ALLOWED_SERVICE_DEFAULTS_PRERELEASE_DEPS = frozenset({"OpenTelemetry.Instrumentation.StackExchangeRedis"})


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


def validate_inventory(
    repo_root: Path = REPO_ROOT,
    inventory_path: Path | None = None,
) -> list[dict[str, str]]:
    path = inventory_path if inventory_path is not None else repo_root / "tools" / "release-packages.json"
    data = json.loads(path.read_text(encoding="utf-8"))
    packages = data.get("packages")
    non_packable = data.get("nonPackableProjects")
    if not isinstance(packages, list) or not packages or not isinstance(non_packable, list):
        raise ValueError("tools/release-packages.json must declare packages and nonPackableProjects")

    package_ids = [entry.get("id") for entry in packages]
    if any(not isinstance(pkg_id, str) or not pkg_id.strip() for pkg_id in package_ids):
        raise ValueError("every package entry must declare a non-empty string id")
    if len(package_ids) != len(set(package_ids)):
        raise ValueError(f"duplicate package IDs in inventory: {package_ids}")

    package_projects = [entry.get("project") for entry in packages]
    if any(not isinstance(proj, str) or not proj.strip() for proj in package_projects):
        raise ValueError("every package entry must declare a non-empty string project path")
    if len(package_projects) != len(set(package_projects)):
        raise ValueError(f"duplicate packable project paths in inventory: {package_projects}")
    if len(non_packable) != len(set(non_packable)):
        raise ValueError(f"duplicate nonPackableProjects entries in inventory: {non_packable}")

    expected_packable = set(package_projects)
    expected_non_packable = set(non_packable)
    if expected_packable & expected_non_packable:
        raise ValueError("project listed as both packable and nonPackable")

    actual_src = sorted(
        item.relative_to(repo_root).as_posix()
        for item in (repo_root / "src").rglob("*.csproj")
    )
    declared_src = sorted(expected_packable | expected_non_packable)
    if actual_src != declared_src:
        missing = sorted(set(actual_src) - set(declared_src))
        extra = sorted(set(declared_src) - set(actual_src))
        raise ValueError(f"src project inventory mismatch: undeclared={missing}, extra={extra}")

    for entry in packages:
        rel = entry["project"]
        proj = repo_root / rel
        is_packable = _single_unconditional_property(proj, "IsPackable")
        if is_packable is not None and is_packable.lower() != "true":
            raise ValueError(f"{rel}: declared packable but <IsPackable> is {is_packable!r}")
        package_id = _first_property(proj, "PackageId") or proj.stem
        if package_id != entry["id"]:
            raise ValueError(f"{rel}: PackageId {package_id!r} != declared {entry['id']!r}")

    for rel in non_packable:
        proj = repo_root / rel
        is_packable = _single_unconditional_property(proj, "IsPackable")
        if is_packable is None or is_packable.lower() != "false":
            raise ValueError(f"{rel}: nonPackable project must declare unconditional <IsPackable>false</IsPackable>")

    return packages


def validate_container_inventory(
    repo_root: Path = REPO_ROOT,
    inventory_path: Path | None = None,
) -> list[dict[str, str]]:
    path = inventory_path if inventory_path is not None else repo_root / "tools" / "release-containers.json"
    data = json.loads(path.read_text(encoding="utf-8"))
    if data.get("platforms") != EXPECTED_CONTAINER_PLATFORMS:
        raise ValueError(
            f"tools/release-containers.json platforms {data.get('platforms')!r} != {EXPECTED_CONTAINER_PLATFORMS!r}"
        )
    images = data.get("images")
    if not isinstance(images, list) or not images:
        raise ValueError("tools/release-containers.json must declare a non-empty images list")

    names = [entry.get("name") for entry in images]
    repos = [entry.get("repository") for entry in images]
    projects = [entry.get("project") for entry in images]
    if len(names) != len(set(names)) or len(repos) != len(set(repos)) or len(projects) != len(set(projects)):
        raise ValueError("tools/release-containers.json contains duplicate image name, repository, or project")

    actual_container_projects: set[str] = set()
    for csproj in sorted((repo_root / "src").rglob("*.csproj")):
        enabled = _single_unconditional_property(csproj, "EnableContainer")
        if enabled is not None and enabled.lower() == "true":
            actual_container_projects.add(csproj.relative_to(repo_root).as_posix())

    declared_projects = set(projects)
    if actual_container_projects != declared_projects:
        missing = sorted(actual_container_projects - declared_projects)
        extra = sorted(declared_projects - actual_container_projects)
        raise ValueError(f"container project inventory mismatch: undeclared={missing}, extra={extra}")

    for entry in images:
        rel = entry["project"]
        proj = repo_root / rel
        enabled = _single_unconditional_property(proj, "EnableContainer")
        if enabled is None or enabled.lower() != "true":
            raise ValueError(f"{rel}: declared container image must set unconditional <EnableContainer>true</EnableContainer>")
        repository = _single_unconditional_property(proj, "ContainerRepository")
        if repository != entry["repository"]:
            raise ValueError(f"{rel}: ContainerRepository {repository!r} != declared {entry['repository']!r}")

    return images


def read_nuspec(package_path: Path) -> dict[str, object]:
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


def validate_nupkgs(package_dir: Path, expected_ids: set[str], version: str) -> None:
    nupkgs = sorted(
        path for path in package_dir.iterdir()
        if path.is_file() and not path.is_symlink() and path.suffix.lower() == ".nupkg"
    )
    if not nupkgs:
        raise ValueError(f"no .nupkg files generated in {package_dir}")

    items = [read_nuspec(pkg) for pkg in nupkgs]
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
        and dep_id not in ALLOWED_SERVICE_DEFAULTS_PRERELEASE_DEPS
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


def _pack_project(project: str, output_dir: Path) -> None:
    subprocess.run(
        [
            "dotnet",
            "pack",
            project,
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


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--inventory-only",
        action="store_true",
        help="Validate package and container project inventories without packing temporary .nupkg archives.",
    )
    args = parser.parse_args(argv)
    packages = validate_inventory()
    images = validate_container_inventory()
    if args.inventory_only:
        print(
            f"Validated {len(packages)} package declarations and "
            f"{len(images)} container project declarations."
        )
        return 0
    expected_ids = {entry["id"] for entry in packages}
    with tempfile.TemporaryDirectory(prefix="hexalith-memories-packages-") as temp:
        output_dir = Path(temp) / "nupkg"
        output_dir.mkdir()
        max_workers = min(4, len(packages))
        with ThreadPoolExecutor(max_workers=max_workers) as executor:
            futures = [executor.submit(_pack_project, entry["project"], output_dir) for entry in packages]
            for future in futures:
                future.result()
        validate_nupkgs(output_dir, expected_ids, CI_TEST_VERSION)
    print(
        f"Validated {len(packages)} built Release NuGet packages and "
        f"{len(images)} container project declarations without rebuilding."
    )
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as exc:
        print(f"Built package validation failed: {exc}", file=sys.stderr)
        raise SystemExit(1)
