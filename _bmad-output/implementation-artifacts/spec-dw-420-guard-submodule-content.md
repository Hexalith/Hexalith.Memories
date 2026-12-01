---
title: 'Detect incomplete source checkouts for DW-420'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

`CheckSubmodules` accepts a dependency checkout as soon as it finds a `.git` marker. A disposable MSBuild fixture reproduced a successful check with missing dependency files, followed by the expected failure when the EventStore marker was removed.

Make the same guard diagnose an incomplete checkout before source builds proceed. Verify the marker and a representative required file at the same candidate root. Preserve the supported root layouts, the required dependency inventory, and package builds. Exercise the actual target with a disposable fixture that leaves the real checkouts intact.

</frozen-after-approval>

## Implementation Notes

- The guard uses an item-specific tracked file alongside the Git marker in each candidate root. EventStore and FrontComposer discovery skip incomplete preferred roots so a complete sibling can still supply the source project.
- The test fixture copies the actual props into a private workspace. It exercises direct, parent-references, sibling and explicit resolved roots, plus missing markers, missing files, a directory in place of a file, markers and files split across roots, preferred-root fallback and package mode.
- The focused Release build succeeded with zero warnings and errors. The isolated `SubmoduleGuardTests` run passed 11 tests with zero failures or skips. The Debug `CheckSubmodules` target also passed against the real checkout.
- Review established that a selected root must satisfy the check even when a separate default checkout is complete. The verification fixture now pins the SDK with `global.json`, clears inherited source selection variables, and covers invalid selected roots, enclosing source roots and hosted exemptions. The guard distinguishes missing Git markers from missing tracked files and gives repair guidance for each.
- The final focused Release build passed with zero warnings and errors. All 19 guard tests passed with zero skips, including when the test invocation supplied conflicting source-selection environment values. The Debug guard passed on the actual checkout.

## Review Triage Log

- Medium, fixed. An invalid explicit source root could pass when another checkout was complete. The selected root must now supply both its Git marker and required file. The regression also rejects a directory at the expected file path.
- Low, existing behavior. When the Builds package catalog is absent, SDK evaluation reports MSB4019 before the guard target can run. The build already stops with a missing import diagnostic.
- Medium, fixed. An initialized checkout at the recorded revision can retain a missing tracked file after `git submodule update --init`. The incomplete-checkout diagnostic now asks the developer to inspect local changes and restore the missing file.
- Medium, fixed. The fixture now exercises enclosing EventStore, Platform, and FrontComposer roots and the hosted Tenants and FrontComposer exemptions.
- Medium, fixed. The fixture uses the repository's SDK pin for child MSBuild invocations.
- Medium, fixed. The child process removes inherited source selection properties. The focused run supplied conflicting values to verify isolation.

## File Scope

Allowed files for this story:

- `_bmad-output/implementation-artifacts/spec-dw-420-guard-submodule-content.md` - build and review record
- `Directory.Build.props` - source checkout detection and guard
- `tests/Hexalith.Memories.Server.Tests/NaturalLanguage/SubmoduleGuardTests.cs` - isolated MSBuild regressions
