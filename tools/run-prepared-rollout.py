#!/usr/bin/env python3
"""Run disposable production rollout and evidence validation using shared prepared OCI inputs."""

from __future__ import annotations

import json
import os
import subprocess
import sys
from pathlib import Path


REQUIRED_OCI_IDS = (
    "server",
    "mcp",
    "access-telemetry",
    "access-telemetry-clock",
    "domain-service",
)
DEPLOY_OCI_IDS = (
    "server",
    "mcp",
    "access-telemetry",
    "access-telemetry-clock",
)
EXPECTED_PLATFORMS = ["linux/amd64", "linux/arm64"]
PREPARED_IMAGE_VERSION = "0.0.0"
DAPR_RUNTIME_VERSION = "1.19.1"
EVIDENCE_DIRECTORY = "artifacts/production-deployment-verification"


def _require_prepared_inputs() -> tuple[dict[str, dict], dict]:
    receipt = os.environ.get("HEXALITH_PREPARED_INPUTS_RECEIPT", "")
    if not receipt or not Path(receipt).is_file():
        raise RuntimeError("HEXALITH_PREPARED_INPUTS_RECEIPT must reference an existing verified receipt file")

    raw_oci = os.environ.get("HEXALITH_PREPARED_OCI", "")
    if not raw_oci:
        raise RuntimeError("HEXALITH_PREPARED_OCI is required")
    oci = json.loads(raw_oci)
    if not isinstance(oci, dict):
        raise RuntimeError("HEXALITH_PREPARED_OCI must be a JSON object")

    for image_id in REQUIRED_OCI_IDS:
        entry = oci.get(image_id)
        if not isinstance(entry, dict):
            raise RuntimeError(f"HEXALITH_PREPARED_OCI missing required image id: {image_id}")
        if entry.get("platforms") != EXPECTED_PLATFORMS:
            raise RuntimeError(f"prepared image {image_id} platforms mismatch: {entry.get('platforms')!r}")
        oci_archive = entry.get("oci", "")
        if not isinstance(oci_archive, str) or not Path(oci_archive).is_file():
            raise RuntimeError(f"prepared OCI archive missing for {image_id}: {oci_archive!r}")
        if image_id in DEPLOY_OCI_IDS:
            docker_archive = entry.get("dockerAmd64", "")
            if not isinstance(docker_archive, str) or not Path(docker_archive).is_file():
                raise RuntimeError(f"prepared dockerAmd64 archive missing for {image_id}: {docker_archive!r}")

    raw_rollout = os.environ.get("HEXALITH_ROLLOUT_IMAGES", "")
    if not raw_rollout:
        raise RuntimeError("HEXALITH_ROLLOUT_IMAGES is required")
    rollout = json.loads(raw_rollout)
    if not isinstance(rollout, dict) or not isinstance(rollout.get("nodeImage"), str) or not rollout["nodeImage"]:
        raise RuntimeError("HEXALITH_ROLLOUT_IMAGES must include non-empty nodeImage")

    return oci, rollout


def main() -> int:
    oci, rollout = _require_prepared_inputs()
    verify = subprocess.run(
        [
            "pwsh",
            "-NoLogo",
            "-NoProfile",
            "-NonInteractive",
            "-File",
            "./tools/verify-production-deployment.ps1",
            "-ServerArchive",
            oci["server"]["dockerAmd64"],
            "-McpArchive",
            oci["mcp"]["dockerAmd64"],
            "-AccessTelemetryArchive",
            oci["access-telemetry"]["dockerAmd64"],
            "-AccessTelemetryClockArchive",
            oci["access-telemetry-clock"]["dockerAmd64"],
            "-Version",
            PREPARED_IMAGE_VERSION,
            "-DaprRuntimeVersion",
            DAPR_RUNTIME_VERSION,
            "-KindNodeImage",
            rollout["nodeImage"],
            "-EvidenceDirectory",
            EVIDENCE_DIRECTORY,
        ],
        check=False,
    )
    validate = subprocess.run(
        [
            "pwsh",
            "-NoLogo",
            "-NoProfile",
            "-NonInteractive",
            "-File",
            "./tools/validate-production-deployment-evidence.ps1",
            "-EvidenceDirectory",
            EVIDENCE_DIRECTORY,
        ],
        check=False,
    )
    if verify.returncode != 0:
        return verify.returncode
    return validate.returncode


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as exc:
        print(f"Prepared rollout verification failed: {exc}", file=sys.stderr)
        raise SystemExit(1)
