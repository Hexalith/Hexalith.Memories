// <copyright file="AccessTelemetryA41CloseOutTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Architecture;

using System.IO;
using System.Linq;
using System.Text.Json;

using Hexalith.Memories.TestHelpers.Documentation;

using Shouldly;

/// <summary>Story 27.4 anti-corruption guards for the canonical matrix and A41 close-out chain.</summary>
public sealed class AccessTelemetryA41CloseOutTests
{
    private const string EvidenceMatrix = "_bmad-output/initiative-memories/evidence/tests/27-4-retention-verification-evidence.md";

    [Fact]
    public void CanonicalMatrix_ContainsExactlyC0ThroughC6AndKeepsExternalProofPending()
    {
        var document = new MarkdownContractDocument(ReadRepoFile(EvidenceMatrix));
        document.GetTableHeader("Canonical C0-C6 matrix").ShouldBe(
        [
            "Checkpoint",
            "State",
            "Repository validation",
            "Required external evidence",
            "Owner",
            "Blocker / operator action",
        ]);
        IReadOnlyList<IReadOnlyList<string>> rows = document.GetTableRows("Canonical C0-C6 matrix");
        rows.Count.ShouldBe(7);
        rows.Select(row => row[0].Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]).ShouldBe(
            ["C0", "C1", "C2", "C3", "C4", "C5", "C6"]);
        rows[0][1].ShouldBe("`repository-validated`");
        rows.Skip(1).ShouldAllBe(row => row[1] == "`operator-pending`");

        string posture = document.GetSection("Evidence posture");
        posture.ShouldContain("No target was queried", Case.Sensitive);
        posture.ShouldContain("Production lifecycle writes remain disabled", Case.Sensitive);
        posture.ShouldContain("remains carried forward/open", Case.Sensitive);
        posture.ShouldContain("Historical as of 2026-11-01", Case.Sensitive);
        document.GetSection("Canonical C0-C6 matrix").ShouldContain(
            "Only authentic external packets in state `passed` can satisfy C2-C6",
            Case.Sensitive);
    }

    [Fact]
    public void CanonicalMatrix_PreservesFormerIdentityWhileVerifierUsesAdoptedTarget()
    {
        var document = new MarkdownContractDocument(ReadRepoFile(EvidenceMatrix));
        IReadOnlyList<IReadOnlyList<string>> identity = document.GetTableRows("Immutable decision identity");
        string profileId = identity.Single(row => row[0] == "Profile ID")[1].Trim('`');
        string profileHash = identity.Single(row => row[0] == "Profile SHA-256")[1].Trim('`');
        string verifier = ReadRepoFile("tools/verify_access_telemetry_lifecycle.py");

        profileId.ShouldBe("postgresql-v2-dapr-1.18.1-postgresql-18.6-onprem-k8s1-openebs-local-retain-400g-v2");
        profileHash.ShouldBe("7f9f69322353cb22ec1254f1d486ee12337c9a9d579dbc80d6d842d32b339efe");
        using JsonDocument adopted = JsonDocument.Parse(ReadRepoFile("docs/operations/qualification/pg2-kvm-approved-profile-2026-10-16.json"));
        string currentId = adopted.RootElement.GetProperty("canonical_profile").GetProperty("identity").GetProperty("profileId").GetString()!;
        string currentHash = adopted.RootElement.GetProperty("profile_sha256").GetString()!;
        currentHash.ShouldBe("95aa36e8aba8d9914566f6df894c33098739251040dd0cc4b2917f76a994ccdb");
        verifier.ShouldContain($"EXPECTED_PROFILE_ID = '{currentId}'", Case.Sensitive);
        verifier.ShouldContain($"CURRENT_PROFILE_SHA256 = '{currentHash}'", Case.Sensitive);
        verifier.ShouldContain("def canonical_previous_pg_onprem_2_profile()", Case.Sensitive);
        profileId.ShouldNotBe("postgresql-v2-dapr-1.18.1-postgresql-18.4-onprem-k8s1-openebs-local-retain-400g-v1");
        profileHash.ShouldNotBe("dc19485835a050395cf73238524d98d735dd84540cdb7cb938512e73c2a63d14");

        string c0 = document.GetTableRows("Canonical C0-C6 matrix")[0][2];
        c0.ShouldContain("`PG-ONPREM-2`", Case.Sensitive);
        c0.ShouldNotContain("`PG-ONPREM-1`", Case.Sensitive);

        string runbook = ReadRepoFile("docs/operations/access-telemetry-lifecycle.md");
        runbook.ShouldContain($"\"profile_sha256\":\"{currentHash}\"", Case.Sensitive);
        runbook.ShouldContain($"--profile-id {currentId}", Case.Sensitive);
    }

    [Fact]
    public void ProductionOverlay_RemainsFailClosedWhileCanonicalMatrixIsPending()
    {
        string overlay = ReadRepoFile("deploy/kubernetes/overlays/production/access-telemetry-disabled-patch.yaml");
        // Three zero-replica patches: both lifecycle Deployments and the lifecycle PostgreSQL StatefulSet.
        (overlay.Split("replicas: 0", StringSplitOptions.None).Length - 1).ShouldBe(3);
        overlay.ShouldContain("disabled-pending-dw-730", Case.Sensitive);
        overlay.ShouldNotContain("disabled-pending-story-27-3", Case.Sensitive);

        string matrix = ReadRepoFile(EvidenceMatrix);
        matrix.ShouldNotContain("Production lifecycle writes | `enabled`", Case.Sensitive);
        matrix.ShouldNotContain("A41 status | `closed`", Case.Sensitive);
    }

    [Fact]
    public void Verifier_PinsExactMutableAndProtectedSetsAndAuthenticatesRemotePublish()
    {
        string source = ReadRepoFile("tools/verify_access_telemetry_lifecycle.py");
        string cli = ReadRepoFile("tools/verify-access-telemetry-lifecycle.py");
        string[] mutablePaths =
        [
            "_bmad-output/initiative-memories/deferred-work.md",
            "_bmad-output/initiative-memories/evidence/tests/27-4-retention-verification-evidence.md",
            "_bmad-output/project-context.md",
            "docs/dev/telemetry.md",
        ];
        string[] protectedPaths =
        [
            "_bmad-output/initiative-memories/archive-v6/build-records/20-5-inbound-rate-limiting-quotas-and-audit-completeness.md",
            "_bmad-output/initiative-memories/archive-v6/retrospectives/epic-20-retro-2026-07-04.md",
            "_bmad-output/initiative-memories/archive-v6/sprint-status.yaml",
            "_bmad-output/initiative-memories/archive-v6/epics.md",
        ];

        foreach (string path in mutablePaths.Concat(protectedPaths))
        {
            source.ShouldContain($"\"{path}\"", Case.Sensitive);
        }

        source.ShouldContain("git", Case.Sensitive);
        source.ShouldContain("\"fetch\"", Case.Sensitive);
        source.ShouldContain("refs/codex/a41-publish-", Case.Sensitive);
        source.ShouldContain("remote_url_sha256", Case.Sensitive);
        source.ShouldContain("intended remote branch does not contain the close-out commit", Case.Sensitive);
        source.ShouldContain("published-close-out-verified", Case.Sensitive);
        foreach (string mode in new[]
                 {
                     "a41-inventory",
                     "close-out-preflight",
                     "close-out-postflight",
                     "publish-verification",
                 })
        {
            cli.ShouldContain(mode, Case.Sensitive);
        }
    }

    [Fact]
    public void Story27_4Artifacts_ContainNoLeakedToolCallMarkup()
    {
        string[] artifacts =
        [
            EvidenceMatrix,
            "docs/operations/access-telemetry-lifecycle.md",
            "docs/operations/access-telemetry-adapter-production.md",
        ];

        foreach (string artifact in artifacts)
        {
            IReadOnlyList<string> diagnostics = ContractDocumentGuard.FindLeakedToolCallMarkup(ReadRepoFile(artifact));
            diagnostics.ShouldBeEmpty($"{artifact} contains leaked tool-call markup: {string.Join("; ", diagnostics)}");
        }
    }

    private static string ReadRepoFile(string relativePath)
    {
        string path = Path.Combine(ResolveRepoRoot(), relativePath);
        File.Exists(path).ShouldBeTrue($"Required Story 27.4 artifact not found at {path}");
        return File.ReadAllText(path);
    }

    private static string ResolveRepoRoot()
    {
        string candidate = AppContext.BaseDirectory;
        for (int index = 0; index < 8; index++)
        {
            if (File.Exists(Path.Combine(candidate, "Hexalith.Memories.slnx")))
            {
                return candidate;
            }

            candidate = Path.GetFullPath(Path.Combine(candidate, ".."));
        }

        throw new DirectoryNotFoundException("Could not find the repository root.");
    }
}
