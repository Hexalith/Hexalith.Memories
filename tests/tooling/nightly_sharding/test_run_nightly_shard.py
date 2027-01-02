"""Unit tests for deterministic, exhaustive nightly integration sharding."""

from __future__ import annotations

import importlib.util
import json
import re
import sys
import unittest
from pathlib import Path
from types import ModuleType

sys.dont_write_bytecode = True

REPO_ROOT = Path(__file__).resolve().parents[3]
SHARD_SCRIPT_PATH = REPO_ROOT / "tools" / "run-nightly-shard.py"
SHARDS_MANIFEST_PATH = REPO_ROOT / ".github" / "actions" / "nightly" / "shards.json"


def _load_module() -> ModuleType:
    spec = importlib.util.spec_from_file_location("run_nightly_shard", SHARD_SCRIPT_PATH)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Could not load {SHARD_SCRIPT_PATH}")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


sharder = _load_module()


class NightlyShardingTests(unittest.TestCase):
    def test_shards_manifest_matches_hexalith_builds_contract(self) -> None:
        raw = SHARDS_MANIFEST_PATH.read_bytes()
        self.assertLessEqual(len(raw), 1024)
        names = json.loads(raw.decode("utf-8"))
        self.assertIsInstance(names, list)
        self.assertGreaterEqual(len(names), 2)
        self.assertLessEqual(len(names), 8)
        self.assertEqual(len(names), len(set(names)))
        for name in names:
            self.assertRegex(name, re.compile(r"^[a-z][a-z0-9-]{0,31}$"))
        self.assertEqual(names, sharder.load_shard_names(REPO_ROOT))

    def test_partition_is_exhaustive_disjoint_and_deterministic_including_new_classes(self) -> None:
        shards = sharder.load_shard_names(REPO_ROOT)
        classes = sorted(
            [
                *sharder.KNOWN_CLASS_WEIGHTS.keys(),
                "Hexalith.Memories.IntegrationTests.Future.BrandNewUnweightedIntegrationTests",
                "Hexalith.Memories.IntegrationTests.Future.AnotherNewIntegrationTests",
            ]
        )
        first = sharder.partition_classes(classes, shards)
        second = sharder.partition_classes(list(reversed(classes)), shards)
        self.assertEqual(first, second)

        all_assigned = [cls for name in shards for cls in first[name]]
        self.assertEqual(len(classes), len(all_assigned))
        self.assertEqual(set(classes), set(all_assigned))
        for name in shards:
            self.assertTrue(first[name], f"Shard {name} must not be empty")

    def test_command_builder_preserves_unsharded_and_sharded_trx_and_filters(self) -> None:
        unsharded = sharder.build_dotnet_test_command(None)
        self.assertNotIn("--filter-class", unsharded)
        self.assertIn("--report-xunit-trx-filename=Hexalith.Memories.Integration.NightlyTests.trx", unsharded)

        sharded = sharder.build_dotnet_test_command(["Namespace.A", "Namespace.B"], shard="shard-2")
        self.assertIn("--report-xunit-trx-filename=Hexalith.Memories.Integration.NightlyTests.shard-2.trx", sharded)
        self.assertEqual(2, sharded.count("--filter-class"))
        self.assertIn("Namespace.A", sharded)
        self.assertIn("Namespace.B", sharded)


if __name__ == "__main__":
    unittest.main()
