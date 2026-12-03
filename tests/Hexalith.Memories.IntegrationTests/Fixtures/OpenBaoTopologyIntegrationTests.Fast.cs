// <copyright file="OpenBaoTopologyIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using System.Net;

using Hexalith.Memories.Contracts.V1;

using Shouldly;

using Xunit;

/// <summary>Contains the fast integration cases for OpenBaoTopologyIntegrationTests.</summary>
public sealed partial class OpenBaoTopologyIntegrationTests
{
    [Fact]
    public async Task DaprSecretReads_RuntimeAndAccessTelemetryCanariesMatchExpectedFingerprints()
    {
        HttpStatusCode runtimeStatus = await fixture.GetDaprSecretStatusAsync(
            "secretstore",
            AspireIngestionPipelineFixture.OpenBaoRuntimeCanarySecretName).ConfigureAwait(true);
        HttpStatusCode accessStatus = await fixture.GetDaprSecretStatusAsync(
            "access-telemetry-secrets",
            "access-telemetry-marker-key").ConfigureAwait(true);
        output.WriteLine($"Dapr secret statuses: runtime={(int)runtimeStatus}; access={(int)accessStatus}.");
        runtimeStatus.ShouldBe(HttpStatusCode.OK);
        accessStatus.ShouldBe(HttpStatusCode.OK);
        (await fixture.CanReadOpenBaoRuntimeCanaryAsync().ConfigureAwait(true)).ShouldBeTrue();
        (await fixture.CanReadOpenBaoAccessMarkerAsync().ConfigureAwait(true)).ShouldBeTrue();
        (await fixture.IsOpenBaoInitializedAndUnsealedAsync().ConfigureAwait(true)).ShouldBeTrue();
    }

    [Fact]
    public async Task ProviderBoundary_DaprScopesKeyScopesPoliciesPrefixesAndBulkOperationsFailClosed()
    {
        (await fixture.AreOpenBaoCrossPrefixIdentitiesDeniedAsync().ConfigureAwait(true)).ShouldBeTrue(
            "Both OpenBao identities must be denied before resolving a secret from the opposite shared application prefix.");

        HttpStatusCode runtimeTraversal = await fixture.GetDaprSecretStatusAsync(
            "secretstore",
            "../access-telemetry/access-telemetry-marker-key").ConfigureAwait(true);
        HttpStatusCode accessTraversal = await fixture.GetDaprSecretStatusAsync(
            "access-telemetry-secrets",
            $"../runtime/{AspireIngestionPipelineFixture.OpenBaoRuntimeCanarySecretName}").ConfigureAwait(true);
        IsSuccess(runtimeTraversal).ShouldBeFalse(
            "The Server runtime component must not cross into the access-telemetry prefix.");
        IsSuccess(accessTraversal).ShouldBeFalse(
            "The Server access component must not cross into the runtime prefix.");

        HttpStatusCode runtimeBulk = await fixture.GetDaprBulkSecretStatusAsync("secretstore").ConfigureAwait(true);
        HttpStatusCode accessBulk = await fixture.GetDaprBulkSecretStatusAsync("access-telemetry-secrets").ConfigureAwait(true);
        IsSuccess(runtimeBulk).ShouldBeFalse("The runtime policy deliberately grants no list capability.");
        IsSuccess(accessBulk).ShouldBeFalse("The access policy deliberately grants no list capability.");
    }

    [Fact]
    public async Task DaprSidecarMatrix_EnforcesExactComponentAndKeyAllowDenyBoundaries()
    {
        await fixture.WaitForOpenBaoSidecarMatrixReadinessAsync(TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        const string runtimeStore = "secretstore";
        const string accessStore = "access-telemetry-secrets";
        const string markerKey = "access-telemetry-marker-key";
        const string clockKey = "access-telemetry-clock-key";

        (await fixture.DaprSecretMatchesAsync(
            "memories-dapr-cli",
            runtimeStore,
            AspireIngestionPipelineFixture.OpenBaoRuntimeCanarySecretName,
            AspireIngestionPipelineFixture.OpenBaoRuntimeCanarySecretName,
            fixture.RuntimeCanaryFingerprint).ConfigureAwait(true)).ShouldBeTrue();
        (await fixture.DaprSecretMatchesAsync(
            "memories-dapr-cli",
            accessStore,
            markerKey,
            markerKey,
            fixture.AccessTelemetryMarkerFingerprint).ConfigureAwait(true)).ShouldBeTrue();
        (await fixture.GetDaprSecretStatusAsync(
            "memories-dapr-cli",
            accessStore,
            clockKey).ConfigureAwait(true)).ShouldBe(HttpStatusCode.Forbidden);

        (await fixture.DaprSecretMatchesAsync(
            "memories-access-telemetry-dapr-cli",
            accessStore,
            markerKey,
            markerKey,
            fixture.AccessTelemetryMarkerFingerprint).ConfigureAwait(true)).ShouldBeTrue();
        (await fixture.GetDaprSecretStatusAsync(
            "memories-access-telemetry-dapr-cli",
            accessStore,
            clockKey).ConfigureAwait(true)).ShouldBe(HttpStatusCode.Forbidden);
        (await fixture.GetDaprSecretStatusAsync(
            "memories-access-telemetry-dapr-cli",
            runtimeStore,
            AspireIngestionPipelineFixture.OpenBaoRuntimeCanarySecretName).ConfigureAwait(true))
            .ShouldBe(HttpStatusCode.Unauthorized);

        (await fixture.DaprSecretMatchesAsync(
            "memories-access-telemetry-clock-dapr-cli",
            accessStore,
            clockKey,
            "signing-key-pkcs8",
            fixture.AccessTelemetryClockFingerprint).ConfigureAwait(true)).ShouldBeTrue();
        (await fixture.GetDaprSecretStatusAsync(
            "memories-access-telemetry-clock-dapr-cli",
            accessStore,
            markerKey).ConfigureAwait(true)).ShouldBe(HttpStatusCode.Forbidden);
        (await fixture.GetDaprSecretStatusAsync(
            "memories-access-telemetry-clock-dapr-cli",
            runtimeStore,
            AspireIngestionPipelineFixture.OpenBaoRuntimeCanarySecretName).ConfigureAwait(true))
            .ShouldBe(HttpStatusCode.Unauthorized);

        (await fixture.GetDaprSecretStatusAsync(
            "memories-mcp-dapr-cli",
            runtimeStore,
            AspireIngestionPipelineFixture.OpenBaoRuntimeCanarySecretName).ConfigureAwait(true))
            .ShouldBe(HttpStatusCode.InternalServerError);
        (await fixture.GetDaprSecretStatusAsync(
            "memories-mcp-dapr-cli",
            accessStore,
            markerKey).ConfigureAwait(true)).ShouldBe(HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task InPlaceOpenBaoRestart_RotatesGenerationAndRecoversDependentSidecars()
    {
        const string actorStateTenantId = "tenant-openbao-fusion-readback";
        FusionWeights weightsBeforeRestart = new()
        {
            SyntacticWeight = 0.125,
            SemanticWeight = 0.25,
            GraphWeight = 0.5,
            NlWeight = 0.75,
        };
        await fixture.CreateTenantConfigurationActorProxy(actorStateTenantId)
            .SetFusionWeightsAsync(weightsBeforeRestart).ConfigureAwait(true);
        Uri daprEndpointBeforeRestart = fixture.DaprSidecarHttpEndpoint;
        int daprClientGenerationBeforeRestart = fixture.PrimaryDaprClientGeneration;

        await using AspireContainerRemovalTrace trace = await fixture.ObserveContainerRemovalsAsync().ConfigureAwait(true);
        try
        {
            int restartLogStart = fixture.LogEntryCount;
            (await fixture.RestartOpenBaoGenerationInPlaceAsync().ConfigureAwait(true)).ShouldBeTrue();
            (await fixture.IsOpenBaoInitializedAndUnsealedAsync().ConfigureAwait(true)).ShouldBeTrue();
            fixture.DaprSidecarHttpEndpoint.ShouldBe(daprEndpointBeforeRestart,
                "the in-place restart must exercise a new primary Dapr process on its previously allocated port.");
            fixture.PrimaryDaprClientGeneration.ShouldBeGreaterThan(
                daprClientGenerationBeforeRestart,
                "the in-place restart must rebind primary Dapr clients before proving actor recovery, including when Aspire reuses the sidecar port.");
            (Uri endpoint, int listenerIndex) = AspireIngestionPipelineFixture.FindDaprSidecarHttpListener(
                "memories-dapr-cli",
                fixture.GetLogEntriesSince(restartLogStart))
                ?? throw new InvalidOperationException("No fresh primary Dapr HTTP listener was captured during restart.");
            fixture.DaprSidecarHttpEndpoint.ShouldBe(endpoint);
            fixture.PrimaryDaprBoundRestartListenerLogIndex.ShouldBe(restartLogStart + listenerIndex);
            (await fixture.DaprSecretMatchesAsync(
                "memories-access-telemetry-clock-dapr-cli",
                "access-telemetry-secrets",
                "access-telemetry-clock-key",
                "signing-key-pkcs8",
                fixture.AccessTelemetryClockFingerprint).ConfigureAwait(true)).ShouldBeTrue();
            (await fixture.DaprSecretMatchesAsync(
                "memories-access-telemetry-dapr-cli",
                "access-telemetry-secrets",
                "access-telemetry-marker-key",
                "access-telemetry-marker-key",
                fixture.AccessTelemetryMarkerFingerprint).ConfigureAwait(true)).ShouldBeTrue();
            var actorConfig = await fixture
                .CreateTenantConfigurationActorProxy(AspireIngestionPipelineFixture.OpenBaoRecoveryTenantId)
                .GetEmbeddingConfigAsync()
                .ConfigureAwait(true);
            actorConfig.ShouldNotBeNull(
                $"Recovery tenant '{AspireIngestionPipelineFixture.OpenBaoRecoveryTenantId}' must have an embedding configuration after restart.");
            actorConfig.Dimensions.ShouldBeGreaterThan(0);
            FusionWeights recoveredWeights = await fixture.CreateTenantConfigurationActorProxy(actorStateTenantId)
                .GetFusionWeightsAsync().ConfigureAwait(true);
            recoveredWeights.ShouldBe(weightsBeforeRestart);
            output.WriteLine(
                "In-place OpenBao restart installed a rotated generation and recovered all dependent sidecars and actor clients.");
        }
        catch
        {
            try
            {
                output.WriteLine(await trace.DescribeAsync().ConfigureAwait(true));
            }
            catch (InvalidOperationException)
            {
                // Preserve the recovery failure if the runner has already closed its output.
            }

            throw;
        }
    }

    [Fact]
    public async Task DiagnosticsModelGeneratedFilesAndLogs_ContainNoSensitiveMaterial()
    {
        (await fixture.HasOpenBaoSensitiveDisclosureAsync().ConfigureAwait(true)).ShouldBeFalse(
            "Seed canaries, scoped tokens, bootstrap tokens, and unseal keys must be absent from model, diagnostics, " +
            $"generated YAML/HCL, and logs. Surface: {fixture.OpenBaoSensitiveDisclosureSurface ?? "none"}.");
    }
}
