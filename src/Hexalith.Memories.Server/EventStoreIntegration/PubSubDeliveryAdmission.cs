// <copyright file="PubSubDeliveryAdmission.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.ServiceDefaults.Security;

/// <summary>Associates a positively authenticated callback with the startup-validated channel and shared workload gate.</summary>
internal sealed class PubSubDeliveryAdmission(
    PubSubTransportBinding binding,
    IHttpContextAccessor contextAccessor,
    IOperatorIdentityArtifactLookup artifacts,
    TrustedInternalAdmission workloads) : IPubSubDeliveryAdmission
{
    /// <inheritdoc />
    public async Task<PubSubDeliveryAdmissionResult> AdmitAsync(string? declaredTenantId, CancellationToken cancellationToken)
    {
        if (binding.Channel is not { } channel || binding.Callback is null
            || contextAccessor.HttpContext is not { } context
            || context.GetEndpoint() != binding.Callback
            || !context.Request.Path.Equals("/events/ingest", StringComparison.Ordinal)
            || !DaprApplicationTokenMiddleware.IsVerified(context))
        {
            return new(null, false, "channel-unavailable");
        }

        OperatorArtifactLookupResult<PubSubCandidateRouteResolution> result = await artifacts.ResolvePubSubCandidateRouteAsync(
            channel.SubscribingComponent, channel.Topic, channel.AuthenticatedPublisher, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded || result.Value is not { } route || route.Channel != channel)
        {
            return result.DiagnosticCode is OperatorArtifactDiagnosticCode.ArtifactUnavailable
                or OperatorArtifactDiagnosticCode.ArtifactStale
                ? new(null, true, "channel-proof-unavailable")
                : new(null, false, "channel-route-denied");
        }

        if (declaredTenantId is not null && !string.Equals(declaredTenantId, route.CandidateTenantId, StringComparison.Ordinal))
        {
            return new(null, false, "tenant-declaration-mismatch");
        }

        TrustedInternalPrincipal? admitted = await workloads.AuthorizeAsync(
            channel.AuthenticatedPublisher, route.CandidateTenantId, delegatedSubject: null, provisioning: null,
            cancellationToken, requiredArtifactRevision: route.ArtifactRevision).ConfigureAwait(false);
        return admitted is null
            ? new(null, true, "workload-admission-refused")
            : new(admitted.TenantId, false, null);
    }
}
