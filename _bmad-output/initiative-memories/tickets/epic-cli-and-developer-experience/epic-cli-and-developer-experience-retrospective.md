---
type: "retrospective"
epic: "epic-cli-and-developer-experience"
title: "CLI & Developer Experience retrospective"
sources: ["_bmad-output/initiative-memories/archive-v6/retrospectives/epic-7-retro-2026-04-29.md"]
---

# CLI & Developer Experience retrospective

## epic-7-retro-2026-04-29

Exact original: `_bmad-output/initiative-memories/archive-v6/retrospectives/epic-7-retro-2026-04-29.md`

# Epic 7 Retrospective: CLI & Developer Experience

Project: Hexalith.Memories  
Facilitator: Amelia (Developer)  
Project Lead: Jerome  
Status: Complete  
Source evidence: `sprint-status.yaml`, Epic 7 story files, `epics.md`, `architecture.md`, `prd.md`, Epic 6 retrospective, `deferred-work.md`

## Epic Review

Epic 7 delivered the developer-facing CLI and completed the Gate 3 developer-experience surface. The completed stories were:

- 7.1 CLI Foundation and Command Structure
- 7.2 Output Formats and Explain Display
- 7.3 Actionable Error Messages and Discoverable Actions
- 7.4 Quickstart and Documentation
- 7.5 Search and Access Telemetry

All five stories are marked `done` in sprint status. The epic itself is also marked `done`; this retrospective closes the remaining `epic-7-retrospective` entry.

## Facilitation Snapshot

Amelia (Developer): "Jerome selected Epic 7 directly, so we are reviewing the CLI and developer-experience track rather than re-running epic discovery."

Alice (Product Owner): "From the product side, Epic 7 turned Memories from a backend into something a developer can actually approach: install a tool, configure an endpoint, search, inspect, recover from errors, run a quickstart, and see telemetry."

Winston (System Architect): "The strongest architectural move was the `Client.Rest` boundary. It kept CLI code honest, reusable, and one-way: CLI to REST client to Contracts. Server did not learn about the CLI."

Murat (Test Architect): "The quality posture was uneven early, then improved. Story 7.5 initially deferred some topology-heavy trace checks, but Epic 8 later closed the authoritative telemetry proof."

Paige (Technical Writer): "The docs became part of the product surface: CLI config, output formats, quickstart, experimental APIs, and telemetry all gained canonical references."

## What Went Well

- The CLI was introduced with a coherent command shape instead of ad hoc commands. `memories` exposes the expected groups and keeps unfinished areas explicit through stubs.
- The endpoint-resolution contract became concrete and testable: flags, environment, user config, and default resolution are visible through `memories config show`.
- Output formats were treated as a contract, not presentation glue. Story 7.2 added formatter infrastructure, a schema-versioned JSON envelope, table output, and golden tests for 7.1 compatibility.
- Explain output preserved the product trust boundary. The CLI surfaces composite and per-axis scores while keeping the relevance caveat visible.
- Error handling moved from raw plumbing failures to a typed, actionable surface. Story 7.3 split domain and plumbing failures, added recovery suggestions, and extended JSON mode with an `error` envelope.
- Empty states became useful instead of blank. Search and tenant-list outputs gained next-action guidance while preserving script-friendly JSON and table behavior.
- Story 7.4 turned onboarding into a guided flow with explicit prerequisites, health probing, sample tenant/case setup, sample ingestion, validation search, and dry-run support.
- Story 7.5 connected developer operations to observability: traces, metrics, per-tenant access telemetry, and a CLI-friendly telemetry summary surface.
- Review discipline was strong. Each story contains explicit review findings and remediation notes, including decision records for scope boundaries and bridge behavior.

## Challenges

- Story 7.1 had to make a framework choice under prerelease package constraints. The team accepted `System.CommandLine` beta usage and contained the warning surface rather than blocking the epic.
- Scope pressure recurred. Several stories had to state what did not ship, especially full command implementations, rich quickstart cleanup, and telemetry storage beyond structured logs.
- The CLI contract grew quickly. Output formatters, JSON envelopes, error envelopes, and telemetry summary payloads introduced multiple schema surfaces that must be protected from drift.
- Some parsing and transport edge cases remain deferred: non-integer parser errors, subpath endpoint handling, formatter cancellation, encoded path segment IDs, and non-finite scores.
- Quickstart exposed server-contract reality. `CreateTenantAsync`, `CreateCaseAsync`, and `IngestAsync` support the wizard, but workflow-id and polling semantics diverged from early story wording. The implementation is more honest than the first spec, but the spec needs reconciliation.
- Several quickstart edge cases remain low-risk but named: dual-stack port checks, stable case selection after repeated failed runs, raw probe-error suggestions, and client-side ingest content-size guard.
- Telemetry proof needed a follow-on. Story 7.5 had substrate coverage, then Epic 8 stories supplied stronger Tier-2 and Tier-3 evidence for trace and audit behavior.

## Key Insights

1. A developer tool needs contracts as much as code. CLI output, errors, exit codes, and JSON envelopes are public API.
2. Bridge behavior must have a single owner. Story 7.1 and 7.2 temporary messages were explicitly replaced by richer 7.3 handling, avoiding duplicate or contradictory UX.
3. Quickstart should isolate failure origin. The useful part is not that it runs a happy path; it tells the developer which subsystem failed and what to try next.
4. Telemetry claims need topology evidence. Unit and substrate tests are necessary, but trace propagation and audit logs are only truly credible when exercised through the deployed shape.
5. Documentation is a runtime support surface for a CLI product. Config, formatting, quickstart, telemetry, and experimental API docs reduce support load and prevent ambiguous usage.

## Previous Retrospective Follow-Through

Epic 6 produced five follow-through items. Epic 7 applied several of them, with a few still active:

- Keep retry-classification debt visible: In progress. Epic 7 did not directly close the Epic 6 retry-classification item, but it preserved deferred-work discipline and error cataloging as the place for visible debt.
- Preserve integration evidence as the standard for resilience work: Completed for the Epic 7 telemetry path through Story 7.5 plus Epic 8 validation. Story 8.4 later accepted the HTTP-hop Tier-3 proof referenced by Story 7.5.
- Tighten persistent-test cleanup guidance: In progress. The `deferred-work.md` entries from Story 6.4 remain visible and should not be treated as closed by Epic 7.
- Keep operations docs linked from developer-facing entry points: Completed. README and `docs/dev/*` now link CLI config, output formats, quickstart, telemetry, and operations references.
- Carry enforceable operations criteria into operations work: Completed and continuing. Epic 7 repeatedly converted product claims into tests, schema guards, and explicit acceptance criteria.

Amelia (Developer): "The pattern is clear: where we turned guidance into tests or schema guards, the epic stayed stable. Where we left behavior as prose, follow-up debt remained."

Murat (Test Architect): "That is the lesson I want carried forward: every operational claim needs an executable witness or a named deferral."

## Next Epic Preview

The nominal next epic after Epic 7 is Epic 8: Observability and System Health. At the current sprint-status state, Epic 8 is already marked `done`, so this section is a continuity assessment rather than a future kickoff plan.

Epic 8 depended on Epic 7 in concrete ways:

- Story 8.4 depended on Story 7.5's trace and audit substrate to prove CLI-to-server trace continuity and access telemetry behavior in the deployed topology.
- Story 8.5 depended on the same telemetry foundation while strengthening Redis/FalkorDB span visibility.
- Epic 8 health and consistency surfaces benefit from the CLI patterns established in Epic 7: actionable errors, stable JSON output, and discoverable next actions.
- The telemetry summary endpoint introduced in 7.5 created an operator-facing read model that Epic 8 had to keep aligned with OpenTelemetry as the source of truth.

Alice (Product Owner): "Epic 8 was the right follow-on. Epic 7 made developer interaction usable; Epic 8 had to prove operators can trust the system."

Winston (System Architect): "The dependency was especially sharp around telemetry. Once a CLI promises trace and audit visibility, the next epic must validate it in the real topology."

## Readiness Assessment

Testing and Quality: Strong overall. Story records show focused unit and integration evidence, golden-output tests, schema guards, error-catalog drift tests, and later Epic 8 telemetry proof. Some topology-heavy and parser-edge concerns remain explicitly deferred.

Deployment and Release State: Epic 7 capability is complete in the repository. First real package release and maintainer-side release settings are governed by the post-MVP operations track, not by this epic.

Stakeholder Acceptance: Sprint status marks Epic 7 and all five stories as `done`; no conflicting stakeholder feedback was found in reviewed artifacts.

Technical Health: Healthy enough to close, with bounded residual debt around CLI parsing, endpoint edge cases, quickstart spec reconciliation, and experimental client API surface.

Unresolved Blockers: None blocking Epic 7 retrospective closure.

## Action Items

1. Triage Epic 7 CLI deferred items before expanding the CLI command surface.
   Owner: Amelia (Developer)
   Category: Technical debt
   Success criteria: `deferred-work.md` entries from Stories 7.2 and 7.4 are either closed, promoted to a story, or explicitly accepted before related command groups are broadened.

2. Reconcile quickstart-support API documentation with the implemented workflow-id contract.
   Owner: Paige (Technical Writer)
   Category: Documentation
   Success criteria: `docs/dev/experimental-apis.md` and any touched quickstart story/spec text state that tenant creation and ingestion return workflow identifiers and require polling.

3. Keep CLI JSON envelope and error-envelope compatibility guarded.
   Owner: Winston (System Architect)
   Category: Architecture
   Success criteria: future CLI stories add compatibility tests for any change to `schemaVersion`, `command`, `data`, or `error` shape.

4. Treat trace and audit proof as topology-sensitive.
   Owner: Murat (Test Architect)
   Category: Quality
   Success criteria: future observability changes include either deployed-topology trace/audit evidence or an explicit deferral with a re-open trigger.

5. Preserve the distinction between telemetry source of truth and CLI convenience views.
   Owner: John (Product Manager)
   Category: Product process
   Success criteria: future status or telemetry stories state whether the source of truth is OpenTelemetry, structured logs, server state, or a CLI summary endpoint.

6. Keep quickstart local-dev assumptions visible.
   Owner: Amelia (Developer)
   Category: Product safety
   Success criteria: quickstart docs and command suggestions continue to warn against exposing the wizard as an untrusted shared-infrastructure provisioning surface.

## Significant Discovery Check

No Epic 7 discovery requires changing the direction of Epic 8. Epic 8 was the correct follow-on and is already complete.

The significant carry-forward is narrower: Epic 7 introduced public CLI contracts that future work must treat as compatibility surfaces. The biggest risk is not missing functionality; it is accidental drift in command output, JSON envelopes, exit codes, and telemetry schema.

Amelia (Developer): "Epic update required: no."

Winston (System Architect): "Contract-drift prevention required: yes. That is the real carry-forward."

## Commitments

- Treat CLI output and exit behavior as public API.
- Keep JSON schemas additive unless a deliberate compatibility break is recorded.
- Replace bridge UX in the story that owns the final behavior.
- Keep quickstart support APIs marked experimental until first-class CLI commands consume them.
- Require executable evidence for telemetry and audit claims.
- Keep deferred work visible instead of burying it in story notes.

## Closure

Amelia (Developer): "Epic 7 is complete from a story perspective and ready to close retrospectively."

Alice (Product Owner): "The developer journey is now coherent: configure, search, understand, recover, and observe."

Winston (System Architect): "The architecture held. The CLI stayed outside the server and used contracts rather than shortcuts."

Murat (Test Architect): "Residual risk exists, but it is named, bounded, and testable when touched next."

Paige (Technical Writer): "The documentation surface now matches the CLI surface closely enough that users are not forced to infer behavior from code."

Jerome (Project Lead): "Epic 7 retrospective requested and recorded."

