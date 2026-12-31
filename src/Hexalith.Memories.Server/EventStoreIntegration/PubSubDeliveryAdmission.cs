// <copyright file="PubSubDeliveryAdmission.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.ServiceDefaults.Security;

/// <summary>Associates a positively authenticated callback with the startup-validated channel and shared workload gate.</summary>
internal sealed class PubSubDeliveryAdmission(
    PubSubTransportBinding binding,
    IHttpContextAccessor contextAccessor,
    IOperatorIdentityArtifactLookup artifacts,
    TrustedInternalAdmission workloads,
    TimeProvider? clock) : IPubSubDeliveryAdmission
{
    private static readonly object _publisher = new();

    /// <summary>Returns the admitted publisher only while the original channel proof remains fresh.</summary>
    internal static WorkflowBinding? GetWorkflowBinding(HttpContext context)
        => context.Items.TryGetValue(_publisher, out object? current)
            && current is (WorkflowBinding binding, PubSubAdmissionFreshnessGuard guard) && guard.IsStillFresh()
                ? binding : null;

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

        if (!AdmissionAuthorityFreshness.TryGetUtcNow(clock, out DateTimeOffset checkStartedUtc))
        {
            return new(null, true, "channel-proof-unavailable");
        }

        OperatorArtifactLookupResult<PubSubCandidateRouteResolution> result = await artifacts.ResolvePubSubCandidateRouteAsync(
            channel.SubscribingComponent, channel.Topic, channel.AuthenticatedPublisher, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded || result.Value is not { } route || route.Channel != channel)
        {
            return result.DiagnosticCode is OperatorArtifactDiagnosticCode.ArtifactUnavailable
                or OperatorArtifactDiagnosticCode.ArtifactStale
                or OperatorArtifactDiagnosticCode.ArtifactExpired
                or OperatorArtifactDiagnosticCode.ArtifactNotYetValid
                or OperatorArtifactDiagnosticCode.InvalidRevocationBound
                or OperatorArtifactDiagnosticCode.InvalidArtifact
                or OperatorArtifactDiagnosticCode.ArtifactMalformed
                or OperatorArtifactDiagnosticCode.UnsupportedSchemaVersion
                or OperatorArtifactDiagnosticCode.MissingReviewRecord
                ? new(null, true, "channel-proof-unavailable")
                : new(null, false, "channel-route-denied");
        }

        if (!AdmissionAuthorityFreshness.IsFresh(route, clock, out DateTimeOffset afterRouteUtc, out TimeSpan remainingRouteWindow)
            || afterRouteUtc < checkStartedUtc)
        {
            return new(null, true, "channel-proof-unavailable");
        }

        if (declaredTenantId is not null && !string.Equals(declaredTenantId, route.CandidateTenantId, StringComparison.Ordinal))
        {
            return new(null, false, "tenant-declaration-mismatch");
        }

        if (!AdmissionAuthorityFreshness.TryCreateDeadline(remainingRouteWindow, clock, out CancellationTokenSource? routeDeadline))
        {
            return new(null, true, "channel-proof-unavailable");
        }

        TrustedInternalPrincipal? admitted;
        using (routeDeadline!)
        using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, routeDeadline.Token))
        {
            try
            {
                admitted = await workloads.AuthorizeAsync(
                    channel.AuthenticatedPublisher, route.CandidateTenantId, delegatedSubject: null, provisioning: null,
                    linkedCts.Token, requiredArtifactRevision: route.ArtifactRevision).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new(null, true, "channel-proof-unavailable");
            }
        }

        if (admitted is null)
        {
            return new(null, true, "workload-admission-refused");
        }

        if (!AdmissionAuthorityFreshness.IsFresh(route, clock, out DateTimeOffset finalRouteUtc, out _)
            || finalRouteUtc < afterRouteUtc
            || !AdmissionAuthorityFreshness.IsFresh(admitted, clock, out DateTimeOffset finalAdmittedUtc)
            || finalAdmittedUtc < finalRouteUtc)
        {
            return new(null, true, "channel-proof-unavailable");
        }

        var freshness = new PubSubAdmissionFreshnessGuard(route, admitted, clock!, finalAdmittedUtc);
        context.Items[_publisher] = (new WorkflowBinding(admitted.TenantId, admitted.CanonicalPrincipal, channel.AuthenticatedPublisher), freshness);
        return new PubSubDeliveryAdmissionResult(admitted.TenantId, false, null)
        {
            Freshness = freshness,
        };
    }
}
