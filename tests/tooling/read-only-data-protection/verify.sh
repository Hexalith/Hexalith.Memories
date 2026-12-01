#!/usr/bin/env bash
set -euo pipefail

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../../.."

if ! command -v run-with-temp >/dev/null; then
    printf '%s\n' 'The read-only Data Protection probe requires run-with-temp on PATH.' >&2
    exit 127
fi

run-with-temp bash -eu -s <<'PROBE'
set -o pipefail
server=src/Hexalith.Memories.Server/Hexalith.Memories.Server.csproj
project=tests/tooling/read-only-data-protection/ReadOnlyDataProtectionProbe.csproj
runtime_image=$(dotnet msbuild "$server" -nologo -p:Configuration=Release -getProperty:ContainerBaseImage)
runtime_user=$(dotnet msbuild "$server" -nologo -p:Configuration=Release -getProperty:ContainerUser)
[[ "$runtime_image" == *@sha256:* && "$runtime_user" =~ ^[1-9][0-9]*$ ]]

dotnet publish "$project" --configuration Release --artifacts-path "$TMPDIR/dotnet" \
    --output "$TMPDIR/probe" --self-contained false -m:1

run_probe() {
    docker run --rm --interactive --read-only --network none --ipc none \
        --user "$runtime_user:$runtime_user" --cap-drop ALL --security-opt no-new-privileges \
        --tmpfs /tmp:rw,mode=1777 \
        --mount "type=bind,source=$TMPDIR/probe,target=/app,readonly" --workdir /app \
        --env "PROBE_UID=$runtime_user" --env DOTNET_ENVIRONMENT=Production \
        "$runtime_image" /bin/sh -eu -c '
            [ "$(id -u)" = "$PROBE_UID" ] && [ "$(id -g)" = "$PROBE_UID" ] || exit 1
            awk '\''$2 == "/" && $4 ~ /(^|,)ro(,|$)/ { root = 1 }
                     $2 == "/tmp" && $4 ~ /(^|,)rw(,|$)/ { tmp = 1 }
                     END { exit !(root && tmp) }'\'' /proc/mounts
            dotnet /app/ReadOnlyDataProtectionProbe.dll "$1"
            key_files=$(find "$HOME" /tmp -type f -name "key-*.xml" -print)
            [ -z "$key_files" ] || exit 1
            printf "%s\n" "No Data Protection key XML in the home or temporary directory."
        ' probe "$1"
}

show_diagnostics() {
    sed '/^probe-continuation=/d' "$1"
}

issued_log="$TMPDIR/issued.log"
replica_log="$TMPDIR/replica.log"
printf 'Runtime %s, UID and GID %s, read-only root with writable /tmp.\n' "$runtime_image" "$runtime_user"
if ! run_probe issue </dev/null >"$issued_log" 2>&1; then
    show_diagnostics "$issued_log"
    exit 1
fi

mapfile -t continuations < <(sed -n 's/^probe-continuation=//p' "$issued_log")
[[ "${#continuations[@]}" == 1 && -n "${continuations[0]}" ]]
if ! run_probe replica >"$replica_log" 2>&1 <<<"${continuations[0]}"; then
    show_diagnostics "$replica_log"
    exit 1
fi

for log in "$issued_log" "$replica_log"; do
    grep -F 'Using an in-memory repository. Keys will not be persisted to storage.' "$log"
    grep -F 'Using an ephemeral key repository.' "$log"
    grep -F 'Same host: continuation round-tripped and foreign tenant, source, and version were rejected.' "$log"
    grep -F 'No Data Protection key XML in the home or temporary directory.' "$log"
    grep -Fq 'No XML encryptor configured.' "$log"
    printf '%s\n' 'Data Protection reports no XML encryptor for the in-memory key ring.'
done
grep -F 'Fresh process: previous cursor rejected (tamper-or-key-rotation).' "$replica_log"
PROBE
