#!/usr/bin/env python3
"""Render the production Kubernetes deployment overlay with validated release image tags."""

from __future__ import annotations

import argparse
import re
import subprocess
import sys
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parent.parent
_SEMVER_TAG_RE = re.compile(r"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$")
_SECRET_KIND_RE = re.compile(r"(?m)^kind:\s+Secret\s*$")
_DEFAULT_SERVER_IMAGE = "registry.hexalith.com/memories:0.0.0"
_DEFAULT_MCP_IMAGE = "registry.hexalith.com/memories-mcp:0.0.0"
_DEFAULT_ACCESS_TELEMETRY_IMAGE = "registry.hexalith.com/memories-access-telemetry:0.0.0"
_DEFAULT_ACCESS_TELEMETRY_CLOCK_IMAGE = "registry.hexalith.com/memories-access-telemetry-clock:0.0.0"


def render_production_deployment(
    *,
    version: str,
    server_image: str,
    mcp_image: str,
    access_telemetry_image: str,
    access_telemetry_clock_image: str,
    output_path: Path | str,
    repo_root: Path = REPO_ROOT,
) -> Path:
    if not _SEMVER_TAG_RE.match(version):
        raise ValueError(
            f"Version '{version}' is not a valid image-taggable semantic version (build metadata '+meta' is not allowed)."
        )

    overlay = repo_root / "deploy" / "kubernetes" / "overlays" / "production"
    resolved_output = Path(output_path)
    if not resolved_output.is_absolute():
        resolved_output = repo_root / resolved_output

    completed = subprocess.run(
        ["kubectl", "kustomize", str(overlay)],
        text=True,
        capture_output=True,
        check=False,
    )
    if completed.returncode != 0:
        raise RuntimeError(f"kubectl kustomize failed: {completed.stderr}")
    if completed.stderr.strip():
        print(f"WARNING: kubectl kustomize emitted warnings: {completed.stderr.strip()}", file=sys.stderr)

    rendered = completed.stdout
    if rendered.count(_DEFAULT_SERVER_IMAGE) != 1:
        raise ValueError("Rendered deployment must contain exactly one Server image placeholder.")
    if rendered.count(_DEFAULT_MCP_IMAGE) != 1:
        raise ValueError("Rendered deployment must contain exactly one MCP image placeholder.")
    if rendered.count(_DEFAULT_ACCESS_TELEMETRY_IMAGE) != 1:
        raise ValueError("Rendered deployment must contain exactly one access-telemetry image placeholder.")
    if rendered.count(_DEFAULT_ACCESS_TELEMETRY_CLOCK_IMAGE) != 1:
        raise ValueError("Rendered deployment must contain exactly one access-telemetry-clock image placeholder.")

    expected_suffix = f":{version}"
    supplied_images = {
        "ServerImage": server_image,
        "McpImage": mcp_image,
        "AccessTelemetryImage": access_telemetry_image,
        "AccessTelemetryClockImage": access_telemetry_clock_image,
    }
    if any(not value.endswith(expected_suffix) for value in supplied_images.values()):
        raise ValueError(
            f"All release image references must end with the semantic-release version '{expected_suffix}'."
        )

    base_repository = server_image[: -len(expected_suffix)]
    expected_suffixes = {
        "McpImage": "-mcp",
        "AccessTelemetryImage": "-access-telemetry",
        "AccessTelemetryClockImage": "-access-telemetry-clock",
    }
    for param_name, repo_suffix in expected_suffixes.items():
        supplied = supplied_images[param_name]
        repository = supplied[: -len(expected_suffix)]
        expected_repository = f"{base_repository}{repo_suffix}"
        if repository != expected_repository:
            raise ValueError(
                f"-{param_name} must reference repository '{expected_repository}', but names '{repository}'."
            )

    distinct_images = set(supplied_images.values())
    if len(distinct_images) != len(supplied_images):
        raise ValueError(
            f"All four release image references must be distinct; found {len(distinct_images)} unique value(s)."
        )

    rendered = rendered.replace(_DEFAULT_SERVER_IMAGE, server_image)
    rendered = rendered.replace(_DEFAULT_MCP_IMAGE, mcp_image)
    rendered = rendered.replace(_DEFAULT_ACCESS_TELEMETRY_IMAGE, access_telemetry_image)
    rendered = rendered.replace(_DEFAULT_ACCESS_TELEMETRY_CLOCK_IMAGE, access_telemetry_clock_image)

    if _SECRET_KIND_RE.search(rendered):
        raise ValueError("Production deployment render must not contain literal Kubernetes Secret resources.")

    resolved_output.parent.mkdir(parents=True, exist_ok=True)
    resolved_output.write_text(rendered, encoding="utf-8")
    print(f"Rendered production deployment {resolved_output} with all release image tags at {version}.")
    return resolved_output


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Render production Kubernetes deployment manifest.")
    parser.add_argument("--version", required=True)
    parser.add_argument("--server-image", required=True)
    parser.add_argument("--mcp-image", required=True)
    parser.add_argument("--access-telemetry-image", required=True)
    parser.add_argument("--access-telemetry-clock-image", required=True)
    parser.add_argument("--output-path", required=True)
    args = parser.parse_args(argv)
    render_production_deployment(
        version=args.version,
        server_image=args.server_image,
        mcp_image=args.mcp_image,
        access_telemetry_image=args.access_telemetry_image,
        access_telemetry_clock_image=args.access_telemetry_clock_image,
        output_path=args.output_path,
    )
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as exc:
        print(f"Production deployment render failed: {exc}", file=sys.stderr)
        raise SystemExit(1)
