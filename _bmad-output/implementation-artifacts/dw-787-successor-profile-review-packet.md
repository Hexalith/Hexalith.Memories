# DW-787 successor profile review packet

**Inactive, 2026-12-04.** Platform Operations and the Memories Maintainer can reproduce the proposed Dapr 1.19.2 overlay hardening offline. This packet is not a successor profile, a target selection, an apply authorization, or qualification evidence. Keep the active manifests and PG-ONPREM-2 selectors unchanged. DW-787 remains open. See the [Base and Qualification pre-apply decision](../../docs/operations/openbao.md#base-and-qualification-pre-apply-decision-dw-787).

## Exact source and render receipts

- **Review source revision** `df7ba4825a74577587345db577bf92b3fef8b475`. The [existing verifier](dw-787-verify-overlay-candidate.py) uses `8ad4d436235369db1f4bb2c6b3d4a82fdf911a38`. The two revisions have no `deploy/kubernetes` differences. The [candidate patch](dw-787-overlay-candidate.patch) SHA-256 is `55833fa2861100f38ec7f7436d9d47df47dd7de04ff3ff0cf8ad23a8ccdcac17`. The verifier SHA-256 is `7f038ecb7ca28774f63960b15fb2be95ae7ba6ec814f13e84611b0498ecf1609`.
- **Comparison authority** The unchanged [2026-10-16 isolated-target PG-ONPREM-2 manifest](../../docs/operations/qualification/pg2-kvm-approved-profile-2026-10-16.json) has canonical profile SHA-256 `95aa36e8aba8d9914566f6df894c33098739251040dd0cc4b2917f76a994ccdb`. It identifies the prior Dapr 1.18.1 profile, not a 1.19.2 approval. The [earlier October byte proposal](../planning-artifacts/c1-security-prerequisites-2026-10-04/adoption.md) is historical reference only.

The inputs below are SHA-256 over exact file bytes. “Unpatched” means the review revision and “patched” means that revision plus the candidate in scratch. These are all changed source files and all approval mismatches found across the guard's 16 inputs.

| Repository path | Immutable PG-ONPREM-2 | Unpatched | Patched, proposed only |
| --- | --- | --- | --- |
| `deploy/kubernetes/base/kustomization.yaml` | Not a direct byte input to the current guard | `cbf0ed00d586c4312b16f57444a562e91b82f9aec0bfb6f3e909b0f54101845d` | `88f6ba2f420b6805e9ffbeff5fd4e1ff09a121f350dc5013719ce4af67ca5126` |
| `deploy/kubernetes/overlays/production/kustomization.yaml` | `f1ec26757295a6da23f1f165453bbb023cae935b9dcdd7000596a0e512913c4a` | `f0951d6fe299010e47d12555abd1b4679ad9441cd106d2e5365fe5e512b72d78` | `93b33d82a2bec86db5e187a5b28e96f7b44f8e75cdba43a57f8a2d3928ac8128` |
| `deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml` | `0c2b4b836d14be457ab8ccc79a534cd9997193f9c7b10f3d11b8b100a8b40ab2` | `c2e002c81951672e13a2776d0b12eb514f4ecbcb7d7fd917bc51d82b1b734cc9` | `c2e002c81951672e13a2776d0b12eb514f4ecbcb7d7fd917bc51d82b1b734cc9` |

Both Production files already differed from approval before DW-787. The current-profile guard exits 1 on the unpatched tree with `approved PG-ONPREM-2 input drifted: deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml`. The patched tree refuses on that same file. The candidate does not touch it and further changes the already-drifted Production Kustomization by relocating common hardening and reindexing the Production-only bootstrap grant removal. The other 14 guard inputs match the immutable profile on both trees, including the reporter, which can match its approved bytes and still be incompatible with 1.19.2.

| Local `kubectl kustomize` stdout | Unpatched SHA-256 | Patched SHA-256 |
| --- | --- | --- |
| Base | `1b8faf1ef6ec2c27fc72a1b3ef48cd589bd2f2775ce4691a87e730f968a73df1` | `04839f363542c3f8f410a4f6b64966116dbb6632c9a0ded0faf4b9f04d28a86d` |
| Qualification | `99062a34a7503096a32278e8576ce7bd5ef7930f5e856ef8a6a901445bd1ae18` | `b89cfc77d29b14f459f04bf9894a7fa78fab7f258f0cb9cd4b2d9666f9efd2e9` |
| Production | `6a8cede0f438b79de863057f585171cec51e1ed8f003a82b4dd92ac3543b2c65` | `6a8cede0f438b79de863057f585171cec51e1ed8f003a82b4dd92ac3543b2c65` |

The verifier passed 4/4 with kubectl v1.36.1 and Kustomize v5.8.1. Base and Qualification each change exactly ten objects: four Deployment sidecar annotations, four Configuration deny scopes for the built-in Kubernetes store, and the two Roles with guarded residue grant removals. Both telemetry components (`access-telemetry-secrets` and `access-telemetry-config`) retain the `memories` scope, the memories Role retains `openbao-access-telemetry-bootstrap`, and the replicas and remaining object fields are unchanged. The verifier distinguishes Kubernetes Secret references from Vault keys and rejects reordered grant entries. Production stdout is byte-identical to the **unpatched review revision**. That does not make the Production source bytes equal to the old approval and says nothing about a live Production deployment.

## Runtime identity and unresolved evidence

The candidate's verified source identity is the sidecar OCI index reference `ghcr.io/dapr/daprd:1.19.2@sha256:7839fbb66d4be24ec52e347bec2dca66a91bef3079d8c8d57676f6d3ef92654f`. It applies to the four workload templates only. The previous profile's exact reference is `ghcr.io/dapr/daprd:1.18.1@sha256:b7f7d296f01f0b4b82bf3c5f087ecf26165ce08caf3e87f94b8c72b9e11873f8` with linux/amd64 child `sha256:edbe3fc30d7efc90869411666fd03b70bb89eafed382bb37ff9a6de2fcab914b`. Neither the 1.19.2 index nor the retained 1.18.1 child identifies the candidate's platform image on an isolated target.

| Existing path | Why it is incompatible as written | Evidence required before successor use |
| --- | --- | --- |
| [Qualification physical-evidence reporter](../../deploy/kubernetes/overlays/qualification/physical-evidence-reporter-job.yaml) | The suspended Job `access-telemetry-physical-evidence-reporter` still renders the exact 1.18.1 reference above. Its app ID is `access-telemetry-adapter` and it selects `memories-access-telemetry-config`. A hardened Configuration and upgraded Deployment pins do not change the Job's sidecar. The reporter image `registry.hexalith.com/memories-access-telemetry:0.0.0` and evidence ConfigMap are placeholders. | Bind the successor Job and evidence ConfigMap to exact source/render bytes and the new profile. Replace the placeholder with the approved reporter/lifecycle image digest and bind its actual evidence payload. On a separately authorized run, prove the admitted reporter Pod's app ID, Configuration, daprd imageID/platform manifest and runtime version match the successor, and bind the actual reporter image and physical evidence to that same run. |
| [Historical functional target helper](../../tools/access_telemetry_functional_target.py) | `_render` overwrites the candidate sidecar pin with the same exact 1.18.1 reference for `memories`, `memories-access-telemetry` and `memories-access-telemetry-clock`. It excludes MCP and the reporter. `_complete_config` derives guest Helm values and loaded images from the [closed 1.18.1 asset catalog](../../tools/access_telemetry_functional_retention.py), including chart SHA-256 `d518bd2e2f783c5b38b7a644596426fd278449e9cd74acf4a37be213e8812e7b`. The current functional-retention CLI does not dispatch this historical helper. | Identify the supported successor runner first. If reusing this logic, evidence its exact revised source, generated guest and Helm values, workload inventory and final rendered pins, chart bytes and all imported image digests. Verify both the infrastructure catalog and the post-render workload overrides. Require admitted sidecar/control-plane runtime readback on the separately approved target. This helper's existing outputs do not cover the full Qualification render. |

The currently dispatched G4 `functional-retention` run is a separate path. Its [module manifest](../../module/hexalith.module-manifest.v2.json) declares `daprRuntimeVersion: 1.18.1`, the [CLI](../../tools/verify-access-telemetry-lifecycle.py) dispatches `run_selected_platform_retention`, and the [consumer](../../tools/access_telemetry_functional_retention.py) requires a 1.18.1 selection and the same exact 1.18.1 image reference above in the observed profile. It is local functional evidence with `qualificationCredit: false`, not a 1.19.2 or PG-ONPREM-2 qualification route.

Platform Operations still needs to supply authenticated 1.19.2 registry evidence for the selected architecture (linux/amd64 if retained), linking the sidecar index to its platform manifest. Bind the Dapr chart version, archive digest and exact values/render plus operator, sentry, injector, placement and scheduler image references, index/manifest digests and observed imageIDs on the selected target. Match each applicable application's admitted daprd imageID and reported version to its app ID and Configuration. The [November 28 rollout](tests/31-2-runtime-secret-store-evidence.md#dapr-1192-rollout-on-2026-11-28) records an earlier 1.19.2 chart digest and live results, not the successor's control-plane bindings or a permitted target for this trial.

## Decisions Platform Operations must record

1. **Approve or decline a distinct successor profile with the Memories Maintainer.** Explicitly resolve both pre-existing Production byte mismatches, then bind the approved source revision, exact source and render bytes, profile ID and canonical profile hash, runtime/backend identities and evidence producer configurations. The packet supplies proposed overlay receipts, not an approval digest for a profile. Do not edit the existing profile to admit them.
2. **Choose a supported route and separately authorize an isolated Qualification trial, if appropriate.** Supply the exact non-Production target, context and namespace plus API endpoint, CA SHA-256, cluster UID and namespace UID. Bind the authorized approver/operator, run/session, exact UTC start/end window, permitted actions and evidence custody to the new profile. Neither a namespace rendered offline nor an earlier rollout or KVM profile identifies or authorizes this target.
3. **Review fresh evidence before routine adoption.** On that separately approved trial, require an authenticated request to each running affected app's verified sidecar to read a synthetic unknown name in the registered built-in `kubernetes` store. Only HTTP 403 with `ERR_PERMISSION_DENIED` proves policy denial. A 404, authentication failure or transport error does not. Require successful permitted OpenBao reads and telemetry bootstrap surviving restart. Count scaled-down workloads only as structural evidence. Stop on a missing deny scope, a failed permitted OpenBao read or a bootstrap regression. Retain all applicable PG-ONPREM-2 evidence requirements and record the exact qualified render and results before deciding whether either render may be adopted. Do not advance any gate on these offline receipts, the unmodified 1.18.1 paths, or existing historical evidence. See the [retained probe matrix](tests/31-2-runtime-secret-store-evidence.md#built-in-kubernetes-store-and-vault-probe-matrix).

**Finite-campaign compatibility.** The current Platform gitlink `96254731bb8f13cd984e4347f37822157ae4aa4c` pins Dapr 1.18.7 in its [capacity validator](../../references/Hexalith.Platform/eng/helm-qualification/campaign_capacity.py) and [environment builder](../../references/Hexalith.Platform/eng/helm-qualification/campaign_environment.py). The latter also requires a suspended reporter with `backoffLimit: 0`, but this template has `2`. The [existing reporter contract](../../docs/operations/access-telemetry-full-qualification.md#retained-inputs-and-their-limits) calls for an immutable, suspended, zero-retry unprivileged reporter. Owner input alone cannot make this path accept the candidate. Obtain approved Platform support for 1.19.2 and a conforming successor reporter, or choose another supported route. If a compatible finite-campaign path is approved, supply its separately outside-approved profile and source bindings, fresh outside-approved capacity receipt, separately pinned lifecycle plan SHA-256, readiness descriptor and readback SHA-256s (or an outside-approved observation-pair digest binding both), and a matching outside-approved owner plan and digest. Capacity admission is not C1 authority.

## Offline replay

Run from the repository root with Git, Bash, OpenSSL, Python 3.11+ and PyYAML. The replay checks the kubectl/Kustomize versions and receipt hashes above, using the existing verifier for patched renders and Production byte equality. The only kubectl actions are `version --client` (inside the verifier) and local `kustomize`. The replay applies the patch to an archived scratch copy, exercises early admission checks without target or authority inputs, and calls the historical helper's renderer with disposable keys and synthetic application image digests. It does not prepare or start a VM.

```bash
run-with-temp bash -s <<'BASH'
set -euo pipefail
unset PYTHONOPTIMIZE PYTHONPATH
review=df7ba4825a74577587345db577bf92b3fef8b475
verifier_baseline=8ad4d436235369db1f4bb2c6b3d4a82fdf911a38
artifacts=_bmad-output/implementation-artifacts
fixtures=tests/tooling/access_telemetry_c1/fixtures/approved_pg2
approval=docs/operations/qualification/pg2-kvm-approved-profile-2026-10-16.json
production=deploy/kubernetes/overlays/production
qualification=deploy/kubernetes/overlays/qualification
repo=$PWD
git diff --exit-code "$verifier_baseline" "$review" -- deploy/kubernetes
for artifact in dw-787-overlay-candidate.patch dw-787-verify-overlay-candidate.py; do
  git show "$review:$artifacts/$artifact" | cmp - "$artifacts/$artifact"
done
sha256sum --check <<SHA
55833fa2861100f38ec7f7436d9d47df47dd7de04ff3ff0cf8ad23a8ccdcac17  $artifacts/dw-787-overlay-candidate.patch
7f038ecb7ca28774f63960b15fb2be95ae7ba6ec814f13e84611b0498ecf1609  $artifacts/dw-787-verify-overlay-candidate.py
SHA
export GIT_CEILING_DIRECTORIES
GIT_CEILING_DIRECTORIES=$(cd "$TMPDIR" && pwd -P)
python3 -BP "$artifacts/dw-787-verify-overlay-candidate.py" -v 2>&1 | tee "$TMPDIR/verifier.log"

mkdir "$TMPDIR/unpatched"
git archive "$review" deploy tools "$fixtures" "$approval" | tar -xf - -C "$TMPDIR/unpatched"
cp -R "$TMPDIR/unpatched" "$TMPDIR/patched"
(cd "$TMPDIR/patched" && git apply --check "$repo/$artifacts/dw-787-overlay-candidate.patch" &&
  git apply "$repo/$artifacts/dw-787-overlay-candidate.patch")
for overlay in deploy/kubernetes/base "$qualification" "$production"; do
  kubectl kustomize "$TMPDIR/unpatched/$overlay" > "$TMPDIR/unpatched-${overlay##*/}.yaml"
done
kubectl kustomize "$TMPDIR/patched/$qualification" > "$TMPDIR/patched-qualification.yaml"

PYTHONPATH="$TMPDIR/unpatched/tools" python3 -BP - "$TMPDIR" "$approval" "$verifier_baseline" <<'PY'
import json
import os
import shutil
import subprocess
import sys
from hashlib import sha256
from pathlib import Path
from unittest.mock import patch
import yaml
import access_telemetry_functional_target as target
from access_telemetry_campaign_profile import selected_campaign_profile, validate_campaign_environment_binding
from access_telemetry_functional_retention import artifact_catalog
from verify_access_telemetry_lifecycle import (
    CURRENT_PROFILE_SHA256, EvidenceValidationError, canonical_pg_onprem_2_profile,
    validate_current_profile_inputs,
)

tmp = Path(sys.argv[1])
original, proposed = tmp / "unpatched", tmp / "patched"
render = tmp / "patched-qualification.yaml"
log = (tmp / "verifier.log").read_text().splitlines()
assert f"Baseline {sys.argv[3]}; kubectl v1.36.1; Kustomize v5.8.1" in log
renders = {
    "deploy/kubernetes/base": (
        "1b8faf1ef6ec2c27fc72a1b3ef48cd589bd2f2775ce4691a87e730f968a73df1",
        "04839f363542c3f8f410a4f6b64966116dbb6632c9a0ded0faf4b9f04d28a86d"),
    "deploy/kubernetes/overlays/qualification": (
        "99062a34a7503096a32278e8576ce7bd5ef7930f5e856ef8a6a901445bd1ae18",
        "b89cfc77d29b14f459f04bf9894a7fa78fab7f258f0cb9cd4b2d9666f9efd2e9"),
    "deploy/kubernetes/overlays/production": (
        "6a8cede0f438b79de863057f585171cec51e1ed8f003a82b4dd92ac3543b2c65",
        "6a8cede0f438b79de863057f585171cec51e1ed8f003a82b4dd92ac3543b2c65"),
}
def digest(path):
    return sha256(path.read_bytes()).hexdigest()

for overlay, (unpatched_sha, patched_sha) in renders.items():
    name = Path(overlay).name
    assert digest(tmp / f"unpatched-{name}.yaml") == unpatched_sha, overlay
    suffix = " (unchanged)" if name == "production" else ""
    assert any(line.endswith(f"{overlay}: {patched_sha}{suffix}") for line in log), overlay
    print(overlay, unpatched_sha, patched_sha)
assert digest(render) == renders["deploy/kubernetes/overlays/qualification"][1]

production = "deploy/kubernetes/overlays/production/"
disabled, kustomization = production + "access-telemetry-disabled-patch.yaml", production + "kustomization.yaml"
reporter = "deploy/kubernetes/overlays/qualification/physical-evidence-reporter-job.yaml"
profile = canonical_pg_onprem_2_profile()
approved = json.loads((original / sys.argv[2]).read_bytes())
assert approved == profile.manifest()
profile_sha = "95aa36e8aba8d9914566f6df894c33098739251040dd0cc4b2917f76a994ccdb"
assert sha256(approved["canonical_profile_json"].encode()).hexdigest() == profile_sha
assert approved["profile_sha256"] == CURRENT_PROFILE_SHA256 == profile_sha
security = profile.identity["securityPlatform"]
inputs = security["secretAndConfigurationInputs"] | {"deploy/openbao/values.yaml": security["valuesSha256"]}
paths = {
    "postgresql.candidate.yaml": "deploy/kubernetes/base/access-telemetry-postgresql.yaml",
    "lifecycle-deployments.candidate.yaml": "deploy/kubernetes/base/access-telemetry-deployments.yaml",
    "physical-reporter.candidate.yaml": reporter,
}
inputs.update({paths[n]: h for n, h in profile.identity["deploymentInputs"].items()})

assert len(inputs) == 16
assert {p for p, approved in inputs.items() if digest(original / p) != approved} == {disabled, kustomization}
assert {p for p in inputs if digest(original / p) != digest(proposed / p)} == {kustomization}
source_receipts = {
    "deploy/kubernetes/base/kustomization.yaml": (
        None,
        "cbf0ed00d586c4312b16f57444a562e91b82f9aec0bfb6f3e909b0f54101845d",
        "88f6ba2f420b6805e9ffbeff5fd4e1ff09a121f350dc5013719ce4af67ca5126"),
    kustomization: (
        "f1ec26757295a6da23f1f165453bbb023cae935b9dcdd7000596a0e512913c4a",
        "f0951d6fe299010e47d12555abd1b4679ad9441cd106d2e5365fe5e512b72d78",
        "93b33d82a2bec86db5e187a5b28e96f7b44f8e75cdba43a57f8a2d3928ac8128"),
    disabled: (
        "0c2b4b836d14be457ab8ccc79a534cd9997193f9c7b10f3d11b8b100a8b40ab2",
        "c2e002c81951672e13a2776d0b12eb514f4ecbcb7d7fd917bc51d82b1b734cc9",
        "c2e002c81951672e13a2776d0b12eb514f4ecbcb7d7fd917bc51d82b1b734cc9"),
}
for path, expected in source_receipts.items():
    observed = (inputs.get(path), digest(original / path), digest(proposed / path))
    assert observed == expected, (path, observed)
    print(path, *observed)

def refused(label, message, check):
    try:
        check()
    except EvidenceValidationError as error:
        assert str(error) == message, str(error)
        print(f"{label}: {error}")
        return error
    else:
        raise AssertionError(f"{label}: unexpectedly admitted")

with patch.dict(os.environ, {}, clear=True):
    for label, root in (("unpatched", original), ("patched", proposed)):
        refused(label, f"approved PG-ONPREM-2 input drifted: {disabled}",
                lambda: validate_current_profile_inputs(root))
    fixture_dir = original / "tests/tooling/access_telemetry_c1/fixtures/approved_pg2"
    for path in (disabled, kustomization):
        shutil.copyfile(fixture_dir / Path(path).name, original / path)
    validate_current_profile_inputs(original)
    print("immutable PG-ONPREM-2 input positive control: accepted offline")
    shutil.copyfile(proposed / kustomization, original / kustomization)
    refused("patched Production Kustomization in approval control",
            f"approved PG-ONPREM-2 input drifted: {kustomization}",
            lambda: validate_current_profile_inputs(original))
    assert selected_campaign_profile(original, launch=True) is None
    missing = refused("absent campaign target binding", "finite campaign environment admission refused",
                      lambda: validate_campaign_environment_binding({}))
    assert missing.__cause__.args == ("HEXALITH_CAMPAIGN_DESCRIPTOR",)
    os.environ["HEXALITH_CAMPAIGN_PROFILE"] = str(render)
    refused("candidate without outside approval binding",
            "finite campaign requires its outside-approved profile digest",
            lambda: selected_campaign_profile(original, launch=True))

objects = {(o["kind"], o["metadata"]["name"]): o for o in yaml.safe_load_all(render.read_bytes())}
job = objects["Job", "access-telemetry-physical-evidence-reporter"]
pin = "dapr.io/sidecar-image"
candidate_pin, reporter_pin = (o["spec"]["template"]["metadata"]["annotations"][pin]
                               for o in (objects["Deployment", "memories"], job))
catalog = artifact_catalog()
assert candidate_pin.startswith("ghcr.io/dapr/daprd:1.19.2@sha256:")
assert reporter_pin == profile.identity["runtimeImage"] != candidate_pin
assert job["spec"]["suspend"] is True and job["spec"]["backoffLimit"] == 2
assert all(":1.18.1@" in i["reference"] for i in catalog["images"] if i["repository"].startswith("dapr/"))
assert "/dapr-1.18.1.tgz" in next(d["url"] for d in catalog["downloads"] if d["path"] == "assets/dapr.tgz")

scratch = tmp / "helper-fixture"
scratch.mkdir(mode=0o700)
for args in (["req", "-x509", "-newkey", "rsa:2048", "-nodes", "-days", "3",
              "-subj", "/CN=memories-functional-ca", "-keyout", "ca.key", "-out", "ca.crt"],
             ["genpkey", "-algorithm", "EC", "-pkeyopt", "ec_paramgen_curve:P-256", "-out", "clock.key"]):
    subprocess.run(["openssl", *args], cwd=scratch, check=True, capture_output=True, timeout=30)
local = target._local
def offline_local(argv, seconds=120):
    if argv[0] == "/usr/local/bin/kubectl":
        assert argv[1] == "kustomize"
        argv = [shutil.which("kubectl"), *argv[1:]]
    else:
        assert argv[0] == "/usr/bin/openssl"
    return local(argv, seconds)

names = {"memories", "memories-access-telemetry", "memories-access-telemetry-clock"}
images = {name: {"manifestDigest": "sha256:" + "1" * 64} for name in names}
with patch.object(target, "_local", side_effect=offline_local):
    helper_objects = target._render(scratch, proposed, images)["applicationObjects"]
deployments = [obj for obj in helper_objects if obj["kind"] == "Deployment"]
assert len(deployments) == len(names) and {obj["metadata"]["name"] for obj in deployments} == names
assert all(obj["spec"]["replicas"] == 0 and
           obj["spec"]["template"]["metadata"]["annotations"][pin] == reporter_pin for obj in deployments)
assert not any(obj["kind"] == "Job" for obj in helper_objects)
print("runtime mismatch confirmed:", candidate_pin, "!=", reporter_pin, "(reporter and helper)")
PY
BASH
```

The scratch positive control restores the two immutable prior inputs to show the guard is testing the approved bytes, then substitutes only the DW-787 Production Kustomization and verifies its separate refusal. It changes no approval. The missing-binding checks verify early refusals for a supplied candidate path with no outside-approved digest and for an absent readiness descriptor. They do not evaluate a received or expired owner plan, run admission on a target, or establish qualification.
