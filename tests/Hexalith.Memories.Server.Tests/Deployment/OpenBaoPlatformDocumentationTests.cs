// <copyright file="OpenBaoPlatformDocumentationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Deployment;

using System.Text.RegularExpressions;

using Hexalith.Memories.TestHelpers.Documentation;

using Shouldly;

using YamlDotNet.RepresentationModel;

using static DeploymentRepositoryFiles;
using static DeploymentYaml;
using static OpenBaoPublicationRecords;
using static OpenBaoPublishedRecordTests;
using static OpenBaoReviewEvidenceValidator;

/// <summary>Story 31.1 — executable guard binding <c>docs/operations/openbao.md</c> to the deployed
/// OpenBao <c>hexalith-keys</c> platform and to the four manifests under <c>deploy/openbao/</c>.
/// <para>
/// This class exists because every configuration change measured on that platform reached it without a
/// commit: the only commit that has ever touched <c>deploy/openbao/**</c> or the operations document is
/// <c>4d2e4e2f</c>, while the running release advanced across nine Helm revisions with the namespace
/// profile-hash annotations unchanged.
/// </para>
/// <para>
/// <b>What this guard does and does not catch (corrected by Story 31.1 code review 2026-07-28).</b> All
/// three inputs it compares — the document, <c>deploy/openbao/values.yaml</c>, and the measured literals
/// below — are files in this repository. It therefore catches document-versus-manifest divergence and any
/// edit that moves one without the other, which is what keeps a reconciled manifest and its documentation
/// honest with each other. It does <b>not</b> observe the cluster, so it would not by itself have caught
/// the recorded nine-revision drift, which changed no tracked file. Keeping
/// <see cref="MeasuredRaftVoters"/> and <see cref="MeasuredHaMode"/> true to the platform is a manual
/// re-measurement obligation carried by the story's checkpoint C2, not something asserted here.
/// </para>
/// Structure-aware throughout: exact table headers, rows, and counts via
/// <see cref="MarkdownContractDocument"/>, narrative claims bound to their exact ATX section, and
/// anti-corruption via <see cref="ContractDocumentGuard"/>. Whole-document vocabulary never satisfies an
/// authoritative claim.</summary>
public sealed class OpenBaoPlatformDocumentationTests
{
    internal const string LimitationsHeading = "Accepted limitations";

    private const string ProfileHeading = "Deployed profile as measured";

    private const string CurrentProfileHeading = "Current deployment measured on 2026-11-16";

    internal const string CurrentProfileEvidenceHeading = "9.1 Current measured profile";

    private const string CurrentSmokeHeading = "Current smoke result on 2026-11-16";

    private const string CurrentSmokeEvidenceHeading = "9.3 Current smoke execution";

    private const string CurrentServerVersion = "2.6.2";

    private const string CurrentServerImage =
        "quay.io/openbao/openbao:2.6.2@sha256:11fd73a2102cda9c55d5d881a8c3210303146a7ec1e8ac76f526e175c6d24641";

    private const string CurrentSmokeApplyCommand = "kubectl --context=jpiquot@local apply -f deploy/openbao/smoke-test.yaml";

    private const string CurrentSmokeWaitCommand =
        "kubectl --context=jpiquot@local -n openbao wait --for=condition=complete job/hexalith-keys-smoke-test --timeout=2m";

    private const string AvailabilityHeading = "Availability profile";

    internal const string DivergencesHeading = "Named divergences";

    private const string UntrackedStateHeading = "Deployed platform state not tracked in this repository";

    private const string SmokeTestRerunHeading =
        "3.1 Re-run under the CA-only volume projection (dev-story, 2026-07-28)";

    private const string BoundedRemeasureHeading = "8. Bounded live re-measure (2026-09-06)";

    private const string ReplicasSchedulingHeading = "8.2 Replicas and scheduling";

    private const string ExtraObjectsHeading =
        "8.8 Additional objects seen, outside the bound comparison";

    private const string OpenObligationsHeading = "6.4 Obligations this review opened";

    private const string SealLimitationKey = "Static file-based seal";

    private const string IngressLimitationKey = "Namespace-wide port 8200 ingress";

    // AC2 (amended 2026-07-28): the documented availability profile must match the platform measured on
    // 2026-07-28, not what deploy/openbao/values.yaml declares. Changing either literal below is a claim
    // that the running platform changed, and must be re-measured before it is made.
    private const string MeasuredRaftVoters = "3";

    private const string MeasuredHaMode = "ha_enabled: true";

    private const string SmokeTestApplyCommand = "kubectl apply -f deploy/openbao/smoke-test.yaml";

    private const string SmokeTestWaitCommand =
        "kubectl -n openbao wait --for=condition=complete job/hexalith-keys-smoke-test --timeout=2m";

    /// <summary>Vocabulary AC2 forbids around either accepted limitation. With three Raft voters a reader
    /// can easily mistake process-level failover for real availability, so the ban covers the accepted
    /// limitations, the availability narrative, and the measured-profile table — the sections where such a
    /// claim would actually be written. Spaced and hyphenated spellings are both listed because the
    /// document is hard-wrapped and either form reads the same to a reviewer.</summary>
    private static readonly string[] ForbiddenStrengthClaims =
    [
        "hardened",
        "production-HA",
        "production HA",
        "highly available",
        "high availability",
        "production-ready",
        "production ready",
        "production-grade",
    ];

    [Fact]
    public void OpenBaoPlatformRecords_Exist()
    {
        foreach (string relativePath in ScannedRecords())
        {
            File.Exists(ResolveRepoPath(relativePath)).ShouldBeTrue(
                $"Story 31.1 platform record not found at {relativePath}");
        }
    }

    [Fact]
    public void AcceptedLimitations_HaveExactHeaderTwoKeyedRowsAndNoEmptyCell()
    {
        var document = new MarkdownContractDocument(ReadDoc());

        // NOTE: GetSection includes subordinate sections and GetTable requires exactly one table in the
        // resolved range, so the "Accepted limitations" H2 must remain the only table-bearing heading in
        // its subtree. Its two H3 narrative subsections are deliberately table-free; adding a table to
        // either fails here with "found 2", which names the count rather than the cause.
        document.GetTableHeader(LimitationsHeading).ShouldBe(
            ["Limitation", "Owner", "Consequence", "Compensating controls", "Reopen trigger"]);

        IReadOnlyList<IReadOnlyList<string>> rows = document.GetTableRows(LimitationsHeading);
        rows.Count.ShouldBe(2, "AC2 accepts exactly two limitations; adding or dropping one is a scope change.");
        rows.Select(static row => row[0]).ShouldBe([SealLimitationKey, IngressLimitationKey]);

        foreach (IReadOnlyList<string> row in rows)
        {
            ShouldBeSubstantiveRow(row, LimitationsHeading);
        }
    }

    [Fact]
    public void AcceptedLimitations_AreNeverDescribedWithStrengthVocabulary()
    {
        var document = new MarkdownContractDocument(ReadDoc());

        // AC2 bans the claim in the limitation rows AND in any surrounding prose about either limitation.
        // The availability narrative and the measured-profile table are in scope because that is where a
        // three-voter platform would most plausibly be overclaimed; the two H3 limitation subsections need
        // no separate entry, since GetSection already includes them in the H2 range. Whitespace is
        // normalized first, otherwise a multi-word claim such as "highly available" would evade the ban
        // simply by falling across a line break in this hard-wrapped document.
        // Story 31.1 second-pass code review 2026-07-28: the three configured scopes were also redundant —
        // GetSection includes subordinate sections — while the document PREAMBLE and five H2 sections
        // (`Owned manifests`, `Named divergences`, `Dapr secret boundaries`, `Health and access checks`,
        // `Rotation and recovery`) were unguarded. Writing "This is a production-ready secrets platform."
        // into the preamble, the most prominent position in the file, defeated AC2 entirely. The ban is now
        // document-wide: there is no section of an operations document for this platform in which a
        // strength claim would be true.
        string whole = NormalizeWhitespace(ReadDoc());

        foreach (string claim in ForbiddenStrengthClaims)
        {
            whole.ShouldNotContain(
                claim,
                Case.Insensitive,
                $"This platform must never be described as '{claim}' anywhere in the document (AC2).");
        }
    }

    [Fact]
    public void AvailabilityProfile_IsBoundToTheMeasuredPlatformNotTheManifest()
    {
        var document = new MarkdownContractDocument(ReadDoc());

        // Anchored to the start of the cell, not merely contained in it: a partially edited cell such as
        // "`1` today (was `3`)" satisfied a ShouldContain and would have passed.
        ReadProfileRow(document, "Raft voters")[1].ShouldStartWith(
            $"`{MeasuredRaftVoters}`",
            Case.Sensitive,
            $"The documented Raft voter count must be the measured `{MeasuredRaftVoters}`.");
        ReadProfileRow(document, "HA mode")[1].ShouldStartWith(
            $"`{MeasuredHaMode}`",
            Case.Sensitive,
            $"The documented HA mode must be the measured `{MeasuredHaMode}`.");

        // Both halves of the amended AC2 premise must be stated plainly: leader election exists between
        // the voters, and one Kubernetes node holds all of them. Compared whitespace-normalized, because
        // the document is hard-wrapped and a phrase may straddle a line break.
        string availability = NormalizeWhitespace(document.GetSection(AvailabilityHeading));
        availability.ShouldContain("leader election", Case.Insensitive, "State that leader election exists between the voters.");
        availability.ShouldContain("node1", Case.Sensitive, "Name the single node that hosts every voter.");
        availability.ShouldContain("failure domain", Case.Insensitive, "State that the node is the entire failure domain.");

        YamlNode server = ParseDocuments(ReadOpenBaoRecord("deploy/openbao/values.yaml")).Single()["server"];
        server["ha"]["enabled"].ToString().ShouldBe("true");
        server["ha"]["replicas"].ToString().ShouldBe(MeasuredRaftVoters);
        server["standalone"]["enabled"].ToString().ShouldBe("false");
    }

    [Fact]
    public void SmokeTest_IsNamedExactlyAndItsExecutedResultIsRecorded()
    {
        var document = new MarkdownContractDocument(ReadDoc());
        string smokeTest = document.GetSection("Smoke test");

        smokeTest.ShouldContain(CurrentSmokeApplyCommand, Case.Sensitive, "AC1 requires the smoke test to be runnable with a named command.");
        smokeTest.ShouldContain(CurrentSmokeWaitCommand, Case.Sensitive, "AC1 requires the named completion command.");

        // A named command without a recorded outcome is not AC1's "recorded result".
        IReadOnlyList<IReadOnlyList<string>> result = document.GetTableRows("Recorded result");
        document.GetTableHeader("Recorded result").ShouldBe(["Field", "Observed value"]);
        result.Select(static row => row[0]).ShouldBe(
            ["`initialized`", "`sealed`", "`storage_type`", "`ha_enabled`", "`version`"]);
        result.Single(static row => row[0] == "`initialized`")[1].ShouldBe("`true`");
        result.Single(static row => row[0] == "`sealed`")[1].ShouldBe("`false`");
        result.Single(static row => row[0] == "`storage_type`")[1].ShouldBe("`raft`");
        result.Single(static row => row[0] == "`ha_enabled`")[1].ShouldBe("`true`");
        result.Single(static row => row[0] == "`version`")[1].ShouldBe("`2.6.0`");

        smokeTest.ShouldContain("31-1-openbao-platform-evidence.md", Case.Sensitive, "The recorded result must reference its evidence artifact.");
    }

    [Fact]
    public void OwnedManifests_EachHaveADocumentedSectionTiedToTheirSource()
    {
        var document = new MarkdownContractDocument(ReadDoc());
        const string valuesHeading = "`deploy/openbao/values.yaml`";

        YamlNode values = ParseDocuments(ReadOpenBaoRecord("deploy/openbao/values.yaml")).Single();
        YamlNode server = values["server"];
        YamlNode raft = server["ha"]["raft"];
        string config = raft["config"].ToString();
        const string qualificationTag = "2.6.4@sha256:cf2340fc9a22cb9358ca0defd1f39b65673836bd23fe2bb8984a07e11fe13ef4";
        values["fullnameOverride"].ToString().ShouldBe("hexalith-keys");
        server["image"]["tag"].ToString().ShouldBe(qualificationTag);
        values["global"]["tlsDisable"].ToString().ShouldBe("false");
        server["ha"]["replicas"].ToString().ShouldBe("3");
        raft["enabled"].ToString().ShouldBe("true");
        raft["setNodeId"].ToString().ShouldBe("true");
        server["service"]["type"].ToString().ShouldBe("ClusterIP");
        server["serviceAccount"]["serviceDiscovery"]["enabled"].ToString().ShouldBe("true");
        server["authDelegator"]["enabled"].ToString().ShouldBe("true");
        server["dataStorage"]["storageClass"].ToString().ShouldBe("openebs-hostpath-retain");
        server["auditStorage"]["storageClass"].ToString().ShouldBe("openebs-hostpath-retain");
        config.ShouldContain("tls_min_version = \"tls12\"", Case.Sensitive);
        config.ShouldContain("storage \"raft\"", Case.Sensitive);
        config.ShouldContain("service_registration \"kubernetes\"", Case.Sensitive);
        config.ShouldContain("seal \"static\"", Case.Sensitive);
        config.ShouldContain("audit \"file\" \"persistent\"", Case.Sensitive);

        ShouldBindManifestRow(document, valuesHeading, "`fullnameOverride: hexalith-keys`");
        ShouldBindManifestRow(document, valuesHeading, "`server.image.tag`", qualificationTag);
        ShouldBindManifestRow(document, valuesHeading, "`global.tlsDisable: false`", "tls_min_version = \"tls12\"");
        ShouldBindManifestRow(document, valuesHeading, "`server.ha.replicas: 3`", ".spec.replicas = 3");
        ShouldBindManifestRow(document, valuesHeading, "`server.ha.raft.enabled: true`", "storage \"raft\"");
        ShouldBindManifestRow(document, valuesHeading, "`server.ha.raft.setNodeId: true`", "BAO_RAFT_NODE_ID");
        ShouldBindManifestRow(document, valuesHeading, "`server.service.type: ClusterIP`", "ClusterIP");
        ShouldBindManifestRow(document, valuesHeading, "`server.serviceAccount.serviceDiscovery.enabled: true`", "service_registration \"kubernetes\"");
        ShouldBindManifestRow(document, valuesHeading, "`server.authDelegator.enabled: true`", "system:auth-delegator");
        ShouldBindManifestRow(document, valuesHeading, "`server.ha.raft.config` seal stanza", "seal \"static\"");
        ShouldBindManifestRow(document, valuesHeading, "`server.ha.raft.config` audit stanza", "audit \"file\" \"persistent\"");
        ShouldBindManifestRow(document, ProfileHeading, "Persistent volumes", "openebs-hostpath-retain");

        // The cert-manager ingress source is asserted as AGREEMENT, not presence. It has no measured
        // consumer and the document names its removal as the reopen trigger, so pinning its presence would
        // have made executing that remediation a test failure. This form fails only when the manifest and
        // the document disagree, so a coordinated removal from both is a passing state.
        var ingress = (YamlSequenceNode)server["networkPolicy"]["ingress"];
        bool manifestAdmitsCertManager = ingress.SelectMany(static rule => (YamlSequenceNode)rule["from"])
            .OfType<YamlMappingNode>()
            .Where(static source => source.Children.ContainsKey("namespaceSelector"))
            .Select(static source => (YamlMappingNode)source["namespaceSelector"]["matchLabels"])
            .Any(static selector => selector.Children.TryGetValue("kubernetes.io/metadata.name", out YamlNode? label)
                && label.ToString() == "cert-manager");
        IReadOnlyList<string> ingressRow = ReadManifestRow(document, valuesHeading, "`server.networkPolicy.ingress`");
        ingressRow[1].Contains("cert-manager", StringComparison.OrdinalIgnoreCase).ShouldBe(
            manifestAdmitsCertManager,
            "deploy/openbao/values.yaml and the documented NetworkPolicy ingress row must agree about the cert-manager source; narrow or remove it in both together.");
        ingressRow[1].ShouldContain("hexalith-memories", Case.Sensitive, "The application namespace is the rule's only justified source and must stay documented.");

        // The reconciled profile must never be silently weakened back. Story 31.1 second-pass code review
        // 2026-07-28: a lone ShouldNotContain("tls_disable = 1") pinned one spelling — the valid HCL
        // `tls_disable = true` disabled TLS with every assertion green. Assert the positive and reject the
        // enabling forms by pattern.
        config.ShouldContain("tls_disable = 0", Case.Sensitive, "TLS must stay enabled on the listener.");
        config.ShouldNotMatch(@"tls_disable\s*=\s*""?(1|true|yes|on)""?", "TLS must never be disabled on the listener, by any spelling.");

        // The encrypted Raft store and audit trail survive StatefulSet deletion and scale-down.
        YamlNode retention = server["persistentVolumeClaimRetentionPolicy"];
        retention["whenDeleted"].ToString().ShouldBe("Retain");
        retention["whenScaled"].ToString().ShouldBe("Retain");

        foreach (string secret in new[] { "openbao-server-tls", "openbao-seal" })
        {
            ReadNamedItem(server["volumes"], secret)["secret"]["defaultMode"].ToString().ShouldBe("288");
        }

        config.ShouldContain("leader_ca_cert_file", Case.Sensitive, "retry_join must verify the leader's TLS identity.");
        config.ShouldNotMatch(@"node_id\s*=", "A static node_id would give every voter one identity; setNodeId supplies it per pod.");

        // namespace.yaml — Restricted Pod Security and the two ownership annotations.
        const string namespaceHeading = "`deploy/openbao/namespace.yaml`";
        YamlNode openBaoNamespace = ParseDocuments(ReadOpenBaoRecord("deploy/openbao/namespace.yaml")).Single();
        YamlNode labels = openBaoNamespace["metadata"]["labels"];
        foreach (string key in new[] { "enforce", "audit", "warn" })
        {
            labels[$"pod-security.kubernetes.io/{key}"].ToString().ShouldBe("restricted");
        }

        YamlNode annotations = openBaoNamespace["metadata"]["annotations"];
        annotations["hexalith.io/platform-owner"].ToString().ShouldBe("jpiquot");
        annotations["hexalith.io/security-reviewer"].ToString().ShouldBe("murat-tea-for-jpiquot");
        labels["kubernetes.io/metadata.name"].ToString().ShouldBe("openbao");

        ShouldBindManifestRow(document, namespaceHeading, "`pod-security.kubernetes.io/enforce: restricted`", "Restricted profile");
        ShouldBindManifestRow(document, namespaceHeading, "`hexalith.io/platform-owner: jpiquot`", "jpiquot");
        ShouldBindManifestRow(document, namespaceHeading, "`hexalith.io/security-reviewer: murat-tea-for-jpiquot`", "murat-tea-for-jpiquot");
        ShouldBindManifestRow(document, namespaceHeading, "`kubernetes.io/metadata.name: openbao`", "namespaceSelector");

        const string hardeningHeading = "`deploy/openbao/service-account-hardening.yaml`";
        YamlNode hardening = ParseDocuments(ReadOpenBaoRecord("deploy/openbao/service-account-hardening.yaml")).Single();
        hardening["automountServiceAccountToken"].ToString().ShouldBe("false");
        ShouldBindManifestRow(document, hardeningHeading, "`automountServiceAccountToken: false`", "overridden to `true` at pod level");

        string hardeningSection = NormalizeWhitespace(document.GetSection(hardeningHeading));
        hardeningSection.ShouldContain("pod-level", Case.Insensitive, "The section must state that the pod-level setting overrides the ServiceAccount default.");

        // Story 31.1 second-pass code review 2026-07-28: this ban was section-scoped, so moving the sentence
        // into the (previously unpinned) profile-table `ServiceAccount token` cell undid Task 2's explicit
        // correction with the suite green. The claim is false about this platform wherever it is written.
        NormalizeWhitespace(ReadDoc()).ShouldNotContain(
            "does not receive an unused Kubernetes API token",
            Case.Insensitive,
            "The pre-Story-31.1 claim was measurably false as deployed and must not return anywhere in the document.");

        // smoke-test.yaml — endpoint, CA-only projection, one-shot semantics.
        const string smokeTestHeading = "`deploy/openbao/smoke-test.yaml`";
        string smokeTest = ReadOpenBaoRecord("deploy/openbao/smoke-test.yaml");
        YamlNode smokeRoot = ParseDocuments(smokeTest).Single();
        YamlNode smokeSpec = smokeRoot["spec"];
        YamlNode smokePod = smokeSpec["template"]["spec"];
        YamlNode status = ReadNamedItem(smokePod["containers"], "status");
        const string smokeDigest = "sha256:900bb64d0671cd1d82b693c56206f7263b582445f3a3bb6ba6e5213f524a6653";
        smokeRoot["kind"].ToString().ShouldBe("Job");
        smokeRoot["metadata"]["name"].ToString().ShouldBe("hexalith-keys-smoke-test");
        smokeSpec["ttlSecondsAfterFinished"].ToString().ShouldBe("300");
        smokeSpec["backoffLimit"].ToString().ShouldBe("0");
        smokeSpec["activeDeadlineSeconds"].ToString().ShouldBe("60");
        status["image"].ToString().ShouldBe($"quay.io/openbao/openbao:2.6.0@{smokeDigest}");
        ReadNamedItem(status["env"], "BAO_ADDR")["value"].ToString().ShouldBe("https://hexalith-keys.openbao.svc.cluster.local:8200");
        ReadNamedItem(status["env"], "BAO_CACERT")["value"].ToString().ShouldBe("/openbao/tls/ca.crt");
        ShouldBindManifestRow(document, smokeTestHeading, "`kind: Job`, `name: hexalith-keys-smoke-test`", "hexalith-keys-smoke-test");
        ShouldBindManifestRow(document, smokeTestHeading, "`BAO_ADDR: https://hexalith-keys.openbao.svc.cluster.local:8200`", "hexalith-keys.openbao.svc.cluster.local");
        ShouldBindManifestRow(document, smokeTestHeading, "`BAO_CACERT: /openbao/tls/ca.crt`", "openbao-server-tls");
        const string smokeLimits = "`backoffLimit: 0`, `activeDeadlineSeconds: 60`, `ttlSecondsAfterFinished: 300`";
        ShouldBindManifestRow(document, smokeTestHeading, smokeLimits, "one attempt");
        ShouldBindManifestRow(document, smokeTestHeading, smokeLimits, "one minute");
        ShouldBindManifestRow(document, smokeTestHeading, $"image digest `{smokeDigest}`", "fixed approved OpenBao 2.6.0 CA-only CLI");
        NormalizeWhitespace(document.GetSection("Repository adoption on 2026-10-04"))
            .ShouldContain("compatibility verification remains pending security requalification", Case.Sensitive);
        smokeTest.ShouldNotMatch(
            @"(?i)(tls-skip-verify|BAO_SKIP_VERIFY|VAULT_SKIP_VERIFY)",
            "The smoke test must keep verifying OpenBao's TLS identity, by any spelling.");

        // The Job must project only the CA. Without `items` the whole Secret is mounted, which hands the
        // server private key to a throwaway status pod. Parse structurally via YamlDotNet so key ordering
        // or whitespace differences (e.g. `- path: tls.key\n  key: tls.key`) cannot bypass the single-key guard.
        var volumes = (YamlSequenceNode)smokePod["volumes"];
        var tlsVolume = volumes.Children.OfType<YamlMappingNode>()
            .Single(static v => v.Children.ContainsKey("secret")
                && ((YamlMappingNode)v["secret"])["secretName"].ToString() == "openbao-server-tls");
        var secretSpec = (YamlMappingNode)tlsVolume["secret"];
        var projectedItems = ((YamlSequenceNode)secretSpec["items"]).Children.OfType<YamlMappingNode>().ToArray();
        projectedItems.Length.ShouldBe(1, "smoke-test.yaml must project exactly one Secret key; a second entry returns the server private key to the status pod.");
        projectedItems[0]["key"].ToString().ShouldBe("ca.crt");
        projectedItems[0]["path"].ToString().ShouldBe("ca.crt");
        smokeTest.ShouldNotContain("- key: tls.key", Case.Sensitive, "The server private key must never be projected into the status pod.");
    }

    [Fact]
    public void NamedDivergencesAndUntrackedState_CarryOwnerAndReopenTriggerPerRow()
    {
        // Every open item this story produced lives in these two tables — including the record that the
        // reconciled values.yaml has not been re-applied, which is the AC1 escape hatch Task 2 permits.
        // Before this guard existed both tables could be deleted, or any Owner cell blanked, with the
        // whole suite green.
        var document = new MarkdownContractDocument(ReadDoc());

        document.GetTableHeader(DivergencesHeading).ShouldBe(
            ["Divergence", "Owner", "Why it is open", "Reopen trigger"]);
        IReadOnlyList<IReadOnlyList<string>> divergences = document.GetTableRows(DivergencesHeading);

        // Story 31.1 second-pass code review 2026-07-28: the previous `>= 5` floor against a table of eight
        // rows permitted the deletion this method exists to prevent. Deleting the `authDelegator` row (an
        // unrevoked cluster-scoped grant) and the off-cluster-snapshot row (total data loss on node failure)
        // left the whole suite green — proven by mutation. Every row carrying open platform risk is now
        // pinned by key, so shrinking the register fails by name rather than by count.
        string[] requiredDivergenceKeys =
        [
            "has not been re-applied",
            "authDelegator",
            "off-cluster copy",
            "cert-manager",
            "profile annotations",
            "manifest hashes",
            "voter count",
            "Live rendered configuration differs from approved values",
            "Additional ingress policies widen effective sources",
            "Application namespace identity metadata no longer present",
            "Voting membership is unmeasured",
            "Declared configuration lacks loaded-runtime reconciliation",
            "Traefik custom-route exposure is unmeasured",
        ];

        foreach (string requiredKey in requiredDivergenceKeys)
        {
            divergences.Select(static row => row[0]).ShouldContain(
                key => key.Contains(requiredKey, StringComparison.OrdinalIgnoreCase),
                1,
                $"The '{requiredKey}' divergence must stay recorded with its owner and reopen trigger.");
        }

        divergences.Count.ShouldBeGreaterThanOrEqualTo(
            requiredDivergenceKeys.Length,
            "Task 2 requires every unreconciled setting to stay named; silently shrinking this table hides an open item.");
        foreach (IReadOnlyList<string> row in divergences)
        {
            ShouldBeSubstantiveRow(row, DivergencesHeading);
        }

        IReadOnlyList<string> helmDivergence = divergences.Single(
            static row => row[0].Contains("has not been re-applied", StringComparison.OrdinalIgnoreCase));
        HelmRowMustRecordTheCarveOut(helmDivergence, "The named-divergence helm row");
        helmDivergence[3].ShouldContain(
            "helm diff",
            Case.Insensitive,
            "The reopen trigger remains an empty Platform Operations helm diff.");

        document.GetTableHeader(UntrackedStateHeading).ShouldBe(
            ["Artifact", "Kind", "Owner", "Disposition and reopen trigger"]);
        IReadOnlyList<IReadOnlyList<string>> untracked = document.GetTableRows(UntrackedStateHeading);
        untracked.Count.ShouldBeGreaterThanOrEqualTo(9, "Every deployed-but-untracked artifact stays named with an owner.");
        foreach (IReadOnlyList<string> row in untracked)
        {
            ShouldBeSubstantiveRow(row, UntrackedStateHeading);
        }

        // 2026-09-08: §8.8 extra objects join this table, not accepted limitations. Pin by key so
        // dropping a row while keeping the count with a dummy still fails.
        string[] requiredUntrackedKeys =
        [
            "deployment-seal-transit",
            "deployment-seal-external",
            "deployment-seal-runner-token",
            "ext-secrets-1-custody-provider-29a4ace57e04",
            "`deployment-seal-runner`",
        ];
        foreach (string requiredKey in requiredUntrackedKeys)
        {
            IReadOnlyList<string> row = untracked.Single(
                candidate => candidate[0].Contains(requiredKey, StringComparison.OrdinalIgnoreCase));
            row[2].ShouldContain(
                "Platform Operations",
                Case.Sensitive,
                $"Untracked row '{requiredKey}' must keep owner Platform Operations.");
            row[2].ShouldContain(
                "jpiquot",
                Case.Sensitive,
                $"Untracked row '{requiredKey}' must keep owner jpiquot.");
            row[3].ShouldContain(
                "Reopen",
                Case.Insensitive,
                $"Untracked row '{requiredKey}' must carry a reopen trigger.");
        }

        untracked.Single(
            static row => row[0].Contains("deployment-seal-external", StringComparison.OrdinalIgnoreCase))[3]
            .ShouldContain(
                "DW-729",
                Case.Sensitive,
                "deployment-seal-external reopen may name DW-729 until its .spec is captured.");
    }

    [Fact]
    public void DeployedProfileTable_PinsEveryMeasuredRowByKey()
    {
        // Story 31.1 second-pass code review 2026-07-28. The table the document presents as THE measurement
        // was the least-protected structure in the file: 30 of its 33 rows were unpinned, including
        // `ServiceAccount token` — the row carrying this story's headline correction — and `Seal`. GetTable
        // requires only two cells, so `| Seal |  |` parsed and asserted nothing.
        var document = new MarkdownContractDocument(ReadDoc());

        document.GetTableHeader(ProfileHeading).ShouldBe(["Contract", "Measured value on 2026-07-28"]);

        string[] requiredProfileKeys =
        [
            "Chart", "Server image", "Raft voters", "HA mode", "Voter scheduling", "Seal",
            "Persistent volumes", "PVC retention", "Pod Security", "ServiceAccount token",
            "Token review binding", "NetworkPolicy", "Backup", "Update strategy",
        ];

        IReadOnlyList<IReadOnlyList<string>> rows = document.GetTableRows(ProfileHeading);
        foreach (string key in requiredProfileKeys)
        {
            // Exact key match: `Seal`/`Recovery seal` and `Pod Security`/`Pod security context` are
            // distinct rows that a substring test would conflate into one.
            rows.Select(static row => row[0]).ShouldContain(
                candidate => string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase),
                1,
                $"The measured-profile table must keep its '{key}' row.");
        }

        // The VALUE cell must be present and not a placeholder. The 12-character floor used on the prose
        // tables is deliberately NOT applied here: a measured value is often a short literal — `openbao`,
        // `raft`, `3` — and padding it to satisfy a length rule would make the table worse, not better.
        foreach (IReadOnlyList<string> row in rows)
        {
            row[1].Trim().ShouldNotBeNullOrWhiteSpace(
                $"Row '{row[0]}' under '{ProfileHeading}' records no measured value.");
            PlaceholderCells.ShouldNotContain(
                row[1].Trim(),
                $"Row '{row[0]}' under '{ProfileHeading}' records a placeholder instead of a measured value.");
        }

        // Both auth-delegator ClusterRoleBindings were measured; naming only the chart-rendered one
        // understates the granted privilege.
        ReadProfileRow(document, "Token review binding")[1].ShouldContain(
            "hexalith-keys-tokenreview",
            Case.Sensitive,
            "The measured token-review row must name the untracked duplicate binding as well as the chart-rendered one.");
    }

    [Fact]
    public void OperationalSections_StayBoundToTheirRecordedRemediations()
    {
        // Story 31.1 second-pass code review 2026-07-28: every prose remediation the FIRST review landed was
        // deletable with the suite green — the multi-voter health loop, the endpoint-staleness detection,
        // the `-tls-skip-verify` probe disclosure, and the Dapr boundary table. In a story whose deliverable
        // is documentation accuracy, unbound prose is not a deliverable.
        var document = new MarkdownContractDocument(ReadDoc());

        string health = NormalizeWhitespace(document.GetSection("Health and access checks"));
        health.ShouldContain("hexalith-keys-1", Case.Sensitive, "The health block must cover every voter, not only hexalith-keys-0.");
        health.ShouldContain("hexalith-keys-2", Case.Sensitive, "The health block must cover every voter, not only hexalith-keys-0.");
        health.ShouldContain("endpoints", Case.Insensitive, "The endpoint staleness re-check must stay documented.");

        // 2026-09-08: ClusterIP / "no ingress" must stay scoped to hexalith-keys* so restoring
        // "every Service must remain ClusterIP" or an unqualified "no ingress" fails. Health,
        // the values bind cell, and the seal compensating-control cell are the live contract.
        ClusterIpClaimMustStayScopedToHexalithKeysServices(
            health,
            "Health and access checks");
        health.ShouldContain(
            "deployment-seal-transit",
            Case.Sensitive,
            "Health expected results must name the extra NodePort Service so it is not a health failure.");
        const string valuesHeading = "`deploy/openbao/values.yaml`";
        ClusterIpClaimMustStayScopedToHexalithKeysServices(
            ReadManifestRow(document, valuesHeading, "`server.service.type: ClusterIP`")[1],
            "The server.service.type: ClusterIP bind cell");
        ClusterIpClaimMustStayScopedToHexalithKeysServices(
            document.GetTableRows(LimitationsHeading)
                .Single(static row => string.Equals(row[0], SealLimitationKey, StringComparison.Ordinal))[3],
            "The seal compensating-controls cell");
        ClusterIpClaimMustStayScopedToHexalithKeysServices(
            ReadProfileRow(document, "Services")[1],
            "The deployed-profile Services row");

        string probes = NormalizeWhitespace(document.GetSection("TLS posture of the probes"));
        probes.ShouldContain("tls-skip-verify", Case.Sensitive, "The deployed readiness probe's skip-verify flag must stay disclosed (AC1 exact deployed configuration).");

        string dapr = NormalizeWhitespace(document.GetSection("Dapr secret boundaries"));
        dapr.ShouldContain("hashicorp.vault", Case.Sensitive, "The Dapr component type must stay documented.");

        string rotation = NormalizeWhitespace(document.GetSection("Rotation and recovery"));
        rotation.ShouldContain("do not delete", Case.Insensitive, "The do-not-delete-the-PVCs instruction must be preserved (Task 3).");
    }

    [Fact]
    public void PlatformEvidence_RecordsExecutedSmokeTestAndReviewerState()
    {
        string evidence = ReadOpenBaoRecord(EvidenceRelativePath);

        // C3: an executed command with its observed outcome, not a synthesized payload. Story 31.1
        // second-pass code review 2026-07-28: these were whole-document ShouldContain calls — the exact
        // pattern the first review rejected for the C7 half below and made structural. Every literal appears
        // in the SUPERSEDED 09:43 run as well as the current-manifest 13:24 re-run, so deleting the re-run
        // section left the method green while §6.4's own reopen trigger had no executable form at all. C3 is
        // now read from the re-run section, which is the only run produced under the shipped manifest.
        var evidenceStructure = new MarkdownContractDocument(evidence);
        string rerun = NormalizeWhitespace(evidenceStructure.GetSection(SmokeTestRerunHeading));
        rerun.ShouldContain(SmokeTestApplyCommand, Case.Sensitive, "C3 requires the exact apply command in the current-manifest re-run.");
        rerun.ShouldContain(SmokeTestWaitCommand, Case.Sensitive, "C3 requires the exact wait command in the current-manifest re-run.");
        rerun.ShouldContain("condition met", Case.Sensitive, "C3 requires the observed completion outcome of the current-manifest run.");
        rerun.ShouldContain("\"ha_enabled\": true", Case.Sensitive, "C3 requires the observed status fields of the current-manifest run.");
        rerun.ShouldContain("\"storage_type\": \"raft\"", Case.Sensitive, "C3 requires the observed status fields of the current-manifest run.");
        rerun.ShouldContain("ca.crt", Case.Sensitive, "The re-run must record that it executed under the CA-only projection.");

        string remeasure = evidenceStructure.GetSection(BoundedRemeasureHeading);
        string remeasureNormalized = NormalizeWhitespace(remeasure);
        remeasureNormalized.ShouldContain("2026-09-06T21:55:01Z", Case.Sensitive, "The bounded re-measure must record its UTC timestamp.");
        remeasureNormalized.ShouldContain("jpiquot@local", Case.Sensitive, "The bounded re-measure must name context jpiquot@local.");

        // Pin the bound-comparison line itself. A whole-section "unchanged" match is satisfied by
        // unrelated §8 sentences (image digest, NetworkPolicy spec, Helm revision count).
        IReadOnlyList<string> boundComparisonLines = [.. remeasure
            .Split('\n')
            .Select(static line => line.Trim())
            .Where(static line => line.Contains("Bound comparison vs the 2026-07-28 table", StringComparison.Ordinal))];
        boundComparisonLines.Count.ShouldBe(
            1,
            "The bounded re-measure must pin exactly one 'Bound comparison vs the 2026-07-28 table' line.");
        string boundComparison = StripMarkdownPunctuation(boundComparisonLines[0]);
        boundComparison.ShouldContain(
            "nodes, replicas, HA, hexalith-keys NetworkPolicy, and automount matched",
            Case.Insensitive,
            "The bound-comparison line must record the bound fields as matched.");
        boundComparison.ShouldContain(
            "secret inventory is not unchanged",
            Case.Insensitive,
            "The bound-comparison line must say the secret inventory is not unchanged.");

        string replicas = NormalizeWhitespace(evidenceStructure.GetSection(ReplicasSchedulingHeading));
        replicas.ShouldContain(
            "unprobed",
            Case.Insensitive,
            "§8.2 ClusterIP/PVC sentences must be marked unprobed against the 2026-09-06 bound list.");
        replicas.ShouldContain(
            "not kubectl-proven",
            Case.Insensitive,
            "§8.2 must not present ClusterIP/PVC as kubectl-proven.");

        string extraObjects = NormalizeWhitespace(evidenceStructure.GetSection(ExtraObjectsHeading));
        extraObjects.ShouldContain(
            UntrackedStateHeading,
            Case.Sensitive,
            "§8.8 must point at the untracked-state table.");
        extraObjects.ShouldContain(
            "DW-729",
            Case.Sensitive,
            "§8.8 must keep DW-729 for the uncaptured deployment-seal-external .spec.");

        var storyDocument = new MarkdownContractDocument(ReadOpenBaoRecord(StoryRelativePath));
        string storyText = ReadOpenBaoRecord(StoryRelativePath);
        storyText.ShouldContain(
            "Correction to the 2026-09-06 completion notes",
            Case.Sensitive,
            "A later dated note must record the edits the 2026-09-06 notes omitted.");
        storyText.ShouldContain(
            "Matched **5/5** this-phase paths",
            Case.Sensitive,
            "The 2026-09-08 Change Log row must record File List matched 5/5 this-phase paths.");
        IReadOnlyList<string> c2Row = storyDocument.GetTableRows(CheckpointsHeading)
            .Single(static row => row[0].StartsWith("C2 -", StringComparison.Ordinal));
        string c2Review = StripMarkdownPunctuation(c2Row[3]);
        c2Review.ShouldContain(
            "not a Story 31.1 done gate",
            Case.Insensitive,
            "C2 review state must record helm empty-diff is not a Story 31.1 done gate.");
        c2Review.ShouldNotContain(
            "explicit done gate",
            Case.Insensitive,
            "C2 must not restore the pre-carve-out explicit done-gate phrasing.");
        c2Review.ShouldNotContain(
            "does not reach done until",
            Case.Insensitive,
            "C2 must not restore 'does not reach done until'.");

        IReadOnlyList<IReadOnlyList<string>> openObligations = evidenceStructure.GetTableRows(OpenObligationsHeading);
        IReadOnlyList<string> helmObligation = openObligations.Single(
            static row => row[0].Contains("helm diff", StringComparison.OrdinalIgnoreCase));
        HelmRowMustRecordTheCarveOut(helmObligation, "Evidence §6.4 helm row");

        ValidateSecurityReviewerEvidence(evidence);
    }

    [Fact]
    public void CurrentDeploymentProfile_IsDatedAndBoundSeparatelyFromHistoryAndApprovedInputs()
    {
        var document = new MarkdownContractDocument(ReadDoc());
        var evidence = new MarkdownContractDocument(ReadOpenBaoRecord(EvidenceRelativePath));
        Dictionary<string, string> current = ReadMatchingDatedTables(
            document, CurrentProfileHeading, evidence, CurrentProfileEvidenceHeading,
            ["Contract", "Measured value on 2026-11-16"]);

        // Separate identities: neither the historical table nor approved values can satisfy a current row.
        current.Keys.ShouldBe(new[]
        {
            "Kubernetes context", "Kubernetes nodes", "Namespace / application namespace",
            "Helm release, Service, StatefulSet", "Helm release revisions", "Chart label",
            "Server image", "Server version", "Raft voters", "HA mode", "Initialization / recovery",
            "Storage and retry_join", "Per-pod addresses", "Seal", "Audit / leases / UI",
            "Persistent volumes", "Services", "TLS listener", "Service discovery / RBAC",
            "ServiceAccount token", "Token review binding", "Pod Security / ownership",
            "Pod / container security", "Affinity / update / retention", "Readiness / liveness",
            "Resources / logging", "Labels / config annotation", "Secret mounts", "Optional resources",
            "NetworkPolicy", "Backup", "Profile annotations",
        });
        current["Server image"].ShouldStartWith($"`{CurrentServerImage}`", Case.Sensitive);
        current["Server version"].ShouldBe($"`{CurrentServerVersion}` on all three servers");
        current["Chart label"].ShouldStartWith("`helm.sh/chart: openbao-0.29.5`", Case.Sensitive);
        current["Chart label"].ShouldContain("chart digest not measured", Case.Sensitive);
        current["Helm release revisions"].ShouldStartWith("10 metadata objects", Case.Sensitive);
        current["Raft voters"].ShouldStartWith("`3` replicas, `3/3` Ready", Case.Sensitive);
        current["Raft voters"].ShouldContain("all Running on `node1`", Case.Sensitive);
        current["Raft voters"].ShouldContain("voting membership unmeasured", Case.Sensitive);
        AssertCurrentMeasuredSecurity(current);
        current["HA mode"].ShouldStartWith("`ha_enabled: true`", Case.Sensitive);
        current["ServiceAccount token"].ShouldContain("default `false`", Case.Sensitive);
        current["ServiceAccount token"].ShouldContain("automountServiceAccountToken: true", Case.Sensitive);
        current["Readiness / liveness"].ShouldContain("no skip-verify flag", Case.Sensitive);
        current["Storage and retry_join"].ShouldContain("three TLS-verified retry_join peers", Case.Sensitive);
        current["Pod / container security"].ShouldContain("readOnlyRootFilesystem true", Case.Sensitive);
        current["NetworkPolicy"].ShouldContain("deployment-seal-external", Case.Sensitive);
        current["NetworkPolicy"].ShouldContain("ext-secrets-1-custody-provider-29a4ace57e04", Case.Sensitive);
        current["Profile annotations"].ShouldContain("hexalith-memories has no hexalith.io profile annotations", Case.Sensitive);

        ReadProfileRow(document, "Server version")[1].ShouldBe("`2.6.0`");
        ParseDocuments(ReadOpenBaoRecord("deploy/openbao/values.yaml")).Single()["server"]["image"]["tag"]
            .ToString().ShouldStartWith("2.6.4@sha256:", Case.Sensitive);
        string divergence = NormalizeWhitespace(string.Join(" ", document.GetTableRows(DivergencesHeading)
            .Single(static row => row[0] == "Approved inputs differ from current deployment")));
        divergence.ShouldContain("Platform Operations", Case.Sensitive);
        divergence.ShouldContain("2.6.4/chart 0.29.6", Case.Sensitive);
        divergence.ShouldContain("2.6.2 and chart label 0.29.5", Case.Sensitive);
        divergence.ShouldContain("No upgrade/downgrade", Case.Sensitive);

        IReadOnlyList<IReadOnlyList<string>> policies = evidence.GetTableRows("9.2 Read-only commands and projected observations");
        policies.Select(static row => row[0]).ShouldBe(new[]
        {
            "`hexalith-keys`", "`deployment-seal-external`", "`ext-secrets-1-custody-provider-29a4ace57e04`",
        });
        policies[1][1].ShouldContain("192.168.1.30/32", Case.Sensitive);
        policies[2][1].ShouldContain("ext-secrets-1-isolated", Case.Sensitive);
        policies[2][1].ShouldContain("ext-secrets-1-custody", Case.Sensitive);
    }

    [Fact]
    public void CurrentSmokeResult_BindsExecutedCommandsOutcomeAndAdmittedCaOnlyProjection()
    {
        var document = new MarkdownContractDocument(ReadDoc());
        var evidence = new MarkdownContractDocument(ReadOpenBaoRecord(EvidenceRelativePath));
        Dictionary<string, string> result = ReadMatchingDatedTables(
            document, CurrentSmokeHeading, evidence, CurrentSmokeEvidenceHeading,
            ["Field", "Observed value on 2026-11-16"], requireSubstantiveValues: false);
        result.Count.ShouldBe(9);
        result["initialized"].ShouldBe("`true`");
        result["sealed"].ShouldBe("`false`");
        result["storage_type"].ShouldBe("`raft`");
        result["ha_enabled"].ShouldBe("`true`");
        result["version"].ShouldBe($"`{CurrentServerVersion}`");
        result["Completion UTC"].ShouldBe("`2026-11-16T15:46:10Z`");
        result["Client image"].ShouldBe("`2.6.0@sha256:900bb64d0671cd1d82b693c56206f7263b582445f3a3bb6ba6e5213f524a6653`");
        result["Admitted CA projection"].ShouldBe(
            "Job and Pod: exactly `items: [{key: ca.crt, path: ca.crt}]`, Secret `openbao-server-tls`, mode 288; Job confirms read-only mount and automount false; Pod mount/automount fields unprobed");
        result["Job / Pod result"].ShouldBe(
            "`hexalith-keys-smoke-test` succeeded 1, Complete; Pod `hexalith-keys-smoke-test-5fj94` Succeeded, exit 0");
        string execution = NormalizeWhitespace(evidence.GetSection(CurrentSmokeEvidenceHeading));
        execution.ShouldContain(CurrentSmokeApplyCommand, Case.Sensitive);
        execution.ShouldContain(CurrentSmokeWaitCommand, Case.Sensitive);
        execution.ShouldContain("job.batch/hexalith-keys-smoke-test condition met", Case.Sensitive);
        execution.ShouldContain("get job hexalith-keys-smoke-test -o json", Case.Sensitive);
        execution.ShouldContain("get pods -l job-name=hexalith-keys-smoke-test -o json", Case.Sensitive);
        execution.ShouldContain("before TTL cleanup", Case.Sensitive);
        ValidateCurrentSmokeCheckpoint(ReadOpenBaoRecord(StoryRelativePath), result);

    }

    [Fact]
    public void CurrentProfileSecurity_RejectsJointPlaceholderAndDisabledTlsCorruption()
    {
        string document = ReadDoc();
        string evidence = ReadOpenBaoRecord(EvidenceRelativePath);
        foreach ((string key, string value) in new[]
        {
            ("TLS listener", "TODO"),
            ("TLS listener", "ConfigMap declared HCL: tls_disable = 1; tls_min_version = \"tls12\""),
            ("Pod / container security", "StatefulSet template only: runAsNonRoot false; allowPrivilegeEscalation true"),
        })
        {
            string corruptDocument = ReplaceTableCell(document, CurrentProfileHeading, key, 1, value);
            string corruptEvidence = ReplaceTableCell(evidence, CurrentProfileEvidenceHeading, key, 1, value);
            Should.Throw<ShouldAssertException>(() =>
            {
                Dictionary<string, string> current = ReadMatchingDatedTables(
                    new MarkdownContractDocument(corruptDocument), CurrentProfileHeading,
                    new MarkdownContractDocument(corruptEvidence), CurrentProfileEvidenceHeading,
                    ["Contract", "Measured value on 2026-11-16"]);
                AssertCurrentMeasuredSecurity(current);
            });
        }
    }

    /// <summary>Pins security declarations independently of matching prose in two records. Their
    /// template/ConfigMap origin remains explicit; this proves no loaded-runtime reconciliation.</summary>
    private static void AssertCurrentMeasuredSecurity(IReadOnlyDictionary<string, string> current)
    {
        current["TLS listener"].ShouldContain("ConfigMap declared HCL", Case.Sensitive);
        current["TLS listener"].ShouldContain("tls_disable = 0", Case.Sensitive);
        current["TLS listener"].ShouldContain("tls_min_version = \"tls12\"", Case.Sensitive);
        current["TLS listener"].ShouldNotMatch(@"tls_disable\s*=\s*""?(1|true|yes|on)""?");
        current["Seal"].ShouldContain("file:///openbao/userconfig/openbao-seal/current.key", Case.Sensitive);
        foreach (string declaration in new[]
        {
            "runAsNonRoot true", "uid 100", "gid/fsGroup 1000", "seccomp RuntimeDefault",
            "allowPrivilegeEscalation false", "drop ALL", "readOnlyRootFilesystem true",
        })
        {
            current["Pod / container security"].ShouldContain(declaration, Case.Sensitive);
        }

        foreach (string key in new[] { "Per-pod addresses", "Pod / container security", "Readiness / liveness", "Resources / logging", "Secret mounts" })
        {
            current[key].ShouldContain("StatefulSet template only", Case.Sensitive);
            current[key].ShouldContain("admitted Pod fields unprobed", Case.Sensitive);
        }

        current["Secret mounts"].ShouldContain("readOnly true, defaultMode 288", Case.Sensitive);
        current["Affinity / update / retention"].ShouldContain("PVC whenDeleted/whenScaled Retain", Case.Sensitive);
        current["Services"].ShouldContain("four `hexalith-keys*` Services are ClusterIP", Case.Sensitive);
        current["Services"].ShouldContain("Traefik custom routes unprobed", Case.Sensitive);
    }

    /// <summary>Binds checkpoint C3 to the current execution, never to the historical smoke table.</summary>
    private static void ValidateCurrentSmokeCheckpoint(string storyText, IReadOnlyDictionary<string, string> result)
    {
        IReadOnlyList<string> row = new MarkdownContractDocument(storyText).GetTableRows(CheckpointsHeading)
            .Single(static candidate => candidate[0].StartsWith("C3 -", StringComparison.Ordinal));
        row[2].ShouldContain("31-1-openbao-platform-evidence.md", Case.Sensitive);
        row[2].ShouldContain("9.3 (current)", Case.Sensitive);
        row[2].ShouldContain(CurrentSmokeApplyCommand, Case.Sensitive);
        row[2].ShouldContain(CurrentSmokeWaitCommand, Case.Sensitive);
        row[3].ShouldContain(result["Completion UTC"].Trim('`'), Case.Sensitive);
        row[3].ShouldContain($"measured {result["version"].Trim('`')} server", Case.Sensitive);
        row[3].ShouldContain("initialized true / sealed false / Raft / HA true", Case.Sensitive);
        row[3].ShouldContain("Job and Pod each project ca.crt only", Case.Sensitive);
        row[4].ShouldStartWith("complete", Case.Sensitive);
        row[5].ShouldBe(result["Completion UTC"].Trim('`')[..10]);
    }

    /// <summary>Compares every exact row/value across two current, dated records. Historical tables
    /// cannot satisfy either lookup, and duplicated or missing keys fail before value comparison.</summary>
    private static Dictionary<string, string> ReadMatchingDatedTables(
        MarkdownContractDocument document,
        string documentHeading,
        MarkdownContractDocument evidence,
        string evidenceHeading,
        string[] headers,
        bool requireSubstantiveValues = true)
    {
        document.GetTableHeader(documentHeading).ShouldBe(headers);
        evidence.GetTableHeader(evidenceHeading).ShouldBe(headers);
        IReadOnlyList<IReadOnlyList<string>> rows = document.GetTableRows(documentHeading);
        IReadOnlyList<IReadOnlyList<string>> evidenceRows = evidence.GetTableRows(evidenceHeading);
        rows.Count.ShouldBe(evidenceRows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].ShouldBe(evidenceRows[i], $"Current row {i} must agree between {documentHeading} and {evidenceHeading}.");
            if (requireSubstantiveValues)
            {
                ShouldBeSubstantiveCell(rows[i][1], rows[i][0], documentHeading);
            }
            else
            {
                rows[i][1].ShouldNotBeNullOrWhiteSpace();
                rows[i][1].Trim().ShouldNotBeOneOf(PlaceholderCells);
            }
        }

        return rows.ToDictionary(static row => row[0], static row => row[1], StringComparer.Ordinal);
    }

    /// <summary>Binds the deployed-value cell rather than matching the row's lookup key.</summary>
    private static void ShouldBindManifestRow(
        MarkdownContractDocument document,
        string heading,
        string rowKey,
        string? documentedLiteral = null)
    {
        IReadOnlyList<string> row = ReadManifestRow(document, heading, rowKey);
        if (documentedLiteral is null)
        {
            ShouldBeSubstantiveCell(row[1], rowKey, heading);
            return;
        }

        row[1].ShouldContain(
            documentedLiteral,
            Case.Sensitive,
            $"the '{rowKey}' row under '{heading}' in {DocRelativePath} must bind the deployed value '{documentedLiteral}'.");
    }

    private static void ShouldBeSubstantiveRow(IReadOnlyList<string> row, string heading)
    {
        foreach (string cell in row)
        {
            ShouldBeSubstantiveCell(cell, row[0], heading);
        }
    }

    /// <summary>The 2026-07-28 carve-out: helm empty-diff is Platform Operations work, not a Story 31.1
    /// checkpoint. Read every cell, and strip Markdown punctuation first, so a backtick-split
    /// <c>`done` gate</c> still counts as calling it a done gate.</summary>
    private static void HelmRowMustRecordTheCarveOut(IReadOnlyList<string> row, string location)
    {
        string text = StripMarkdownPunctuation(string.Join('\n', row));
        text.ShouldContain(
            "not a Story 31.1 checkpoint",
            Case.Sensitive,
            $"{location} must record the 2026-07-28 carve-out on the row (all cells).");
        text.ShouldNotContain(
            "done gate",
            Case.Insensitive,
            $"{location} must not call helm empty-diff a Story 31.1 done gate.");
        text.ShouldNotContain(
            "does not reach done until",
            Case.Insensitive,
            $"{location} must not restore the pre-carve-out 'does not reach done until' phrasing after markdown strip.");
    }

    /// <summary>ClusterIP and "no ingress" describe the four <c>hexalith-keys*</c> Services, not every
    /// Service in the namespace. <c>deployment-seal-transit</c> is a NodePort extra and must not be
    /// denied by an unqualified claim.</summary>
    private static void ClusterIpClaimMustStayScopedToHexalithKeysServices(string claim, string location)
    {
        claim.ShouldContain(
            "hexalith-keys*",
            Case.Sensitive,
            $"{location} must scope ClusterIP to hexalith-keys* Services.");
        string text = StripMarkdownPunctuation(NormalizeWhitespace(claim));
        text.ShouldNotContain(
            "every Service",
            Case.Insensitive,
            $"{location} must not claim every Service in the namespace is ClusterIP.");
        text.ShouldNotContain(
            "all Services",
            Case.Insensitive,
            $"{location} must not claim all Services in the namespace are ClusterIP.");
        if (text.Contains("no ingress", StringComparison.OrdinalIgnoreCase))
        {
            bool hasQualifier = text.Contains("on those Services", StringComparison.OrdinalIgnoreCase)
                || text.Contains("on those four", StringComparison.OrdinalIgnoreCase);
            hasQualifier.ShouldBeTrue(
                $"{location} must qualify 'no ingress' with 'on those Services' or 'on those four'.");
        }
    }

    /// <summary>Removes Markdown emphasis and fence punctuation so <c>`done` gate</c> and
    /// <c>**done** gate</c> collapse to the same readable phrase as <c>done gate</c>.</summary>
    private static string StripMarkdownPunctuation(string text)
        => Regex.Replace(text, @"[`*_~\[\]#]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(5));

    private static IReadOnlyList<string> ReadProfileRow(MarkdownContractDocument document, string key)
        => document.GetTableRows(ProfileHeading).Single(row => string.Equals(row[0], key, StringComparison.Ordinal));

    internal static IReadOnlyList<string> ReadManifestRow(MarkdownContractDocument document, string heading, string key)
        => document.GetTableRows(heading).Single(row => string.Equals(row[0], key, StringComparison.Ordinal));
}
