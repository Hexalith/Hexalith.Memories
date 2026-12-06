"""Production deployment verifier, OpenBao bootstrap, health probe, renderer, and evidence validator tests."""

from __future__ import annotations

import io
import json
import os
import re
import shlex
import socket
import subprocess
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from datetime import datetime, timedelta, timezone
from pathlib import Path
from unittest import mock

REPO_ROOT = Path(__file__).resolve().parents[3]
TOOLS_DIR = REPO_ROOT / "tools"
sys.path.insert(0, str(TOOLS_DIR))

import production_deployment_health as health_mod  # noqa: E402
import production_deployment_openbao as openbao_mod
import production_deployment_process as process_mod
import production_deployment_pins as pins_mod
import render_production_deployment as renderer_mod
import validate_production_deployment_evidence as validator_mod
import verify_production_deployment as verifier_mod


VERIFIER_PATH = TOOLS_DIR / "verify_production_deployment.py"
OPENBAO_PATH = TOOLS_DIR / "production_deployment_openbao.py"


def write_complete_evidence(
    root: Path,
    *,
    status: str = "succeeded",
    stage: str = "required-server-mcp-restored",
) -> None:
    root.mkdir(parents=True, exist_ok=True)
    result = {
        "schemaVersion": 1,
        "status": status,
        "stage": stage,
        "capturedAt": "2026-07-14T00:00:00Z",
        "error": None if status == "succeeded" else "redacted rollout failure",
    }
    (root / "verification-result.json").write_text(json.dumps(result), encoding="utf-8")
    (root / "last-stage.txt").write_text(result["stage"], encoding="utf-8")
    if status == "succeeded":
        (root / "openbao-llm-access.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "component": "llm-openai",
                    "store": "secretstore",
                    "secret": "llm-secret",
                    "field": "OPENAI_API_KEY",
                    "workloads": {
                        "memories": {
                            "pod": "memories-test-pod",
                            "observations": [
                                "2026-07-14T00:00:00Z",
                                "app=memories runtime=unchecked store=secretstore registration=registered key=llm-secret field=OPENAI_API_KEY HTTP/result=200 fixture-match",
                                "app=memories store=secretstore key=llm-secret version=2 HTTP/result=500 missing-version",
                            ],
                        },
                        "memories-mcp": {
                            "pod": "memories-mcp-test-pod",
                            "observations": [
                                "2026-07-14T00:00:00Z",
                                "app=memories-mcp runtime=unchecked store=secretstore registration=absent key=llm-secret field=OPENAI_API_KEY HTTP/result=401 store-unavailable",
                            ],
                        },
                    },
                }
            ),
            encoding="utf-8",
        )
    for name in (
        "pods.txt",
        "events.txt",
        "describe-pods.txt",
        "describe-workloads.txt",
        "pods.json",
        "memories-current.log",
        "memories-previous.log",
    ):
        (root / name).write_text("redacted evidence", encoding="utf-8")
    (root / "health-initial-server-health.json").write_text(
        json.dumps(
            {
                "schemaVersion": 1,
                "stage": "initial-server-health",
                "attempt": 1,
                "statusCode": 200,
                "body": json.dumps({"schemaVersion": 1, "status": "Healthy"}),
                "transcript": "in-container health response",
            }
        ),
        encoding="utf-8",
    )
    (root / "health-required-redis-unhealthy.json").write_text(
        json.dumps(
            {
                "schemaVersion": 1,
                "stage": "required-redis-unhealthy",
                "attempt": 1,
                "statusCode": 503,
                "body": json.dumps({"schemaVersion": 1, "status": "Unhealthy"}),
                "transcript": "in-container health response",
            }
        ),
        encoding="utf-8",
    )
    (root / "secret-store-substitution.json").write_text(
        json.dumps(
            {
                "schemaVersion": 2,
                "substitutionPerformed": False,
                "reason": "Disposable TLS OpenBao was staged; production hashicorp.vault stores ran unmodified",
                "substitutedComponents": [],
                "observedComponents": [],
                "originalType": "secretstores.hashicorp.vault",
                "substitutedType": "secretstores.kubernetes",
                "observedPostPatchTypes": [],
                "substitutionVerified": True,
                "verificationFailures": [],
                "residualVaultComponents": [],
                "verifiedVaultComponents": [
                    {"name": "secretstore", "observedType": "secretstores.hashicorp.vault"},
                    {
                        "name": "access-telemetry-secrets",
                        "observedType": "secretstores.hashicorp.vault",
                    },
                ],
            }
        ),
        encoding="utf-8",
    )
    (root / "openbao-bootstrap.json").write_text(
        json.dumps(
            {
                "schemaVersion": 1,
                "image": "quay.io/openbao/openbao:2.6.4@sha256:cf2340fc9a22cb9358ca0defd1f39b65673836bd23fe2bb8984a07e11fe13ef4",
                "endpoint": "https://hexalith-keys.openbao.svc.cluster.local:8200",
                "tlsVerify": True,
                "skipVerify": False,
                "runtimePrefix": "hexalith/memories/runtime",
                "accessTelemetryPrefix": "hexalith/memories/access-telemetry",
                "stages": [
                    "service-ready",
                    "initialized",
                    "unsealed",
                    "kv-v2",
                    "policies",
                    "seeded",
                    "scoped-tokens",
                    "isolation-verified",
                    "bootstrap-secrets",
                    "root-revoked",
                ],
                "isolation": {
                    "runtimeAllowed": True,
                    "runtimeDeniedCrossPrefix": True,
                    "accessAllowed": True,
                    "accessDeniedCrossPrefix": True,
                },
            }
        ),
        encoding="utf-8",
    )


def run_validator(root: Path, env: dict[str, str] | None = None) -> subprocess.CompletedProcess[str]:
    out = io.StringIO()
    err = io.StringIO()
    rc = 0
    with redirect_stdout(out), redirect_stderr(err):
        try:
            validator_mod.validate_production_deployment_evidence(root, env=env)
        except Exception as exc:
            rc = 1
            err.write(str(exc) + "\n")
    return subprocess.CompletedProcess(["validate"], rc, out.getvalue(), err.getvalue())


def combined_output(result: subprocess.CompletedProcess[str]) -> str:
    return ((result.stdout or "") + "\n" + (result.stderr or "")).strip()


def write_kubectl_stub(root: Path, transcript: str) -> Path:
    bin_dir = root / "stub-bin"
    bin_dir.mkdir(parents=True, exist_ok=True)
    transcript_path = root / "in-container.txt"
    transcript_path.write_text(transcript, encoding="utf-8")
    stub = bin_dir / "kubectl"
    stub.write_text(f'#!/bin/sh\ncat "{transcript_path}"\nexit 0\n', encoding="utf-8")
    stub.chmod(0o755)
    return bin_dir


class ProductionDeploymentEvidenceTests(unittest.TestCase):
    def test_openbao_profile_reader_refuses_malformed_or_aliased_pins(self) -> None:
        profile = json.loads((REPO_ROOT / "deploy/openbao/profile-pins.json").read_text(encoding="utf-8"))
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "profile.json"
            for content in (
                "invalid JSON",
                json.dumps({key: value for key, value in profile.items() if key != "qualificationTag"}),
                json.dumps({**profile, "accessTelemetryKvPrefix": profile["runtimeKvPrefix"]}),
                json.dumps({**profile, "imageRepository": [profile["imageRepository"]]}),
            ):
                with self.subTest(content=content):
                    path.write_text(content, encoding="utf-8")
                    with self.assertRaises(ValueError):
                        pins_mod.read_openbao_profile_pins(path)

    def test_fault_rollouts_preserve_capacity_and_restore_deployment_state(self) -> None:
        verifier = VERIFIER_PATH.read_text(encoding="utf-8")
        self.assertIn("save_memories_deployment_state", verifier)
        self.assertIn("set_capacity_preserving_memories_rollout", verifier)
        self.assertIn("restore_memories_deployment_state", verifier)
        self.assertIn('"maxSurge":0', verifier)
        self.assertIn('"maxUnavailable":1', verifier)
        self.assertIn('"/spec/replicas"', verifier)
        self.assertIn('"/spec/strategy"', verifier)
        self.assertIn("required-server-restored", verifier)
        self.assertIn("required-server-mcp-restored", verifier)

    def test_health_probe_uses_authenticated_image_native_client_and_preserves_fault_body(self) -> None:
        probe = verifier_mod.IN_CONTAINER_HEALTH_PROBE
        self.assertIn('wgetOutput="$(wget -S -O- -T 6 --header="dapr-api-token: ${APP_API_TOKEN}"', probe)
        self.assertIn("wgetExit=$?", probe)
        self.assertIn("dapr-api-token: %s", probe)

    def test_evidence_redaction_preserves_diagnostic_fragments(self) -> None:
        text = (
            "pod ready with verification-redis-password and verification-access-telemetry-marker "
            "and -----BEGIN PRIVATE KEY-----\nabc\n-----END PRIVATE KEY----- "
            "and hvs.0123456789abcdef0123456789"
        )
        redacted = openbao_mod.protect_evidence_text(text)
        self.assertIn("pod ready with *** and *** and *** and ***", redacted)
        self.assertNotIn("verification-redis-password", redacted)
        self.assertNotIn("verification-access-telemetry-marker", redacted)
        self.assertNotIn("BEGIN PRIVATE KEY", redacted)
        self.assertNotIn("hvs.0123456789", redacted)

    def test_redaction_at_write_does_not_corrupt_the_health_decision(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            transcript = 'HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{"schemaVersion":1,"status":"Healthy"}\n'
            bin_dir = write_kubectl_stub(root, transcript)
            with mock.patch.dict(
                os.environ,
                {"PATH": f"{bin_dir}{os.pathsep}{os.environ.get('PATH', '')}", "HEXALITH_ZOT_USERNAME": "Healthy"},
            ):
                resp = verifier_mod.get_health_response("pod-1", "memories", namespace="ns")
            self.assertEqual(200, resp["StatusCode"])
            self.assertEqual("Healthy", json.loads(resp["Body"])["status"])

    def test_health_probe_shell_contract_handles_authenticated_200_and_503(self) -> None:
        probe = verifier_mod.IN_CONTAINER_HEALTH_PROBE
        for status, health_status in ((200, "Healthy"), (503, "Unhealthy")):
            with self.subTest(status=status), tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                bin_dir = root / "bin"
                bin_dir.mkdir()
                wget_args = root / "wget-args.txt"
                nc_request = root / "nc-request.txt"
                (bin_dir / "wget").write_text(
                    """#!/bin/sh
printf '%s\n' "$@" > "$WGET_ARGS_LOG"
if [ "$PROBE_STATUS" = "200" ]; then
    printf '  HTTP/1.1 200 OK\n' >&2
    printf '{"schemaVersion":1,"status":"Healthy"}\n'
    exit 0
fi
printf '  HTTP/1.1 503 Service Unavailable\n' >&2
exit 8
""",
                    encoding="utf-8",
                )
                (bin_dir / "nc").write_text(
                    """#!/bin/sh
cat > "$NC_REQUEST_LOG"
printf 'HTTP/1.1 503 Service Unavailable\r\nContent-Type: application/json\r\n\r\n{"schemaVersion":1,"status":"Unhealthy"}\n'
""",
                    encoding="utf-8",
                )
                (bin_dir / "sleep").write_text("#!/bin/sh\nexit 0\n", encoding="utf-8")
                for executable in bin_dir.iterdir():
                    os.chmod(executable, 0o755)

                env = os.environ.copy()
                env.update(
                    PATH=str(bin_dir) + os.pathsep + env["PATH"],
                    APP_API_TOKEN="verification-app-api-token",
                    PROBE_STATUS=str(status),
                    WGET_ARGS_LOG=str(wget_args),
                    NC_REQUEST_LOG=str(nc_request),
                )
                result = subprocess.run(
                    ["/bin/sh", "-ec", probe],
                    cwd=REPO_ROOT,
                    env=env,
                    text=True,
                    capture_output=True,
                    check=False,
                )
                self.assertEqual(0, result.returncode, result.stdout + result.stderr)
                self.assertIn(f"HTTP/1.1 {status}", result.stdout)
                self.assertIn(f'"status":"{health_status}"', result.stdout)
                self.assertIn("dapr-api-token: verification-app-api-token", wget_args.read_text(encoding="utf-8"))
                if status == 503:
                    self.assertIn("dapr-api-token: verification-app-api-token", nc_request.read_text(encoding="utf-8"))
                else:
                    self.assertFalse(nc_request.exists())

    def test_missing_health_response_evidence_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            for path in root.glob("health-*.json"):
                path.unlink()
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("health response", combined_output(result))

    def test_complete_success_and_failure_evidence_pass(self) -> None:
        for status in ("succeeded", "failed"):
            with self.subTest(status=status), tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                write_complete_evidence(root, status=status)
                result = run_validator(root)
                self.assertEqual(0, result.returncode, combined_output(result))

    def test_missing_required_cluster_evidence_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "events.txt").unlink()
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("events.txt", combined_output(result))

    def test_success_evidence_before_final_restoration_stage_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root, stage="required-server-restored")
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            out = combined_output(result)
            self.assertIn("Succeeded production deployment evidence", out)
            self.assertIn("required-server-mcp-restored", out)

    def test_known_verification_secret_canary_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "memories-current.log").write_text("leaked verification-invalid-dapr-api-token", encoding="utf-8")
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("unredacted secret canary", combined_output(result))

    def test_access_telemetry_marker_canary_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "events.txt").write_text("leaked verification-access-telemetry-marker", encoding="utf-8")
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("unredacted secret canary", combined_output(result))

    def test_health_probe_falls_back_to_netcat_on_any_wget_failure(self) -> None:
        probe = verifier_mod.IN_CONTAINER_HEALTH_PROBE
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            bin_dir = root / "bin"
            bin_dir.mkdir()
            nc_request = root / "nc-request.txt"
            (bin_dir / "wget").write_text("#!/bin/sh\nprintf 'wget: download timed out\\n' >&2\nexit 1\n", encoding="utf-8")
            (bin_dir / "nc").write_text(
                '#!/bin/sh\ncat > "$NC_REQUEST_LOG"\nprintf \'HTTP/1.1 200 OK\\r\\nContent-Type: application/json\\r\\n\\r\\n{"schemaVersion":1,"status":"Healthy"}\\n\'\n',
                encoding="utf-8",
            )
            (bin_dir / "sleep").write_text("#!/bin/sh\nexit 0\n", encoding="utf-8")
            for executable in bin_dir.iterdir():
                os.chmod(executable, 0o755)

            env = os.environ.copy()
            env.update(
                PATH=str(bin_dir) + os.pathsep + env["PATH"],
                APP_API_TOKEN="verification-app-api-token",
                NC_REQUEST_LOG=str(nc_request),
            )
            result = subprocess.run(["/bin/sh", "-ec", probe], cwd=REPO_ROOT, env=env, text=True, capture_output=True, check=False)
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertTrue(nc_request.exists())
            self.assertIn('"status":"Healthy"', result.stdout)

    def test_health_json_body_extracts_the_last_status_bearing_object(self) -> None:
        cases = (
            (
                'wget: note {not json}\n{"note":"a \\"quoted\\" {brace}"}\n{"schemaVersion":1,"status":"Unhealthy"}',
                '{"schemaVersion":1,"status":"Unhealthy"}',
            ),
            (
                '{"schemaVersion":1,"status":"Healthy"}\n{"schemaVersion":1,"status":"Unhealthy"}',
                '{"schemaVersion":1,"status":"Unhealthy"}',
            ),
            (
                '{"detail":"unbalanced { in a string","status":"Healthy"}',
                '{"detail":"unbalanced { in a string","status":"Healthy"}',
            ),
            (
                '{"schemaVersion":1,"status":"Healthy"}\nerror: unable to upgrade connection: '
                '{"kind":"Status","apiVersion":"v1","status":"Failure","message":"upgrade failed"}',
                '{"schemaVersion":1,"status":"Healthy"}',
            ),
        )
        for text, expected in cases:
            with self.subTest(text=text):
                self.assertEqual(expected, health_mod.get_health_json_body(text))

    def test_health_status_code_uses_the_last_status_line(self) -> None:
        text = "  HTTP/1.1 200 OK\nwget: retrying\n  HTTP/1.1 503 Service Unavailable"
        self.assertEqual(503, health_mod.get_health_status_code(text))
        self.assertIsNone(health_mod.get_health_status_code("no status line here"))

    def test_malformed_health_body_fails_a_succeeded_run(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "health-initial-server-health.json").write_text(
                json.dumps(
                    {
                        "schemaVersion": 1,
                        "stage": "initial-server-health",
                        "attempt": 1,
                        "statusCode": 200,
                        "body": "not json at all",
                        "transcript": "captured malformed health response",
                    }
                ),
                encoding="utf-8",
            )
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("unparsable body", combined_output(result))

    def test_health_evidence_without_a_transcript_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            path = root / "health-initial-server-health.json"
            health = json.loads(path.read_text(encoding="utf-8"))
            health.pop("transcript")
            path.write_text(json.dumps(health), encoding="utf-8")
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("transcript", combined_output(result))

    def test_health_status_code_outside_200_or_503_fails_a_succeeded_run(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "health-initial-server-health.json").write_text(
                json.dumps(
                    {
                        "schemaVersion": 1,
                        "stage": "initial-server-health",
                        "attempt": 1,
                        "statusCode": 500,
                        "body": json.dumps({"schemaVersion": 1, "status": "Healthy"}),
                        "transcript": "captured HTTP 500 health response",
                    }
                ),
                encoding="utf-8",
            )
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("valid HTTP status", combined_output(result))

    def test_wrong_health_schema_version_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "health-initial-server-health.json").write_text(
                json.dumps(
                    {
                        "schemaVersion": 2,
                        "stage": "initial-server-health",
                        "attempt": 1,
                        "statusCode": 200,
                        "body": json.dumps({"schemaVersion": 1, "status": "Healthy"}),
                        "transcript": "t",
                    }
                ),
                encoding="utf-8",
            )
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("schemaVersion", combined_output(result))

    def test_succeeded_run_without_an_observed_503_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "health-required-redis-unhealthy.json").unlink()
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("HTTP 200 and HTTP 503", combined_output(result))

    def test_failed_run_health_evidence_without_a_parsable_body_is_valid(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root, status="failed", stage="required-redis-unhealthy")
            for path in root.glob("health-*.json"):
                path.unlink()
            (root / "health-required-redis-unhealthy-001.json").write_text(
                json.dumps(
                    {
                        "schemaVersion": 1,
                        "stage": "required-redis-unhealthy",
                        "attempt": 1,
                        "statusCode": None,
                        "body": "wget: download timed out",
                        "transcript": "wget: download timed out",
                    }
                ),
                encoding="utf-8",
            )
            result = run_validator(root)
            self.assertEqual(0, result.returncode, combined_output(result))

    def test_succeeded_run_tolerates_a_malformed_earlier_attempt_for_the_same_stage(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "health-initial-server-health.json").unlink()
            (root / "health-initial-server-health-001.json").write_text(
                json.dumps(
                    {
                        "schemaVersion": 1,
                        "stage": "initial-server-health",
                        "attempt": 1,
                        "statusCode": None,
                        "body": "wget: download timed out",
                        "transcript": "wget: download timed out",
                    }
                ),
                encoding="utf-8",
            )
            (root / "health-initial-server-health-002.json").write_text(
                json.dumps(
                    {
                        "schemaVersion": 1,
                        "stage": "initial-server-health",
                        "attempt": 2,
                        "statusCode": 200,
                        "body": json.dumps({"schemaVersion": 1, "status": "Healthy"}),
                        "transcript": "captured Healthy response",
                    }
                ),
                encoding="utf-8",
            )
            result = run_validator(root)
            self.assertEqual(0, result.returncode, combined_output(result))

    def test_succeeded_run_fails_when_the_terminal_attempt_itself_is_malformed(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "health-initial-server-health.json").unlink()
            (root / "health-initial-server-health-001.json").write_text(
                json.dumps(
                    {
                        "schemaVersion": 1,
                        "stage": "initial-server-health",
                        "attempt": 1,
                        "statusCode": 200,
                        "body": json.dumps({"schemaVersion": 1, "status": "Healthy"}),
                        "transcript": "captured Healthy response",
                    }
                ),
                encoding="utf-8",
            )
            (root / "health-initial-server-health-002.json").write_text(
                json.dumps(
                    {
                        "schemaVersion": 1,
                        "stage": "initial-server-health",
                        "attempt": 2,
                        "statusCode": None,
                        "body": "wget: download timed out",
                        "transcript": "wget: download timed out",
                    }
                ),
                encoding="utf-8",
            )
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("unparsable body", combined_output(result))

    def test_renderer_rejects_transposed_and_duplicated_image_arguments(self) -> None:
        version = "1.2.3"
        correct = {
            "server_image": f"registry.hexalith.com/memories:{version}",
            "mcp_image": f"registry.hexalith.com/memories-mcp:{version}",
            "access_telemetry_image": f"registry.hexalith.com/memories-access-telemetry:{version}",
            "access_telemetry_clock_image": f"registry.hexalith.com/memories-access-telemetry-clock:{version}",
        }
        with tempfile.TemporaryDirectory() as temp:
            output = Path(temp) / "rendered.yaml"
            transposed = dict(correct)
            transposed["server_image"], transposed["mcp_image"] = correct["mcp_image"], correct["server_image"]
            with self.assertRaisesRegex(ValueError, "must reference repository"):
                renderer_mod.render_production_deployment(version=version, output_path=output, **transposed)

            duplicated = dict(correct)
            duplicated["mcp_image"] = correct["server_image"]
            with self.assertRaisesRegex(ValueError, "must reference repository"):
                renderer_mod.render_production_deployment(version=version, output_path=output, **duplicated)

    def test_renderer_requires_every_image_argument(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            output = Path(temp) / "rendered.yaml"
            with self.assertRaises(SystemExit) as ctx:
                with redirect_stderr(io.StringIO()):
                    renderer_mod.main(
                        [
                            "--version",
                            "1.2.3",
                            "--server-image",
                            "registry.hexalith.com/memories:1.2.3",
                            "--output-path",
                            str(output),
                        ]
                    )
            self.assertNotEqual(0, ctx.exception.code)
            self.assertFalse(output.exists())

    def test_verifier_stages_tls_openbao_before_application_scale_up(self) -> None:
        verifier = VERIFIER_PATH.read_text(encoding="utf-8")
        openbao = OPENBAO_PATH.read_text(encoding="utf-8")
        run_body = verifier.split("def run(self)", 1)[1]
        bootstrap_call = run_body.index("invoke_disposable_openbao_bootstrap(")
        apply_index = run_body.index('["apply", "-f", str(self.manifest_path)]')
        confirm_call = run_body.index("confirm_unmodified_openbao_secret_stores(")
        scale_down = run_body.index('"--replicas=0"')
        scale_up = run_body.index('"--replicas=2"')
        health_timeout = run_body.index("timeout_seconds=60, measure_from_container_running=True")
        self.assertLess(bootstrap_call, apply_index)
        self.assertLess(apply_index, confirm_call)
        self.assertLess(confirm_call, scale_down)
        self.assertLess(scale_down, scale_up)
        self.assertLess(scale_up, health_timeout)
        self.assertIn('"substitutionPerformed": False', verifier)
        self.assertIn("secretstores.hashicorp.vault", verifier)
        self.assertNotIn('"patch", "component"', verifier)
        self.assertIn("Refusing to confirm production secret stores", verifier)
        self.assertIn("secret-store-substitution.json", verifier)
        self.assertIn("openbao-bootstrap.json", verifier)
        profile = json.loads((REPO_ROOT / "deploy/openbao/profile-pins.json").read_text(encoding="utf-8"))
        self.assertEqual("hexalith/memories/runtime", profile["runtimeKvPrefix"])
        self.assertEqual("hexalith/memories/access-telemetry", profile["accessTelemetryKvPrefix"])
        self.assertEqual(
            "quay.io/openbao/openbao:2.6.4@sha256:cf2340fc9a22cb9358ca0defd1f39b65673836bd23fe2bb8984a07e11fe13ef4",
            openbao_mod.OPENBAO_PINNED_IMAGE,
        )
        self.assertNotIn("-dev", openbao)
        self.assertNotIn("BAO_DEV", openbao)
        self.assertIn('tls_min_version = "tls12"', openbao)
        self.assertIn('"skipVerify": False', openbao)
        self.assertIn("unseal_keys_b64", openbao)
        self.assertNotIn("keys_base64", openbao)
        self.assertIn("does not match the immutable pinned", verifier)
        self.assertIn("assert_openbao_acl_denial", openbao)
        self.assertIn("permission denied|not authorized", openbao)
        self.assertIn("--request-timeout=12s", openbao)
        self.assertIn("access-telemetry-secrets/access-telemetry-marker-key", verifier)
        self.assertIn("although the disabled lifecycle component is outside its scopes", verifier)
        self.assertIn("out-of-scope denial transcript leaked a secret value", verifier)
        self.assertIn("secret/openbao-access-telemetry-bootstrap", verifier)
        self.assertIn("dapr-secret-store-access", verifier)

    def test_missing_substitution_disclosure_fails_a_succeeded_run(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "secret-store-substitution.json").unlink()
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("secret-store-substitution.json is missing", combined_output(result))

    def test_missing_openbao_bootstrap_fails_a_succeeded_run(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            (root / "openbao-bootstrap.json").unlink()
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("openbao-bootstrap.json is missing", combined_output(result))

    def test_succeeded_run_requires_openbao_llm_access_evidence(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            path = root / "openbao-llm-access.json"
            evidence = json.loads(path.read_text(encoding="utf-8"))
            path.unlink()
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("must include openbao-llm-access.json", combined_output(result))

            missing_observation = json.loads(json.dumps(evidence))
            missing_observation["workloads"]["memories"]["observations"].pop()
            for invalid_evidence in (
                missing_observation,
                [evidence],
                dict(evidence, schemaVersion="1"),
                dict(evidence, unexpected="unexpected-value"),
            ):
                with self.subTest(invalid_evidence=invalid_evidence):
                    path.write_text(json.dumps(invalid_evidence), encoding="utf-8")
                    result = run_validator(root)
                    self.assertNotEqual(0, result.returncode)
                    self.assertIn("must confirm workload retrieval", combined_output(result))

    def test_openbao_bootstrap_validation_rules(self) -> None:
        cases = (
            ("skipVerify", True, "skipVerify=false"),
            ("endpoint", "https://openbao.example.invalid:8200", "is not the production TLS endpoint"),
            ("image", "quay.io/openbao/openbao:2.6.0@sha256:deadbeef", "is not the pinned OpenBao digest"),
            ("stages", ["service-ready", "initialized"], "missing required stage"),
        )
        for field, value, expected in cases:
            with self.subTest(field=field), tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                write_complete_evidence(root)
                bootstrap = json.loads((root / "openbao-bootstrap.json").read_text(encoding="utf-8"))
                bootstrap[field] = value
                (root / "openbao-bootstrap.json").write_text(json.dumps(bootstrap), encoding="utf-8")
                result = run_validator(root)
                self.assertNotEqual(0, result.returncode)
                self.assertIn(expected, combined_output(result))

    def test_openbao_bootstrap_incomplete_isolation_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            bootstrap = json.loads((root / "openbao-bootstrap.json").read_text(encoding="utf-8"))
            bootstrap["isolation"]["runtimeDeniedCrossPrefix"] = False
            (root / "openbao-bootstrap.json").write_text(json.dumps(bootstrap), encoding="utf-8")
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("isolation.runtimeDeniedCrossPrefix=true", combined_output(result))

    def test_failed_openbao_bootstrap_false_success_isolation_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root, status="failed", stage="openbao-initialize")
            bootstrap = {
                "schemaVersion": 1,
                "skipVerify": False,
                "stages": ["service-ready"],
                "isolation": {
                    "runtimeAllowed": True,
                    "runtimeDeniedCrossPrefix": True,
                    "accessAllowed": True,
                    "accessDeniedCrossPrefix": True,
                },
            }
            (root / "openbao-bootstrap.json").write_text(json.dumps(bootstrap), encoding="utf-8")
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("claims full isolation success without", combined_output(result))

    def test_unmodified_run_without_verified_vault_components_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            disclosure = json.loads((root / "secret-store-substitution.json").read_text(encoding="utf-8"))
            disclosure.pop("verifiedVaultComponents", None)
            (root / "secret-store-substitution.json").write_text(json.dumps(disclosure), encoding="utf-8")
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("verifiedVaultComponents", combined_output(result))

    def test_unmodified_run_is_accepted_only_via_a_positive_assertion(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            result = run_validator(root)
            self.assertEqual(0, result.returncode, combined_output(result))
            self.assertIn("substitutionPerformed=false", result.stdout)

    def test_unmodified_claim_contradicted_by_named_components_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            disclosure = json.loads((root / "secret-store-substitution.json").read_text(encoding="utf-8"))
            disclosure["substitutionPerformed"] = False
            disclosure["substitutedComponents"] = ["secretstore"]
            disclosure["observedComponents"] = [{"name": "secretstore", "observedType": "secretstores.kubernetes"}]
            disclosure["observedPostPatchTypes"] = ["secretstores.kubernetes"]
            (root / "secret-store-substitution.json").write_text(json.dumps(disclosure), encoding="utf-8")
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("while naming substituted components", combined_output(result))

    def test_disclosure_naming_a_component_it_never_observed_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root, status="failed")
            disclosure = {
                "schemaVersion": 2,
                "substitutionPerformed": True,
                "reason": "redacted verification-scoped substitution disclosure",
                "substitutedComponents": ["secretstore", "something-else"],
                "observedComponents": [{"name": "secretstore", "observedType": "secretstores.kubernetes"}],
                "originalType": "secretstores.hashicorp.vault",
                "substitutedType": "secretstores.kubernetes",
                "observedPostPatchTypes": ["secretstores.kubernetes"],
                "substitutionVerified": True,
                "verificationFailures": [],
                "residualVaultComponents": [],
            }
            (root / "secret-store-substitution.json").write_text(json.dumps(disclosure), encoding="utf-8")
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("does not observe exactly the components", combined_output(result))

    def test_failed_run_with_a_false_disclosure_and_without_disclosure(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root, status="failed", stage="initial-server-health")
            disclosure = json.loads((root / "secret-store-substitution.json").read_text(encoding="utf-8"))
            disclosure["substitutedType"] = "secretstores.hashicorp.vault"
            (root / "secret-store-substitution.json").write_text(json.dumps(disclosure), encoding="utf-8")
            result = run_validator(root)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("on a failed run does not match", combined_output(result))

            (root / "secret-store-substitution.json").unlink()
            result = run_validator(root)
            self.assertEqual(0, result.returncode, combined_output(result))
            self.assertNotIn("substitution", combined_output(result).lower())

    def test_substitution_disclosure_edge_cases(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            disclosure = json.loads((root / "secret-store-substitution.json").read_text(encoding="utf-8"))
            disclosure["reason"] = "   "
            (root / "secret-store-substitution.json").write_text(json.dumps(disclosure), encoding="utf-8")
            self.assertIn("non-empty reason", combined_output(run_validator(root)).lower())

            disclosure["reason"] = "valid"
            disclosure["substitutedType"] = "SecretStores.Kubernetes"
            (root / "secret-store-substitution.json").write_text(json.dumps(disclosure), encoding="utf-8")
            self.assertIn("does not match the declared", combined_output(run_validator(root)).lower())

            (root / "secret-store-substitution.json").write_text('{"schemaVersion":1,', encoding="utf-8")
            self.assertIn("not parsable json", combined_output(run_validator(root)).lower())

    def test_environment_secret_canary_fails(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_complete_evidence(root)
            canary = "zot-secret-canary-for-evidence-test"
            (root / "events.txt").write_text(canary, encoding="utf-8")
            env = os.environ.copy()
            env["HEXALITH_ZOT_API_KEY"] = canary
            result = run_validator(root, env)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("unredacted secret canary", combined_output(result))


class OpenBaoSecretTransportTests(unittest.TestCase):
    def tearDown(self) -> None:
        openbao_mod.clear_openbao_redaction_secrets()

    def test_kubectl_and_bao_arguments_never_carry_secret_values(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            capture = root / "capture.jsonl"
            kubectl = root / "kubectl"
            kubectl.write_text(
                "#!/usr/bin/env python3\n"
                "import json, os, sys\n"
                "args = sys.argv[1:]\n"
                f"with open({str(capture)!r}, 'a', encoding='utf-8') as output:\n"
                "    output.write(json.dumps({'kubectl': args}) + '\\n')\n"
                "command = args[args.index('--') + 1:]\n"
                "os.execvp(command[0], command)\n",
                encoding="utf-8",
            )
            bao = root / "bao"
            bao.write_text(
                "#!/usr/bin/env python3\n"
                "import json, os, sys\n"
                "args = sys.argv[1:]\n"
                "payload = sys.stdin.read() if args[-1] == '-' else ''\n"
                f"with open({str(capture)!r}, 'a', encoding='utf-8') as output:\n"
                "    output.write(json.dumps({'bao': args, 'token': os.getenv('BAO_TOKEN'), 'payload': payload}) + '\\n')\n"
                "if args[:2] == ['operator', 'init']:\n"
                "    print(json.dumps({'root_token': 'root-token-canary', 'unseal_keys_b64': ['unseal-canary']}))\n"
                "elif args[:2] == ['token', 'create']:\n"
                "    print(json.dumps({'auth': {'client_token': 'scoped-token-canary'}}))\n",
                encoding="utf-8",
            )
            kubectl.chmod(0o755)
            bao.chmod(0o755)

            with mock.patch.dict(os.environ, {"PATH": f"{root}{os.pathsep}{os.environ.get('PATH', '')}"}):
                session = openbao_mod.initialize_disposable_openbao("test-ca")
                openbao_mod.install_openbao_read_policy(session["RootToken"], "runtime", "test/runtime")
                openbao_mod.set_openbao_secret_map(
                    session["RootToken"],
                    "test/runtime",
                    "credentials",
                    {"password": "field-canary=é\nnext line"},
                )
                token = openbao_mod.new_openbao_scoped_token(session["RootToken"], "runtime")
                openbao_mod.invoke_openbao_pod_raw(["kv", "get", "-mount=secret", "test/runtime/credentials"], token=token)
                openbao_mod.invoke_openbao_pod_raw(["token", "revoke", "-self"], token=session["RootToken"])

            records = [json.loads(line) for line in capture.read_text(encoding="utf-8").splitlines()]
            calls = [record["kubectl"] for record in records if "kubectl" in record]
            commands = [record for record in records if "bao" in record]
            self.assertEqual(8, len(calls))
            self.assertEqual(8, len(commands))
            self.assertNotIn("-i", calls[0])
            self.assertTrue(all("-i" in call for call in calls[1:]))
            for canary in ("root-token-canary", "unseal-canary", "scoped-token-canary", "field-canary"):
                self.assertNotIn(canary, json.dumps(calls))
                self.assertNotIn(canary, json.dumps([record["bao"] for record in commands]))
            self.assertEqual({"key": "unseal-canary"}, json.loads(commands[1]["payload"]))
            self.assertIn('path "secret/data/test/runtime/*"', commands[3]["payload"])
            self.assertEqual({"password": "field-canary=é\nnext line"}, json.loads(commands[4]["payload"]))
            self.assertEqual(
                [None, None, *["root-token-canary"] * 4, "scoped-token-canary", "root-token-canary"],
                [command["token"] for command in commands],
            )


class OpenBaoBootstrapExecutionTests(unittest.TestCase):
    runtime_prefix = "hexalith/memories/runtime"
    access_prefix = "hexalith/memories/access-telemetry"
    stages = [
        "service-ready", "initialized", "unsealed", "kv-v2", "policies", "seeded",
        "scoped-tokens", "isolation-verified", "bootstrap-secrets", "root-revoked",
    ]
    seeded = {
        "runtime": {
            "redis-secret": {"password": "verification-redis-password", "falkordb-password": "verification-falkordb-password"},
            "llm-secret": {"OPENAI_API_KEY": "verification-openai-key"},
            "google-embedding-api-key": {"google-embedding-api-key": "verification-google-key"},
            "memories-embedding-client-secret": {"memories-embedding-client-secret": "verification-embedding-secret"},
        },
        "access": {
            "redis-secret": {"password": "verification-redis-password"},
            "access-telemetry-marker-key": {"access-telemetry-marker-key": "verification-access-telemetry-marker"},
        },
    }
    actions = [
        "context", "namespace", "tls-secret", "config", "apply", "ready", "initialize",
        "unseal", "enable-kv", "runtime-policy", "access-policy",
        *(f"seed-{scope}-{name}" for scope, secrets in seeded.items() for name in secrets),
        "runtime-token", "access-token", "runtime-read", "runtime-cross-prefix", "access-read",
        "access-cross-prefix", "publish-runtime", "publish-access", "revoke-root",
    ]
    secret_names = ["openbao-runtime-bootstrap", "openbao-access-telemetry-bootstrap"]

    def tearDown(self) -> None:
        openbao_mod.clear_openbao_redaction_secrets()

    def run_bootstrap(self, action: str = "", response: str = ""):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            kubectl = root / "kubectl"
            fixture = Path(__file__).with_name("fixtures") / "openbao_bootstrap_kubectl.py"
            kubectl.write_bytes(fixture.read_bytes())
            kubectl.chmod(0o755)
            ownership: dict[str, object] = {"NamespaceCreated": False, "BootstrapSecrets": []}
            env_patch = {
                "PATH": f"{root}{os.pathsep}{os.environ.get('PATH', '')}",
                "TMPDIR": str(root),
                "STUB_OPENBAO_ACTION": action,
                "STUB_OPENBAO_RESPONSE": response,
            }
            old_umask = os.umask(0) if os.name == "posix" else None
            old_tempdir = tempfile.tempdir
            tempfile.tempdir = str(root)
            out = io.StringIO()
            err = io.StringIO()
            rc = 0
            try:
                with mock.patch.dict(os.environ, env_patch), redirect_stdout(out), redirect_stderr(err):
                    try:
                        openbao_mod.invoke_disposable_openbao_bootstrap(
                            "test-app",
                            "bootstrap-test",
                            root,
                            ownership,
                        )
                    except Exception as exc:
                        rc = 1
                        err.write(str(exc) + "\n")
            finally:
                tempfile.tempdir = old_tempdir
                if old_umask is not None:
                    os.umask(old_umask)

            result = subprocess.CompletedProcess(["bootstrap"], rc, out.getvalue(), err.getvalue())
            receipt_path = root / "openbao-bootstrap.json"
            self.assertTrue(receipt_path.is_file(), combined_output(result))
            receipt_text = receipt_path.read_text(encoding="utf-8")
            commands = [json.loads(line) for line in (root / "commands.jsonl").read_text(encoding="utf-8").splitlines()]
            self.assertTrue(ownership["NamespaceCreated"])
            self.assertEqual([], list(root.glob("openbao-verify-*")))
            self.assertEqual([], list(root.glob("openbao-bootstrap-*")))
            self.assertEqual([], list(root.glob("openbao-config-*")))
            if os.name == "posix":
                for command in commands:
                    modes = command.get("privateFilePermissions", {})
                    if command["action"] == "tls-secret":
                        self.assertEqual({"tls.key": [0o600, 0o700], "ca.key": [0o600, 0o700]}, modes)
                    elif command["action"] in ("publish-runtime", "publish-access"):
                        self.assertEqual({"token": [0o600, 0o700], "ca.pem": [0o600, 0o700]}, modes)
            argv = json.dumps([command["args"] for command in commands])
            seeded_values = {v for secrets in self.seeded.values() for fields in secrets.values() for v in fields.values()}
            for canary in (
                "fixture-root-token", "fixture-unseal-key", "fixture-runtime-token", "fixture-access-token",
                "fixture-runtime-read-value", "fixture-access-read-value", "BEGIN PRIVATE KEY",
                "fixture-private-key-canary", "hvs.fixtureTokenCanary0123456789", *sorted(seeded_values),
            ):
                self.assertNotIn(canary, receipt_text)
                self.assertNotIn(canary, argv)
                self.assertNotIn(canary, combined_output(result))
            return result, json.loads(receipt_text), commands, list(ownership["BootstrapSecrets"])

    def test_bootstrap_seeds_scoped_secrets_verifies_isolation_and_revokes_root(self) -> None:
        for response in ("", "mount-exists"):
            with self.subTest(response=response):
                result, receipt, commands, owned = self.run_bootstrap("enable-kv" if response else "", response)
                self.assertEqual(0, result.returncode, combined_output(result))
                self.assertEqual(self.actions, [command["action"] for command in commands])
                self.assertEqual(self.stages, receipt["stages"])
                self.assertEqual(self.secret_names, owned)
                self.assertEqual(self.secret_names, receipt["bootstrapSecretNames"])
                self.assertEqual(["token", "ca.pem"], receipt["bootstrapSecretKeys"])
                self.assertEqual(
                    {
                        "runtimeAllowed": True,
                        "runtimeDeniedCrossPrefix": True,
                        "accessAllowed": True,
                        "accessDeniedCrossPrefix": True,
                    },
                    receipt["isolation"],
                )
                self.assertTrue(receipt["tlsVerify"])
                self.assertFalse(receipt["skipVerify"])
                self.assertEqual("https://hexalith-keys.openbao.svc.cluster.local:8200", receipt["endpoint"])
                self.assertNotIn("error", receipt)
                calls = {command["action"]: command for command in commands}
                self.assertEqual(["token", "revoke", "-self"], calls["revoke-root"]["bao"])

    def test_early_rollout_failure_redacts_native_diagnostics_on_stderr_and_in_receipt(self) -> None:
        result, receipt, commands, owned = self.run_bootstrap("ready", "sensitive-exit")
        self.assertNotEqual(0, result.returncode)
        self.assertEqual(self.actions[: self.actions.index("ready") + 1], [c["action"] for c in commands])
        self.assertEqual([], owned)
        self.assertEqual([], receipt["stages"])
        self.assertEqual("openbao-bootstrap", receipt["errorStage"])
        self.assertIn("rollout rejected (Forbidden)", receipt["error"])
        self.assertIn("failed at stage openbao-bootstrap", result.stderr)

    def test_bootstrap_failures_stop_at_the_failing_command_and_preserve_safe_stage_evidence(self) -> None:
        for action, response, stage, completed, message in (
            ("apply", "exit", "bootstrap", 0, "Service/Deployment"),
            ("initialize", "exit", "initialize", 1, "initialize failed"),
            ("initialize", "non-json", "initialize", 1, "non-JSON output"),
            ("initialize", "empty-object", "initialize", 1, "did not return a root token"),
            ("unseal", "exit", "unseal", 1, "unseal failed"),
            ("enable-kv", "exit", "enable-kv", 1, "KV v2 mount failed"),
            ("runtime-policy", "exit", "policies", 4, "installation failed"),
            ("seed-runtime-redis-secret", "exit", "seed", 5, "seed of"),
            ("runtime-token", "exit", "scoped-tokens", 6, "creation for"),
            ("runtime-token", "non-json", "scoped-tokens", 6, "non-JSON output"),
            ("runtime-token", "empty-object", "scoped-tokens", 6, "returned an empty token"),
            ("runtime-read", "exit", "access-isolation", 7, "could not read the allow-listed"),
            ("runtime-cross-prefix", "success", "access-isolation", 7, "unexpectedly succeeded"),
            ("access-cross-prefix", "exit", "access-isolation", 7, "non-ACL error"),
            ("publish-access", "exit", "bootstrap-secrets", 8, "AlreadyExists"),
            ("revoke-root", "exit", "revoke-root", 9, "root-token revoke failed"),
        ):
            with self.subTest(action=action, response=response):
                result, receipt, commands, owned = self.run_bootstrap(action, response)
                self.assertNotEqual(0, result.returncode)
                self.assertEqual(self.actions[: self.actions.index(action) + 1], [c["action"] for c in commands])
                self.assertEqual(self.stages[:completed], receipt["stages"])
                self.assertEqual(f"openbao-{stage}", receipt["errorStage"])
                self.assertIn(message, receipt["error"])
                self.assertEqual({completed >= 8}, set(receipt["isolation"].values()))
                expected_owned = {"publish-access": self.secret_names[:1], "revoke-root": self.secret_names}
                self.assertEqual(expected_owned.get(action, []), owned)


class OpenBaoCleanupExecutionTests(unittest.TestCase):
    def test_cleanup_failure_cannot_leave_a_successful_verification_receipt(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            verifier = verifier_mod.ProductionDeploymentVerifier(
                server_archive="s.tar",
                mcp_archive="m.tar",
                access_telemetry_archive="at.tar",
                access_telemetry_clock_archive="atc.tar",
                version="0.0.0",
                cluster_name="test",
                evidence_directory=str(root),
                keep_cluster=True,
            )
            verifier.cluster_created = True
            verifier.verification_stage = "required-server-mcp-restored"
            with (
                mock.patch.object(verifier, "write_cluster_diagnostics"),
                mock.patch.object(
                    verifier_mod,
                    "remove_disposable_openbao",
                    side_effect=RuntimeError("owned OpenBao cleanup failed"),
                ),
            ):
                with self.assertRaisesRegex(RuntimeError, "owned OpenBao cleanup failed"):
                    verifier._finalize(True, None)

            evidence = json.loads((root / "verification-result.json").read_text(encoding="utf-8"))
            self.assertEqual("failed", evidence["status"])
            self.assertEqual("required-server-mcp-restored", evidence["stage"])
            self.assertEqual("owned OpenBao cleanup failed", evidence["error"])

    def test_disposable_manifest_mounts_data_on_a_read_only_root(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            capture = root / "deployment.yaml"
            kubectl = root / "kubectl"
            kubectl.write_text(
                f'#!/bin/sh\n[ "$1" = apply ] && cat > {shlex.quote(str(capture))}\nexit 0\n',
                encoding="utf-8",
            )
            kubectl.chmod(0o755)
            tls = {"ServerCertificatePath": "cert", "ServerKeyPath": "key", "CaCertificatePath": "ca"}
            ownership = {"NamespaceCreated": False}
            with mock.patch.dict(os.environ, {"PATH": f"{root}{os.pathsep}{os.environ.get('PATH', '')}"}):
                openbao_mod.deploy_disposable_openbao_service(tls, openbao_mod.OPENBAO_PINNED_IMAGE, ownership)
            self.assertTrue(ownership["NamespaceCreated"])
            deployment = capture.read_text(encoding="utf-8").split("kind: Deployment\n", 1)[1]
            self.assertRegex(deployment, r"(?m)^            readOnlyRootFilesystem: true$")
            self.assertRegex(deployment, r"(?m)^            - name: data\n              mountPath: /openbao/data$")
            self.assertRegex(deployment, r"(?m)^        - name: data\n          emptyDir: \{\}$")

    def test_partial_bootstrap_and_failed_delete_only_retire_owned_resources(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            capture = root / "commands.jsonl"
            kubectl = root / "kubectl"
            kubectl.write_text(
                "#!/usr/bin/env python3\n"
                "import json, os, sys\n"
                "args = sys.argv[1:]\n"
                f"with open({str(capture)!r}, 'a', encoding='utf-8') as output:\n"
                "    output.write(json.dumps(args) + '\\n')\n"
                "if args == ['config', 'current-context']:\n"
                "    print(os.environ['STUB_OPENBAO_CONTEXT'])\n"
                "if args[:3] == ['create', 'secret', 'generic'] and 'access-telemetry' in args[3]:\n"
                "    sys.exit(1)\n"
                "if args[:2] == ['delete', 'secret'] and os.environ.get('STUB_OPENBAO_DELETE_FAILURE'):\n"
                "    sys.exit(1)\n",
                encoding="utf-8",
            )
            kubectl.chmod(0o755)
            ownership: dict[str, object] = {"NamespaceCreated": True, "BootstrapSecrets": []}
            base_env = {"PATH": f"{root}{os.pathsep}{os.environ.get('PATH', '')}"}
            with mock.patch.dict(os.environ, {**base_env, "STUB_OPENBAO_CONTEXT": "production"}):
                with self.assertRaisesRegex(RuntimeError, "Failed to create bootstrap Secret/"):
                    openbao_mod.publish_openbao_bootstrap_secrets("app", "runtime-canary", "access-canary", "test-ca", ownership)
                with self.assertRaisesRegex(RuntimeError, "Refusing to clean up"):
                    openbao_mod.remove_disposable_openbao("app", "test", ownership)
            with mock.patch.dict(os.environ, {**base_env, "STUB_OPENBAO_CONTEXT": "kind-test", "STUB_OPENBAO_DELETE_FAILURE": "1"}):
                with self.assertRaisesRegex(RuntimeError, "Failed to clean up"):
                    openbao_mod.remove_disposable_openbao("app", "test", ownership)
            self.assertFalse(ownership["NamespaceCreated"])
            self.assertEqual(1, len(ownership["BootstrapSecrets"]))
            with mock.patch.dict(os.environ, {**base_env, "STUB_OPENBAO_CONTEXT": "kind-test"}):
                os.environ.pop("STUB_OPENBAO_DELETE_FAILURE", None)
                openbao_mod.remove_disposable_openbao("app", "test", ownership)
                openbao_mod.remove_disposable_openbao("app", "test", ownership)

            actions = [json.loads(line) for line in capture.read_text(encoding="utf-8").splitlines()]
            self.assertEqual(
                [
                    ["create", "secret", "generic", "openbao-runtime-bootstrap"],
                    ["create", "secret", "generic", "openbao-access-telemetry-bootstrap"],
                    ["config", "current-context"],
                    ["config", "current-context"],
                    ["delete", "secret", "openbao-runtime-bootstrap", "-n"],
                    ["delete", "namespace", "openbao", "--ignore-not-found"],
                    ["config", "current-context"],
                    ["delete", "secret", "openbao-runtime-bootstrap", "-n"],
                ],
                [action[:4] for action in actions],
            )


class GetHealthResponseExecutionTests(unittest.TestCase):
    def drive(self, *, in_container: str, fallback: str) -> dict[str, object]:
        called = [False]

        def fake_pf(pod: str, container: str, *, namespace: str = "") -> str:
            called[0] = True
            return fallback

        with tempfile.TemporaryDirectory() as tmp:
            bin_dir = write_kubectl_stub(Path(tmp), in_container)
            with mock.patch.dict(os.environ, {"PATH": f"{bin_dir}{os.pathsep}{os.environ.get('PATH', '')}"}):
                resp = verifier_mod.get_health_response("pod-under-test", "server", namespace="ns", port_forward_fn=fake_pf)
        return {"fallback_called": called[0], "status_code": resp["StatusCode"], "body": resp["Body"]}

    def test_healthy_in_container_response_does_not_fire_the_port_forward_fallback(self) -> None:
        result = self.drive(
            in_container='HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{"schemaVersion":1,"status":"Healthy"}\n',
            fallback='HTTP/1.1 503 Service Unavailable\n\n{"schemaVersion":1,"status":"Unhealthy"}\n',
        )
        self.assertFalse(result["fallback_called"])
        self.assertEqual(200, result["status_code"])
        self.assertEqual("Healthy", json.loads(str(result["body"]))["status"])

    def test_malformed_in_container_transcript_parses_the_fallback_in_isolation(self) -> None:
        result = self.drive(
            in_container='nc-fallback begin (wget exit 1)\n{"truncated":"no close brace\nnc-fallback end (nc exit 1)\n',
            fallback='HTTP/1.1 503 Service Unavailable\n\n{"schemaVersion":1,"status":"Unhealthy"}\n',
        )
        self.assertTrue(result["fallback_called"])
        self.assertEqual("Unhealthy", json.loads(str(result["body"]))["status"])

    def test_fallback_status_code_outside_the_stage_contract_cannot_replace_the_pod_answer(self) -> None:
        result = self.drive(
            in_container="HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\n\r\nnot json at all\n",
            fallback='HTTP/1.1 401 Unauthorized\n\n{"schemaVersion":1,"status":"Healthy"}\n',
        )
        self.assertTrue(result["fallback_called"])
        self.assertEqual(200, result["status_code"])
        self.assertNotIn('"status":"Healthy"', str(result["body"]))

    def test_fallback_status_code_inside_the_stage_contract_replaces_the_pod_answer(self) -> None:
        result = self.drive(
            in_container="HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\n\r\nnot json at all\n",
            fallback='HTTP/1.1 503 Service Unavailable\n\n{"schemaVersion":1,"status":"Unhealthy"}\n',
        )
        self.assertTrue(result["fallback_called"])
        self.assertEqual(503, result["status_code"])
        self.assertEqual("Unhealthy", json.loads(str(result["body"]))["status"])


class DisposableClusterGuardExecutionTests(unittest.TestCase):
    def run_guard(self, *, context: str, stderr: str = "", exit_code: int = 0) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            bin_dir = Path(tmp) / "stub-bin"
            bin_dir.mkdir()
            stub = bin_dir / "kubectl"
            stub.write_text(
                "#!/bin/sh\n"
                + (f"printf %s {shlex.quote(stderr)} 1>&2\n" if stderr else "")
                + f"printf %s {shlex.quote(context)}\n"
                + f"exit {exit_code}\n",
                encoding="utf-8",
            )
            stub.chmod(0o755)
            with mock.patch.dict(os.environ, {"PATH": f"{bin_dir}{os.pathsep}{os.environ.get('PATH', '')}"}):
                openbao_mod.assert_disposable_cluster_context("memories-prod-verify")

    def test_guard_refuses_a_nonzero_exit_that_still_prints_a_context(self) -> None:
        with self.assertRaisesRegex(RuntimeError, "Refusing to substitute secret stores"):
            self.run_guard(context="kind-memories-prod-verify", exit_code=1)

    def test_guard_allows_the_disposable_cluster(self) -> None:
        self.run_guard(context="kind-memories-prod-verify")

    def test_guard_refuses_any_other_context(self) -> None:
        with self.assertRaisesRegex(RuntimeError, "Refusing to substitute secret stores"):
            self.run_guard(context="jpiquot@local")

    def test_guard_tolerates_a_kubectl_warning_on_stderr(self) -> None:
        self.run_guard(
            context="kind-memories-prod-verify",
            stderr="W0730 12:00:00.000000   1 warnings.go:70] deprecated flag\n",
        )

    def test_guard_refuses_when_the_context_cannot_be_read(self) -> None:
        with self.assertRaisesRegex(RuntimeError, "could not read the active kubectl context"):
            self.run_guard(context="", exit_code=1)


class StaleEvidenceCleanupExecutionTests(unittest.TestCase):
    def test_stale_secret_store_disclosure_is_removed_before_a_new_run(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "secret-store-substitution.json").write_text("stale disclosure", encoding="utf-8")
            (root / "verification-result.json").write_text("stale result", encoding="utf-8")
            (root / "operator-notes.txt").write_text("not owned by the verifier", encoding="utf-8")
            verifier_mod.clean_owned_evidence(root)
            self.assertFalse((root / "secret-store-substitution.json").exists())
            self.assertFalse((root / "verification-result.json").exists())
            self.assertTrue((root / "operator-notes.txt").exists())


class ProbeTimeoutBudgetTests(unittest.TestCase):
    def test_per_poll_worst_case_stays_inside_the_startup_budget(self) -> None:
        in_container_worst_case = (
            verifier_mod.WGET_TIMEOUT_SECONDS
            + verifier_mod.NC_GRACE_SLEEP_SECONDS
            + verifier_mod.NC_TIMEOUT_SECONDS
        )
        kubectl_worst_case = 3 * verifier_mod.KUBECTL_POLL_REQUEST_TIMEOUT_SECONDS
        runner_capture_worst_case = (
            verifier_mod.PORT_FORWARD_ESTABLISH_SECONDS
            + verifier_mod.CURL_MAX_TIME_SECONDS
            + verifier_mod.PORT_FORWARD_KILL_WAIT_SECONDS
        )
        per_poll = kubectl_worst_case + runner_capture_worst_case
        self.assertLess(per_poll, 60)
        self.assertLessEqual(in_container_worst_case, 12)
        self.assertLessEqual(runner_capture_worst_case, 18)
        self.assertLessEqual(kubectl_worst_case, 36)
        self.assertGreaterEqual(verifier_mod.OUTER_DEADLINE_MINUTES * 60, 4 * per_poll)
        self.assertLessEqual(verifier_mod.OUTER_DEADLINE_MINUTES, 5)


class VerifierInvariantPinTests(unittest.TestCase):
    def test_required_commands_include_curl_and_exclude_pwsh(self) -> None:
        self.assertIn("curl", verifier_mod.REQUIRED_COMMANDS)
        self.assertIn("openssl", verifier_mod.REQUIRED_COMMANDS)
        self.assertNotIn("pwsh", verifier_mod.REQUIRED_COMMANDS)

    def test_port_forward_kill_is_awaited_and_its_outcome_recorded(self) -> None:
        source = VERIFIER_PATH.read_text(encoding="utf-8")
        self.assertIn("forward.wait(timeout=PORT_FORWARD_KILL_WAIT_SECONDS)", source)
        self.assertIn("port-forward kill: process did not exit within 2s", source)


class PodApplicationTokenExecutionTests(unittest.TestCase):
    def read_token(self, *, stdout: str, stderr: str = "", exit_code: int = 0) -> str:
        with tempfile.TemporaryDirectory() as tmp:
            bin_dir = Path(tmp) / "stub-bin"
            bin_dir.mkdir()
            stub = bin_dir / "kubectl"
            stub.write_text(
                "#!/bin/sh\n"
                + (f"printf %s {shlex.quote(stderr)} 1>&2\n" if stderr else "")
                + f"printf %s {shlex.quote(stdout)}\n"
                + f"exit {exit_code}\n",
                encoding="utf-8",
            )
            stub.chmod(0o755)
            with mock.patch.dict(os.environ, {"PATH": f"{bin_dir}{os.pathsep}{os.environ.get('PATH', '')}"}):
                return verifier_mod.get_pod_application_token("pod-under-test", "server", namespace="ns")

    def test_token_is_read_from_the_pod_not_a_hardcoded_literal(self) -> None:
        self.assertEqual("token-actually-in-the-pod", self.read_token(stdout="token-actually-in-the-pod"))

    def test_kubectl_warning_on_stderr_does_not_corrupt_the_token(self) -> None:
        self.assertEqual(
            "real-token-value",
            self.read_token(stdout="real-token-value", stderr="W0730 warning\n"),
        )

    def test_failed_token_read_yields_a_distinguishable_marker(self) -> None:
        self.assertEqual("<unavailable: kubectl exec failed>", self.read_token(stdout="unusable", exit_code=1))

    def test_empty_but_successful_token_read_yields_its_own_marker(self) -> None:
        self.assertEqual(
            "<unavailable: APP_API_TOKEN is unset or empty in the container>",
            self.read_token(stdout="", exit_code=0),
        )


def drive_wait_aggregate_status(polls: list[dict[str, object]], timeout_seconds: int = 60) -> dict[str, object]:
    now = datetime(2026, 7, 31, 12, 0, 0, tzinfo=timezone.utc)
    index = [0]

    def observe(_app, _container, **_kwargs):
        p = polls[min(index[0], len(polls) - 1)]
        ready_ago = p.get("ready_ago")
        return {
            "PodName": f"pod-{p['started_ago']}",
            "ContainerStartedAt": now - timedelta(seconds=float(p["started_ago"])),
            "ReadyAt": None if ready_ago is None else now - timedelta(seconds=float(ready_ago)),
        }

    def health(_pod, _container, **_kwargs):
        p = polls[min(index[0], len(polls) - 1)]
        index[0] += 1
        return {
            "StatusCode": p["code"],
            "Body": json.dumps({"schemaVersion": 1, "status": p["status"]}),
            "Raw": "raw",
            "FallbackSeconds": float(p["fallback"]),
        }

    try:
        verifier_mod.wait_aggregate_status(
            "memories",
            "server",
            "Healthy",
            "test-stage",
            timeout_seconds=timeout_seconds,
            measure_from_container_running=True,
            observe_fn=observe,
            health_fn=health,
            sleep_fn=lambda _s: None,
            now_fn=lambda: now,
        )
        return {"outcome": "passed", "message": "", "polls": index[0]}
    except Exception as exc:
        return {"outcome": "threw", "message": str(exc), "polls": index[0]}


class StartupBudgetExecutionTests(unittest.TestCase):
    def test_kubernetes_recorded_ready_interval_is_not_credited_with_capture_time(self) -> None:
        result = drive_wait_aggregate_status(
            [{"started_ago": 90, "ready_ago": 0, "status": "Healthy", "code": 200, "fallback": 40}]
        )
        self.assertEqual("threw", result["outcome"], result["message"])
        self.assertIn("beyond the 60-second startup limit", str(result["message"]))

    def test_ready_inside_the_budget_still_passes_with_capture_overhead(self) -> None:
        result = drive_wait_aggregate_status(
            [{"started_ago": 90, "ready_ago": 45, "status": "Healthy", "code": 200, "fallback": 30}]
        )
        self.assertEqual("passed", result["outcome"], result["message"])

    def test_a_never_healthy_container_fails_on_the_first_poll_past_the_budget(self) -> None:
        result = drive_wait_aggregate_status(
            [{"started_ago": 65, "ready_ago": None, "status": "Unhealthy", "code": 503, "fallback": 20}]
        )
        self.assertEqual("threw", result["outcome"], result["message"])
        self.assertEqual(1, result["polls"])

    def test_reported_overhead_does_not_survive_a_container_restart(self) -> None:
        result = drive_wait_aggregate_status(
            [
                {"started_ago": 50, "ready_ago": None, "status": "Unhealthy", "code": 503, "fallback": 25},
                {"started_ago": 70, "ready_ago": 0, "status": "Healthy", "code": 200, "fallback": 3},
            ]
        )
        self.assertEqual("threw", result["outcome"], result["message"])
        self.assertIn("accrued 3.0s", str(result["message"]))


class StartupBudgetContractTests(unittest.TestCase):
    def test_a_119_second_start_fails_the_60_second_contract(self) -> None:
        result = drive_wait_aggregate_status(
            [{"started_ago": 119, "ready_ago": None, "status": "Healthy", "code": 200, "fallback": 5000}]
        )
        self.assertEqual("threw", result["outcome"], result["message"])
        self.assertIn("beyond the 60-second startup limit", str(result["message"]))

    def test_accrued_capture_is_reported_but_not_credited(self) -> None:
        result = drive_wait_aggregate_status(
            [{"started_ago": 119, "ready_ago": None, "status": "Healthy", "code": 200, "fallback": 40}]
        )
        self.assertEqual("threw", result["outcome"], result["message"])
        self.assertIn("not credited", str(result["message"]))

    def test_a_fast_start_without_a_recorded_ready_transition_still_passes(self) -> None:
        result = drive_wait_aggregate_status(
            [{"started_ago": 10, "ready_ago": None, "status": "Healthy", "code": 200, "fallback": 3}]
        )
        self.assertEqual("passed", result["outcome"], result["message"])

    def test_a_ready_condition_older_than_the_container_is_not_used(self) -> None:
        result = drive_wait_aggregate_status(
            [{"started_ago": 200, "ready_ago": 250, "status": "Healthy", "code": 200, "fallback": 0}]
        )
        self.assertEqual("threw", result["outcome"], result["message"])
        self.assertIn("beyond the 60-second startup limit", str(result["message"]))

    def test_a_ready_condition_inside_the_current_instance_still_passes(self) -> None:
        result = drive_wait_aggregate_status(
            [{"started_ago": 200, "ready_ago": 160, "status": "Healthy", "code": 200, "fallback": 0}]
        )
        self.assertEqual("passed", result["outcome"], result["message"])


def dapr_component(name: str, type_name: str) -> dict[str, object]:
    return {"metadata": {"name": name}, "spec": {"type": type_name}}


def run_confirm_openbao_secret_stores(
    *,
    components: object,
    context: str = "kind-verify",
    cluster: str = "verify",
) -> dict[str, object]:
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        (root / "components.json").write_text(json.dumps(components), encoding="utf-8")
        disclosure = root / "secret-store-substitution.json"
        bin_dir = root / "stub-bin"
        bin_dir.mkdir()
        stub = bin_dir / "kubectl"
        stub.write_text(
            "#!/bin/sh\n"
            f"COMPONENTS={shlex.quote(str(root / 'components.json'))}\n"
            'case "$1" in\n'
            f"  config) printf %s {shlex.quote(context)}; exit 0;;\n"
            '  get) cat "$COMPONENTS"; exit 0;;\n'
            "esac\n"
            "exit 0\n",
            encoding="utf-8",
        )
        stub.chmod(0o755)
        outcome = "passed"
        message = ""
        with mock.patch.dict(os.environ, {"PATH": f"{bin_dir}{os.pathsep}{os.environ.get('PATH', '')}"}):
            try:
                verifier_mod.confirm_unmodified_openbao_secret_stores("ns", cluster, disclosure)
            except Exception as exc:
                outcome = "threw"
                message = str(exc)
        written = json.loads(disclosure.read_text(encoding="utf-8")) if disclosure.exists() else None
        return {"outcome": outcome, "message": message, "disclosure": written}


class SecretStoreSubstitutionExecutionTests(unittest.TestCase):
    def test_vault_components_are_confirmed_unmodified(self) -> None:
        components = {
            "items": [
                dapr_component("secretstore", "secretstores.hashicorp.vault"),
                dapr_component("access-telemetry-secrets", "secretstores.hashicorp.vault"),
                dapr_component("statestore", "state.redis"),
            ]
        }
        result = run_confirm_openbao_secret_stores(components=components)
        self.assertEqual("passed", result["outcome"], result["message"])
        disclosure = result["disclosure"]
        self.assertIsNotNone(disclosure)
        self.assertFalse(disclosure["substitutionPerformed"])
        self.assertTrue(disclosure["substitutionVerified"])
        self.assertEqual([], list(disclosure["substitutedComponents"]))
        self.assertEqual([], list(disclosure["observedComponents"]))
        self.assertIn("D31", str(disclosure["reason"]))

    def test_kubernetes_fallback_is_rejected(self) -> None:
        components = {
            "items": [
                dapr_component("secretstore", "secretstores.kubernetes"),
                dapr_component("access-telemetry-secrets", "secretstores.hashicorp.vault"),
            ]
        }
        result = run_confirm_openbao_secret_stores(components=components)
        self.assertEqual("threw", result["outcome"])
        self.assertFalse(result["disclosure"]["substitutionVerified"])
        self.assertTrue(any("secretstores.kubernetes" in f for f in result["disclosure"]["verificationFailures"]))

    def test_missing_required_store_is_rejected(self) -> None:
        result = run_confirm_openbao_secret_stores(
            components={"items": [dapr_component("secretstore", "secretstores.hashicorp.vault")]}
        )
        self.assertEqual("threw", result["outcome"])
        self.assertTrue(any("access-telemetry-secrets" in f for f in result["disclosure"]["verificationFailures"]))

    def test_a_payload_without_items_is_rejected(self) -> None:
        result = run_confirm_openbao_secret_stores(components={"kind": "Status"})
        self.assertEqual("threw", result["outcome"])
        self.assertIn("no 'items' property", str(result["message"]))

    def test_zero_components_is_rejected(self) -> None:
        result = run_confirm_openbao_secret_stores(components={"items": []})
        self.assertEqual("threw", result["outcome"])
        self.assertIn("zero Dapr Components", str(result["message"]))

    def test_wrong_and_case_mismatched_context_is_refused(self) -> None:
        components = {
            "items": [
                dapr_component("secretstore", "secretstores.hashicorp.vault"),
                dapr_component("access-telemetry-secrets", "secretstores.hashicorp.vault"),
            ]
        }
        for ctx in ("jpiquot@local", "KIND-verify"):
            with self.subTest(context=ctx):
                result = run_confirm_openbao_secret_stores(components=components, context=ctx)
                self.assertEqual("threw", result["outcome"])
                self.assertIn("Refusing to confirm production secret stores", str(result["message"]))


class SubstitutionDisclosureRoundTripTests(unittest.TestCase):
    def test_a_real_succeeded_disclosure_validates(self) -> None:
        produced = run_confirm_openbao_secret_stores(
            components={
                "items": [
                    dapr_component("secretstore", "secretstores.hashicorp.vault"),
                    dapr_component("access-telemetry-secrets", "secretstores.hashicorp.vault"),
                ]
            }
        )
        self.assertEqual("passed", produced["outcome"], produced["message"])
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            write_complete_evidence(root)
            (root / "secret-store-substitution.json").write_text(json.dumps(produced["disclosure"]), encoding="utf-8")
            result = run_validator(root)
            self.assertEqual(0, result.returncode, combined_output(result))
            self.assertIn("substitutionPerformed=false", combined_output(result))

    def test_a_real_failed_disclosure_validates_on_a_failed_packet(self) -> None:
        produced = run_confirm_openbao_secret_stores(
            components={
                "items": [
                    dapr_component("secretstore", "secretstores.kubernetes"),
                    dapr_component("access-telemetry-secrets", "secretstores.hashicorp.vault"),
                ]
            }
        )
        self.assertEqual("threw", produced["outcome"])
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            write_complete_evidence(root, status="failed")
            (root / "secret-store-substitution.json").write_text(json.dumps(produced["disclosure"]), encoding="utf-8")
            result = run_validator(root)
            self.assertEqual(0, result.returncode, combined_output(result))


class SubstitutionDisclosureShapeTests(unittest.TestCase):
    def validate_with(self, disclosure: dict[str, object], *, status: str = "succeeded") -> subprocess.CompletedProcess[str]:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            write_complete_evidence(root, status=status)
            (root / "secret-store-substitution.json").write_text(json.dumps(disclosure), encoding="utf-8")
            return run_validator(root)

    @staticmethod
    def baseline() -> dict[str, object]:
        return {
            "schemaVersion": 2,
            "substitutionPerformed": False,
            "reason": "Disposable TLS OpenBao was staged; production hashicorp.vault stores ran unmodified",
            "substitutedComponents": [],
            "observedComponents": [],
            "originalType": "secretstores.hashicorp.vault",
            "substitutedType": "secretstores.kubernetes",
            "observedPostPatchTypes": [],
            "substitutionVerified": True,
            "verificationFailures": [],
            "residualVaultComponents": [],
            "verifiedVaultComponents": [
                {"name": "secretstore", "observedType": "secretstores.hashicorp.vault"},
                {"name": "access-telemetry-secrets", "observedType": "secretstores.hashicorp.vault"},
            ],
        }

    @staticmethod
    def substituted_baseline() -> dict[str, object]:
        return {
            "schemaVersion": 2,
            "substitutionPerformed": True,
            "reason": "redacted verification-scoped substitution disclosure",
            "substitutedComponents": ["secretstore", "access-telemetry-secrets"],
            "observedComponents": [
                {"name": "secretstore", "observedType": "secretstores.kubernetes"},
                {"name": "access-telemetry-secrets", "observedType": "secretstores.kubernetes"},
            ],
            "originalType": "secretstores.hashicorp.vault",
            "substitutedType": "secretstores.kubernetes",
            "observedPostPatchTypes": ["secretstores.kubernetes"],
            "substitutionVerified": True,
            "verificationFailures": [],
            "residualVaultComponents": [],
        }

    def test_baseline_and_shape_rejections(self) -> None:
        self.assertEqual(0, self.validate_with(self.baseline()).returncode)
        self.assertIn("must not substitute", combined_output(self.validate_with(self.substituted_baseline())))

        d = self.baseline()
        d["schemaVersion"] = 1
        self.assertIn("schemaVersion", combined_output(self.validate_with(d)))

        d = self.baseline()
        d["substitutionPerformed"] = "false"
        self.assertIn("boolean", combined_output(self.validate_with(d)))

        d = self.substituted_baseline()
        d["substitutedComponents"] = ["secretstore", "secretstore", "access-telemetry-secrets"]
        self.assertIn("more than once", combined_output(self.validate_with(d, status="failed")))

        d = self.substituted_baseline()
        d["observedPostPatchTypes"] = ["secretstores.hashicorp.vault"]
        self.assertIn("observedPostPatchTypes", combined_output(self.validate_with(d, status="failed")))

        d = self.baseline()
        d["substitutionVerified"] = False
        self.assertIn("substitutionVerified=true", combined_output(self.validate_with(d)))

        d = self.baseline()
        d["residualVaultComponents"] = ["late-arriving-store"]
        self.assertIn("unexpected residual vault-typed components", combined_output(self.validate_with(d)))

        d = self.baseline()
        d["verificationFailures"] = ["missing"]
        self.assertIn("records verification failures", combined_output(self.validate_with(d)))

        d = self.baseline()
        d["substitutionVerified"] = "definitely-not-a-boolean"
        self.assertIn("must state substitutionVerified as a boolean", combined_output(self.validate_with(d, status="failed")))

        d = self.baseline()
        d["substitutionVerified"] = True
        d["residualVaultComponents"] = ["secretstore"]
        self.assertIn("claims substitutionVerified=true", combined_output(self.validate_with(d, status="failed")))

        d = self.substituted_baseline()
        d["substitutionVerified"] = False
        d["verificationFailures"] = ["component 'secretstore' observed post-patch type 'secretstores.hashicorp.vault'"]
        d["residualVaultComponents"] = ["secretstore"]
        d["observedComponents"] = [
            {"name": "secretstore", "observedType": "secretstores.hashicorp.vault"},
            {"name": "access-telemetry-secrets", "observedType": "secretstores.kubernetes"},
        ]
        d["observedPostPatchTypes"] = ["secretstores.hashicorp.vault", "secretstores.kubernetes"]
        self.assertEqual(0, self.validate_with(d, status="failed").returncode)


class PortForwardCaptureExecutionTests(unittest.TestCase):
    def drive(self, *, kill_exits: bool = True, token_exec_fails: bool = True) -> str:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            bin_dir = root / "stub-bin"
            bin_dir.mkdir()

            kubectl = bin_dir / "kubectl"
            kubectl.write_text(
                "#!/bin/sh\n"
                'for a in "$@"; do\n'
                '  if [ "$a" = "exec" ]; then\n'
                f"    {'exit 1' if token_exec_fails else 'printf %s stub-token; exit 0'}\n"
                "  fi\n"
                "done\n"
                "exit 0\n",
                encoding="utf-8",
            )
            kubectl.chmod(0o755)

            curl = bin_dir / "curl"
            curl.write_text(
                "#!/bin/sh\n"
                "printf 'HTTP/1.1 503 Service Unavailable\\n'\n"
                "printf 'Content-Type: application/json\\n\\n'\n"
                'printf \'{"schemaVersion":1,"status":"Unhealthy"}\\n\'\n'
                "exit 0\n",
                encoding="utf-8",
            )
            curl.chmod(0o755)

            sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
            sock.bind(("127.0.0.1", 0))
            sock.listen(1)
            port = sock.getsockname()[1]

            real_popen = subprocess.Popen

            class FakePopen:
                def __init__(self, _args, stdout=None, stderr=None):
                    self._exited = False
                    stdout.write(f"Forwarding from 127.0.0.1:{port} -> 8080\n".encode("utf-8"))
                    stdout.flush()
                    stderr.write(b"STUB-FORWARD-STDERR\n")
                    stderr.flush()

                def poll(self):
                    return 0 if self._exited else None

                def kill(self):
                    if kill_exits:
                        self._exited = True

                def wait(self, timeout=None):
                    if not kill_exits:
                        raise subprocess.TimeoutExpired(["kubectl"], timeout or 2)
                    self._exited = True
                    return 0

            def dispatch_popen(args, *pargs, **kwargs):
                if isinstance(args, (list, tuple)) and len(args) >= 2 and args[1] == "port-forward":
                    return FakePopen(args, stdout=kwargs.get("stdout"), stderr=kwargs.get("stderr"))
                return real_popen(args, *pargs, **kwargs)

            try:
                with (
                    mock.patch.dict(os.environ, {"PATH": f"{bin_dir}{os.pathsep}{os.environ.get('PATH', '')}"}),
                    mock.patch.object(process_mod.subprocess, "Popen", dispatch_popen),
                ):
                    return verifier_mod.get_health_response_via_port_forward("pod-1", "server", namespace="ns")
            finally:
                sock.close()

    def test_established_branch_and_diagnostics(self) -> None:
        transcript = self.drive()
        self.assertIn('"status":"Unhealthy"', transcript)
        self.assertIn("503", transcript)
        self.assertIn("port-forward end (curl exit 0)", transcript)
        self.assertNotIn("not established", transcript)
        self.assertIn("port-forward stderr: STUB-FORWARD-STDERR", transcript)
        self.assertIn("port-forward stdout: Forwarding from 127.0.0.1:", transcript)
        self.assertNotIn("did not exit within 2s", transcript)
        self.assertIn("app token unavailable: <unavailable: kubectl exec failed>", transcript)

    def test_leaked_port_forward_and_available_token(self) -> None:
        leaked = self.drive(kill_exits=False)
        self.assertIn("port-forward kill: process did not exit within 2s", leaked)
        with_token = self.drive(token_exec_fails=False)
        self.assertNotIn("app token unavailable", with_token)


class CapturedProcessTextExecutionTests(unittest.TestCase):
    def test_missing_present_and_unreadable_file(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            missing = Path(tmp) / "missing.err"
            self.assertEqual("", verifier_mod.get_captured_process_text(missing))

            present = Path(tmp) / "present.err"
            present.write_text("  bind failed \n", encoding="utf-8")
            self.assertEqual("bind failed", verifier_mod.get_captured_process_text(present))

            with mock.patch.object(Path, "read_text", side_effect=OSError("file in use")):
                self.assertIn("<unreadable:", verifier_mod.get_captured_process_text(present))


if __name__ == "__main__":
    unittest.main()
