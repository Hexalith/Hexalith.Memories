#!/usr/bin/env python3
"""Verify the inactive DW-787 reporter patch with local Kustomize only."""

from hashlib import sha256
import os
from pathlib import Path
import subprocess
import tempfile
import unittest

import yaml


ARTIFACTS = Path(__file__).resolve().parent
ROOT = ARTIFACTS.parents[1]
BASELINE = "cf20b75ee0348597499a353509cd7945c6298b1b"
BASE = "deploy/kubernetes/base"
QUALIFICATION = "deploy/kubernetes/overlays/qualification"
PRODUCTION = "deploy/kubernetes/overlays/production"
REPORTER = ("batch/v1", "Job", "hexalith-memories-qualification", "access-telemetry-physical-evidence-reporter")
WORKLOADS = ("memories", "memories-mcp", "memories-access-telemetry", "memories-access-telemetry-clock")
OLD_SIDECAR = "ghcr.io/dapr/daprd:1.18.1@sha256:b7f7d296f01f0b4b82bf3c5f087ecf26165ce08caf3e87f94b8c72b9e11873f8"
NEW_SIDECAR = "ghcr.io/dapr/daprd:1.19.2@sha256:7839fbb66d4be24ec52e347bec2dca66a91bef3079d8c8d57676f6d3ef92654f"
SIDECAR_KEY = "dapr.io/sidecar-image"
REPORTER_PATCH_SHA256 = "4cd53d31989338c0ce59550063b82c8db96d07d5b7d74245416a6dbe9894ee4c"


def apply_patch(workspace, patch):
    env = {key: value for key, value in os.environ.items() if not key.startswith("GIT_")}
    env["GIT_CEILING_DIRECTORIES"] = str(workspace.parent)
    for flags in (["--check"], []):
        subprocess.run(["git", "apply", *flags, "-"], cwd=workspace, env=env, input=patch, check=True, timeout=15)


def render(workspace, overlay):
    return subprocess.check_output(["kubectl", "kustomize", overlay], cwd=workspace, timeout=30)


def objects(rendered):
    items = list(yaml.safe_load_all(rendered))
    result = {
        (item["apiVersion"], item["kind"], item["metadata"].get("namespace"), item["metadata"]["name"]): item
        for item in items
    }
    if len(result) != len(items):
        raise ValueError("duplicate rendered resource identity")
    return result


def canonical(objects_by_identity):
    # Python equality alone treats false and 0 as equal. Compare typed YAML values.
    return {key: yaml.safe_dump(obj, sort_keys=True) for key, obj in objects_by_identity.items()}


class SuccessorReporterTests(unittest.TestCase):
    def test_only_the_two_reporter_fields_change(self):
        with tempfile.TemporaryDirectory() as directory:
            workspace = Path(directory) / "candidate"
            workspace.mkdir()
            archive = subprocess.check_output(
                ["git", "archive", BASELINE, "deploy/kubernetes"], cwd=ROOT, timeout=15
            )
            subprocess.run(["tar", "-xf", "-"], cwd=workspace, input=archive, check=True, timeout=15)

            unchanged_production = render(workspace, PRODUCTION)

            prior_patch = (ARTIFACTS / "dw-787-overlay-candidate.patch").relative_to(ROOT)
            apply_patch(workspace, subprocess.check_output(["git", "show", f"{BASELINE}:{prior_patch.as_posix()}"], cwd=ROOT, timeout=15))
            hardened_base = render(workspace, BASE)
            hardened_qualification = render(workspace, QUALIFICATION)
            expected = objects(hardened_qualification)
            for name in WORKLOADS:
                workload = expected[("apps/v1", "Deployment", REPORTER[2], name)]
                pins = workload["spec"]["template"]["metadata"]["annotations"]
                self.assertEqual(NEW_SIDECAR, pins.get(SIDECAR_KEY), name)

            spec = expected[REPORTER]["spec"]
            annotations = spec["template"]["metadata"]["annotations"]
            self.assertIs(spec["suspend"], True)
            self.assertEqual(2, spec["backoffLimit"])
            self.assertEqual(OLD_SIDECAR, annotations[SIDECAR_KEY])
            spec["backoffLimit"] = 0
            annotations[SIDECAR_KEY] = NEW_SIDECAR

            # Git may materialize .patch text as CRLF, while the archived YAML is LF.
            reporter_patch = (ARTIFACTS / "dw-787-successor-reporter.patch").read_bytes().replace(b"\r\n", b"\n")
            self.assertEqual(REPORTER_PATCH_SHA256, sha256(reporter_patch).hexdigest(), "Reporter patch bytes changed")
            apply_patch(workspace, reporter_patch)
            candidate_qualification = render(workspace, QUALIFICATION)
            self.assertEqual(canonical(expected), canonical(objects(candidate_qualification)))
            self.assertTrue(hardened_base == render(workspace, BASE), "Base render changed with the reporter patch")
            self.assertTrue(unchanged_production == render(workspace, PRODUCTION), "Production render changed")

            for label, data in (
                ("Hardened Base (unchanged by reporter)", hardened_base),
                ("Qualification before reporter patch", hardened_qualification),
                ("Qualification after reporter patch", candidate_qualification),
                ("Production (byte-identical to unpatched)", unchanged_production),
            ):
                print(f"{label}: {sha256(data).hexdigest()}", flush=True)


if __name__ == "__main__":
    unittest.main()
