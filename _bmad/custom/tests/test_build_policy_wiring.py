"""Run locally with run-with-temp python3 -B _bmad/custom/tests/test_build_policy_wiring.py."""

import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


REPO = Path(__file__).resolve().parents[3]
CUSTOM = Path("_bmad/custom")
HOSTS = (".agents", ".claude")
ROUTES = ("bmad-build", "bmad-build-auto")
REVIEW = "bmad-code-review"
STORY_LESSONS = Path("_bmad-output/process-notes/story-creation-lessons.md")
LEDGER = "file:{project-root}/_bmad/custom/story-phase-ledger.md"
AUDIT = "Local Review Readiness Audit"
RETIRED_CHECKER = "check-story-review-readiness.py"
POLICIES = (
    "story-scope-guard.md",
    "story-phase-ledger.md",
    "epic-ac-verification.md",
    "remediation-runtime-checklist.md",
)
FACTS = [f"file:{{project-root}}/{CUSTOM.as_posix()}/{policy}" for policy in POLICIES]


class BuildPolicyWiringTests(unittest.TestCase):
    def setUp(self):
        workspace = tempfile.TemporaryDirectory(prefix="build-policy-")
        self.addCleanup(workspace.cleanup)
        self.project = Path(workspace.name)
        shutil.copytree(REPO / "_bmad/scripts", self.project / "_bmad/scripts")
        shutil.copy2(REPO / "_bmad/config.toml", self.project / "_bmad/config.toml")
        (self.project / CUSTOM).mkdir()
        for name in ("config.toml", *POLICIES, *(f"{route}.toml" for route in (*ROUTES, REVIEW))):
            source = REPO / CUSTOM / name
            if source.is_file():
                shutil.copy2(source, self.project / CUSTOM / name)

    def run_script(self, script, skill, *args):
        result = subprocess.run(
            (
                "uv", "run", "--no-cache", str(self.project / "_bmad/scripts" / script),
                "--project-root", str(self.project), "--skill", str(skill), *args,
            ),
            cwd=self.project, capture_output=True, text=True, timeout=30,
        )
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        return result.stdout

    def resolve_and_render(self, host, route):
        skill = self.project / host / "skills" / route
        if not skill.exists():
            shutil.copytree(REPO / host / "skills" / route, skill)
        self.run_script("resolve_customization.py", skill, "--check")
        resolved = json.loads(self.run_script("resolve_customization.py", skill, "--key", "workflow"))["workflow"]
        rendered = self.run_script("render_skill.py", skill, "--require-version", "2")
        return resolved, rendered

    def assert_policy_wiring(self, host, route):
        resolved, rendered = self.resolve_and_render(host, route)

        self.assertEqual(resolved["persistent_facts"], FACTS, f"{route} team policy facts did not resolve")
        for fact, policy in zip(FACTS, POLICIES, strict=True):
            self.assertIn(f"- {fact}\n", rendered)
            self.assertTrue((self.project / CUSTOM / policy).is_file())
        for directive in (
            "Carry these phase checks through routing, including direct-resume exits.",
            "delegated, add the four policy paths above to its frontmatter `context:`",
            AUDIT,
            "recheck the final in-review File List",
            "audit the proposed done state before publishing it",
        ):
            self.assertTrue(any(directive in step for step in resolved["activation_steps_append"]))
            self.assertIn(directive, rendered)
        self.assertNotIn(RETIRED_CHECKER, rendered)
        (handoff_path,) = (
            path
            for path in (self.project / "_bmad/render" / route).rglob("step-03-implement.md")
            if path.with_name("step-01-clarify-and-route.md").as_posix() in rendered
        )
        handoff = handoff_path.read_text(encoding="utf-8")
        self.assertIn("Load every file listed in its frontmatter `context:`", handoff)

    def test_installed_routes_load_team_policy(self):
        for host in HOSTS:
            for route in ROUTES:
                with self.subTest(host=host, route=route):
                    self.assert_policy_wiring(host, route)

    def test_either_missing_team_override_fails_the_wiring_check(self):
        for route in ROUTES:
            with self.subTest(route=route):
                override = self.project / CUSTOM / f"{route}.toml"
                hidden = override.with_suffix(".disabled")
                override.rename(hidden)
                try:
                    with self.assertRaisesRegex(AssertionError, f"{route} team policy facts did not resolve"):
                        self.assert_policy_wiring(".agents", route)
                finally:
                    hidden.rename(override)

    def test_code_review_uses_the_same_ledger_audit(self):
        destination = self.project / STORY_LESSONS
        destination.parent.mkdir(parents=True)
        shutil.copy2(REPO / STORY_LESSONS, destination)
        resolved, rendered = self.resolve_and_render(".agents", REVIEW)
        self.assertIn(LEDGER, resolved["persistent_facts"])
        self.assertIn(f"- {LEDGER}", rendered)
        self.assertIn(AUDIT, rendered)
        self.assertIn("An unresolved required check blocks completion.", rendered)
        self.assertNotIn(RETIRED_CHECKER, rendered)
        ledger = (self.project / CUSTOM / "story-phase-ledger.md").read_text(encoding="utf-8")
        self.assertIn(f"## {AUDIT}", ledger)
        self.assertNotIn(RETIRED_CHECKER, ledger)


if __name__ == "__main__":
    unittest.main(verbosity=2)
