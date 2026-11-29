import json
import hashlib
import os
import shutil
import subprocess
import sys
import tempfile
import textwrap
import unittest
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parents[3]
PUBLISH_SCRIPT = REPO_ROOT / "tools" / "publish-release.ps1"
PACK_SCRIPT = REPO_ROOT / "tools" / "pack-release.ps1"
VERSION = "1.2.3-test.1"
PUBLICATION_CREDENTIALS = (
    "GITHUB_TOKEN", "GH_TOKEN", "CR_PAT", "NUGET_API_KEY",
    "HEXALITH_ZOT_USERNAME", "HEXALITH_ZOT_API_KEY",
    "ACTIONS_ID_TOKEN_REQUEST_TOKEN", "ACTIONS_ID_TOKEN_REQUEST_URL",
)


def write_executable(path: Path, content: str) -> None:
    path.write_text(content, encoding="utf-8")
    os.chmod(path, 0o755)


def write_fake_pwsh(directory: Path) -> None:
    script = directory / "fake_pwsh.py"
    script.write_text(
        textwrap.dedent(
            """
            import json
            import os
            import sys
            from pathlib import Path

            args = sys.argv[1:]
            try:
                script_path = Path(args[args.index("-File") + 1]).name
            except (ValueError, IndexError):
                print(f"unexpected pwsh arguments: {args}", file=sys.stderr)
                sys.exit(97)

            with open(os.environ["FAKE_ORCHESTRATION_LOG"], "a", encoding="utf-8") as log:
                credentials = [name for name in os.environ.get("FAKE_PUBLICATION_CREDENTIALS", "").split(",") if name in os.environ]
                log.write(json.dumps({"command": "pwsh", "script": script_path, "args": args,
                                      "credentials": credentials, "registry": os.environ.get("HEXALITH_ZOT_REGISTRY")}) + "\\n")

            def argument(name: str, default: str) -> str:
                try:
                    return args[args.index(name) + 1]
                except (ValueError, IndexError):
                    return default

            def write_summary(path: Path, artifact_kind: str, status: str, family: str) -> None:
                path.parent.mkdir(parents=True, exist_ok=True)
                failed = [] if status == "succeeded" else [{"package": family, "exitCode": 42, "error": f"{family} synthetic failure"}]
                pushed = [f"{family}-member"] if status in {"succeeded", "partial-publish"} else []
                path.write_text(
                    json.dumps(
                        {
                            "schemaVersion": 1,
                            "artifactKind": artifact_kind,
                            "status": status,
                            "version": os.environ["FAKE_RELEASE_VERSION"],
                            "packageDirectory": str(path.parent),
                            "source": "synthetic",
                            "pushed": pushed,
                            "failed": failed,
                            "notAttempted": [],
                        }
                    ),
                    encoding="utf-8",
                )

            if script_path == "validate-release-packages.ps1":
                if "-PackageDirectory" in args and os.environ.get("FAKE_PACKAGE_VALIDATION_STATUS") == "failed":
                    sys.exit(42)
                sys.exit(0)

            if script_path == "publish-nuget.ps1":
                package_directory = Path(argument("-PackageDirectory", "artifacts/packages/release"))
                if not package_directory.is_absolute():
                    package_directory = Path.cwd() / package_directory
                status = os.environ.get("FAKE_NUGET_STATUS", "succeeded")
                write_summary(package_directory / "publish-summary.json", "nuget-packages", status, "nuget")
                sys.exit(0 if status == "succeeded" else 42)

            if script_path == "publish-containers.ps1":
                output = Path(argument("-OutputDirectory", "artifacts/containers/release"))
                if not output.is_absolute():
                    output = Path.cwd() / output
                output.mkdir(parents=True, exist_ok=True)
                if os.environ.get("FAKE_REAL_PACKAGE_IDENTITY"):
                    identity = Path.cwd() / "artifacts/release/container-evidence/identity.json"
                    identity.parent.mkdir(parents=True, exist_ok=True)
                    identity.write_text(json.dumps({"version": os.environ["FAKE_RELEASE_VERSION"], "sourceSha": "a" * 40, "setSha256": "b" * 64}))
                is_push = "-Push" in args
                if is_push:
                    status = os.environ.get("FAKE_CONTAINER_STATUS", "succeeded")
                    write_summary(output / "publish-summary.json", "container-images", status, "container")
                    sys.exit(0 if status == "succeeded" else 43)

                (output / "server.tar.gz").write_bytes(b"server")
                (output / "mcp.tar.gz").write_bytes(b"mcp")
                (output / "access-telemetry.tar.gz").write_bytes(b"access-telemetry")
                (output / "access-telemetry-clock.tar.gz").write_bytes(b"access-telemetry-clock")
                (output / "production-deployment.yaml").write_text(
                    "kind: List\\nreleaseVersion: " + os.environ["FAKE_RELEASE_VERSION"] + "\\n",
                    encoding="utf-8",
                )
                write_summary(output / "build-summary.json", "container-images", "succeeded", "container")
                sys.exit(0)

            print(f"unexpected child script: {script_path}", file=sys.stderr)
            sys.exit(98)
            """
        ).strip()
        + "\n",
        encoding="utf-8",
    )
    write_executable(
        directory / "pwsh",
        f'#!/usr/bin/env sh\nexec "{sys.executable}" "{script}" "$@"\n',
    )
    (directory / "pwsh.cmd").write_text(
        f'@echo off\r\n"{sys.executable}" "{script}" %*\r\n',
        encoding="utf-8",
    )


def write_fake_dotnet(directory: Path) -> None:
    script = directory / "fake_dotnet.py"
    script.write_text(
        textwrap.dedent(
            """
            import json
            import os
            import sys
            from pathlib import Path
            import zipfile

            args = sys.argv[1:]
            if args and args[0].endswith("pwsh.dll"):
                real_dotnet = os.environ["REAL_DOTNET"]
                os.execv(real_dotnet, [real_dotnet] + args)
            with open(os.environ["FAKE_ORCHESTRATION_LOG"], "a", encoding="utf-8") as log:
                credentials = [name for name in os.environ.get("FAKE_PUBLICATION_CREDENTIALS", "").split(",") if name in os.environ]
                log.write(json.dumps({"command": "dotnet", "args": args, "credentials": credentials}) + "\\n")
            if args[0] == os.environ.get("FAKE_DOTNET_FAILURE"):
                print(f"{args[0]} stdout diagnostic")
                print(f"{args[0]} stderr diagnostic", file=sys.stderr)
                sys.exit(42)
            if args[0] == "pack" and os.environ.get("FAKE_REAL_PACKAGE_IDENTITY"):
                inventory = json.loads(Path("tools/release-packages.json").read_text())["packages"]
                package = next(item for item in inventory if item["project"] == args[1])
                package_id, version = package["id"], os.environ["FAKE_RELEASE_VERSION"]
                path = Path(args[args.index("--output") + 1]) / f"{package_id}.{version}.nupkg"
                with zipfile.ZipFile(path, "w") as output:
                    output.writestr(package_id + ".nuspec", f"<package><metadata><id>{package_id}</id><version>{version}</version></metadata></package>")
                    output.writestr("lib/net11.0/fixture.dll", package_id)
            sys.exit(0)
            """
        ).strip()
        + "\n",
        encoding="utf-8",
    )
    write_executable(
        directory / "dotnet",
        f'#!/usr/bin/env sh\nexec "{sys.executable}" "{script}" "$@"\n',
    )


def make_environment(
    root: Path,
    *,
    nuget_status: str = "succeeded",
    container_status: str = "succeeded",
    package_validation_status: str = "succeeded",
) -> tuple[dict[str, str], Path]:
    fake_bin = root / "bin"
    fake_bin.mkdir()
    write_fake_pwsh(fake_bin)
    write_fake_dotnet(fake_bin)
    python = fake_bin / "fake_python.py"
    python.write_text(
        "import json, os, sys\n"
        "with open(os.environ['FAKE_ORCHESTRATION_LOG'], 'a') as log:\n"
        "    log.write(json.dumps({'command': 'python3', 'args': sys.argv[1:]}) + '\\n')\n"
        "if '--phase' in sys.argv and sys.argv[sys.argv.index('--phase') + 1] == 'package-identity' and os.environ.get('FAKE_REAL_PACKAGE_IDENTITY'):\n"
        "    if os.environ.get('FAKE_PACKAGE_IDENTITY_EXIT'): sys.exit(int(os.environ['FAKE_PACKAGE_IDENTITY_EXIT']))\n"
        "    os.execv(sys.executable, [sys.executable, *sys.argv[1:]])\n"
        "sys.exit(int(os.environ.get('FAKE_AUTHORIZATION_EXIT' if '--phase' in sys.argv else 'FAKE_EVIDENCE_EXIT', '0')))\n",
        encoding="utf-8",
    )
    write_executable(fake_bin / "python3", f'#!/usr/bin/env sh\nexec "{sys.executable}" "{python}" "$@"\n')
    log_path = root / "orchestration.jsonl"
    env = os.environ.copy()
    env["PATH"] = str(fake_bin) + os.pathsep + env["PATH"]
    env["REAL_DOTNET"] = shutil.which("dotnet") or "dotnet"
    env["FAKE_ORCHESTRATION_LOG"] = str(log_path)
    env["FAKE_RELEASE_VERSION"] = VERSION
    env["FAKE_NUGET_STATUS"] = nuget_status
    env["FAKE_CONTAINER_STATUS"] = container_status
    env["FAKE_PACKAGE_VALIDATION_STATUS"] = package_validation_status
    env["FAKE_PWSH"] = str(fake_bin / "pwsh")
    return env, log_path


def read_log(path: Path) -> list[dict[str, object]]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines()]


class ReleaseOrchestrationTests(unittest.TestCase):
    def test_evidence_failure_preserves_completed_side_effects_and_marks_aggregate_partial(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            env, log_path = make_environment(root)
            env["FAKE_EVIDENCE_EXIT"] = "47"
            packages, containers, summaries = root / "packages", root / "containers", root / "summaries"
            deployment = root / "deployment.yaml"
            result = subprocess.run(
                [shutil.which("pwsh") or "pwsh", "-NoLogo", "-NoProfile", "-File", str(PUBLISH_SCRIPT),
                 "-Version", VERSION, "-PackageDirectory", str(packages), "-ContainerOutputDirectory", str(containers),
                 "-SummaryDirectory", str(summaries), "-DeploymentPath", str(deployment), "-PowerShellExecutable", env["FAKE_PWSH"]],
                cwd=REPO_ROOT, env=env, capture_output=True, text=True, check=False,
            )
            self.assertNotEqual(0, result.returncode)
            summary = json.loads((summaries / "publish-summary.json").read_text(encoding="utf-8-sig"))
            self.assertEqual("partial-publish", summary["status"])
            self.assertEqual("incomplete", summary["evidenceStatus"])
            self.assertEqual(2, len(summary["pushed"]))
            self.assertTrue(all(family["status"] == "succeeded" for family in summary["families"]))
            self.assertEqual(["release evidence"], [failure["package"] for failure in summary["failed"]])
            self.assertEqual(47, summary["failed"][0]["exitCode"])
            call = next(call for call in read_log(log_path) if call["command"] == "python3" and any("archive-release-evidence.py" in argument for argument in call["args"]))
            for option, path in (("--container-directory", containers), ("--package-directory", packages), ("--summary-directory", summaries), ("--deployment-path", deployment)):
                self.assertEqual(str(path), call["args"][call["args"].index(option) + 1])
            self.assertEqual(str(summaries / "hexalith-memories-release-evidence.tar.gz"), call["args"][call["args"].index("--output") + 1])

    def test_failed_frozen_authorization_refuses_both_families_and_retains_aggregate(self) -> None:
        for registry, expected_source in ((None, "NuGet and registry.hexalith.com"), ("registry.fixture.test", "NuGet and registry.fixture.test")):
            with self.subTest(registry=registry), tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                env, log_path = make_environment(root)
                env["FAKE_AUTHORIZATION_EXIT"] = "42"
                env.pop("HEXALITH_ZOT_REGISTRY", None)
                if registry is not None:
                    env["HEXALITH_ZOT_REGISTRY"] = registry
                summary_directory = root / "release"
                result = subprocess.run(
                    [shutil.which("pwsh") or "pwsh", "-NoLogo", "-NoProfile", "-File", str(PUBLISH_SCRIPT),
                     "-Version", VERSION, "-SummaryDirectory", str(summary_directory), "-PowerShellExecutable", env["FAKE_PWSH"]],
                    cwd=REPO_ROOT, env=env, capture_output=True, text=True, check=False,
                )
                self.assertNotEqual(0, result.returncode)
                calls = read_log(log_path)
                self.assertEqual(["python3"], [call["command"] for call in calls])
                self.assertIn("authorize", calls[0]["args"])
                summary = json.loads((summary_directory / "publish-summary.json").read_text(encoding="utf-8-sig"))
                self.assertEqual("publish-failed", summary["status"])
                self.assertEqual(2, len(summary["notAttempted"]))
                self.assertTrue(all(family["status"] == "not-attempted" for family in summary["families"]))
                # No container summary exists, so the aggregate names the registry the contract would use.
                self.assertEqual(expected_source, summary["source"])

    def test_publish_release_attempts_both_families_and_writes_aggregate_partial_state(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            env, log_path = make_environment(root, nuget_status="publish-failed", container_status="succeeded")
            env["GITHUB_RUN_ID"] = "304"
            package_directory = root / "packages"
            container_directory = root / "containers"
            summary_directory = root / "release"

            result = subprocess.run(
                [
                    shutil.which("pwsh") or "pwsh", "-NoLogo", "-NoProfile", "-File", str(PUBLISH_SCRIPT),
                    "-Version", VERSION,
                    "-PackageDirectory", str(package_directory),
                    "-ContainerOutputDirectory", str(container_directory),
                    "-SummaryDirectory", str(summary_directory),
                    "-PowerShellExecutable", env["FAKE_PWSH"],
                ],
                cwd=REPO_ROOT,
                env=env,
                capture_output=True,
                text=True,
                check=False,
            )

            self.assertNotEqual(0, result.returncode)
            scripts = [entry["script"] for entry in read_log(log_path) if entry["command"] == "pwsh"]
            self.assertEqual(["publish-nuget.ps1", "publish-containers.ps1"], scripts)
            summary_path = summary_directory / "publish-summary.json"
            summary = json.loads(summary_path.read_text(encoding="utf-8-sig"))
            self.assertEqual("partial-publish", summary["status"])
            self.assertEqual(["NuGet packages", "container images"], [family["name"] for family in summary["families"]])
            self.assertTrue(any("NuGet packages" in failure["package"] for failure in summary["failed"]))
            self.assertIn("dispatch Recover Partial Release from main with version", summary["recovery"])
            self.assertIn("release-run-id", summary["recovery"])
            self.assertIn(f"version {VERSION} and release-run-id 304", summary["recovery"])
            self.assertIn("production approval", summary["recovery"])

    def test_publish_release_requires_both_families_for_success(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            env, _ = make_environment(root, nuget_status="succeeded", container_status="publish-failed")
            package_directory = root / "packages"
            container_directory = root / "containers"
            summary_directory = root / "release"

            result = subprocess.run(
                [
                    shutil.which("pwsh") or "pwsh", "-NoLogo", "-NoProfile", "-File", str(PUBLISH_SCRIPT),
                    "-Version", VERSION,
                    "-PackageDirectory", str(package_directory),
                    "-ContainerOutputDirectory", str(container_directory),
                    "-SummaryDirectory", str(summary_directory),
                    "-PowerShellExecutable", env["FAKE_PWSH"],
                ],
                cwd=REPO_ROOT,
                env=env,
                capture_output=True,
                text=True,
                check=False,
            )

            self.assertNotEqual(0, result.returncode)
            summary = json.loads((summary_directory / "publish-summary.json").read_text(encoding="utf-8-sig"))
            self.assertEqual("partial-publish", summary["status"])

    def test_pack_release_prebuilds_containers_and_copies_versioned_deployment_asset(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            env, log_path = make_environment(root)
            env.update({name: "synthetic-" + name for name in PUBLICATION_CREDENTIALS})
            env.update(
                FAKE_PUBLICATION_CREDENTIALS=",".join(PUBLICATION_CREDENTIALS),
                HEXALITH_ZOT_REGISTRY="registry.test",
            )
            # Execute the real producer and identity CLI in an isolated source root;
            # only SDK compilation/container generation are controlled boundaries.
            tools = root / "source/tools"
            tools.mkdir(parents=True)
            for name in ("pack-release.ps1", "container-publication-contract.py", "release-packages.json"):
                shutil.copyfile(REPO_ROOT / "tools" / name, tools / name)
            env["FAKE_REAL_PACKAGE_IDENTITY"] = "1"
            package_output = root / "packages"
            container_output = root / "containers"
            deployment_output = root / "deployment" / "hexalith-memories-production.yaml"

            result = subprocess.run(
                [
                    shutil.which("pwsh") or "pwsh",
                    "-NoLogo",
                    "-NoProfile",
                    "-File",
                    str(tools / "pack-release.ps1"),
                    "-Version",
                    VERSION,
                    "-OutputDirectory",
                    str(package_output),
                    "-ContainerOutputDirectory",
                    str(container_output),
                    "-DeploymentOutputPath",
                    str(deployment_output),
                    "-PowerShellExecutable",
                    env["FAKE_PWSH"],
                ],
                cwd=REPO_ROOT,
                env=env,
                capture_output=True,
                text=True,
                check=False,
            )

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertGreater((container_output / "server.tar.gz").stat().st_size, 0)
            self.assertGreater((container_output / "mcp.tar.gz").stat().st_size, 0)
            self.assertGreater((container_output / "access-telemetry.tar.gz").stat().st_size, 0)
            self.assertGreater((container_output / "access-telemetry-clock.tar.gz").stat().st_size, 0)
            self.assertEqual(
                (container_output / "production-deployment.yaml").read_text(encoding="utf-8"),
                deployment_output.read_text(encoding="utf-8"),
            )
            entries = read_log(log_path)
            build_calls = [entry for entry in entries if entry["command"] == "dotnet"]
            self.assertEqual(["build"] + ["pack"] * 10, [entry["args"][0] for entry in build_calls])
            for entry in build_calls:
                self.assertEqual([], entry["credentials"])
                self.assertIn("--disable-build-servers", entry["args"])
            child_scripts = [entry["script"] for entry in entries if entry["command"] == "pwsh"]
            self.assertIn("publish-containers.ps1", child_scripts)
            publish_call = next(entry for entry in entries if entry.get("script") == "publish-containers.ps1")
            # The container orchestrator has a trusted source and destination verifier.
            self.assertEqual(list(PUBLICATION_CREDENTIALS), publish_call["credentials"])
            self.assertEqual("registry.test", publish_call["registry"])
            self.assertNotIn("-Push", publish_call["args"])
            # Release preparation always builds through the five-image publication contract.
            self.assertIn("-PublicationContract", publish_call["args"])
            self.assertEqual(str(container_output), publish_call["args"][publish_call["args"].index("-OutputDirectory") + 1])
            identity = json.loads((root / "source/artifacts/release/package-identity.json").read_text())
            self.assertEqual((VERSION, "a" * 40, "b" * 64), tuple(identity[key] for key in ("version", "sourceSha", "setSha256")))
            expected = {item["id"] for item in json.loads((tools / "release-packages.json").read_text())["packages"]}
            self.assertEqual(expected, {item["id"] for item in identity["packages"]})
            self.assertEqual(10, len(identity["packages"]))
            for record in identity["packages"]:
                path = package_output / record["file"]
                self.assertEqual(path.stat().st_size, record["size"])
                self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(), record["sha256"])

    def test_pack_release_refuses_failed_real_identity_emission(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            env, _ = make_environment(root)
            tools = root / "source/tools"
            tools.mkdir(parents=True)
            for name in ("pack-release.ps1", "container-publication-contract.py", "release-packages.json"):
                shutil.copyfile(REPO_ROOT / "tools" / name, tools / name)
            env.update(FAKE_REAL_PACKAGE_IDENTITY="1", FAKE_PACKAGE_IDENTITY_EXIT="49")
            result = subprocess.run([shutil.which("pwsh"), "-NoLogo", "-NoProfile", "-File", str(tools / "pack-release.ps1"), "-Version", VERSION, "-PowerShellExecutable", env["FAKE_PWSH"]], env=env, capture_output=True, text=True, check=False)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("Pre-publication package identity could not be recorded", result.stdout + result.stderr)
            self.assertFalse((root / "source/artifacts/release/package-identity.json").exists())

    def test_pack_release_redirects_sdk_failure_diagnostics_and_restores_credentials(self) -> None:
        for failure, expected_commands in (("build", ["build"]), ("pack", ["build", "pack"])):
            with self.subTest(failure=failure), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                env, log_path = make_environment(root)
                env.update({name: "synthetic-" + name for name in PUBLICATION_CREDENTIALS})
                env.update(FAKE_DOTNET_FAILURE=failure, FAKE_PUBLICATION_CREDENTIALS=",".join(PUBLICATION_CREDENTIALS))
                diagnostics = root / "build diagnostics.log"
                wrapper = root / "invoke-pack.ps1"
                wrapper.write_text(textwrap.dedent("""\
                    param($PackScript, $Version, $PackageOutput, $Diagnostics)
                    $credentials = $env:FAKE_PUBLICATION_CREDENTIALS.Split(',')
                    try {
                        & $PackScript -Version $Version -OutputDirectory $PackageOutput -PackageOnly `
                            -PowerShellExecutable $env:FAKE_PWSH *> $Diagnostics
                    }
                    finally {
                        foreach ($name in $credentials) {
                            if ([Environment]::GetEnvironmentVariable($name) -cne "synthetic-$name") {
                                throw "Publication credential was not restored: $name"
                            }
                        }
                    }
                    """), encoding="utf-8")
                result = subprocess.run(
                    [shutil.which("pwsh") or "pwsh", "-NoLogo", "-NoProfile", "-File", str(wrapper),
                     str(PACK_SCRIPT), VERSION, str(root / "packages with spaces"), str(diagnostics)],
                    cwd=REPO_ROOT, env=env, capture_output=True, text=True, check=False,
                )
                self.assertNotEqual(0, result.returncode)
                self.assertIn(f"dotnet {failure} failed for", result.stderr)
                redirected = diagnostics.read_text(encoding="utf-8")
                for stream in ("stdout", "stderr"):
                    self.assertIn(f"{failure} {stream} diagnostic", redirected)
                    self.assertNotIn(f"{failure} {stream} diagnostic", result.stdout + result.stderr)
                entries = read_log(log_path)
                self.assertEqual(["validate-release-packages.ps1"], [entry["script"] for entry in entries if entry["command"] == "pwsh"])
                build_calls = [entry for entry in entries if entry["command"] == "dotnet"]
                self.assertEqual(expected_commands, [entry["args"][0] for entry in build_calls])
                self.assertTrue(all(not entry["credentials"] for entry in build_calls))

    def test_pack_release_package_only_stops_after_real_package_validation(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            env, log_path = make_environment(root)
            package_output = root / "packages"

            result = subprocess.run(
                [
                    shutil.which("pwsh") or "pwsh",
                    "-NoLogo",
                    "-NoProfile",
                    "-File",
                    str(PACK_SCRIPT),
                    "-Version",
                    VERSION,
                    "-OutputDirectory",
                    str(package_output),
                    "-PackageOnly",
                    "-PowerShellExecutable",
                    env["FAKE_PWSH"],
                ],
                cwd=REPO_ROOT,
                env=env,
                capture_output=True,
                text=True,
                check=False,
            )

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            entries = read_log(log_path)
            child_scripts = [entry["script"] for entry in entries if entry["command"] == "pwsh"]
            self.assertEqual(
                ["validate-release-packages.ps1", "validate-release-packages.ps1"],
                child_scripts,
            )
            generated_validation = [
                entry for entry in entries if entry.get("script") == "validate-release-packages.ps1"
            ][-1]
            self.assertIn("-PackageDirectory", generated_validation["args"])
            self.assertIn("-Version", generated_validation["args"])
            self.assertNotIn("publish-containers.ps1", child_scripts)
            dotnet_commands = [entry["args"][0] for entry in entries if entry["command"] == "dotnet"]
            self.assertEqual(["build"] + ["pack"] * 10, dotnet_commands)

    def test_pack_release_package_only_propagates_generated_validation_failure(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            env, log_path = make_environment(root, package_validation_status="failed")
            package_output = root / "packages"

            result = subprocess.run(
                [
                    shutil.which("pwsh") or "pwsh",
                    "-NoLogo",
                    "-NoProfile",
                    "-File",
                    str(PACK_SCRIPT),
                    "-Version",
                    VERSION,
                    "-OutputDirectory",
                    str(package_output),
                    "-PackageOnly",
                    "-PowerShellExecutable",
                    env["FAKE_PWSH"],
                ],
                cwd=REPO_ROOT,
                env=env,
                capture_output=True,
                text=True,
                check=False,
            )

            self.assertNotEqual(0, result.returncode)
            self.assertIn("Generated package validation failed", result.stdout + result.stderr)
            child_scripts = [
                entry["script"] for entry in read_log(log_path) if entry["command"] == "pwsh"
            ]
            self.assertEqual(
                ["validate-release-packages.ps1", "validate-release-packages.ps1"],
                child_scripts,
            )
            self.assertNotIn("publish-containers.ps1", child_scripts)


if __name__ == "__main__":
    unittest.main()
