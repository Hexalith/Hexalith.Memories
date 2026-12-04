---
type: "feature"
ticket: 6
title: "Zot Release Contract Alignment"
status: "done"
v6_key: "26-6-zot-release-contract-alignment"
sources: []
---

# Zot Release Contract Alignment

No separate v6 build record was found. This status comes from the archived tracker or explicitly recorded planning status.

## Original planning acceptance criteria

**Given** semantic-release evaluates a commit that does not produce a release,
**When** the Release workflow runs,
**Then** it completes without attempting registry authentication or container pushes.

**Given** semantic-release reaches the container publish command,
**When** the publisher authenticates,
**Then** it consumes `HEXALITH_ZOT_REGISTRY`, `HEXALITH_ZOT_USERNAME`, and `HEXALITH_ZOT_API_KEY`,
**And** missing publish credentials fail at the publish boundary with an actionable, secret-safe message.

**Given** the default Hexalith Zot registry convention,
**When** Server and MCP images are built, rendered, verified, or published,
**Then** their targets are `registry.hexalith.com/memories:<version>` and `registry.hexalith.com/memories-mcp:<version>`,
**And** build-only validation remains credential-free,
**And** immutable-tag digest reconciliation and aggregate publication evidence remain intact.

**Given** release workflow and publisher fixtures run,
**Then** they reject early unconditional login, legacy secret names, and legacy nested repository names.
