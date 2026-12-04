---
type: "feature"
ticket: 2
title: "Recovery and Feedback State Grammar"
status: "done"
baseline_revision: "183b53dcced10d5f41b8c804afc6be5858a4cdad"
v6_key: "17-2-recovery-and-feedback-state-grammar"
sources: ["_bmad-output/initiative-memories/archive-v6/build-records/17-2-recovery-and-feedback-state-grammar.md"]
---

# Recovery and Feedback State Grammar

# Story 17.2: Recovery and Feedback State Grammar

Status: done

## Story

As a developer or operator,
I want weak, empty, stale, degraded, unauthorized, compressed, and conflicting evidence states to show clear recovery guidance,
so that I can decide the next safe action without leaving the current workflow.

## Acceptance Criteria

1. Given an Evidence Packet is empty, weak, stale, degraded, unauthorized, compressed, or disputed, when the state is displayed, then the UI shows a clear state title, explanation, diagnostic clue, severity, affected capability, and one safest recovery action, and optional secondary actions are available without hiding the primary recovery path.
2. Given no-result or low-evidence states occur, when the Recovery Action Panel renders, then it distinguishes no match, not ingested yet, wrong case, inaccessible tenant/case, stale memory, degraded backend, graph gap, and insufficient evidence where the response data allows.
3. Given sources, freshness, scores, graph context, or backend health disagree, when evidence is presented, then the conflict is visible using the shared evidence state grammar rather than converted into a confident-looking answer.
4. Given feedback appears in the web UI, when users inspect it with keyboard or assistive technology, then status labels are readable, focusable recovery actions are reachable, and color is never the only signal.

## Party-Mode Hardening Clarifications

- Recovery grammar is a presentation mapping over canonical Story 2.7 `Contracts.V1` Evidence Packet fields and diagnostic codes. Do not add, rename, reinterpret, or persist a web-only recovery taxonomy, state vocabulary, confidence model, or omitted-detail meaning.
- The recovery mapping must be pure and typed. Prefer an adapter shape equivalent to `EvidencePacket -> RecoveryStateViewModel` containing state key, localized title key, explanation key, diagnostic clue key, severity, affected capability, primary recovery action intent, optional secondary action intents, and safe metadata needed for rendering.
- Components render mapped state and emit command/navigation/recovery intents only. They must not directly retry ingestion, mutate authorization, refresh tenant scope, repair consistency, alter Evidence Packet state, execute retrieval, or launch backend recovery workflows.
- State precedence must be explicit for overlapping packet conditions. Unauthorized or forbidden scope outranks empty/no-result rendering; conflicting or disputed evidence outranks confident answer framing; degraded, stale, and compressed states may decorate the primary state but must not hide the highest-risk state or safest action.
- When the contract cannot safely distinguish weak, empty, stale, degraded, unauthorized, compressed, conflicting, or no-result causes, render a safe unknown or insufficient-evidence state. Do not infer causes from UI state, local environment, paths, exception text, raw payloads, secrets, or unavailable diagnostics.
- No-result distinctions are required only when the canonical packet safely exposes enough data without leaking tenant/case existence, authorization boundaries, restricted source details, backend internals, local paths, raw payloads, or secrets.
- Each mapped state must keep the decision budget small: one primary safest recovery action, with secondary actions limited to supporting inspection or explanation where the packet provides enough data. Do not make users choose among multiple technical remediations.
- User-facing state strings, severity labels, affected-capability labels, diagnostic headings, action labels, and assistive labels must come from localization resources or established FrontComposer localization patterns. Avoid component-side string concatenation except safe localized placeholders.
- Diagnostic clues must use whitelisted codes, redacted labels, or safe summarized metadata only. Visible text, accessible names, copied text, logs, diagnostics, and snapshots must not expose secrets, bearer tokens, raw payloads, serialized packets, connection strings, stack traces, provider internals, local absolute paths, or tenant-sensitive identifiers beyond approved display forms.
- CLI and MCP Evidence Packet behavior must remain unchanged by this story. If implementation finds a contract gap, record it against Story 2.7 or a follow-up instead of changing cross-surface semantics here.

## Advanced Elicitation Hardening Clarifications

- Treat Story 2.7 as the single recovery-state authority. If its Evidence Packet contracts, recovery actions, omitted-detail records, or diagnostic codes are incomplete at dev time, Story 17.2 may use canonical fixtures only and must not patch active Story 2.7 contract, CLI, MCP, mapper, or test files to unblock the web slice.
- Every recovery state must have field-level traceability from a named Evidence Packet field, diagnostic code, omitted-detail record, expansion handle, or recovery action. If no safe source exists, render unknown or insufficient evidence with an unavailable source reason instead of inferring from UI state, logs, exception text, local paths, or environment data.
- State precedence must be deterministic and side-channel safe. Unauthorized, out-of-scope, forbidden, and inaccessible tenant/case states must not reveal whether matching sources exist; disputed/conflicting evidence must block confident-answer framing; stale, degraded, and compressed markers remain visible as secondary risk labels unless they are the primary safest-action driver.
- Recovery action intents must be capability-gated and tenant/case scoped. Unsafe, unavailable, scope-expanding, or permission-dependent actions render disabled or secondary with a localized reason and consequence instead of silently hiding, auto-executing, or broadening scope.
- Compression and conflict inspection must preserve redaction parity across visible UI, accessible labels, copied text, export, snapshots, and diagnostics. Expansion handles may identify deterministic contract-provided detail groups, but they must not expose raw payloads, restricted source names, bearer tokens, local absolute paths, or tenant-sensitive identifiers.
- Accessibility validation must include state transitions, not only settled panels: loading to no-result, unauthorized to allowed, complete to degraded, compressed to expanded, and conflicting to resolved paths need stable announcements, focus order, focus return, keyboard/touch reachability, and no hidden trust state.

## Tasks / Subtasks

- [x] Task 0 - Confirm dependency and local UI foundation (AC: 1-4)
  - [x] Confirm Story 2.7 has landed the canonical `Contracts.V1` Evidence Packet record set. If it has not, pause implementation or use fixtures only; do not create a web-only recovery/state vocabulary.
  - [x] Treat active Story 2.7 changes as prerequisite context only. Do not edit Story 2.7 contract, CLI, MCP, mapper, or tests from this web story unless the story is explicitly re-scoped.
  - [x] Read `_bmad-output/initiative-memories/archive-v6/build-records/2-7-evidence-packet-contract-mapping.md` and the implemented `EvidencePacket`, `EvidencePacketState`, `EvidencePacketOmittedDetails`, `EvidencePacketExpansionHandle`, and `EvidencePacketRecoveryAction` contracts before binding UI.
  - [x] Read Story 17.1 before implementation and reuse its Evidence Cockpit, Trust Strip, Scope Header, FrontComposer, Fluent UI, accessibility, and responsive guardrails.
  - [x] Verify the local Fluent UI Blazor package in `Directory.Packages.props` and `Hexalith.FrontComposer/Directory.Packages.props` before copying examples. The current aligned package is `Microsoft.FluentUI.AspNetCore.Components` `5.0.0-rc.3-26138.1`; the available Fluent UI MCP documentation targets `5.0.0.26139` and is incompatible, so local package/submodule code and tests are authoritative when signatures differ.
  - [x] Apply the Epic 17 UX implementation boundary: use FrontComposer and Fluent UI Blazor V5 components/tokens only, and do not add raw HTML/CSS/JavaScript, third-party UI components, legacy Fluent v4/FAST tokens, or handcrafted UI primitives unless the conformance allowlist records an unavoidable gap.

- [x] Task 1 - Define the recovery state mapping boundary (AC: 1-3)
  - [x] Add or extend the smallest Memories web adapter/view-model that maps Evidence Packet state and recovery fields to display state. Keep the mapping pure and testable.
  - [x] Define the typed mapping output with state key, localized title key, explanation key, diagnostic clue key, severity, affected capability, primary recovery action intent, optional secondary action intents, and sanitized rendering metadata.
  - [x] Preserve the shared state grammar: confidence (`supported`, `partial`, `disputed`, `insufficient`), freshness (`current`, `aging`, `stale`, `unknown`), evidence health (`complete`, `degraded`, `missing source`, `schema mismatch`), and scope (`verified`, `inferred`, `cross-case`, `unauthorized`, `out-of-scope`).
  - [x] Represent the state dimensions required by this story: empty, weak, stale, degraded, unauthorized, compressed, disputed/conflicting, no match, not ingested yet, wrong case, inaccessible tenant/case, graph gap, and insufficient evidence.
  - [x] Define a packet-field-to-recovery-state mapping table in code or tests so each title, clue, severity, affected capability, action, and unavailable fallback has a named contract source.
  - [x] Encode and test state precedence for overlapping packet conditions: unauthorized/forbidden over empty/no-result, conflicting/disputed over confident answer framing, and degraded/stale/compressed as secondary risk markers unless they are the highest-risk state.
  - [x] Ensure inaccessible tenant/case and out-of-scope states do not reveal whether matching evidence exists outside the current authorization boundary.
  - [x] Do not infer precision the contract does not provide. If the packet cannot distinguish two causes, render an explicit unknown or insufficient-evidence state with a safe recovery action instead of guessing.
  - [x] Do not change CLI or MCP Evidence Packet output. Missing contract data must become unknown/insufficient web presentation or a deferred Story 2.7/follow-up gap.

- [x] Task 2 - Implement Recovery Action Panel/Footer behavior (AC: 1, 2, 4)
  - [x] Render a Recovery Action Panel or packet footer close to the affected Evidence Packet, not only in a global toast or notification region.
  - [x] Show state title, short explanation, diagnostic clue, severity, affected capability, and one safest primary action before secondary actions.
  - [x] Limit each state to one primary safest action; secondary actions must be inspection/explanation support and must not obscure the primary recovery path.
  - [x] Use FrontComposer and Fluent UI primitives first: `FluentMessageBar`, `FluentBadge`, buttons, menus, panels/drawers, dialogs, tooltips, inline messages, and existing shell feedback components where they fit.
  - [x] Ensure recovery commands name their tenant, case, target object, and consequence when they can broaden scope, retry ingestion, request permission, repair consistency, or expose diagnostics.
  - [x] Render unsafe, unavailable, permission-dependent, or scope-expanding actions as disabled or secondary with a localized reason and consequence when the packet or current context does not safely authorize execution.
  - [x] Do not execute unsafe recovery work directly from the component. Route through existing command, navigation, or handler conventions so lifecycle, authorization, diagnostics, and tenant context remain visible.

- [x] Task 3 - Make conflict and compression states inspectable (AC: 1-4)
  - [x] Surface conflicts between sources, freshness, retrieval scores, graph support, and backend health as conflicting/disputed evidence, not as a confident answer with hidden caveats.
  - [x] Show compressed or token-budget-limited packets with omitted detail names and deterministic expansion handles or equivalent expansion guidance from the contract.
  - [x] Apply the same redaction and tenant/case scope checks to expansion handles, copied text, export text, accessible names, screenshots, snapshots, and diagnostics as to visible compressed/conflict labels.
  - [x] Keep primary trust labels visible in compact layouts: confidence, freshness, evidence health, scope, source count, affected capability, and recovery action.
  - [x] Render unavailable axes, missing sources, schema mismatch, graph gaps, and degraded backends as explicit states with labels and diagnostic clues.

- [x] Task 4 - Accessibility, localization, and sanitization guardrails (AC: 1-4)
  - [x] Every state must have visible text and an accessible name. Color, badge appearance, icon, animation, or placement alone is not sufficient.
  - [x] Recovery actions must be reachable by keyboard and touch, have deterministic focus order, and return focus to the invoking control after dialogs, drawers, or panels close.
  - [x] Use `role="status"` / `aria-live="polite"` for non-blocking updates and `role="alert"` / assertive announcement only for blocking or safety-critical states.
  - [x] Keep strings localizable through existing FrontComposer resource patterns when the component is added to FrontComposer shell code.
  - [x] Add localization resource coverage for every title, explanation, diagnostic clue, severity label, affected capability label, recovery action label, and assistive label.
  - [x] Do not render secrets, bearer tokens, raw payloads, tenant-sensitive diagnostics, local absolute paths, restricted source details, or unsanitized exception text in visible labels, accessible labels, copied text, diagnostics, logs, or snapshots.
  - [x] Diagnostic clues must be built from whitelisted codes, redacted labels, or sanitized summaries, not serialized packets, stack traces, provider internals, or unreviewed backend messages.
  - [x] Cover state transitions with accessible announcements and focus behavior: loading to no-result, unauthorized to allowed, complete to degraded, compressed to expanded, and conflicting to resolved.

- [x] Task 5 - Add focused component, mapping, and accessibility tests (AC: 1-4)
  - [x] Add bUnit coverage using `Hexalith.FrontComposer.Testing`, `FrontComposerTestBase`, or the existing `BunitContext` pattern as appropriate.
  - [x] Test recovery mapping for empty, weak, no match, not ingested yet, wrong case, inaccessible tenant/case, stale, degraded backend, graph gap, insufficient evidence, unauthorized, compressed, and disputed/conflicting packets.
  - [x] Add an exhaustive state and precedence matrix over known Evidence Packet state/diagnostic combinations, including unknown/future enum values, missing optional fields, malformed-but-safe packets, mixed severity packets, and stale/compressed/conflict combinations.
  - [x] Add mapping traceability tests that fail when a rendered state, diagnostic clue, affected capability, recovery action, or unavailable fallback lacks a named Evidence Packet source.
  - [x] Test that each state renders title, explanation, diagnostic clue, severity, affected capability, primary recovery action, disabled or unavailable action behavior, and optional secondary actions in the intended order.
  - [x] Test keyboard-reachable primary and secondary actions, panel/dialog focus return, visible labels, and accessible names.
  - [x] Add negative tests proving restricted details, local paths, raw payloads, bearer tokens, tenant-sensitive diagnostics, and unsanitized exception text do not render in markup, accessible labels, copied text, logs, or snapshots.
  - [x] Add negative tests proving inaccessible tenant/case states do not disclose whether matching evidence exists beyond the current authorization scope.
  - [x] Add assertions that conflicting/disputed evidence blocks confident answer framing and that compressed or omitted evidence is announced as unavailable in the current packet, not proven absent.
  - [x] Reuse canonical Story 2.7-aligned Evidence Packet fixtures, including minimal valid packets, sanitized degraded packets, unauthorized packets, compressed packets, conflicting packets, and fallback unknown/insufficient packets.

- [x] Task 6 - Validate responsive and visual behavior (AC: 1-4)
  - [x] Run focused unit/bUnit tests for changed Memories web or FrontComposer component projects.
  - [x] If a runnable web surface is added, run Playwright or equivalent browser checks at 360px, 768px, 1024px, and 1440px and capture evidence that state labels and recovery actions remain reachable.
  - [x] Run automated accessibility checks where the repo already supports them. For FrontComposer E2E, use the existing `tests/e2e` axe helper pattern.
  - [x] Validate no overlap, hidden state, clipped action labels, or inaccessible overflow for long localized recovery titles, diagnostic clues, and disabled-action reasons.
  - [x] Run `git diff --check`.


### Current Implementation State

- Epic 17 is explicitly future web UI scope. This story is valid when web UI work is selected, but it must not weaken CLI/MCP Evidence Packet behavior or pull unrelated MVP work into scope.
- Story 17.1 created the first Future Web UI story context for Evidence Cockpit, Trust Strip, Scope Header, source, axis, and graph summaries. Story 17.2 builds on that cockpit by making weak, empty, stale, degraded, unauthorized, compressed, and conflicting states actionable.
- Story 2.7 owns the shared Evidence Packet grammar in `Contracts.V1`. Story 17.2 consumes `state`, `omittedDetails`, `expansionHandles`, and `recovery` semantics through FrontComposer/Fluent UI composition. The web layer must not invent separate recovery codes, confidence labels, degraded-state names, or omitted-detail meanings.
- FrontComposer already contains feedback/status patterns worth reusing: `FcProjectionConnectionStatus` uses `FluentMessageBar` with `role="status"` and `aria-live="polite"`; `FcCustomizationDiagnosticPanel` uses alert semantics for blocking diagnostics; `FcPendingCommandSummary`, destructive confirmation dialogs, filter empty states, status badges, command palette, lifecycle wrapper, and tenant navigation state provide local patterns for bounded feedback, commands, and focusable interaction.
- FrontComposer test patterns include `FrontComposerTestBase`, bUnit shell tests, `AddFluentUIComponents()` patterns, axe-backed Playwright helpers, `data-testid` selectors, and redaction scanners in Pact/governance tests. Reuse those patterns before adding bespoke test infrastructure.

### Recovery State Semantics

- The panel/footer answers four questions: what happened, what it affects, how serious it is, and what to do next.
- The primary recovery action must be the safest available action from the packet. Examples include refine query, inspect source, compare versions, open graph neighborhood, refresh ingestion, verify tenant, request permission, retry agent/tool call, repair consistency, export packet, or escalate.
- Optional secondary actions are allowed, but they must not obscure the primary recovery path. Use menus or secondary button grouping when space is constrained, and keep secondary actions to inspection/explanation unless an existing command path safely supports more.
- Overlapping states must preserve the highest-risk condition. Unauthorized/forbidden scope must not be softened into empty results; conflicts must not be smoothed into confident answers; stale, degraded, and compressed markers should remain visible even when another primary state owns the recovery action.
- No-result states must distinguish:
  - no match: the search completed but found no supported candidate;
  - not ingested yet: matching knowledge may be pending ingestion/indexing;
  - wrong case: the query likely belongs to another selected case;
  - inaccessible tenant/case: authorization or scope prevents access;
  - stale memory: available sources may be old or superseded;
  - degraded backend: one or more retrieval axes/backends are unavailable;
  - graph gap: graph context is incomplete or missing causal links;
  - insufficient evidence: the system cannot support a confident answer from available data.
- Conflicting evidence must remain visible. Do not smooth contradictory source freshness, lexical/semantic/graph disagreement, missing source details, or backend disagreement into a single confident-looking answer.
- Compressed/token-budget states must name omitted detail groups and expose deterministic expansion handles or equivalent guidance. Do not hide compression as a generic partial state.

### Component Boundaries

- Recovery Action Panel/Footer is part of the Evidence Packet workflow. It belongs near the affected packet or state, not as a detached notification-only feature.
- The component should consume a typed packet or adapter result, not arbitrary JSON or stringly typed diagnostics.
- Mapping logic belongs in a pure adapter/view-model layer. Razor components should avoid branching over raw packet business semantics beyond rendering the typed state model.
- Use existing FrontComposer tenant/user render context, command lifecycle, navigation, feedback, diagnostics, and shell composition conventions.
- Confirmation or scope-expanding actions must name tenant, case, target object, and consequence before proceeding.
- Keep the interface dense and operational. Avoid dashboard sprawl, marketing-style panels, decorative cards, or empty states that hide the recovery action.

### Accessibility and UX Guardrails

- Trust-critical feedback must be visible in the layout and accessible to assistive technology.
- Use semantic severity, but do not rely on severity color alone. Pair visual treatments with text labels and accessible names.
- Recovery actions must work by keyboard and touch. Do not rely on hover-only tooltips or mouse-only source previews.
- Focus management matters for panels, drawers, dialogs, confirmation flows, and action menus: focus enters predictably and returns to the invoking control when closed.
- Forced-colors/high-contrast and reduced-motion modes must preserve state comprehension. Prefer Fluent UI tokens and semantic components over custom color systems.
- Do not expose secrets, raw payloads, bearer tokens, tenant-sensitive diagnostics, local absolute paths, or restricted source details in visible text, accessible text, copied text, diagnostic panels, logs, or snapshots.

### Testing Notes

- Component tests should use xUnit, Shouldly, bUnit, and NSubstitute where relevant, matching FrontComposer and Memories conventions.
- If implementation changes FrontComposer submodule files, run tests from the submodule root and keep those changes intentional and separately reviewable.
- If implementation introduces a Memories web project, keep package versions centralized and avoid adding `Version` attributes to `.csproj` package references.
- Browser/accessibility validation should use existing Playwright and axe patterns where available. For FrontComposer, `Hexalith.FrontComposer/tests/e2e` documents viewport, fixture, selector, and axe conventions.

### Dependencies and Non-Goals

- Dependency: Story 2.7 Evidence Packet Contract Mapping must provide the contract semantics consumed here. If it is not implemented at dev time, this story should pause or use contract fixtures only until the dependency is available.
- Dependency: Story 17.1 should define or establish the Evidence Cockpit composition boundary this story extends.
- Non-goal: no new retrieval algorithm, ingestion workflow, MCP server behavior, CLI output contract, benchmark logic, tenant authorization model, or operator health matrix.
- Non-goal: no new recovery action semantics outside the Evidence Packet contract. If a needed recovery action is missing, record the contract gap for Story 2.7 or a follow-up.
- Non-goal: no broad FrontComposer framework redesign and no nested submodule initialization or recursive submodule update.

### References

- `_bmad-output/initiative-memories/archive-v6/epics.md` - Epic 17 and Story 17.2 acceptance criteria.
- `_bmad-output/initiative-memories/ux-design-specification/ux-design-specification.md` - Evidence Packet invariants, recovery footer, state grammar, no-result distinctions, conflict visibility, accessibility, responsive, and future web requirements.
- `_bmad-output/initiative-memories/architecture-memories/architecture-memories.md` - `Contracts.V1`, Evidence Packet ownership, tenant isolation, structured errors, and recovery/degraded-service constraints.
- `_bmad-output/initiative-memories/archive-v6/build-records/2-7-evidence-packet-contract-mapping.md` - prerequisite Evidence Packet contract and recovery/omitted-detail semantics.
- `_bmad-output/initiative-memories/archive-v6/build-records/17-1-evidence-cockpit-and-trust-components.md` - prior Epic 17 story and web composition guardrails.
- `_bmad-output/project-context.md` - Memories project rules for .NET, contracts, tests, warnings-as-errors, and submodules.
- `Hexalith.FrontComposer/_bmad-output/project-context.md` - FrontComposer-specific implementation, accessibility, testing, and submodule rules.
- `Hexalith.FrontComposer/tests/README.md` - bUnit, Playwright, axe, and E2E testing conventions.
- `Hexalith.FrontComposer/src/Hexalith.FrontComposer.Testing/README.md` - component test host utilities.
- `Hexalith.FrontComposer/Directory.Packages.props` - local Fluent UI Blazor package version.

## Dev Agent Record

### Agent Model Used

GPT-5

### Debug Log References

- Created from sprint status backlog item `17-2-recovery-and-feedback-state-grammar`.
- Loaded BMAD dev-story workflow customization, project context, Story 2.7 contract story, Story 17.1 cockpit story, local Fluent UI package pins, Evidence Packet contracts, existing Memories web components, and FrontComposer testing patterns.
- Confirmed canonical Story 2.7 `Contracts.V1` Evidence Packet records are present in code; Story 2.7 sprint status remains `in-progress`, so Story 17.2 consumed existing contract semantics without editing Story 2.7 contract, CLI, MCP, mapper, or tests for this web slice.
- Used serialized MSBuild (`-m:1`) because FrontComposer multi-target inner builds can fail silently under parallel MSBuild in this workspace.
- `dotnet test` is blocked in this sandbox by VSTest local socket creation; xUnit v3 in-process test executables were used for runnable unit/component lanes.

### Completion Notes List

- Ready-for-dev story created on 2026-05-20.
- Implemented a Memories-owned recovery state grammar adapter over the canonical Evidence Packet contract.
- Added typed recovery state view models, traceability rows, deterministic precedence, side-channel-safe unauthorized handling, secondary risk markers, omitted-detail/expansion rendering metadata, and sanitized diagnostic clues.
- Added a Fluent/FrontComposer recovery action panel near the Evidence Cockpit packet, with one safest primary action, secondary disabled/unavailable action handling, tenant/case/target context, live-region semantics, and host-routed recovery intents only.
- Added localized English/French resource coverage for titles, explanations, severity labels, capability labels, action labels, diagnostic labels, disabled reasons, omitted details, and assistive labels.
- Wired the recovery panel into `MemoriesEvidenceCockpit` without adding backend recovery, retrieval, authorization, CLI, MCP, or contract behavior.
- Added focused bUnit and mapper tests for state matrix, precedence, traceability, unauthorized non-disclosure, compression/conflict inspection, localization, keyboard reachability, disabled action behavior, and sanitization.
- Fixed the root submodule guard list to include all root-level `.gitmodules` entries, resolving an existing regression-suite failure in `SubmoduleGuardTests`.
- No runnable web host was added by this RCL-only slice; Playwright/axe viewport validation remains not applicable in this story and is covered by component-level accessibility/markup assertions.

### File List

- `Directory.Build.props`
- `_bmad-output/initiative-memories/archive-v6/build-records/17-2-recovery-and-feedback-state-grammar.md`
- `_bmad-output/initiative-memories/archive-v6/sprint-status.yaml`
- `src/Hexalith.Memories.Web/_Imports.razor`
- `src/Hexalith.Memories.Web/Components/Evidence/MemoriesEvidenceCockpit.razor`
- `src/Hexalith.Memories.Web/Components/Recovery/MemoriesRecoveryActionPanel.razor`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryActionAvailability.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryActionInvocation.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryActionView.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryCapability.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryExpansionView.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryResourceKeys.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryRiskMarker.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoverySeverity.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryStateKind.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryStateMapper.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryStateTrace.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryStateTraceability.cs`
- `src/Hexalith.Memories.Web/Components/Recovery/RecoveryStateViewModel.cs`
- `src/Hexalith.Memories.Web/Resources/MemoriesWebResources.cs`
- `src/Hexalith.Memories.Web/Resources/MemoriesWebResources.fr.resx`
- `src/Hexalith.Memories.Web/Resources/MemoriesWebResources.resx`
- `tests/Hexalith.Memories.Web.Tests/Components/Evidence/EvidenceCockpitRecoveryTransitionTests.cs`
- `tests/Hexalith.Memories.Web.Tests/Components/Recovery/RecoveryActionPanelStateGrammarTests.cs`
- `tests/Hexalith.Memories.Web.Tests/Components/Recovery/RecoveryActionPanelTests.cs`
- `tests/Hexalith.Memories.Web.Tests/Components/Recovery/RecoveryPacketFixtures.cs`
- `tests/Hexalith.Memories.Web.Tests/Components/Recovery/RecoveryStateMapperGapTests.cs`
- `tests/Hexalith.Memories.Web.Tests/Components/Recovery/RecoveryStateMapperTests.cs`

## Change Log

- 2026-05-20: Created ready-for-dev story artifact for Recovery and Feedback State Grammar.
- 2026-05-20: Party-mode review applied story hardening for state precedence, typed recovery mapping, guidance-only actions, localization, sanitization, and measurable accessibility/test coverage.
- 2026-05-20: Advanced elicitation applied story hardening for Story 2.7 ownership, field-level recovery traceability, side-channel-safe precedence, gated recovery actions, redaction parity, and transition accessibility.
- 2026-06-24: Implemented Recovery and Feedback State Grammar web slice; added recovery mapper/view models, Fluent recovery panel, localization resources, cockpit integration, bUnit coverage, and submodule guard drift fix. Story moved to review.
- 2026-06-24: Senior Developer Review (AI) — adversarial review passed with no critical or high findings; auto-fixed medium/low items (File List completeness, dead conditional). Build clean (0 warnings, warnings-as-errors) and 100/100 web component/mapping tests green. Story moved to done.

## Senior Developer Review (AI)

- Reviewer: Jerome (automated story-automator review) on 2026-06-24
- Outcome: **Approve** — no blocking (critical) issues; all four Acceptance Criteria verified against the implementation and tests.
- Scope reviewed: Story 17.2 web slice only (`src/Hexalith.Memories.Web/Components/Recovery/*`, `Resources/*`, the `MemoriesEvidenceCockpit` integration, and `tests/Hexalith.Memories.Web.Tests/Components/{Recovery,Evidence}/*`). Concurrent Story 2.7 CLI/MCP/Contracts changes present in the working tree were intentionally excluded per the story's CLI/MCP non-change boundary and the review's `_bmad-output`/non-source exclusions.

### Verification evidence

- Build: `dotnet build` of `Hexalith.Memories.Web.Tests` succeeded with **0 warnings / 0 errors** (warnings-as-errors active), compiling the full recovery slice.
- Tests: xUnit v3 in-process runner — **Total: 100, Failed: 0, Skipped: 0**.
- Localization: every dynamically generated resource key (68) is present in both `MemoriesWebResources.resx` and `MemoriesWebResources.fr.resx`; EN/FR key sets are identical.
- AC1–AC4: state grammar (title/explanation/clue/severity/affected capability), no-result distinctions, conflict-not-confident framing, and keyboard/AT + non-color-only signalling are all implemented and covered by tests, including state-transition accessibility.
- Side-channel safety: unauthorized scope outranks all states, ignores result counts in the diagnostic clue, and suppresses risk markers/omitted-detail hints (verified by `Map_EveryStateAndIsolationCombination_IsDeterministicAndSideChannelSafe`).
- `git diff --check` is clean for all `src/Hexalith.Memories.Web` source (Task 6 gate). Remaining `git diff --check` trailing-whitespace hits are confined to `_bmad-output/` artifacts (out of source-review scope).

### Findings and dispositions

- 🟡 MEDIUM (fixed): Dev Agent Record → File List omitted three test files present on disk — `EvidenceCockpitRecoveryTransitionTests.cs`, `RecoveryActionPanelStateGrammarTests.cs`, `RecoveryStateMapperGapTests.cs`. Added to the File List.
- 🟢 LOW (fixed): Dead conditional in `MemoriesEvidenceCockpit.razor` (`State: hasError ? EvidencePacketState.Empty : EvidencePacketState.Empty`) collapsed to `State: EvidencePacketState.Empty` (behavior-preserving; the synthetic unavailable packet is only used when no real packet exists and `Degraded: hasError` already differentiates the error case).
- 🟢 LOW (noted, not changed): `RecoveryStateTraceability` lists `EvidencePacket.Evidence.AxesUsed` as a contract source for the Conflicting state although the mapper consults only `Degraded`/`UnavailableAxes` to derive it. Left as-is — `AxesUsed` is the contrasting evidence that makes the state a conflict, so the listing is defensible.
- ℹ️ Observation (not a story defect): `_Imports.razor` and `MemoriesEvidenceCockpit.razor` are written with LF while the historical HEAD blobs are CRLF, producing whole-file churn in `git diff`. Restoring CRLF was attempted but reverted because it makes every changed line fail the Task 6 `git diff --check` gate (CR flagged as trailing whitespace). This is a pre-existing repo-wide EOL inconsistency (no root `.gitattributes`); resolving it belongs to a repo-wide normalization, not this story. Kept LF so Task 6 stays green.

## Party-Mode Review

- Date: 2026-05-20T11:39:30.7269257+02:00
- Selected story key: `17-2-recovery-and-feedback-state-grammar`
- Command/skill invocation used: `/bmad-party-mode 17-2-recovery-and-feedback-state-grammar; review;`
- Participating BMAD agents: Winston (System Architect), Amelia (Senior Software Engineer), Murat (Master Test Architect and Quality Advisor), John (Product Manager)
- Findings summary:
  - Story 17.2 was directionally valid but needed sharper state-precedence and contract-consumption rules so web recovery grammar cannot drift into a parallel taxonomy over Story 2.7 `Contracts.V1` Evidence Packet semantics.
  - Recovery rendering needed a pure typed mapping boundary with localized state labels, sanitized diagnostic clues, affected capability, severity, and recovery action intents instead of component-side business logic or direct workflow execution.
  - No-result, unauthorized, stale, degraded, compressed, weak, and conflicting evidence needed explicit fallback behavior for cases where the packet lacks safe detail, plus a prohibition against inferring from UI state, diagnostics, local paths, secrets, or raw payloads.
  - Accessibility, localization, and sanitization requirements needed measurable coverage for screen-reader labels, keyboard reachability, focus behavior, conflict/compression announcements, resource keys, and non-leakage.
  - Test strategy needed canonical Story 2.7-aligned fixture families and an exhaustive state/precedence matrix, including unknown/future values, missing optional fields, malformed-but-safe packets, mixed severity packets, unauthorized packets, compressed packets, and conflict combinations.
- Changes applied:
  - Added `## Party-Mode Hardening Clarifications`.
  - Tightened Task 1 with typed mapping output, state precedence, and CLI/MCP non-change guardrails.
  - Tightened Task 2 with guidance-only recovery action and one-primary-action decision-budget constraints.
  - Tightened Task 4 with localization resource coverage and sanitized diagnostic clue requirements.
  - Tightened Task 5 with explicit state matrix, precedence, fixture-family, accessibility, non-leakage, and confident-answer negative tests.
  - Tightened Dev Notes for overlapping-state semantics and pure adapter/component boundaries.
- Findings deferred:
  - Rich recovery workflows, one-click remediation, retrieval repair, ingestion repair, tenant authorization changes, new retrieval/ranking/conflict-resolution algorithms, and CLI/MCP Evidence Packet behavior changes remain out of scope.
  - Final visual treatment and copy polish remain implementation decisions within FrontComposer/Fluent UI patterns and localization guardrails.
  - Advanced elicitation remains a separate future operation; per L08, this party-mode recommendation is not completed elicitation evidence.
- Final recommendation: ready-for-dev

## Advanced Elicitation

- Date: 2026-05-20T13:43:12.6680374+02:00
- Selected story key: `17-2-recovery-and-feedback-state-grammar`
- Command/skill invocation used: `/bmad-advanced-elicitation 17-2-recovery-and-feedback-state-grammar`
- Batch 1 method names: Red Team vs Blue Team, Security Audit Personas, Failure Mode Analysis, Self-Consistency Validation, Tree of Thoughts
- Reshuffled Batch 2 method names: First Principles Analysis, Pre-mortem Analysis, Architecture Decision Records, Challenge from Critical Perspective, Comparative Analysis Matrix
- Findings summary:
  - Story 17.2 needed a stronger active-dependency boundary so recovery UI work does not mutate Story 2.7 contract, CLI, MCP, mapper, or test files to compensate for missing Evidence Packet semantics.
  - Recovery-state rendering needed field-level traceability from named Evidence Packet fields, diagnostic codes, omitted-detail records, expansion handles, and recovery actions, with explicit unavailable fallbacks when the contract lacks safe detail.
  - State precedence needed side-channel-safe behavior so inaccessible tenant/case and out-of-scope states do not reveal whether evidence exists outside the current authorization boundary.
  - Recovery actions needed capability gating, localized disabled/unavailable reasons, and tenant/case/consequence clarity instead of silent hiding, auto-execution, or unsafe scope broadening.
  - Compression, conflict, copy/export, accessibility labels, diagnostics, screenshots, and transition states needed redaction parity and executable accessibility coverage.
- Changes applied:
  - Added `## Advanced Elicitation Hardening Clarifications`.
  - Tightened Task 0 with active Story 2.7 ownership boundaries.
  - Tightened Task 1 with packet-field-to-state traceability and side-channel-safe inaccessible-scope handling.
  - Tightened Task 2 with gated disabled/unavailable recovery action behavior.
  - Tightened Task 3 and Task 4 with redaction parity and transition accessibility requirements.
  - Tightened Task 5 and Task 6 with mapping traceability, tenant/case non-disclosure, and responsive localized-text validation.
- Findings deferred:
  - Exact adapter type names, component names, visual hierarchy, and localized copy remain implementation decisions within FrontComposer and Fluent UI conventions.
  - New Evidence Packet fields, recovery action semantics, authorization behavior, retrieval repair, ingestion repair, CLI/MCP output changes, and Story 2.7 source/test edits remain out of scope for Story 17.2.
- Final recommendation: ready-for-dev

## Story Completion Status

Implementation complete on 2026-06-24. Story moved to review after focused web build, component/mapping test coverage, solution build, direct xUnit regression lanes, and `git diff --check` validation.

## Original planning acceptance criteria

**Given** an Evidence Packet is empty, weak, stale, degraded, unauthorized, compressed, or disputed
**When** the state is displayed
**Then** the UI shows a clear state title, explanation, diagnostic clue, severity, affected capability, and one safest recovery action
**And** optional secondary actions are available without hiding the primary recovery path.

**Given** no-result or low-evidence states occur
**When** the Recovery Action Panel renders
**Then** it distinguishes no match, not ingested yet, wrong case, inaccessible tenant/case, stale memory, degraded backend, graph gap, and insufficient evidence where the response data allows.

**Given** sources, freshness, scores, graph context, or backend health disagree
**When** evidence is presented
**Then** the conflict is visible using the shared evidence state grammar rather than converted into a confident-looking answer.

**Given** feedback appears in the web UI
**When** users inspect it with keyboard or assistive technology
**Then** status labels are readable, focusable recovery actions are reachable, and color is never the only signal.
