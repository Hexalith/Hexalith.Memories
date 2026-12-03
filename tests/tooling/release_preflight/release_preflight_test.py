import json
import os
import shutil
import subprocess
import tempfile
import time
import unittest
from contextlib import contextmanager
from pathlib import Path
from typing import Optional


REPO_ROOT = Path(__file__).resolve().parents[3]
SCRIPT = REPO_ROOT / "tools" / "release-preflight.ps1"
PWSH = shutil.which("pwsh")


@contextmanager
def temporary_directory():
    directory = tempfile.TemporaryDirectory()
    try:
        yield directory.name
    finally:
        # Git or antivirus can briefly retain Windows file handles. Removal is
        # idempotent; retry permission failures only, and surface a lasting lock.
        for attempt in range(3):
            try:
                directory.cleanup()
                break
            except PermissionError:
                if attempt == 2:
                    raise
                time.sleep(0.05 * (attempt + 1))


@unittest.skipUnless(PWSH, "PowerShell 7 (pwsh) is required for release preflight execution tests")
class ReleasePreflightTests(unittest.TestCase):
    def test_release_writes_next_version_only_after_destination_proof(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "github-output.txt"
            self._init_repo(repo)
            self._write_destination_probe(repo, 0)
            env = self._environment()
            env["GITHUB_OUTPUT"] = str(output)

            result = self._run_preflight(repo, "-NextVersion", "1.2.3", "-CheckDestinations", env=env)

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertEqual("next-version=1.2.3\n", output.read_text(encoding="utf-8"))

    def test_no_release_writes_no_next_version_or_destination_probe(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            dry_run = Path(temp) / "dry-run.txt"
            output = Path(temp) / "github-output.txt"
            self._init_repo(repo)
            self._write_destination_probe(repo, 77)
            dry_run.write_text("There are no relevant changes, so no new version is released.\n", encoding="utf-8")
            env = self._environment()
            env["GITHUB_OUTPUT"] = str(output)

            result = self._run_preflight(
                repo, "-SemanticReleaseDryRunOutputPath", str(dry_run), "-CheckDestinations", env=env
            )

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertFalse(output.exists())

    def test_occupied_destination_writes_no_next_version(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "github-output.txt"
            self._init_repo(repo)
            self._write_destination_probe(repo, 1)
            env = self._environment()
            env["GITHUB_OUTPUT"] = str(output)

            result = self._run_preflight(repo, "-NextVersion", "1.2.3", "-CheckDestinations", env=env)

            self.assertNotEqual(0, result.returncode)
            self.assertIn("The external version floor and exact NuGet and image destination absence were not proved", result.stdout + result.stderr)
            self.assertFalse(output.exists())

    def test_dispatch_path_writes_dry_run_version_after_destination_proof(self):
        # release.yml calls the preflight with -CheckDestinations and no -NextVersion, so the
        # published next-version output must be the version derived from the dry run.
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            dry_run = Path(temp) / "dry-run.txt"
            output = Path(temp) / "github-output.txt"
            probe_arguments = Path(temp) / "probe-arguments.txt"
            self._init_repo(repo)
            self._write_destination_probe(repo, 0, probe_arguments)
            dry_run.write_text("The next release version is 4.5.6\n", encoding="utf-8")
            env = self._environment()
            env["GITHUB_OUTPUT"] = str(output)

            result = self._run_preflight(
                repo, "-SemanticReleaseDryRunOutputPath", str(dry_run), "-CheckDestinations", env=env
            )

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertEqual(["--version", "4.5.6"], probe_arguments.read_text(encoding="utf-8").splitlines())
            self.assertEqual("next-version=4.5.6\n", output.read_text(encoding="utf-8"))

    @staticmethod
    def _write_destination_probe(repo: Path, exit_code: int, arguments_file: Optional[Path] = None) -> None:
        probe = repo / "tools/check-release-destinations.py"
        probe.parent.mkdir(parents=True)
        record = (
            ""
            if arguments_file is None
            else f"from pathlib import Path\nPath({str(arguments_file)!r}).write_text('\\n'.join(sys.argv[1:]), encoding='utf-8')\n"
        )
        probe.write_text(
            f"import sys\n{record}print('destination probe fixture')\nsys.exit({exit_code})\n",
            encoding="utf-8",
        )

    def test_no_existing_tag_passes(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            self._init_repo(repo)

            result = self._run_preflight(repo, "-NextVersion", "1.2.3")

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn("No stale release tag found for refs/tags/v1.2.3", result.stdout)

    def test_local_tag_collision_fails_exact_ref(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            self._init_repo(repo)
            self._git(repo, "tag", "v1.2.3")
            self._git(repo, "tag", "v1.2.30")

            result = self._run_preflight(repo, "-NextVersion", "1.2.3")

            self.assertNotEqual(0, result.returncode)
            self.assertIn("refs/tags/v1.2.3 already exists locally", result.stdout + result.stderr)

    def test_remote_tag_collision_fails_exact_ref(self):
        with temporary_directory() as temp:
            remote = Path(temp) / "remote.git"
            seed = Path(temp) / "seed"
            repo = Path(temp) / "work"
            self._init_bare_repo(remote)
            self._init_repo(seed)
            self._git(seed, "remote", "add", "origin", str(remote))
            self._git(seed, "tag", "v1.2.3")
            self._git(seed, "push", "origin", "refs/tags/v1.2.3")

            self._init_repo(repo)
            self._git(repo, "remote", "add", "origin", str(remote))

            result = self._run_preflight(repo, "-NextVersion", "1.2.3")

            self.assertNotEqual(0, result.returncode)
            self.assertIn("refs/tags/v1.2.3 already exists on remote 'origin'", result.stdout + result.stderr)

    def test_matching_local_and_remote_tag_collision_fails_on_exact_ref(self):
        with temporary_directory() as temp:
            remote = Path(temp) / "remote.git"
            repo = Path(temp) / "work"
            self._init_bare_repo(remote)
            self._init_repo(repo)
            self._git(repo, "remote", "add", "origin", str(remote))
            self._git(repo, "tag", "v1.2.3")
            self._git(repo, "push", "origin", "refs/tags/v1.2.3")

            result = self._run_preflight(repo, "-NextVersion", "1.2.3")

            self.assertNotEqual(0, result.returncode)
            self.assertIn("refs/tags/v1.2.3 already exists locally", result.stdout + result.stderr)

    def test_similarly_prefixed_remote_tag_does_not_collide(self):
        with temporary_directory() as temp:
            remote = Path(temp) / "remote.git"
            seed = Path(temp) / "seed"
            repo = Path(temp) / "work"
            self._init_bare_repo(remote)
            self._init_repo(seed)
            self._git(seed, "remote", "add", "origin", str(remote))
            self._git(seed, "tag", "v1.2.30")
            self._git(seed, "push", "origin", "refs/tags/v1.2.30")

            self._init_repo(repo)
            self._git(repo, "remote", "add", "origin", str(remote))

            result = self._run_preflight(repo, "-NextVersion", "1.2.3")

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn("No stale release tag found for refs/tags/v1.2.3", result.stdout)

    def test_prepare_hook_rechecks_tag_after_packing_and_terminal_source_proof(self):
        release = json.loads((REPO_ROOT / ".releaserc.json").read_text(encoding="utf-8"))
        exec_plugin = next(
            plugin for plugin in release["plugins"]
            if isinstance(plugin, list) and plugin[0] == "@semantic-release/exec"
        )
        prepare_hook = exec_plugin[1]["prepareCmd"].replace("${nextRelease.version}", "1.2.3")
        cases = (
            ("unrelated-tag", 0, "No stale release tag found for refs/tags/v1.2.3"),
            ("remote-same-commit", 1, "refs/tags/v1.2.3 already exists on remote 'origin'"),
            ("local-tag", 1, "refs/tags/v1.2.3 already exists locally"),
            ("missing-remote", 1, "Remote 'origin' is not configured; tag absence has not been established"),
            ("unreachable-remote", 1, "git ls-remote --tags origin refs/tags/v1.2.3 failed"),
        )
        for scenario, expected_exit, diagnostic in cases:
            with self.subTest(scenario=scenario), temporary_directory() as temp:
                repo = Path(temp) / "work"
                remote = Path(temp) / "remote.git"
                self._init_repo(repo)
                self._git(None, "clone", "--bare", "--no-tags", str(repo), str(remote))
                self._git(repo, "remote", "add", "origin", str(remote))
                self._git(remote, "update-ref", "refs/tags/v1.2.30", "HEAD")
                self.assertEqual(0, self._run_preflight(repo, "-NextVersion", "1.2.3").returncode)

                tools = repo / "tools"
                tools.mkdir()
                shutil.copyfile(SCRIPT, tools / SCRIPT.name)
                (tools / "pack-release.ps1").write_text(
                    "param([string] $Version, [string] $OutputDirectory)\n"
                    "Set-Content -LiteralPath 'packed' -Value $Version\n", encoding="utf-8"
                )
                (tools / "check-release-destinations.py").write_text(
                    "from pathlib import Path\n"
                    "assert Path('packed').read_text().strip() == '1.2.3'\n"
                    "Path('destinations-checked').touch()\n", encoding="utf-8"
                )
                (tools / "check-release-source.py").write_text(
                    "import os\n"
                    "import subprocess\n"
                    "from pathlib import Path\n"
                    "assert Path('destinations-checked').is_file()\n"
                    "change = os.environ['RELEASE_TAG_FIXTURE_CHANGE']\n"
                    "changes = {\n"
                    "    'remote-same-commit': ['-C', '../remote.git', 'update-ref', 'refs/tags/v1.2.3', 'HEAD'],\n"
                    "    'local-tag': ['tag', 'v1.2.3'],\n"
                    "    'missing-remote': ['remote', 'remove', 'origin'],\n"
                    "    'unreachable-remote': ['remote', 'set-url', 'origin', '../unreachable.git'],\n"
                    "}\n"
                    "if change in changes:\n"
                    "    subprocess.run(['git', *changes[change]], check=True)\n"
                    "Path('source-checked').touch()\n", encoding="utf-8"
                )

                output = repo / "github-output.txt"
                env = self._environment() | {
                    "GITHUB_OUTPUT": str(output),
                    "HEXALITH_RELEASE_CLASSIFICATION_ONLY": "true",
                    "RELEASE_TAG_FIXTURE_CHANGE": scenario,
                }
                result = subprocess.run(
                    prepare_hook, shell=True, check=False, cwd=repo, env=env,
                    text=True, encoding="utf-8", errors="replace", capture_output=True, timeout=30,
                )

                self.assertTrue((repo / "source-checked").is_file(), result.stdout + result.stderr)
                self.assertEqual(expected_exit, result.returncode, result.stdout + result.stderr)
                self.assertIn(diagnostic, result.stdout + result.stderr)
                self.assertFalse(output.exists())

    def test_semantic_release_no_release_output_exits_successfully(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text("There are no relevant changes, so no new version is released.\n", encoding="utf-8")

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn("semantic-release dry-run reported no release", result.stdout)

    def test_semantic_release_ansi_no_release_output_exits_successfully(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "\x1b[90m[4:12:33 PM]\x1b[39m \x1b[90m[semantic-release]\x1b[39m \x1b[90m›\x1b[39m "
                "\x1b[35mℹ \x1b[39m There are no \x1b[32mrelevant changes\x1b[39m, so no new version is released.\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn("semantic-release dry-run reported no release", result.stdout)

    def test_semantic_release_stale_checkout_output_exits_successfully_without_remote_probe(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            unreachable_remote = Path(temp) / "must-not-be-probed.git"
            self._init_repo(repo)
            self._git(repo, "remote", "add", "origin", str(unreachable_remote))
            output.write_text(
                "The local branch main is behind the remote one, therefore a new version won't be published.\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn("stale checkout", result.stdout)
            self.assertIn("no release or tag check required", result.stdout)
            self.assertNotIn("No stale release tag found", result.stdout)

    def test_guarded_preflight_rejects_stale_checkout_without_next_version(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            github_output = Path(temp) / "github-output.txt"
            self._init_repo(repo)
            output.write_text(
                "The local branch main is behind the remote one, therefore a new version won't be published.\n",
                encoding="utf-8",
            )
            env = self._environment()
            env["GITHUB_OUTPUT"] = str(github_output)

            result = self._run_preflight(
                repo, "-SemanticReleaseDryRunOutputPath", str(output), "-CheckDestinations", env=env
            )

            self.assertNotEqual(0, result.returncode)
            self.assertIn("guarded release preflight refuses", result.stderr)
            self.assertFalse(github_output.exists())

    def test_semantic_release_logger_prefixed_stale_checkout_exits_successfully(self):
        logger_lines = (
            "[4:12:33 PM] [semantic-release] › ℹ  The local branch main is behind the remote one, therefore a new version won't be published.\n",
            "\x1b[90m[4:12:33 PM]\x1b[39m \x1b[90m[semantic-release]\x1b[39m \x1b[90m›\x1b[39m "
            "\x1b[35mℹ \x1b[39m The local branch main is behind the remote one, therefore a new version won't be published.\n",
        )

        for logger_line in logger_lines:
            with self.subTest(logger_line=logger_line), temporary_directory() as temp:
                repo = Path(temp) / "work"
                output = Path(temp) / "dry-run.txt"
                unreachable_remote = Path(temp) / "must-not-be-probed.git"
                self._init_repo(repo)
                self._git(repo, "remote", "add", "origin", str(unreachable_remote))
                output.write_text(logger_line, encoding="utf-8")

                result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertIn("stale checkout", result.stdout)

    def test_semantic_release_unknown_success_output_fails_loudly(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text("semantic-release completed without a recognized terminal result.\n", encoding="utf-8")

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertNotEqual(0, result.returncode)
            combined = result.stdout + result.stderr
            self.assertIn("terminal outcome could not be parsed", combined)
            self.assertIn("The local branch main is behind the remote one", combined)

    def test_semantic_release_case_variant_or_approximate_stale_output_fails_loudly(self):
        outputs = (
            "The local branch main is Behind the remote one, therefore a new version won't be published.\n",
            "The local branch main is behind its remote one, therefore a new version won't be published.\n",
        )

        for dry_run_output in outputs:
            with self.subTest(dry_run_output=dry_run_output), temporary_directory() as temp:
                repo = Path(temp) / "work"
                output = Path(temp) / "dry-run.txt"
                self._init_repo(repo)
                output.write_text(dry_run_output, encoding="utf-8")

                result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

                self.assertNotEqual(0, result.returncode)
                self.assertIn("terminal outcome could not be parsed", result.stdout + result.stderr)

    def test_semantic_release_quoted_or_embedded_stale_output_fails_loudly(self):
        stale_sentence = "The local branch main is behind the remote one, therefore a new version won't be published."
        outputs = (
            f'"{stale_sentence}"\n',
            f'semantic-release said "{stale_sentence}" and stopped.\n',
        )

        for dry_run_output in outputs:
            with self.subTest(dry_run_output=dry_run_output), temporary_directory() as temp:
                repo = Path(temp) / "work"
                output = Path(temp) / "dry-run.txt"
                self._init_repo(repo)
                output.write_text(dry_run_output, encoding="utf-8")

                result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

                self.assertNotEqual(0, result.returncode)
                self.assertIn("terminal outcome could not be parsed", result.stdout + result.stderr)

    def test_semantic_release_non_main_stale_output_fails_loudly(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "The local branch release is behind the remote one, therefore a new version won't be published.\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertNotEqual(0, result.returncode)
            self.assertIn("terminal outcome could not be parsed", result.stdout + result.stderr)

    def test_semantic_release_stale_checkout_plus_version_fails_as_mixed_outcome(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "The local branch main is behind the remote one, therefore a new version won't be published.\n"
                "The next release version is 1.2.3\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertNotEqual(0, result.returncode)
            combined = result.stdout + result.stderr
            self.assertIn("multiple terminal outcomes", combined)
            self.assertIn("stale checkout", combined)
            self.assertIn("next release version 1.2.3", combined)

    def test_semantic_release_stale_checkout_plus_no_release_fails_as_mixed_outcome(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "The local branch main is behind the remote one, therefore a new version won't be published.\n"
                "There are no relevant changes, so no new version is released.\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertNotEqual(0, result.returncode)
            combined = result.stdout + result.stderr
            self.assertIn("multiple terminal outcomes", combined)
            self.assertIn("stale checkout", combined)
            self.assertIn("no release", combined)

    def test_semantic_release_stale_checkout_plus_malformed_version_fails_loudly(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "The local branch main is behind the remote one, therefore a new version won't be published.\n"
                "The next release version is not-semver\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertNotEqual(0, result.returncode)
            combined = result.stdout + result.stderr
            self.assertIn("malformed next-release marker", combined)
            self.assertIn("stale checkout", combined)

    def test_semantic_release_version_plus_no_release_fails_as_mixed_outcome(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "The next release version is 1.2.3\n"
                "There are no relevant changes, so no new version is released.\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertNotEqual(0, result.returncode)
            combined = result.stdout + result.stderr
            self.assertIn("multiple terminal outcomes", combined)
            self.assertIn("next release version 1.2.3", combined)
            self.assertIn("no release", combined)

    def test_semantic_release_valid_plus_malformed_version_fails_loudly(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "The next release version is 1.2.3\n"
                "The next release version is invalid\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertNotEqual(0, result.returncode)
            combined = result.stdout + result.stderr
            self.assertIn("malformed next-release marker", combined)
            self.assertIn("next release version 1.2.3", combined)

    def test_semantic_release_no_release_plus_malformed_version_fails_loudly(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "There are no relevant changes, so no new version is released.\n"
                "The next release version is invalid\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertNotEqual(0, result.returncode)
            combined = result.stdout + result.stderr
            self.assertIn("malformed next-release marker", combined)
            self.assertIn("no release", combined)

    def test_semantic_release_positive_dry_run_output_resolves_next_version(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "[semantic-release] > Run automated release from branch main\n"
                "[semantic-release] > Found 3 commits since last release\n"
                "The next release version is 1.2.3\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn("No stale release tag found for refs/tags/v1.2.3", result.stdout)

    def test_semantic_release_ansi_positive_dry_run_output_resolves_next_version(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "\x1b[90m[4:12:33 PM]\x1b[39m \x1b[90m[semantic-release]\x1b[39m \x1b[90m›\x1b[39m "
                "\x1b[35mℹ \x1b[39m The next release version is \x1b[32m1.2.3\x1b[39m\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn("No stale release tag found for refs/tags/v1.2.3", result.stdout)

    def test_semantic_release_payload_terminal_phrases_are_ignored_when_genuine_outcome_exists(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "[4:12:30 PM] [semantic-release] [@semantic-release/release-notes-generator] › ℹ  The next release version is 9.9.9\n"
                "Release notes quote: The local branch main is behind the remote one, therefore a new version won't be published.\n"
                "[4:12:33 PM] [semantic-release] › ℹ  The next release version is 1.2.3\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn("No stale release tag found for refs/tags/v1.2.3", result.stdout)
            self.assertNotIn("refs/tags/v9.9.9", result.stdout)

    def test_semantic_release_payload_terminal_phrases_without_genuine_outcome_fail_as_unknown(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "[4:12:30 PM] [semantic-release] [@semantic-release/release-notes-generator] › ℹ  The next release version is 9.9.9\n"
                "Release notes quote: The local branch main is behind the remote one, therefore a new version won't be published.\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertNotEqual(0, result.returncode)
            self.assertIn("terminal outcome could not be parsed", result.stdout + result.stderr)

    def test_live_structured_version_reaches_destinations_without_english_version_logs(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            probe_arguments = Path(temp) / "probe-arguments.txt"
            self._init_repo(repo)
            self._write_destination_probe(repo, 0, probe_arguments)

            result = self._run_classifier_fixture(
                repo, '{"version":"1.2.3-rc.1+build.001"}',
                (
                    "[4:12:33 PM] [semantic-release] › ℹ  Nächste Veröffentlichung: 1.2.3-rc.1+build.001",
                    "[4:12:34 PM] [semantic-release] › ℹ  The next release version is 9.9.9",
                    "There are no relevant changes, so no new version is released.",
                ),
                check_destinations=True,
            )

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertEqual(["--version", "1.2.3-rc.1+build.001"], probe_arguments.read_text().splitlines())
            self.assertEqual("next-version=1.2.3-rc.1+build.001\n", (repo / "github-output").read_text())

    def test_live_classifier_requires_one_valid_result_before_release_checks(self):
        for result_json in (
            None,
            '{"version":"01.2.3"}',
            '{"Version":"1.2.3"}',
            '{"version":"1.2.3","version":"9.9.9"}',
            '{"version":"1.2.3"}{"version":"9.9.9"}',
            '{"version":123}',
            '[{"version":"1.2.3"}]',
            'null',
        ):
            with self.subTest(result_json=result_json), temporary_directory() as temp:
                repo = Path(temp) / "work"
                self._init_repo(repo)
                self._git(repo, "tag", "v1.2.3")

                result = self._run_classifier_fixture(
                    repo, result_json, ("[4:12:33 PM] [semantic-release] › ℹ  The next release version is 1.2.3",),
                )

                self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                self.assertIn("exactly one structured version result", result.stderr)
                self.assertNotIn("already exists locally", result.stderr)
                self.assertFalse((repo / "github-output").exists())

    def test_live_classifier_refuses_result_written_by_failed_child(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            self._init_repo(repo)

            private_output = "private classifier diagnostic fixture must not be echoed"
            result = self._run_classifier_fixture(
                repo, '{"version":"1.2.3"}', (private_output,), exit_code=22, native_exit=True,
            )

            self.assertEqual(1, result.returncode, result.stdout + result.stderr)
            self.assertIn("semantic-release dry-run failed with exit code 22", result.stderr)
            self.assertIn("Node version and a Git version supported by semantic-release", result.stderr)
            self.assertIn("npm run release:dry-run -- --help", result.stderr)
            self.assertNotIn(private_output, result.stdout + result.stderr)
            self.assertFalse((repo / "github-output").exists())

    def test_live_classifier_null_preserves_negative_and_conflicting_outcomes(self):
        prefix = "[4:12:33 PM] [semantic-release] › ℹ  "
        no_release = prefix + "There are no relevant changes, so no new version is released."
        stale = prefix + "The local branch main is behind the remote one, therefore a new version won't be published."
        text_only_positive = prefix + "There is no previous release, the next release version is 9.9.9"
        for result_json, records, guarded, exit_code, diagnostic in (
            ('{"version":null}', (text_only_positive,), True, 1, "terminal outcome could not be parsed"),
            ('{"version":null}', (no_release,), True, 0, "reported no release"),
            ('{"version":null}', (stale,), False, 0, "reported a stale checkout"),
            ('{"version":null}', (stale,), True, 1, "guarded release preflight refuses"),
            ('{"version":null}', (stale, no_release), True, 1, "multiple terminal outcomes"),
            ('{"version":null}', (text_only_positive, no_release), True, 1, "conflicting positive and negative"),
            ('{"version":null}', (text_only_positive, stale), True, 1, "conflicting positive and negative"),
            ('{"version":"1.2.3"}', (stale,), True, 1, "multiple terminal outcomes"),
            ('{"version":"1.2.3"}', (no_release,), True, 1, "multiple terminal outcomes"),
        ):
            with self.subTest(records=records, guarded=guarded), temporary_directory() as temp:
                repo = Path(temp) / "work"
                probe_arguments = Path(temp) / "probe-arguments.txt"
                self._init_repo(repo)
                self._write_destination_probe(repo, 0, probe_arguments)

                result = self._run_classifier_fixture(repo, result_json, records, check_destinations=guarded)

                self.assertEqual(exit_code, result.returncode, result.stdout + result.stderr)
                self.assertIn(diagnostic, result.stdout + result.stderr)
                self.assertFalse((repo / "github-output").exists())
                self.assertFalse(probe_arguments.exists())

    def test_semantic_release_dry_run_with_multiple_distinct_versions_fails_loudly(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "The next release version is 1.2.3\n"
                "The next release version is 1.3.0\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertNotEqual(0, result.returncode)
            combined = result.stdout + result.stderr
            self.assertIn("multiple distinct next-release versions", combined)
            self.assertIn("1.2.3", combined)
            self.assertIn("1.3.0", combined)

    def test_next_version_with_leading_v_is_rejected(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            self._init_repo(repo)

            result = self._run_preflight(repo, "-NextVersion", "v1.2.3")

            self.assertNotEqual(0, result.returncode)
            self.assertIn("does not match the expected semver shape", result.stdout + result.stderr)

    def test_all_version_inputs_enforce_semver_2(self):
        markers = (
            "The next release version is",
            "There is no previous release, the next release version is",
        )
        cases = (
            ("0.10.20", True),
            ("1.2.3+001.Sha-ABC", True),
            ("1.2.3-rc.0.01alpha.--+build.001", True),
            ("01.2.3", False),
            ("1.02.3", False),
            ("1.2.03", False),
            ("1.2.3-rc.01", False),
            ("1.2.3-rc..1", False),
            ("1.2.3+build.", False),
            ("1.2.3-rc+", False),
            ("1.2.3-rc+sha_123", False),
            ("1.2.3-rc.١", False),
            ("1.2.3 trailing text", False),
            ("1.2.3 ", False),
            ("", False),
        )
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            dry_run = Path(temp) / "dry-run.txt"
            fallback_dry_run = Path(temp) / "fallback-dry-run.txt"
            self._init_repo(repo)
            # Keep even empty direct input local if it regresses to a dry run.
            fallback_dry_run.write_text("The next release version is 9.9.9\n", encoding="utf-8")
            for version, is_valid in cases:
                for marker in (None, *markers):
                    with self.subTest(version=version, marker=marker):
                        if marker is None:
                            result = self._run_preflight(
                                repo, "-NextVersion", version,
                                "-SemanticReleaseDryRunOutputPath", str(fallback_dry_run),
                            )
                            diagnostic = "does not match the expected semver shape"
                        else:
                            dry_run.write_text(
                                f"[4:12:33 PM] [semantic-release] › ℹ  {marker} {version}\n",
                                encoding="utf-8",
                            )
                            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(dry_run))
                            diagnostic = "malformed next-release marker"

                        self.assertEqual(0 if is_valid else 1, result.returncode, result.stdout + result.stderr)
                        if is_valid:
                            self.assertIn(f"No stale release tag found for refs/tags/v{version}.", result.stdout)
                        else:
                            self.assertIn(diagnostic, result.stderr)

    def test_next_version_rejects_trailing_newline(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            self._init_repo(repo)

            result = self._run_preflight(repo, "-NextVersion", "1.2.3\n")

            self.assertEqual(1, result.returncode, result.stdout + result.stderr)
            self.assertIn("does not match the expected semver shape", result.stderr)

    def test_classification_only_validates_direct_version_without_probing(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "unused"
            env = self._environment()
            env["HEXALITH_RELEASE_CLASSIFICATION_ONLY"] = "true"

            accepted = self._run_preflight(repo, "-NextVersion", "1.2.3-rc.1+build", "-CheckDestinations", env=env)
            rejected = self._run_preflight(repo, "-NextVersion", "1.2.3-rc.01", "-CheckDestinations", env=env)

            self.assertEqual(0, accepted.returncode, accepted.stdout + accepted.stderr)
            self.assertIn("classification only", accepted.stdout)
            self.assertEqual(1, rejected.returncode, rejected.stdout + rejected.stderr)
            self.assertIn("does not match the expected semver shape", rejected.stderr)

    def test_invalid_semver_marker_fails_alongside_valid_version(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            dry_run = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            for marker in (
                "The next release version is",
                "There is no previous release, the next release version is",
            ):
                with self.subTest(marker=marker):
                    dry_run.write_text(
                        "The next release version is 1.2.3-rc.1+build.001\n"
                        f"{marker} 1.2.3-rc.01\n",
                        encoding="utf-8",
                    )

                    result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(dry_run))

                    self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                    self.assertIn("malformed next-release marker", result.stderr)
                    self.assertIn("recognized terminal outcomes: next release version 1.2.3-rc.1+build.001", result.stderr)

    def test_first_release_marker_resolves_version(self):
        marker = "There is no previous release, the next release version is 1.0.0-beta.1"
        for record in (
            marker,
            f"[4:12:33 PM] [semantic-release] › ℹ  {marker}",
            f"\x1b[90m[4:12:33 PM]\x1b[39m [semantic-release] › ℹ  \x1b[32m{marker}\x1b[39m",
        ):
            with self.subTest(record=record), temporary_directory() as temp:
                repo = Path(temp) / "work"
                output = Path(temp) / "dry-run.txt"
                self._init_repo(repo)
                output.write_text(record + "\n", encoding="utf-8")

                result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertIn("No stale release tag found for refs/tags/v1.0.0-beta.1", result.stdout)

    def test_first_release_marker_still_checks_tag_collision(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            self._git(repo, "tag", "v1.0.0")
            output.write_text(
                "There is no previous release, the next release version is 1.0.0\n", encoding="utf-8"
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertEqual(1, result.returncode)
            self.assertIn("refs/tags/v1.0.0 already exists locally", result.stderr)

    def test_first_release_malformed_marker_is_rejected_even_with_valid_outcome(self):
        for version in ("invalid", "v1.0.0", "1.0.0 trailing text", ""):
            with self.subTest(version=version), temporary_directory() as temp:
                repo = Path(temp) / "work"
                output = Path(temp) / "dry-run.txt"
                self._init_repo(repo)
                output.write_text(
                    "The next release version is 1.2.3\n"
                    f"There is no previous release, the next release version is {version}\n",
                    encoding="utf-8",
                )

                result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

                self.assertEqual(1, result.returncode)
                self.assertIn("malformed next-release marker", result.stderr)
                self.assertIn("Expected 'The next release version is <version>'", result.stderr)
                self.assertIn("or 'There is no previous release, the next release version is <version>'", result.stderr)

    def test_first_release_conflicting_outcome_is_rejected(self):
        for other_record, expected in (
            ("The next release version is 1.2.3", "multiple distinct next-release versions"),
            ("There are no relevant changes, so no new version is released.", "multiple terminal outcomes"),
            ("The local branch main is behind the remote one, therefore a new version won't be published.",
             "multiple terminal outcomes"),
        ):
            with self.subTest(other_record=other_record), temporary_directory() as temp:
                repo = Path(temp) / "work"
                output = Path(temp) / "dry-run.txt"
                self._init_repo(repo)
                output.write_text(
                    f"{other_record}\nThere is no previous release, the next release version is 1.0.0\n",
                    encoding="utf-8",
                )

                result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

                self.assertEqual(1, result.returncode)
                self.assertIn(expected, result.stderr)

    def test_first_release_payload_records_cannot_override_logger_outcome(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            output = Path(temp) / "dry-run.txt"
            self._init_repo(repo)
            output.write_text(
                "Release notes quote: There is no previous release, the next release version is 9.9.9\n"
                "[4:12:30 PM] [semantic-release] [plugin] › ℹ  There is no previous release, the next release version is 9.9.9\n"
                "[4:12:33 PM] [semantic-release] › ℹ  There is no previous release, the next release version is 1.0.0\n",
                encoding="utf-8",
            )

            result = self._run_preflight(repo, "-SemanticReleaseDryRunOutputPath", str(output))

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn("No stale release tag found for refs/tags/v1.0.0", result.stdout)
            self.assertNotIn("refs/tags/v9.9.9", result.stdout)

    def test_invalid_repository_path_has_actionable_diagnostic(self):
        with temporary_directory() as temp:
            file_path = Path(temp) / "a-file"
            file_path.write_text("not a directory\n", encoding="utf-8")
            non_git = Path(temp) / "not-a-repo"
            non_git.mkdir()
            for repo in (Path(temp) / "missing", file_path, non_git):
                with self.subTest(repo=repo):
                    result = self._run_preflight(repo, "-NextVersion", "1.2.3")

                    self.assertEqual(1, result.returncode)
                    self.assertIn("RepositoryPath", result.stderr)
                    self.assertIn(str(repo), result.stderr)
                    self.assertIn("existing Git working directory", result.stderr)

    def test_local_ref_probe_failure_keeps_original_details_and_stops_before_remote(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            self._init_repo(repo)
            self._git(repo, "remote", "add", "origin", str(Path(temp) / "must-not-be-probed.git"))

            result = self._run_git_fixture(repo, "ref-error")

            self.assertEqual(1, result.returncode)
            self.assertIn("Local tag-ref probe failed for refs/tags/v1.2.3", result.stderr)
            self.assertIn("Inspect", result.stderr)
            self.assertIn("exit code 128", result.stderr)
            self.assertIn("fixture ref database unreadable", result.stderr)
            self.assertNotIn("No stale release tag found", result.stdout)
            self.assertFalse((repo / "remote-probed").exists())

    def test_failure_reports_inner_exception_and_script_stack(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            self._init_repo(repo)
            self._git(repo, "remote", "add", "origin", str(Path(temp) / "must-not-be-probed.git"))

            result = self._run_git_fixture(repo, "nested-error")

            self.assertEqual(1, result.returncode)
            self.assertIn("outer fixture failure", result.stderr)
            self.assertIn("inner fixture detail", result.stderr)
            self.assertIn("Invoke-GitCommand", result.stderr)
            self.assertIn("release-preflight.ps1", result.stderr)
            self.assertFalse((repo / "remote-probed").exists())

    def test_peeled_only_remote_ref_uses_exact_tag_matching(self):
        for scenario, expected_exit in (("peeled-exact", 1), ("peeled-prefix", 0)):
            with self.subTest(scenario=scenario), temporary_directory() as temp:
                repo = Path(temp) / "work"
                self._init_repo(repo)
                self._git(repo, "remote", "add", "origin", str(Path(temp) / "unused.git"))

                result = self._run_git_fixture(repo, scenario)

                self.assertEqual(expected_exit, result.returncode, result.stdout + result.stderr)
                self.assertTrue((repo / "remote-probed").exists())
                if expected_exit:
                    self.assertIn("refs/tags/v1.2.3 already exists on remote 'origin'", result.stderr)
                else:
                    self.assertIn("No stale release tag found for refs/tags/v1.2.3", result.stdout)

    def test_remote_tag_probe_retries_transient_failures_on_each_path(self):
        for mode in ("normal", "terminal", "guarded"):
            with self.subTest(mode=mode), temporary_directory() as temp:
                repo = Path(temp) / "work"
                destination_probes = Path(temp) / "destination-probes.txt"
                self._init_repo(repo)
                self._git(repo, "remote", "add", "origin", str(Path(temp) / "unused.git"))
                self._write_destination_probe(repo, 0, destination_probes)
                probe = repo / "tools/check-release-destinations.py"
                probe.write_text(
                    "from pathlib import Path\n"
                    "assert Path('remote-probed').read_text().splitlines() == ['yes'] * 3\n"
                    + probe.read_text(encoding="utf-8"),
                    encoding="utf-8",
                )

                result = self._run_git_fixture(repo, "recover", mode=mode)

                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertEqual(["yes"] * 3, (repo / "remote-probed").read_text().splitlines())
                self.assertEqual(["1", "2"], (repo / "retry-delays").read_text().splitlines())
                self.assertIn("No stale release tag found for refs/tags/v1.2.3", result.stdout)
                if mode == "terminal":
                    self.assertFalse((repo / "github-output").exists())
                else:
                    self.assertEqual("next-version=1.2.3\n", (repo / "github-output").read_text())
                if mode == "guarded":
                    self.assertEqual(["--version", "1.2.3"], destination_probes.read_text().splitlines())
                else:
                    self.assertFalse(destination_probes.exists())

    def test_remote_tag_probe_exhaustion_preserves_unverified_absence(self):
        for mode in ("terminal", "guarded"):
            with self.subTest(mode=mode), temporary_directory() as temp:
                repo = Path(temp) / "work"
                destination_probes = Path(temp) / "destination-probes.txt"
                self._init_repo(repo)
                self._git(repo, "remote", "add", "origin", str(Path(temp) / "unused.git"))
                self._write_destination_probe(repo, 0, destination_probes)

                result = self._run_git_fixture(repo, "exhaust", mode=mode)

                self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                self.assertEqual(["yes"] * 3, (repo / "remote-probed").read_text().splitlines())
                self.assertEqual(["1", "2"], (repo / "retry-delays").read_text().splitlines())
                self.assertIn("git ls-remote --tags origin refs/tags/v1.2.3 failed", result.stderr)
                self.assertIn("Connection timed out", result.stderr)
                self.assertNotIn("No stale release tag found", result.stdout)
                self.assertFalse((repo / "github-output").exists())
                self.assertFalse(destination_probes.exists())

    def test_remote_tag_probe_classifies_native_exits_under_caller_stop_preferences(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            self._init_repo(repo)
            self._git(repo, "remote", "add", "origin", str(Path(temp) / "unused.git"))

            result = self._run_git_fixture(repo, "native-recover")

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertEqual(["yes"] * 2, (repo / "remote-probed").read_text().splitlines())
            self.assertEqual(["1"], (repo / "retry-delays").read_text().splitlines())
            self.assertEqual("next-version=1.2.3\n", (repo / "github-output").read_text())

    def test_remote_tag_probe_retries_ordered_openssh_banner_timeout(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            self._init_repo(repo)
            self._git(repo, "remote", "add", "origin", str(Path(temp) / "unused.git"))

            result = self._run_git_fixture(repo, "banner-recover")

            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertEqual(["yes"] * 2, (repo / "remote-probed").read_text().splitlines())
            self.assertEqual(["1"], (repo / "retry-delays").read_text().splitlines())
            self.assertEqual("next-version=1.2.3\n", (repo / "github-output").read_text())

    def test_remote_tag_probe_fails_without_retrying_likely_permanent_errors(self):
        for scenario, diagnostic in (
            ("auth", "Authentication failed"),
            ("mixed", "Authentication failed"),
            ("banner-auth", "Authentication failed"),
            ("unknown", "unexpected fixture error"),
            ("partial", "a" * 40 + "\trefs/tags/v1.2.3"),
            ("unclassified-exit", "exit code 2"),
        ):
            with self.subTest(scenario=scenario), temporary_directory() as temp:
                repo = Path(temp) / "work"
                self._init_repo(repo)
                self._git(repo, "remote", "add", "origin", str(Path(temp) / "unused.git"))

                result = self._run_git_fixture(repo, scenario)

                self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                self.assertEqual(["yes"], (repo / "remote-probed").read_text().splitlines())
                self.assertFalse((repo / "retry-delays").exists())
                self.assertIn(diagnostic, result.stderr)
                self.assertNotIn("No stale release tag found", result.stdout)
                self.assertFalse((repo / "github-output").exists())

    def test_remote_tag_collision_after_retry_stops_without_another_attempt(self):
        with temporary_directory() as temp:
            repo = Path(temp) / "work"
            self._init_repo(repo)
            self._git(repo, "remote", "add", "origin", str(Path(temp) / "unused.git"))

            result = self._run_git_fixture(repo, "collision")

            self.assertEqual(1, result.returncode, result.stdout + result.stderr)
            self.assertEqual(["yes"] * 2, (repo / "remote-probed").read_text().splitlines())
            self.assertEqual(["1"], (repo / "retry-delays").read_text().splitlines())
            self.assertIn("refs/tags/v1.2.3 already exists on remote 'origin'", result.stderr)
            self.assertFalse((repo / "github-output").exists())

    def _run_classifier_fixture(
        self, repo: Path, result_json: Optional[str], records: tuple[str, ...],
        *, check_destinations: bool = False, exit_code: int = 0, native_exit: bool = False,
    ) -> subprocess.CompletedProcess[str]:
        wrapper = repo / "classifier-fixture.ps1"
        wrapper.write_text(
            "param([string] $ScriptPath, [string] $RepositoryPath, [switch] $CheckDestinations)\n"
            "if ($env:PREFLIGHT_FIXTURE_NATIVE_EXIT -ceq 'true') { $PSNativeCommandUseErrorActionPreference = $true }\n"
            "function global:node {\n"
            "    if ($env:HEXALITH_RELEASE_CLASSIFICATION_ONLY -cne 'true' -or $args.Count -ne 2 -or "
            "(Split-Path -Leaf $args[0]) -cne 'classify-semantic-release.mjs') {\n"
            "        throw 'unexpected classifier arguments or mode'\n"
            "    }\n"
            "    Set-Content -LiteralPath 'classifier-result-path' -Value $args[1]\n"
            "    if (![string]::IsNullOrEmpty($env:PREFLIGHT_FIXTURE_JSON)) {\n"
            "        [System.IO.File]::WriteAllText($args[1], $env:PREFLIGHT_FIXTURE_JSON)\n"
            "    }\n"
            "    Write-Output $env:PREFLIGHT_FIXTURE_LOG\n"
            "    if ($env:PREFLIGHT_FIXTURE_NATIVE_EXIT -ceq 'true') {\n"
            "        & pwsh -NoLogo -NoProfile -Command 'exit ([int]$env:PREFLIGHT_FIXTURE_EXIT_CODE)'\n"
            "        return\n"
            "    }\n"
            "    $global:LASTEXITCODE = [int]$env:PREFLIGHT_FIXTURE_EXIT_CODE\n"
            "}\n"
            "& $ScriptPath -RepositoryPath $RepositoryPath -CheckDestinations:$CheckDestinations\n"
            "exit $LASTEXITCODE\n",
            encoding="utf-8",
        )
        env = self._environment()
        env["PREFLIGHT_FIXTURE_JSON"] = result_json or ""
        env["PREFLIGHT_FIXTURE_LOG"] = "\n".join(records)
        env["PREFLIGHT_FIXTURE_EXIT_CODE"] = str(exit_code)
        env["PREFLIGHT_FIXTURE_NATIVE_EXIT"] = str(native_exit).lower()
        env["GITHUB_OUTPUT"] = str(repo / "github-output")
        command = [PWSH, "-NoLogo", "-NoProfile", "-File", str(wrapper), str(SCRIPT), str(repo)]
        if check_destinations:
            command.append("-CheckDestinations")
        result = subprocess.run(
            command, check=False, text=True, capture_output=True, cwd=REPO_ROOT,
            env=env, encoding="utf-8", errors="replace",
        )
        result_path = repo / "classifier-result-path"
        self.assertTrue(result_path.exists(), result.stdout + result.stderr)
        self.assertFalse(
            Path(result_path.read_text(encoding="utf-8").strip()).exists(),
            "temporary classifier result was not removed",
        )
        return result

    def _run_git_fixture(
        self, repo: Path, scenario: str, *, mode: str = "normal",
    ) -> subprocess.CompletedProcess[str]:
        wrapper = repo / "preflight-fixture.ps1"
        wrapper.write_text(
            "param([string] $ScriptPath, [string] $RepositoryPath, [string] $Scenario, [string] $Mode)\n"
            "$global:PreflightFixtureScenario = $Scenario\n"
            "$global:PreflightFixtureRepository = $RepositoryPath\n"
            "$global:PreflightFixtureRealGit = @(Get-Command git -CommandType Application)[0].Source\n"
            "$global:PreflightFixtureProbeCount = 0\n"
            "if ($Scenario -eq 'native-recover') {\n"
            "    $PSNativeCommandUseErrorActionPreference = $true\n"
            "    $WarningPreference = 'Stop'\n"
            "}\n"
            "function global:Start-Sleep {\n"
            "    param([int] $Seconds)\n"
            "    Add-Content -LiteralPath (Join-Path $global:PreflightFixtureRepository 'retry-delays') -Value $Seconds\n"
            "}\n"
            "function global:git {\n"
            "    if ($args -contains 'show-ref') {\n"
            "        if ($global:PreflightFixtureScenario -eq 'ref-error') {\n"
            "            Write-Error 'fixture ref database unreadable' -ErrorAction Continue\n"
            "            $global:LASTEXITCODE = 128\n"
            "            return\n"
            "        }\n"
            "        if ($global:PreflightFixtureScenario -eq 'nested-error') {\n"
            "            throw [System.InvalidOperationException]::new('outer fixture failure',\n"
            "                [System.IO.IOException]::new('inner fixture detail'))\n"
            "        }\n"
            "    }\n"
            "    if ($args -contains 'ls-remote') {\n"
            "        if (($args[2..($args.Count - 1)] -join ' ') -cne 'ls-remote --tags origin refs/tags/v1.2.3') {\n"
            "            throw 'unexpected remote probe arguments'\n"
            "        }\n"
            "        Add-Content -LiteralPath (Join-Path $global:PreflightFixtureRepository 'remote-probed') -Value 'yes'\n"
            "        $global:PreflightFixtureProbeCount++\n"
            "        $global:LASTEXITCODE = 0\n"
            "        if ($global:PreflightFixtureScenario -eq 'peeled-exact') {\n"
            "            Write-Output ('a' * 40 + \"`trefs/tags/v1.2.3^{}\")\n"
            "            return\n"
            "        }\n"
            "        if ($global:PreflightFixtureScenario -eq 'peeled-prefix') {\n"
            "            Write-Output ('a' * 40 + \"`trefs/tags/v1.2.30^{}\")\n"
            "            return\n"
            "        }\n"
            "        $scenario = $global:PreflightFixtureScenario\n"
            "        $attempt = $global:PreflightFixtureProbeCount\n"
            "        $dnsError = \"fatal: unable to access 'https://origin.invalid/repository.git/': Could not resolve host: origin.invalid\"\n"
            "        $authError = \"fatal: Authentication failed for 'https://origin.invalid/repository.git/'\"\n"
            "        if ($scenario -eq 'native-recover') {\n"
            "            if ($attempt -eq 1) {\n"
            "                $env:PREFLIGHT_FIXTURE_NATIVE_DIAGNOSTIC = $dnsError\n"
            "                & pwsh -NoLogo -NoProfile -Command '[Console]::Error.WriteLine($env:PREFLIGHT_FIXTURE_NATIVE_DIAGNOSTIC); exit 128'\n"
            "            }\n"
            "            return\n"
            "        }\n"
            "        if ($scenario -in ('banner-recover', 'banner-auth')) {\n"
            "            if ($attempt -gt 1) { return }\n"
            "            Write-Error 'Connection timed out during banner exchange' -ErrorAction Continue\n"
            "            Write-Error 'Connection to origin.invalid port 22 timed out' -ErrorAction Continue\n"
            "            Write-Error 'fatal: Could not read from remote repository.' -ErrorAction Continue\n"
            "            if ($scenario -eq 'banner-auth') { Write-Error $authError -ErrorAction Continue }\n"
            "            $global:LASTEXITCODE = 128\n"
            "            return\n"
            "        }\n"
            "        if ($scenario -eq 'recover' -and $attempt -eq 3) { return }\n"
            "        if ($scenario -eq 'collision' -and $attempt -eq 2) {\n"
            "            Write-Output ('a' * 40 + \"`trefs/tags/v1.2.3\")\n"
            "            return\n"
            "        }\n"
            "        if ($scenario -eq 'partial') { Write-Output ('a' * 40 + \"`trefs/tags/v1.2.3\") }\n"
            "        if ($scenario -eq 'auth' -or $scenario -eq 'mixed') {\n"
            "            Write-Error $authError -ErrorAction Continue\n"
            "        }\n"
            "        if ($scenario -in ('recover', 'collision', 'partial', 'mixed', 'unclassified-exit') -and $attempt -eq 1) {\n"
            "            Write-Error $dnsError -ErrorAction Continue\n"
            "        } elseif ($scenario -in ('recover', 'exhaust')) {\n"
            "            Write-Error 'ssh: connect to host origin.invalid port 22: Connection timed out' -ErrorAction Continue\n"
            "            Write-Error 'fatal: Could not read from remote repository.' -ErrorAction Continue\n"
            "        } elseif ($scenario -eq 'unknown') {\n"
            "            Write-Error 'fatal: unexpected fixture error' -ErrorAction Continue\n"
            "        } elseif ($scenario -ne 'auth') { throw 'unexpected remote probe' }\n"
            "        $global:LASTEXITCODE = if ($scenario -eq 'unclassified-exit') { 2 } else { 128 }\n"
            "        return\n"
            "    }\n"
            "    & $global:PreflightFixtureRealGit @args\n"
            "}\n"
            "$parameters = @{ CheckTerminalTag = ($Mode -eq 'terminal'); CheckDestinations = ($Mode -eq 'guarded') }\n"
            "& $ScriptPath -RepositoryPath $RepositoryPath -NextVersion '1.2.3' @parameters\n"
            "exit $LASTEXITCODE\n",
            encoding="utf-8",
        )
        return subprocess.run(
            [
                PWSH, "-NoLogo", "-NoProfile", "-File", str(wrapper), str(SCRIPT), str(repo), scenario, mode,
            ],
            check=False, text=True, capture_output=True, cwd=REPO_ROOT,
            env={**self._environment(), "GITHUB_OUTPUT": str(repo / "github-output")},
            encoding="utf-8", errors="replace",
        )

    @staticmethod
    def _environment(source=None):
        # Git hooks export routing variables that must not redirect disposable fixtures, and the
        # runner's own step output must never receive a fixture's next-version record.
        if source is None:
            source = {key: value for key, value in os.environ.items() if key != "GITHUB_OUTPUT"}
        return {key: value for key, value in source.items() if not key.startswith("GIT_")}

    def _run_preflight(
        self,
        repo: Path,
        *args: str,
        env: Optional[dict[str, str]] = None,
    ) -> subprocess.CompletedProcess[str]:
        return subprocess.run(
            [
                PWSH,
                "-NoLogo",
                "-NoProfile",
                "-File",
                str(SCRIPT),
                "-RepositoryPath",
                str(repo),
                *args,
            ],
            check=False,
            text=True,
            capture_output=True,
            cwd=REPO_ROOT,
            env=self._environment(env),
            encoding="utf-8",
            errors="replace",
        )

    def _init_bare_repo(self, repo: Path) -> None:
        self._git(None, "init", "--bare", "--initial-branch=main", str(repo))

    def _init_repo(self, repo: Path) -> None:
        repo.mkdir(parents=True, exist_ok=True)
        self._git(repo, "init", "--initial-branch=main")
        self._git(repo, "config", "user.email", "release-preflight@example.invalid")
        self._git(repo, "config", "user.name", "Release Preflight")
        (repo / "README.md").write_text("fixture\n", encoding="utf-8")
        self._git(repo, "add", "README.md")
        self._git(repo, "commit", "-m", "feat: initial fixture")

    def _git(self, cwd: Optional[Path], *args: str) -> subprocess.CompletedProcess[str]:
        env = self._environment()
        env["GIT_TERMINAL_PROMPT"] = "0"
        result = subprocess.run(
            ["git", *args],
            check=False,
            text=True,
            capture_output=True,
            cwd=cwd,
            env=env,
            encoding="utf-8",
            errors="replace",
        )
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        return result


if __name__ == "__main__":
    unittest.main()
