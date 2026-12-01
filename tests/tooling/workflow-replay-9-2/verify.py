#!/usr/bin/env python3
"""Exercise the two exact Story 9.2 replay boundaries against isolated real Dapr history."""

import contextlib
import json
import os
from pathlib import Path
import re
import shutil
import signal
import socket
import subprocess
import time
import urllib.request
import uuid


FILES = Path(__file__).resolve().parent
ROOT = FILES.parents[2]
OLD = "1a7ddf8909970b2e656224d28962cbb07196052a"
NEW = "f86eef1fcba5d51eda1c6ab33c2191adac3efaec"
DAPR = "daprio/dapr@sha256:801b920e02867addcd64f9a5792b8aadf015d6fc365f8b26a72415e2e01bcf98"
REDIS = "redis@sha256:7f7d30b7fdd09467bac58198a1f166dd69789d348d4fe859cccb20e0cf287fbe"
SERVER = "src/Hexalith.Memories.Server/"
CONTRACTS = "src/Hexalith.Memories.Contracts/V1/"
IMPLEMENTATION_PATHS = [
    "Activities/Indexing/CleanupInput.cs",
    "Activities/Indexing/ConsistencyInput.cs",
    "Activities/Indexing/ConsistencyResult.cs",
    "Activities/Ingestion/DedupKeyBuilder.cs",
    "Activities/Ingestion/DedupKeyInput.cs",
    "Activities/Ingestion/EmbeddingInput.cs",
    "Activities/Ingestion/EmbeddingResult.cs",
    "Activities/Ingestion/IdempotencyInput.cs",
    "Activities/Ingestion/IdempotencyResult.cs",
    "Activities/Ingestion/ValidateResult.cs",
    "Ingestion/ActivityRetryPolicy.cs",
    "Ingestion/IngestionSettings.cs",
    "Ingestion/RetryPolicyBuilder.cs",
    "Ingestion/RetryFailureLog.cs",
    "Ingestion/UrlFetchException.cs",
    "Workflows/IngestionWorkflow.cs",
]
NL_PATHS = [
    "NaturalLanguage/NaturalLanguageDescriptionOptions.cs",
    "NaturalLanguage/NaturalLanguageDescriptionOptionsSnapshot.cs",
    "NaturalLanguage/NaturalLanguageDescriptionUnavailableException.cs",
]


def command(*args, cwd=ROOT, timeout=30, env=None):
    return subprocess.check_output(args, cwd=cwd, timeout=timeout, text=True, stderr=subprocess.STDOUT, env=env)


def runtime_environment():
    return {
        name: value for name, value in os.environ.items()
        if name.upper() not in {"APP_API_TOKEN", "DAPR_API_TOKEN", "DAPR_GRPC_ENDPOINT", "DAPR_HTTP_ENDPOINT"}
    }


def build(revision, folder):
    folder.mkdir()
    story_9_2 = revision == NEW
    paths = command("git", "ls-tree", "-r", "--name-only", revision, CONTRACTS).splitlines()
    paths.extend(SERVER + item for item in IMPLEMENTATION_PATHS + (NL_PATHS if story_9_2 else []))
    for path in paths:
        (folder / Path(path).name).write_bytes(subprocess.check_output(
            ("git", "cat-file", "blob", f"{revision}:{path}"), cwd=ROOT, timeout=30))
    workflow = (folder / "IngestionWorkflow.cs").read_text(encoding="utf-8")
    names = sorted(set(re.findall(r"nameof\((\w+Activity)\)", workflow)))
    declarations = "\n".join(f"internal sealed class {name} {{ }}" for name in names)
    (folder / "ActivityNames.cs").write_text(declarations + "\n", encoding="utf-8")
    shutil.copy(FILES / "Worker.cs", folder)
    defines = "<DefineConstants>STORY_9_2</DefineConstants>" if story_9_2 else ""
    (folder / "ReplayWorker.csproj").write_text(f"""
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <NuGetAudit>true</NuGetAudit>
    {defines}
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Dapr.Workflow" Version="1.17.6" />
  </ItemGroup>
</Project>
""", encoding="utf-8")
    print(command("dotnet", "build", "--nologo", "--output", "bin/replay", cwd=folder, timeout=180), end="")
    print(f"Built historical workflow {revision}", flush=True)
    return folder / "bin" / "replay" / "ReplayWorker.dll"


def free_ports(count):
    with contextlib.ExitStack() as stack:
        sockets = [stack.enter_context(socket.socket()) for _ in range(count)]
        for listener in sockets:
            listener.bind(("127.0.0.1", 0))
        return [listener.getsockname()[1] for listener in sockets]


@contextlib.contextmanager
def container(name, image, ports, *arguments):
    identifier = None
    try:
        identifier = subprocess.check_output(
            ("docker", "run", "--detach", "--name", name, "--publish", ports, image, *arguments),
            timeout=90, text=True,
        ).strip()
        yield identifier
    finally:
        result = subprocess.run(
            ("docker", "rm", "--force", "--volumes", identifier or name),
            capture_output=True, timeout=15, text=True, check=False,
        )
        if result.returncode and (identifier or "No such container" not in result.stderr):
            raise RuntimeError(f"Could not remove owned container {name}: {result.stderr.strip()}")


def container_port(identifier, port):
    published = command("docker", "port", identifier, f"{port}/tcp").strip()
    host, _, value = published.rpartition(":")
    if host != "127.0.0.1" or not value.isdigit() or not 1 <= int(value) <= 65535:
        raise RuntimeError(f"Docker did not publish {port}/tcp on the expected loopback endpoint: {published}")
    return int(value)


@contextlib.contextmanager
def child(log, *args, abrupt=False):
    with log.open("w", encoding="utf-8") as output:
        with subprocess.Popen(args, stdout=output, stderr=subprocess.STDOUT, env=runtime_environment()) as process:
            try:
                yield process
            finally:
                if process.poll() is None:
                    if abrupt:
                        process.kill()
                    else:
                        process.terminate()
                    try:
                        process.wait(timeout=8)
                    except subprocess.TimeoutExpired:
                        process.kill()
                        process.wait(timeout=8)


def wait_for(description, probe, timeout=55):
    until = time.monotonic() + timeout
    while time.monotonic() < until:
        observed = probe()
        if observed:
            return observed
        time.sleep(0.25)
    raise RuntimeError(f"Timed out waiting for {description}")


def sidecar_ready(port):
    try:
        with urllib.request.urlopen(f"http://127.0.0.1:{port}/v1.0/healthz", timeout=1) as response:
            return response.status == 204
    except OSError:
        return False


def state(worker, endpoint, instance):
    output = command("dotnet", worker, "inspect", endpoint, instance, timeout=20, env=runtime_environment())
    return json.loads(next(line.removeprefix("REPLAY_STATE ") for line in output.splitlines()
                           if line.startswith("REPLAY_STATE ")))


def wait_for_terminal(worker, endpoint, instance):
    def terminal():
        observed = state(worker, endpoint, instance)
        return observed if observed["Status"] in ("Completed", "Failed") else None

    return wait_for(f"terminal state for {instance}", terminal, timeout=90)


def assert_indexed(state, instance):
    output = state["Output"]
    if (state["Status"] != "Completed" or output["MemoryUnitId"] != instance
            or output["Status"] != "Indexed" or output["WasDuplicate"]):
        raise AssertionError(f"Unexpected outcome for {instance}: {state}")


def verify_new_workflow(work, worker, endpoint):
    instance = "story-9-2-fresh-control"
    with child(work / f"{instance}.log", "dotnet", worker, "serve", endpoint):
        command("dotnet", worker, "start", endpoint, instance, env=runtime_environment())
        completed = wait_for_terminal(worker, endpoint, instance)
    assert_indexed(completed, instance)
    scheduled = {event["Activity"]: event["EventId"] for event in completed["History"] if event["Kind"] == "TaskScheduled"}
    completions = {event["ActivityCompletionId"] for event in completed["History"] if event["Kind"] == "TaskCompleted"}
    for activity in ("GenerateNaturalLanguageDescriptionActivity", "IndexNaturalLanguageSemanticActivity"):
        if scheduled.get(activity) not in completions:
            raise AssertionError(f"Fresh Story 9.2 workflow did not complete {activity}: {completed}")
    if completed["Output"]["NaturalLanguageStatus"] != "Indexed":
        raise AssertionError(f"Fresh Story 9.2 did not report an indexed natural-language embedding: {completed}")
    print(f"{instance} completed both natural-language activities", flush=True)


def verify_replacement(work, worker, replacement, endpoint, instance, mismatch):
    progress = work / f"{instance}-before.log"
    with child(progress, "dotnet", worker, "hold", endpoint, abrupt=True):
        command("dotnet", worker, "start", endpoint, instance, env=runtime_environment())
        wait_for("all three raw index activities", lambda: all(
            f"INDEX {backend} {instance}" in progress.read_text(encoding="utf-8")
            for backend in ("syntactic", "semantic", "graph")))
        before = state(worker, endpoint, instance)
        scheduled = [event for event in before["History"] if event["Kind"] == "TaskScheduled"]
        indexing = [(event["EventId"], event["Activity"]) for event in scheduled[-3:]]
        if before["Status"] != "Running" or indexing != [
            (8, "IndexSyntacticActivity"), (9, "IndexSemanticActivity"), (10, "IndexGraphActivity")
        ]:
            raise AssertionError(f"In-flight workflow history was incomplete: {before}")
        print(f"{instance} retained {len(before['History'])} Dapr events before worker replacement", flush=True)

    if mismatch:
        after_log = work / f"{instance}-after.log"
        sidecar_log = work / "daprd.log"
        log_offset = sidecar_log.stat().st_size
        pattern = re.compile(rf"Workflow actor '{instance}': rejecting turn whose response re-creates committed task operation '(\d+)'")

        def observe_refusals():
            with sidecar_log.open("rb") as log:
                log.seek(log_offset)
                operations = pattern.findall(log.read().decode("utf-8", errors="replace"))
            return operations if len(operations) >= 2 else None

        with child(after_log, "dotnet", replacement, "serve", endpoint):
            operations = wait_for("repeated rejection of the incompatible workflow turn", observe_refusals)
            rejected = state(worker, endpoint, instance)
        if set(operations) != {str(indexing[1][0])}:
            raise AssertionError(f"Incompatible replay did not reject the same historical operation: {operations}")
        if (rejected["Status"] != "Running" or rejected["Output"] is not None
                or rejected["History"][:len(before["History"])] != before["History"]
                or [event for event in rejected["History"] if event["Kind"] == "TaskScheduled"] != scheduled
                or f"NL description {instance}" in after_log.read_text(encoding="utf-8")):
            raise AssertionError(f"Incompatible replay changed durable workflow behavior: {rejected}")
        print(f"{instance} Story 9.2 was refused at historical IndexSemanticActivity operation {operations[0]}; no new task was persisted", flush=True)

    with child(work / f"{instance}-recovery.log", "dotnet", worker, "serve", endpoint):
        after = wait_for_terminal(worker, endpoint, instance)
    if after["History"][:len(before["History"])] != before["History"]:
        raise AssertionError("Dapr did not preserve the exact observed history prefix")
    assert_indexed(after, instance)
    print(f"{instance} Story 9.1 resumed the retained history and completed", flush=True)


def verify_legacy_embedding_replay(work, worker, replacement, endpoint):
    instance = "story-9-2-legacy-embedding"
    progress = work / f"{instance}-before.log"
    with child(progress, "dotnet", worker, "hold-embedding", endpoint, abrupt=True):
        command("dotnet", worker, "start", endpoint, instance, "file", env=runtime_environment())
        wait_for("the historical embedding activity to be held",
                 lambda: f"HOLD EMBEDDING {instance}" in progress.read_text(encoding="utf-8"))
        before = state(worker, endpoint, instance)
        scheduled = [item for item in before["History"] if item["Kind"] == "TaskScheduled"]
        embedding = scheduled[-1]
        if (before["Status"] != "Running" or embedding["Activity"] != "GenerateEmbeddingActivity"
                or json.loads(embedding["EmbeddingInputJson"]) != {
                    "tenantId": "workflow-replay-fixture", "contentText": "synthetic event",
                }
                or any(item["ActivityCompletionId"] == embedding["EventId"] for item in before["History"])):
            raise AssertionError(f"Expected a pending task with the original embedding wire shape: {before}")

    replay_log = work / f"{instance}-after.log"
    with child(replay_log, "dotnet", replacement, "serve", endpoint):
        after = wait_for_terminal(replacement, endpoint, instance)
    assert_indexed(after, instance)
    remaining = after["History"][len(before["History"]):]
    if (after["History"][:len(before["History"])] != before["History"]
            or f"LEGACY EMBEDDING {instance} Payload" not in replay_log.read_text(encoding="utf-8")
            or after["Output"]["NaturalLanguageStatus"] != "NotApplicable"
            or any(item["Activity"] and "NaturalLanguage" in item["Activity"] for item in remaining)
            or sum(item["ActivityCompletionId"] == embedding["EventId"] for item in remaining) != 1
            or any(item["Activity"] == "GenerateEmbeddingActivity" for item in remaining)):
        raise AssertionError(f"Story 9.2 did not complete the exact retained embedding task: {after}")
    print(f"{instance} deserialized the Story 9.1 payload and completed its retained task", flush=True)


def main():
    work = Path(os.environ["TMPDIR"]) / "dw-279"
    work.mkdir()
    try:
        daprd = Path(os.environ.get("DAPR_RUNTIME_BIN", Path.home() / ".dapr/bin/daprd"))
        version = command(daprd, "--version").strip()
        if version != "1.19.1":
            raise RuntimeError(f"Dapr runtime 1.19.1 is required, found {version}")
        command("docker", "version", "--format", "{{.Server.Version}}")
        worker = build(OLD, work / "story-9-1")
        replacement = build(NEW, work / "story-9-2")
        scheduler, http, grpc, internal, metrics = free_ports(5)
        prefix = "dw-279-" + uuid.uuid4().hex[:12]
        components = work / "components"
        components.mkdir()
        with contextlib.ExitStack() as resources:
            redis = resources.enter_context(container(prefix + "-redis", REDIS, "127.0.0.1::6379"))
            redis_port = container_port(redis, 6379)
            placement = resources.enter_context(container(prefix + "-placement", DAPR, "127.0.0.1::50005", "./placement"))
            placement_port = container_port(placement, 50005)
            (components / "statestore.yaml").write_text(f"""
apiVersion: dapr.io/v1alpha1
kind: Component
metadata:
  name: statestore
spec:
  type: state.redis
  version: v1
  metadata:
  - name: redisHost
    value: '127.0.0.1:{redis_port}'
  - name: actorStateStore
    value: 'true'
""", encoding="utf-8")
            resources.enter_context(container(prefix + "-scheduler", DAPR, f"127.0.0.1:{scheduler}:50006",
                                              "./scheduler", "--etcd-data-dir=/var/lock/dapr/scheduler", f"--override-broadcast-host-port=127.0.0.1:{scheduler}"))
            resources.enter_context(child(work / "daprd.log", daprd, "--app-id", prefix,
                "--resources-path", components, "--dapr-listen-addresses", "127.0.0.1",
                "--dapr-http-port", str(http), "--dapr-grpc-port", str(grpc),
                "--dapr-internal-grpc-port", str(internal), "--metrics-port", str(metrics),
                "--placement-host-address", f"127.0.0.1:{placement_port}",
                "--scheduler-host-address", f"127.0.0.1:{scheduler}", "--enable-app-health-check=false"))
            wait_for("owned Dapr sidecar health", lambda: sidecar_ready(http))
            endpoint = f"http://127.0.0.1:{grpc}"
            verify_new_workflow(work, replacement, endpoint)
            verify_legacy_embedding_replay(work, worker, replacement, endpoint)
            verify_replacement(work, worker, worker, endpoint, "same-version-control", False)
            verify_replacement(work, worker, replacement, endpoint, "story-9-2-upgrade", True)
    except (subprocess.CalledProcessError, RuntimeError, AssertionError) as error:
        if isinstance(error, subprocess.CalledProcessError):
            print(error.output, end="")
        for log in sorted(work.glob("*.log")):
            print(f"\n{log.name}\n" + "\n".join(log.read_text(encoding="utf-8").splitlines()[-25:]))
        raise


def stop(signum, _frame):
    signal.signal(signum, signal.SIG_IGN)
    raise SystemExit(128 + signum)


if __name__ == "__main__":
    signal.signal(signal.SIGTERM, stop)
    main()
