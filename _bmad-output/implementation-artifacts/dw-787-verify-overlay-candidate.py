#!/usr/bin/env python3
"""Verify the unapplied DW-787 patch with local Kustomize only."""

from copy import deepcopy
from hashlib import sha256
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

import yaml


ROOT = Path(__file__).resolve().parents[2]
BASELINE = "8ad4d436235369db1f4bb2c6b3d4a82fdf911a38"
PATCH = Path(__file__).with_name("dw-787-overlay-candidate.patch")
BASE = "deploy/kubernetes/base"
QUALIFICATION = "deploy/kubernetes/overlays/qualification"
PRODUCTION = "deploy/kubernetes/overlays/production"
SIDECAR = "ghcr.io/dapr/daprd:1.19.2@sha256:7839fbb66d4be24ec52e347bec2dca66a91bef3079d8c8d57676f6d3ef92654f"
WORKLOADS = ("memories", "memories-mcp", "memories-access-telemetry", "memories-access-telemetry-clock")
RESIDUE = {
    "memories-dapr-secret-reader": {
        "llm-secret", "google-embedding-api-key", "memories-embedding-client-secret", "access-telemetry-marker-key",
    },
    "memories-access-telemetry-secret-reader": {"access-telemetry-marker-key"},
}
REMOVED_NAMES = set().union(*RESIDUE.values())


def render(root, path):
    return subprocess.run(
        ["kubectl", "kustomize", path], cwd=root, capture_output=True, check=True, timeout=30
    ).stdout


def objects(rendered):
    items = list(yaml.safe_load_all(rendered))
    result = {
        (item["apiVersion"], item["kind"], item["metadata"].get("namespace"), item["metadata"]["name"]): item
        for item in items
    }
    if len(result) != len(items):
        raise ValueError("duplicate resource identity")
    return result


def secret_references(node):
    if isinstance(node, dict):
        for key, value in node.items():
            if key in {"secretKeyRef", "secretRef", "secret"} and isinstance(value, dict):
                yield from (value[name] for name in ("name", "secretName") if isinstance(value.get(name), str))
            elif key == "secretName" and isinstance(value, str):
                yield value
            elif key == "imagePullSecrets":
                yield from (item["name"] for item in value)
            yield from secret_references(value)
    elif isinstance(node, list):
        for item in node:
            yield from secret_references(item)


def unapproved_consumers(manifests):
    vault_type = "secretstores.hashicorp.vault"
    vault_stores = {
        (namespace, name) for (_, kind, namespace, name), obj in manifests.items()
        if kind == "Component" and obj["spec"].get("type") == vault_type
    }
    return {
        (kind, name, reference)
        for (_, kind, namespace, name), obj in manifests.items()
        if kind != "Component" or (namespace, obj.get("auth", {}).get("secretStore")) not in vault_stores
        for reference in REMOVED_NAMES.intersection(secret_references(obj))
    }


class CandidateTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        workspace = Path(directory.name)
        self.baseline = workspace / "baseline"
        self.baseline.mkdir()
        self.candidate = workspace / "candidate"
        archive = workspace / "baseline.tar"
        subprocess.run(["git", "archive", f"--output={archive}", BASELINE, "deploy/kubernetes"],
                       cwd=ROOT, check=True, timeout=15)
        subprocess.run(["tar", "-xf", str(archive)], cwd=self.baseline, check=True, timeout=15)
        shutil.copytree(self.baseline, self.candidate)
        for flags in (["--check"], []):
            subprocess.run(
                ["git", "apply", *flags, str(PATCH)], cwd=self.candidate, check=True, timeout=15
            )

    def test_base_and_qualification_change_only_the_ten_intended_objects(self):
        for path in (BASE, QUALIFICATION):
            with self.subTest(path=path):
                original = objects(render(self.baseline, path))
                expected = deepcopy(original)
                index = {key[:2] + key[3:]: key for key in expected}
                self.assertEqual(len(expected), len(index))
                for workload in WORKLOADS:
                    deployment = expected[index["apps/v1", "Deployment", workload]]
                    annotations = deployment["spec"]["template"]["metadata"]["annotations"]
                    annotations["dapr.io/sidecar-image"] = SIDECAR
                    config = expected[index["dapr.io/v1alpha1", "Configuration", annotations["dapr.io/config"]]]
                    scopes = config["spec"]["secrets"]["scopes"]
                    self.assertFalse(any(scope["storeName"] == "kubernetes" for scope in scopes))
                    scopes.append({"storeName": "kubernetes", "defaultAccess": "deny"})
                for name, residues in RESIDUE.items():
                    role = expected[index["rbac.authorization.k8s.io/v1", "Role", name]]
                    rule, = role["rules"]
                    self.assertLessEqual(residues, set(rule["resourceNames"]))
                    self.assertIn("openbao-access-telemetry-bootstrap", rule["resourceNames"])
                    rule["resourceNames"] = [value for value in rule["resourceNames"] if value not in residues]
                rendered = render(self.candidate, path)
                result = objects(rendered)
                self.assertEqual(expected, result)
                self.assertEqual(10, sum(result[key] != original[key] for key in original))
                self.assertEqual(set(), unapproved_consumers(result))
                print(f"{path}: {sha256(rendered).hexdigest()}", flush=True)

    def test_kubernetes_reference_is_not_confused_with_a_vault_key(self):
        manifests = objects(render(self.candidate, QUALIFICATION))
        server = next(item for key, item in manifests.items() if key[1] == "Deployment" and key[3] == "memories")
        server["spec"]["template"]["spec"]["containers"][0]["env"].append({
            "name": "SYNTHETIC", "valueFrom": {"secretKeyRef": {"name": "llm-secret", "key": "key"}},
        })
        self.assertEqual({("Deployment", "memories", "llm-secret")}, unapproved_consumers(manifests))

    def test_production_renders_byte_identically(self):
        rendered = render(self.candidate, PRODUCTION)
        self.assertEqual(render(self.baseline, PRODUCTION), rendered)
        print(f"{PRODUCTION}: {sha256(rendered).hexdigest()} (unchanged)", flush=True)

    def test_reordered_residue_grants_fail_closed(self):
        file = self.candidate / BASE / "service-accounts-rbac.yaml"
        original = list(yaml.safe_load_all(file.read_text()))
        controls = [(role, residue, (BASE, QUALIFICATION))
                    for role, residues in RESIDUE.items() for residue in sorted(residues)]
        controls.append(("memories-dapr-secret-reader", "openbao-access-telemetry-bootstrap", (PRODUCTION,)))
        for role, target, paths in controls:
            manifests = deepcopy(original)
            reader, = [item for item in manifests if item["kind"] == "Role" and item["metadata"]["name"] == role]
            names = reader["rules"][0]["resourceNames"]
            guarded = names.index(target)
            unrelated = names.index("app-api-token")
            names[guarded], names[unrelated] = names[unrelated], names[guarded]
            file.write_text(yaml.safe_dump_all(manifests, sort_keys=False))
            for path in paths:
                with self.subTest(path=path, role=role, target=target):
                    with self.assertRaises(subprocess.CalledProcessError) as error:
                        render(self.candidate, path)
                    self.assertIn(b"test failed", error.exception.stderr)


if __name__ == "__main__":
    client = json.loads(subprocess.check_output(["kubectl", "version", "--client", "-o", "json"], timeout=15))
    print(f"Baseline {BASELINE}; kubectl {client['clientVersion']['gitVersion']}; "
          f"Kustomize {client['kustomizeVersion']}", flush=True)
    unittest.main()
