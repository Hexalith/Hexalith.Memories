#!/usr/bin/env python3
"""Disposable kind + Dapr + TLS OpenBao production deployment verifier."""

from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
import uuid
import hashlib
from datetime import datetime, timedelta, timezone
from pathlib import Path
from typing import Any

from production_deployment_health import get_health_json_body, get_health_status_code
from production_deployment_openbao import (
    OPENBAO_NAMESPACE,
    OPENBAO_PINNED_IMAGE,
    assert_disposable_cluster_context,
    clear_openbao_redaction_secrets,
    invoke_disposable_openbao_bootstrap,
    protect_evidence_text,
    register_openbao_redaction_secret,
    remove_disposable_openbao,
)
from render_production_deployment import render_production_deployment


REPO_ROOT = Path(__file__).resolve().parent.parent
NAMESPACE = "hexalith-memories"
REQUIRED_COMMANDS = ("docker", "kind", "kubectl", "dapr", "curl", "openssl")

OWNED_EVIDENCE_NAMES = frozenset(
    {
        "verification-result.json",
        "secret-store-substitution.json",
        "openbao-bootstrap.json",
        "openbao-llm-access.json",
        "openbao-pods.txt",
        "openbao-events.txt",
        "openbao-server.log",
        "last-stage.txt",
        "pods.txt",
        "events.txt",
        "describe-pods.txt",
        "describe-workloads.txt",
        "pods.json",
        "logs-enumeration-error.txt",
    }
)

# Per-poll timeout bounds (must remain < 60s startup budget: 3*12s kubectl + 10s establish + 6s curl + 2s kill = 54s).
WGET_TIMEOUT_SECONDS = 6
NC_GRACE_SLEEP_SECONDS = 2
NC_TIMEOUT_SECONDS = 4
CURL_MAX_TIME_SECONDS = 6
PORT_FORWARD_ESTABLISH_SECONDS = 10
PORT_FORWARD_KILL_WAIT_SECONDS = 2
KUBECTL_POLL_REQUEST_TIMEOUT_SECONDS = 12
OUTER_DEADLINE_MINUTES = 4

_PORT_FORWARD_RE = re.compile(r"Forwarding from (?:127\.0\.0\.1|\[::1\]):(?P<port>\d+) -> 8080")
_LOADED_IMAGE_RE = re.compile(r"Loaded image(?: ID)?:\s*(?P<ref>\S+)")
_SAFE_NAME_RE = re.compile(r"[^0-9A-Za-z_.-]")

# In-container BusyBox probe command (LF-only).
IN_CONTAINER_HEALTH_PROBE = (
    "set +e\n"
    f'wgetOutput="$(wget -S -O- -T {WGET_TIMEOUT_SECONDS} --header="dapr-api-token: ${{APP_API_TOKEN}}" http://127.0.0.1:8080/ready 2>&1)"\n'
    "wgetExit=$?\n"
    "printf '%s\\n' \"$wgetOutput\"\n"
    'if [ "$wgetExit" -ne 0 ]; then\n'
    "    printf 'nc-fallback begin (wget exit %s)\\n' \"$wgetExit\"\n"
    f'    {{ printf "GET /ready HTTP/1.1\\r\\nHost: localhost\\r\\nConnection: close\\r\\ndapr-api-token: %s\\r\\n\\r\\n" "$APP_API_TOKEN"; sleep {NC_GRACE_SLEEP_SECONDS}; }} | nc -w {NC_TIMEOUT_SECONDS} 127.0.0.1 8080 2>&1\n'
    "    printf '\\nnc-fallback end (nc exit %s)\\n' \"$?\"\n"
    "fi\n"
)

# In-pod POSIX /bin/sh probe piped over stdin to `kubectl exec -i ... -- /bin/sh -s -- <app> <check> [ver]`.
# Runs exclusively inside Alpine/BusyBox containers; never executed on the host.
IN_POD_DAPR_SECRET_SCOPE_PROBE = (
    (REPO_ROOT / "deploy" / "dapr" / "in-pod-secret-scope-probe.txt")
    .read_text(encoding="utf-8")
    .replace("\r\n", "\n")
    .replace("\r", "")
)


def _parse_iso_utc(raw: str | None) -> datetime | None:
    if not raw or not isinstance(raw, str):
        return None
    normalized = raw[:-1] + "+00:00" if raw.endswith("Z") else raw
    parsed = datetime.fromisoformat(normalized)
    if parsed.tzinfo is None:
        return parsed.replace(tzinfo=timezone.utc)
    return parsed.astimezone(timezone.utc)


def _format_iso_utc(dt: datetime) -> str:
    return dt.astimezone(timezone.utc).isoformat().replace("+00:00", "Z")


def clean_owned_evidence(evidence_path: Path) -> None:
    evidence_path.mkdir(parents=True, exist_ok=True)
    for item in evidence_path.iterdir():
        if not item.is_file():
            continue
        name = item.name
        if (
            name in OWNED_EVIDENCE_NAMES
            or name.endswith("-current.log")
            or name.endswith("-previous.log")
            or (name.startswith("health-") and name.endswith(".json"))
        ):
            item.unlink(missing_ok=True)


def get_captured_process_text(path: Path | str) -> str:
    target = Path(path)
    if not target.is_file():
        return ""
    try:
        captured = target.read_text(encoding="utf-8", errors="replace")
    except OSError as exc:
        return f"<unreadable: {exc}>"
    return captured.strip()


def get_pod_application_token(pod: str, container: str, *, namespace: str = NAMESPACE) -> str:
    completed = subprocess.run(
        [
            "kubectl",
            f"--request-timeout={KUBECTL_POLL_REQUEST_TIMEOUT_SECONDS}s",
            "exec",
            "-n",
            namespace,
            pod,
            "-c",
            container,
            "--",
            "/bin/sh",
            "-c",
            'printf %s "${APP_API_TOKEN}"',
        ],
        text=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.DEVNULL,
        check=False,
    )
    if completed.returncode != 0:
        return "<unavailable: kubectl exec failed>"
    if not completed.stdout:
        return "<unavailable: APP_API_TOKEN is unset or empty in the container>"
    return completed.stdout


def get_health_response_via_port_forward(
    pod: str,
    container: str,
    *,
    namespace: str = NAMESPACE,
) -> str:
    local_port = 0
    forward: subprocess.Popen[bytes] | None = None
    stem = f"pf-{uuid.uuid4().hex}"
    stdout_path = Path(tempfile.gettempdir()) / f"{stem}.out"
    stderr_path = Path(tempfile.gettempdir()) / f"{stem}.err"
    transcript: list[str] = [f"port-forward begin (pod {pod}, kubectl-assigned local port)"]
    out_file = None
    err_file = None

    try:
        out_file = stdout_path.open("wb")
        err_file = stderr_path.open("wb")
        forward = subprocess.Popen(
            ["kubectl", "port-forward", "-n", namespace, f"pod/{pod}", ":8080"],
            stdout=out_file,
            stderr=err_file,
        )

        established = False
        deadline = time.monotonic() + PORT_FORWARD_ESTABLISH_SECONDS
        while time.monotonic() < deadline and forward.poll() is None:
            forward_output = get_captured_process_text(stdout_path)
            match = _PORT_FORWARD_RE.search(forward_output)
            if match is not None:
                local_port = int(match.group("port"))
                established = True
                break
            time.sleep(0.1)

        if established:
            token = get_pod_application_token(pod, container, namespace=namespace)
            if token.startswith("<unavailable:"):
                transcript.append(f"app token unavailable: {token}")
            curl_proc = subprocess.run(
                [
                    "curl",
                    "-sS",
                    "-D",
                    "-",
                    "--max-time",
                    str(CURL_MAX_TIME_SECONDS),
                    "-H",
                    f"dapr-api-token: {token}",
                    f"http://127.0.0.1:{local_port}/ready",
                ],
                text=True,
                stdout=subprocess.PIPE,
                stderr=subprocess.STDOUT,
                check=False,
            )
            for line in curl_proc.stdout.splitlines():
                transcript.append(line)
            transcript.append(f"port-forward end (curl exit {curl_proc.returncode})")
        else:
            transcript.append(f"port-forward end (not established; forward exited={forward.poll() is not None})")

        forward_output = get_captured_process_text(stdout_path)
        if forward_output:
            transcript.append(f"port-forward stdout: {forward_output}")
        forward_error = get_captured_process_text(stderr_path)
        if forward_error:
            transcript.append(f"port-forward stderr: {forward_error}")
    finally:
        if forward is not None and forward.poll() is None:
            try:
                forward.kill()
            except OSError:
                pass
            try:
                forward.wait(timeout=PORT_FORWARD_KILL_WAIT_SECONDS)
            except subprocess.TimeoutExpired:
                transcript.append("port-forward kill: process did not exit within 2s; its port may still be held")
        if out_file is not None:
            try:
                out_file.close()
            except OSError:
                pass
        if err_file is not None:
            try:
                err_file.close()
            except OSError:
                pass
        for path in (stdout_path, stderr_path):
            try:
                path.unlink(missing_ok=True)
            except OSError:
                pass
            if path.exists():
                transcript.append(f"capture file not removed: {path}")

    return "\n".join(transcript)


def get_health_response(
    pod: str,
    container: str,
    *,
    namespace: str = NAMESPACE,
    port_forward_fn=None,
) -> dict[str, Any]:
    completed = subprocess.run(
        [
            "kubectl",
            f"--request-timeout={KUBECTL_POLL_REQUEST_TIMEOUT_SECONDS}s",
            "exec",
            "-n",
            namespace,
            pod,
            "-c",
            container,
            "--",
            "/bin/sh",
            "-ec",
            IN_CONTAINER_HEALTH_PROBE,
        ],
        text=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        check=False,
    )
    text = completed.stdout
    status_code = get_health_status_code(text)
    body = get_health_json_body(text)

    aggregate = None
    try:
        aggregate = json.loads(body)
    except ValueError:
        aggregate = None

    fallback_seconds = 0.0
    if not isinstance(aggregate, dict) or aggregate.get("status") is None:
        started = time.monotonic()
        pf = get_health_response_via_port_forward if port_forward_fn is None else port_forward_fn
        fallback_text = pf(pod, container, namespace=namespace)
        fallback_seconds = time.monotonic() - started
        in_container_text = text
        text = text + "\nport-forward fallback:\n" + fallback_text

        fallback_status_code = get_health_status_code(fallback_text)
        fallback_status_accepted = fallback_status_code in (200, 503)
        fallback_body = get_health_json_body(fallback_text)
        if fallback_status_accepted and fallback_body != fallback_text:
            body = fallback_body
        else:
            body = get_health_json_body(in_container_text)
        if fallback_status_accepted:
            status_code = fallback_status_code

    return {
        "StatusCode": status_code,
        "Body": body,
        "Raw": text,
        "FallbackSeconds": fallback_seconds,
    }


def confirm_unmodified_openbao_secret_stores(
    namespace: str,
    cluster_name: str,
    disclosure_path: Path | str,
) -> None:
    assert_disposable_cluster_context(cluster_name, refusal_prefix="Refusing to confirm production secret stores")

    completed = subprocess.run(
        ["kubectl", "get", "components.dapr.io", "-n", namespace, "-o", "json"],
        text=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        check=False,
    )
    if completed.returncode != 0:
        raise RuntimeError(
            f"Could not enumerate Dapr Components while confirming the OpenBao secret stores: {completed.stdout}"
        )
    try:
        component_list = json.loads(completed.stdout)
    except ValueError as exc:
        raise RuntimeError(
            f"Could not enumerate Dapr Components while confirming the OpenBao secret stores: {exc}"
        ) from exc

    if not isinstance(component_list, dict) or "items" not in component_list:
        raise RuntimeError(
            "Could not enumerate Dapr Components while confirming the OpenBao secret stores: "
            "kubectl exited 0 but its JSON payload carried no 'items' property."
        )
    component_items = [item for item in (component_list.get("items") or []) if item is not None]
    if not component_items:
        raise RuntimeError(
            "Could not enumerate Dapr Components while confirming the OpenBao secret stores: "
            f"namespace '{namespace}' reports zero Dapr Components after the verbatim apply."
        )

    required_stores = ("secretstore", "access-telemetry-secrets")
    verification_failures: list[str] = []
    observed_components: list[dict[str, str]] = []
    observed_by_name: dict[str, str] = {}
    for item in component_items:
        meta = item.get("metadata") or {}
        spec = item.get("spec") or {}
        observed_by_name[str(meta.get("name", ""))] = str(spec.get("type", ""))

    for component in required_stores:
        if component not in observed_by_name:
            verification_failures.append(f"required vault-typed component '{component}' is absent")
            observed_components.append({"name": component, "observedType": "<absent>"})
            continue
        observed_type = observed_by_name[component]
        observed_components.append({"name": component, "observedType": observed_type})
        if observed_type != "secretstores.hashicorp.vault":
            verification_failures.append(
                f"component '{component}' observed type '{observed_type}' instead of secretstores.hashicorp.vault"
            )
        if observed_type == "secretstores.kubernetes":
            verification_failures.append(
                f"component '{component}' fell back to secretstores.kubernetes; "
                "the disposable verifier must exercise the production OpenBao path"
            )

    kubernetes_fallbacks = sorted(
        str((item.get("metadata") or {}).get("name", ""))
        for item in component_items
        if str((item.get("metadata") or {}).get("name", "")) in required_stores
        and str((item.get("spec") or {}).get("type", "")) == "secretstores.kubernetes"
    )

    reason = (
        f"Disposable TLS OpenBao was staged before application scale-up, so the {len(required_stores)} "
        f"production hashicorp.vault secret store(s) - {', '.join(required_stores)} - ran unmodified. "
        "Kubernetes secret-store substitution is rejected because it bypasses architecture decision D31 "
        "and would not validate the shipped production topology."
    )

    payload = {
        "schemaVersion": 2,
        "substitutionPerformed": False,
        "reason": reason,
        "substitutedComponents": [],
        "observedComponents": [],
        "originalType": "secretstores.hashicorp.vault",
        "substitutedType": "secretstores.kubernetes",
        "observedPostPatchTypes": [],
        "substitutionVerified": len(verification_failures) == 0,
        "verificationFailures": verification_failures,
        "residualVaultComponents": [],
        "verifiedVaultComponents": observed_components,
        "kubernetesFallbackComponents": kubernetes_fallbacks,
    }
    Path(disclosure_path).write_text(json.dumps(payload, indent=2), encoding="utf-8")

    if verification_failures:
        raise RuntimeError(
            "Production OpenBao secret stores could not be confirmed unmodified; "
            f"secret-store-substitution.json records this failure. {'; '.join(verification_failures)}."
        )

    print(
        f"Confirmed production secret stores {', '.join(required_stores)} remain "
        "secretstores.hashicorp.vault (substitutionPerformed=false)."
    )


def get_running_container_observation(
    app_name: str,
    container: str,
    *,
    required_annotation_name: str = "",
    required_annotation_value: str = "",
    namespace: str = NAMESPACE,
) -> dict[str, Any] | None:
    completed = subprocess.run(
        [
            "kubectl",
            f"--request-timeout={KUBECTL_POLL_REQUEST_TIMEOUT_SECONDS}s",
            "get",
            "pods",
            "-n",
            namespace,
            "-l",
            f"app.kubernetes.io/name={app_name}",
            "-o",
            "json",
        ],
        text=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.DEVNULL,
        check=False,
    )
    if completed.returncode != 0 or not completed.stdout.strip():
        return None
    try:
        items = json.loads(completed.stdout).get("items") or []
    except (ValueError, AttributeError):
        return None

    candidates: list[dict[str, Any]] = []
    for pod in items:
        meta = pod.get("metadata") or {}
        status = pod.get("status") or {}
        if meta.get("deletionTimestamp") is not None:
            continue
        if status.get("phase") != "Running":
            continue
        if required_annotation_name:
            annotations = meta.get("annotations") or {}
            if str(annotations.get(required_annotation_name, "")) != required_annotation_value:
                continue
        c_statuses = status.get("containerStatuses") or []
        matching_c = [
            cs
            for cs in c_statuses
            if cs.get("name") == container and (cs.get("state") or {}).get("running") is not None
        ]
        if len(matching_c) == 1:
            candidates.append(pod)

    if not candidates:
        return None

    candidates.sort(
        key=lambda p: _parse_iso_utc((p.get("metadata") or {}).get("creationTimestamp"))
        or datetime.min.replace(tzinfo=timezone.utc),
        reverse=True,
    )
    chosen = candidates[0]
    chosen_status = chosen.get("status") or {}
    c_status = next(
        cs
        for cs in (chosen_status.get("containerStatuses") or [])
        if cs.get("name") == container and (cs.get("state") or {}).get("running") is not None
    )
    started_at = _parse_iso_utc(((c_status.get("state") or {}).get("running") or {}).get("startedAt"))
    ready_conditions = [
        cond
        for cond in (chosen_status.get("conditions") or [])
        if cond.get("type") == "Ready" and cond.get("status") == "True"
    ]
    ready_at = _parse_iso_utc(ready_conditions[0].get("lastTransitionTime")) if ready_conditions else None

    return {
        "PodName": str((chosen.get("metadata") or {}).get("name", "")),
        "ContainerStartedAt": started_at,
        "ReadyAt": ready_at,
    }


def wait_aggregate_status(
    app_name: str,
    container: str,
    expected_status: str,
    stage: str,
    *,
    timeout_seconds: int = 60,
    measure_from_container_running: bool = False,
    required_pod_annotation_name: str = "",
    required_pod_annotation_value: str = "",
    namespace: str = NAMESPACE,
    set_stage_fn=None,
    save_evidence_fn=None,
    observe_fn=None,
    health_fn=None,
    sleep_fn=time.sleep,
    now_fn=None,
) -> str:
    if set_stage_fn is not None:
        set_stage_fn(stage)
    clock = (lambda: datetime.now(timezone.utc)) if now_fn is None else now_fn
    observe = get_running_container_observation if observe_fn is None else observe_fn
    probe = get_health_response if health_fn is None else health_fn

    deadline = clock() + timedelta(minutes=OUTER_DEADLINE_MINUTES)
    running_at: datetime | None = None
    ready_at: datetime | None = None
    running_container_instance = ""
    last_body = ""
    last_status_code: int | None = None
    probe_overhead_seconds = 0.0
    expected_http_status = 503 if expected_status == "Unhealthy" else 200

    while clock() < deadline:
        observation = observe(
            app_name,
            container,
            required_annotation_name=required_pod_annotation_name,
            required_annotation_value=required_pod_annotation_value,
            namespace=namespace,
        )
        if observation is not None:
            pod = str(observation["PodName"])
            container_started_at = observation.get("ContainerStartedAt")
            ready_at = observation.get("ReadyAt")
            container_instance = (
                pod if container_started_at is None else f"{pod}|{_format_iso_utc(container_started_at)}"
            )
            if running_at is None or container_instance != running_container_instance:
                running_at = clock() if container_started_at is None else container_started_at
                running_container_instance = container_instance
                probe_overhead_seconds = 0.0

            response = probe(pod, container, namespace=namespace)
            last_body = str(response["Body"])
            last_status_code = response["StatusCode"]
            probe_overhead_seconds += float(response.get("FallbackSeconds", 0.0))
            if save_evidence_fn is not None:
                save_evidence_fn(stage, last_status_code, last_body, str(response["Raw"]))

            health = None
            try:
                health = json.loads(last_body)
            except ValueError:
                health = None

            if (
                isinstance(health, dict)
                and health.get("status") == expected_status
                and last_status_code == expected_http_status
            ):
                ready_at_usable = ready_at is not None and ready_at >= running_at
                healthy_at = ready_at if ready_at_usable else clock()
                startup_elapsed = (healthy_at - running_at).total_seconds()
                if measure_from_container_running and startup_elapsed > timeout_seconds:
                    raise RuntimeError(
                        f"[{stage}] {app_name} reached {expected_status} {startup_elapsed:.1f}s after container "
                        f"{container} started, beyond the {timeout_seconds}-second startup limit. "
                        f"Runner-side port-forward capture accrued {probe_overhead_seconds:.1f}s during this stage "
                        "and is not credited against the limit."
                    )
                return last_body

            failure_elapsed = (clock() - running_at).total_seconds()
            if measure_from_container_running and failure_elapsed > timeout_seconds:
                raise RuntimeError(
                    f"[{stage}] {app_name} did not report HTTP {expected_http_status} aggregate {expected_status} "
                    f"within {timeout_seconds} seconds after container {container} started. "
                    f"Runner-side port-forward capture accrued {probe_overhead_seconds:.1f}s during this stage "
                    f"and is not credited against the limit. Last HTTP status: {last_status_code}. "
                    f"Last response: {last_body}"
                )

        sleep_fn(2)

    raise RuntimeError(
        f"[{stage}] {app_name} did not report HTTP {expected_http_status} aggregate {expected_status}. "
        f"Last HTTP status: {last_status_code}. Last response: {last_body}"
    )


def write_verification_result(
    evidence_path: Path,
    *,
    status: str,
    stage: str,
    error_message: str | None,
) -> None:
    result = {
        "schemaVersion": 1,
        "status": status,
        "stage": stage,
        "capturedAt": _format_iso_utc(datetime.now(timezone.utc)),
        "error": protect_evidence_text(error_message) if error_message else None,
    }
    (evidence_path / "verification-result.json").write_text(json.dumps(result, indent=2), encoding="utf-8")


class ProductionDeploymentVerifier:
    def __init__(
        self,
        *,
        server_archive: str,
        mcp_archive: str,
        access_telemetry_archive: str,
        access_telemetry_clock_archive: str,
        version: str,
        cluster_name: str = "hexalith-memories-verification",
        dapr_runtime_version: str = "1.18.2",
        kind_node_image: str = "kindest/node:v1.35.0",
        evidence_directory: str = "artifacts/production-deployment-verification",
        keep_cluster: bool = False,
        repo_root: Path = REPO_ROOT,
    ) -> None:
        self.server_archive = server_archive
        self.mcp_archive = mcp_archive
        self.access_telemetry_archive = access_telemetry_archive
        self.access_telemetry_clock_archive = access_telemetry_clock_archive
        self.version = version
        self.cluster_name = cluster_name
        self.dapr_runtime_version = dapr_runtime_version
        self.kind_node_image = kind_node_image
        self.keep_cluster = keep_cluster
        self.repo_root = repo_root

        self.server_image = f"registry.hexalith.com/memories:{version}"
        self.mcp_image = f"registry.hexalith.com/memories-mcp:{version}"
        self.access_telemetry_image = f"registry.hexalith.com/memories-access-telemetry:{version}"
        self.access_telemetry_clock_image = f"registry.hexalith.com/memories-access-telemetry-clock:{version}"

        self.manifest_path = Path(tempfile.gettempdir()) / f"hexalith-memories-production-{version}.yaml"
        self.kubeconfig_path = Path(tempfile.gettempdir()) / f"hexalith-memories-kubeconfig-{uuid.uuid4().hex}"
        self.original_kubeconfig = os.environ.get("KUBECONFIG")
        self.cluster_created = False
        self.openbao_ownership: dict[str, Any] = {
            "NamespaceCreated": False,
            "BootstrapSecrets": [],
        }
        self.health_evidence_attempts: dict[str, int] = {}
        self.dapr_token_fault_injected = False
        self.original_memories_deployment_state: dict[str, Any] | None = None
        self.memories_deployment_state_changed = False
        self.verification_stage = "preflight"

        ev = Path(evidence_directory)
        self.evidence_path = ev if ev.is_absolute() else (repo_root / ev)

    def _run_kubectl(self, args: list[str], *, input_text: str | None = None) -> str:
        completed = subprocess.run(
            ["kubectl", *args],
            input=input_text,
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            check=False,
        )
        if completed.returncode != 0:
            raise RuntimeError(
                f"kubectl {' '.join(args)} failed with exit code {completed.returncode}\n{completed.stdout}"
            )
        return completed.stdout

    def _run_docker(self, args: list[str]) -> str:
        completed = subprocess.run(
            ["docker", *args],
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            check=False,
        )
        if completed.returncode != 0:
            raise RuntimeError(
                f"docker {' '.join(args)} failed with exit code {completed.returncode}\n{completed.stdout}"
            )
        return completed.stdout

    def _run_kind(self, args: list[str], *, stream: bool = False) -> str:
        if stream:
            completed = subprocess.run(["kind", *args], check=False)
            if completed.returncode != 0:
                raise RuntimeError(f"kind {' '.join(args)} failed with exit code {completed.returncode}")
            return ""
        completed = subprocess.run(
            ["kind", *args],
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            check=False,
        )
        if completed.returncode != 0:
            raise RuntimeError(
                f"kind {' '.join(args)} failed with exit code {completed.returncode}\n{completed.stdout}"
            )
        return completed.stdout

    def _run_dapr(self, args: list[str]) -> None:
        completed = subprocess.run(["dapr", *args], check=False)
        if completed.returncode != 0:
            raise RuntimeError(f"dapr {' '.join(args)} failed with exit code {completed.returncode}")

    def set_stage(self, stage: str) -> None:
        self.verification_stage = stage
        (self.evidence_path / "last-stage.txt").write_text(stage + "\n", encoding="utf-8")
        print(f"[{stage}]", flush=True)

    def save_health_response_evidence(
        self,
        stage: str,
        status_code: int | None,
        body: str,
        transcript: str = "",
    ) -> None:
        safe_stage = _SAFE_NAME_RE.sub("_", stage)
        if safe_stage != stage:
            stage_hash = hashlib.sha256(stage.encode("utf-8")).hexdigest()[:8]
            safe_stage = f"{safe_stage}.{stage_hash}"
        attempt_num = self.health_evidence_attempts.get(safe_stage, 0) + 1
        self.health_evidence_attempts[safe_stage] = attempt_num
        evidence = {
            "schemaVersion": 1,
            "stage": stage,
            "attempt": attempt_num,
            "statusCode": status_code,
            "body": protect_evidence_text(body),
            "transcript": protect_evidence_text(transcript),
        }
        (self.evidence_path / f"health-{safe_stage}-{attempt_num:03d}.json").write_text(
            json.dumps(evidence, indent=2),
            encoding="utf-8",
        )

    def save_kubectl_evidence(self, name: str, args: list[str]) -> None:
        completed = subprocess.run(
            ["kubectl", "--request-timeout=15s", *args],
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            check=False,
        )
        (self.evidence_path / name).write_text(protect_evidence_text(completed.stdout), encoding="utf-8")

    def write_cluster_diagnostics(self) -> None:
        if not self.cluster_created:
            return
        if self.openbao_ownership["NamespaceCreated"]:
            self.save_kubectl_evidence("openbao-pods.txt", ["get", "pods", "-n", OPENBAO_NAMESPACE, "-o", "wide"])
            self.save_kubectl_evidence(
                "openbao-events.txt",
                ["get", "events", "-n", OPENBAO_NAMESPACE, "--sort-by=.lastTimestamp"],
            )
            self.save_kubectl_evidence(
                "openbao-server.log",
                ["logs", "-n", OPENBAO_NAMESPACE, "deployment/hexalith-keys", "--tail=200"],
            )
        self.save_kubectl_evidence("pods.txt", ["get", "pods", "-n", NAMESPACE, "-o", "wide"])
        self.save_kubectl_evidence("events.txt", ["get", "events", "-n", NAMESPACE, "--sort-by=.lastTimestamp"])
        self.save_kubectl_evidence("describe-pods.txt", ["describe", "pods", "-n", NAMESPACE])
        self.save_kubectl_evidence("describe-workloads.txt", ["describe", "deployments,statefulsets,services", "-n", NAMESPACE])

        pods_proc = subprocess.run(
            ["kubectl", "--request-timeout=15s", "get", "pods", "-n", NAMESPACE, "-o", "json"],
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            check=False,
        )
        (self.evidence_path / "pods.json").write_text(protect_evidence_text(pods_proc.stdout), encoding="utf-8")
        if pods_proc.returncode != 0:
            return
        try:
            pods = json.loads(pods_proc.stdout).get("items") or []
        except (ValueError, AttributeError) as exc:
            (self.evidence_path / "logs-enumeration-error.txt").write_text(
                protect_evidence_text(str(exc)), encoding="utf-8"
            )
            return

        for pod in pods:
            pod_name = str((pod.get("metadata") or {}).get("name", ""))
            spec = pod.get("spec") or {}
            containers = list(spec.get("initContainers") or []) + list(spec.get("containers") or [])
            for container in containers:
                if not container:
                    continue
                container_name = str(container.get("name", ""))
                if not container_name.strip():
                    continue
                safe_name = _SAFE_NAME_RE.sub("_", f"{pod_name}-{container_name}")
                self.save_kubectl_evidence(
                    f"{safe_name}-current.log",
                    ["logs", pod_name, "-n", NAMESPACE, "-c", container_name, "--timestamps=true"],
                )
                self.save_kubectl_evidence(
                    f"{safe_name}-previous.log",
                    ["logs", pod_name, "-n", NAMESPACE, "-c", container_name, "--previous", "--timestamps=true"],
                )

    def apply_generated_secret(self, name: str, literals: list[str]) -> None:
        args = ["create", "secret", "generic", name, "--namespace", NAMESPACE, "--dry-run=client", "-o", "yaml"]
        for literal in literals:
            args.append(f"--from-literal={literal}")
        yaml_out = self._run_kubectl(args)
        applied = subprocess.run(
            ["kubectl", "apply", "-f", "-"],
            input=yaml_out,
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            check=False,
        )
        if applied.returncode != 0:
            raise RuntimeError(f"Failed to apply generated Secret/{name}.")

    def get_running_pod_name(self, app_name: str, container: str) -> str:
        obs = get_running_container_observation(app_name, container, namespace=NAMESPACE)
        return "" if obs is None else str(obs["PodName"])

    def confirm_openbao_llm_access(self, server_pod: str, mcp_pod: str) -> None:
        comp_proc = subprocess.run(
            ["kubectl", "--request-timeout=12s", "get", "component", "llm-openai", "-n", NAMESPACE, "-o", "json"],
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.DEVNULL,
            check=False,
        )
        if comp_proc.returncode != 0:
            raise RuntimeError("Could not read the deployed llm-openai component.")
        try:
            component = json.loads(comp_proc.stdout)
        except ValueError as exc:
            raise RuntimeError("The deployed llm-openai component could not be parsed.") from exc

        spec_metadata = (component.get("spec") or {}).get("metadata") or []
        key_metadata = [item for item in spec_metadata if item.get("name") == "key"]
        auth = component.get("auth") or {}
        if (
            auth.get("secretStore") != "secretstore"
            or len(key_metadata) != 1
            or (key_metadata[0].get("secretKeyRef") or {}).get("name") != "llm-secret"
            or (key_metadata[0].get("secretKeyRef") or {}).get("key") != "OPENAI_API_KEY"
            or "value" in key_metadata[0]
            or bool(key_metadata[0].get("envRef"))
        ):
            raise RuntimeError("The deployed llm-openai component must reference secretstore/llm-secret:OPENAI_API_KEY.")

        workloads: dict[str, Any] = {}
        for pod, container, check in (
            (server_pod, "memories", "rollout-llm"),
            (mcp_pod, "memories-mcp", "rollout-llm-unscoped"),
        ):
            proc = subprocess.run(
                [
                    "kubectl",
                    "--request-timeout=35s",
                    "exec",
                    "-i",
                    "-n",
                    NAMESPACE,
                    pod,
                    "-c",
                    container,
                    "--",
                    "/bin/sh",
                    "-s",
                    "--",
                    container,
                    check,
                ],
                input=IN_POD_DAPR_SECRET_SCOPE_PROBE,
                text=True,
                stdout=subprocess.PIPE,
                stderr=subprocess.DEVNULL,
                check=False,
            )
            observations = [protect_evidence_text(line) for line in proc.stdout.splitlines()]
            for line in observations:
                print(line, flush=True)
            if proc.returncode != 0:
                raise RuntimeError(f"The Dapr LLM probe '{check}' failed (exit {proc.returncode}). {' '.join(observations)}")
            workloads[container] = {"pod": pod, "observations": observations}

        payload = {
            "schemaVersion": 1,
            "component": "llm-openai",
            "store": "secretstore",
            "secret": "llm-secret",
            "field": "OPENAI_API_KEY",
            "workloads": workloads,
        }
        (self.evidence_path / "openbao-llm-access.json").write_text(json.dumps(payload, indent=2), encoding="utf-8")
        print("Verified OpenBao LLM configuration retrieval, missing-version handling, and MCP scope denial.", flush=True)

    def set_dapr_client_token_fault(self, faulted: bool) -> None:
        if faulted:
            patch = (
                '{"spec":{"template":{"metadata":{"annotations":{"verification.hexalith.com/dapr-token-stage":"faulted"}},'
                '"spec":{"containers":[{"name":"memories","env":[{"name":"DAPR_API_TOKEN",'
                '"value":"verification-invalid-dapr-api-token","valueFrom":null}]}]}}}}'
            )
        else:
            patch = (
                '{"spec":{"template":{"metadata":{"annotations":{"verification.hexalith.com/dapr-token-stage":"restored"}},'
                '"spec":{"containers":[{"name":"memories","env":[{"name":"DAPR_API_TOKEN","value":null,'
                '"valueFrom":{"secretKeyRef":{"name":"dapr-api-token","key":"token"}}}]}]}}}}'
            )
        self._run_kubectl(["patch", "deployment/memories", "-n", NAMESPACE, "--type=strategic", "-p", patch])

    def save_memories_deployment_state(self) -> None:
        deployment = json.loads(self._run_kubectl(["get", "deployment/memories", "-n", NAMESPACE, "-o", "json"]))
        spec = deployment.get("spec") or {}
        if spec.get("replicas") is None or spec.get("strategy") is None:
            raise RuntimeError(
                "Deployment/memories did not expose the replicas and rollout strategy required for reversible fault injection."
            )
        self.original_memories_deployment_state = {
            "Replicas": int(spec["replicas"]),
            "Strategy": spec["strategy"],
        }

    def set_capacity_preserving_memories_rollout(self) -> None:
        if self.original_memories_deployment_state is None:
            raise RuntimeError("Deployment/memories state must be captured before changing its rollout strategy.")
        patch = '{"spec":{"strategy":{"type":"RollingUpdate","rollingUpdate":{"maxSurge":0,"maxUnavailable":1}}}}'
        self.memories_deployment_state_changed = True
        self._run_kubectl(["patch", "deployment/memories", "-n", NAMESPACE, "--type=merge", "-p", patch])

    def restore_memories_deployment_state(self, server_stage: str, mcp_stage: str) -> None:
        if self.original_memories_deployment_state is None:
            raise RuntimeError("Deployment/memories state was not captured and cannot be restored.")
        patch = json.dumps(
            [
                {"op": "replace", "path": "/spec/replicas", "value": self.original_memories_deployment_state["Replicas"]},
                {"op": "replace", "path": "/spec/strategy", "value": self.original_memories_deployment_state["Strategy"]},
            ],
            separators=(",", ":"),
        )
        self._run_kubectl(["patch", "deployment/memories", "-n", NAMESPACE, "--type=json", "-p", patch])
        self._run_kubectl(["rollout", "status", "deployment/memories", "-n", NAMESPACE, "--timeout=120s"])
        self._wait_status("memories", "memories", "Healthy", server_stage)
        self._wait_status("memories-mcp", "memories-mcp", "Healthy", mcp_stage)

        deployment = json.loads(self._run_kubectl(["get", "deployment/memories", "-n", NAMESPACE, "-o", "json"]))
        spec = deployment.get("spec") or {}
        actual_strategy = json.dumps(spec.get("strategy"), sort_keys=True, separators=(",", ":"))
        expected_strategy = json.dumps(
            self.original_memories_deployment_state["Strategy"], sort_keys=True, separators=(",", ":")
        )
        if int(spec.get("replicas", -1)) != self.original_memories_deployment_state["Replicas"] or actual_strategy != expected_strategy:
            raise RuntimeError("Deployment/memories did not return to its exact captured replicas and rollout strategy.")
        self.memories_deployment_state_changed = False

    def assert_image_contract(self, image: str) -> None:
        user = self._run_docker(["image", "inspect", image, "--format={{.Config.User}}"]).strip()
        if user != "1654":
            raise RuntimeError(f"{image} configured user '{user}'; expected numeric non-root UID 1654.")
        ports = self._run_docker(["image", "inspect", image, "--format={{json .Config.ExposedPorts}}"]).strip()
        if "8080/tcp" not in ports:
            raise RuntimeError(f"{image} does not expose 8080/tcp: {ports}")
        label_version = self._run_docker(
            ["image", "inspect", image, '--format={{index .Config.Labels "org.opencontainers.image.version"}}']
        ).strip()
        if label_version != self.version:
            raise RuntimeError(f"{image} OCI version label '{label_version}' does not match release version '{self.version}'.")
        self._run_docker(
            ["run", "--rm", "--entrypoint", "/bin/sh", image, "-c", "test ! -e /app/appsettings.Development.json"]
        )

    def _wait_status(
        self,
        app_name: str,
        container: str,
        expected_status: str,
        stage: str,
        *,
        timeout_seconds: int = 60,
        measure_from_container_running: bool = False,
        required_pod_annotation_name: str = "",
        required_pod_annotation_value: str = "",
    ) -> str:
        return wait_aggregate_status(
            app_name,
            container,
            expected_status,
            stage,
            timeout_seconds=timeout_seconds,
            measure_from_container_running=measure_from_container_running,
            required_pod_annotation_name=required_pod_annotation_name,
            required_pod_annotation_value=required_pod_annotation_value,
            namespace=NAMESPACE,
            set_stage_fn=self.set_stage,
            save_evidence_fn=self.save_health_response_evidence,
        )

    def _can_i(self, resource: str, service_account: str, description: str) -> str:
        proc = subprocess.run(
            ["kubectl", "auth", "can-i", "get", resource, "-n", NAMESPACE, "--as", f"system:serviceaccount:{NAMESPACE}:{service_account}"],
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.DEVNULL,
            check=False,
        )
        if proc.returncode not in (0, 1):
            raise RuntimeError(f"Unable to evaluate {description} (kubectl exit {proc.returncode}).")
        return proc.stdout.strip()

    def _exec_in_pod(self, pod: str, container: str, cmd: str, *, timeout_arg: str | None = "--request-timeout=12s") -> subprocess.CompletedProcess[str]:
        kubectl_args = ["kubectl"]
        if timeout_arg is not None:
            kubectl_args.append(timeout_arg)
        kubectl_args.extend(["exec", "-n", NAMESPACE, pod, "-c", container, "--", "/bin/sh", "-ec", cmd])
        return subprocess.run(kubectl_args, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, check=False)

    def run(self) -> None:
        requested_openbao = os.environ.get("OPENBAO_IMAGE", "").strip()
        if requested_openbao and requested_openbao != OPENBAO_PINNED_IMAGE:
            raise RuntimeError(
                f"OPENBAO_IMAGE '{requested_openbao}' does not match the immutable pinned OpenBao image '{OPENBAO_PINNED_IMAGE}'."
            )

        clean_owned_evidence(self.evidence_path)

        verification_error: Exception | None = None
        verification_succeeded = False

        try:
            for command in REQUIRED_COMMANDS:
                if shutil.which(command) is None:
                    raise RuntimeError(
                        f"Required command '{command}' is not available. The deployment verifier never skips prerequisites."
                    )
            for archive in (self.server_archive, self.mcp_archive):
                if not Path(archive).exists():
                    raise RuntimeError(f"Container archive not found: {archive}")

            existing_clusters = self._run_kind(["get", "clusters"]).splitlines()
            if self.cluster_name in existing_clusters:
                raise RuntimeError(
                    f"Disposable cluster '{self.cluster_name}' already exists; remove it or choose another ClusterName."
                )

            self._run_kind(
                [
                    "create",
                    "cluster",
                    "--name",
                    self.cluster_name,
                    "--image",
                    self.kind_node_image,
                    "--wait",
                    "120s",
                    "--kubeconfig",
                    str(self.kubeconfig_path),
                ],
                stream=True,
            )
            self.cluster_created = True
            os.environ["KUBECONFIG"] = str(self.kubeconfig_path)

            assert_disposable_cluster_context(
                self.cluster_name,
                refusal_prefix="Refusing to run the production deployment verification",
            )
            self._run_kubectl(["annotate", "storageclass", "standard", "defaultVolumeType=local", "--overwrite"])
            self._run_dapr(["init", "-k", "--runtime-version", self.dapr_runtime_version, "--wait"])

            for archive, target in (
                (self.server_archive, self.server_image),
                (self.mcp_archive, self.mcp_image),
                (self.access_telemetry_archive, self.access_telemetry_image),
                (self.access_telemetry_clock_archive, self.access_telemetry_clock_image),
            ):
                load_output = self._run_docker(["load", "--input", archive])
                match = _LOADED_IMAGE_RE.search(load_output)
                loaded = match.group("ref") if match else ""
                if not loaded.strip():
                    raise RuntimeError(f"Could not determine the loaded image reference from: {load_output}")
                if loaded != target:
                    self._run_docker(["tag", loaded, target])

            self.assert_image_contract(self.server_image)
            self.assert_image_contract(self.mcp_image)
            self.assert_image_contract(self.access_telemetry_image)
            self.assert_image_contract(self.access_telemetry_clock_image)

            self._run_kind(
                [
                    "load",
                    "docker-image",
                    "--name",
                    self.cluster_name,
                    self.server_image,
                    self.mcp_image,
                    self.access_telemetry_image,
                    self.access_telemetry_clock_image,
                ],
                stream=True,
            )

            self._run_kubectl(["create", "namespace", NAMESPACE])
            self.apply_generated_secret(
                "redis-secret",
                ["password=verification-redis-password", "falkordb-password=verification-falkordb-password"],
            )
            self.apply_generated_secret("google-embedding-api-key", ["google-embedding-api-key=verification-google-key"])
            self.apply_generated_secret(
                "memories-embedding-client-secret",
                ["memories-embedding-client-secret=verification-embedding-secret"],
            )
            self.apply_generated_secret("app-api-token", ["token=verification-app-api-token"])
            self.apply_generated_secret("dapr-api-token", ["token=verification-dapr-api-token"])
            registry_yaml = self._run_kubectl(
                [
                    "create",
                    "secret",
                    "docker-registry",
                    "registry-credentials",
                    "--namespace",
                    NAMESPACE,
                    "--docker-server=registry.hexalith.com",
                    "--docker-username=verification",
                    "--docker-password=verification",
                    "--dry-run=client",
                    "-o",
                    "yaml",
                ]
            )
            self._run_kubectl(["apply", "-f", "-"], input_text=registry_yaml)

            invoke_disposable_openbao_bootstrap(
                NAMESPACE,
                self.cluster_name,
                self.evidence_path,
                self.openbao_ownership,
                image=OPENBAO_PINNED_IMAGE,
                set_stage=self.set_stage,
                get_stage=lambda: self.verification_stage,
            )

            render_production_deployment(
                version=self.version,
                server_image=self.server_image,
                mcp_image=self.mcp_image,
                access_telemetry_image=self.access_telemetry_image,
                access_telemetry_clock_image=self.access_telemetry_clock_image,
                output_path=self.manifest_path,
                repo_root=self.repo_root,
            )
            print(self._run_kubectl(["apply", "--dry-run=client", "-f", str(self.manifest_path)]), flush=True)
            print(self._run_kubectl(["apply", "-f", str(self.manifest_path)]), flush=True)

            confirm_unmodified_openbao_secret_stores(
                NAMESPACE,
                self.cluster_name,
                self.evidence_path / "secret-store-substitution.json",
            )

            self._run_kubectl(["scale", "deployment/memories", "deployment/memories-mcp", "-n", NAMESPACE, "--replicas=0"])
            self._run_kubectl(["rollout", "status", "deployment/memories", "-n", NAMESPACE, "--timeout=60s"])
            self._run_kubectl(["rollout", "status", "deployment/memories-mcp", "-n", NAMESPACE, "--timeout=60s"])
            self._run_kubectl(["rollout", "status", "statefulset/redis-stack", "-n", NAMESPACE, "--timeout=180s"])
            self._run_kubectl(["rollout", "status", "statefulset/falkordb", "-n", NAMESPACE, "--timeout=180s"])
            self._run_kubectl(["scale", "deployment/memories", "deployment/memories-mcp", "-n", NAMESPACE, "--replicas=2"])

            can_read_llm = self._can_i("secret/llm-secret", "memories", "memories Secret RBAC")
            mcp_can_read_llm = self._can_i("secret/llm-secret", "memories-mcp", "memories-mcp Secret RBAC")
            if can_read_llm != "no" or mcp_can_read_llm != "no":
                raise RuntimeError("Kubernetes Secret RBAC must deny llm-secret to both the Memories and MCP service accounts.")
            legacy_llm = self._run_kubectl(["get", "secret", "llm-secret", "-n", NAMESPACE, "--ignore-not-found", "-o", "name"]).strip()
            if legacy_llm:
                raise RuntimeError("The disposable rollout must source LLM configuration without a Kubernetes llm-secret.")

            can_read_at_bootstrap = self._can_i(
                "secret/openbao-access-telemetry-bootstrap",
                "memories",
                "memories access-telemetry bootstrap Secret RBAC",
            )
            if can_read_at_bootstrap != "no":
                raise RuntimeError(
                    f"Secret RBAC contract failed: memories can read openbao-access-telemetry-bootstrap={can_read_at_bootstrap} "
                    "while the lifecycle is disabled."
                )

            self._wait_status("memories", "memories", "Healthy", "initial-server-health", timeout_seconds=60, measure_from_container_running=True)
            self._wait_status("memories-mcp", "memories-mcp", "Healthy", "initial-mcp-health", timeout_seconds=60, measure_from_container_running=True)

            self.set_stage("dapr-secret-store-access")
            server_pod = self.get_running_pod_name("memories", "memories")
            if not server_pod:
                raise RuntimeError("No running Server pod was available for the Dapr secret-store access check.")

            allowed_proc = self._exec_in_pod(
                server_pod,
                "memories",
                'wget -qO- --header="dapr-api-token: $DAPR_API_TOKEN" "http://127.0.0.1:3500/v1.0/secrets/secretstore/redis-secret"',
            )
            if allowed_proc.returncode != 0:
                raise RuntimeError(f"Dapr secretstore allow-listed read failed: {protect_evidence_text(allowed_proc.stdout)}")
            try:
                allowed_object = json.loads(allowed_proc.stdout)
            except ValueError as exc:
                raise RuntimeError("Dapr secretstore allow-listed read returned non-JSON output.") from exc
            if not isinstance(allowed_object, dict) or not str(allowed_object.get("password") or "").strip():
                raise RuntimeError("Dapr secretstore allow-listed read did not return the redis-secret password field.")
            register_openbao_redaction_secret(str(allowed_object["password"]))

            denied_cross = self._exec_in_pod(
                server_pod,
                "memories",
                'wget -qO- --header="dapr-api-token: $DAPR_API_TOKEN" "http://127.0.0.1:3500/v1.0/secrets/secretstore/access-telemetry-marker-key"',
            )
            if denied_cross.returncode == 0:
                raise RuntimeError("Dapr secretstore unexpectedly allowed a cross-prefix access-telemetry secret name.")
            if "verification-access-telemetry-marker" in denied_cross.stdout:
                raise RuntimeError("Dapr secretstore denial transcript leaked an access-telemetry secret value.")

            denied_unknown = self._exec_in_pod(
                server_pod,
                "memories",
                'wget -qO- --header="dapr-api-token: $DAPR_API_TOKEN" "http://127.0.0.1:3500/v1.0/secrets/secretstore/not-allow-listed"',
            )
            if denied_unknown.returncode == 0:
                raise RuntimeError("Dapr secretstore unexpectedly allowed a non-allow-listed secret name.")

            access_out_of_scope = self._exec_in_pod(
                server_pod,
                "memories",
                'wget -qO- --header="dapr-api-token: $DAPR_API_TOKEN" "http://127.0.0.1:3500/v1.0/secrets/access-telemetry-secrets/access-telemetry-marker-key"',
            )
            if access_out_of_scope.returncode == 0:
                raise RuntimeError(
                    "The Server unexpectedly resolved access-telemetry-secrets/access-telemetry-marker-key "
                    "although the disabled lifecycle component is outside its scopes."
                )
            if "verification-" in access_out_of_scope.stdout:
                raise RuntimeError(
                    f"Dapr access-telemetry-secrets out-of-scope denial transcript leaked a secret value: "
                    f"{protect_evidence_text(access_out_of_scope.stdout)}"
                )

            mcp_pod_for_secrets = self.get_running_pod_name("memories-mcp", "memories-mcp")
            if not mcp_pod_for_secrets:
                raise RuntimeError("No running MCP pod was available for the Dapr secret-store denial check.")
            mcp_denied = self._exec_in_pod(
                mcp_pod_for_secrets,
                "memories-mcp",
                'wget -qO- --header="dapr-api-token: $DAPR_API_TOKEN" "http://127.0.0.1:3500/v1.0/secrets/secretstore/redis-secret"',
            )
            if mcp_denied.returncode == 0:
                raise RuntimeError("memories-mcp unexpectedly resolved secretstore/redis-secret despite being outside the component scopes.")
            if "verification-redis-password" in mcp_denied.stdout:
                raise RuntimeError("memories-mcp secret denial transcript leaked the redis password.")

            self.set_stage("dapr-openbao-llm-access")
            self.confirm_openbao_llm_access(server_pod, mcp_pod_for_secrets)

            self.set_stage("dapr-allowed-invocation")
            mcp_pod = self.get_running_pod_name("memories-mcp", "memories-mcp")
            if not mcp_pod:
                raise RuntimeError("No running MCP pod was available for the DAPR allowed-invocation check.")
            allowed_invoke = self._exec_in_pod(
                mcp_pod,
                "memories-mcp",
                'wget -qO- --header="dapr-api-token: $DAPR_API_TOKEN" http://127.0.0.1:3500/v1.0/invoke/memories/method/api/v1/health',
                timeout_arg=None,
            )
            try:
                allowed_invoke_status = json.loads(allowed_invoke.stdout).get("status")
            except (ValueError, AttributeError):
                allowed_invoke_status = None
            if allowed_invoke.returncode != 0 or allowed_invoke_status != "Healthy":
                raise RuntimeError(f"MCP-to-Server DAPR ACL health invocation failed: {allowed_invoke.stdout}")

            self.set_stage("dapr-denied-invocation")
            denied_caller = f"""apiVersion: v1
kind: Pod
metadata:
  name: memories-acl-denied
  namespace: {NAMESPACE}
  annotations:
    dapr.io/enabled: "true"
    dapr.io/app-id: memories-acl-denied
    dapr.io/config: memories-mcp-config
    dapr.io/api-token-secret: dapr-api-token
spec:
  serviceAccountName: memories-mcp
  restartPolicy: Never
  containers:
    - name: client
      image: {self.mcp_image}
      imagePullPolicy: IfNotPresent
      command: ["/bin/sh", "-ec", "sleep 600"]
      env:
        - name: DAPR_API_TOKEN
          valueFrom:
            secretKeyRef:
              name: dapr-api-token
              key: token
      securityContext:
        allowPrivilegeEscalation: false
        capabilities:
          drop: ["ALL"]
        runAsNonRoot: true
        runAsUser: 1654
        seccompProfile:
          type: RuntimeDefault
"""
            applied_denied = subprocess.run(
                ["kubectl", "apply", "-f", "-"],
                input=denied_caller,
                text=True,
                stdout=subprocess.PIPE,
                stderr=subprocess.STDOUT,
                check=False,
            )
            if applied_denied.returncode != 0:
                raise RuntimeError("Failed to create the denied DAPR ACL caller pod.")
            self._run_kubectl(["wait", "pod/memories-acl-denied", "-n", NAMESPACE, "--for=condition=Ready", "--timeout=60s"])
            denied_invoke = self._exec_in_pod(
                "memories-acl-denied",
                "client",
                'wget -qO- --header="dapr-api-token: $DAPR_API_TOKEN" http://127.0.0.1:3500/v1.0/invoke/memories/method/api/v1/health',
                timeout_arg=None,
            )
            if denied_invoke.returncode == 0:
                raise RuntimeError("DAPR deny-by-default ACL allowed caller app-id memories-acl-denied to invoke Server.")
            self._run_kubectl(["delete", "pod/memories-acl-denied", "-n", NAMESPACE, "--wait=true"])

            self.set_stage("optional-falkordb-fault-injection")
            self._run_kubectl(["scale", "statefulset/falkordb", "-n", NAMESPACE, "--replicas=0"])
            degraded = self._wait_status("memories", "memories", "Degraded", "optional-falkordb-degraded")
            if "graph-traversal" not in degraded:
                raise RuntimeError(f"Optional FalkorDB degradation did not identify graph capabilities: {degraded}")
            self._run_kubectl(["scale", "statefulset/falkordb", "-n", NAMESPACE, "--replicas=1"])
            self._wait_status("memories", "memories", "Healthy", "optional-falkordb-restored")

            self.set_stage("required-redis-fault-injection")
            self._run_kubectl(["scale", "statefulset/redis-stack", "-n", NAMESPACE, "--replicas=0"])
            self._wait_status("memories", "memories", "Unhealthy", "required-redis-unhealthy")
            self._run_kubectl(["scale", "statefulset/redis-stack", "-n", NAMESPACE, "--replicas=1"])
            self._wait_status("memories", "memories", "Healthy", "required-redis-restored")

            self.set_stage("required-dapr-token-fault-injection")
            self.save_memories_deployment_state()
            self.set_capacity_preserving_memories_rollout()
            self.dapr_token_fault_injected = True
            self.set_dapr_client_token_fault(True)
            dapr_unhealthy = self._wait_status(
                "memories",
                "memories",
                "Unhealthy",
                "required-dapr-token-unhealthy",
                required_pod_annotation_name="verification.hexalith.com/dapr-token-stage",
                required_pod_annotation_value="faulted",
            )
            if "dapr" not in dapr_unhealthy.lower():
                raise RuntimeError(f"Dapr token fault did not identify Dapr dependency evidence: {dapr_unhealthy}")
            self.set_stage("required-dapr-token-restoration")
            self.set_dapr_client_token_fault(False)
            self._wait_status(
                "memories",
                "memories",
                "Healthy",
                "required-dapr-token-restored",
                required_pod_annotation_name="verification.hexalith.com/dapr-token-stage",
                required_pod_annotation_value="restored",
            )
            self._run_kubectl(["rollout", "status", "deployment/memories", "-n", NAMESPACE, "--timeout=120s"])
            self.dapr_token_fault_injected = False
            self.restore_memories_deployment_state(
                "required-dapr-token-capacity-restored",
                "required-dapr-token-mcp-restored",
            )

            self.set_stage("required-server-fault-injection")
            self.memories_deployment_state_changed = True
            self._run_kubectl(["scale", "deployment/memories", "-n", NAMESPACE, "--replicas=0"])
            self._wait_status("memories-mcp", "memories-mcp", "Unhealthy", "required-server-mcp-unhealthy")
            self.restore_memories_deployment_state(
                "required-server-restored",
                "required-server-mcp-restored",
            )

            verification_succeeded = True
            print("Production deployment verification passed with zero skips.", flush=True)
        except Exception as exc:
            verification_error = exc
            raise
        finally:
            self._finalize(verification_succeeded, verification_error)

    def _finalize(self, verification_succeeded: bool, verification_error: Exception | None) -> None:
        terminal_stage = self.verification_stage

        if self.cluster_created and self.dapr_token_fault_injected:
            try:
                self.set_dapr_client_token_fault(False)
                self._run_kubectl(["rollout", "status", "deployment/memories", "-n", NAMESPACE, "--timeout=120s"])
                self.dapr_token_fault_injected = False
            except Exception as exc:
                print(
                    f"WARNING: Unable to restore the Dapr client token after verifier failure: {protect_evidence_text(str(exc))}",
                    file=sys.stderr,
                )

        if self.cluster_created and self.memories_deployment_state_changed:
            try:
                self.restore_memories_deployment_state("cleanup-server-restored", "cleanup-mcp-restored")
            except Exception as exc:
                print(
                    f"WARNING: Unable to restore the deployment strategy and replicas after verifier failure: {protect_evidence_text(str(exc))}",
                    file=sys.stderr,
                )

        try:
            self.set_stage(terminal_stage)
            self.write_cluster_diagnostics()
        except Exception as exc:
            print(
                f"WARNING: Unable to persist complete production deployment diagnostics: {protect_evidence_text(str(exc))}",
                file=sys.stderr,
            )

        cleanup_error: str | None = None
        try:
            if self.cluster_created:
                try:
                    remove_disposable_openbao(NAMESPACE, self.cluster_name, self.openbao_ownership)
                except Exception as exc:
                    cleanup_error = protect_evidence_text(str(exc))
                    print(f"WARNING: {cleanup_error}", file=sys.stderr)

                if not self.keep_cluster:
                    del_proc = subprocess.run(["kind", "delete", "cluster", "--name", self.cluster_name], check=False)
                    if del_proc.returncode == 0:
                        cleanup_error = None
                    else:
                        cleanup_error = (
                            f"Failed to delete disposable kind cluster '{self.cluster_name}' (exit {del_proc.returncode})."
                        )
                        print(f"WARNING: {cleanup_error}", file=sys.stderr)
        finally:
            try:
                terminal_error = str(verification_error) if verification_error is not None else cleanup_error
                terminal_status = "succeeded" if (verification_succeeded and cleanup_error is None) else "failed"
                write_verification_result(
                    self.evidence_path,
                    status=terminal_status,
                    stage=self.verification_stage,
                    error_message=terminal_error,
                )
            except Exception as exc:
                print(
                    f"WARNING: Unable to persist the terminal verification result: {protect_evidence_text(str(exc))}",
                    file=sys.stderr,
                )
            clear_openbao_redaction_secrets()
            if self.original_kubeconfig is None:
                os.environ.pop("KUBECONFIG", None)
            else:
                os.environ["KUBECONFIG"] = self.original_kubeconfig
            if self.manifest_path.exists():
                self.manifest_path.unlink(missing_ok=True)
            if not self.keep_cluster and self.kubeconfig_path.exists():
                self.kubeconfig_path.unlink(missing_ok=True)

        if cleanup_error is not None and verification_succeeded:
            raise RuntimeError(cleanup_error)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Verify production Kubernetes deployment in a disposable kind cluster.")
    parser.add_argument("--server-archive", required=True)
    parser.add_argument("--mcp-archive", required=True)
    parser.add_argument("--access-telemetry-archive", required=True)
    parser.add_argument("--access-telemetry-clock-archive", required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--cluster-name", default="hexalith-memories-verification")
    parser.add_argument("--dapr-runtime-version", default="1.18.2")
    parser.add_argument("--kind-node-image", default="kindest/node:v1.35.0")
    parser.add_argument("--evidence-directory", default="artifacts/production-deployment-verification")
    parser.add_argument("--keep-cluster", action="store_true")
    args = parser.parse_args(argv)

    verifier = ProductionDeploymentVerifier(
        server_archive=args.server_archive,
        mcp_archive=args.mcp_archive,
        access_telemetry_archive=args.access_telemetry_archive,
        access_telemetry_clock_archive=args.access_telemetry_clock_archive,
        version=args.version,
        cluster_name=args.cluster_name,
        dapr_runtime_version=args.dapr_runtime_version,
        kind_node_image=args.kind_node_image,
        evidence_directory=args.evidence_directory,
        keep_cluster=args.keep_cluster,
    )
    verifier.run()
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as exc:
        print(f"Production deployment verification failed: {protect_evidence_text(str(exc))}", file=sys.stderr)
        raise SystemExit(1)
