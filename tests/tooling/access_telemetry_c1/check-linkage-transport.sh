#!/usr/bin/env bash
set -euo pipefail

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../../.."

run-with-temp bash -eu -s <<'PROBE'
set -o pipefail

collector=tools/verify-access-telemetry-c1-linkage.ps1
dapr_image='ghcr.io/dapr/daprd@sha256:b7f7d296f01f0b4b82bf3c5f087ecf26165ce08caf3e87f94b8c72b9e11873f8'
postgres_image='postgres@sha256:5a5a84b19854a9ffaa54082c166ff4ec27473a361e496e5ea167f298f2da9722'
runtime_image='mcr.microsoft.com/dotnet/aspnet@sha256:d39b72ad1534fa0faf52b488bffb0762df7ba269d120f0338713d4dda2a41bf5'
network="memories-dw790-${TMPDIR##*/}"
dapr="$network-dapr"
postgres="$network-pg"
client="$network-client"
lock_fd=
lock_pid=
control_pid=
export DAPR_API_TOKEN='synthetic-dw790-disposable'

docker_local() {
    env -u DOCKER_CONTEXT -u DOCKER_HOST -u DOCKER_TLS -u DOCKER_TLS_VERIFY -u DOCKER_CERT_PATH \
        docker --host unix:///var/run/docker.sock "$@"
}

cleanup() {
    if [[ -n "$lock_fd" ]]; then exec {lock_fd}>&-; fi
    docker_local rm -f "$client" "$dapr" "$postgres" >/dev/null 2>&1 || true
    if [[ -n "$lock_pid" ]]; then wait "$lock_pid" || true; fi
    if [[ -n "$control_pid" ]]; then wait "$control_pid" || true; fi
    docker_local network rm "$network" >/dev/null
}

pg_query() {
    docker_local exec "$postgres" psql -X -U postgres -d probe -v ON_ERROR_STOP=1 -Atc "$1"
}

request() {
    docker_local exec "$client" /bin/sh -ec "$1"
}

wait_for() {
    local attempt
    for ((attempt = 0; attempt < 30; attempt++)); do
        if "$@"; then return 0; fi
        sleep .1
    done
    printf 'Timed out waiting for %s.\n' "$1" >&2
    return 1
}

postgres_ready() {
    docker_local exec "$postgres" pg_isready -h 127.0.0.1 -U postgres -d probe >/dev/null
}

dapr_ready() {
    request 'busybox wget -q -O /dev/null --header="dapr-api-token: $DAPR_API_TOKEN" http://127.0.0.1:3500/v1.0/healthz/outbound'
}

lock_held() {
    [[ "$(pg_query "SELECT count(*) FROM pg_locks WHERE relation='probestate'::regclass AND mode='AccessExclusiveLock' AND granted")" == 1 ]]
}

read_waiting() {
    [[ "$(pg_query "SELECT count(*) FROM pg_locks WHERE relation='probestate'::regclass AND mode='AccessShareLock' AND NOT granted")" == 1 ]]
}

start_lock() {
    exec {lock_fd}<>"$TMPDIR/lock.sql"
    docker_local exec -i "$postgres" psql -X -U postgres -d probe -v ON_ERROR_STOP=1 \
        <&"$lock_fd" >"$TMPDIR/lock.out" &
    lock_pid=$!
    printf '%s\n' "SET idle_in_transaction_session_timeout = '15s';" \
        'BEGIN;' 'LOCK TABLE probestate IN ACCESS EXCLUSIVE MODE;' >&"$lock_fd"
    wait_for lock_held
}

release_lock() {
    printf '%s\n' 'COMMIT;' '\q' >&"$lock_fd"
    exec {lock_fd}>&-
    lock_fd=
    wait "$lock_pid"
    lock_pid=
}

mkdir "$TMPDIR/components"
mkfifo "$TMPDIR/lock.sql"
cat >"$TMPDIR/components/store.yaml" <<'YAML'
apiVersion: dapr.io/v1alpha1
kind: Component
metadata:
  name: access-telemetry-store
spec:
  type: state.postgresql
  version: v2
  metadata:
    - name: connectionString
      value: "host=state port=5432 dbname=probe user=postgres sslmode=disable"
    - name: tablePrefix
      value: "probe"
    - name: timeout
      value: "3s"
YAML

cat >"$TMPDIR/probe.ps1" <<'POWERSHELL'
param([string]$Source, [string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$ast = [System.Management.Automation.Language.Parser]::ParseFile($Source, [ref]$null, [ref]$null)
$function = $ast.Find({
    param($node)
    $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and
        $node.Name -eq 'Get-LinkageHttpProbe'
}, $false)
. ([scriptblock]::Create($function.Extent.Text))
$key = 'c1-linkage-absent-' + ('a' * 64)
$legacy = Get-LinkageHttpProbe "/v1.0/state/access-telemetry-store/${key}?consistency=strong"
$prefix, $writer = $legacy -csplit '(?<=; )(?=printf "GET )', 2
$suffix = ' | nc -w 5 127.0.0.1 3500 2>/dev/null'
if (-not $writer -or -not $writer.EndsWith($suffix, [StringComparison]::Ordinal)) {
    throw 'The collector no longer uses the transport this check characterizes.'
}
$writer = $writer.Substring(0, $writer.Length - $suffix.Length)
$control = $prefix + 'busybox timeout 8 busybox nc -w 5 127.0.0.1 3500 -e busybox sh -ec ' +
    "'" + $writer + '; exec busybox cat >&2' + "' 2>&1 >/dev/null"
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'legacy.sh'), $legacy)
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'control.sh'), $control)
POWERSHELL
pwsh -NoLogo -NoProfile -File "$TMPDIR/probe.ps1" "$collector" "$TMPDIR"

docker_local network create --internal "$network" >/dev/null
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
docker_local run -d --rm --name "$postgres" --network "$network" --network-alias state \
    --tmpfs /var/lib/postgresql \
    -e POSTGRES_HOST_AUTH_METHOD=trust -e POSTGRES_DB=probe "$postgres_image" >/dev/null
wait_for postgres_ready
docker_local run -d --rm --name "$dapr" --network "$network" -e DAPR_API_TOKEN \
    --mount "type=bind,src=$TMPDIR/components,dst=/components,ro" --entrypoint /daprd \
    "$dapr_image" --app-id memories-access-telemetry --resources-path /components \
    --dapr-http-port 3500 --enable-metrics=false >/dev/null
docker_local run -d --rm --name "$client" --network "container:$dapr" -e DAPR_API_TOKEN \
    "$runtime_image" busybox sleep 60 >/dev/null
wait_for dapr_ready

start_lock
request "$(cat "$TMPDIR/legacy.sh")" >"$TMPDIR/legacy.http"
release_lock

start_lock
request "$(cat "$TMPDIR/control.sh")" >"$TMPDIR/control.http" &
control_pid=$!
wait_for read_waiting
release_lock
wait "$control_pid"
control_pid=
[[ "$(pg_query 'SELECT count(*) FROM probestate')" == 0 ]]

python3 -I - "$TMPDIR" <<'PYTHON'
import json
import sys
from pathlib import Path

directory = Path(sys.argv[1])
legacy_head, legacy_body = (directory / "legacy.http").read_bytes().split(b"\r\n\r\n", 1)
legacy_error = json.loads(legacy_body)
assert legacy_head.splitlines()[0] == b"HTTP/1.1 500 Internal Server Error"
assert legacy_error["errorCode"] == "ERR_STATE_GET"
assert "context canceled" in legacy_error["message"]

control_head, control_body = (directory / "control.http").read_bytes().split(b"\r\n\r\n", 1)
assert control_head.splitlines()[0] == b"HTTP/1.1 204 No Content"
assert not control_body
print("Collector transport: HTTP 500 ERR_STATE_GET (context canceled).")
print("Connection-preserving control: empty HTTP 204 after a verified PostgreSQL lock wait.")
print("PostgreSQL state table remained empty.")
PYTHON
PROBE
