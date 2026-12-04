---
type: "feature"
ticket: 4
title: "Minimum Build/Test CI Preflight"
status: "done"
v6_key: "0-4-minimum-build-test-ci-preflight"
sources: []
---

# Minimum Build/Test CI Preflight

No separate v6 build record was found. This status comes from the archived tracker or explicitly recorded planning status.

## Original planning acceptance criteria

**Given** a pull request is opened against `main`
**When** the minimum CI preflight runs
**Then** the repository restores and builds `Hexalith.Memories.slnx` with `TreatWarningsAsErrors=true`
**And** the build uses the SDK pinned by `global.json`
**And** package versions remain centrally managed.

**Given** Docker is not available on a contributor machine
**When** the Docker-free test command runs
**Then** Tier-1 unit and contract tests execute without a Dapr sidecar
**And** Docker-required tests are skipped by filter or isolated in a separate lane with clear guidance.

**Given** the CI preflight reports status
**When** a build or test lane fails, is cancelled, or runs zero matching tests
**Then** the lane fails visibly and exposes diagnostics sufficient for implementation handoff.

**Validation Evidence Required:** Story completion must name the build command, Docker-free test command, CI check names if available, and the evidence location. If the minimum gate already exists, Story 0.4 may cite evidence originally produced under Story 11.1 as imported historical evidence. That citation does not create a dependency on future Story 11.1 completion.
