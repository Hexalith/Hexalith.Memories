---
title: 'Discover public serialization contracts by type ownership for DW-328'
type: 'chore'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Remove type-name suffix exclusions from public contract serialization coverage. Preserve exclusions for genuine noncontract infrastructure using already available type information or explicit types.

Given a public V1 payload type, when its name ends in a former exclusion suffix, then the coverage test still requires it to be serializable. Given current converter, context, and static infrastructure, then discovery still covers the intended contract set.

</frozen-after-approval>

## Implementation Notes

- The reflection filter uses CLR type shape. `MemoriesJsonContext`, `EdgeTypeDefaults`, and `EdgeTypeTaxonomy` are static classes and are excluded by `IsAbstract`. `CamelCaseStringEnumConverter<TEnum>` is an open generic and is excluded by `ContainsGenericParameters`. The generated context is internal.
- The isolated Debug source-reference build of `tests/Hexalith.Memories.Contracts.Tests/Hexalith.Memories.Contracts.Tests.csproj` passed with zero warnings and errors. The before and after `dotnet exec ... -class "*PublicContractSerializationCoverageTests" -preEnumerateTheories -list tests` outputs matched exactly across 150 coverage cases. Unfiltered execution passed all 618 contract tests.
- A disposable MSBuild import added four public V1 payload types with an unsupported `Action` property. A type ending in each former suffix and a type beginning with the former converter prefix each produced the expected serialization failure at `$.Handler`. The other 150 coverage cases passed in that mutation run.
- Remediation runtime checklist applicability is N/A for test discovery.

## Review Triage Log

- Verified the current contract set stays at 150 discovery cases. Four separate synthetic payloads with the formerly excluded names failed as expected without adding artificial production payloads.
