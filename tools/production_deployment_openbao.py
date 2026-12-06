#!/usr/bin/env python3
"""Disposable TLS OpenBao staging and redaction helpers for production-deployment verification."""

from __future__ import annotations

import json
import os
import re
import shutil
import stat
import subprocess
import sys
import tempfile
import uuid
from pathlib import Path
from typing import Any, Callable

from production_deployment_pins import read_openbao_profile_pins


_OPENBAO_PROFILE = read_openbao_profile_pins()
OPENBAO_PINNED_IMAGE = f"{_OPENBAO_PROFILE['imageRepository']}:{_OPENBAO_PROFILE['qualificationTag']}"
OPENBAO_IMAGE_PIN = OPENBAO_PINNED_IMAGE
OPENBAO_NAMESPACE = "openbao"
OPENBAO_SERVICE_DNS = "hexalith-keys.openbao.svc.cluster.local"
OPENBAO_RUNTIME_PREFIX = str(_OPENBAO_PROFILE["runtimeKvPrefix"])
OPENBAO_ACCESS_PREFIX = str(_OPENBAO_PROFILE["accessTelemetryKvPrefix"])
OPENBAO_RUNTIME_POLICY = "hexalith-memories-runtime"
OPENBAO_ACCESS_POLICY = "hexalith-memories-access-telemetry"

_STATIC_REDACTION_SECRETS = (
    "verification-redis-password",
    "verification-falkordb-password",
    "verification-openai-key",
    "verification-google-key",
    "verification-embedding-secret",
    "verification-app-api-token",
    "verification-dapr-api-token",
    "verification-invalid-dapr-api-token",
    "verification-access-telemetry-marker",
)
_PRIVATE_KEY_RE = re.compile(
    r"-----BEGIN [^-]*PRIVATE KEY-----[\s\S]*?-----END [^-]*PRIVATE KEY-----",
    re.IGNORECASE,
)
_OPENBAO_TOKEN_RE = re.compile(
    r"(?<![A-Za-z0-9_])(?:(?:s|r)\.[A-Za-z0-9]{24,}|(?:hvs|hvr)\.[A-Za-z0-9_-]{24,}|(?:b|hvb)\.[A-Za-z0-9_-]{44,})(?:\.[A-Za-z0-9]{5})?(?![A-Za-z0-9_-])"
)
_ACL_DENIAL_RE = re.compile(
    r"permission denied|not authorized|permission to perform|access denied|\b403\b",
    re.IGNORECASE,
)
_K8S_STATUS_REASON_RE = re.compile(r"\((AlreadyExists|Forbidden|Unauthorized|Timeout|ServerTimeout)\)")

_openbao_redaction_secrets: list[str] = []


def register_openbao_redaction_secret(value: str | None) -> None:
    if value and value.strip() and value not in _openbao_redaction_secrets:
        _openbao_redaction_secrets.append(value)


def get_openbao_redaction_secrets() -> list[str]:
    return list(_openbao_redaction_secrets)


def clear_openbao_redaction_secrets() -> None:
    _openbao_redaction_secrets.clear()


def protect_evidence_text(text: str | None) -> str:
    sanitized = "" if text is None else str(text)
    secrets: list[str] = list(_STATIC_REDACTION_SECRETS)
    for var_name in ("HEXALITH_ZOT_USERNAME", "HEXALITH_ZOT_API_KEY"):
        env_val = os.environ.get(var_name)
        if env_val and env_val.strip():
            secrets.append(env_val)
    secrets.extend(_openbao_redaction_secrets)
    for secret in secrets:
        if secret and secret.strip():
            sanitized = sanitized.replace(secret, "***")

    sanitized = _PRIVATE_KEY_RE.sub("***", sanitized)
    sanitized = _OPENBAO_TOKEN_RE.sub("***", sanitized)
    return sanitized


def assert_disposable_cluster_context(
    cluster_name: str,
    *,
    refusal_prefix: str = "Refusing to substitute secret stores",
) -> None:
    try:
        completed = subprocess.run(
            ["kubectl", "config", "current-context"],
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.DEVNULL,
            check=False,
        )
    except OSError as exc:
        raise RuntimeError(
            f"{refusal_prefix}: kubectl could not be invoked to read the active context ({exc})."
        ) from exc

    active_context = completed.stdout
    if completed.returncode != 0 or not active_context.strip():
        diag = subprocess.run(
            ["kubectl", "config", "current-context"],
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            check=False,
        )
        diagnostic = " ".join(diag.stdout.splitlines()).strip() or "no diagnostic output"
        raise RuntimeError(
            f"{refusal_prefix}: could not read the active kubectl context "
            f"(kubectl exited {completed.returncode}; {diagnostic})."
        )

    trimmed = active_context.strip()
    if trimmed != f"kind-{cluster_name}":
        raise RuntimeError(
            f"{refusal_prefix}: active kubectl context is '{trimmed}', "
            f"not the disposable cluster 'kind-{cluster_name}'."
        )


def _run_kubectl_checked(args: list[str], *, input_text: str | None = None) -> str:
    completed = subprocess.run(
        ["kubectl", *args],
        input=input_text,
        text=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        check=False,
    )
    if completed.returncode != 0:
        raise RuntimeError(f"kubectl {' '.join(args)} failed with exit code {completed.returncode}\n{completed.stdout}")
    return completed.stdout


def _run_openssl_checked(args: list[str]) -> str:
    completed = subprocess.run(
        ["openssl", *args],
        text=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        check=False,
    )
    if completed.returncode != 0:
        raise RuntimeError(f"openssl {' '.join(args)} failed with exit code {completed.returncode}\n{completed.stdout}")
    return completed.stdout


def new_openbao_private_temp_directory(prefix: str) -> Path:
    directory = Path(tempfile.mkdtemp(prefix=prefix))
    try:
        if os.name != "nt":
            os.chmod(directory, 0o700)
            if stat.S_IMODE(directory.stat().st_mode) != 0o700:
                raise RuntimeError("The OpenBao temporary directory could not be restricted to its owner.")
        return directory
    except Exception:
        shutil.rmtree(directory, ignore_errors=True)
        raise


def write_openbao_private_file(path: Path, value: str) -> None:
    if os.name == "nt":
        path.write_bytes(value.encode("ascii"))
        return

    fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    try:
        os.write(fd, value.encode("ascii"))
    finally:
        os.close(fd)
    os.chmod(path, 0o600)
    if stat.S_IMODE(path.stat().st_mode) != 0o600:
        raise RuntimeError("The OpenBao temporary file could not be restricted to its owner.")


def new_openbao_tls_material(work_directory: Path) -> dict[str, Any]:
    ca_key = work_directory / "ca.key"
    ca_crt = work_directory / "ca.crt"
    server_key = work_directory / "tls.key"
    server_crt = work_directory / "tls.crt"
    server_csr = work_directory / "server.csr"
    ext_file = work_directory / "server.ext"

    _run_openssl_checked(
        [
            "req",
            "-x509",
            "-newkey",
            "rsa:2048",
            "-nodes",
            "-keyout",
            str(ca_key),
            "-out",
            str(ca_crt),
            "-days",
            "1",
            "-subj",
            "/CN=hexalith-memories-verification-ca",
        ]
    )
    if os.name != "nt":
        os.chmod(ca_key, 0o600)

    ext_file.write_text(
        f"subjectAltName = DNS:{OPENBAO_SERVICE_DNS},DNS:hexalith-keys,DNS:localhost,IP:127.0.0.1\n"
        "extendedKeyUsage = serverAuth\n",
        encoding="ascii",
    )

    _run_openssl_checked(
        [
            "req",
            "-newkey",
            "rsa:2048",
            "-nodes",
            "-keyout",
            str(server_key),
            "-out",
            str(server_csr),
            "-subj",
            f"/CN={OPENBAO_SERVICE_DNS}",
        ]
    )
    if os.name != "nt":
        os.chmod(server_key, 0o600)

    _run_openssl_checked(
        [
            "x509",
            "-req",
            "-in",
            str(server_csr),
            "-CA",
            str(ca_crt),
            "-CAkey",
            str(ca_key),
            "-CAcreateserial",
            "-out",
            str(server_crt),
            "-days",
            "1",
            "-extfile",
            str(ext_file),
        ]
    )

    ca_pem = ca_crt.read_text(encoding="utf-8").strip()
    server_key_pem = server_key.read_text(encoding="utf-8").strip()
    register_openbao_redaction_secret(server_key_pem)
    register_openbao_redaction_secret(ca_key.read_text(encoding="utf-8").strip())

    return {
        "CaPem": ca_pem,
        "ServerCertificatePath": str(server_crt),
        "ServerKeyPath": str(server_key),
        "CaCertificatePath": str(ca_crt),
    }


def invoke_openbao_pod_raw(
    bao_arguments: list[str],
    *,
    token: str | None = None,
    payload: str | None = None,
) -> dict[str, Any]:
    command = ["--request-timeout=12s", "exec", "-n", OPENBAO_NAMESPACE, "deploy/hexalith-keys"]
    has_input = payload is not None or token is not None
    if has_input:
        command.append("-i")
    command.extend(
        [
            "--",
            "env",
            "BAO_ADDR=https://127.0.0.1:8200",
            "BAO_CACERT=/openbao/userconfig/openbao-server-tls/ca.crt",
        ]
    )

    stdin_data: str | None = payload
    if token is not None:
        if not token.strip() or "\r" in token or "\n" in token:
            raise ValueError("OpenBao pod command needs a nonempty single-line token.")
        command.extend(["sh", "-ec", 'IFS= read -r BAO_TOKEN; export BAO_TOKEN; exec bao "$@"', "bao"])
        stdin_data = f"{token}\n{'' if payload is None else payload}"
    else:
        command.append("bao")
    command.extend(bao_arguments)

    completed = subprocess.run(
        ["kubectl", *command],
        input=stdin_data if has_input else None,
        text=True,
        encoding="utf-8",
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        check=False,
    )
    return {
        "ExitCode": completed.returncode,
        "Output": completed.stdout,
    }


def deploy_disposable_openbao_service(
    tls_material: dict[str, Any],
    image: str,
    ownership: dict[str, Any],
) -> None:
    if image != OPENBAO_PINNED_IMAGE:
        raise ValueError(
            f"Disposable OpenBao image '{image}' is not the immutable pinned production image '{OPENBAO_PINNED_IMAGE}'."
        )

    _run_kubectl_checked(["create", "namespace", OPENBAO_NAMESPACE])
    ownership["NamespaceCreated"] = True

    _run_kubectl_checked(
        [
            "create",
            "secret",
            "generic",
            "openbao-server-tls",
            "-n",
            OPENBAO_NAMESPACE,
            "--from-file=tls.crt=" + str(tls_material["ServerCertificatePath"]),
            "--from-file=tls.key=" + str(tls_material["ServerKeyPath"]),
            "--from-file=ca.crt=" + str(tls_material["CaCertificatePath"]),
        ]
    )

    config_hcl = (
        "ui = false\n"
        "disable_mlock = true\n"
        f'api_addr = "https://{OPENBAO_SERVICE_DNS}:8200"\n'
        'listener "tcp" {\n'
        '  address = "[::]:8200"\n'
        '  tls_cert_file = "/openbao/userconfig/openbao-server-tls/tls.crt"\n'
        '  tls_key_file = "/openbao/userconfig/openbao-server-tls/tls.key"\n'
        '  tls_client_ca_file = "/openbao/userconfig/openbao-server-tls/ca.crt"\n'
        '  tls_min_version = "tls12"\n'
        "}\n"
        'storage "file" {\n'
        '  path = "/openbao/data"\n'
        "}\n"
    )
    config_path = Path(tempfile.gettempdir()) / f"openbao-config-{uuid.uuid4().hex}.hcl"
    try:
        config_path.write_text(config_hcl, encoding="ascii")
        _run_kubectl_checked(
            [
                "create",
                "configmap",
                "hexalith-keys-config",
                "-n",
                OPENBAO_NAMESPACE,
                "--from-file=extraconfig-from-values.hcl=" + str(config_path),
            ]
        )
    finally:
        if config_path.exists():
            config_path.unlink()

    manifest = f"""apiVersion: v1
kind: Service
metadata:
  name: hexalith-keys
  namespace: {OPENBAO_NAMESPACE}
  labels:
    app.kubernetes.io/name: hexalith-keys
spec:
  type: ClusterIP
  selector:
    app.kubernetes.io/name: hexalith-keys
  ports:
    - name: https
      port: 8200
      targetPort: 8200
---
apiVersion: apps/v1
kind: Deployment
metadata:
  name: hexalith-keys
  namespace: {OPENBAO_NAMESPACE}
  labels:
    app.kubernetes.io/name: hexalith-keys
spec:
  replicas: 1
  selector:
    matchLabels:
      app.kubernetes.io/name: hexalith-keys
  template:
    metadata:
      labels:
        app.kubernetes.io/name: hexalith-keys
    spec:
      automountServiceAccountToken: false
      securityContext:
        runAsNonRoot: true
        runAsUser: 100
        runAsGroup: 1000
        fsGroup: 1000
        seccompProfile:
          type: RuntimeDefault
      containers:
        - name: openbao
          image: {image}
          imagePullPolicy: IfNotPresent
          command: ["bao", "server", "-config=/openbao/config/extraconfig-from-values.hcl"]
          ports:
            - name: https
              containerPort: 8200
          env:
            - name: BAO_ADDR
              value: https://127.0.0.1:8200
            - name: BAO_CACERT
              value: /openbao/userconfig/openbao-server-tls/ca.crt
          readinessProbe:
            tcpSocket:
              port: 8200
            initialDelaySeconds: 2
            periodSeconds: 2
            failureThreshold: 30
          livenessProbe:
            tcpSocket:
              port: 8200
            initialDelaySeconds: 10
            periodSeconds: 10
            failureThreshold: 6
          securityContext:
            allowPrivilegeEscalation: false
            capabilities:
              drop: ["ALL"]
            readOnlyRootFilesystem: true
          volumeMounts:
            - name: config
              mountPath: /openbao/config
              readOnly: true
            - name: tls
              mountPath: /openbao/userconfig/openbao-server-tls
              readOnly: true
            - name: data
              mountPath: /openbao/data
      volumes:
        - name: config
          configMap:
            name: hexalith-keys-config
        - name: tls
          secret:
            secretName: openbao-server-tls
            defaultMode: 288
            items:
              - key: tls.crt
                path: tls.crt
              - key: tls.key
                path: tls.key
              - key: ca.crt
                path: ca.crt
        - name: data
          emptyDir: {{}}
"""
    applied = subprocess.run(
        ["kubectl", "apply", "-f", "-"],
        input=manifest,
        text=True,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        check=False,
    )
    if applied.returncode != 0:
        raise RuntimeError("Failed to apply the disposable OpenBao Service/Deployment.")

    _run_kubectl_checked(
        ["rollout", "status", "deployment/hexalith-keys", "-n", OPENBAO_NAMESPACE, "--timeout=180s"]
    )


def initialize_disposable_openbao(
    ca_pem: str,
    *,
    set_stage: Callable[[str], None] | None = None,
) -> dict[str, str]:
    if set_stage is not None:
        set_stage("openbao-initialize")
    init = invoke_openbao_pod_raw(["operator", "init", "-key-shares=1", "-key-threshold=1", "-format=json"])
    if init["ExitCode"] != 0:
        raise RuntimeError(f"OpenBao initialize failed at stage openbao-initialize (exit {init['ExitCode']}).")

    try:
        init_json = json.loads(init["Output"])
    except ValueError as exc:
        raise RuntimeError("OpenBao initialize returned non-JSON output; refusing to continue.") from exc

    root_token = str(init_json.get("root_token") or "") if isinstance(init_json, dict) else ""
    unseal_keys = init_json.get("unseal_keys_b64") if isinstance(init_json, dict) else None
    unseal_key = str(unseal_keys[0]) if isinstance(unseal_keys, list) and unseal_keys else ""
    if not root_token.strip() or not unseal_key.strip():
        raise RuntimeError("OpenBao initialize did not return a root token and unseal_keys_b64[0].")
    register_openbao_redaction_secret(root_token)
    register_openbao_redaction_secret(unseal_key)

    if set_stage is not None:
        set_stage("openbao-unseal")
    unseal_payload = json.dumps({"key": unseal_key}, separators=(",", ":"))
    unseal = invoke_openbao_pod_raw(["write", "-format=json", "sys/unseal", "-"], payload=unseal_payload)
    if unseal["ExitCode"] != 0:
        raise RuntimeError(f"OpenBao unseal failed at stage openbao-unseal (exit {unseal['ExitCode']}).")

    if set_stage is not None:
        set_stage("openbao-enable-kv")
    mount = invoke_openbao_pod_raw(["secrets", "enable", "-path=secret", "kv-v2"], token=root_token)
    if mount["ExitCode"] != 0 and "path is already in use" not in str(mount["Output"]):
        raise RuntimeError(f"OpenBao KV v2 mount failed at stage openbao-enable-kv (exit {mount['ExitCode']}).")

    return {"RootToken": root_token, "CaPem": ca_pem}


def install_openbao_read_policy(root_token: str, policy_name: str, prefix: str) -> None:
    policy = f'path "secret/data/{prefix}/*" {{\n  capabilities = ["read"]\n}}\n'
    write = invoke_openbao_pod_raw(["policy", "write", policy_name, "-"], token=root_token, payload=policy)
    if write["ExitCode"] != 0:
        raise RuntimeError(f"OpenBao policy '{policy_name}' installation failed (exit {write['ExitCode']}).")


def set_openbao_secret_map(root_token: str, prefix: str, secret_name: str, fields: dict[str, str]) -> None:
    values: dict[str, str] = {}
    for key, val in fields.items():
        text = str(val)
        register_openbao_redaction_secret(text)
        values[key] = text
    payload = json.dumps(values, separators=(",", ":"), ensure_ascii=False)
    put = invoke_openbao_pod_raw(
        ["kv", "put", "-mount=secret", f"{prefix}/{secret_name}", "-"],
        token=root_token,
        payload=payload,
    )
    if put["ExitCode"] != 0:
        raise RuntimeError(f"OpenBao seed of '{prefix}/{secret_name}' failed (exit {put['ExitCode']}).")


def new_openbao_scoped_token(root_token: str, policy_name: str) -> str:
    create = invoke_openbao_pod_raw(
        [
            "token",
            "create",
            "-policy",
            policy_name,
            "-orphan",
            "-no-default-policy",
            "-ttl=24h",
            "-explicit-max-ttl=24h",
            "-format=json",
        ],
        token=root_token,
    )
    if create["ExitCode"] != 0:
        raise RuntimeError(f"OpenBao scoped token creation for '{policy_name}' failed (exit {create['ExitCode']}).")
    try:
        create_json = json.loads(create["Output"])
    except ValueError as exc:
        raise RuntimeError(
            f"OpenBao scoped token creation for '{policy_name}' returned non-JSON output at stage openbao-scoped-tokens."
        ) from exc
    auth = create_json.get("auth") if isinstance(create_json, dict) else None
    token = str(auth.get("client_token") or "") if isinstance(auth, dict) else ""
    if not token.strip():
        raise RuntimeError(f"OpenBao scoped token creation for '{policy_name}' returned an empty token.")
    register_openbao_redaction_secret(token)
    return token


def assert_openbao_acl_denial(result: dict[str, Any], context: str) -> None:
    if result["ExitCode"] == 0:
        raise RuntimeError(f"{context} unexpectedly succeeded (fail-closed broken).")
    text = str(result.get("Output", ""))
    if _ACL_DENIAL_RE.search(text) is None:
        detail = protect_evidence_text(text)
        raise RuntimeError(
            f"{context} failed with a non-ACL error (exit {result['ExitCode']}); "
            f"refusing to treat transport/CLI failure as isolation success. {detail}"
        )


def assert_openbao_prefix_isolation(
    runtime_token: str,
    access_token: str,
    *,
    set_stage: Callable[[str], None] | None = None,
) -> None:
    if set_stage is not None:
        set_stage("openbao-access-isolation")

    runtime_allowed = invoke_openbao_pod_raw(
        ["kv", "get", "-mount=secret", "-field=password", f"{OPENBAO_RUNTIME_PREFIX}/redis-secret"],
        token=runtime_token,
    )
    if runtime_allowed["ExitCode"] != 0:
        raise RuntimeError("Runtime OpenBao identity could not read the allow-listed runtime redis-secret password field.")
    register_openbao_redaction_secret(str(runtime_allowed["Output"]).strip())

    runtime_denied = invoke_openbao_pod_raw(
        [
            "kv",
            "get",
            "-mount=secret",
            "-field=access-telemetry-marker-key",
            f"{OPENBAO_ACCESS_PREFIX}/access-telemetry-marker-key",
        ],
        token=runtime_token,
    )
    assert_openbao_acl_denial(runtime_denied, "Runtime OpenBao identity cross-prefix access-telemetry read")

    access_allowed = invoke_openbao_pod_raw(
        [
            "kv",
            "get",
            "-mount=secret",
            "-field=access-telemetry-marker-key",
            f"{OPENBAO_ACCESS_PREFIX}/access-telemetry-marker-key",
        ],
        token=access_token,
    )
    if access_allowed["ExitCode"] != 0:
        raise RuntimeError("Access-telemetry OpenBao identity could not read its allow-listed marker secret.")
    register_openbao_redaction_secret(str(access_allowed["Output"]).strip())

    access_denied = invoke_openbao_pod_raw(
        ["kv", "get", "-mount=secret", "-field=password", f"{OPENBAO_RUNTIME_PREFIX}/redis-secret"],
        token=access_token,
    )
    assert_openbao_acl_denial(access_denied, "Access-telemetry OpenBao identity cross-prefix runtime read")


def publish_openbao_bootstrap_secrets(
    application_namespace: str,
    runtime_token: str,
    access_token: str,
    ca_pem: str,
    ownership: dict[str, Any],
    *,
    set_stage: Callable[[str], None] | None = None,
) -> None:
    if set_stage is not None:
        set_stage("openbao-bootstrap-secrets")
    temp_root = new_openbao_private_temp_directory("openbao-bootstrap-")
    try:
        ca_path = temp_root / "ca.pem"
        runtime_token_path = temp_root / "runtime.token"
        access_token_path = temp_root / "access.token"
        write_openbao_private_file(ca_path, ca_pem)
        write_openbao_private_file(runtime_token_path, runtime_token)
        write_openbao_private_file(access_token_path, access_token)

        for secret_name, token_path in (
            ("openbao-runtime-bootstrap", runtime_token_path),
            ("openbao-access-telemetry-bootstrap", access_token_path),
        ):
            completed = subprocess.run(
                [
                    "kubectl",
                    "create",
                    "secret",
                    "generic",
                    secret_name,
                    "--namespace",
                    application_namespace,
                    "--request-timeout=15s",
                    "--from-file=token=" + str(token_path),
                    "--from-file=ca.pem=" + str(ca_path),
                ],
                text=True,
                stdout=subprocess.PIPE,
                stderr=subprocess.STDOUT,
                check=False,
            )
            if completed.returncode != 0:
                reason = _K8S_STATUS_REASON_RE.search(" ".join(completed.stdout.splitlines()))
                detail = f", {reason.group(1)}" if reason else ""
                raise RuntimeError(
                    f"Failed to create bootstrap Secret/{secret_name} (exit {completed.returncode}{detail})."
                )
            ownership["BootstrapSecrets"].append(secret_name)
    finally:
        shutil.rmtree(temp_root, ignore_errors=True)


def invoke_disposable_openbao_bootstrap(
    application_namespace: str,
    cluster_name: str,
    evidence_path: Path | str,
    ownership: dict[str, Any],
    *,
    image: str = OPENBAO_PINNED_IMAGE,
    set_stage: Callable[[str], None] | None = None,
    get_stage: Callable[[], str] | None = None,
) -> None:
    current_stage = ["openbao-bootstrap"]

    def _record_stage(stage: str) -> None:
        current_stage[0] = stage
        if set_stage is not None:
            set_stage(stage)

    assert_disposable_cluster_context(cluster_name, refusal_prefix="Refusing to stage disposable OpenBao")
    _record_stage("openbao-bootstrap")

    if image != OPENBAO_PINNED_IMAGE:
        raise ValueError(
            f"OPENBAO image argument '{image}' does not match the immutable pinned image '{OPENBAO_PINNED_IMAGE}'."
        )
    image = OPENBAO_PINNED_IMAGE

    ev_dir = Path(evidence_path)
    work_directory = new_openbao_private_temp_directory("openbao-verify-")
    bootstrap_record: dict[str, Any] = {
        "schemaVersion": 1,
        "image": image,
        "endpoint": f"https://{OPENBAO_SERVICE_DNS}:8200",
        "tlsVerify": True,
        "skipVerify": False,
        "runtimePrefix": OPENBAO_RUNTIME_PREFIX,
        "accessTelemetryPrefix": OPENBAO_ACCESS_PREFIX,
        "runtimePolicy": OPENBAO_RUNTIME_POLICY,
        "accessTelemetryPolicy": OPENBAO_ACCESS_POLICY,
        "stages": [],
        "seededSecretNames": {
            "runtime": [],
            "accessTelemetry": [],
        },
        "isolation": {
            "runtimeAllowed": False,
            "runtimeDeniedCrossPrefix": False,
            "accessAllowed": False,
            "accessDeniedCrossPrefix": False,
        },
        "bootstrapSecretNames": ["openbao-runtime-bootstrap", "openbao-access-telemetry-bootstrap"],
        "bootstrapSecretKeys": ["token", "ca.pem"],
    }

    try:
        tls = new_openbao_tls_material(work_directory)
        deploy_disposable_openbao_service(tls, image, ownership)
        bootstrap_record["stages"].append("service-ready")

        session = initialize_disposable_openbao(tls["CaPem"], set_stage=_record_stage)
        bootstrap_record["stages"].extend(["initialized", "unsealed", "kv-v2"])

        _record_stage("openbao-policies")
        install_openbao_read_policy(session["RootToken"], OPENBAO_RUNTIME_POLICY, OPENBAO_RUNTIME_PREFIX)
        install_openbao_read_policy(session["RootToken"], OPENBAO_ACCESS_POLICY, OPENBAO_ACCESS_PREFIX)
        bootstrap_record["stages"].append("policies")

        _record_stage("openbao-seed")
        marker_value = "verification-access-telemetry-marker"
        register_openbao_redaction_secret(marker_value)

        set_openbao_secret_map(
            session["RootToken"],
            OPENBAO_RUNTIME_PREFIX,
            "redis-secret",
            {
                "password": "verification-redis-password",
                "falkordb-password": "verification-falkordb-password",
            },
        )
        set_openbao_secret_map(
            session["RootToken"],
            OPENBAO_RUNTIME_PREFIX,
            "llm-secret",
            {"OPENAI_API_KEY": "verification-openai-key"},
        )
        set_openbao_secret_map(
            session["RootToken"],
            OPENBAO_RUNTIME_PREFIX,
            "google-embedding-api-key",
            {"google-embedding-api-key": "verification-google-key"},
        )
        set_openbao_secret_map(
            session["RootToken"],
            OPENBAO_RUNTIME_PREFIX,
            "memories-embedding-client-secret",
            {"memories-embedding-client-secret": "verification-embedding-secret"},
        )
        bootstrap_record["seededSecretNames"]["runtime"] = [
            "redis-secret",
            "llm-secret",
            "google-embedding-api-key",
            "memories-embedding-client-secret",
        ]

        set_openbao_secret_map(
            session["RootToken"],
            OPENBAO_ACCESS_PREFIX,
            "redis-secret",
            {"password": "verification-redis-password"},
        )
        set_openbao_secret_map(
            session["RootToken"],
            OPENBAO_ACCESS_PREFIX,
            "access-telemetry-marker-key",
            {"access-telemetry-marker-key": marker_value},
        )
        bootstrap_record["seededSecretNames"]["accessTelemetry"] = [
            "redis-secret",
            "access-telemetry-marker-key",
        ]
        bootstrap_record["stages"].append("seeded")

        _record_stage("openbao-scoped-tokens")
        runtime_token = new_openbao_scoped_token(session["RootToken"], OPENBAO_RUNTIME_POLICY)
        access_token = new_openbao_scoped_token(session["RootToken"], OPENBAO_ACCESS_POLICY)
        bootstrap_record["stages"].append("scoped-tokens")

        assert_openbao_prefix_isolation(runtime_token, access_token, set_stage=_record_stage)
        bootstrap_record["isolation"]["runtimeAllowed"] = True
        bootstrap_record["isolation"]["runtimeDeniedCrossPrefix"] = True
        bootstrap_record["isolation"]["accessAllowed"] = True
        bootstrap_record["isolation"]["accessDeniedCrossPrefix"] = True
        bootstrap_record["stages"].append("isolation-verified")

        publish_openbao_bootstrap_secrets(
            application_namespace,
            runtime_token,
            access_token,
            session["CaPem"],
            ownership,
            set_stage=_record_stage,
        )
        bootstrap_record["stages"].append("bootstrap-secrets")

        _record_stage("openbao-revoke-root")
        revoke = invoke_openbao_pod_raw(["token", "revoke", "-self"], token=session["RootToken"])
        if revoke["ExitCode"] != 0:
            raise RuntimeError(
                f"OpenBao root-token revoke failed at stage openbao-revoke-root (exit {revoke['ExitCode']})."
            )
        bootstrap_record["stages"].append("root-revoked")

        (ev_dir / "openbao-bootstrap.json").write_text(json.dumps(bootstrap_record, indent=2), encoding="utf-8")
        print("Disposable TLS OpenBao staged, seeded, and bootstrap Secrets published.")
    except Exception as exc:
        failure_stage = get_stage() if get_stage is not None else current_stage[0]
        failure = protect_evidence_text(str(exc))
        try:
            bootstrap_record["errorStage"] = failure_stage
            bootstrap_record["error"] = failure
            (ev_dir / "openbao-bootstrap.json").write_text(json.dumps(bootstrap_record, indent=2), encoding="utf-8")
        except Exception as write_exc:
            print(
                f"WARNING: Unable to persist OpenBao bootstrap evidence: {protect_evidence_text(str(write_exc))}",
                file=sys.stderr,
            )
        raise RuntimeError(f"Disposable OpenBao bootstrap failed at stage {failure_stage}: {failure}") from exc
    finally:
        shutil.rmtree(work_directory, ignore_errors=True)


def remove_disposable_openbao(
    application_namespace: str,
    cluster_name: str,
    ownership: dict[str, Any],
) -> None:
    if not ownership.get("NamespaceCreated") and not ownership.get("BootstrapSecrets"):
        return

    assert_disposable_cluster_context(cluster_name, refusal_prefix="Refusing to clean up disposable OpenBao")
    failures: list[str] = []
    for name in list(ownership.get("BootstrapSecrets", [])):
        try:
            _run_kubectl_checked(
                [
                    "delete",
                    "secret",
                    name,
                    "-n",
                    application_namespace,
                    "--ignore-not-found",
                    "--timeout=45s",
                    "--request-timeout=50s",
                ]
            )
            ownership["BootstrapSecrets"].remove(name)
        except Exception:
            failures.append(f"Secret/{name}")

    if ownership.get("NamespaceCreated"):
        try:
            _run_kubectl_checked(
                [
                    "delete",
                    "namespace",
                    OPENBAO_NAMESPACE,
                    "--ignore-not-found",
                    "--timeout=45s",
                    "--request-timeout=50s",
                ]
            )
            ownership["NamespaceCreated"] = False
        except Exception:
            failures.append(f"Namespace/{OPENBAO_NAMESPACE}")

    if failures:
        raise RuntimeError(f"Failed to clean up disposable OpenBao resources: {', '.join(failures)}.")
