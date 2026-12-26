---
type: "story"
title: "DW-812: Separate release preparation from the credentialed publisher runner"
sources: ["_bmad-output/initiative-memories/archive-v6/standalone-records/spec-dw-812-separate-release-preparation.md"]
---

# DW-812: Separate release preparation from the credentialed publisher runner

## Description

**Problem:** Memories prepares packages and OCI images on the same runner that holds publishing authority. Builds accepts those bytes but rejects extra archive members.

**Decision (2026-12-04):** Build once on a read-only runner. Leave the package/OCI archive unchanged and upload one authenticated companion containing only `hexalith-memories-production.yaml`. Keep the post-failure receipt separate and bind it to both original artifacts. No new signing service or generic attachment format.

## Requirements

See the paired build plan's retained verification record.

## Notes

- Dropped: 2026-12-26 — Superseded by `Hexalith.CiCd` adoption (`1943ddf7` / `3ab602bb`), which separated `.github/workflows/release.yml` into credential-free `release` and protected `publish` runners and closed `DW-812` as `done` on 2026-12-13 (`6278a728`). Because `Hexalith.CiCd` owns `.github/workflows/release.yml`, the pre-cutover local rehearsal cannot run in this module.
