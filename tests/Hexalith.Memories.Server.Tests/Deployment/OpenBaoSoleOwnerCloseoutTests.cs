// <copyright file="OpenBaoSoleOwnerCloseoutTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using Shouldly;

using static OpenBaoPublicationRecords;
using static OpenBaoReviewEvidenceFixtures;
using static OpenBaoReviewEvidenceValidator;
using static OpenBaoSoleOwnerCloseoutValidator;

/// <summary>Exercises scope and signature controls for the recorded sole-owner route.</summary>
public sealed class OpenBaoSoleOwnerCloseoutTests
{
    [Fact]
    public void SoleOwnerCloseout_AcceptsTheDatedDecisionWithAllPrerequisites()
    {
        Dictionary<string, string> control = CreateOwnerSecurityControl();
        ValidateSecurityReviewerEvidence(control["evidence"], new DateOnly(2026, 11, 22));
        ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 22));
    }

    [Theory]
    [InlineData("Owner declaration")]
    [InlineData("Decision provenance")]
    [InlineData("Decision owner")]
    [InlineData("Decision date")]
    [InlineData("Waiver approver")]
    [InlineData("Waiver scope")]
    [InlineData("Waiver rationale")]
    [InlineData("Compensating controls")]
    [InlineData("Historical waiver reopen trigger")]
    [InlineData("Accepted profile")]
    [InlineData("Technical outcome")]
    [InlineData("Peer-TLS finding")]
    [InlineData("Checkpoint C4b state")]
    [InlineData("Checkpoint C5b state")]
    [InlineData("Checkpoint C7 state")]
    public void SoleOwnerCloseout_RejectsMissingOrAlteredEvidence(string field)
    {
        Dictionary<string, string> control = CreateOwnerSecurityControl();
        string evidence = control["evidence"];
        foreach (string corrupt in new[]
        {
            RemoveSyntheticEvidenceRow(evidence, field),
            ReplaceTableCell(evidence, ReviewerEvaluationHeading, field, 1, "signed by murat-tea-for-jpiquot"),
        })
        {
            control["evidence"] = corrupt;
            Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
        }
    }

    [Theory]
    [InlineData("C1")]
    [InlineData("C2")]
    [InlineData("C3")]
    [InlineData("C4a")]
    [InlineData("C5a")]
    [InlineData("C6")]
    [InlineData("C4b")]
    [InlineData("C5b")]
    [InlineData("C7")]
    public void SoleOwnerCloseout_RejectsMissingOrIncompleteMandatoryCheckpoints(string checkpoint)
    {
        Dictionary<string, string> control = CreateOwnerSecurityControl();
        string story = control["story"];
        string row = story.Split('\n').Single(line => line.StartsWith("| " + checkpoint + " -", StringComparison.Ordinal));
        control["story"] = story.Replace(row + "\n", string.Empty, StringComparison.Ordinal);
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
        control["story"] = ReplaceSyntheticCheckpointCell(story, checkpoint, 4, "pending");
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
    }

    [Theory]
    [InlineData("evidence")]
    [InlineData("story")]
    [InlineData("runbook")]
    [InlineData("epic")]
    [InlineData("sprint")]
    [InlineData("handoff")]
    [InlineData("context")]
    [InlineData("remediation")]
    public void SoleOwnerCloseout_RejectsConflictingCurrentSummaries(string key)
    {
        Dictionary<string, string> control = CreateOwnerSecurityControl();
        string summary = key == "remediation" ? PeerFindingStatus : OwnerSummary;
        string original = control[key];
        foreach (string conflict in new[] { "C4b remains pending.", "C7 is independently signed.", "The independent reviewer approved C7.", "EVAL-01 is closed by this decision." })
        {
            control[key] = original.Replace(summary, summary + " " + conflict, StringComparison.Ordinal);
            Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
        }
    }

    [Fact]
    public void SoleOwnerCloseout_RejectsMixedApprovalRoutesAndMisattributedSource()
    {
        Dictionary<string, string> control = CreateOwnerSecurityControl();
        string evidence = control["evidence"];
        control["evidence"] = AddSyntheticEvidenceRow(evidence, "Checkpoint C7 evaluation", "Signed by jpiquot on 2026-11-22");
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
        control["evidence"] = evidence;
        control["decision"] = control["decision"].Replace(DecisionOwner, "Codex", StringComparison.Ordinal);
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
        control = CreateOwnerSecurityControl();
        control["story"] = ReplaceSyntheticCheckpointCell(control["story"], "C1", 5, "2026-11-23");
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control, new DateOnly(2026, 11, 24)));
        control = CreateSignedSecurityControl();
        string attributedToOwner = control["evidence"].Replace("independent-security-reviewer", "jpiquot", StringComparison.Ordinal);
        Should.Throw<ShouldAssertException>(() => ValidateSecurityReviewerEvidence(attributedToOwner));
    }

    [Fact]
    public void SoleOwnerCloseout_RejectsChangedSignedBytesOrMissingOrMismatchedSignature()
    {
        Dictionary<string, string> control = CreateOwnerSecurityControl();
        string decision = control["decision"];
        foreach (string changed in new[]
        {
            decision.Replace("All 107 passed", "All 108 passed", StringComparison.Ordinal),
            decision.Replace("/s/ Codex", "/s/ jpiquot", StringComparison.Ordinal),
            decision.Replace(VerificationDigest, new string('0', 64), StringComparison.Ordinal),
        })
        {
            control["decision"] = changed;
            Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
        }

        control["decision"] = decision[..decision.IndexOf("### " + SignatureHeading, StringComparison.Ordinal)];
        Should.Throw<InvalidOperationException>(() => ValidateCurrentSecurityRecords(control));
    }

    [Fact]
    public void SoleOwnerCloseout_RejectsBroadenedWaiverAndReportsOnlyTheTrustedField()
    {
        Dictionary<string, string> control = CreateOwnerSecurityControl();
        string evidence = control["evidence"];
        control["evidence"] = ReplaceTableCell(evidence, ReviewerEvaluationHeading, "Waiver scope", 1,
            OwnerDecisionFields["Waiver scope"] + " Also covers C4b and C5b.");
        Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
        const string candidate = "hvs.synthetic_scope_secret";
        control["evidence"] = ReplaceTableCell(evidence, ReviewerEvaluationHeading, "Owner declaration", 1, candidate);
        ShouldAssertException error = Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
        error.Message.ShouldBe("Story 31.1 closeout evidence mismatch: Owner declaration.");
        error.ToString().Contains(candidate, StringComparison.Ordinal).ShouldBeFalse();
    }

    [Fact]
    public void SoleOwnerCloseout_RejectsContradictionsInCurrentEvidenceProseAndPriorSprintComments()
    {
        foreach (string conflict in new[] { "C4b is incomplete.", "The owner resolved EVAL-01.", "Production qualification is approved by this decision." })
        {
            Dictionary<string, string> control = CreateOwnerSecurityControl();
            control["evidence"] = ReplaceSectionText(control["evidence"], ReviewerEvaluationHeading, OwnerSummary, OwnerSummary + " " + conflict);
            Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
            control = CreateOwnerSecurityControl();
            control["sprint"] = control["sprint"].Replace("  # " + OwnerSummary, "  # " + conflict + "\n  # " + OwnerSummary, StringComparison.Ordinal);
            Should.Throw<ShouldAssertException>(() => ValidateCurrentSecurityRecords(control));
        }

        Dictionary<string, string> history = CreateOwnerSecurityControl();
        history["handoff"] += "\n\nOn November 16 the signer reported no approval. If C4b is incomplete in a future review, record the evidence.";
        history["remediation"] += "\n\n## Later independent work\n\nThe owner resolved EVAL-01 following separate approval.";
        ValidateCurrentSecurityRecords(history);
    }
}
