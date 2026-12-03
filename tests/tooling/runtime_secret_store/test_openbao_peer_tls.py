"""Offline tests for the EVAL-01 evidence recorder."""

from contextlib import redirect_stderr, redirect_stdout
from copy import deepcopy
from io import StringIO
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

from tools.openbao import verify_peer_tls as recorder


EXPECTED = "a" * 64
OTHER = "b" * 64
HCL = "c" * 64


def observation(value):
    return {"exit_code": 0, "observation": value}


def cluster():
    return {
        "pods": observation([{
            "name": name, "phase": "Running", "ready": True, "terminating": False,
            "containers": [{"name": "openbao", "ready": True}],
        } for name in recorder.PEERS]),
        "configmap": observation({"hcl_sha256": HCL}),
        "certificates": observation({"count": 0}),
    }


class RecorderTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory()))

    def run_capture(self, phase, *, expected=EXPECTED, leaves=None, peers=None, snapshots=None,
                    failed_probes=()):
        output = self.root / "receipt.json"
        args = ["verify_peer_tls.py", "--output", str(output), "--phase", phase]
        if expected is not None:
            args.extend(["--expected-leaf-sha256", expected])
        for peer in peers or []:
            args.extend(["--peer", str(peer)])
        if leaves is None:
            leaves = [EXPECTED] * 3
        probe_result = observation({"healthy": True})
        config_result = observation({"sha256": dict.fromkeys(recorder.CONFIG_FILES, HCL)})
        with (
            patch.object(sys, "argv", args),
            patch.object(recorder.subprocess, "check_output", return_value="1" * 40),
            patch.object(recorder, "PRESERVED", []),
            patch.object(recorder, "metadata", side_effect=snapshots or [cluster(), cluster()]),
            patch.object(recorder, "probe", side_effect=lambda i, kind:
                         {"exit_code": 1, "observation": {"failure": "probe failed"}}
                         if (i, kind) in failed_probes else probe_result) as probe,
            patch.object(recorder, "execute", return_value=config_result),
            patch.object(recorder, "public_certificate",
                         side_effect=lambda i: observation({"leaf_der_sha256": leaves[i]})),
            redirect_stdout(StringIO()),
        ):
            code = recorder.main()
        return code, json.loads(output.read_text()), probe.call_count

    def test_post_rollout_accepts_matching_leaf_on_all_three_ready_peers(self):
        code, evidence, count = self.run_capture("post-rollout", expected=EXPECTED.upper())
        self.assertEqual(0, code)
        self.assertEqual(9, count)
        self.assertTrue(evidence["all_peers_ready"])
        self.assertEqual(EXPECTED, evidence["expected_leaf_der_sha256"])
        self.assertTrue(evidence["selected_leaves_match_expected"])
        self.assertTrue(evidence["full_post_rollout_pass"])

    def test_staged_post_rollout_checks_only_selected_leaf(self):
        code, evidence, count = self.run_capture("post-rollout", leaves=[OTHER, EXPECTED, OTHER], peers=[1])
        self.assertEqual(0, code)
        self.assertEqual(3, count)
        self.assertEqual(["peer-1"], list(evidence["public_certificates"]))
        self.assertEqual("staged", evidence["verification_scope"])
        self.assertEqual(["hexalith-keys-1"], evidence["selected_peers"])
        self.assertFalse(evidence["full_post_rollout_pass"])

    def test_successful_health_checks_cannot_hide_a_wrong_leaf(self):
        code, evidence, _ = self.run_capture("post-rollout", leaves=[EXPECTED, OTHER, EXPECTED])
        self.assertEqual(1, code)
        self.assertFalse(evidence["checks_pass"])
        self.assertFalse(evidence["selected_leaves_match_expected"])

    def test_rollback_requires_the_expected_original_leaf(self):
        code, evidence, _ = self.run_capture("rollback", expected=OTHER)
        self.assertEqual(1, code)
        self.assertFalse(evidence["selected_leaves_match_expected"])

    def test_rollback_reports_matching_leaf_separately_from_known_peer_dns_failures(self):
        baseline = [(1, "peer-dns"), (2, "peer-dns")]
        for extra in ([], [(0, "service-route")]):
            with self.subTest(extra=extra):
                code, evidence, _ = self.run_capture("rollback", failed_probes=baseline + extra)
                self.assertEqual(1, code)
                self.assertTrue(evidence["selected_leaves_match_expected"])
                self.assertFalse(evidence["full_post_rollout_pass"])
                failed = {key for key, result in evidence["probes"].items() if result["exit_code"] != 0}
                self.assertEqual({f"peer-{peer}-{kind}" for peer, kind in baseline + extra}, failed)
                (self.root / "receipt.json").unlink()

    def test_preflight_does_not_require_a_new_leaf(self):
        code, evidence, _ = self.run_capture("preflight", expected=None)
        self.assertEqual(0, code)
        self.assertIsNone(evidence["expected_leaf_der_sha256"])
        self.assertIsNone(evidence["selected_leaves_match_expected"])

    def test_missing_extra_or_unready_pods_fail_even_with_matching_leaf(self):
        current = cluster()["pods"]["observation"]
        missing, extra, unready, container_unready, terminating = [deepcopy(current) for _ in range(5)]
        missing.pop()
        extra.append({**extra[0], "name": "unexpected"})
        unready[1]["ready"] = False
        container_unready[2]["containers"][0]["ready"] = False
        terminating[2]["terminating"] = True
        for index, pods in enumerate([[], missing, extra, unready, container_unready, terminating]):
            with self.subTest(index=index):
                bad = cluster()
                bad["pods"] = observation(pods)
                code, evidence, _ = self.run_capture("post-rollout", snapshots=[bad, bad])
                self.assertEqual(1, code)
                self.assertFalse(evidence["all_peers_ready"])
                self.assertTrue(evidence["selected_leaves_match_expected"])
                (self.root / "receipt.json").unlink()

    def test_each_metadata_snapshot_must_independently_have_ready_pods(self):
        bad = cluster()
        bad["pods"]["observation"][0]["ready"] = False
        for snapshots in ([bad, cluster()], [cluster(), bad]):
            code, evidence, _ = self.run_capture("post-rollout", snapshots=snapshots)
            self.assertEqual(1, code)
            self.assertFalse(evidence["all_peers_ready"])
            (self.root / "receipt.json").unlink()

    def test_bad_arguments_fail_before_receipt_or_target_access(self):
        path = self.root / "receipt.json"
        for phase, options in [
            ("post-rollout", []), ("rollback", []),
            ("post-rollout", ["--expected-leaf-sha256", "z" * 64]),
        ]:
            with (
                self.subTest(phase=phase, options=options),
                patch.object(sys, "argv", ["recorder", "--phase", phase, "--output", str(path), *options]),
                patch.object(recorder, "metadata") as target,
                redirect_stderr(StringIO()),
                self.assertRaises(SystemExit) as error,
            ):
                recorder.main()
            self.assertEqual(2, error.exception.code)
            self.assertFalse(path.exists())
            target.assert_not_called()

    def test_metadata_projects_pod_and_container_readiness_separately(self):
        pods = [{
            "metadata": {"name": name, "uid": f"pod-{index}"},
            "status": {
                "phase": "Running", "conditions": [{"type": "Ready", "status": "True"}],
                "containerStatuses": [{"name": "openbao", "ready": True}],
            },
        } for index, name in enumerate(recorder.PEERS)]
        for ready, deleting in [(True, False), (False, False), (True, True)]:
            pod = deepcopy(pods[0])
            pod["status"]["conditions"][0]["status"] = "True" if ready else "False"
            if deleting:
                pod["metadata"]["deletionTimestamp"] = "2026-12-03T08:13:44Z"
            inputs = [
                subprocess.CompletedProcess([], 0, json.dumps({"items": [pod, *pods[1:]]})),
                subprocess.CompletedProcess([], 1, ""),
                subprocess.CompletedProcess([], 1, ""),
            ]
            with patch.object(recorder.subprocess, "run", side_effect=inputs):
                snapshot = recorder.metadata()
            projected = snapshot["pods"]["observation"][0]
            self.assertEqual(ready, projected["ready"])
            self.assertEqual(deleting, projected["terminating"])
            self.assertTrue(projected["containers"][0]["ready"])
            self.assertEqual(ready and not deleting, recorder.all_peers_ready(snapshot))


if __name__ == "__main__":
    unittest.main()
