#!/usr/bin/env python3
"""Run Hexalith.Memories.Integration.NightlyTests with deterministic, exhaustive sharding."""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
import zlib
from pathlib import Path

sys.dont_write_bytecode = True

REPO_ROOT = Path(__file__).resolve().parents[1]
PROJECT_RELPATH = "tests/Hexalith.Memories.Integration.NightlyTests/Hexalith.Memories.Integration.NightlyTests.csproj"
ASSEMBLY_RELPATH = (
    "tests/Hexalith.Memories.Integration.NightlyTests/bin/Release/net11.0/"
    "Hexalith.Memories.Integration.NightlyTests.dll"
)
SHARDS_RELPATH = ".github/actions/nightly/shards.json"
SHARD_NAME_RE = re.compile(r"[a-z][a-z0-9-]{0,31}\Z")

# Approximate observed durations (seconds) used solely for load balancing via LPT bin-packing.
# Every discovered class is always assigned to exactly one shard regardless of whether it appears here.
KNOWN_CLASS_WEIGHTS: dict[str, int] = {
    "Hexalith.Memories.IntegrationTests.EventStoreIntegration.EventIngestionPipelineIntegrationTests": 140,
    "Hexalith.Memories.IntegrationTests.Ingestion.PipelinePersistenceIntegrationTests": 135,
    "Hexalith.Memories.IntegrationTests.Ingestion.PipelineRateLimitPersistenceTests": 125,
    "Hexalith.Memories.IntegrationTests.Restore.BackupRestoreFidelityIntegrationTests": 50,
    "Hexalith.Memories.IntegrationTests.Ingestion.RetryWorkflowErasureIntegrationTests": 45,
    "Hexalith.Memories.IntegrationTests.Search.DegradationIntegrationTests": 40,
    "Hexalith.Memories.IntegrationTests.Health.HealthEndpointIntegrationTests": 26,
    "Hexalith.Memories.IntegrationTests.Performance.PipelinePersistencePerformanceTests": 25,
    "Hexalith.Memories.IntegrationTests.Search.SearchControlPlaneOutageIntegrationTests": 24,
    "Hexalith.Memories.IntegrationTests.Ingestion.MemoryErasureProcessRestartTests": 22,
    "Hexalith.Memories.IntegrationTests.Fixtures.AspireIngestionPipelineFailureIntegrationTests": 22,
    "Hexalith.Memories.IntegrationTests.Search.SyntacticSearchControlPlaneOutageIntegrationTests": 12,
    "Hexalith.Memories.IntegrationTests.Fixtures.OpenBaoTopologyIntegrationTests": 11,
    "Hexalith.Memories.IntegrationTests.Search.SemanticSearchIntegrationTests": 5,
    "Hexalith.Memories.Integration.NightlyTests.Restore.RestoreStagingBoundaryIntegrationTests": 4,
}
DEFAULT_CLASS_WEIGHT = 15


def load_shard_names(root: Path = REPO_ROOT) -> list[str]:
    path = root / SHARDS_RELPATH
    data = json.loads(path.read_text(encoding="utf-8"))
    if (
        not isinstance(data, list)
        or not 2 <= len(data) <= 8
        or any(not isinstance(name, str) or SHARD_NAME_RE.fullmatch(name) is None for name in data)
        or len(set(data)) != len(data)
    ):
        raise ValueError(f"{SHARDS_RELPATH} must contain 2 to 8 distinct valid shard names")
    return list(data)


def discover_test_classes(assembly: Path, *, root: Path = REPO_ROOT) -> list[str]:
    if not assembly.is_file():
        raise FileNotFoundError(f"Built nightly test assembly not found: {assembly}")
    completed = subprocess.run(
        ["dotnet", "exec", str(assembly), "-list", "classes/json"],
        cwd=root,
        capture_output=True,
        text=True,
        check=False,
    )
    if completed.returncode != 0:
        details = (completed.stderr or completed.stdout or "").strip()
        raise RuntimeError(f"Failed to list nightly test classes (exit {completed.returncode}): {details}")
    classes = json.loads(completed.stdout)
    if not isinstance(classes, list) or not classes or any(not isinstance(item, str) or not item for item in classes):
        raise RuntimeError("Nightly test class discovery returned an empty or malformed list")
    unique = sorted(set(classes))
    if len(unique) != len(classes):
        raise RuntimeError("Nightly test class discovery returned duplicate class names")
    return unique


def partition_classes(
    classes: list[str],
    shards: list[str],
    *,
    weights: dict[str, int] | None = None,
) -> dict[str, list[str]]:
    """Deterministically partition all discovered test classes across shards with zero drops or overlaps."""
    if not shards or len(set(shards)) != len(shards):
        raise ValueError("shards must be a non-empty list of unique names")
    if not classes:
        raise ValueError("classes must not be empty")

    weight_map = KNOWN_CLASS_WEIGHTS if weights is None else weights
    bins: dict[str, list[str]] = {name: [] for name in shards}
    loads: dict[str, int] = {name: 0 for name in shards}

    # Reserve a small initial load on shard-1 because it also runs the NDCG benchmark project.
    if "shard-1" in loads:
        loads["shard-1"] = 10

    ordered = sorted(
        classes,
        key=lambda cls: (-weight_map.get(cls, DEFAULT_CLASS_WEIGHT), zlib.crc32(cls.encode("utf-8")), cls),
    )
    for cls in ordered:
        target = min(shards, key=lambda name: (loads[name], len(bins[name]), shards.index(name)))
        bins[target].append(cls)
        loads[target] += weight_map.get(cls, DEFAULT_CLASS_WEIGHT)

    for name in shards:
        bins[name].sort()

    # Verify strict partition invariants before running any tests.
    assigned = [cls for name in shards for cls in bins[name]]
    if len(assigned) != len(classes) or set(assigned) != set(classes):
        raise RuntimeError("Shard partition invariant failed: classes dropped or duplicated")
    return bins


def build_dotnet_test_command(
    selected_classes: list[str] | None,
    *,
    shard: str = "",
    results_dir: str = "TestResults/nightly-integration",
) -> list[str]:
    trx_name = (
        f"Hexalith.Memories.Integration.NightlyTests.{shard}.trx"
        if shard
        else "Hexalith.Memories.Integration.NightlyTests.trx"
    )
    command = [
        "dotnet",
        "test",
        "--project",
        PROJECT_RELPATH,
        "--configuration",
        "Release",
        "--no-build",
        "--no-restore",
        "--stop-on-fail",
        "off",
        "--results-directory",
        results_dir,
        "--report-xunit-trx",
        f"--report-xunit-trx-filename={trx_name}",
    ]
    if selected_classes is not None:
        for cls in selected_classes:
            command.extend(["--filter-class", cls])
    return command


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--shard",
        default=os.environ.get("HEXALITH_NIGHTLY_SHARD", "").strip(),
        help="Shard name from .github/actions/nightly/shards.json; empty runs the full suite.",
    )
    parser.add_argument(
        "--list-plan",
        action="store_true",
        help="Print the deterministic shard partition plan without running tests.",
    )
    args = parser.parse_args(argv)

    shards = load_shard_names(REPO_ROOT)
    if args.list_plan:
        classes = discover_test_classes(REPO_ROOT / ASSEMBLY_RELPATH, root=REPO_ROOT)
        plan = partition_classes(classes, shards)
        print(json.dumps(plan, indent=2))
        return 0

    if not args.shard:
        command = build_dotnet_test_command(None)
        print("Running complete nightly integration suite (unsharded).", flush=True)
        return subprocess.call(command, cwd=REPO_ROOT)

    if args.shard not in shards:
        print(f"Unknown nightly shard {args.shard!r}; expected one of {shards}", file=sys.stderr)
        return 2

    classes = discover_test_classes(REPO_ROOT / ASSEMBLY_RELPATH, root=REPO_ROOT)
    plan = partition_classes(classes, shards)
    selected = plan[args.shard]
    if not selected:
        print(f"Nightly shard {args.shard!r} resolved to zero test classes.", file=sys.stderr)
        return 2

    print(
        f"Running nightly shard {args.shard} ({len(selected)}/{len(classes)} classes): {', '.join(selected)}",
        flush=True,
    )
    command = build_dotnet_test_command(selected, shard=args.shard)
    return subprocess.call(command, cwd=REPO_ROOT)


if __name__ == "__main__":
    raise SystemExit(main())
