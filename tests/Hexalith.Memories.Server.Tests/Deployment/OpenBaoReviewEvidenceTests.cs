// <copyright file="OpenBaoReviewEvidenceTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using Hexalith.Memories.TestHelpers.Documentation;

using Shouldly;

using static OpenBaoPlatformDocumentationTests;
using static OpenBaoPublicationRecords;
using static OpenBaoReviewEvidenceFixtures;
using static OpenBaoReviewEvidenceValidator;

/// <summary>Exercises the current independent-review evidence and its denial cases.</summary>
public sealed class OpenBaoReviewEvidenceTests
{
    [Fact]
    public void CurrentSecurityCheckpoints_AgreeWithUnsignedEvidenceAndReviewerDivergence()
        => ValidateCurrentSecurityRecords(ReadCurrentSecurityRecords());

    [Fact]
    public void CurrentSecurityRecords_AllowIndependentSignedClosureAndRejectOwnerPersonaOrStaleSummary()
    {
        // Run the same control path for both possible source states. Actual files are validated by
        // CurrentSecurityCheckpoints_AgreeWithUnsignedEvidenceAndReviewerDivergence, separately.
        VerifySyntheticSecurityControls(CreateUnsignedSecurityControl());
        VerifySyntheticSecurityControls(CreateSignedSecurityControl());
    }

    /// <summary>Proves control generation and negative checks remain runnable when source records
    /// have already transitioned from pending to independently signed closure.</summary>
    private static void VerifySyntheticSecurityControls(IReadOnlyDictionary<string, string> sourceRecords)
    {
        ValidateCurrentSecurityRecords(sourceRecords);
        Dictionary<string, string> signed = CreateSignedSecurityControl();
        ValidateCurrentSecurityRecords(signed);
        var nonIndependent = signed.ToDictionary(static pair => pair.Key,
            static pair => pair.Value.Replace("independent-security-reviewer", "murat-tea-for-jpiquot", StringComparison.Ordinal));
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(nonIndependent));

        foreach ((string before, string after) in new[]
        {
            ("pending / not complete", "waived / complete"),
            ("2026-10-26", "2027-10-26"),
            ("Administrator (`jpiquot`)", "Former administrator (`other-owner`)"),
        })
        {
            Dictionary<string, string> stale = CreateUnsignedSecurityControl();
            stale["evidence"] = ReplaceSectionText(stale["evidence"], "9.4 Current independent-review ownership", before, after);
            Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(stale));
        }
    }

    [Fact]
    public void CurrentSecurityRecords_AcceptIndependentAppointmentWithoutCompletion()
        => ValidateCurrentSecurityRecords(CreateAppointedSecurityControl());

    [Theory]
    [InlineData("jpiquot")]
    [InlineData("murat-tea-for-jpiquot")]
    [InlineData("administrator")]
    [InlineData("jpiquot@itaneo.com")]
    [InlineData("JPIQUOT@ITANEO.COM")]
    [InlineData("murat-tea-for-jpiquot@itaneo.com")]
    [InlineData("administrator@itaneo.com")]
    public void CurrentSecurityRecords_RejectOwnerOrPersonaAppointment(string reviewer)
    {
        foreach (Dictionary<string, string> source in new[] { CreateAppointedSecurityControl(), CreateSignedSecurityControl() })
        {
            Dictionary<string, string> control = source.ToDictionary(static pair => pair.Key,
                pair => pair.Value.Replace("independent-security-reviewer", reviewer, StringComparison.Ordinal));
            Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
        }
    }

    [Theory]
    [InlineData("C4b")]
    [InlineData("C5b")]
    [InlineData("C7")]
    public void CurrentSecurityRecords_AcceptEachSeparatelySignedCheckpointWithPendingPeers(string checkpoint)
        => ValidateCurrentSecurityRecords(CreateCheckpointSecurityControl([checkpoint]), new DateOnly(2026, 11, 18));

    [Fact]
    public void CurrentSecurityRecords_AcceptDifferentIndependentSignersAndDatesForAllMandatoryGates()
    {
        Dictionary<string, string> control = CreateCheckpointSecurityControl(["C4b", "C5b", "C7"]);
        ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 18));
        SetSyntheticParentStatus(control, "done");
        ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 18));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(17)]
    [InlineData(18)]
    [InlineData(19)]
    [InlineData(20)]
    [InlineData(21)]
    public void CurrentSecurityRecords_RejectIncompleteOrInconsistentCheckpointEvidence(int corruption)
    {
        Dictionary<string, string> control = CreateCheckpointSecurityControl(["C4b"]);
        const string evaluationField = "Checkpoint C4b evaluation";
        const string signer = "independent-seal-reviewer";
        switch (corruption)
        {
            case 0:
                control["evidence"] = RemoveSyntheticEvidenceRow(control["evidence"], "Checkpoint C4b provenance");
                break;
            case 1:
                control["evidence"] = RemoveSyntheticEvidenceRow(control["evidence"], "Checkpoint C4b independence");
                break;
            case 2:
                control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, evaluationField, 1,
                    "Signed by independent-seal-reviewer on 2026-02-30; covers C4b current measured profile and static file-based seal");
                break;
            case 3:
                control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, evaluationField, 1,
                    "Signed by independent-seal-reviewer on 2026-11-19; covers C4b current measured profile and static file-based seal");
                break;
            case 4:
                control["evidence"] = ReplaceSectionText(control["evidence"], ReviewerEvaluationHeading,
                    "covers C4b current measured profile", "covers C4b historical profile");
                break;
            case 5:
                control["evidence"] = ReplaceSectionText(control["evidence"], ReviewerEvaluationHeading,
                    "and static file-based seal", "and an unrelated limitation");
                break;
            case 6:
                control = control.ToDictionary(static pair => pair.Key,
                    pair => pair.Value.Replace(signer, "jpiquot", StringComparison.Ordinal));
                break;
            case 7:
                control = control.ToDictionary(static pair => pair.Key,
                    pair => pair.Value.Replace(signer, "murat-tea-for-jpiquot", StringComparison.Ordinal));
                break;
            case 8:
                control["story"] = ReplaceSyntheticCheckpointCell(control["story"], "C5b", 5, "2026-11-16");
                break;
            case 9:
                SetSyntheticParentStatus(control, "done");
                break;
            case 10:
                control["evidence"] = ReplaceSectionText(control["evidence"], "9.4 Current independent-review ownership",
                    "C4b is independently signed", "C4b is pending");
                break;
            case 11:
                control["runbook"] = ReplaceTableCell(control["runbook"], DivergencesHeading,
                    "The security reviewer of record is not independent of the platform owner", 2,
                    "C4b/C5b/C7 are pending / not complete; waiver expired on 2026-10-26 and is historical only");
                break;
            case 12:
                control["epic"] = control["epic"].Replace("C5b is pending / not complete with no completion date;", "C5b is complete;", StringComparison.Ordinal);
                break;
            case 13:
                control["sprint"] = control["sprint"].Replace("C7 is pending / not complete with no completion date;", "C7 is complete;", StringComparison.Ordinal);
                break;
            case 14:
                control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading,
                    "Checkpoint C4b provenance", 1, "Verified signature by another-reviewer; source: synthetic signed source; method: synthetic signature check");
                break;
            case 15:
                control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading,
                    "Checkpoint C4b provenance", 1, $"Verified signature by {signer}; source: synthetic signed source");
                break;
            case 16:
                control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading,
                    "Checkpoint C5b state", 1, "`pending` / `not complete`; completion date 2026-11-16");
                break;
            case 17:
                control["story"] = ReplaceSyntheticCheckpointCell(control["story"], "C4b", 5, "2026-11-17");
                break;
            case 18:
                control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, evaluationField, 1,
                    "Signed by independent-seal-reviewer on 2026-11-15; covers C4b current measured profile and static file-based seal");
                break;
            case 19:
                control["evidence"] = ReplaceSectionText(control["evidence"], ReviewerEvaluationHeading,
                    "covers C4b current measured profile", "covers C5b current measured profile");
                break;
            case 20:
                control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, "Consequence", 1,
                    "Both accepted limitations await an independent evaluation");
                break;
            case 21:
                control["runbook"] = ReplaceSectionText(control["runbook"], LimitationsHeading,
                    "C4b is independently signed", "C4b is pending");
                break;
        }

        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 18)));
    }

    [Theory]
    [InlineData("C1")]
    [InlineData("C2")]
    [InlineData("C3")]
    [InlineData("C4a")]
    [InlineData("C5a")]
    [InlineData("C6")]
    public void CurrentSecurityRecords_RejectParentCompletionBeforeEveryMandatoryDocumentationGate(string checkpoint)
    {
        Dictionary<string, string> control = CreateSignedSecurityControl();
        control["story"] = ReplaceSyntheticCheckpointCell(control["story"], checkpoint, 4, "not complete");
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
    }

    [Fact]
    public void CurrentSecurityRecords_RejectUnverifiedLegacyClosureAndInconsistentAppointment()
    {
        Dictionary<string, string> missingProvenance = CreateSignedSecurityControl();
        missingProvenance["evidence"] = RemoveSyntheticEvidenceRow(missingProvenance["evidence"], "Evaluator provenance");
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(missingProvenance));

        Dictionary<string, string> missingIndependence = CreateAppointedSecurityControl();
        missingIndependence["evidence"] = RemoveSyntheticEvidenceRow(missingIndependence["evidence"], "Evaluator independence");
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(missingIndependence));

        Dictionary<string, string> inconsistentOwner = CreateAppointedSecurityControl();
        inconsistentOwner["story"] = ReplaceSyntheticCheckpointCell(inconsistentOwner["story"], "C5b", 1,
            "Independent reviewer another-reviewer; Administrator accountable");
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(inconsistentOwner));

        Dictionary<string, string> inconsistentPreamble = CreateAppointedSecurityControl();
        inconsistentPreamble["runbook"] = inconsistentPreamble["runbook"].Replace("Independent reviewer: **independent-security-reviewer**",
            "Independent reviewer: **another-reviewer**", StringComparison.Ordinal);
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(inconsistentPreamble));
    }

    [Theory]
    [InlineData("independent_security_reviewer")]
    [InlineData("security_reviewer@example.invalid")]
    public void CurrentSecurityRecords_AcceptUnderscoreAppointmentAndSignatureIdentities(string reviewer)
    {
        foreach (Dictionary<string, string> source in new[]
        {
            CreateAppointedSecurityControl(), CreateSignedSecurityControl(), CreateCheckpointSecurityControl(["C4b"]),
        })
        {
            Dictionary<string, string> control = source.ToDictionary(static pair => pair.Key,
                pair => pair.Value.Replace("independent-security-reviewer", reviewer, StringComparison.Ordinal)
                    .Replace("independent-seal-reviewer", reviewer, StringComparison.Ordinal));
            ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 18));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void CurrentSecurityRecords_RejectMissingC7ScopeAndExplicitCoverageDenials(int corruption)
    {
        Dictionary<string, string> control = corruption == 4
            ? CreateSignedSecurityControl() : CreateCheckpointSecurityControl([corruption < 2 ? "C7" : "C4b"]);
        string field = corruption == 4 ? "Evaluation status" : corruption < 2 ? "Checkpoint C7 evaluation" : "Checkpoint C4b evaluation";
        string evaluation = new MarkdownContractDocument(control["evidence"]).GetTableRows(ReviewerEvaluationHeading)
            .Single(row => row[0] == field)[1];
        evaluation = corruption switch
        {
            0 => evaluation.Replace(C7SignatureScope, "platform-wide evaluation", StringComparison.Ordinal),
            1 => evaluation.Replace(" and the amended AC2 qualifier", string.Empty, StringComparison.Ordinal),
            2 => evaluation.Replace("; covers ", "; does not cover ", StringComparison.Ordinal),
            _ => evaluation + "; does not cover current measured profile",
        };
        control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, field, 1, evaluation);
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 18)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void CurrentSecurityRecords_RejectUnresolvedOrContradictoryAuthorityEvidence(int corruption)
    {
        Dictionary<string, string> control = CreateCheckpointSecurityControl(["C4b"]);
        const string signer = "independent-seal-reviewer";
        string field = corruption is 2 or 3 ? "Checkpoint C4b independence" : "Checkpoint C4b provenance";
        string value = corruption switch
        {
            0 => $"Verified signature by {signer}; source: not yet available; method: synthetic signature verification control",
            1 => $"Verified signature by {signer}; source: records/signed-review.pdf; method: verification is pending",
            2 => $"Reviewer {signer} is independent of Platform Operations owner jpiquot and waiver approver jpiquot; evidence: reviewer is the platform owner",
            3 => $"Reviewer {signer} is independent of Platform Operations owner jpiquot and waiver approver jpiquot; evidence: independence confirmation is pending",
            4 => $"Verified signature by {signer}; source: records/signed-review.pdf; method: signature not verified by external authority",
            _ => $"Verified signature by {signer}; source: signed approval reference unresolved; method: synthetic signature verification control",
        };
        control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, field, 1, value);
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 18)));
    }

    [Fact]
    public void CurrentSecurityRecords_AcceptCompletedReferencesAndExplicitNonOwnerIndependence()
    {
        Dictionary<string, string> control = CreateCheckpointSecurityControl(["C4b"]);
        control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, "Checkpoint C4b independence", 1,
            "Reviewer independent-seal-reviewer is independent of Platform Operations owner jpiquot and waiver approver jpiquot; evidence: reviewer is not the platform owner; external security team appointment verified");
        control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, "Checkpoint C4b provenance", 1,
            "Verified signature by independent-seal-reviewer; source: records/signed_review_2026-11-16.pdf; method: detached signature verified against independent authority key");
        ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 18));
        Dictionary<string, string> closed = CreateSignedSecurityControl();
        closed["story"] = ReplaceSyntheticCheckpointCell(closed["story"], "C1", 4, "complete — executed evidence retained");
        closed["story"] = ReplaceSyntheticCheckpointCell(closed["story"], "C1", 3, "verified — substantive evidence checked");
        ValidateCurrentSecurityRecords(closed);
    }

    [Theory]
    [InlineData("completion date is 2026-11-16")]
    [InlineData("completion date: 11/16/2026")]
    public void CurrentSecurityRecords_RejectNumericPendingCompletionDates(string completion)
    {
        Dictionary<string, string> control = CreateCheckpointSecurityControl(["C4b"]);
        control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, "Checkpoint C5b state", 1,
            "`pending` / `not complete`; " + completion);
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 18)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CurrentSecurityRecords_RejectConditionalUnreviewedOrUnevidencedPrerequisites(int corruption)
    {
        Dictionary<string, string> control = CreateSignedSecurityControl();
        int cell = corruption switch { 0 => 4, 1 => 3, _ => 2 };
        string value = corruption switch { 0 => "complete only after missing evidence is supplied", 1 => "pending — review still owed", _ => string.Empty };
        control["story"] = ReplaceSyntheticCheckpointCell(control["story"], "C1", cell, value);
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void CurrentSecurityRecords_RejectWaiverRenewalAndMissingReassessment(bool completed, int corruption)
    {
        Dictionary<string, string> control = CreateCheckpointSecurityControl(completed ? ["C4b", "C5b", "C7"] : ["C4b"]);
        string trigger = corruption switch
        {
            0 => "Waiver extended to 2027-10-26; no further review needed",
            1 => "Expiry 2026-10-26 already fired; obtain independent evaluation; reassess only after a public release",
            _ => "Obtain independent evaluation; reassess on seal/ingress/voter changes or Story 31.2 activation",
        };
        control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, "Reopen trigger", 1, trigger);
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 18)));
    }

    [Fact]
    public void CurrentSecurityRecords_RejectOppositeDuplicateSprintStatus()
    {
        Dictionary<string, string> control = CreateAppointedSecurityControl();
        control["sprint"] += "\n  31-1-openbao-platform-hardening-and-documentation: done\n";
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void CurrentSecurityRecords_RejectConflictingCheckpointClaimsInEveryCurrentSummary(int scope)
    {
        Dictionary<string, string> control = CreateCheckpointSecurityControl(["C4b"]);
        const string before = "C4b is independently signed";
        const string after = "C4b remains pending; no independent signature exists. C4b is independently signed";
        (string key, string? heading) = scope switch
        {
            0 => ("evidence", "9.4 Current independent-review ownership"),
            1 => ("runbook", DivergencesHeading),
            2 => ("epic", "Story 31.1: OpenBao Platform Hardening and Documentation"),
            3 => ("sprint", null),
            4 => ("evidence", ReviewerEvaluationHeading),
            _ => ("runbook", LimitationsHeading),
        };
        if (scope == 4)
        {
            string consequence = new MarkdownContractDocument(control["evidence"]).GetTableRows(ReviewerEvaluationHeading)
                .Single(static row => row[0] == "Consequence")[1];
            control["evidence"] = ReplaceTableCell(control["evidence"], ReviewerEvaluationHeading, "Consequence", 1,
                consequence.Replace(before, after, StringComparison.Ordinal));
        }
        else
        {
            control[key] = heading is null
                ? control[key].Replace(before, after, StringComparison.Ordinal)
                : ReplaceSectionText(control[key], heading, before, after);
        }
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 18)));
    }

    [Fact]
    public void C7EvidenceGuard_AcceptsSeparateSignatureAndRejectsMissingCheckpointEvaluation()
    {
        Dictionary<string, string> control = CreateCheckpointSecurityControl(["C7"]);
        ValidateSecurityReviewerEvidence(control["evidence"], new DateOnly(2026, 11, 18));
        string missing = RemoveSyntheticEvidenceRow(control["evidence"], "Checkpoint C7 evaluation");
        Should.Throw<ShouldAssertException>(() => ValidateSecurityReviewerEvidence(missing, new DateOnly(2026, 11, 18)));
    }
}
