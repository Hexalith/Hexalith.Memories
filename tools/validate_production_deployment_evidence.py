#!/usr/bin/env python3
"""Validate production deployment verification evidence packets."""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
from collections import Counter
from pathlib import Path
from typing import Any

from production_deployment_pins import read_openbao_profile_pins


REQUIRED_FILES = (
    "verification-result.json",
    "last-stage.txt",
    "pods.txt",
    "events.txt",
    "describe-pods.txt",
    "describe-workloads.txt",
    "pods.json",
)
OPENBAO_REQUIRED_STAGES = (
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
)
OPENBAO_REQUIRED_ISOLATION_FLAGS = (
    "runtimeAllowed",
    "runtimeDeniedCrossPrefix",
    "accessAllowed",
    "accessDeniedCrossPrefix",
)
STATIC_SECRET_CANARIES = (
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

_TIMESTAMP_RE = re.compile(r"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$")
_SERVER_POD_RE = re.compile(r"^memories-[a-z0-9-]+$")
_MCP_POD_RE = re.compile(r"^memories-mcp-[a-z0-9-]+$")
_SERVER_OBS_0_RE = re.compile(
    r"^app=memories runtime=[0-9A-Za-z.-]+ store=secretstore registration=registered "
    r"key=llm-secret field=OPENAI_API_KEY HTTP/result=200 fixture-match$"
)
_SERVER_OBS_1 = "app=memories store=secretstore key=llm-secret version=2 HTTP/result=500 missing-version"
_MCP_OBS_0_RE = re.compile(
    r"^app=memories-mcp runtime=[0-9A-Za-z.-]+ store=secretstore registration=absent "
    r"key=llm-secret field=OPENAI_API_KEY HTTP/result=(401|500) store-unavailable$"
)


def _is_int(value: Any) -> bool:
    return type(value) is int


def _is_nonblank_str(value: Any) -> bool:
    return isinstance(value, str) and bool(value.strip())


def _nonblank_strings(items: Any) -> list[str]:
    if not isinstance(items, list):
        if items is None:
            return []
        text = str(items)
        return [text] if text.strip() else []
    return [str(item) for item in items if item is not None and str(item).strip()]


def _nonnull_items(items: Any) -> list[Any]:
    if not isinstance(items, list):
        return [] if items is None else [items]
    return [item for item in items if item is not None]


def assert_openbao_bootstrap_succeeded_shape(bootstrap: Any, pinned_image: str) -> None:
    if not isinstance(bootstrap, dict):
        raise ValueError("Production deployment evidence OpenBao bootstrap disclosure must be a JSON object.")
    schema_version = bootstrap.get("schemaVersion")
    if not _is_int(schema_version) or schema_version != 1:
        raise ValueError(
            f"Production deployment evidence OpenBao bootstrap disclosure declares schemaVersion "
            f"'{schema_version}'; this validator only accepts schemaVersion 1."
        )
    skip_verify = bootstrap.get("skipVerify")
    if type(skip_verify) is not bool or skip_verify:
        raise ValueError("Production deployment evidence OpenBao bootstrap disclosure must state skipVerify=false.")
    tls_verify = bootstrap.get("tlsVerify")
    if type(tls_verify) is not bool or not tls_verify:
        raise ValueError("Production deployment evidence OpenBao bootstrap disclosure must state tlsVerify=true.")
    endpoint = str(bootstrap.get("endpoint", ""))
    if endpoint != "https://hexalith-keys.openbao.svc.cluster.local:8200":
        raise ValueError(
            f"Production deployment evidence OpenBao bootstrap disclosure endpoint '{endpoint}' "
            "is not the production TLS endpoint."
        )
    image = str(bootstrap.get("image", ""))
    if image != pinned_image:
        raise ValueError(
            f"Production deployment evidence OpenBao bootstrap disclosure image '{image}' "
            "is not the pinned OpenBao digest."
        )

    stages = [str(item) for item in _nonnull_items(bootstrap.get("stages"))]
    missing_stages = [stage for stage in OPENBAO_REQUIRED_STAGES if stage not in stages]
    if missing_stages:
        raise ValueError(
            "Production deployment evidence OpenBao bootstrap disclosure is missing required stage(s): "
            f"[{', '.join(missing_stages)}]."
        )
    cursor = 0
    for required in OPENBAO_REQUIRED_STAGES:
        found_at = -1
        for idx in range(cursor, len(stages)):
            if stages[idx] == required:
                found_at = idx
                break
        if found_at < 0:
            raise ValueError(
                f"Production deployment evidence OpenBao bootstrap disclosure stage sequence is missing '{required}' in order."
            )
        cursor = found_at + 1

    isolation = bootstrap.get("isolation")
    if not isinstance(isolation, dict):
        raise ValueError("Production deployment evidence OpenBao bootstrap disclosure must include isolation results.")
    for flag in OPENBAO_REQUIRED_ISOLATION_FLAGS:
        value = isolation.get(flag)
        if type(value) is not bool or not value:
            raise ValueError(
                f"Production deployment evidence OpenBao bootstrap disclosure must state isolation.{flag}=true."
            )


def assert_openbao_bootstrap_failed_run_claims(bootstrap: Any) -> None:
    if not isinstance(bootstrap, dict):
        return
    skip_verify = bootstrap.get("skipVerify")
    if type(skip_verify) is bool and skip_verify:
        raise ValueError(
            "Production deployment evidence OpenBao bootstrap disclosure on a failed run must not claim skipVerify=true."
        )
    isolation = bootstrap.get("isolation")
    if not isinstance(isolation, dict):
        return
    if all(type(isolation.get(flag)) is bool and isolation.get(flag) for flag in OPENBAO_REQUIRED_ISOLATION_FLAGS):
        stages = [str(item) for item in _nonnull_items(bootstrap.get("stages"))]
        if "isolation-verified" not in stages or "root-revoked" not in stages:
            raise ValueError(
                "Production deployment evidence OpenBao bootstrap disclosure on a failed run claims full isolation "
                "success without isolation-verified and root-revoked stages."
            )


def assert_verified_vault_components(disclosure: dict[str, Any], run_outcome: str) -> None:
    verified = [item for item in _nonnull_items(disclosure.get("verifiedVaultComponents")) if isinstance(item, dict)]
    for name in ("secretstore", "access-telemetry-secrets"):
        matches = [
            item
            for item in verified
            if str(item.get("name", "")) == name
            and str(item.get("observedType", "")) == "secretstores.hashicorp.vault"
        ]
        if not matches:
            raise ValueError(
                f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} unmodified run "
                f"must name verifiedVaultComponents '{name}' as secretstores.hashicorp.vault."
            )


def assert_substitution_disclosure_shape(disclosure: Any, run_outcome: str) -> list[str]:
    if not isinstance(disclosure, dict):
        raise ValueError(
            f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run must be a JSON object."
        )
    schema_version = disclosure.get("schemaVersion")
    if not _is_int(schema_version) or schema_version != 2:
        raise ValueError(
            f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run declares "
            f"schemaVersion '{schema_version}'; this validator only accepts schemaVersion 2."
        )
    if (
        disclosure.get("originalType") != "secretstores.hashicorp.vault"
        or disclosure.get("substitutedType") != "secretstores.kubernetes"
    ):
        raise ValueError(
            f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run does not "
            "match the declared verification-scoped substitution."
        )
    if not _is_nonblank_str(disclosure.get("reason")):
        raise ValueError(
            f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run must carry a non-empty reason."
        )
    sub_performed = disclosure.get("substitutionPerformed")
    if type(sub_performed) is not bool:
        raise ValueError(
            f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run must state "
            "substitutionPerformed as a boolean."
        )

    substituted_components = _nonblank_strings(disclosure.get("substitutedComponents"))
    observed_components = _nonnull_items(disclosure.get("observedComponents"))

    if sub_performed:
        if not substituted_components:
            raise ValueError(
                f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run claims "
                "a substitution but names no component."
            )
        counts = Counter(substituted_components)
        duplicates = sorted(name for name, count in counts.items() if count > 1)
        if duplicates:
            raise ValueError(
                f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run names "
                f"the same component more than once: [{', '.join(duplicates)}]."
            )
        observed_names = [
            str(item.get("name", "")) if isinstance(item, dict) else "" for item in observed_components
        ]
        missing = [name for name in substituted_components if name not in observed_names]
        extra = [name for name in observed_names if name not in substituted_components]
        if missing or extra:
            raise ValueError(
                f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run does not "
                f"observe exactly the components it claims to have substituted "
                f"(missing: [{', '.join(missing)}]; unexpected: [{', '.join(extra)}])."
            )
        if len(observed_names) != len(substituted_components):
            raise ValueError(
                f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run claims "
                f"{len(substituted_components)} substituted component(s) but observes {len(observed_names)}."
            )
        if run_outcome == "succeeded":
            wrong_type = [
                item
                for item in observed_components
                if not isinstance(item, dict) or str(item.get("observedType", "")) != "secretstores.kubernetes"
            ]
            if wrong_type:
                details = ", ".join(
                    f"{item.get('name', '')}={item.get('observedType', '')}"
                    if isinstance(item, dict)
                    else str(item)
                    for item in wrong_type
                )
                raise ValueError(
                    f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run "
                    f"records a component whose observed post-patch type is not secretstores.kubernetes: [{details}]."
                )
    else:
        if substituted_components or observed_components:
            raise ValueError(
                f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run states "
                "substitutionPerformed=false while naming substituted components."
            )

    sub_verified = disclosure.get("substitutionVerified")
    if type(sub_verified) is not bool:
        raise ValueError(
            f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run must state "
            "substitutionVerified as a boolean."
        )
    declared_failures = _nonblank_strings(disclosure.get("verificationFailures"))
    declared_residual = _nonblank_strings(disclosure.get("residualVaultComponents"))
    if run_outcome == "failed" and sub_verified and (declared_failures or declared_residual):
        raise ValueError(
            f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run claims "
            f"substitutionVerified=true while recording verification failures [{'; '.join(declared_failures)}] "
            f"or surviving vault-typed components [{', '.join(declared_residual)}]."
        )

    expected_types = sorted(
        {
            str(item.get("observedType", "")) if isinstance(item, dict) else ""
            for item in observed_components
        }
    )
    declared_types = sorted(set(_nonblank_strings(disclosure.get("observedPostPatchTypes"))))
    if expected_types != declared_types:
        raise ValueError(
            f"Production deployment evidence secret-store substitution disclosure on a {run_outcome} run declares "
            f"observedPostPatchTypes [{', '.join(declared_types)}] which disagrees with its own per-component "
            f"record [{', '.join(expected_types)}]."
        )

    return substituted_components


def validate_production_deployment_evidence(
    evidence_directory: Path | str,
    *,
    env: dict[str, str] | None = None,
) -> None:
    evidence_path = Path(evidence_directory).resolve()
    if not evidence_path.is_dir():
        raise ValueError(f"Production deployment evidence directory not found: {evidence_path}")

    for name in REQUIRED_FILES:
        file_path = evidence_path / name
        if not file_path.is_file() or file_path.stat().st_size == 0:
            raise ValueError(f"Required production deployment evidence is missing or empty: {name}")

    try:
        result = json.loads((evidence_path / "verification-result.json").read_text(encoding="utf-8-sig"))
    except ValueError as exc:
        raise ValueError(f"verification-result.json is not valid JSON: {exc}") from exc

    if (
        not isinstance(result, dict)
        or not _is_int(result.get("schemaVersion"))
        or result.get("schemaVersion") != 1
        or result.get("status") not in ("succeeded", "failed")
        or not _is_nonblank_str(result.get("stage"))
    ):
        raise ValueError(
            "verification-result.json does not contain the required schemaVersion, status, and stage contract."
        )
    if result["status"] == "failed" and not _is_nonblank_str(result.get("error")):
        raise ValueError("Failed production deployment evidence must include a redacted terminal error.")
    if result["status"] == "succeeded" and result["stage"] != "required-server-mcp-restored":
        raise ValueError(
            f"Succeeded production deployment evidence must finish at required-server-mcp-restored; "
            f"found '{result['stage']}'."
        )

    last_stage = (evidence_path / "last-stage.txt").read_text(encoding="utf-8-sig").strip()
    if last_stage != result["stage"]:
        raise ValueError(
            f"last-stage.txt '{last_stage}' does not match verification-result.json stage '{result['stage']}'."
        )

    health_files = sorted(
        path for path in evidence_path.iterdir() if path.is_file() and path.name.startswith("health-") and path.name.endswith(".json")
    )
    if not health_files:
        raise ValueError("Production deployment evidence must include at least one authenticated health response.")

    health_records: list[tuple[Path, dict[str, Any]]] = []
    for health_file in health_files:
        try:
            health = json.loads(health_file.read_text(encoding="utf-8-sig"))
        except ValueError as exc:
            raise ValueError(f"Health response evidence '{health_file.name}' is not valid JSON: {exc}") from exc
        if (
            not isinstance(health, dict)
            or not _is_int(health.get("schemaVersion"))
            or health.get("schemaVersion") != 1
            or not _is_nonblank_str(health.get("stage"))
            or health.get("attempt") is None
            or not _is_int(health.get("attempt"))
        ):
            raise ValueError(
                f"Health response evidence '{health_file.name}' does not contain a valid schemaVersion, stage, and attempt."
            )
        if "transcript" not in health or not _is_nonblank_str(health.get("transcript")):
            raise ValueError(
                f"Health response evidence '{health_file.name}' does not contain a non-empty transcript."
            )
        health_records.append((health_file, health))

    last_attempt_by_stage: dict[str, tuple[Path, dict[str, Any]]] = {}
    for record in health_records:
        stage = str(record[1]["stage"])
        if stage not in last_attempt_by_stage or record[1]["attempt"] > last_attempt_by_stage[stage][1]["attempt"]:
            last_attempt_by_stage[stage] = record

    health_status_codes: list[int] = []
    for health_file, health in health_records:
        if result["status"] != "succeeded":
            status_code = health.get("statusCode")
            if _is_int(status_code):
                health_status_codes.append(status_code)
            continue

        if last_attempt_by_stage[str(health["stage"])][0] != health_file:
            continue

        try:
            health_body = json.loads(str(health.get("body", "")))
        except ValueError as exc:
            raise ValueError(
                f"Health response evidence '{health_file.name}' from a succeeded run has an unparsable body: {exc}"
            ) from exc
        status_code = health.get("statusCode")
        if (
            not _is_int(status_code)
            or status_code not in (200, 503)
            or not isinstance(health_body, dict)
            or not _is_nonblank_str(health_body.get("status"))
        ):
            raise ValueError(
                f"Health response evidence '{health_file.name}' does not contain a valid HTTP status and aggregate-health body."
            )
        health_status_codes.append(status_code)

    if result["status"] == "succeeded" and (200 not in health_status_codes or 503 not in health_status_codes):
        raise ValueError(
            "Succeeded production deployment evidence must include both authenticated HTTP 200 and HTTP 503 health responses."
        )

    current_logs = [p for p in evidence_path.iterdir() if p.is_file() and p.name.endswith("-current.log")]
    previous_logs = [p for p in evidence_path.iterdir() if p.is_file() and p.name.endswith("-previous.log")]
    if not current_logs or not previous_logs:
        raise ValueError("Production deployment evidence must include current and previous container log captures.")

    openbao_profile = read_openbao_profile_pins()
    openbao_pinned_image = f"{openbao_profile['imageRepository']}:{openbao_profile['qualificationTag']}"
    substitution_path = evidence_path / "secret-store-substitution.json"
    openbao_bootstrap_path = evidence_path / "openbao-bootstrap.json"

    if result["status"] == "succeeded":
        llm_access_path = evidence_path / "openbao-llm-access.json"
        if not llm_access_path.is_file():
            raise ValueError("Succeeded production deployment evidence must include openbao-llm-access.json.")
        try:
            llm_access = json.loads(llm_access_path.read_text(encoding="utf-8-sig"))
        except ValueError as exc:
            raise ValueError("The OpenBao LLM access evidence is not valid JSON.") from exc

        workloads = llm_access.get("workloads") if isinstance(llm_access, dict) else None
        server_llm = workloads.get("memories") if isinstance(workloads, dict) else None
        mcp_llm = workloads.get("memories-mcp") if isinstance(workloads, dict) else None
        server_obs_raw = server_llm.get("observations") if isinstance(server_llm, dict) else None
        mcp_obs_raw = mcp_llm.get("observations") if isinstance(mcp_llm, dict) else None
        server_obs = (
            [item for item in server_obs_raw if not (isinstance(item, str) and _TIMESTAMP_RE.match(item))]
            if isinstance(server_obs_raw, list)
            else []
        )
        mcp_obs = (
            [item for item in mcp_obs_raw if not (isinstance(item, str) and _TIMESTAMP_RE.match(item))]
            if isinstance(mcp_obs_raw, list)
            else []
        )

        valid_llm = (
            isinstance(llm_access, dict)
            and len(llm_access) == 6
            and _is_int(llm_access.get("schemaVersion"))
            and llm_access.get("schemaVersion") == 1
            and llm_access.get("component") == "llm-openai"
            and llm_access.get("store") == "secretstore"
            and llm_access.get("secret") == "llm-secret"
            and llm_access.get("field") == "OPENAI_API_KEY"
            and isinstance(workloads, dict)
            and len(workloads) == 2
            and isinstance(server_llm, dict)
            and len(server_llm) == 2
            and isinstance(mcp_llm, dict)
            and len(mcp_llm) == 2
            and isinstance(server_llm.get("pod"), str)
            and _SERVER_POD_RE.match(server_llm["pod"]) is not None
            and isinstance(mcp_llm.get("pod"), str)
            and _MCP_POD_RE.match(mcp_llm["pod"]) is not None
            and isinstance(server_obs_raw, list)
            and isinstance(mcp_obs_raw, list)
            and len(server_obs) == 2
            and len(mcp_obs) == 1
            and isinstance(server_obs[0], str)
            and _SERVER_OBS_0_RE.match(server_obs[0]) is not None
            and server_obs[1] == _SERVER_OBS_1
            and isinstance(mcp_obs[0], str)
            and _MCP_OBS_0_RE.match(mcp_obs[0]) is not None
        )
        if not valid_llm:
            raise ValueError(
                "The OpenBao LLM access evidence must confirm workload retrieval, missing-version rejection, and MCP scope denial."
            )

        if not substitution_path.is_file():
            raise ValueError(
                "Production deployment evidence must disclose the verification-scoped secret-store substitution "
                "(secret-store-substitution.json is missing). A succeeded run always writes this record, including "
                "when no substitution was performed."
            )
        if not openbao_bootstrap_path.is_file():
            raise ValueError(
                "Production deployment evidence must disclose disposable OpenBao bootstrap (openbao-bootstrap.json is missing)."
            )
        try:
            openbao_bootstrap = json.loads(openbao_bootstrap_path.read_text(encoding="utf-8-sig"))
        except ValueError as exc:
            raise ValueError(
                f"Production deployment evidence OpenBao bootstrap disclosure is not parsable JSON: {exc}"
            ) from exc
        assert_openbao_bootstrap_succeeded_shape(openbao_bootstrap, openbao_pinned_image)

        try:
            substitution = json.loads(substitution_path.read_text(encoding="utf-8-sig"))
        except ValueError as exc:
            raise ValueError(
                f"Production deployment evidence secret-store substitution disclosure is not parsable JSON: {exc}"
            ) from exc

        if isinstance(substitution, dict) and type(substitution.get("substitutionPerformed")) is bool and substitution["substitutionPerformed"]:
            raise ValueError(
                "Succeeded production deployment evidence must not substitute OpenBao-backed secret stores with "
                "secretstores.kubernetes; disposable OpenBao staging is required."
            )

        assert_substitution_disclosure_shape(substitution, "succeeded")
        if type(substitution.get("substitutionVerified")) is not bool or not substitution["substitutionVerified"]:
            raise ValueError(
                "Production deployment evidence secret-store substitution disclosure on a succeeded run must state substitutionVerified=true."
            )
        verification_failures = _nonblank_strings(substitution.get("verificationFailures"))
        if verification_failures:
            raise ValueError(
                "Production deployment evidence secret-store substitution disclosure on a succeeded run records "
                f"verification failures: [{'; '.join(verification_failures)}]."
            )
        residual_vault = _nonblank_strings(substitution.get("residualVaultComponents"))
        if residual_vault:
            raise ValueError(
                "Production deployment evidence secret-store substitution disclosure on a succeeded unmodified run "
                f"records unexpected residual vault-typed components: [{', '.join(residual_vault)}]."
            )
        if not substitution["substitutionPerformed"]:
            assert_verified_vault_components(substitution, "succeeded")
            print(
                "Secret-store substitution disclosure records substitutionPerformed=false; "
                "the run applied the production secret stores unmodified."
            )
    else:
        if openbao_bootstrap_path.is_file():
            try:
                failed_bootstrap = json.loads(openbao_bootstrap_path.read_text(encoding="utf-8-sig"))
            except ValueError as exc:
                raise ValueError(
                    f"Production deployment evidence OpenBao bootstrap disclosure is not parsable JSON: {exc}"
                ) from exc
            assert_openbao_bootstrap_failed_run_claims(failed_bootstrap)

        if substitution_path.is_file():
            try:
                failed_substitution = json.loads(substitution_path.read_text(encoding="utf-8-sig"))
            except ValueError as exc:
                raise ValueError(
                    f"Production deployment evidence secret-store substitution disclosure is not parsable JSON: {exc}"
                ) from exc
            assert_substitution_disclosure_shape(failed_substitution, "failed")

    environ = os.environ if env is None else env
    secret_canaries = list(STATIC_SECRET_CANARIES)
    for var_name in ("HEXALITH_ZOT_USERNAME", "HEXALITH_ZOT_API_KEY"):
        val = environ.get(var_name, "")
        if val and val.strip():
            secret_canaries.append(val)

    for entry in sorted(evidence_path.iterdir()):
        if not entry.is_file():
            continue
        content = entry.read_text(encoding="utf-8-sig", errors="replace")
        for secret in secret_canaries:
            if secret in content:
                raise ValueError(
                    f"Production deployment evidence '{entry.name}' contains an unredacted secret canary."
                )

    print(f"Validated production deployment evidence at {evidence_path}.")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Validate production deployment verification evidence.")
    parser.add_argument("--evidence-directory", required=True)
    args = parser.parse_args(argv)
    validate_production_deployment_evidence(args.evidence_directory)
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as exc:
        print(f"Production deployment evidence validation failed: {exc}", file=sys.stderr)
        raise SystemExit(1)
