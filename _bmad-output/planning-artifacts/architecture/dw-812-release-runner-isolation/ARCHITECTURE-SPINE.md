---
title: "DW-812 — Isolate Memories release preparation"
status: draft
updated: "2026-12-03"
---

# CiCd review brief — Memories release runner isolation

**Decision requested.** Can Memories adopt the existing CiCd/Builds split for its release payload and recovery, without adding a module-local publishing workflow? Please identify the compatible released Builds pin and any parity gap that needs a shared change. This is a design review request, not approval to cut over or publish.

## Design paradigm

Build once on an unprivileged runner, hand off the original bytes, then publish on a fresh protected runner. Memories currently strips publishing credentials from SDK children but keeps prepare and publish on a shared runner. Builds already demonstrates separate build and draft authentication, followed by its publish composite. Reuse that separation, including the draft job where the shared workflow needs it.

### AD-1 — Separate credentials and execution

- **Binds:** Build, draft authentication and publication.
- **Prevents:** Module build code sharing the publisher's workspace or key-minting authority.
- **Rule:** Build and render with read-only source access and no production environment, publish credentials or publish OIDC. Fresh draft and publish runners execute only pinned CiCd/Builds code and treat prepared artifacts as data. Keep GitHub release writes behind approval unless the release owner explicitly approves an exception for private draft creation. Preserve exact-source CI and fresh-main checks, destination checks, the publication switch and serialized publication. Mint the NuGet key after artifact and destination checks.

### AD-2 — Bind the artifact to its producer and release

- **Binds:** Shared artifact authentication, publisher and recovery.
- **Prevents:** Substitution of a stale run, wrong source, wrong version or modified payload.
- **Rule:** Bind the trusted repository and producing workflow, original run, source SHA, selected version, artifact ID and SHA-256. Match exact archive members against pinned release inputs independent of the handed-off payload. Normal publication accepts only the producing run it depends on. Recovery accepts only the recorded original run and byte inventory, never a rebuild. Reject mismatches before draft creation or publication. A GitHub download digest warning is not a rejection gate.

### AD-3 — Prove Memories parity before cutover

- **Binds:** CiCd adoption decision and release recovery.
- **Prevents:** Fixing runner isolation at the cost of losing recoverability or a deployment artifact.
- **Rule:** Preserve ten NuGet packages, five two-platform OCI images, the four-workload deployment manifest and the retained evidence required for exact-byte recovery. In one non-publishing hosted run, accept the expected payload, refuse a mismatched digest and producer before writes or OIDC exchange, and exercise recovery from original bytes. Keep the current publishing path until both owners accept parity. At cutover, enable only one normal publishing path and retain recovery for supported historical releases.

**Open for CiCd.** The current shared archive rejects extra members. Can a hash-bound companion carry the deployment and recovery evidence, or is a shared inventory extension needed? Confirm how the selected environment preserves Memories approval and NuGet Trusted Publishing identity. No custom signing service is proposed.

Sources: [Current Memories release workflow](https://github.com/Hexalith/Hexalith.Memories/blob/ab6bbfa6/.github/workflows/release.yml), [Builds release workflow](https://github.com/Hexalith/Hexalith.Builds/blob/b8db475b152bca412d2d2cc03fb75b4f700b5817/.github/workflows/release.yml), [Builds publisher](https://github.com/Hexalith/Hexalith.Builds/blob/b8db475b152bca412d2d2cc03fb75b4f700b5817/Github/publish/action.yml), [GitHub artifact validation](https://docs.github.com/en/actions/tutorials/store-and-share-data#validating-artifacts).
