#!/usr/bin/env bash
set -euo pipefail

if [[ $# -gt 1 || ( $# -eq 1 && $1 != --use-path-node ) ]]; then
    printf '%s\n' 'Usage: pinned_classification_test.sh [--use-path-node]' >&2
    exit 2
fi

source_repo=$(cd "$(dirname "$0")/../../.." && pwd)
fixture_root=$(mktemp -d)
trap 'rm -rf -- "$fixture_root"' EXIT

for git_variable in "${!GIT_@}"; do
    unset "$git_variable"
done
export GIT_CONFIG_NOSYSTEM=1 GIT_CONFIG_GLOBAL=/dev/null
unset GH_TOKEN GITHUB_TOKEN

cd "$fixture_root"
if [[ $# -eq 0 && $(node --version) != v26.13.1 ]]; then
    mkdir node-runtime
    node_archive=$(npm pack node-linux-x64@26.13.1 --silent)
    tar -xzf "$node_archive" -C node-runtime package/bin/node
    export PATH="$fixture_root/node-runtime/package/bin:$PATH"
fi
node --version

mkdir -p adapter/tools adapter/node_modules/semantic-release
cp "$source_repo/tools/release-preflight.ps1" "$source_repo/tools/classify-semantic-release.mjs" adapter/tools/
preflight="$fixture_root/adapter/tools/release-preflight.ps1"
classifier="$fixture_root/adapter/tools/classify-semantic-release.mjs"

# A helper outside the selected checkout must never load this package or its CLI.
cat > adapter/node_modules/semantic-release/package.json <<'EOF'
{"name":"semantic-release","type":"module","exports":"./unused.mjs","bin":{"semantic-release":"./unused.mjs"}}
EOF
printf '%s\n' 'throw new Error("Classifier resolved its own checkout instead of the selected checkout");' > adapter/node_modules/semantic-release/unused.mjs

git init -q --bare --initial-branch main source.git
git init -q --initial-branch main candidate
git -C candidate config user.email fixture@example.invalid
git -C candidate config user.name Fixture
cp "$source_repo/package.json" "$source_repo/package-lock.json" "$source_repo/.releaserc.json" candidate/
mkdir candidate/tools
cp "$source_repo/tools/verify-semantic-release-config.mjs" adapter/tools/release-preflight.ps1 candidate/tools/
(cd candidate && npm ci && npm run verify:semantic-release-config)

cat > candidate/.releaserc.json <<'EOF'
{"branches":["main"],"plugins":["@semantic-release/commit-analyzer",["@semantic-release/exec",{"verifyReleaseCmd":"pwsh -NoLogo -NoProfile -File ./tools/release-preflight.ps1 -NextVersion ${nextRelease.version} -CheckDestinations","prepareCmd":"exit 88","publishCmd":"exit 89"}]]}
EOF
cat > candidate/tools/check-release-destinations.py <<'EOF'
import sys
from pathlib import Path

assert sys.argv[1:] in (["--version", "1.0.0"], ["--version", "1.0.1"])
with Path("destination-results").open("a", encoding="utf-8") as results:
    results.write(sys.argv[2] + "\n")
EOF
git -C candidate add .releaserc.json tools/release-preflight.ps1 tools/check-release-destinations.py
git -C candidate commit -qm "fix: Establish classification proof"
git -C candidate remote add origin "$fixture_root/source.git"
git -C candidate push -q origin main

run_preflight() {
    pwsh -NoLogo -NoProfile -File "$preflight" -RepositoryPath "$fixture_root/$1" -CheckDestinations
}

printf '%s\n' 'Initial release uses the selected checkout dependencies from an external helper'
GITHUB_OUTPUT="$fixture_root/initial-output" run_preflight candidate
test "$(cat initial-output)" = "next-version=1.0.0"
test "$(cat candidate/destination-results)" = "1.0.0"
test -z "$(git --git-dir=source.git tag --list)"
git -C candidate tag v1.0.0
git -C candidate push -q origin refs/tags/v1.0.0

printf '%s\n' 'Current no-release checkout'
GITHUB_OUTPUT="$fixture_root/no-release-output" run_preflight candidate
test ! -e no-release-output
git clone -q "$fixture_root/source.git" stale
ln -s "$fixture_root/candidate/node_modules" stale/node_modules
git -C candidate commit --allow-empty -qm "fix: Advance remote probe"
git -C candidate push -q origin main

printf '%s\n' 'Positive follow-on release'
GITHUB_OUTPUT="$fixture_root/follow-on-output" run_preflight candidate
test "$(cat follow-on-output)" = "next-version=1.0.1"
test "$(git --git-dir=source.git tag --list)" = "v1.0.0"

printf '%s\n' 'Stale guarded checkout'
if GITHUB_OUTPUT="$fixture_root/stale-output" run_preflight stale > stale.log 2>&1; then
    cat stale.log
    exit 1
fi
grep -F 'guarded release preflight refuses' stale.log
test ! -e stale-output

printf '%s\n' 'Pinned Git eligibility fails with a controlled diagnostic'
mkdir old-git
cat > old-git/git <<'EOF'
#!/usr/bin/env sh
if [ "$#" -eq 1 ] && [ "$1" = "--version" ]; then
    printf '%s\n' 'git version 2.7.0'
    exit 0
fi
exec "$PREFLIGHT_FIXTURE_REAL_GIT" "$@"
EOF
chmod +x old-git/git
fixture_real_git=$(command -v git)
if PREFLIGHT_FIXTURE_REAL_GIT="$fixture_real_git" PATH="$fixture_root/old-git:$PATH" \
    GITHUB_OUTPUT="$fixture_root/eligibility-output" run_preflight candidate > eligibility.log 2>&1; then
    cat eligibility.log
    exit 1
fi
grep -F 'The pinned CLI rejected runtime eligibility' eligibility.log
if grep -F 'Git version 2.7.1 is required' eligibility.log; then
    exit 1
fi
test ! -e eligibility-output
test "$(cat candidate/destination-results)" = "$(printf '1.0.0\n1.0.1')"

printf '%s\n' 'Classifier accepts only the pinned API result shapes'
mkdir -p shapes/node_modules/semantic-release
cat > shapes/node_modules/semantic-release/package.json <<'EOF'
{"name":"semantic-release","type":"module","exports":"./api.mjs","bin":{"semantic-release":"./cli.mjs"}}
EOF
printf '%s\n' 'if (process.argv[2] !== "--help") process.exit(1);' > shapes/node_modules/semantic-release/cli.mjs
cat > shapes/node_modules/semantic-release/api.mjs <<'EOF'
export default function classifier({ dryRun, ci }) {
  if (dryRun !== true || ci !== false) throw new Error("unexpected release options");
  return JSON.parse(process.env.PREFLIGHT_FIXTURE_RELEASE);
}
EOF
for shape in 'false' '{"releases":[{"channel":"next"}]}'; do
    (cd shapes && PREFLIGHT_FIXTURE_RELEASE="$shape" HEXALITH_RELEASE_CLASSIFICATION_ONLY=true node "$classifier" "$fixture_root/shape-result")
    test "$(cat shape-result)" = '{"version":null}'
    rm -- shape-result
done
for shape in 'null' 'true' '[]' '{}' '{"releases":[]}' '{"releases":"next"}' \
    '{"nextRelease":null,"releases":[{}]}' '{"nextRelease":{}}' '{"nextRelease":{"version":123}}'; do
    status=0
    (cd shapes && PREFLIGHT_FIXTURE_RELEASE="$shape" HEXALITH_RELEASE_CLASSIFICATION_ONLY=true node "$classifier" "$fixture_root/shape-result") || status=$?
    test "$status" -eq 24
    test ! -e shape-result
done
