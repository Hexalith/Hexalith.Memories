#!/usr/bin/env python3
"""Replay the DW-812 archive contract proof, without publishing or using credentials.

Run with: run-with-temp python3 _bmad-output/implementation-artifacts/dw-812-builds-archive-parity.py
Requires the repository's recorded Builds checkout, PowerShell and kubectl.
"""

import json
from pathlib import Path
import subprocess
import sys
import tempfile
from unittest.mock import patch


ROOT = Path(__file__).resolve().parents[2]
BUILDS = ROOT / "references/Hexalith.Builds"
REPOSITORY = "Hexalith/Hexalith.Memories"
VERSION = "0.0.987"
REFUSAL = "release inventory and artifact payload disagree"


def revision(directory, ref):
    return subprocess.check_output(
        ["git", "rev-parse", "--verify", ref], cwd=directory, text=True, timeout=15
    ).strip()


def require_clean_inputs(directory, *paths):
    status = subprocess.check_output(
        ["git", "status", "--porcelain=v1", "--untracked-files=all", "--", *paths],
        cwd=directory, timeout=15,
    )
    if status:
        raise ValueError(f"{directory.name} proof inputs differ from the recorded revision")


def render(path, images):
    bindings = {
        "ServerImage": "server",
        "McpImage": "mcp",
        "AccessTelemetryImage": "access-telemetry",
        "AccessTelemetryClockImage": "access-telemetry-clock",
    }
    args = [
        "pwsh", "-NoLogo", "-NoProfile", "-File", str(ROOT / "tools/render-production-deployment.ps1"),
        "-Version", VERSION, "-OutputPath", str(path),
    ]
    for parameter, name in bindings.items():
        args += ["-" + parameter, f"registry.hexalith.com/{images[name]}:{VERSION}"]
    subprocess.run(args, cwd=ROOT, check=True, timeout=60)
    return path.read_bytes()


def prove(workspace):
    source_sha = revision(ROOT, "HEAD")
    builds_sha = revision(BUILDS, "HEAD")
    if builds_sha != revision(ROOT, "HEAD:references/Hexalith.Builds"):
        raise ValueError("Builds checkout does not match the recorded gitlink")
    require_clean_inputs(BUILDS, "Github/lib")
    require_clean_inputs(ROOT, "tools/release-packages.json", "tools/release-containers.json",
                         "tools/render-production-deployment.ps1", "deploy/kubernetes")

    # Import the candidate shared contract, not the legacy publisher that Memories deploys today.
    sys.dont_write_bytecode = True
    sys.path.insert(0, str(BUILDS / "Github/lib/tests"))
    import test_release_draft as draft
    import test_release_oci as oci
    from oci_archive import combine_archives, inspect_archive
    from release_draft import artifact_inventory
    from release_state import ReleaseError

    packages = json.loads((ROOT / "tools/release-packages.json").read_text())["packages"]
    platforms = json.loads((ROOT / "tools/release-containers.json").read_text())
    images = {item["name"]: item["repository"] for item in platforms["images"]}
    if len(packages) != 10 or len(images) != 5 or platforms["platforms"] != ["linux/amd64", "linux/arm64"]:
        raise ValueError("Memories release inventory changed; update the proof before reuse")
    deployment = render(workspace / "hexalith-memories-production.yaml", images)

    manifest = {"sha": source_sha, "version": VERSION, "packages": [], "containers": []}
    members = {}
    with patch.object(draft, "REPOSITORY", REPOSITORY):
        for item in packages:
            name = item["id"]
            path = f"packages/{name}.{VERSION}.nupkg"
            manifest["packages"].append({"id": name, "path": path})
            members[path] = draft.package(source_sha, package_id=name, version=VERSION)

    sources = []
    with patch.object(oci, "SHA", source_sha), patch.object(oci, "REPOSITORY", REPOSITORY):
        for platform in platforms["platforms"]:
            operating_system, architecture = platform.split("/")
            archive = workspace / f"{architecture}.tar"
            oci.sdk_archive(archive, architecture, version=VERSION)
            sources.append((archive, {"os": operating_system, "architecture": architecture}))
    for name in images.values():
        archive = workspace / f"{name}.tar"
        combine_archives(sources, archive, revision=source_sha, version=VERSION,
                         repository=REPOSITORY, name=name)
        inspect_archive(archive, revision=source_sha, version=VERSION, repository=REPOSITORY,
                        name=name, platforms=platforms["platforms"])
        path = f"containers/{name}.tar"
        manifest["containers"].append({"name": name, "path": path})
        members[path] = archive.read_bytes()

    archive_members = [("release-manifest.json", json.dumps(manifest)), *members.items()]

    def inspect(entries, files):
        payload = draft.zip_bytes(entries)
        # Recompute the digest even for negative cases to exercise inventory, not transport integrity.
        return artifact_inventory(payload, sha=source_sha, version=VERSION, digest=draft.digest(payload),
                                  repository=REPOSITORY, files=files)

    files = {}
    observed = inspect(archive_members, files)
    expected = {"packages": sorted(item["id"] for item in packages), "containers": sorted(images.values())}
    if observed != expected or files != members:
        raise AssertionError("Positive control did not expose all original package and OCI bytes")
    print(f"Memories {source_sha}; candidate shared Builds contract {builds_sha}")
    print("Positive: ten package IDs and five two-platform OCI images accepted without byte changes.")

    # The real bundle and receipt are failure artifacts, not ordinary shared ZIP members.
    receipt = json.dumps({
        "path": "release-recovery-bundle.tar.gz", "sha256": "0" * 64, "result": "recoverable",
    }).encode()
    for extra in (
        ("hexalith-memories-production.yaml", deployment),
        ("release-recovery-bundle.tar.gz.sha256.json", receipt),
    ):
        files = {}
        try:
            inspect([*archive_members, extra], files)
        except ReleaseError as error:
            if str(error) != REFUSAL or files:
                raise AssertionError(f"Unexpected result for {extra[0]}") from error
        else:
            raise AssertionError(f"Unexpected acceptance for {extra[0]}")
        print(f"Negative: {extra[0]} refused ({REFUSAL}); no files exposed.")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(prefix="dw-812-") as directory:
        prove(Path(directory))
