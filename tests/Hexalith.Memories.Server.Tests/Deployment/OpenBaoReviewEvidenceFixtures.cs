// <copyright file="OpenBaoReviewEvidenceFixtures.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using Hexalith.Memories.TestHelpers.Documentation;

using Shouldly;

using static DeploymentRepositoryFiles;
using static OpenBaoPlatformDocumentationTests;
using static OpenBaoPublicationRecords;
using static OpenBaoReviewEvidenceValidator;
using static OpenBaoSoleOwnerCloseoutValidator;

/// <summary>Builds synthetic independent-review and owner-closeout records.</summary>
internal static class OpenBaoReviewEvidenceFixtures
{
    /// <summary>Loads the current records for a pure state-dependent consistency check.</summary>
    internal static Dictionary<string, string> ReadCurrentSecurityRecords() => new(StringComparer.Ordinal)
    {
        ["evidence"] = ReadOpenBaoRecord(EvidenceRelativePath),
        ["story"] = ReadOpenBaoRecord(StoryRelativePath),
        ["runbook"] = ReadDoc(),
        // Preserve the signed section, including repeated newlines, when canonicalizing for its CRLF digest.
        ["decision"] = File.ReadAllText(ResolveRepoPath("_bmad-output/initiative-memories/archive-v6/build-records/" + CloseoutSpec)).ReplaceLineEndings("\n"),
        ["remediation"] = ReadOpenBaoRecord("_bmad-output/initiative-memories/archive-v6/build-records/" + PeerTlsSpec),
        ["context"] = ReadOpenBaoRecord("_bmad-output/initiative-memories/archive-v6/epic-context/epic-31-context.md"),
        ["handoff"] = ReadOpenBaoRecord("docs/governance/openbao-independent-security-review.md"),
        ["epic"] = ReadOpenBaoRecord("_bmad-output/initiative-memories/archive-v6/epics.md"),
        ["sprint"] = ReadOpenBaoRecord("_bmad-output/initiative-memories/archive-v6/sprint-status.yaml"),
    };

    /// <summary>Fixed, minimal pending records for synthetic controls. Fixture construction never
    /// reads the mutable real records or relies on their current pending/signed state.</summary>
    internal static Dictionary<string, string> CreateUnsignedSecurityControl() => new(StringComparer.Ordinal)
    {
        ["evidence"] = $"""
            ## {ReviewerEvaluationHeading}

            **No reviewer signature was obtained.** Synthetic unsigned control.

            | Field | Record |
            | :--- | :--- |
            | Reviewer of record | Historical owner-persona annotation, not independent authority |
            | Evaluation status | **Not signed.** No independent evaluation recorded |
            | Independent reviewer | **unassigned** — independent appointment outstanding |
            | Owner of the blocker | Independent reviewer unassigned; Administrator accountable for scheduling |
            | Scheduling accountable owner | Administrator (`jpiquot`); schedule independent evaluation |
            | Consequence | Both accepted limitations await an independent evaluation |
            | Waiver expiry | 2026-10-26, historical expiry |
            | Reopen trigger | Expiry 2026-10-26 already fired; obtain independent evaluation of current measured profile and both limitations; reassess on seal/ingress/voter changes or Story 31.2 activation |
            | Checkpoint C4b state | `pending` / `not complete` |
            | Checkpoint C5b state | `pending` / `not complete` |
            | Checkpoint C7 state | `pending` / `not complete` |

            ### 9.4 Current independent-review ownership

            As of **2026-11-16**, C4b/C5b/C7 are **pending / not complete**, with **no completion date**.
            Independent reviewer **unassigned**; **Administrator (`jpiquot`) accountable for scheduling and escalation**.
            No independent signed evidence exists. The historical waiver expired on **2026-10-26**.

            Additional read-only checks are outside this synthetic control.
            """.ReplaceLineEndings("\n"),
        ["story"] = $"""
            Status: in-progress

            ## {CheckpointsHeading}

            | Checkpoint | Accountable owner | Required evidence artifact and command | Review state | Completion state | Completion date |
            | :--- | :--- | :--- | :--- | :--- | :--- |
            | C1 - Documentation | Platform Operations | Executed documentation evidence | verified | complete | 2026-11-16 |
            | C2 - Documentation | Platform Operations | Executed documentation evidence | verified | complete | 2026-11-16 |
            | C3 - Documentation | Platform Operations | Executed documentation evidence | verified | complete | 2026-11-16 |
            | C4a - Documentation | Platform Operations | Executed documentation evidence | verified | complete | 2026-11-16 |
            | C5a - Documentation | Platform Operations | Executed documentation evidence | verified | complete | 2026-11-16 |
            | C6 - Documentation | Platform Operations | Executed documentation evidence | verified | complete | 2026-11-16 |
            | C4b - Seal countersignature | Independent reviewer unassigned; Administrator accountable | Current independent evaluation | pending — no countersignature | not complete | — |
            | C5b - Ingress countersignature | Independent reviewer unassigned; Administrator accountable | Current independent evaluation | pending — no countersignature | not complete | — |
            | C7 - Platform evaluation | Independent reviewer unassigned; Administrator accountable | Current independent evaluation | pending — no evaluation | not complete | — |
            """.ReplaceLineEndings("\n"),
        ["runbook"] = $"""
            Independent reviewer: **unassigned**.

            ## {DivergencesHeading}

            | Divergence | Owner | Why it is open | Reopen trigger |
            | :--- | :--- | :--- | :--- |
            | The security reviewer of record is not independent of the platform owner | Administrator accountable for scheduling; independent reviewer unassigned | C4b, C5b and C7 are pending / not complete with no completion date; waiver expired on 2026-10-26 and is historical only | Obtain an independent reviewer and a dated signed evaluation |

            ## {LimitationsHeading}

            Their independent countersignatures remain pending.
            """.ReplaceLineEndings("\n"),
        ["epic"] = """
            ### Story 31.1: OpenBao Platform Hardening and Documentation

            **Status:** in-progress. C4b/C5b/C7 remain pending / not complete. Helm reproduction is separate Platform Operations work.
            """.ReplaceLineEndings("\n"),
        ["sprint"] = """
              # Story 31.1 renamed; synthetic tracking context.
              # Story 31.1 stays in-progress: independent review outstanding.
              # C7 waiver expiry 2026-10-26 has fired; C4b/C5b/C7 are pending/not complete with no completion date.
              epic-31: in-progress
              31-1-openbao-platform-hardening-and-documentation: in-progress
              31-2-runtime-secret-store-migration: ready-for-dev
            """.ReplaceLineEndings("\n"),
    };

    /// <summary>Builds a synthetic signed control in memory. No real record or approval is changed.</summary>
    internal static Dictionary<string, string> CreateSignedSecurityControl()
    {
        const string signer = "independent-security-reviewer";
        const string date = "2026-11-16";
        const string closure = "C4b/C5b/C7 are independently signed / complete by independent-security-reviewer on 2026-11-16";
        Dictionary<string, string> sources = CreateUnsignedSecurityControl();
        string evidence = sources["evidence"];
        evidence = ReplaceTableCell(evidence, ReviewerEvaluationHeading, "Evaluation status", 1,
            $"Signed by {signer} on {date}; covers current measured profile and C4b/C5b/C7; independently evaluated both accepted limitations and the amended AC2 qualifier.");
        evidence = ReplaceTableCell(evidence, ReviewerEvaluationHeading, "Independent reviewer", 1, signer);
        evidence = evidence.Replace("| Checkpoint C7 state |", $"| Evaluator provenance | Verified signature by {signer}; source: synthetic signed review control; method: synthetic signature verification control |\n| Evaluator independence | Reviewer {signer} is independent of Platform Operations owner jpiquot and waiver approver jpiquot; evidence: synthetic independent appointment and signed evaluation control |\n| Checkpoint C7 state |", StringComparison.Ordinal);
        foreach (string checkpoint in new[] { "C4b", "C5b", "C7" })
        {
            evidence = ReplaceTableCell(evidence, ReviewerEvaluationHeading, $"Checkpoint {checkpoint} state", 1, $"signed / complete by {signer} on {date}");
            string key = new MarkdownContractDocument(sources["story"]).GetTableRows(CheckpointsHeading)
                .Single(row => row[0].StartsWith($"{checkpoint} -", StringComparison.Ordinal))[0];
            sources["story"] = ReplaceTableCell(sources["story"], CheckpointsHeading, key, 1, $"Independent reviewer {signer}; Administrator accountable for scheduling");
            sources["story"] = ReplaceTableCell(sources["story"], CheckpointsHeading, key, 3, $"signed by {signer} on {date}; measured profile and both limitations evaluated");
            sources["story"] = ReplaceTableCell(sources["story"], CheckpointsHeading, key, 4, "complete");
            sources["story"] = ReplaceTableCell(sources["story"], CheckpointsHeading, key, 5, date);
        }

        string introduction = new MarkdownContractDocument(evidence).GetSection(ReviewerEvaluationHeading).Split("| Field |", StringSplitOptions.None)[0];
        evidence = ReplaceSectionText(evidence, ReviewerEvaluationHeading, introduction,
            $"\nIndependent evaluation signed by {signer} on {date}, covering the current profile and both accepted limitations. Historical waiver fields remain dated.\n\n");
        evidence = ReplaceTableCell(evidence, ReviewerEvaluationHeading, "Owner of the blocker", 1,
            $"No open independent-review blocker; evaluation signed by {signer} on {date}; Administrator accountable for records");
        evidence = ReplaceTableCell(evidence, ReviewerEvaluationHeading, "Scheduling accountable owner", 1,
            $"Administrator (`jpiquot`); records independent evaluation by {signer} on {date}");
        evidence = ReplaceTableCell(evidence, ReviewerEvaluationHeading, "Consequence", 1,
            $"Both accepted limitations and current measured profile independently evaluated by {signer} on {date}");
        evidence = ReplaceTableCell(evidence, ReviewerEvaluationHeading, "Reopen trigger", 1,
            "Reassess on seal/ingress/voter changes or Story 31.2 activation");
        int summaryStart = evidence.IndexOf("As of **2026-11-16**, C4b/C5b/C7", StringComparison.Ordinal);
        int summaryEnd = evidence.IndexOf("Additional read-only checks", summaryStart, StringComparison.Ordinal);
        evidence = evidence[..summaryStart] + $"{closure}; completion date {date}. Independent reviewer {signer}; Administrator (`jpiquot`) accountable for scheduling and escalation. The historical waiver expired on 2026-10-26. Story 31.1 is done.\n\n" + evidence[summaryEnd..];
        sources["evidence"] = evidence;
        sources["story"] = sources["story"].Replace("Status: in-progress", "Status: done", StringComparison.Ordinal);
        sources["runbook"] = sources["runbook"].Replace("Independent reviewer: **unassigned**", $"Independent reviewer: **{signer}**", StringComparison.Ordinal)
            .Replace("countersignatures remain pending", "countersignatures are complete", StringComparison.Ordinal);
        const string divergenceKey = "The security reviewer of record is not independent of the platform owner";
        sources["runbook"] = ReplaceTableCell(sources["runbook"], DivergencesHeading, divergenceKey, 1,
            $"Administrator accountable for scheduling; independent reviewer {signer}");
        sources["runbook"] = ReplaceTableCell(sources["runbook"], DivergencesHeading, divergenceKey, 2,
            $"{closure}; waiver expired on 2026-10-26 and is historical only");
        sources["epic"] = ReplaceSectionText(sources["epic"], "Story 31.1: OpenBao Platform Hardening and Documentation",
            new MarkdownContractDocument(sources["epic"]).GetSection("Story 31.1: OpenBao Platform Hardening and Documentation")
                .Split('\n').Single(static line => line.StartsWith("**Status:**", StringComparison.Ordinal)),
            $"**Status:** done. {closure}. Helm reproduction is separate Platform Operations work. Independent reviewer {signer}.");
        int commentStart = sources["sprint"].IndexOf("  # Story 31.1 stays in-progress:", StringComparison.Ordinal);
        int commentEnd = sources["sprint"].IndexOf("  epic-31:", commentStart, StringComparison.Ordinal);
        sources["sprint"] = sources["sprint"][..commentStart] + $"  # {closure}; historical waiver expired on 2026-10-26.\n" + sources["sprint"][commentEnd..];
        sources["sprint"] = sources["sprint"].Replace("31-1-openbao-platform-hardening-and-documentation: in-progress", "31-1-openbao-platform-hardening-and-documentation: done", StringComparison.Ordinal);
        return sources;
    }

    /// <summary>Constructs a consistent appointment that supplies no signature or completion date.</summary>
    internal static Dictionary<string, string> CreateAppointedSecurityControl()
    {
        const string reviewer = "independent-security-reviewer";
        Dictionary<string, string> control = CreateUnsignedSecurityControl()
            .ToDictionary(static pair => pair.Key, pair => pair.Value.Replace("unassigned", reviewer, StringComparison.Ordinal));
        control["evidence"] = AddSyntheticEvidenceRow(control["evidence"], "Evaluator independence",
            $"Reviewer {reviewer} is independent of Platform Operations owner jpiquot and waiver approver jpiquot; evidence: synthetic independent appointment control");
        return control;
    }

    /// <summary>Uses fixed, separate checkpoint signatures. No fixture depends on mutable real records.</summary>
    internal static Dictionary<string, string> CreateCheckpointSecurityControl(string[] signedCheckpoints)
    {
        Dictionary<string, string> control = CreateAppointedSecurityControl();
        control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, "Evaluation status", 1,
            "Per-checkpoint evaluations. Only explicitly signed checkpoints are complete.");
        var statements = new List<string>();
        foreach ((string checkpoint, string signer, string date, string scope) in new[]
        {
            ("C4b", "independent-seal-reviewer", "2026-11-16", "static file-based seal"),
            ("C5b", "independent-ingress-reviewer", "2026-11-17", "namespace-wide port 8200 ingress"),
            ("C7", "independent-platform-reviewer", "2026-11-18", C7SignatureScope),
        })
        {
            if (signedCheckpoints.Contains(checkpoint, StringComparer.Ordinal))
            {
                control["evidence"] = AddSyntheticEvidenceRow(control["evidence"], $"Checkpoint {checkpoint} evaluation",
                    $"Signed by {signer} on {date}; covers {checkpoint} current measured profile and {scope}");
                control["evidence"] = AddSyntheticEvidenceRow(control["evidence"], $"Checkpoint {checkpoint} provenance",
                    $"Verified signature by {signer}; source: synthetic signed approval reference for {checkpoint}; method: synthetic verified authority control");
                control["evidence"] = AddSyntheticEvidenceRow(control["evidence"], $"Checkpoint {checkpoint} independence",
                    $"Reviewer {signer} is independent of Platform Operations owner jpiquot and waiver approver jpiquot; evidence: synthetic independent evaluator control");
                control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, $"Checkpoint {checkpoint} state", 1,
                    $"signed / complete by {signer} on {date}");
                control["story"] = ReplaceSyntheticCheckpointCell(control["story"], checkpoint, 1,
                    $"Independent reviewer {signer}; Administrator accountable for scheduling");
                control["story"] = ReplaceSyntheticCheckpointCell(control["story"], checkpoint, 3, $"signed by {signer} on {date}");
                control["story"] = ReplaceSyntheticCheckpointCell(control["story"], checkpoint, 4, "complete");
                control["story"] = ReplaceSyntheticCheckpointCell(control["story"], checkpoint, 5, date);
                statements.Add($"{checkpoint} is independently signed / complete by {signer} on {date}, completion date {date};");
            }
            else
            {
                statements.Add($"{checkpoint} is pending / not complete with no completion date;");
            }
        }

        if (signedCheckpoints.Length == 3)
        {
            control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, "Reopen trigger", 1,
                "Reassess on seal/ingress/voter changes or Story 31.2 activation");
        }

        string states = string.Join(" ", statements);
        control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, "Consequence", 1, states);
        control["evidence"] = ReplaceSectionText(control["evidence"], ReviewerEvaluationHeading,
            "**No reviewer signature was obtained.** Synthetic unsigned control.",
            "Separate checkpoint signatures are recorded below; unfinished reviews remain pending.");
        string limitations = new MarkdownContractDocument(control["runbook"]).GetSection(LimitationsHeading);
        control["runbook"] = ReplaceSectionText(control["runbook"], LimitationsHeading, limitations,
            limitations + "\n" + string.Join(" ", statements.Take(2)) + "\n");
        string summary = states + " Independent reviewer independent-security-reviewer; Administrator (`jpiquot`) accountable for scheduling and escalation. The historical waiver expired on 2026-10-26.";
        control["evidence"] = ReplaceSectionText(control["evidence"], "9.4 Current independent-review ownership",
            new MarkdownContractDocument(control["evidence"]).GetSection("9.4 Current independent-review ownership"), "\n" + summary + "\n");
        control["runbook"] = ReplaceTableCell(control["runbook"], DivergencesHeading,
            "The security reviewer of record is not independent of the platform owner", 2,
            states + " waiver expired on 2026-10-26 and is historical only");
        if (signedCheckpoints.Contains("C4b", StringComparer.Ordinal) && signedCheckpoints.Contains("C5b", StringComparer.Ordinal))
        {
            control["runbook"] = control["runbook"].Replace("countersignatures remain pending", "countersignatures are complete", StringComparison.Ordinal);
        }

        control["epic"] = control["epic"].Replace("C4b/C5b/C7 remain pending / not complete.", states, StringComparison.Ordinal);
        control["sprint"] = control["sprint"].Replace("C4b/C5b/C7 are pending/not complete with no completion date.", states, StringComparison.Ordinal);
        return control;
    }

    /// <summary>Changes the three tracking statuses together to isolate the parent-completion rule.</summary>
    internal static void SetSyntheticParentStatus(IDictionary<string, string> control, string status)
    {
        control["story"] = control["story"].Replace("Status: in-progress", "Status: " + status, StringComparison.Ordinal);
        control["epic"] = control["epic"].Replace("**Status:** in-progress", "**Status:** " + status, StringComparison.Ordinal);
        control["sprint"] = control["sprint"].Replace("31-1-openbao-platform-hardening-and-documentation: in-progress",
            "31-1-openbao-platform-hardening-and-documentation: " + status, StringComparison.Ordinal);
    }

    /// <summary>Edits a checkpoint cell using its exact key and section.</summary>
    internal static string ReplaceSyntheticCheckpointCell(string story, string checkpoint, int cell, string value)
    {
        string key = ReadSecurityCheckpoint(new MarkdownContractDocument(story), checkpoint)[0];
        return ReplaceTableCell(story, CheckpointsHeading, key, cell, value);
    }

    /// <summary>Adds one field to the existing reviewer-evaluation table.</summary>
    internal static string AddSyntheticEvidenceRow(string evidence, string key, string value)
        => ReplaceSectionText(evidence, ReviewerEvaluationHeading, "| Checkpoint C7 state |",
            $"| {key} | {value} |\n| Checkpoint C7 state |");

    /// <summary>Removes a field only within the authoritative evaluation table.</summary>
    internal static string RemoveSyntheticEvidenceRow(string evidence, string key)
    {
        string line = new MarkdownContractDocument(evidence).GetSection(ReviewerEvaluationHeading)
            .Split('\n').Single(candidate => candidate.StartsWith($"| {key} |", StringComparison.Ordinal));
        return ReplaceSectionText(evidence, ReviewerEvaluationHeading, line + "\n", string.Empty);
    }

    // Fixed, in-memory inputs keep both the historical independent route and this dated exception
    // testable regardless of which route current records exercise.
    /// <summary>Constructs the synthetic dated sole-owner closeout records.</summary>
    internal static Dictionary<string, string> CreateOwnerSecurityControl()
    {
        Dictionary<string, string> control = CreateUnsignedSecurityControl();
        SetSyntheticParentStatus(control, "done");
        var fields = new Dictionary<string, string>(OwnerDecisionFields, StringComparer.Ordinal)
        {
            ["Reviewer of record"] = "Historical owner persona",
            ["Waiver approved"] = "2026-07-28. Historical waiver.",
            ["Approver independence"] = "**Not independent**",
        };
        foreach ((string checkpoint, string decision) in OwnerDispositions)
        {
            fields[$"Checkpoint {checkpoint} state"] = $"{DecisionDate} — {DecisionOwner} {decision} by sole-owner decision.";
            string evidence = $"`31-1-openbao-platform-evidence.md` section 4, {checkpoint} decision for the section 9.1 measured profile";
            string row = $"| {checkpoint} - {decision} | Platform Operations owner {DecisionOwner} | {evidence} | verified — {DecisionOwner} {decision} by sole-owner decision | complete | {DecisionDate} |";
            string old = control["story"].Split('\n').Single(line => line.StartsWith("| " + checkpoint + " -", StringComparison.Ordinal));
            control["story"] = control["story"].Replace(old, row, StringComparison.Ordinal);
        }

        control["story"] = control["story"].Replace("## " + CheckpointsHeading, "## " + CheckpointsHeading + "\n\n" + OwnerSummary, StringComparison.Ordinal) + "\n";
        control["evidence"] = $"## {ReviewerEvaluationHeading}\n\n{OwnerSummary}\n\n| Field | Record |\n| --- | --- |\n"
            + string.Join("\n", fields.Select(static entry => $"| {entry.Key} | {entry.Value} |"))
            + $"\n\n## Measured deployment\n\n### {CurrentProfileEvidenceHeading}\n\n| Contract | Measured value on 2026-11-16 |\n| --- | --- |\n"
            + "| Server version | `2.6.2` on all three servers |\n| Chart label | openbao-0.29.5 |\n"
            + "| Raft voters | all Running on `node1`; three healthy servers observed, voting membership unmeasured |\n\n"
            + $"### {OwnerSummaryHeading}\n\n{OwnerSummary} {WaiverHistory} Section 4 records the declaration and each disposition.\n";
        control["runbook"] = $"""
            Independent reviewer: **unassigned**. {OwnerSummary}

            ## {DivergencesHeading}

            | Divergence | Owner | Why it is open | Reopen trigger |
            | --- | --- | --- | --- |
            | The security reviewer of record is not independent of the platform owner | Platform Operations owner {DecisionOwner} | {OwnerSummary} {WaiverHistory} | Reassess on seal/ingress/voter changes or Story 31.2 activation. |

            ## {LimitationsHeading}

            On 2026-11-22 Jérôme Piquot (`jpiquot`) accepted the static file-based seal (C4b) and namespace-wide port 8200 ingress (C5b) for the measured profile without independent countersignatures. Each row records the consequence, compensating controls and reopen trigger.
            """.ReplaceLineEndings("\n");
        control["epic"] = "### Story 31.1: OpenBao Platform Hardening and Documentation\n\n**Status:** done. " + OwnerSummary + " Helm reproduction is separate Platform Operations work.";
        control["sprint"] = "# Story 31.1 renamed\n  # " + OwnerSummary + "\n  31-1-openbao-platform-hardening-and-documentation: done\n  31-2-runtime-secret-store-migration: ready-for-dev";
        control["context"] = "## Requirements & Constraints\n\n" + OwnerSummary;
        control["handoff"] = "## " + HandoffHeading + "\n\n" + OwnerSummary;
        control["decision"] = $"## Intent\n\nOn {DecisionDate} the sole contributor, Platform Operations owner {DecisionOwner}, approved the following Story 31.1 decision in the project conversation:\n\n> {OwnerDeclaration}";
        // Only immutable, digest-pinned verification history comes from disk. The decision and all current states are fixture data.
        var signedHistory = new MarkdownContractDocument(ReadOpenBaoRecord("_bmad-output/initiative-memories/archive-v6/build-records/" + CloseoutSpec));
        control["decision"] += $"\n\n### {VerificationHeading}\n{signedHistory.GetSection(VerificationHeading)}\n### {SignatureHeading}\n{signedHistory.GetSection(SignatureHeading)}";
        control["remediation"] = "## Story 31.1 decision on 2026-11-22\n\n" + PeerFindingStatus;
        return control;
    }
}
