---
type: "epic"
title: "Future Web UX Composition & Accessibility"
parent: "initiative-memories"
status: "done"
covers: []
sources: ["_bmad-output/initiative-memories/archive-v6/epics.md"]
---

# Future Web UX Composition & Accessibility

## Description

**Lifecycle label:** Future Web UI / UX Accessibility.

## Outcome

**Lifecycle label:** Future Web UI / UX Accessibility.

## Requirements

- No standalone functional requirement is assigned by the coverage map. The original source explains this epic's foundation/operational role.

## Constraints

Only the source scope, gates and dependency decisions apply. Do not infer completion of successor or independently owned work.

## Done when

**Lifecycle label:** Future Web UI / UX Accessibility.

## References

- planning — `_bmad-output/initiative-memories/archive-v6/epics.md` (Epic 17)

## Original scope and routing notes

**Lifecycle label:** Future Web UI / UX Accessibility.

Future web users can inspect evidence, scope, sources, graph context, case activity, operator health, benchmark results, and MCP packets through FrontComposer/Fluent UI compositions with responsive and accessible behavior.

**Scope note:** This epic records story coverage for UX Design Specification requirements that are explicitly future web UI work. It is not part of MVP readiness unless a later approved sprint change pulls web UI implementation forward.

**UX implementation boundary:** Epic 17 web work is FrontComposer-first and Fluent UI Blazor V5-only. Components must consume FrontComposer shell/composition primitives and Fluent UI Blazor V5 primitives before creating Memories-specific wrappers. Raw semantic markup and scoped CSS may be used only for unavoidable container/layout gaps with no component equivalent, and must not recreate Fluent theme primitives, controls, status treatments, typography ramps, color roles, or spacing systems. Any exception requires an explicit conformance-test allowlist entry and removal condition.

**Readiness note:** Story 17.6 is the current conformance gate for the host-less web RCL. It does not close product-route browser, axe, forced-colors, reduced-motion, zoom/reflow, touch, or manual screen-reader validation gaps. Story 17.7 is the scheduled browser/assistive-technology gap-closure story for those fail-closed dimensions.

**Execution gate:** Any future Epic 17 implementation or reopened Story 17.2-17.5 work must verify Story 17.6 completion evidence first and must reuse its conformance tests. If `story_execution_order` is present in sprint status, tooling must treat 17.6 as the preflight regardless of numeric suffix.

**Query-pipeline note (2026-07-25):** When web question-answering is pulled forward, adopt a planner → executor → synthesis pipeline over the Evidence Packet (a lightweight planning pass selects axes/tools; the executor fans out in parallel and normalizes results into the Evidence Packet; synthesis answers with citations and caveats), per the Cerebras knowledge-base findings (`research/cerebras-knowledge-base-findings-2026-07-25.md`, finding D6).

**UX-DRs covered:** UX-DR5, UX-DR6, UX-DR15, UX-DR16, UX-DR20, UX-DR21, UX-DR22, UX-DR23, UX-DR24, UX-DR26, UX-DR27, UX-DR29, UX-DR30, UX-DR31, UX-DR32, UX-DR33, UX-DR34, UX-DR35, UX-DR36, UX-DR37, UX-DR38, UX-DR39, UX-DR40

## Notes

- Retrospective: `_bmad-output/initiative-memories/tickets/epic-future-web-ux-composition-and-accessibility/epic-future-web-ux-composition-and-accessibility-retrospective.md`
