// <copyright file="OpenBaoPublishedRecordTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using Hexalith.Memories.TestHelpers.Documentation;

using Shouldly;

using static OpenBaoPublicationRecords;
using static OpenBaoPublishedRecordGuard;

/// <summary>Checks published OpenBao records and adversarial detector controls.</summary>
public sealed class OpenBaoPublishedRecordTests
{
    /// <summary>The story's second evidence artifact. AC3 binds "any evidence artifact", so the negative
    /// guards below cover this one too; scanning only the platform evidence left a sibling record written
    /// in the same phase unguarded.</summary>
    private const string CreateStoryEvidenceRelativePath =
        "_bmad-output/initiative-memories/evidence/tests/31-1-create-story-scope-evidence.md";

    [Fact]
    public void SecretShapeGuard_ExcusesALabelledDigestAndReportsAnUnlabelledPaste()
    {
        // Story 31.1 second-pass code review 2026-07-28. Positive control. Every one of the 22 long runs in
        // the three scanned records is excused by context, so PlatformRecords_ContainNoSecretShapedMaterial
        // currently passes for the same reason it would pass if the detector were disabled outright. This
        // method exercises the reporting branch, so a regression in the marker logic fails here instead of
        // silently disarming AC3's only negative guard.
        const string labelled = "The image digest sha256:900bb64d0671cd1d82b693c56206f7263b582445f3a3bb6ba6e5213f524a6653 is pinned.";
        ValidateSecretSafeRecord(labelled, "synthetic/published-digest.md");

        const string unlabelled = "Dapr reaches OpenBao through the component type `secretstores.hashicorp.vault`.\nThe value is 9Xk2Lm4Qp7Rt1Vw8Zc3Nb6Hj5Fd0Gs2Ay4Ue7Ik9Ol1Pr3Tw5=\n";
        Should.Throw<ShouldAssertException>(() => ValidateSecretSafeRecord(unlabelled, "synthetic/unlabelled.md"))
            .Message.ShouldBe("synthetic/unlabelled.md: unlabelled long run; count 1.");
    }

    [Fact]
    public void PlatformRecords_ContainNoSecretShapedMaterial()
    {
        foreach (string relativePath in ScannedRecords())
        {
            ValidateSecretSafeRecord(ReadOpenBaoRecord(relativePath), relativePath);
        }
    }

    [Fact]
    public void PlatformRecords_ContainNoLeakedToolCallMarkup()
    {
        foreach (string relativePath in ScannedRecords())
        {
            IReadOnlyList<string> diagnostics = ContractDocumentGuard.FindLeakedToolCallMarkup(ReadOpenBaoRecord(relativePath));

            diagnostics.ShouldBeEmpty($"{relativePath} contains leaked tool-call markup: {string.Join("; ", diagnostics)}");
        }
    }

    /// <summary>The records AC3's "any evidence artifact" clause covers, plus the operations document.
    /// <para>
    /// Story 31.1 second-pass code review 2026-07-28 added the four owned manifests. AC3's subject is "no
    /// unseal key, recovery key, root or operator token, or other secret value" — and
    /// <c>deploy/openbao/values.yaml</c> carries the <c>seal "static"</c> stanza whose <c>current_key</c>
    /// field accepts an inline key value in place of the <c>file://</c> reference. Replacing it with a
    /// literal key failed nothing: the file was unscanned and no assertion read the field. A committed seal
    /// key beside the committed data-PVC configuration is precisely the consequence the `Static file-based
    /// seal` limitation row describes.
    /// </para></summary>
    internal static string[] ScannedRecords()
        =>
        [
            DocRelativePath,
            EvidenceRelativePath,
            CreateStoryEvidenceRelativePath,
            "docs/operations/openbao-peer-tls-eval-01.md",
            "docs/governance/openbao-independent-security-review.md",
            "deploy/openbao/values.yaml",
            "deploy/openbao/profile-pins.json",
            "deploy/openbao/namespace.yaml",
            "deploy/openbao/service-account-hardening.yaml",
            "deploy/openbao/smoke-test.yaml",
            "deploy/openbao/server-tls-identities.cnf",
        ];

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
    public void SecretShapeGuard_RejectsEachCategoryWithoutDisclosingScannedInput(int control)
    {
        // Keep candidate text out of theory arguments, assertion messages, and public case identities.
        string[] candidates =
        [
            "-----BEGIN SYNTHETIC MATERIAL-----", "-----end synthetic material-----",
            "hvs.synthetic_1", "hvb.synthetic_2", "hvr.synthetic_3",
            "s.synthetic_url-_1_2_3_4_5", "b.synthetic_url-_1_2_3_4_5", "r.synthetic_url-_1_2_3_4_5",
            "Unseal Key 1: synthetic", "Recovery Key 2: synthetic", "Initial Root Token: synthetic",
            "01234567-89ab-cdef-0123-456789abcdef", new string('a', 40),
            "9Xk2Lm4Qp7Rt1Vw8Zc3Nb6Hj5Fd0Gs2Ay4Ue7Ik9Ol1Pr3Tw5=",
            "9Xk2Lm4Qp7Rt1Vw-Zc3Nb6Hj5Fd0Gs_Ay4Ue7Ik9Ol1Pr3Tw5=",
            "See upgrade guide: 01234567-89ab-cdef-0123-456789abcdef",
            "Secret UUID: 01234567-89ab-cdef-0123-456789abcdef",
        ];
        const string before = "SYNTHETIC-SURROUNDING-BEFORE";
        const string after = "SYNTHETIC-SURROUNDING-AFTER";
        const string path = "synthetic/guard-control.md";
        string candidate = candidates[control];
        string input = before + "\n" + candidate + "\n" + after;
        ShouldAssertException failure = Should.Throw<ShouldAssertException>(() => ValidateSecretSafeRecord(input, path));
        string rendered = failure.ToString();
        rendered.Contains(candidate, StringComparison.Ordinal).ShouldBeFalse("Detected material must stay out of full exception rendering.");
        rendered.Contains(before, StringComparison.Ordinal).ShouldBeFalse("Surrounding scanned text must stay private.");
        rendered.Contains(after, StringComparison.Ordinal).ShouldBeFalse("Surrounding scanned text must stay private.");
        failure.InnerException.ShouldBeNull();
        failure.Message.StartsWith(path + ": ", StringComparison.Ordinal).ShouldBeTrue();
        failure.Message.Contains("; count 1.", StringComparison.Ordinal).ShouldBeTrue();
    }

    [Fact]
    public void SecretShapeGuard_AcceptsPublishedMetadataAndReportsOnlySafeCounts()
    {
        const string hex = "900bb64d0671cd1d82b693c56206f7263b582445f3a3bb6ba6e5213f524a6653";
        const string id = "01234567-89ab-cdef-0123-456789abcdef";
        foreach (string label in PublishedDigestMarkers)
        {
            ValidateSecretSafeRecord($"Published {label}: {hex}", "synthetic/metadata.md");
        }

        foreach (string label in PublishedIdentifierMarkers)
        {
            ValidateSecretSafeRecord($"{label}: {id}", "synthetic/metadata.md");
        }

        string input = new string('a', 40) + "\n\n" + new string('b', 40);
        ShouldAssertException failure = Should.Throw<ShouldAssertException>(() => ValidateSecretSafeRecord(input, "synthetic/count.md"));
        failure.Message.ShouldBe("synthetic/count.md: unlabelled long run; count 2.");
    }
}
