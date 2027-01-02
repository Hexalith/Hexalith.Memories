"""Evaluate the real native host edges for the explicit published qualification profile."""
from concurrent.futures import ThreadPoolExecutor
import json
import os
import subprocess
import unittest
from pathlib import Path

ROOT = Path(os.environ.get("MEMORIES_HOST_PROFILE_ROOT", Path(__file__).resolve().parents[3]))
PROJECTS = {
    "Server": {"Hexalith.Memories.Contracts", "Hexalith.Memories.EventStore", "Hexalith.Memories.ServiceDefaults", "Hexalith.Memories.Telemetry"},
    "DomainService": {"Hexalith.Memories.EventStore", "Hexalith.Memories.EventStoreExtensions"},
}


class PublishedHostProfileTests(unittest.TestCase):
    def evaluate(self, name, profile=None, publishing=False, source=False, version="3.0.13", validate=False):
        project = ROOT / "src" / ("Hexalith.Memories." + name) / ("Hexalith.Memories." + name + ".csproj")
        args = ["dotnet", "msbuild", str(project), "-nologo", "-m:1", "-nr:false", "-p:HexalithEventStoreVersion=5.3.1",
                "-p:HexalithMemoriesVersion=" + version, "-p:IsPublishing=" + str(publishing).lower(),
                "-p:HexalithEventStoreFromSource=" + str(source).lower(), "-p:HexalithEventStoreRoot=/uninitialized-sdk-owner",
                "-getProperty:MemoriesPublishedHostedTestProfile", "-getItem:ProjectReference,PackageReference,PackageVersion"]
        if profile is not None: args.append("-p:HexalithUsePublishedSdkForHostedTests=" + str(profile).lower())
        if validate: args.append("-target:ValidatePublishedHostedTestProfile")
        env = os.environ.copy()
        env["DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER"] = "1"
        env["MSBUILDDISABLENODEREUSE"] = "1"
        result = subprocess.run(args, cwd=ROOT, env=env, capture_output=True, text=True, timeout=30)
        return result

    def test_actual_source_package_and_publish_edges_are_explicit(self):
        cases = [
            (name, own, profile, publishing, source)
            for name, own in PROJECTS.items()
            for profile, publishing, source in [
                (None, False, False),
                (False, False, False),
                (True, False, False),
                (True, True, False),
                (None, False, True),
                (True, False, True),
            ]
        ]
        with ThreadPoolExecutor(max_workers=4) as executor:
            results = list(
                executor.map(
                    lambda c: self.evaluate(c[0], c[2], c[3], c[4]),
                    cases,
                )
            )
        for (name, own, profile, publishing, source), result in zip(cases, results, strict=True):
            with self.subTest(name=name, profile=profile, publishing=publishing, source=source):
                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                document = json.loads(result.stdout)
                references = document["Items"]
                projects = {Path(item["Identity"].replace("\\", "/")).stem for item in references.get("ProjectReference", [])}
                packages = {item["Identity"] for item in references.get("PackageReference", [])}
                selected = profile is True and not publishing
                if selected:
                    self.assertFalse(projects & own)
                    self.assertTrue(own.issubset(packages))
                    self.assertFalse(any(item.startswith("Hexalith.EventStore.") for item in projects))
                    self.assertIn("Hexalith.EventStore.DomainService", packages)
                    versions = {item["Identity"]: item["Version"] for item in references["PackageVersion"]}
                    self.assertTrue(all(versions[package] == "3.0.13" for package in own))
                    if name == "DomainService": self.assertIn("Hexalith.Memories.EventStoreExtensions", packages)
                else:
                    self.assertTrue(own.issubset(projects))
                    self.assertFalse(packages & own)
                    if source: self.assertIn("Hexalith.EventStore.DomainService", projects)
                if name == "Server": self.assertIn("Hexalith.Memories.AccessTelemetry.Contracts", projects)

    def test_actual_version_guard_refuses_unavailable_owner_cohort(self):
        cases = []
        for name in PROJECTS:
            for version in ("3.0.12", "0.0.0", ""):
                cases.append((name, False, version, False))
            cases.append((name, False, "3.0.13", True))
            cases.append((name, True, "3.0.12", True))
        with ThreadPoolExecutor(max_workers=4) as executor:
            results = list(
                executor.map(
                    lambda c: self.evaluate(c[0], True, publishing=c[1], version=c[2], validate=True),
                    cases,
                )
            )
        for (name, publishing, version, expect_zero), result in zip(cases, results, strict=True):
            with self.subTest(name=name, publishing=publishing, version=version):
                if expect_zero:
                    self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                else:
                    self.assertNotEqual(0, result.returncode)


if __name__ == "__main__":
    unittest.main(verbosity=2)
