---
type: "feature"
ticket: 7
title: "Runnable Web Specimen and Browser/AT Accessibility Gap Closure"
status: "done"
v6_key: "17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure.md"]
---

# Runnable Web Specimen and Browser/AT Accessibility Gap Closure

# Story 17.7 Handoff: Runnable Web Specimen and Browser/AT Gap Closure

Status: done

## Implementation Summary

Story 17.7 added a test-only Memories web specimen lane. It closes the automated non-product Chromium specimen coverage gap and keeps product-route, full WCAG/AT, broad browser, and source-owned touch-target claims fail-closed:

- Shared fixture and route manifest library under `tests/Hexalith.Memories.Web.Specimens`.
- Non-product Blazor host under `tests/Hexalith.Memories.Web.SpecimenHost` serving `/__memories/specimens`.
- Playwright + axe workspace under `tests/Hexalith.Memories.Web.E2E`.
- Existing bUnit fixture classes now delegate to the shared specimen library.
- `Epic17ValidationInventory` now distinguishes browser-specimen evidence from fail-closed product-route, axe-incomplete, horizontal-overflow, touch-target, non-Chromium, touch-device, and screen-reader gaps.

## Evidence

See `tests/test-summary-17-7-browser-at-gap-closure.md`.

## Residual Fail-Closed Items

- Product-route validation.
- Full axe/WCAG clearance for known `aria-prohibited-attr` incomplete findings.
- Non-Chromium browser matrix.
- Source-owned remediation or waiver for data-heavy horizontal overflow.
- Source-owned remediation or waiver for measured under-44px touch targets.
- Manual touch-device target confirmation.
- OS screen-reader pass and live AT focus behavior.
- Existing RCL benchmark happy-state progress-bar axe remediation.

## Original planning acceptance criteria

**Given** Story 17.6 conformance evidence is complete
**When** the browser validation host is created
**Then** a minimal runnable Memories web specimen app exposes existing Epic 17 RCL components through stable fixture routes for Evidence Cockpit, Trust Strip, Scope Header, Source Citation Stack, Retrieval Axis Breakdown, Graph Path Summary, Recovery Action Panel, Evidence Grid, Command Surface, Interaction Form, Filter Summary, Case Activity Trail, Ingestion Lifecycle Tracker, Operator Health Matrix, Benchmark Result Comparator, Agent Packet Inspector, and Lens Shell
**And** the specimen uses existing contract fixtures and does not introduce new Evidence Packet semantics, backend dependencies, product workflows, public APIs, package versions, or FrontComposer framework changes.

**Given** Playwright validation runs against the specimen
**When** each route is scanned
**Then** smoke checks and `@axe-core/playwright` scans fail on zero target nodes, record selector/route/fixture metadata, and cover accessible names, ARIA validity, heading order, focusable controls, color contrast where supported, and WCAG 2.2 AA tags where the local axe/tooling stack supports them.

**Given** browser media and layout validation runs
**When** the specimen is tested at the Epic 17 viewport set and required media conditions
**Then** forced-colors/high-contrast, reduced-motion, zoom/reflow, and 44x44px touch-target checks produce bounded evidence for trust-critical fields and controls, with any unsupported browser/tooling dimension kept fail-closed in the evidence matrix rather than treated as passed.

**Given** manual accessibility validation is performed
**When** at least one screen-reader pass is completed for a trust workflow
**Then** the evidence names the workflow script, viewport, browser, operating system, screen reader or checklist method, tester/date, pass/fail result, defects, severity, owner, waiver state, and release disposition; preferred initial pass is NVDA with Edge or Chrome on Windows unless unavailable.

**Given** browser, axe, screenshot, trace, copied-text, and manual evidence artifacts are produced
**When** they are archived or summarized
**Then** they are bounded, relative-path-safe, sanitized for secrets, bearer tokens, raw payload fragments, tenant-sensitive diagnostics, local absolute paths, provider internals, stack traces, and restricted source details, and the redaction scan result is included in the evidence summary.

**Given** the story completes
**When** `Epic17ValidationInventory.Gaps` is reviewed
**Then** the prior Playwright/axe, color-contrast, forced-colors, reduced-motion, zoom/reflow, touch-target, screen-reader, and live keyboard focus-trap/focus-return gaps are either resolved with evidence rows or remain fail-closed with explicit owner, severity, waiver state, and release disposition.

**Target artifacts:**

- `tests/Hexalith.Memories.Web.SpecimenHost/**` or the equivalent test-only runnable specimen host path selected during implementation
- `tests/Hexalith.Memories.Web.E2E/**` or the equivalent Playwright project path selected during implementation
- `tests/Hexalith.Memories.Web.Tests/Components/Validation/Epic17ValidationInventory.cs`
- `tests/Hexalith.Memories.Web.Tests/Components/Validation/Epic17InventoryTests.cs`
- `_bmad-output/initiative-memories/evidence/tests/test-summary-17-7-browser-at-gap-closure.md`
- `_bmad-output/initiative-memories/archive-v6/build-records/17-7-runnable-web-specimen-and-browser-at-accessibility-gap-closure.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`

**Out of scope:**

- Production web application launch or product-route commitment beyond a test/specimen host
- New Evidence Packet semantics, backend calls, ingestion/search behavior, MCP behavior, CLI behavior, storage behavior, or tenant-isolation policy changes
- Broad FrontComposer framework redesign
- Fluent UI package upgrade beyond the current pinned V5 prerelease
- Recursive submodule initialization or casual submodule changes


---
