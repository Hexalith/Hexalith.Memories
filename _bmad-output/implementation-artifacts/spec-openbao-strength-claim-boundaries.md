---
title: 'Match complete strength claims in the OpenBao runbook guard'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The OpenBao documentation guard mistakes the substring `Production ha` in `Production had` for a prohibited availability claim.

**Approach:** Match complete forbidden words or phrases in the full runbook, retaining case-insensitive, hard-wrap-tolerant matching. Add regression coverage for benign prose and real claims; leave the runbook and deployment unchanged.

</frozen-after-approval>

## Implementation Notes

- Test-only change in `OpenBaoPlatformDocumentationTests.cs`. The detector normalizes hard wraps, checks the original vocabulary for complete words or phrases, and keeps case-independent matching across the whole runbook. Markdown underscores can delimit an emphasized phrase.
- The failing baseline was reproduced at `2a77b37b530308ac44191e6117b204086b30fd1a`. Story 31.1 AC2 is historical-reference-only. Its ban on strength claims remains unchanged. The remediation runtime checklist does not apply because this is a documentation-guard test.
- Eleven examples protect the actual false positive, benign negative wording, and every forbidden spelling, including mixed case, Markdown punctuation, and a hard wrap.
- `dotnet build Hexalith.Memories.slnx --configuration Release -m:1` succeeded with no warnings or errors. The focused documentation class passed all 24 cases, and the full Release Server test project passed all 3,692 cases.

## Review Triage Log

- Low, unchanged. Emphasis inside a word or between words is not rendered by the raw-source guard. The original substring scan had the same behavior and the runbook does not use either example. Adding a Markdown renderer is outside this focused fix.
- Low, unchanged. The existing whitespace normalizer joins blank lines as well as hard wraps. Neither the old nor the new matcher distinguishes Markdown blocks, and the current runbook passes the whole-file check. Introducing a block-aware interpretation is outside this focused fix.
- Low, fixed. The vocabulary summary now states that the guard applies to the whole runbook and accurately describes its supported spellings.
