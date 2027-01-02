#!/usr/bin/env python3
"""Pack built Release NuGet packages from tools/release-packages.json without rebuilding."""

from __future__ import annotations

import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True

REPO_ROOT = Path(__file__).resolve().parents[1]
TOOLS_DIR = REPO_ROOT / "tools"
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

from validate_built_packages import validate_inventory  # noqa: E402


SEMVER_RE = re.compile(
    r"(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?\Z"
)
EVALUATE_PROPERTIES = ("PackageId", "PackageVersion", "IsPackable", "TargetPath")
MSBUILD_FLAGS = (
    "-noAutoResponse",
    "-p:Configuration=Release",
    "-p:UseHexalithProjectReferences=false",
    "-p:ShouldUnsetParentConfigurationAndPlatform=false",
    "-p:UseSharedCompilation=false",
    "-warnaserror",
)
STRIPPED_ENV_KEYS = frozenset(
    {
        "usehexalithprojectreferences",
        "usenugetdeps",
        "msbuildsdkspath",
        "msbuildextensionspath",
        "directorybuildpropspath",
        "directorybuildtargetspath",
        "directorypackagespropspath",
    }
)


def _sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def sanitized_env(base_env: dict[str, str] | None = None) -> dict[str, str]:
    env = dict(os.environ if base_env is None else base_env)
    for key in list(env):
        lowered = key.casefold()
        if lowered.startswith("hexalith") or lowered in STRIPPED_ENV_KEYS:
            env.pop(key)
    env.update(
        DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER="1",
        MSBUILDDISABLENODEREUSE="1",
        DOTNET_GENERATE_ASPNET_CERTIFICATE="false",
    )
    return env


def validate_output_directory(output_directory: Path) -> Path:
    if not str(output_directory).strip():
        raise ValueError("output_directory must not be empty")
    if ".." in output_directory.parts:
        raise ValueError("output_directory must not contain parent traversal")
    output = Path(os.path.abspath(output_directory))
    if output.is_symlink() or output.exists():
        raise ValueError("output_directory must not exist or be a symlink")
    if any(parent.is_symlink() for parent in output.parents):
        raise ValueError("output_directory must not traverse a symlink")
    return output


def evaluate_project_package(
    root: Path,
    entry: dict[str, str],
    env: dict[str, str],
) -> dict[str, str]:
    command = [
        "dotnet",
        "msbuild",
        entry["project"],
        "-target:GetAssemblyVersion",
        "-getProperty:" + ",".join(EVALUATE_PROPERTIES),
        *MSBUILD_FLAGS,
    ]
    completed = subprocess.run(
        command,
        cwd=root,
        env=env,
        capture_output=True,
        text=True,
        check=False,
    )
    if completed.returncode != 0:
        details = (completed.stderr or completed.stdout or "").strip()
        raise ValueError(
            f"failed to evaluate Release metadata for {entry['id']} (exit {completed.returncode}): {details}"
        )
    try:
        values = json.loads(completed.stdout).get("Properties", {})
    except json.JSONDecodeError as exc:
        raise ValueError(f"invalid MSBuild JSON output for {entry['id']}: {exc}") from exc

    if (
        not isinstance(values, dict)
        or set(values) != set(EVALUATE_PROPERTIES)
        or any(not isinstance(value, str) for value in values.values())
    ):
        raise ValueError(f"incomplete evaluated properties for {entry['id']}")
    if values["PackageId"] != entry["id"]:
        raise ValueError(
            f"{entry['project']}: evaluated PackageId {values['PackageId']!r} != {entry['id']!r}"
        )
    if values["IsPackable"].casefold() != "true":
        raise ValueError(f"{entry['project']}: evaluated IsPackable is {values['IsPackable']!r}")
    if not SEMVER_RE.fullmatch(values["PackageVersion"]):
        raise ValueError(
            f"{entry['project']}: invalid evaluated PackageVersion {values['PackageVersion']!r}"
        )

    target = Path(values["TargetPath"])
    if not target.is_absolute():
        target = root / target
    target = target.resolve()
    resolved_root = root.resolve()
    if not target.is_relative_to(resolved_root) or not target.is_file():
        raise ValueError(
            f"{entry['id']}: existing Release assembly output is missing at {values['TargetPath']!r}"
        )
    values["TargetPath"] = str(target)
    return values


def pack_command(project: str, version: str, output_dir: Path) -> list[str]:
    return [
        "dotnet",
        "pack",
        project,
        "--configuration",
        "Release",
        "--no-build",
        "--no-restore",
        "--disable-build-servers",
        "-p:IncludeSymbols=false",
        f"-p:Version={version}",
        f"-p:PackageVersion={version}",
        f"-p:MinVerVersionOverride={version}",
        "-p:ContinuousIntegrationBuild=true",
        *MSBUILD_FLAGS,
        "--output",
        str(output_dir),
    ]


def pack_release_packages(
    output_directory: Path,
    requested_version: str | None = None,
    *,
    root: Path = REPO_ROOT,
) -> tuple[str, list[Path]]:
    output = validate_output_directory(output_directory)
    packages = validate_inventory(root)
    env = sanitized_env()

    max_workers = min(4, len(packages))
    with ThreadPoolExecutor(max_workers=max_workers) as executor:
        evaluated = list(
            executor.map(lambda entry: evaluate_project_package(root, entry, env), packages)
        )
    versions = {item["PackageVersion"] for item in evaluated}
    if len(versions) != 1:
        raise ValueError(
            f"evaluated Release PackageVersion differs across packable projects: {sorted(versions)}"
        )
    evaluated_version = next(iter(versions))
    if requested_version is not None and requested_version != evaluated_version:
        raise ValueError(
            f"requested version {requested_version!r} disagrees with evaluated Release "
            f"PackageVersion {evaluated_version!r}"
        )

    tracked_outputs: list[Path] = []
    for item in evaluated:
        dll_path = Path(item["TargetPath"])
        tracked_outputs.append(dll_path)
        pdb_path = dll_path.with_suffix(".pdb")
        if pdb_path.is_file():
            tracked_outputs.append(pdb_path)
    before_digests = {path: _sha256(path) for path in tracked_outputs}

    output.mkdir(parents=True, exist_ok=False)
    try:
        def _run_pack(entry: dict[str, str]) -> tuple[str, int]:
            completed = subprocess.run(
                pack_command(entry["project"], evaluated_version, output),
                cwd=root,
                env=env,
                check=False,
            )
            return entry["id"], completed.returncode

        with ThreadPoolExecutor(max_workers=max_workers) as executor:
            pack_results = list(executor.map(_run_pack, packages))
        for package_id, returncode in pack_results:
            if returncode != 0:
                raise ValueError(
                    f"dotnet pack failed for {package_id} (exit {returncode})"
                )

        for path, expected_digest in before_digests.items():
            if not path.is_file() or _sha256(path) != expected_digest:
                raise ValueError(f"packing altered existing Release output: {path}")

        expected_names = {f"{entry['id']}.{evaluated_version}.nupkg" for entry in packages}
        produced = sorted(output.iterdir())
        for item in produced:
            if item.is_symlink() or not item.is_file():
                raise ValueError(f"packing produced non-regular entry: {item.name}")
        actual_names = {item.name for item in produced}
        if actual_names != expected_names:
            missing = sorted(expected_names - actual_names)
            unexpected = sorted(actual_names - expected_names)
            raise ValueError(
                f"packed output mismatch: missing={missing}, unexpected={unexpected}"
            )
    except BaseException:
        shutil.rmtree(output, ignore_errors=True)
        raise

    return evaluated_version, produced


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output_directory", type=Path)
    parser.add_argument(
        "version",
        nargs="?",
        default=None,
        help="Optional explicit version; must match the evaluated Release PackageVersion.",
    )
    args = parser.parse_args(argv)
    try:
        version, produced = pack_release_packages(args.output_directory, args.version)
    except (ValueError, OSError) as exc:
        print(f"Release package packing failed: {exc}", file=sys.stderr)
        return 1
    print(f"Packed {len(produced)} Release NuGet packages at version {version}.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
