"""Unit tests for Memories NuGet package consumer validation scripts and contract."""

from __future__ import annotations

import importlib.util
import json
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path
from types import ModuleType
from unittest import mock

sys.dont_write_bytecode = True

REPO_ROOT = Path(__file__).resolve().parents[3]
SCRIPTS_DIR = REPO_ROOT / "scripts"
TOOLS_DIR = REPO_ROOT / "tools"
CONTRACT_RELPATH = "tests/tooling/release_packages/consumers/product-validation.json"
CONTRACT_PATH = REPO_ROOT / CONTRACT_RELPATH
INVENTORY_PATH = TOOLS_DIR / "release-packages.json"
BUILDS_VALIDATOR_PATH = REPO_ROOT / "references" / "Hexalith.Builds" / "Github" / "lib" / "product_validation.py"
BUILDS_NUGET_CONFIG = REPO_ROOT / "references" / "Hexalith.Builds" / "NuGet.ci.Config"


def _load_module(name: str, path: Path) -> ModuleType:
    spec = importlib.util.spec_from_file_location(name, path)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Could not load module {name} from {path}")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


pack_script = _load_module("pack_release_packages", SCRIPTS_DIR / "pack-release-packages.py")
archive_script = _load_module("validate_nuget_packages", SCRIPTS_DIR / "validate-nuget-packages.py")
consumer_script = _load_module(
    "validate_consumer_package_references",
    SCRIPTS_DIR / "validate-consumer-package-references.py",
)
product_validation = _load_module("builds_product_validation", BUILDS_VALIDATOR_PATH)


def create_synthetic_feed(
    directory: Path,
    *,
    version: str = "1.0.0",
    version_overrides: dict[str, str] | None = None,
    omit_ids: set[str] | None = None,
    redis_internal_dep: str | None = None,
    mcp_has_service_defaults: bool = True,
) -> list[str]:
    inventory = json.loads(INVENTORY_PATH.read_text(encoding="utf-8"))
    package_ids = [item["id"] for item in inventory["packages"]]
    overrides = version_overrides or {}
    omitted = omit_ids or set()

    for package_id in package_ids:
        if package_id in omitted:
            continue
        pkg_version = overrides.get(package_id, version)
        dependency_rows: list[str] = []
        if package_id == "Hexalith.Memories.Mcp" and mcp_has_service_defaults:
            dependency_rows.append(
                f'        <dependency id="Hexalith.Memories.ServiceDefaults" version="[{pkg_version}, )" />'
            )
        if package_id == "Hexalith.Memories.Redis" and redis_internal_dep is not None:
            dependency_rows.append(
                f'        <dependency id="{redis_internal_dep}" version="[{pkg_version}, )" />'
            )

        dependencies = ""
        if dependency_rows:
            dependencies = (
                "\n    <dependencies>\n"
                '      <group targetFramework="net11.0">\n'
                + "\n".join(dependency_rows)
                + "\n      </group>\n"
                "    </dependencies>"
            )

        package_types = ""
        if package_id == "Hexalith.Memories.Cli":
            package_types = (
                "\n    <packageTypes>\n"
                '      <packageType name="DotnetTool" />\n'
                "    </packageTypes>"
            )

        nuspec = f"""<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
  <metadata>
    <id>{package_id}</id>
    <version>{pkg_version}</version>
    <authors>ITANEO</authors>
    <license type="expression">MIT</license>
    <projectUrl>https://github.com/Hexalith/Hexalith.Memories</projectUrl>
    <description>Synthetic package for consumer validation tests</description>
    <tags>hexalith memories test</tags>
    <repository type="git" url="https://github.com/Hexalith/Hexalith.Memories" />
    <readme>README.md</readme>{package_types}{dependencies}
  </metadata>
</package>
"""
        archive_path = directory / f"{package_id}.{pkg_version}.nupkg"
        with zipfile.ZipFile(archive_path, "w") as archive:
            archive.writestr(f"{package_id}.nuspec", nuspec)
            archive.writestr("README.md", "# Test package\n")

    return package_ids


class ConsumerValidationContractTests(unittest.TestCase):
    def test_product_validation_contract_partitions_release_inventory(self) -> None:
        contract, rows = product_validation.load_existing_feed_contract(REPO_ROOT, CONTRACT_RELPATH)
        inventory = json.loads(INVENTORY_PATH.read_text(encoding="utf-8"))
        manifest_ids = {item["id"] for item in inventory["packages"]}

        self.assertEqual("hexalith.product-validation.existing-feed.v1", contract["schema"])
        self.assertEqual("tools/release-packages.json", contract["manifest"])
        self.assertEqual("scripts/validate-nuget-packages.py", contract["archiveValidator"])
        self.assertEqual("net11.0", contract["targetFramework"])
        self.assertEqual({"Hexalith.Memories.Cli": "memories"}, contract["archiveOnly"])
        self.assertEqual(9, len(contract["consumers"]))
        self.assertEqual(10, len(rows))
        self.assertEqual(manifest_ids, set(contract["consumers"]) | set(contract["archiveOnly"]))
        self.assertFalse(set(contract["consumers"]) & set(contract["archiveOnly"]))

        for package_id, entry in contract["consumers"].items():
            self.assertEqual(package_id, entry["assembly"])
            self.assertTrue((REPO_ROOT / entry["source"]).is_file())


class PackReleasePackagesTests(unittest.TestCase):
    def test_pack_output_directory_guards_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            existing = root / "already-exists"
            existing.mkdir()
            with self.assertRaisesRegex(ValueError, "must not exist"):
                pack_script.validate_output_directory(existing)

            dangling_link = root / "dangling-link"
            dangling_link.symlink_to(root / "missing-target")
            with self.assertRaisesRegex(ValueError, "must not exist or be a symlink"):
                pack_script.validate_output_directory(dangling_link)

            symlink_parent = root / "link-parent"
            symlink_parent.symlink_to(existing)
            with self.assertRaisesRegex(ValueError, "must not traverse a symlink"):
                pack_script.validate_output_directory(symlink_parent / "child")

            with self.assertRaisesRegex(ValueError, "parent traversal"):
                pack_script.validate_output_directory(root / "a" / ".." / "b")

    def test_pack_command_uses_no_build_no_restore_and_disables_project_references(self) -> None:
        command = pack_script.pack_command(
            "src/Hexalith.Memories.Contracts/Hexalith.Memories.Contracts.csproj",
            "1.0.0",
            Path("/tmp/out"),
        )
        self.assertIn("--no-build", command)
        self.assertIn("--no-restore", command)
        self.assertIn("--configuration", command)
        self.assertIn("Release", command)
        self.assertIn("-p:UseHexalithProjectReferences=false", command)
        self.assertIn("-p:IncludeSymbols=false", command)
        self.assertIn("-p:Version=1.0.0", command)
        self.assertIn("-p:PackageVersion=1.0.0", command)
        self.assertIn("-p:MinVerVersionOverride=1.0.0", command)

    def test_pack_rejects_version_disagreement_before_creating_output_or_packing(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            temp_root = Path(temp)
            fake_dll = temp_root / "Fake.dll"
            fake_dll.write_bytes(b"original-dll")
            output_dir = temp_root / "feed"

            def fake_eval(_root: Path, entry: dict[str, str], _env: dict[str, str]) -> dict[str, str]:
                return {
                    "PackageId": entry["id"],
                    "PackageVersion": "1.0.0",
                    "IsPackable": "true",
                    "TargetPath": str(fake_dll),
                }

            with (
                mock.patch.object(pack_script, "evaluate_project_package", side_effect=fake_eval),
                mock.patch.object(pack_script.subprocess, "run") as mock_run,
            ):
                with self.assertRaisesRegex(ValueError, "disagrees with evaluated Release PackageVersion"):
                    pack_script.pack_release_packages(output_dir, requested_version="0.0.0-ci-test")
                mock_run.assert_not_called()
                self.assertFalse(output_dir.exists())

    def test_pack_rejects_mixed_evaluated_versions(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            temp_root = Path(temp)
            fake_dll = temp_root / "Fake.dll"
            fake_dll.write_bytes(b"original-dll")
            output_dir = temp_root / "feed"

            def fake_eval(_root: Path, entry: dict[str, str], _env: dict[str, str]) -> dict[str, str]:
                ver = "1.0.1" if entry["id"] == "Hexalith.Memories.Redis" else "1.0.0"
                return {
                    "PackageId": entry["id"],
                    "PackageVersion": ver,
                    "IsPackable": "true",
                    "TargetPath": str(fake_dll),
                }

            with (
                mock.patch.object(pack_script, "evaluate_project_package", side_effect=fake_eval),
                mock.patch.object(pack_script.subprocess, "run") as mock_run,
            ):
                with self.assertRaisesRegex(ValueError, "differs across packable projects"):
                    pack_script.pack_release_packages(output_dir)
                mock_run.assert_not_called()

    def test_pack_succeeds_and_detects_modified_release_outputs(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            temp_root = Path(temp)
            fake_dll = temp_root / "Fake.dll"
            fake_dll.write_bytes(b"original-dll")
            output_dir = temp_root / "feed"

            def fake_eval(_root: Path, entry: dict[str, str], _env: dict[str, str]) -> dict[str, str]:
                return {
                    "PackageId": entry["id"],
                    "PackageVersion": "1.0.0",
                    "IsPackable": "true",
                    "TargetPath": str(fake_dll),
                }

            def fake_pack(cmd: list[str], **_kwargs: object) -> mock.Mock:
                project = Path(cmd[2]).stem
                out_dir = Path(cmd[cmd.index("--output") + 1])
                (out_dir / f"{project}.1.0.0.nupkg").write_bytes(b"fake-nupkg")
                return mock.Mock(returncode=0)

            with (
                mock.patch.object(pack_script, "evaluate_project_package", side_effect=fake_eval),
                mock.patch.object(pack_script.subprocess, "run", side_effect=fake_pack),
            ):
                version, produced = pack_script.pack_release_packages(output_dir)
                self.assertEqual("1.0.0", version)
                self.assertEqual(10, len(produced))

            output_dir_mutated = temp_root / "feed-mutated"

            def mutating_pack(cmd: list[str], **_kwargs: object) -> mock.Mock:
                fake_dll.write_bytes(b"mutated-dll")
                return fake_pack(cmd)

            with (
                mock.patch.object(pack_script, "evaluate_project_package", side_effect=fake_eval),
                mock.patch.object(pack_script.subprocess, "run", side_effect=mutating_pack),
            ):
                with self.assertRaisesRegex(ValueError, "altered existing Release output"):
                    pack_script.pack_release_packages(output_dir_mutated)
                self.assertFalse(output_dir_mutated.exists())

    def test_pack_cleans_up_output_directory_on_pack_or_post_pack_failure(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            temp_root = Path(temp)
            fake_dll = temp_root / "Fake.dll"
            fake_dll.write_bytes(b"original-dll")

            def fake_eval(_root: Path, entry: dict[str, str], _env: dict[str, str]) -> dict[str, str]:
                return {
                    "PackageId": entry["id"],
                    "PackageVersion": "1.0.0",
                    "IsPackable": "true",
                    "TargetPath": str(fake_dll),
                }

            output_mid_fail = temp_root / "feed-mid-fail"
            calls = 0

            def failing_pack(cmd: list[str], **_kwargs: object) -> mock.Mock:
                nonlocal calls
                calls += 1
                project = Path(cmd[2]).stem
                out_dir = Path(cmd[cmd.index("--output") + 1])
                if calls == 1:
                    (out_dir / f"{project}.1.0.0.nupkg").write_bytes(b"partial-nupkg")
                    return mock.Mock(returncode=0)
                return mock.Mock(returncode=1)

            with (
                mock.patch.object(pack_script, "evaluate_project_package", side_effect=fake_eval),
                mock.patch.object(pack_script.subprocess, "run", side_effect=failing_pack),
            ):
                with self.assertRaisesRegex(ValueError, "dotnet pack failed"):
                    pack_script.pack_release_packages(output_mid_fail)
                self.assertFalse(output_mid_fail.exists())

            output_extra_file = temp_root / "feed-extra-file"

            def extra_file_pack(cmd: list[str], **_kwargs: object) -> mock.Mock:
                project = Path(cmd[2]).stem
                out_dir = Path(cmd[cmd.index("--output") + 1])
                (out_dir / f"{project}.1.0.0.nupkg").write_bytes(b"fake-nupkg")
                (out_dir / f"{project}.1.0.0.snupkg").write_bytes(b"unexpected-snupkg")
                return mock.Mock(returncode=0)

            with (
                mock.patch.object(pack_script, "evaluate_project_package", side_effect=fake_eval),
                mock.patch.object(pack_script.subprocess, "run", side_effect=extra_file_pack),
            ):
                with self.assertRaisesRegex(ValueError, "packed output mismatch"):
                    pack_script.pack_release_packages(output_extra_file)
                self.assertFalse(output_extra_file.exists())


class ValidateNugetPackagesTests(unittest.TestCase):
    def test_valid_feed_passes_standalone_and_with_optional_sha256_ledger(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            feed = Path(temp)
            create_synthetic_feed(feed, version="1.0.0")

            version, count = archive_script.validate_package_directory(feed)
            self.assertEqual(("1.0.0", 10), (version, count))
            self.assertEqual(0, archive_script.main([str(feed)]))

            # product_validation.py writes release-artifacts.sha256 before invoking archiveValidator.
            (feed / "release-artifacts.sha256").write_text("00  Hexalith.Memories.Contracts.1.0.0.nupkg\n", encoding="utf-8")
            self.assertEqual(0, archive_script.main([str(feed)]))
            self.assertEqual(0, archive_script.main([str(feed), "--version", "1.0.0"]))
            self.assertEqual(1, archive_script.main([str(feed), "--version", "2.0.0"]))

    def test_missing_extra_symlink_and_mixed_version_feeds_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            feed = Path(temp)
            create_synthetic_feed(feed, version="1.0.0", omit_ids={"Hexalith.Memories.Contracts"})
            with self.assertRaisesRegex(ValueError, "inventory mismatch"):
                archive_script.validate_package_directory(feed)

        with tempfile.TemporaryDirectory() as temp:
            feed = Path(temp)
            create_synthetic_feed(feed, version="1.0.0")
            (feed / "unexpected.snupkg").write_bytes(b"extra")
            with self.assertRaisesRegex(ValueError, "unexpected non-.nupkg file"):
                archive_script.validate_package_directory(feed)

        with tempfile.TemporaryDirectory() as temp:
            feed = Path(temp)
            create_synthetic_feed(feed, version="1.0.0")
            target = feed / "Hexalith.Memories.Contracts.1.0.0.nupkg"
            (feed / "extra-link.nupkg").symlink_to(target)
            with self.assertRaisesRegex(ValueError, "must not contain symlinks"):
                archive_script.validate_package_directory(feed)

        with tempfile.TemporaryDirectory() as temp:
            feed = Path(temp)
            create_synthetic_feed(
                feed,
                version="1.0.0",
                version_overrides={"Hexalith.Memories.Redis": "1.0.1"},
            )
            with self.assertRaisesRegex(ValueError, "mixed versions"):
                archive_script.validate_package_directory(feed)

    def test_topology_violations_delegate_and_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            feed = Path(temp)
            create_synthetic_feed(
                feed,
                version="1.0.0",
                redis_internal_dep="Hexalith.Memories.Contracts",
            )
            with self.assertRaisesRegex(ValueError, "must not reference internal packages"):
                archive_script.validate_package_directory(feed)

        with tempfile.TemporaryDirectory() as temp:
            feed = Path(temp)
            create_synthetic_feed(feed, version="1.0.0", mcp_has_service_defaults=False)
            with self.assertRaisesRegex(ValueError, "ServiceDefaults exactly once"):
                archive_script.validate_package_directory(feed)


class ValidateConsumerPackageReferencesTests(unittest.TestCase):
    def test_wrapper_auto_detects_version_and_propagates_runner_exit_code(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            feed = Path(temp)
            create_synthetic_feed(feed, version="1.0.0")

            with mock.patch.object(consumer_script.subprocess, "call", return_value=0) as mock_call:
                exit_code = consumer_script.run_consumer_validation(feed)
                self.assertEqual(0, exit_code)
                mock_call.assert_called_once()
                invoked = mock_call.call_args.args[0]
                self.assertEqual(
                    [
                        sys.executable,
                        "-I",
                        str(BUILDS_VALIDATOR_PATH),
                        "--workspace",
                        str(REPO_ROOT),
                        "--contract",
                        CONTRACT_RELPATH,
                        "--existing-feed",
                        str(feed),
                        "--version",
                        "1.0.0",
                    ],
                    invoked,
                )

            with mock.patch.object(consumer_script.subprocess, "call", return_value=42):
                self.assertEqual(42, consumer_script.run_consumer_validation(feed, expected_version="1.0.0"))

    def test_wrapper_fails_closed_on_missing_runner_version_mismatch_and_missing_candidate(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            feed = Path(temp)
            create_synthetic_feed(feed, version="1.0.0")

            with mock.patch.object(consumer_script.subprocess, "call") as mock_call:
                with self.assertRaisesRegex(ValueError, "Hexalith.Builds"):
                    consumer_script.run_consumer_validation(feed, runner_path=feed / "missing.py")
                mock_call.assert_not_called()

                with self.assertRaisesRegex(ValueError, "does not match feed version"):
                    consumer_script.run_consumer_validation(feed, expected_version="0.0.0-ci-test")
                mock_call.assert_not_called()

            # Remove one candidate archive: must fail closed before invoking product_validation.py.
            (feed / "Hexalith.Memories.Contracts.1.0.0.nupkg").unlink()
            with mock.patch.object(consumer_script.subprocess, "call") as mock_call:
                self.assertEqual(1, consumer_script.main([str(feed)]))
                mock_call.assert_not_called()

    def test_builds_product_validation_rejects_missing_candidate_and_enforces_exclusive_mapping(self) -> None:
        _, rows = product_validation.load_existing_feed_contract(REPO_ROOT, CONTRACT_RELPATH)
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            source_feed = root / "source"
            private_feed = root / "private"
            source_feed.mkdir()
            private_feed.mkdir()
            create_synthetic_feed(source_feed, version="1.0.0", omit_ids={"Hexalith.Memories.Contracts"})

            with self.assertRaisesRegex(
                product_validation.ValidationError,
                "existing feed differs from the manifest and expected version",
            ):
                product_validation.copy_existing_feed(source_feed, private_feed, rows, "1.0.0")

            # Verify exclusive candidate mapping isolates all 10 IDs from nuget.org fallback.
            config_path = root / "NuGet.Config"
            product_validation.consumer_config(
                config_path,
                private_feed,
                rows,
                BUILDS_NUGET_CONFIG,
                "A" * 64,
                exclusive=True,
            )
            doc = ET.parse(config_path).getroot()
            candidate_patterns = {
                node.get("pattern")
                for node in doc.findall("./packageSourceMapping/packageSource[@key='candidate']/package")
            }
            self.assertEqual({row["id"] for row in rows}, candidate_patterns)


if __name__ == "__main__":
    unittest.main()
