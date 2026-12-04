"""Exercise story-scope path handling through the validator and Git hook."""

import importlib.util
import json
import ntpath
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path, PureWindowsPath
from unittest import mock


ROOT = Path(__file__).resolve().parents[3]
VALIDATOR = ROOT / "tools/check-story-file-scope.py"
ALL_VALIDATORS = (
    VALIDATOR,
    ROOT / "tools/check-tenant-isolation-evidence.py",
    ROOT / "tools/check-story-review-readiness.py",
)
STORY = "spec-fixture"
HOSTED_PATH_LIST = ".story-scope/changed-files.txt"


class StoryScopePathsTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory(prefix="story scope ")
        self.addCleanup(directory.cleanup)
        self.repo = Path(directory.name)
        self.environment = {
            key: value for key, value in os.environ.items()
            if not key.startswith(("GIT_", "GITHUB_"))
        }
        self.environment.update(GIT_CONFIG_NOSYSTEM="1", GIT_CONFIG_GLOBAL=os.devnull)
        self.artifacts = self.repo / "_bmad-output/implementation-artifacts"
        self.artifacts.mkdir(parents=True)
        (self.artifacts / "sprint-status.yaml").write_text("development_status: {}\n", encoding="utf-8")

    def run_command(self, *arguments, env=None, check=False):
        return subprocess.run(
            arguments, cwd=self.repo, env=self.environment if env is None else env,
            text=True, capture_output=True, check=check, timeout=20,
        )

    def validate(self, *arguments):
        return self.run_command(sys.executable, str(VALIDATOR), *arguments)

    def write_scope(self, body):
        story = self.artifacts / f"{STORY}.md"
        story.write_text("## File Scope\n\n" + body, encoding="utf-8")
        return story

    def test_ownerless_automation_is_a_no_op_but_invalid_or_conflicting_owners_fail(self):
        args = ("--branch-name", "dependabot/npm_and_yarn/package-1.2.3", "--changed-file", "package-lock.json")
        ownerless = self.validate(*args)
        self.assertEqual(0, ownerless.returncode, ownerless.stdout)
        self.assertIn("No story key resolved; story-scope check is a no-op.", ownerless.stdout)
        invalid = self.validate(*args, "--story-key", "invalid-owner")
        self.assertEqual(1, invalid.returncode, invalid.stdout)
        self.assertIn("is not a valid story key", invalid.stdout)
        message = self.repo / "message.txt"
        message.write_text("test: Verify owner conflict\n\nStory-Key: spec-other\n", encoding="utf-8")
        conflict = self.validate("--branch-name", STORY, "--commit-message-file", str(message),
                                 "--changed-file", "docs/file.md")
        self.assertEqual(1, conflict.returncode, conflict.stdout)
        self.assertIn("Conflicting story keys: trailer=spec-other, branch=spec-fixture", conflict.stdout)

    def test_blank_list_is_a_no_op_but_nonblank_paths_cannot_normalize_to_empty(self):
        changed = self.repo / "changes.txt"
        changed.write_text("\n \t\n", encoding="utf-8")
        result = self.validate("--changed-files-file", str(changed))
        self.assertEqual(0, result.returncode, result.stdout)
        self.assertIn("No changed files", result.stdout)

        for value in (".", "../..", "docs/..", "``"):
            with self.subTest(value=value):
                changed.write_text(f"\n{value}\n", encoding="utf-8")
                result = self.validate("--changed-files-file", str(changed))
                self.assertEqual(1, result.returncode, result.stdout)
                self.assertIn("does not identify a repository file", result.stdout)
        direct = self.validate("--changed-file", "docs/..")
        self.assertEqual(1, direct.returncode, direct.stdout)

    def test_legacy_allowed_labels_warn_about_bare_bullets(self):
        for label in ("Expected files to add or edit:", "Allowed to modify:"):
            with self.subTest(label=label):
                story = self.write_scope(f"{label}\n- `docs/allowed.md`\n- docs/bare.md\n")
                allowed = self.validate("--story-key", STORY, "--changed-file", "docs/allowed.md")
                self.assertEqual(0, allowed.returncode, allowed.stdout)
                self.assertIn(f"{story.relative_to(self.repo).as_posix()}:5:", allowed.stderr)
                self.assertIn("ignored allowed-scope bullet", allowed.stderr)
                denied = self.validate("--story-key", STORY, "--changed-file", "docs/bare.md")
                self.assertEqual(1, denied.returncode, denied.stdout)
                self.assertIn("Out-of-scope files:\n  - docs/bare.md", denied.stdout)

    def test_windows_diagnostics_omit_cross_drive_and_unc_anchors(self):
        spec = importlib.util.spec_from_file_location("test_story_scope_validator", VALIDATOR)
        module = importlib.util.module_from_spec(spec)
        with (
            mock.patch.dict(sys.modules, {spec.name: module}),
            mock.patch.object(sys, "path", [str(ROOT / "tools"), *sys.path]),
        ):
            spec.loader.exec_module(module)
        cases = {
            "C:/repo/docs/file.md": "docs/file.md",
            "D:/stories/file.md": "<external>/stories/file.md",
            "//server/share/stories/file.md": "<external>/stories/file.md",
        }
        relpath = ntpath.relpath
        with (
            mock.patch.object(module.Path, "cwd", return_value=PureWindowsPath("C:/repo")),
            mock.patch.object(os.path, "relpath", side_effect=relpath),
        ):
            for value, expected in cases.items():
                with self.subTest(value=value):
                    self.assertEqual(expected, module.display_path(PureWindowsPath(value)))

    def test_all_three_checkers_reject_a_malformed_nul_input(self):
        artifact = self.artifacts / f"{STORY}.md"
        artifact.write_text("Status: in-progress\n\n### File List\n\n- `docs/file.md`\n", encoding="utf-8")
        changed = self.repo / "changes.nul"
        changed.write_bytes(b"docs/file.md\x00docs/other.md")
        for script in ALL_VALIDATORS:
            with self.subTest(script=script.name):
                result = self.run_command(sys.executable, str(script), "--story-key", STORY,
                                          "--changed-files0-file", str(changed))
                self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                self.assertIn("nonempty NUL-terminated Git records", result.stdout)

    @unittest.skipIf(os.name == "nt", "Git filenames with backslashes and control characters require POSIX")
    def test_existing_hosted_git_input_preserves_exact_paths_across_all_validators(self):
        self.run_command("git", "init", f"--initial-branch={STORY}", check=True)
        git_commit = ("git", "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit")
        self.run_command(*git_commit, "--allow-empty", "-m", "test: Establish hosted baseline", check=True)
        baseline = self.run_command("git", "rev-parse", "HEAD", check=True).stdout.strip()
        paths = (
            "docs/ leading and trailing spaces.md ",
            'docs/café tab\tnewline\nquote"backslash\\.md',
            "docs/Unicode\u2028line-separator.md",
            "docs/control\x01.md",
            "src/Hexalith.Memories.Server/Endpoints/tenant\tfilename\n.cs",
        )
        for relative in paths:
            target = self.repo / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(b"fixture\n")
        self.run_command("git", "add", "--", *paths, check=True)
        self.run_command(*git_commit, "-m", "test: Add literal Git filenames", check=True)
        head = self.run_command("git", "rev-parse", "HEAD", check=True).stdout.strip()

        hosted = self.repo / HOSTED_PATH_LIST
        hosted.parent.mkdir()
        git_diff = ("git", "-c", "core.quotepath=false", "diff", "--no-renames", "--name-only")
        for path, opts in ((hosted, ()), (self.repo / "changed-files.nul", ("-z",))):
            output = subprocess.run(
                (*git_diff, *opts, baseline, head, "--"),
                cwd=self.repo, env=self.environment, check=True, capture_output=True, timeout=20,
            ).stdout
            path.write_bytes(output)
        self.assertIn(rb"\001", hosted.read_bytes())
        self.assertIn("café".encode(), hosted.read_bytes())
        self.assertEqual(set(paths), set((self.repo / "changed-files.nul").read_bytes().decode().split("\0")[:-1]))

        surfaces = self.repo / "tools/tenant-isolation-surfaces.txt"
        surfaces.parent.mkdir()
        shutil.copy2(ROOT / "tools/tenant-isolation-surfaces.txt", surfaces)

        story = self.write_scope(
            "Allowed files for this story:\n- `docs/**`\n- `src/Hexalith.Memories.Server/Endpoints/**`\n",
        )
        file_list = "".join(f"* Git path: `{json.dumps(path, ensure_ascii=True)}`\n" for path in paths)
        story.write_text(
            "Status: in-progress\n\n" + story.read_text() + "\n### File List\n\n" + file_list
            + "\n## Cross-Tenant Negative Evidence\n\n"
            + "- **Surfaces:** the changed endpoint\n- **Tests:** `ExampleTest`\n"
            + "- **Command:** `dotnet test`\n- **Result:** passed\n",
            encoding="utf-8",
        )
        message = hosted.parent / "commit-message.txt"
        message.write_text("test: Add literal Git filenames\n", encoding="utf-8")
        event = self.repo / "event.json"
        event.write_text(json.dumps({"pull_request": {"base": {"sha": baseline}}}), encoding="utf-8")
        env = dict(self.environment, GITHUB_ACTIONS="true", GITHUB_EVENT_NAME="pull_request", GITHUB_EVENT_PATH=str(event))
        expectations = (
            f"  - {paths[1]!r}",
            f"  - {paths[-1]!r}",
            f"C1: File List exactly matches all {len(paths)} in-scope changed paths.",
        )
        for script, expected in zip(ALL_VALIDATORS, expectations):
            with self.subTest(script=script.name):
                args = (sys.executable, str(script), "--branch-name", STORY, "--commit-message-file", str(message))
                result = self.run_command(*args, "--changed-files-file", HOSTED_PATH_LIST, env=env)
                nul = self.run_command(*args, "--changed-files0-file", "changed-files.nul", env=env)
                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertEqual(0, nul.returncode, nul.stdout + nul.stderr)
                self.assertIn(expected, result.stdout)
                self.assertEqual(nul.stdout, result.stdout)

    def test_malformed_hosted_git_paths_fail_without_printing_record_content(self):
        artifact = self.artifacts / f"{STORY}.md"
        artifact.write_text("Status: in-progress\n\n### File List\n\n- `docs/file.md`\n", encoding="utf-8")
        changed = self.repo / HOSTED_PATH_LIST
        changed.parent.mkdir()
        env = dict(self.environment, GITHUB_ACTIONS="true")
        invalid = (
            (b'', "Hosted Git changed path list must not be empty."),
            (b'"docs/hidden-record\\q"\n', "Malformed Git changed path on line 1."),
            (b'"docs/hidden-record\\400"\n', "Malformed Git changed path on line 1."),
            (b'docs/hidden-record\x1b\n', "Malformed Git changed path on line 1."),
            (b'/docs/hidden-record\n', "Invalid repository-relative Git changed path on line 1."),
            (b'"docs/hidden-record\\000"\n', "Invalid repository-relative Git changed path on line 1."),
            (b'docs/hidden-record\xff\n', "Git changed paths must be UTF-8 encoded."),
            (b'docs/hidden-record', "Changed paths must be LF-terminated Git records."),
        )
        for record, expected in invalid:
            changed.write_bytes(record)
            for script in ALL_VALIDATORS:
                with self.subTest(script=script.name, record=record):
                    result = self.run_command(
                        sys.executable, str(script), "--story-key", STORY,
                        "--changed-files-file", HOSTED_PATH_LIST, env=env,
                    )
                    self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                    self.assertIn(expected, result.stdout)
                    self.assertNotIn("hidden-record", result.stdout + result.stderr)
                    self.assertNotIn("\x1b", result.stdout + result.stderr)

    def test_manual_lists_keep_legacy_normalization_even_with_windows_separators(self):
        self.write_scope("Allowed files for this story:\n- `docs/manual.md`\n")
        for filename, env in (
            (HOSTED_PATH_LIST, self.environment),
            ("manual.txt", dict(self.environment, GITHUB_ACTIONS="true")),
        ):
            with self.subTest(filename=filename):
                path = self.repo / filename
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(b' "docs\\manual.md" \r\n')
                result = self.run_command(
                    sys.executable, str(VALIDATOR), "--story-key", STORY,
                    "--changed-files-file", filename, env=env,
                )
                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertIn("  - docs/manual.md", result.stdout)

    def test_readiness_checks_hosted_transport_before_no_story_and_bypass_exits(self):
        readiness = ALL_VALIDATORS[-1]
        changed = self.repo / HOSTED_PATH_LIST
        changed.parent.mkdir()
        env = dict(self.environment, GITHUB_ACTIONS="true")
        command = (sys.executable, str(readiness), "--branch-name", "ownerless")

        message = self.repo / "bypass.txt"
        message.write_text(
            "test: Exercise the bypass\n\nStory-Review-Readiness-Bypass: Not a governed change\n",
            encoding="utf-8",
        )
        for extra, expected in (
            ((), "No story key resolved"),
            (("--commit-message-file", str(message)), "bypassed by trailer"),
        ):
            with self.subTest(extra=extra):
                args = (*command, *extra, "--changed-files-file", HOSTED_PATH_LIST)
                changed.write_bytes(b"docs/file.md\n")
                valid = self.run_command(*args, env=env)
                self.assertEqual(0, valid.returncode, valid.stdout + valid.stderr)
                self.assertIn(expected, valid.stdout)

                changed.write_bytes(b"docs/unterminated.md")
                invalid = self.run_command(*args, env=env)
                self.assertEqual(1, invalid.returncode, invalid.stdout + invalid.stderr)
                self.assertIn("Changed paths must be LF-terminated Git records.", invalid.stdout)
                self.assertNotIn(expected, invalid.stdout)

        for flag, path in (("--changed-files-file", "manual.txt"), ("--changed-files0-file", "manual.nul")):
            with self.subTest(flag=flag):
                unused = self.run_command(*command, flag, path, env=env)
                self.assertEqual(0, unused.returncode, unused.stdout + unused.stderr)
                self.assertIn("No story key resolved", unused.stdout)

    def test_missing_nul_path_list_uses_relative_diagnostics(self):
        missing = self.repo / "missing paths.nul"
        result = self.validate("--changed-files0-file", str(missing))
        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn("Cannot read Git changed paths from missing paths.nul", result.stdout)
        self.assertNotIn(str(self.repo), result.stdout)

    def test_readiness_uses_the_supplied_index_snapshot_for_cumulative_validation(self):
        self.run_command("git", "init", f"--initial-branch={STORY}", check=True)
        self.run_command("git", "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid",
                         "commit", "--allow-empty", "-m", "test: Establish a baseline", check=True)
        baseline = self.run_command("git", "rev-parse", "HEAD", check=True).stdout.strip()
        artifact = self.artifacts / f"{STORY}.md"
        artifact.write_text(
            f"---\nstatus: in-progress\nbaseline_commit: {baseline}\n---\n"
            "\n### File List\n\n- `docs/file.md`\n", encoding="utf-8",
        )
        changed = self.repo / "changes.nul"
        changed.write_bytes(b"docs/file.md\x00")
        (self.repo / "later-stage.txt").write_text("new index content\n", encoding="utf-8")
        self.run_command("git", "add", "--", "later-stage.txt", check=True)
        result = self.run_command(sys.executable, str(ROOT / "tools/check-story-review-readiness.py"),
                                  "--branch-name", STORY, "--derive-cumulative",
                                  "--changed-files0-file", str(changed))
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn("C1: File List exactly matches all 1 in-scope changed paths.", result.stdout)

    @unittest.skipIf(os.name == "nt", "Uses POSIX hooks and filenames with newlines")
    def test_pre_commit_checks_literal_staged_names_with_a_python_fallback(self):
        self.run_command("git", "init", f"--initial-branch={STORY}", check=True)
        self.write_scope("Allowed files for this story:\n- `docs/**`\n")
        hooks = self.repo / ".githooks"
        hooks.mkdir()
        shutil.copy2(ROOT / ".githooks/pre-commit", hooks / "pre-commit")
        shutil.copy2(ROOT / ".githooks/python-interpreter.sh", hooks / "python-interpreter.sh")
        (self.repo / "tools").symlink_to(ROOT / "tools", target_is_directory=True)
        bin_path = self.repo / "bin"
        bin_path.mkdir()
        (bin_path / "git").symlink_to(shutil.which("git"))
        (bin_path / "sh").symlink_to(shutil.which("sh"))
        fallback = bin_path / "python"
        fallback.write_text("#!/bin/sh\nexit 1\n", encoding="utf-8")
        fallback.chmod(0o755)
        environment = dict(self.environment, PATH=str(bin_path))

        missing = self.run_command(".githooks/pre-commit", env=environment)
        self.assertEqual(1, missing.returncode, missing.stdout + missing.stderr)
        self.assertIn("Git hooks require Python 3.9 or newer", missing.stderr)
        fallback.unlink()
        fallback.symlink_to(sys.executable)

        allowed_path = "docs/café space\nname.md"
        denied_path = "src/café space\nname.cs"
        for path in (allowed_path, denied_path):
            target = self.repo / path
            target.parent.mkdir()
            target.write_text("fixture\n", encoding="utf-8")
        self.run_command("git", "add", "--", allowed_path, check=True)
        allowed = self.run_command(".githooks/pre-commit", env=environment)
        self.assertEqual(0, allowed.returncode, allowed.stdout + allowed.stderr)
        self.assertIn(f"  - {allowed_path!r}", allowed.stdout)

        self.run_command("git", "add", "--", denied_path, check=True)
        denied = self.run_command(".githooks/pre-commit", env=environment)
        self.assertEqual(1, denied.returncode, denied.stdout + denied.stderr)
        self.assertIn(f"Forbidden-default files (no override; D5-class):\n  - {denied_path!r}", denied.stdout)
