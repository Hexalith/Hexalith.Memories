import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import textwrap
import unittest
import zipfile
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parents[3]
SCRIPT = REPO_ROOT / "tools" / "publish-nuget.ps1"
PACKAGE_IDS = [
    "Hexalith.Memories.Aspire",
    "Hexalith.Memories.Contracts",
    "Hexalith.Memories.Client.Rest",
    "Hexalith.Memories.Redis",
    "Hexalith.Memories.Cli",
    "Hexalith.Memories.Mcp",
    "Hexalith.Memories.ServiceDefaults",
    "Hexalith.Memories.EventStore",
    "Hexalith.Memories.Telemetry",
    "Hexalith.Memories.EventStoreExtensions",
]


def create_package(directory: Path, package_id: str, version: str) -> Path:
    package = directory / f"{package_id}.{version}.nupkg"
    dependencies = ""
    if package_id == "Hexalith.Memories.Mcp":
        dependencies = f"""
    <dependencies>
      <group targetFramework="net10.0">
        <dependency id="Hexalith.Memories.ServiceDefaults" version="[{version}, )" />
      </group>
    </dependencies>"""
    nuspec = f"""<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
  <metadata>
    <id>{package_id}</id>
    <version>{version}</version>
    <description>Test package</description>
    <authors>ITANEO</authors>
    <license type="expression">MIT</license>
    <projectUrl>https://github.com/Hexalith/Hexalith.Memories</projectUrl>
    <repository type="git" url="https://github.com/Hexalith/Hexalith.Memories" />
    <tags>hexalith memories test</tags>
    <readme>README.md</readme>{dependencies}
  </metadata>
</package>
"""
    with zipfile.ZipFile(package, "w") as archive:
        archive.writestr(f"{package_id}.nuspec", nuspec)
        archive.writestr("README.md", "# Test\n")
    return package


def create_packages(directory: Path, version: str = "1.2.3") -> list[Path]:
    packages = [create_package(directory, package_id, version) for package_id in PACKAGE_IDS]
    return sorted(packages, key=lambda item: item.name)


def write_fake_dotnet(directory: Path) -> None:
    script = directory / "fake_dotnet.py"
    script.write_text(
        textwrap.dedent(
            """
            import json
            import os
            import sys

            args = sys.argv[1:]
            if args and args[0].endswith("pwsh.dll"):
                real_dotnet = os.environ["REAL_DOTNET"]
                os.execv(real_dotnet, [real_dotnet] + args)

            plan_path = os.environ["FAKE_DOTNET_PLAN"]
            log_path = os.environ["FAKE_DOTNET_LOG"]
            package = None
            if len(args) >= 3 and args[0:2] == ["nuget", "push"]:
                package = os.path.basename(args[2])

            with open(log_path, "a", encoding="utf-8") as log:
                log.write(json.dumps({"package": package, "args": args}) + "\\n")

            with open(plan_path, "r", encoding="utf-8") as plan_file:
                plan = json.load(plan_file)

            outcome = plan.get(package, {"exitCode": 0, "stdout": "pushed", "stderr": ""})
            if outcome.get("httpStatus") == 409:
                if "--skip-duplicate" in args:
                    print("warn : The package already exists and --skip-duplicate was specified.")
                    sys.exit(0)
                print("error: Response status code does not indicate success: 409 (Conflict).", file=sys.stderr)
                sys.exit(1)
            if outcome.get("stdout"):
                print(outcome["stdout"])
            if outcome.get("stderr"):
                print(outcome["stderr"], file=sys.stderr)
            sys.exit(int(outcome.get("exitCode", 0)))
            """
        ).strip()
        + "\n",
        encoding="utf-8",
    )

    (directory / "dotnet.cmd").write_text(
        f"@echo off\r\n\"{sys.executable}\" \"{script}\" %*\r\n",
        encoding="utf-8",
    )

    (directory / "dotnet").write_text(
        f"#!/usr/bin/env sh\nexec \"{sys.executable}\" \"{script}\" \"$@\"\n",
        encoding="utf-8",
    )
    os.chmod(directory / "dotnet", 0o755)
    destination_probe = directory / "python3"
    destination_probe.write_text(
        '#!/usr/bin/env sh\n'
        'if [ "$1" = "./tools/check-release-destinations.py" ]; then\n'
        '  if [ "${FAKE_DESTINATION_STATUS:-absent}" != absent ]; then\n'
        '    echo "[release-destinations] ${FAKE_DESTINATION_STATUS}" >&2\n'
        '    exit 1\n'
        '  fi\n'
        '  exit 0\n'
        'fi\n'
        f'exec "{sys.executable}" "$@"\n', encoding="utf-8",
    )
    destination_probe.chmod(0o755)


def write_fake_gh(directory: Path) -> None:
    script = directory / "fake_gh.py"
    script.write_text(
        textwrap.dedent(
            """
            import json
            import os
            import sys

            def operation_for(arguments):
                return "api" if arguments[0] == "api" else arguments[1]

            args = sys.argv[1:]
            log_path = os.environ["FAKE_GH_LOG"]
            operation = operation_for(args)
            previous_calls = []
            if os.path.exists(log_path):
                with open(log_path, encoding="utf-8") as log:
                    previous_calls = [json.loads(line) for line in log]
            attempt = sum(operation_for(call["args"]) == operation for call in previous_calls)
            with open(os.environ["FAKE_GH_PLAN"], encoding="utf-8") as plan_file:
                plan = json.load(plan_file)
            outcomes = plan.get(operation, [])
            outcome = outcomes[attempt] if attempt < len(outcomes) else {}
            state_path = os.environ["FAKE_GH_STATE"]
            if os.path.exists(state_path):
                with open(state_path, encoding="utf-8") as state_file:
                    state = json.load(state_file)
            else:
                title = os.environ.get("FAKE_GH_EXISTING_TITLE", "")
                state = {"issues": [{"number": 17, "title": title, "body": "Earlier incident evidence", "state": "OPEN"}] if title else [], "comments": []}
            body = None
            if "--body-file" in args:
                body_file = args[args.index("--body-file") + 1]
                with open(body_file, "r", encoding="utf-8-sig") as body_handle:
                    body = body_handle.read()
            with open(log_path, "a", encoding="utf-8") as log:
                log.write(json.dumps({"args": args, "body": body}) + "\\n")

            exit_code = int(outcome.get("exitCode", 0))
            if operation in ("create", "comment", "reopen") and outcome.get("apply", exit_code == 0):
                if operation == "create":
                    state["issues"].append({"number": 17, "title": args[args.index("--title") + 1], "body": body, "state": "OPEN"})
                elif operation == "reopen":
                    next(issue for issue in state["issues"] if issue["number"] == int(args[2]))["state"] = "OPEN"
                else:
                    state["comments"].append({"body": body})
                with open(state_path, "w", encoding="utf-8") as state_file:
                    json.dump(state, state_file)

            if operation == "list":
                state_filter = args[args.index("--state") + 1]
                default_output = json.dumps([
                    issue for issue in state["issues"]
                    if state_filter == "all" or issue["state"].lower() == state_filter
                ])
            elif operation == "view":
                if args[args.index("--json") + 1] == "state":
                    issue = next(issue for issue in state["issues"] if issue["number"] == int(args[2]))
                    default_output = json.dumps({"state": issue["state"]})
                else:
                    default_output = json.dumps({"comments": state["comments"]})
            elif operation in ("create", "comment", "reopen"):
                default_output = "ok"
            elif operation == "api":
                default_output = ""
            else:
                print(f"unexpected gh args: {args}", file=sys.stderr)
                sys.exit(2)
            output = outcome.get("stdout", default_output if exit_code == 0 else "")
            if output:
                print(output)
            if outcome.get("stderr"):
                print(outcome["stderr"], file=sys.stderr)
            sys.exit(exit_code)
            """
        ).strip()
        + "\n",
        encoding="utf-8",
    )

    (directory / "gh.cmd").write_text(
        f"@echo off\r\n\"{sys.executable}\" \"{script}\" %*\r\n",
        encoding="utf-8",
    )

    (directory / "gh").write_text(
        f"#!/usr/bin/env sh\nexec \"{sys.executable}\" \"{script}\" \"$@\"\n",
        encoding="utf-8",
    )
    os.chmod(directory / "gh", 0o755)


def run_publish(
    package_directory: Path,
    fake_bin: Path,
    plan: dict[str, dict[str, object]],
    *,
    github_actions: bool = True,
    api_key: str = "SECRET_NUGET_API_KEY_SHOULD_NOT_LEAK",
    destination_status: str = "absent",
    release_run_id: str = "123456",
    workflow_ref: str = "Hexalith/Hexalith.Memories/.github/workflows/release.yml@refs/heads/main",
    publisher: Path = SCRIPT,
) -> tuple[subprocess.CompletedProcess[str], Path, Path]:
    plan_path = package_directory.parent / "dotnet-plan.json"
    log_path = package_directory.parent / "dotnet-calls.jsonl"
    summary_path = package_directory.parent / "step-summary.md"
    plan_path.write_text(json.dumps(plan), encoding="utf-8")

    env = os.environ.copy()
    env["REAL_DOTNET"] = shutil.which("dotnet") or "dotnet"
    env["PATH"] = str(fake_bin) + os.pathsep + env["PATH"]
    env["FAKE_DOTNET_PLAN"] = str(plan_path)
    env["FAKE_DOTNET_LOG"] = str(log_path)
    env["NUGET_API_KEY"] = api_key
    env["FAKE_DESTINATION_STATUS"] = destination_status
    env["GITHUB_RUN_ID"] = release_run_id
    env["GITHUB_REPOSITORY"] = "Hexalith/Hexalith.Memories"
    env["GITHUB_WORKFLOW_REF"] = workflow_ref
    if github_actions:
        env["GITHUB_ACTIONS"] = "true"
        env["GITHUB_STEP_SUMMARY"] = str(summary_path)
    else:
        env.pop("GITHUB_ACTIONS", None)
        env.pop("GITHUB_STEP_SUMMARY", None)

    result = subprocess.run(
        [
            "pwsh",
            "-NoLogo",
            "-NoProfile",
            "-File",
            str(publisher),
            "-Version",
            "1.2.3",
            "-PackageDirectory",
            str(package_directory),
        ],
        cwd=REPO_ROOT,
        env=env,
        capture_output=True,
        text=True,
        check=False,
    )
    return result, log_path, summary_path


def write_partial_summary(path: Path) -> None:
    summary = {
        "schemaVersion": 1,
        "status": "partial-publish",
        "version": "1.2.3",
        "packageDirectory": "artifacts/packages/release",
        "source": "https://api.nuget.org/v3/index.json",
        "startedAt": "2026-05-02T00:00:00.0000000Z",
        "completedAt": "2026-05-02T00:01:00.0000000Z",
        "pushed": ["Hexalith.Memories.Cli.1.2.3.nupkg"],
        "failed": [
            {
                "package": "Hexalith.Memories.Contracts.1.2.3.nupkg",
                "exitCode": 42,
                "error": "network failure",
            }
        ],
        "notAttempted": [
            {
                "package": "Hexalith.Memories.Telemetry.1.2.3.nupkg",
                "reason": "unrecoverable auth failure",
            }
        ],
        "recovery": "See docs/dev/release-runbook.md. If the exact tag or any package exists, dispatch Recover Partial Release and do not republish packages.",
    }
    path.write_text(json.dumps(summary), encoding="utf-8")


def write_publish_failed_summary(path: Path) -> None:
    summary = {
        "schemaVersion": 1,
        "status": "publish-failed",
        "version": "1.2.3",
        "packageDirectory": "artifacts/packages/release",
        "source": "https://api.nuget.org/v3/index.json",
        "startedAt": "2026-05-02T00:00:00.0000000Z",
        "completedAt": "2026-05-02T00:01:00.0000000Z",
        "pushed": [],
        "failed": [
            {
                "package": "Hexalith.Memories.Contracts.1.2.3.nupkg",
                "exitCode": 401,
                "error": "auth failure",
            }
        ],
        "notAttempted": [],
        "recovery": "See docs/dev/release-runbook.md. If the exact tag or any package exists, dispatch Recover Partial Release and do not republish packages.",
    }
    path.write_text(json.dumps(summary), encoding="utf-8")


def run_issue_helper(
    summary_path: Path,
    fake_bin: Path,
    *,
    existing_title: str = "",
    gh_plan: dict[str, list[dict[str, object]]] | None = None,
    source_sha: str = "",
) -> tuple[subprocess.CompletedProcess[str], Path]:
    log_path = summary_path.parent / "gh-calls.jsonl"
    plan_path = summary_path.parent / "gh-plan.json"
    plan_path.write_text(json.dumps(gh_plan or {}), encoding="utf-8")
    env = os.environ.copy()
    env["PATH"] = str(fake_bin) + os.pathsep + env["PATH"]
    env["FAKE_GH_LOG"] = str(log_path)
    env["FAKE_GH_EXISTING_TITLE"] = existing_title
    env["FAKE_GH_PLAN"] = str(plan_path)
    env["FAKE_GH_STATE"] = str(summary_path.parent / "gh-state.json")
    env["GH_TOKEN"] = "fake-token"
    env["GITHUB_REPOSITORY"] = "Hexalith/Hexalith.Memories"
    env["GITHUB_SERVER_URL"] = "https://github.com"
    env["GITHUB_RUN_ID"] = "123456"
    env["GITHUB_SHA"] = source_sha
    env["FAKE_GH_SLEEP_LOG"] = str(summary_path.parent / "gh-sleeps.jsonl")
    driver = summary_path.parent / "issue-helper-driver.ps1"
    driver.write_text(
        'param([string]$HelperPath, [string]$SummaryPath)\n'
        "$ErrorActionPreference = 'Stop'\n"
        'function global:Start-Sleep {\n'
        '    param([int]$Seconds)\n'
        '    $callCount = @(Get-Content -LiteralPath $env:FAKE_GH_LOG).Count\n'
        '    @{ seconds = $Seconds; afterCalls = $callCount } | ConvertTo-Json -Compress |\n'
        '        Add-Content -LiteralPath $env:FAKE_GH_SLEEP_LOG\n'
        '}\n'
        '& $HelperPath -SummaryPath $SummaryPath\n',
        encoding="utf-8",
    )

    result = subprocess.run(
        [
            "pwsh",
            "-NoLogo",
            "-NoProfile",
            "-File",
            str(driver),
            str(REPO_ROOT / "tools" / "create-partial-publish-issue.ps1"),
            str(summary_path),
        ],
        cwd=REPO_ROOT,
        env=env,
        capture_output=True,
        text=True,
        check=False,
    )
    return result, log_path


class PublishNuGetTests(unittest.TestCase):
    def test_publish_does_not_reprobe_destinations_after_prepare(self) -> None:
        for status in ("version-collision", "destination-probe-failure"):
            with self.subTest(status=status), tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                package_directory = root / "packages"
                fake_bin = root / "bin"
                package_directory.mkdir()
                fake_bin.mkdir()
                create_packages(package_directory)
                write_fake_dotnet(fake_bin)
                result, log_path, _ = run_publish(
                    package_directory, fake_bin, {}, destination_status=status
                )
                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertEqual(10, len(log_path.read_text(encoding="utf-8").splitlines()))

    def test_all_packages_publish_successfully_with_complete_summary(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            package_directory = root / "packages"
            fake_bin = root / "bin"
            package_directory.mkdir()
            fake_bin.mkdir()
            packages = create_packages(package_directory)
            (package_directory / "symbols.1.2.3.snupkg").write_text("ignored", encoding="utf-8")
            (package_directory / "directory.1.2.3.nupkg").mkdir()
            if os.name == "posix":
                outside_archive = root / "outside.snupkg"
                shutil.copyfile(packages[0], outside_archive)
                (package_directory / "linked.1.2.3.nupkg").symlink_to(outside_archive)
            write_fake_dotnet(fake_bin)

            result, log_path, _ = run_publish(package_directory, fake_bin, {})

            self.assertEqual(0, result.returncode, result.stderr)
            calls = [
                json.loads(line)["package"]
                for line in log_path.read_text(encoding="utf-8").splitlines()
            ]
            self.assertEqual([package.name for package in packages], calls)
            summary = json.loads((package_directory / "publish-summary.json").read_text(encoding="utf-8"))
            self.assertEqual("succeeded", summary["status"])
            self.assertEqual("1.2.3", summary["version"])
            self.assertEqual([package.name for package in packages], summary["pushed"])
            self.assertEqual([], summary["failed"])
            self.assertEqual([], summary["notAttempted"])

            first_call = json.loads(log_path.read_text(encoding="utf-8").splitlines()[0])
            self.assertNotIn("--skip-duplicate", first_call["args"])

    def test_post_probe_duplicate_response_records_partial_publish(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            package_directory = root / "packages"
            fake_bin = root / "bin"
            package_directory.mkdir()
            fake_bin.mkdir()
            packages = create_packages(package_directory)
            write_fake_dotnet(fake_bin)

            subprocess.run(["git", "init", "--quiet", str(root)], check=True, capture_output=True)
            (root / "tools").mkdir()
            (root / "tools/check-release-destinations.py").write_text(
                'print("fixture established exact destination absence")\n', encoding="utf-8"
            )
            proof_env = {key: value for key, value in os.environ.items()
                         if key not in {"GITHUB_OUTPUT", "HEXALITH_RELEASE_CLASSIFICATION_ONLY"}}
            proof = subprocess.run(
                ["pwsh", "-NoLogo", "-NoProfile", "-File", str(REPO_ROOT / "tools/release-preflight.ps1"),
                 "-RepositoryPath", str(root), "-NextVersion", "1.2.3", "-CheckDestinations"],
                env=proof_env, capture_output=True, text=True, check=False,
            )
            self.assertEqual(0, proof.returncode, proof.stdout + proof.stderr)
            self.assertIn("fixture established exact destination absence", proof.stdout)

            duplicate_package = packages[0].name
            result, log_path, _ = run_publish(
                package_directory,
                fake_bin,
                {duplicate_package: {"httpStatus": 409}},
            )

            self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
            calls = [
                json.loads(line)["package"]
                for line in log_path.read_text(encoding="utf-8").splitlines()
            ]
            self.assertEqual([package.name for package in packages], calls)
            summary = json.loads((package_directory / "publish-summary.json").read_text(encoding="utf-8"))
            self.assertEqual("partial-publish", summary["status"])
            self.assertEqual([package.name for package in packages[1:]], summary["pushed"])
            self.assertEqual([duplicate_package], [item["package"] for item in summary["failed"]])
            self.assertEqual(1, summary["failed"][0]["exitCode"])
            self.assertIn("409 (Conflict)", summary["failed"][0]["error"])
            self.assertEqual([], summary["notAttempted"])

    def test_middle_package_failure_still_attempts_later_packages_and_writes_summary(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            package_directory = root / "packages"
            fake_bin = root / "bin"
            package_directory.mkdir()
            fake_bin.mkdir()
            packages = create_packages(package_directory)
            write_fake_dotnet(fake_bin)

            failed_package = packages[len(packages) // 2].name
            plan = {
                failed_package: {
                    "exitCode": 42,
                    "stdout": "push started",
                    "stderr": "network failure SECRET_NUGET_API_KEY_SHOULD_NOT_LEAK",
                }
            }

            result, log_path, summary_path = run_publish(package_directory, fake_bin, plan)

            self.assertNotEqual(0, result.returncode)
            calls = [
                json.loads(line)["package"]
                for line in log_path.read_text(encoding="utf-8").splitlines()
            ]
            self.assertEqual([package.name for package in packages], calls)

            summary_file = package_directory / "publish-summary.json"
            self.assertTrue(summary_file.exists())
            summary = json.loads(summary_file.read_text(encoding="utf-8"))
            self.assertEqual("partial-publish", summary["status"])
            self.assertEqual("1.2.3", summary["version"])
            self.assertEqual([failed_package], [item["package"] for item in summary["failed"]])
            self.assertEqual(42, summary["failed"][0]["exitCode"])
            guidance = summary["recovery"]
            annotation_prefix = "::error title=PARTIAL PUBLISH - manual reconciliation required::"
            annotation = next(line for line in result.stdout.splitlines() if line.startswith(annotation_prefix))
            step_summary = summary_path.read_text(encoding="utf-8")
            for expected in (
                "docs/dev/release-runbook.md",
                "preserve the failed Release run and its release-recovery-bundle",
                "the exact tag points to that run's commit and the retained bytes are available",
                "Recover Partial Release from live main with version 1.2.3 and release-run-id 123456",
                "Retained hash-bound recovery bytes and production approval are required",
                "Never rerun the failed Release workflow or delete, overwrite, or republish existing packages",
            ):
                self.assertIn(expected, guidance)
            self.assertIn(guidance, result.stdout.splitlines())
            self.assertIn(guidance, annotation)
            self.assertIn(f"- Recovery: {guidance}", step_summary.splitlines())
            self.assertNotIn("SECRET_NUGET_API_KEY_SHOULD_NOT_LEAK", result.stdout)
            self.assertNotIn("SECRET_NUGET_API_KEY_SHOULD_NOT_LEAK", result.stderr)
            self.assertNotIn(
                "SECRET_NUGET_API_KEY_SHOULD_NOT_LEAK",
                summary_file.read_text(encoding="utf-8"),
            )

    def test_recovery_guidance_for_current_local_and_historical_publishers(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            fake_bin = root / "bin"
            fake_bin.mkdir()
            historical_tools = root / "historical" / "tools"
            historical_tools.mkdir(parents=True)
            historical_publisher = shutil.copyfile(SCRIPT, historical_tools / SCRIPT.name)
            (historical_tools / "validate-release-packages.ps1").write_text("exit 0\n", encoding="utf-8")

            cases = (
                ("local", SCRIPT, False, "123456", "", "the failed Release run ID as release-run-id"),
                ("other-workflow", SCRIPT, True, "123456", "other", "the failed Release run ID as release-run-id"),
                ("invalid-run-id", SCRIPT, True, "123456\n", "", "the failed Release run ID as release-run-id"),
                ("historical", historical_publisher, True, "", "", "manually reconcile NuGet publication before container recovery"),
            )
            for name, publisher, github_actions, run_id, workflow_ref, expected in cases:
                with self.subTest(source=name):
                    package_directory = root / name / "staging" / "packages"
                    package_directory.mkdir(parents=True)
                    if name == "historical":
                        packages = create_packages(package_directory)
                        write_fake_dotnet(fake_bin)
                        plan = {packages[0].name: {"exitCode": 42, "stderr": "controlled publish failure"}}
                    else:
                        plan = {}
                    options = {"workflow_ref": workflow_ref} if workflow_ref else {}
                    result, log_path, summary_path = run_publish(
                        package_directory, fake_bin, plan, api_key="key" if plan else "",
                        release_run_id=run_id, publisher=publisher, github_actions=github_actions, **options,
                    )

                    self.assertNotEqual(0, result.returncode)
                    self.assertEqual(bool(plan), log_path.exists())
                    summary = json.loads((package_directory / "publish-summary.json").read_text(encoding="utf-8"))
                    self.assertEqual("partial-publish" if plan else "publish-failed", summary["status"])
                    guidance = summary["recovery"]
                    self.assertIn(expected, guidance)
                    self.assertIn(guidance, result.stdout.splitlines())
                    self.assertEqual(github_actions, summary_path.exists())
                    if github_actions:
                        self.assertIn(f"- Recovery: {guidance}", summary_path.read_text(encoding="utf-8").splitlines())
                    if name == "historical":
                        self.assertNotIn("retained hash-bound", guidance.lower())
                        annotation = next(line for line in result.stdout.splitlines() if line.startswith("::error"))
                        self.assertIn(guidance, annotation)
                    else:
                        self.assertNotIn("release-run-id 123456", guidance)

    def test_prepush_validation_failure_writes_non_publish_summary_without_dotnet_push(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            package_directory = root / "packages"
            fake_bin = root / "bin"
            package_directory.mkdir()
            fake_bin.mkdir()
            write_fake_dotnet(fake_bin)

            result, log_path, _ = run_publish(package_directory, fake_bin, {})

            self.assertNotEqual(0, result.returncode)
            self.assertFalse(log_path.exists())
            summary_file = package_directory / "publish-summary.json"
            self.assertTrue(summary_file.exists())
            summary = json.loads(summary_file.read_text(encoding="utf-8"))
            self.assertEqual("publish-failed", summary["status"])
            self.assertEqual([], summary["pushed"])
            self.assertEqual([], summary["failed"])
            self.assertIn("Package validation failed", summary["notAttempted"][0]["reason"])

    def test_missing_catalog_adapter_refuses_publish_before_push(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            package_directory = root / "packages"
            fake_bin = root / "bin"
            package_directory.mkdir()
            fake_bin.mkdir()
            create_packages(package_directory)
            adapter = package_directory / "Hexalith.Memories.EventStoreExtensions.1.2.3.nupkg"
            adapter.unlink()
            write_fake_dotnet(fake_bin)

            result, log_path, _ = run_publish(package_directory, fake_bin, {})

            self.assertNotEqual(0, result.returncode)
            self.assertFalse(log_path.exists())
            summary = json.loads((package_directory / "publish-summary.json").read_text(encoding="utf-8"))
            self.assertEqual("publish-failed", summary["status"])
            self.assertEqual([], summary["pushed"])
            self.assertEqual([], summary["failed"])
            self.assertEqual(9, len(summary["notAttempted"]))
            self.assertIn("Hexalith.Memories.EventStoreExtensions", summary["notAttempted"][0]["reason"])

    def test_issue_helper_creates_deterministic_partial_publish_issue(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            fake_bin = root / "bin"
            fake_bin.mkdir()
            write_fake_gh(fake_bin)
            summary_path = root / "publish-summary.json"
            write_partial_summary(summary_path)

            result, log_path = run_issue_helper(summary_path, fake_bin)

            self.assertEqual(0, result.returncode, result.stderr)
            calls = [
                json.loads(line)
                for line in log_path.read_text(encoding="utf-8").splitlines()
            ]
            self.assertEqual("list", calls[0]["args"][1])
            self.assertEqual("list", calls[1]["args"][1])
            create_call = calls[2]["args"]
            self.assertEqual(["issue", "create"], create_call[:2])
            self.assertIn("PARTIAL PUBLISH 1.2.3 - manual reconciliation required", create_call)
            body = calls[2]["body"]
            self.assertIn("https://github.com/Hexalith/Hexalith.Memories/actions/runs/123456", body)
            self.assertIn("docs/dev/release-runbook.md", body)
            self.assertIn("Dispatch **Recover Partial Release** from live", body)
            self.assertIn("release-run-id", body)
            self.assertIn("with version 1.2.3 and release-run-id 123456", body)
            self.assertIn("retained recovery bundle and production approval", body)
            self.assertNotIn("Rerun the Release workflow", body)

    def test_issue_helper_comments_on_existing_partial_publish_issue(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            fake_bin = root / "bin"
            fake_bin.mkdir()
            write_fake_gh(fake_bin)
            summary_path = root / "publish-summary.json"
            write_partial_summary(summary_path)
            title = "PARTIAL PUBLISH 1.2.3 - manual reconciliation required"

            result, log_path = run_issue_helper(summary_path, fake_bin, existing_title=title)

            self.assertEqual(0, result.returncode, result.stderr)
            calls = [
                json.loads(line)
                for line in log_path.read_text(encoding="utf-8").splitlines()
            ]
            self.assertEqual("list", calls[0]["args"][1])
            comment_call = calls[1]["args"]
            self.assertEqual(["issue", "comment", "17"], comment_call[:3])
            self.assertNotIn("create", comment_call)
            body = calls[1]["body"]
            self.assertIn("Rerun detected", body)
            self.assertIn("docs/dev/release-runbook.md", body)

    def test_all_packages_fail_yields_publish_failed_status_without_partial_annotation(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            package_directory = root / "packages"
            fake_bin = root / "bin"
            package_directory.mkdir()
            fake_bin.mkdir()
            packages = create_packages(package_directory)
            write_fake_dotnet(fake_bin)

            plan = {
                package.name: {
                    "exitCode": 401,
                    "stdout": "",
                    "stderr": "auth failure",
                }
                for package in packages
            }

            result, log_path, _ = run_publish(package_directory, fake_bin, plan)

            self.assertNotEqual(0, result.returncode)
            calls = [
                json.loads(line)["package"]
                for line in log_path.read_text(encoding="utf-8").splitlines()
            ]
            self.assertEqual([package.name for package in packages], calls)

            summary_file = package_directory / "publish-summary.json"
            self.assertTrue(summary_file.exists())
            summary = json.loads(summary_file.read_text(encoding="utf-8"))
            self.assertEqual("publish-failed", summary["status"])
            self.assertEqual([], summary["pushed"])
            self.assertEqual(
                [package.name for package in packages],
                [item["package"] for item in summary["failed"]],
            )
            self.assertNotIn("PARTIAL PUBLISH - manual reconciliation required", result.stdout)

    def test_issue_helper_skips_when_summary_status_is_publish_failed(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            fake_bin = root / "bin"
            fake_bin.mkdir()
            write_fake_gh(fake_bin)
            summary_path = root / "publish-summary.json"
            write_publish_failed_summary(summary_path)

            result, log_path = run_issue_helper(summary_path, fake_bin)

            self.assertEqual(0, result.returncode, result.stderr)
            self.assertFalse(log_path.exists())
            self.assertIn("skipping partial-publish issue alert", result.stdout)


class IssueHelperReliabilityTests(unittest.TestCase):
    title = "PARTIAL PUBLISH 1.2.3 - manual reconciliation required"

    def setUp(self) -> None:
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.fake_bin = self.root / "bin"
        self.fake_bin.mkdir()
        write_fake_gh(self.fake_bin)
        self.summary_path = self.root / "publish-summary.json"
        write_partial_summary(self.summary_path)

    def run_helper(self, **kwargs):
        result, log_path = run_issue_helper(self.summary_path, self.fake_bin, **kwargs)
        calls = [json.loads(line) for line in log_path.read_text(encoding="utf-8").splitlines()] if log_path.exists() else []
        return result, calls

    def sleeps(self):
        path = self.root / "gh-sleeps.jsonl"
        return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines()] if path.exists() else []

    def reset_fake(self):
        for name in ("gh-calls.jsonl", "gh-state.json", "gh-sleeps.jsonl"):
            (self.root / name).unlink(missing_ok=True)

    def write_failed_aggregate(self, source_sha=None):
        write_publish_failed_summary(self.summary_path)
        summary = json.loads(self.summary_path.read_text(encoding="utf-8"))
        summary.update(artifactKind="release-artifacts", sourceSha=source_sha)
        self.summary_path.write_text(json.dumps(summary), encoding="utf-8")

    def test_failed_aggregate_alerts_on_matching_remote_tag_even_without_summary_source(self):
        self.write_failed_aggregate()
        source_sha = "a" * 40
        remote_tag = {"ref": "refs/tags/v1.2.3", "object": {"type": "commit", "sha": source_sha}}

        result, calls = self.run_helper(
            source_sha=source_sha,
            gh_plan={"api": [{"stdout": json.dumps(remote_tag)}]},
        )

        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(
            ["api", "--method", "GET", "repos/Hexalith/Hexalith.Memories/git/ref/tags/v1.2.3"],
            calls[0]["args"],
        )
        self.assertEqual(["list", "list", "create"], [call["args"][1] for call in calls[1:]])
        self.assertIn("did not complete after GitHub created tag v1.2.3", calls[-1]["body"])
        self.assertIn("release-run-id 123456", calls[-1]["body"])

    def test_failed_aggregate_skips_absent_or_conflicting_remote_tag(self):
        source_sha = "a" * 40
        self.write_failed_aggregate(source_sha)
        outcomes = (
            {"exitCode": 1, "stderr": "gh: Not Found (HTTP 404)"},
            {"stdout": json.dumps({
                "ref": "refs/tags/v1.2.3", "object": {"type": "commit", "sha": "b" * 40},
            })},
        )
        for outcome in outcomes:
            with self.subTest(outcome=outcome):
                self.reset_fake()
                result, calls = self.run_helper(source_sha=source_sha, gh_plan={"api": [outcome]})
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertEqual(["api"], [call["args"][0] for call in calls])
                self.assertIn("skipping partial-publish issue alert", result.stdout)

    def test_failed_aggregate_refuses_invalid_remote_tag_response_or_read_error(self):
        source_sha = "a" * 40
        self.write_failed_aggregate(source_sha)
        for outcome in (
            {"stdout": "{}"},
            {"stdout": json.dumps({
                "ref": "refs/tags/v1.2.30", "object": {"type": "commit", "sha": source_sha},
            })},
            {"stdout": json.dumps([
                {"ref": "refs/tags/v1.2.3", "object": {"type": "commit", "sha": source_sha}},
            ])},
            {"stdout": json.dumps({
                "ref": "refs/tags/v1.2.3", "object": [{"type": "commit", "sha": source_sha}],
            })},
            {"stdout": json.dumps({
                "ref": "refs/tags/v1.2.3", "object": {"type": ["commit"], "sha": source_sha},
            })},
            {"exitCode": 1, "stderr": "gh: Forbidden (HTTP 403)"},
        ):
            with self.subTest(outcome=outcome):
                self.reset_fake()
                result, calls = self.run_helper(source_sha=source_sha, gh_plan={"api": [outcome]})
                self.assertNotEqual(0, result.returncode)
                self.assertEqual(["api"], [call["args"][0] for call in calls])

    def test_failed_aggregate_refuses_to_alert_for_another_workflow_source(self):
        self.write_failed_aggregate("b" * 40)

        result, calls = self.run_helper(source_sha="a" * 40)

        self.assertNotEqual(0, result.returncode)
        self.assertEqual([], calls)
        self.assertIn("summary source differs", result.stderr)

    def succeed_aggregate(self):
        source_sha = "a" * 40
        summary = json.loads(self.summary_path.read_text(encoding="utf-8"))
        summary.update(status="succeeded", artifactKind="release-artifacts", sourceSha=source_sha,
                       failed=[], notAttempted=[])
        self.summary_path.write_text(json.dumps(summary), encoding="utf-8")
        reference = {"ref": "refs/tags/v1.2.3", "object": {"type": "commit", "sha": source_sha}}
        return source_sha, {"stdout": json.dumps(reference)}

    @staticmethod
    def github_release_response():
        names = [f"{package_id}.1.2.3.nupkg" for package_id in PACKAGE_IDS] + [
            "hexalith-memories-production.yaml",
            "hexalith-memories-release-evidence.tar.gz",
            "hexalith-memories-release-evidence.tar.gz.sha256.json",
        ]
        return {
            "tag_name": "v1.2.3", "draft": False, "prerelease": False,
            "assets": [{"name": name, "state": "uploaded", "size": 128, "digest": "sha256:" + "a" * 64} for name in names],
        }

    def assert_github_release_reads(self, calls):
        self.assertEqual([
            ["api", "--method", "GET", "repos/Hexalith/Hexalith.Memories/git/ref/tags/v1.2.3"],
            ["api", "--method", "GET", "repos/Hexalith/Hexalith.Memories/releases/tags/v1.2.3"],
        ], [call["args"] for call in calls[:2]])

    def test_missing_github_release_creates_incident(self):
        source_sha, tag = self.succeed_aggregate()
        missing = {"exitCode": 1, "stderr": "gh: Not Found (HTTP 404)"}
        result, calls = self.run_helper(source_sha=source_sha, gh_plan={"api": [tag, missing]})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assert_github_release_reads(calls)
        self.assertEqual(["list", "list", "create"], [call["args"][1] for call in calls[2:]])
        self.assertIn("No published GitHub Release was found for v1.2.3", calls[-1]["body"])
        self.assertIn("release-run-id 123456", calls[-1]["body"])

    def test_incomplete_github_release_updates_existing_incident(self):
        source_sha, tag = self.succeed_aggregate()
        for case in ("missing", "starter", "empty", "missing-digest", "unexpected", "draft"):
            with self.subTest(case=case):
                self.reset_fake()
                release = self.github_release_response()
                asset = release["assets"][-1]["name"]
                if case == "missing":
                    release["assets"][-1]["name"] = "unexpected-receipt.json"
                elif case == "starter":
                    release["assets"][-1]["state"] = "starter"
                elif case == "empty":
                    release["assets"][-1]["size"] = 0
                elif case == "missing-digest":
                    release["assets"][-1]["digest"] = None
                elif case == "unexpected":
                    release["assets"].append(dict(release["assets"][-1], name="unrecognized.json"))
                else:
                    release["draft"] = True
                result, calls = self.run_helper(
                    source_sha=source_sha, existing_title=self.title,
                    gh_plan={"api": [tag, {"stdout": json.dumps(release)}]},
                )
                self.assertEqual(0, result.returncode, result.stderr)
                self.assert_github_release_reads(calls)
                self.assertEqual(["list", "comment"], [call["args"][1] for call in calls[2:]])
                expected_reason = {"draft": "remains a draft", "unexpected": "contains unexpected assets"}
                self.assertIn(expected_reason.get(case, asset), calls[-1]["body"])

    def test_complete_github_release_skips_incident(self):
        source_sha, tag = self.succeed_aggregate()
        result, calls = self.run_helper(
            source_sha=source_sha, gh_plan={"api": [tag, {"stdout": json.dumps(self.github_release_response())}]},
        )
        self.assertEqual(0, result.returncode, result.stderr)
        self.assert_github_release_reads(calls)
        self.assertEqual(2, len(calls))
        self.assertIn("GitHub Release and assets are complete", result.stdout)

    def test_ambiguous_github_release_read_does_not_write(self):
        source_sha, tag = self.succeed_aggregate()
        release = self.github_release_response()
        missing_digest = dict(release["assets"][0])
        del missing_digest["digest"]
        for response in (
            {"exitCode": 1, "stderr": "gh: Forbidden (HTTP 403)"},
            {"exitCode": 1, "stderr": "gh: Not Found (HTTP 404)\ngh: Forbidden (HTTP 403)"},
            {"stdout": '{"tag_name":"v1.2.30",' + json.dumps(release)[1:]},
            {"stdout": json.dumps(dict(release, assets=[missing_digest]))},
            {"stdout": json.dumps(dict(release, tag_name="v1.2.30"))},
            {"stdout": json.dumps(dict(release, assets={}))},
            {"stdout": json.dumps([release])},
            {"stdout": json.dumps(dict(release, assets=[[release["assets"][0]]]))},
            {"stdout": json.dumps(dict(release, assets=release["assets"] + release["assets"][:1]))},
        ):
            with self.subTest(response=response):
                self.reset_fake()
                result, calls = self.run_helper(source_sha=source_sha, gh_plan={"api": [tag, response]})
                self.assertNotEqual(0, result.returncode)
                self.assert_github_release_reads(calls)
                self.assertEqual(2, len(calls))

    def test_github_release_probe_requires_matching_workflow_source(self):
        source_sha, tag = self.succeed_aggregate()
        result, calls = self.run_helper(source_sha="b" * len(source_sha), gh_plan={"api": [tag]})
        self.assertNotEqual(0, result.returncode)
        self.assertEqual([], calls)
        self.assertIn("summary source differs", result.stderr)

    def test_lookup_uses_quoted_title_and_explicit_limit_and_exact_match(self):
        issues = [{"number": n, "title": f"{self.title} unrelated {n}", "state": "OPEN"} for n in range(1, 41)]
        issues.append({"number": 88, "title": self.title, "state": "OPEN"})
        result, calls = self.run_helper(gh_plan={"list": [{"stdout": json.dumps(issues)}]})
        self.assertEqual(0, result.returncode, result.stderr)
        args = calls[0]["args"]
        self.assertEqual(f'in:title "{self.title}"', args[args.index("--search") + 1])
        self.assertGreaterEqual(int(args[args.index("--limit") + 1]), 100)
        self.assertEqual(["issue", "comment", "88"], calls[1]["args"][:3])

    def test_closed_exact_issue_is_reopened_then_receives_current_evidence(self):
        for reopen_outcomes, expected in (
            ([], ["list", "reopen", "comment"]),
            ([{"exitCode": 1, "stderr": "connection reset", "apply": True}], ["list", "reopen", "view", "comment"]),
            ([{"exitCode": 1, "stderr": "connection reset"}], ["list", "reopen", "view", "reopen", "comment"]),
        ):
            with self.subTest(calls=expected):
                self.reset_fake()
                state_path = self.root / "gh-state.json"
                state_path.write_text(json.dumps({
                    "issues": [
                        {"number": 16, "title": self.title + " unrelated", "state": "OPEN"},
                        {"number": 17, "title": self.title, "state": "CLOSED"},
                    ],
                    "comments": [],
                }))
                result, calls = self.run_helper(gh_plan={"reopen": reopen_outcomes})
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertEqual(expected, [call["args"][1] for call in calls])
                self.assertTrue(all(call["args"][2] == "17" for call in calls[1:]))
                self.assertIn("actions/runs/123456", calls[-1]["body"])
                self.assertEqual("OPEN", json.loads(state_path.read_text())["issues"][1]["state"])

    def test_open_exact_issue_takes_precedence_over_closed_duplicate(self):
        issues = [
            {"number": 18, "title": self.title, "state": "CLOSED"},
            {"number": 17, "title": self.title, "state": "OPEN"},
        ]
        result, calls = self.run_helper(gh_plan={"list": [{"stdout": json.dumps(issues)}]})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "comment"], [call["args"][1] for call in calls])
        self.assertEqual("17", calls[-1]["args"][2])

    def test_search_index_miss_reopens_closed_issue_from_direct_listing(self):
        (self.root / "gh-state.json").write_text(json.dumps({
            "issues": [{"number": 17, "title": self.title, "state": "CLOSED", "body": "Earlier evidence"}],
            "comments": [],
        }))
        result, calls = self.run_helper(gh_plan={"list": [{"stdout": "[]"}]})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "list", "reopen", "comment"], [call["args"][1] for call in calls])
        self.assertNotIn("--search", calls[1]["args"])

    def test_reopen_comment_readback_requires_the_current_append(self):
        result, first_calls = self.run_helper(existing_title=self.title)
        self.assertEqual(0, result.returncode, result.stderr)
        state_path = self.root / "gh-state.json"
        state = json.loads(state_path.read_text())
        state["issues"] = [{"number": 17, "title": self.title, "state": "CLOSED"}]
        state_path.write_text(json.dumps(state))
        (self.root / "gh-calls.jsonl").unlink()

        result, calls = self.run_helper(gh_plan={"comment": [{"exitCode": 1, "stderr": "HTTP 503: unavailable"}]})

        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "reopen", "comment", "view", "comment"], [call["args"][1] for call in calls])
        self.assertNotEqual(first_calls[-1]["body"], calls[-1]["body"])
        self.assertEqual(calls[2]["body"], calls[-1]["body"])
        self.assertEqual(2, len(json.loads(state_path.read_text())["comments"]))

    def test_uncertain_reopen_with_invalid_readback_stops_before_comment(self):
        (self.root / "gh-state.json").write_text(json.dumps({
            "issues": [{"number": 17, "title": self.title, "state": "CLOSED"}],
            "comments": [],
        }))
        result, calls = self.run_helper(gh_plan={
            "reopen": [{"exitCode": 1, "stderr": "connection reset"}],
            "view": [{"stdout": '{"state":"unknown"}'}],
        })
        self.assertNotEqual(0, result.returncode)
        self.assertIn("invalid issue state readback", result.stderr)
        self.assertEqual(["list", "reopen", "view"], [call["args"][1] for call in calls])

    def test_null_artifacts_are_omitted_and_all_null_lists_render_none(self):
        summary = json.loads(self.summary_path.read_text(encoding="utf-8"))
        summary["pushed"] = [None, "kept.nupkg", None]
        summary["failed"] = [None]
        summary["notAttempted"] = None
        self.summary_path.write_text(json.dumps(summary), encoding="utf-8")
        result, calls = self.run_helper()
        self.assertEqual(0, result.returncode, result.stderr)
        body = calls[-1]["body"]
        self.assertIn("- kept.nupkg", body)
        self.assertNotIn("- :", body)
        self.assertNotIn("\n- \n", body)
        self.assertEqual(2, body.count("- None"))

    def test_malformed_summary_fails_with_context_before_github(self):
        self.summary_path.write_text('{"status": "partial-publish", SECRET_INVALID', encoding="utf-8")
        result, calls = self.run_helper()
        self.assertNotEqual(0, result.returncode)
        self.assertEqual([], calls)
        self.assertIn(str(self.summary_path), result.stderr)
        self.assertIn("publish summary", result.stderr.lower())
        self.assertIn("preserve", result.stderr.lower())
        self.assertNotIn("SECRET_INVALID", result.stderr)

    def test_empty_lookup_output_is_an_empty_collection(self):
        for output in ("", "  ", "\n\t\n"):
            with self.subTest(output=repr(output)):
                result, calls = self.run_helper(gh_plan={"list": [{"stdout": output}]})
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertEqual("create", calls[-1]["args"][1])
                (self.root / "gh-calls.jsonl").unlink()
                (self.root / "gh-state.json").unlink()

    def test_transient_lookup_failure_retries_with_visible_backoff(self):
        result, calls = self.run_helper(gh_plan={"list": [
            {"exitCode": 1, "stderr": "HTTP 503: Service Unavailable"},
            {"exitCode": 1, "stderr": "HTTP 429: Too Many Requests"},
        ]})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "list", "list", "list", "create"], [c["args"][1] for c in calls])
        self.assertIn("Retrying in 1 second", result.stdout)
        self.assertIn("Retrying in 120 second", result.stdout)
        self.assertEqual([1, 120], [wait["seconds"] for wait in self.sleeps()])

    def test_permanent_failures_are_not_retried(self):
        for operation in ("list", "create", "comment"):
            with self.subTest(operation=operation):
                result, calls = self.run_helper(
                    existing_title=self.title if operation == "comment" else "",
                    gh_plan={operation: [{"exitCode": 1, "stderr": "HTTP 403: Forbidden"}]},
                )
                self.assertNotEqual(0, result.returncode)
                self.assertEqual(1, sum(c["args"][1] == operation for c in calls))
                self.assertNotIn("Retrying", result.stdout)
                (self.root / "gh-calls.jsonl").unlink()

    def test_lookup_retry_budget_exhaustion_fails_without_mutations(self):
        result, calls = self.run_helper(gh_plan={"list": [
            {"exitCode": 1, "stderr": "connection reset by peer"} for _ in range(3)
        ]})
        self.assertNotEqual(0, result.returncode)
        self.assertEqual(["list"] * 3, [c["args"][1] for c in calls])
        self.assertIn("3 attempts", result.stderr)

    def test_failed_create_is_reconciled_before_retry(self):
        result, calls = self.run_helper(gh_plan={"create": [
            {"exitCode": 1, "stderr": "TLS handshake timeout"}
        ]})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "list", "create", "list", "create"], [c["args"][1] for c in calls])
        self.assertEqual(calls[2]["body"], calls[4]["body"])
        for call in (calls[2], calls[4]):
            args = call["args"]
            self.assertFalse(Path(args[args.index("--body-file") + 1]).exists())

    def test_successful_create_with_lost_response_is_not_repeated(self):
        result, calls = self.run_helper(gh_plan={"create": [
            {"exitCode": 1, "stderr": "HTTP 502: Bad Gateway", "apply": True}
        ]})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "list", "create", "list"], [c["args"][1] for c in calls])
        self.assertNotIn("--search", calls[-1]["args"])
        state = json.loads((self.root / "gh-state.json").read_text(encoding="utf-8"))
        self.assertEqual(1, len(state["issues"]))

    def test_failed_comment_is_reconciled_before_retry(self):
        result, calls = self.run_helper(existing_title=self.title, gh_plan={"comment": [
            {"exitCode": 1, "stderr": "unexpected EOF"}
        ]})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "comment", "view", "comment"], [c["args"][1] for c in calls])
        self.assertIn("comments", calls[2]["args"])
        self.assertEqual(calls[1]["body"], calls[3]["body"])

    def test_successful_comment_with_lost_response_is_not_repeated(self):
        result, calls = self.run_helper(existing_title=self.title, gh_plan={"comment": [
            {"exitCode": 1, "stderr": "HTTP 504: Gateway Timeout", "apply": True}
        ]})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "comment", "view"], [c["args"][1] for c in calls])
        state = json.loads((self.root / "gh-state.json").read_text(encoding="utf-8"))
        self.assertEqual(1, len(state["comments"]))

    def test_failed_reconciliation_stops_before_repeating_a_write(self):
        result, calls = self.run_helper(existing_title=self.title, gh_plan={
            "comment": [{"exitCode": 1, "stderr": "HTTP 503: Service Unavailable"}],
            "view": [{"exitCode": 1, "stderr": "HTTP 503: Service Unavailable"} for _ in range(3)],
        })
        self.assertNotEqual(0, result.returncode)
        self.assertEqual(["list", "comment", "view", "view", "view"], [c["args"][1] for c in calls])

    def test_malformed_lookup_output_fails_before_a_write(self):
        result, calls = self.run_helper(gh_plan={"list": [{"stdout": "not JSON"}]})
        self.assertNotEqual(0, result.returncode)
        self.assertEqual(["list"], [c["args"][1] for c in calls])

    def test_malformed_comment_readback_stops_before_repeating_a_write(self):
        result, calls = self.run_helper(existing_title=self.title, gh_plan={
            "comment": [{"exitCode": 1, "stderr": "HTTP 503: Service Unavailable"}],
            "view": [{"stdout": '{"comments": null}'}],
        })
        self.assertNotEqual(0, result.returncode)
        self.assertEqual(["list", "comment", "view"], [c["args"][1] for c in calls])

    def test_write_retry_budget_is_bounded_for_create_and_comment(self):
        for operation, readback in (("create", "list"), ("comment", "view")):
            with self.subTest(operation=operation):
                result, calls = self.run_helper(
                    existing_title=self.title if operation == "comment" else "",
                    gh_plan={operation: [{"exitCode": 1, "stderr": "HTTP 503: Service Unavailable"} for _ in range(3)]},
                )
                self.assertNotEqual(0, result.returncode)
                lookups = ["list", "list"] if operation == "create" else ["list"]
                self.assertEqual(lookups + [operation, readback] * 3, [c["args"][1] for c in calls])
                self.assertIn("3 attempts", result.stderr)
                (self.root / "gh-calls.jsonl").unlink()

    def test_blank_create_readback_refuses_to_repeat_a_successful_write(self):
        for output in ("", "  ", "\n\t\n"):
            with self.subTest(output=repr(output)):
                result, calls = self.run_helper(gh_plan={
                    "create": [{"exitCode": 1, "stderr": "HTTP 502: Bad Gateway", "apply": True}],
                    "list": [{}, {}, {"stdout": output}],
                })
                self.assertNotEqual(0, result.returncode)
                self.assertEqual(["list", "list", "create", "list"], [c["args"][1] for c in calls])
                self.assertIn("blank issue readback", result.stderr)
                self.reset_fake()

    def test_rate_limit_403_uses_exponential_minute_backoff(self):
        result, calls = self.run_helper(gh_plan={"list": [
            {"exitCode": 1, "stderr": "HTTP 403: You have exceeded a secondary rate limit"},
            {"exitCode": 1, "stderr": "GraphQL: API rate limit exceeded"},
        ]})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "list", "list", "list", "create"], [c["args"][1] for c in calls])
        self.assertEqual([{"seconds": 60, "afterCalls": 1}, {"seconds": 120, "afterCalls": 2}], self.sleeps())

    def test_rate_limited_write_waits_before_readback(self):
        result, calls = self.run_helper(existing_title=self.title, gh_plan={"comment": [
            {"exitCode": 1, "stderr": "HTTP 403: You have exceeded a secondary rate limit", "apply": True}
        ]})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "comment", "view"], [c["args"][1] for c in calls])
        self.assertEqual([{"seconds": 60, "afterCalls": 2}], self.sleeps())

    def test_retry_after_is_honored_and_excessive_waits_fail_within_budget(self):
        for diagnostic, expected_waits, succeeds in (
            ("HTTP 429: Too Many Requests\nRetry-After: 7", [7], True),
            ("HTTP 429: Too Many Requests\nRetry-After: 181", [], False),
            ("HTTP 403: API rate limit exceeded\nx-ratelimit-reset: 4102444800", [], False),
        ):
            with self.subTest(diagnostic=diagnostic):
                result, calls = self.run_helper(gh_plan={"list": [{"exitCode": 1, "stderr": diagnostic}]})
                self.assertEqual(succeeds, result.returncode == 0, result.stderr)
                self.assertEqual(expected_waits, [wait["seconds"] for wait in self.sleeps()])
                if not succeeds:
                    self.assertEqual(["list"], [c["args"][1] for c in calls])
                    self.assertIn("180-second total wait budget", " ".join(result.stderr.split()))
                self.reset_fake()

    def test_terminal_diagnostic_is_preserved_bounded_and_redacted(self):
        result, calls = self.run_helper(gh_plan={"list": [{
            "exitCode": 1,
            "stderr": "GraphQL: Resource not accessible by integration (createIssue)\n"
                      "Authorization: Bearer SUPER_SECRET\n"
                      "token=fake-token endpoint=https://user:password@example.test/path\n" + "detail" * 200,
        }]})
        self.assertNotEqual(0, result.returncode)
        self.assertEqual(["list"], [c["args"][1] for c in calls])
        self.assertIn("Resource not accessible by integration", result.stderr)
        self.assertNotIn("SUPER_SECRET", result.stderr)
        self.assertNotIn("fake-token", result.stderr)
        self.assertNotIn("password", result.stderr)
        self.assertIn("[REDACTED]", result.stderr)
        self.assertNotIn("detail" * 100, result.stderr)

    def test_summary_root_must_be_an_object(self):
        for summary in ('[{"status":"partial-publish","version":"1.2.3"}]', '[]', 'null', '"text"', '{}', '  '):
            with self.subTest(summary=summary):
                self.reset_fake()
                self.summary_path.write_text(summary, encoding="utf-8")
                result, calls = self.run_helper()
                self.assertNotEqual(0, result.returncode)
                self.assertEqual([], calls)
                # PowerShell inserts diagnostic margin bars when a long TMPDIR wraps a line.
                diagnostic = re.sub(r"\x1b\[[0-?]*[ -/]*[@-~]", "", result.stderr)
                self.assertIn("JSON summary object", " ".join(diagnostic.replace("|", " ").split()))

    def test_create_recovery_adds_current_evidence_to_a_preexisting_incident(self):
        result, calls = self.run_helper(existing_title=self.title, gh_plan={
            "list": [{"stdout": "[]"}, {"stdout": "[]"}],
            "create": [{"exitCode": 1, "stderr": "HTTP 503: Service Unavailable"}],
        })
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["list", "list", "create", "list", "comment"], [c["args"][1] for c in calls])
        self.assertIn("https://github.com/Hexalith/Hexalith.Memories/actions/runs/123456", calls[-1]["body"])
        self.assertIn("Hexalith.Memories.Cli.1.2.3.nupkg", calls[-1]["body"])
        state = json.loads((self.root / "gh-state.json").read_text(encoding="utf-8"))
        self.assertEqual(1, len(state["issues"]))
        self.assertEqual(1, len(state["comments"]))


if __name__ == "__main__":
    unittest.main()
