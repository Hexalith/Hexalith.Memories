---
type: "story"
title: "Publish telemetry evidence and approved baselines"
sources: ["_bmad-output/initiative-memories/archive-v6/standalone-records/spec-publish-telemetry-evidence-and-baselines-2026-08-01.md"]
---

# Publish telemetry evidence and approved baselines

## Description

**Problem:** The Administrator-authorized staged snapshot combines Story 27.2 lifecycle-checkpoint
evidence, Story 27.3 evidence receipt and planning corrections, an Epic 27 compiled context, and
three already-published root submodule pointers. No existing owner artifact covers that exact mixed
snapshot, so the repository commit gate correctly rejects it.

**Approach:** Authorize exactly one publication commit containing the paths below. This spec owns
only the commit envelope; it does not transfer or broaden the underlying implementation, evidence,
planning, or dependency ownership.

## Requirements

- The staged path set equals the 22 paths in File Scope with no additions or omissions.
- The integration-test project builds and the lifecycle checkpoint selector passes all eight tests.
- Scope, tenant-isolation, review-readiness, whitespace, and commitlint gates pass without bypasses.
- Each gitlink commit is reachable from its fetched submodule `origin/main`.
- Root `main` is pushed only when it remains a fast-forward continuation of `origin/main`.

</frozen-after-approval>
