#!/usr/bin/env bash
# Run from the module root with run-with-temp bash tools/verify-native-ingestion-resume.sh.
# Faults and observed dispatches are restricted to the disposable checkout.
set -euo pipefail
: "${TMPDIR:?run with run-with-temp}"
source_root=$PWD
scratch="$TMPDIR/memories"
log="$source_root/TestResults/native-ingestion-resume"
mkdir -p "$log"
git clone --quiet --shared --no-recurse-submodules "$source_root" "$scratch"
{ git diff --name-only --diff-filter=ACMRT -z HEAD -- && git ls-files --others --exclude-standard -z; } |
  rsync -r --from0 --files-from=- . "$scratch/"
for ref in "$source_root"/references/*; do
  name=${ref##*/}
  [[ -d "$scratch/references/$name" ]] || continue
  rmdir "$scratch/references/$name"
  if [[ $name == Hexalith.EventStore ]]; then
    git clone --quiet --shared --no-recurse-submodules "$ref" "$scratch/references/$name"
  else
    ln -s "$ref" "$scratch/references/$name"
  fi
done
cd "$scratch"
p=Hexalith.Memories.IntegrationTests
export MEMORIES_RESUME_NATIVE_PROBE="$TMPDIR/readback-fault"
python3 - <<'PY'
from pathlib import Path
src = Path('references/Hexalith.EventStore/src/Hexalith.EventStore/Controllers/StreamsController.cs')
code = src.read_text()
needle = '            return Ok(new StreamReadPage(\n'
assert code.count(needle) == 1
code = code.replace(needle, '''            // Disposable native readback fault for the isolated Story 34.3 probe.
            if (native is not null && identity.Domain == "memories-memory-units"
                && Environment.GetEnvironmentVariable("MEMORIES_RESUME_NATIVE_PROBE") is { } faultFile)
            {
                bool blocked = System.IO.File.Exists(faultFile);
                var receipts = readableEvents.Where(entry => entry.EventTypeName.EndsWith("MemoryUnitIngestionAcceptedEvent", StringComparison.Ordinal))
                    .Select(entry => $"{entry.SequenceNumber}:{entry.CorrelationId}:{entry.UserId}");
                string proof = $"{identity.AggregateId}|{(blocked ? "blocked" : "restored")}|{currentSequence}|{string.Join(",", receipts)}";
                System.IO.File.AppendAllText(faultFile + ".proof", proof + Environment.NewLine);
                if (blocked)
                    return StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

''' + needle)
src.write_text(code)
scheduler = Path('src/Hexalith.Memories.Server/Ingestion/DaprIngestionWorkflowScheduler.cs')
code = scheduler.read_text()
needle = '            string accepted = await _workflowClient.ScheduleNewWorkflowAsync'
assert code.count(needle) == 1
code = code.replace(needle, """            // Count dispatch attempts without modifying the scheduler or workflow payload.
            if (input.Revision is not null && Environment.GetEnvironmentVariable("MEMORIES_RESUME_NATIVE_PROBE") is { } dispatchFile)
            {
                System.IO.File.AppendAllText(dispatchFile + ".dispatch", instanceId + Environment.NewLine);
            }

""" + needle)
needle = '            onDispatched?.Invoke();'
assert code.count(needle) == 1
code = code.replace(needle, """            // Lose the acknowledgement after Dapr accepted this start.
            if (Environment.GetEnvironmentVariable("MEMORIES_RESUME_NATIVE_PROBE") is { } path
                && System.IO.File.Exists(path + ".lose"))
            {
                System.IO.File.Delete(path + ".lose");
                throw new OperationCanceledException("lost-dispatch-acknowledgement");
            }
""" + needle)
scheduler.write_text(code)
tests = Path('tests/Hexalith.Memories.IntegrationTests/Tenants/TrustedInternalAdmissionIntegrationTests.cs')
code = tests.read_text()
a = code.index('    private static async Task ProvisionAsync(')
code = code[:a] + Path('tools/native-ingestion-resume.cs.inc').read_text() + code[a:]
code = code.replace('using System.Text.Json;', '''using System.Text.Json;
using Dapr.Workflow;
using Dapr.Workflow.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Hexalith.Memories.Server.Infrastructure;''')
tests.write_text(code)
fixture = Path('tests/Hexalith.Memories.IntegrationTests/Fixtures/AspireIngestionPipelineFixture.TrustedInternalAdmission.cs')
code = fixture.read_text()

code = code.replace('ConfigureWorkloadAuthentication(context, signingKey, "eventstore", "eventstore");', '''ConfigureWorkloadAuthentication(context, signingKey, "eventstore", "eventstore");
            if (Environment.GetEnvironmentVariable("MEMORIES_RESUME_NATIVE_PROBE") is { } probe)
                context.EnvironmentVariables["MEMORIES_RESUME_NATIVE_PROBE"] = probe;''')
code = code.replace('ConfigureWorkloadAuthentication(context, signingKey, "eventstore", _daprAppId);', '''ConfigureWorkloadAuthentication(context, signingKey, "eventstore", _daprAppId);
            if (Environment.GetEnvironmentVariable("MEMORIES_RESUME_NATIVE_PROBE") is { } probe)
                context.EnvironmentVariables["MEMORIES_RESUME_NATIVE_PROBE"] = probe;''')
fixture.write_text(code)
PY
trap 'if [[ -f "$MEMORIES_RESUME_NATIVE_PROBE.proof" ]]; then cp "$MEMORIES_RESUME_NATIVE_PROBE.proof" "$log/resume-native-read-receipts.log"; fi; if [[ -f "$MEMORIES_RESUME_NATIVE_PROBE.dispatch" ]]; then cp "$MEMORIES_RESUME_NATIVE_PROBE.dispatch" "$log/resume-native-dispatch-receipts.log"; fi' EXIT
dotnet build "tests/$p/$p.csproj" --configuration Debug -m:1 > "$log/resume-native-probe-build.log" 2>&1
env -u DAPR_API_TOKEN -u APP_API_TOKEN DAPR_API_TOKEN_MODE=enabled DiffEngine_Disabled=true timeout --signal=INT --kill-after=30s 9m dotnet exec "tests/$p/bin/Debug/net11.0/$p.dll" -class "$p.Tenants.TrustedInternalAdmissionIntegrationTests" -method "*.AcceptedFileAndUrlResumeAgainstNativeEventStore" -noLogo -showLiveOutput > "$log/resume-native-probe-run.log" 2>&1
