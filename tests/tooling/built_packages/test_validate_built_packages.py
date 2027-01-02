"""Product-only package and container inventory contract tests."""

from __future__ import annotations

from concurrent.futures import ThreadPoolExecutor
import json
import os
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(REPO_ROOT / "tools"))

import validate_built_packages as validator  # noqa: E402


CANONICAL_PACKAGES = REPO_ROOT / "tools" / "release-packages.json"
CANONICAL_CONTAINERS = REPO_ROOT / "tools" / "release-containers.json"


def create_package_set(
    directory: Path,
    *,
    version: str = "1.2.3",
    mcp_dependency_id: str | None = "Hexalith.Memories.ServiceDefaults",
    mcp_dependency_version: str | None = None,
    mcp_dependency_range: str | None = None,
    redis_dependency_id: str | None = None,
    service_defaults_prerelease_dependency_id: str | None = None,
    service_defaults_internal_dependency_version: str | None = None,
    empty_field_for_contracts: str | None = None,
    duplicate_id: str | None = None,
) -> set[str]:
    inventory = json.loads(CANONICAL_PACKAGES.read_text(encoding="utf-8"))
    package_ids = [item["id"] for item in inventory["packages"]]

    for package_id in package_ids:
        dependency_rows: list[str] = []
        if package_id == "Hexalith.Memories.Mcp" and mcp_dependency_id is not None:
            dep_ver = mcp_dependency_version or version
            dep_range = mcp_dependency_range or f"[{dep_ver}, )"
            dependency_rows.append(
                f'        <dependency id="{mcp_dependency_id}" version="{dep_range}" />'
            )
        if package_id == "Hexalith.Memories.Redis" and redis_dependency_id is not None:
            dependency_rows.append(
                f'        <dependency id="{redis_dependency_id}" version="[{version}, )" />'
            )
        if package_id == "Hexalith.Memories.ServiceDefaults" and service_defaults_internal_dependency_version:
            dependency_rows.append(
                '        <dependency id="Hexalith.Memories.Contracts" '
                f'version="[{service_defaults_internal_dependency_version}, )" />'
            )
        if (
            package_id == "Hexalith.Memories.ServiceDefaults"
            and service_defaults_prerelease_dependency_id is not None
        ):
            dependency_rows.append(
                f'        <dependency id="{service_defaults_prerelease_dependency_id}" version="[1.0.0-preview.1, )" />'
            )

        dependencies = ""
        if dependency_rows:
            dependencies = (
                "\n    <dependencies>\n"
                '      <group targetFramework="net10.0">\n'
                + "\n".join(dependency_rows)
                + "\n      </group>\n"
                "    </dependencies>"
            )

        fields = {
            "description": "Test package",
            "authors": "ITANEO",
            "license": "MIT",
            "projectUrl": "https://github.com/Hexalith/Hexalith.Memories",
            "repositoryUrl": "https://github.com/Hexalith/Hexalith.Memories",
            "tags": "hexalith memories test",
            "readme": "README.md",
        }
        if package_id == "Hexalith.Memories.Contracts" and empty_field_for_contracts is not None:
            fields[empty_field_for_contracts] = ""

        nuspec = f"""<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
  <metadata>
    <id>{package_id}</id>
    <version>{version}</version>
    <authors>{fields["authors"]}</authors>
    <license type="expression">{fields["license"]}</license>
    <projectUrl>{fields["projectUrl"]}</projectUrl>
    <description>{fields["description"]}</description>
    <tags>{fields["tags"]}</tags>
    <repository type="git" url="{fields["repositoryUrl"]}" />
    <readme>{fields["readme"]}</readme>{dependencies}
  </metadata>
</package>
"""
        package_path = directory / f"{package_id}.{version}.nupkg"
        with zipfile.ZipFile(package_path, "w") as archive:
            archive.writestr(f"{package_id}.nuspec", nuspec)
            archive.writestr("README.md", "# Test package\n")
        if duplicate_id == package_id:
            dup_path = directory / f"{package_id}.{version}-duplicate.nupkg"
            with zipfile.ZipFile(dup_path, "w") as archive:
                archive.writestr(f"{package_id}.nuspec", nuspec)
                archive.writestr("README.md", "# Test package\n")

    return set(package_ids)


class BuiltPackagesContractTests(unittest.TestCase):
    def test_canonical_package_and_container_inventories_validate(self) -> None:
        packages = validator.validate_inventory(REPO_ROOT, CANONICAL_PACKAGES)
        images = validator.validate_container_inventory(REPO_ROOT, CANONICAL_CONTAINERS)
        self.assertEqual(10, len(packages))
        self.assertEqual(5, len(images))

    def test_access_telemetry_contracts_is_packable_only_for_private_candidates(self) -> None:
        name = "Hexalith.Memories.AccessTelemetry.Contracts"
        contracts = f"src/{name}/{name}.csproj"
        inventory = json.loads(CANONICAL_PACKAGES.read_text(encoding="utf-8"))
        self.assertIn(contracts, inventory["nonPackableProjects"])

        cases = [(contracts, flag, "false") for flag in (None, "false", "1")]
        cases.append((contracts, "true", "true"))
        cases.extend((path, "true", "false") for path in inventory["nonPackableProjects"] if path != contracts)
        env = os.environ.copy()
        env.pop("HexalithCandidatePackages", None)
        env["DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER"] = "1"
        env["MSBUILDDISABLENODEREUSE"] = "1"
        def _eval_case(case: tuple[str, str | None, str]) -> tuple[tuple[str, str | None, str], str]:
            project, flag, _expected = case
            command = [
                "dotnet", "msbuild", project, "-nologo", "-m:1", "-nr:false", "-p:Configuration=Release",
                "-getProperty:IsPackable",
            ]
            if flag is not None:
                command.append(f"-p:HexalithCandidatePackages={flag}")
            actual = subprocess.check_output(command, cwd=REPO_ROOT, env=env, text=True, timeout=30)
            return case, actual.strip().lower()

        with ThreadPoolExecutor(max_workers=4) as executor:
            results = list(executor.map(_eval_case, cases))
        for (project, flag, expected), actual in results:
            with self.subTest(project=project, candidate=flag):
                self.assertEqual(expected, actual)

    def test_synthetic_repo_enforces_unconditional_is_packable_and_complete_src_inventory(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            packable_proj = root / "src" / "Hexalith.Memories.Alpha" / "Hexalith.Memories.Alpha.csproj"
            packable_proj.parent.mkdir(parents=True)
            packable_proj.write_text(
                "<Project><PropertyGroup><IsPackable>true</IsPackable></PropertyGroup></Project>",
                encoding="utf-8",
            )
            non_packable_proj = root / "src" / "Hexalith.Memories.Host" / "Hexalith.Memories.Host.csproj"
            non_packable_proj.parent.mkdir(parents=True)
            non_packable_proj.write_text(
                "<Project><PropertyGroup><IsPackable>false</IsPackable></PropertyGroup></Project>",
                encoding="utf-8",
            )
            inventory = root / "release-packages.json"
            inventory.write_text(
                json.dumps(
                    {
                        "packages": [
                            {
                                "id": "Hexalith.Memories.Alpha",
                                "project": "src/Hexalith.Memories.Alpha/Hexalith.Memories.Alpha.csproj",
                            }
                        ],
                        "nonPackableProjects": [
                            "src/Hexalith.Memories.Host/Hexalith.Memories.Host.csproj",
                        ],
                    }
                ),
                encoding="utf-8",
            )
            self.assertEqual(1, len(validator.validate_inventory(root, inventory)))

            # Conditional <IsPackable> must fail closed.
            non_packable_proj.write_text(
                '<Project><PropertyGroup Condition="true"><IsPackable>false</IsPackable></PropertyGroup></Project>',
                encoding="utf-8",
            )
            with self.assertRaisesRegex(ValueError, "conditional <IsPackable>"):
                validator.validate_inventory(root, inventory)

            # Undeclared src project must fail closed.
            non_packable_proj.write_text(
                "<Project><PropertyGroup><IsPackable>false</IsPackable></PropertyGroup></Project>",
                encoding="utf-8",
            )
            extra_proj = root / "src" / "Hexalith.Memories.Extra" / "Hexalith.Memories.Extra.csproj"
            extra_proj.parent.mkdir(parents=True)
            extra_proj.write_text("<Project />", encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "undeclared="):
                validator.validate_inventory(root, inventory)

    def test_synthetic_repo_enforces_container_inventory_and_platforms(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            proj = root / "src" / "Hexalith.Memories.Server" / "Hexalith.Memories.Server.csproj"
            proj.parent.mkdir(parents=True)
            proj.write_text(
                "<Project><PropertyGroup>"
                "<EnableContainer>true</EnableContainer>"
                "<ContainerRepository>memories</ContainerRepository>"
                "</PropertyGroup></Project>",
                encoding="utf-8",
            )
            inv = root / "release-containers.json"
            inv.write_text(
                json.dumps(
                    {
                        "platforms": ["linux/amd64", "linux/arm64"],
                        "images": [
                            {
                                "name": "server",
                                "project": "src/Hexalith.Memories.Server/Hexalith.Memories.Server.csproj",
                                "repository": "memories",
                            }
                        ],
                    }
                ),
                encoding="utf-8",
            )
            self.assertEqual(1, len(validator.validate_container_inventory(root, inv)))

            # Wrong repository fails closed.
            proj.write_text(
                "<Project><PropertyGroup>"
                "<EnableContainer>true</EnableContainer>"
                "<ContainerRepository>wrong-repo</ContainerRepository>"
                "</PropertyGroup></Project>",
                encoding="utf-8",
            )
            with self.assertRaisesRegex(ValueError, "ContainerRepository"):
                validator.validate_container_inventory(root, inv)

            # Single-platform inventory fails closed.
            proj.write_text(
                "<Project><PropertyGroup>"
                "<EnableContainer>true</EnableContainer>"
                "<ContainerRepository>memories</ContainerRepository>"
                "</PropertyGroup></Project>",
                encoding="utf-8",
            )
            inv.write_text(
                json.dumps(
                    {
                        "platforms": ["linux/amd64"],
                        "images": [
                            {
                                "name": "server",
                                "project": "src/Hexalith.Memories.Server/Hexalith.Memories.Server.csproj",
                                "repository": "memories",
                            }
                        ],
                    }
                ),
                encoding="utf-8",
            )
            with self.assertRaisesRegex(ValueError, "platforms"):
                validator.validate_container_inventory(root, inv)

    def test_valid_nupkg_set_passes(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            pkg_dir = Path(temp)
            expected = create_package_set(pkg_dir)
            validator.validate_nupkgs(pkg_dir, expected, "1.2.3")

    def test_mcp_service_defaults_dependency_rules(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            pkg_dir = Path(temp)
            expected = create_package_set(pkg_dir, mcp_dependency_version="1.2.2")
            with self.assertRaisesRegex(ValueError, "must match '1.2.3'"):
                validator.validate_nupkgs(pkg_dir, expected, "1.2.3")

        with tempfile.TemporaryDirectory() as temp:
            pkg_dir = Path(temp)
            expected = create_package_set(pkg_dir, mcp_dependency_range="[1.2.3, 2.0.0)")
            with self.assertRaisesRegex(ValueError, "must match '1.2.3'"):
                validator.validate_nupkgs(pkg_dir, expected, "1.2.3")

        with tempfile.TemporaryDirectory() as temp:
            pkg_dir = Path(temp)
            expected = create_package_set(pkg_dir, mcp_dependency_id=None)
            with self.assertRaisesRegex(ValueError, "ServiceDefaults exactly once"):
                validator.validate_nupkgs(pkg_dir, expected, "1.2.3")

    def test_redis_must_have_zero_internal_dependencies(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            pkg_dir = Path(temp)
            expected = create_package_set(pkg_dir, redis_dependency_id="Hexalith.Memories.Contracts")
            with self.assertRaisesRegex(ValueError, "must not reference internal packages"):
                validator.validate_nupkgs(pkg_dir, expected, "1.2.3")

    def test_service_defaults_prerelease_allowlist_and_internal_dependency(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            pkg_dir = Path(temp)
            expected = create_package_set(
                pkg_dir,
                service_defaults_prerelease_dependency_id="OpenTelemetry.Instrumentation.StackExchangeRedis",
            )
            validator.validate_nupkgs(pkg_dir, expected, "1.2.3")

        with tempfile.TemporaryDirectory() as temp:
            pkg_dir = Path(temp)
            expected = create_package_set(
                pkg_dir,
                service_defaults_prerelease_dependency_id="Some.Unexpected.Prerelease",
            )
            with self.assertRaisesRegex(ValueError, "unexpected prerelease dependencies"):
                validator.validate_nupkgs(pkg_dir, expected, "1.2.3")

        with tempfile.TemporaryDirectory() as temp:
            pkg_dir = Path(temp)
            expected = create_package_set(
                pkg_dir,
                version="1.2.3-preview.1",
                service_defaults_internal_dependency_version="1.2.3-preview.1",
            )
            validator.validate_nupkgs(pkg_dir, expected, "1.2.3-preview.1")

    def test_duplicate_package_id_and_empty_metadata_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            pkg_dir = Path(temp)
            expected = create_package_set(pkg_dir, duplicate_id="Hexalith.Memories.Contracts")
            with self.assertRaisesRegex(ValueError, "duplicate generated package IDs"):
                validator.validate_nupkgs(pkg_dir, expected, "1.2.3")

        with tempfile.TemporaryDirectory() as temp:
            pkg_dir = Path(temp)
            expected = create_package_set(pkg_dir, empty_field_for_contracts="description")
            with self.assertRaisesRegex(ValueError, "empty nuspec metadata 'description'"):
                validator.validate_nupkgs(pkg_dir, expected, "1.2.3")


if __name__ == "__main__":
    unittest.main()
