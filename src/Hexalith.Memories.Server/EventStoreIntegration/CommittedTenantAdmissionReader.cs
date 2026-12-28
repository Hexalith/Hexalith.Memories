// <copyright file="CommittedTenantAdmissionReader.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using System.Text.Json;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.States;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>Reads tenant status and workload membership from a native, verified EventStore prefix.</summary>
/// <param name="createSource">Factory creating the authoritative EventStore stream reader.</param>
/// <param name="clock">Clock proving observation freshness and enforcing the 60-second revocation bound.</param>
internal sealed class CommittedTenantAdmissionReader(
    Func<IAuthoritativeEventStreamReader> createSource,
    TimeProvider? clock)
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>Reads only the exact tenant's lifecycle stream. A missing, stale, or invalid prefix confers no authority.</summary>
    /// <param name="tenantId">The canonical tenant identifier.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <param name="revocationMaxAgeSeconds">The authoritative revocation freshness bound in seconds (must equal 60).</param>
    /// <param name="maxReadWindow">Optional tighter remaining freshness budget for this read.</param>
    /// <returns>The folded, freshness-stamped admission state, or <see langword="null"/> when unavailable or unprovable.</returns>
    internal async Task<CommittedTenantAdmissionState?> ReadAsync(
        string tenantId,
        CancellationToken cancellationToken,
        int revocationMaxAgeSeconds = OperatorIdentityArtifact.RequiredRevocationMaxAgeSeconds,
        TimeSpan? maxReadWindow = null)
    {
        if (!MemoriesTenantAggregate.IsCanonicalProvisioningTenant(tenantId)
            || revocationMaxAgeSeconds != AdmissionAuthorityFreshness.RequiredMaxAgeSeconds
            || !AdmissionAuthorityFreshness.TryGetUtcNow(clock, out DateTimeOffset readStartedUtc)
            || !AdmissionAuthorityFreshness.TryGetMonotonicTimestamp(clock, out long readStartedTimestamp))
        {
            return null;
        }

        TimeSpan readBound = AdmissionAuthorityFreshness.RequiredMaxAge;
        if (maxReadWindow is { } window)
        {
            if (window <= TimeSpan.Zero || window > readBound)
            {
                return null;
            }

            readBound = window;
        }

        var expected = new AggregateIdentity(tenantId, MemoriesDomain.Tenants, tenantId);
        if (!AdmissionAuthorityFreshness.TryCreateDeadline(readBound, clock, out CancellationTokenSource? readDeadline))
        {
            return null;
        }

        try
        {
            using (readDeadline!)
            using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, readDeadline.Token))
            {
                AuthoritativeStreamReadResult result = await createSource().ReadAsync(expected, linkedCts.Token).ConfigureAwait(false);
                if (!AdmissionAuthorityFreshness.TryGetUtcNow(clock, out DateTimeOffset readCompletedUtc)
                    || readCompletedUtc < readStartedUtc
                    || !AdmissionAuthorityFreshness.TryGetMonotonicElapsed(clock, readStartedTimestamp, out TimeSpan monotonicReadElapsed)
                    || monotonicReadElapsed < TimeSpan.Zero
                    || monotonicReadElapsed >= readBound)
                {
                    return null;
                }

                if (!result.IsAuthoritative
                    || result.Stream is not { NativeProof: { Erased: false, RetainedFloor: 1 } proof } stream
                    || stream.Identity != expected || proof.TenantId != tenantId || proof.Domain != expected.Domain
                    || proof.AggregateId != tenantId || proof.HeadSequence != stream.Head || stream.Head <= 0
                    || stream.Head != stream.Events.Count
                    || !AdmissionAuthorityFreshness.IsValidTimestamp(stream.ObservedAt)
                    || stream.ObservedAt > readCompletedUtc)
                {
                    return null;
                }

                DateTimeOffset effectiveObservedUtc = stream.ObservedAt < readStartedUtc
                    ? stream.ObservedAt
                    : readStartedUtc;
                if (!AdmissionAuthorityFreshness.TryComputeFreshUntil(
                        effectiveObservedUtc,
                        DateTimeOffset.MaxValue,
                        revocationMaxAgeSeconds,
                        out DateTimeOffset freshUntilUtc)
                    || readCompletedUtc >= freshUntilUtc)
                {
                    return null;
                }

                TimeSpan observedMonotonicWindow = freshUntilUtc - readStartedUtc;
                if (observedMonotonicWindow <= TimeSpan.Zero
                    || observedMonotonicWindow > AdmissionAuthorityFreshness.RequiredMaxAge
                    || monotonicReadElapsed >= observedMonotonicWindow)
                {
                    return null;
                }

                return Fold(
                    stream,
                    tenantId,
                    effectiveObservedUtc,
                    readStartedTimestamp,
                    observedMonotonicWindow,
                    revocationMaxAgeSeconds,
                    cancellationToken);
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private static CommittedTenantAdmissionState? Fold(
        AuthoritativeEventStream stream,
        string tenantId,
        DateTimeOffset effectiveObservedUtc,
        long readStartedTimestamp,
        TimeSpan observedMonotonicWindow,
        int revocationMaxAgeSeconds,
        CancellationToken cancellationToken)
    {
        var state = new MemoriesTenantAggregateState();
        IReadOnlyList<string>? registeredAppIds = null;
        DateTimeOffset lastCommittedChangeAtUtc = default;
        for (int index = 0; index < stream.Events.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StreamReadEvent item = stream.Events[index];
            if (item.SequenceNumber != index + 1L || item.SerializationFormat != "json"
                || item.PayloadVersion is not (null or 1)
                || !AdmissionAuthorityFreshness.IsValidTimestamp(item.Timestamp)
                || item.Timestamp - stream.ObservedAt > AdmissionAuthorityFreshness.MaxEventClockSkew)
            {
                return null;
            }

            if (item.Timestamp > lastCommittedChangeAtUtc)
            {
                lastCommittedChangeAtUtc = item.Timestamp;
            }

            const string tenantEventNamespace = "Hexalith.Memories.EventStore.Domain.Events.";
            string eventName = item.EventTypeName.StartsWith(tenantEventNamespace, StringComparison.Ordinal)
                ? item.EventTypeName[tenantEventNamespace.Length..]
                : item.EventTypeName;
            switch (eventName)
            {
                case nameof(TenantRegisteredEvent) when index == 0:
                    if (JsonSerializer.Deserialize<TenantRegisteredEvent>(item.Payload, _json) is not { } registration
                        || !IsValidRegistration(registration, tenantId))
                    {
                        return null;
                    }

                    state.Apply(registration);
                    registeredAppIds = registration.GrantAppIds;
                    break;

                case nameof(TenantLifecycleStatusUpdatedEvent) when index > 0:
                    if (JsonSerializer.Deserialize<TenantLifecycleStatusUpdatedEvent>(item.Payload, _json) is not { } status
                        || status.TenantId != tenantId || !IsValidStatusChange(state, status))
                    {
                        return null;
                    }

                    state.Apply(status);
                    break;

                case nameof(TenantGrantAmendedEvent) when index > 0:
                    if (JsonSerializer.Deserialize<TenantGrantAmendedEvent>(item.Payload, _json) is not { } amendment
                        || !TenantProvisioningGrant.Matches(
                            state.LatestGrantAmendment?.AppIds ?? registeredAppIds, amendment.Amendment?.PreviousAppIds))
                    {
                        return null;
                    }

                    state.Apply(amendment);
                    break;

                default:
                    return null;
            }
        }

        if (!AdmissionAuthorityFreshness.IsValidTimestamp(lastCommittedChangeAtUtc))
        {
            return null;
        }

        return new(state.Status, state.LatestGrantAmendment?.AppIds ?? registeredAppIds ?? [],
            state.ProvisioningAttemptId, state.InitiatingPrincipal,
            state.SchemaGeneration is > 0 && state.EmbeddingConfigurationEpoch is > 0
                ? new TenantProjectionPair(state.SchemaGeneration.Value, state.EmbeddingConfigurationEpoch.Value)
                : null,
            effectiveObservedUtc,
            lastCommittedChangeAtUtc,
            revocationMaxAgeSeconds,
            readStartedTimestamp,
            observedMonotonicWindow);
    }

    private static bool IsValidRegistration(TenantRegisteredEvent registration, string tenantId)
    {
        if ((registration.SchemaGeneration, registration.EmbeddingConfigurationEpoch) is not ((null, null) or (> 0, > 0))
            || registration.TenantId != tenantId || string.IsNullOrWhiteSpace(registration.DisplayName)
            || !AdmissionAuthorityFreshness.IsValidTimestamp(registration.RegisteredAt)
            || !TenantProvisioningGrant.IsCanonical(registration.GrantAppIds))
        {
            return false;
        }

        return registration is
            {
                GrantAppIds: null, InitiatingPrincipal: null, InitiatingIdentityFingerprint: null,
                OperatorArtifactRevision: null, ProvisioningAttemptId: null,
            }
            || (MemoriesTenantAggregate.IsIdentityFingerprint(registration.InitiatingIdentityFingerprint)
                && MemoriesTenantAggregate.HasProvisioningAuthority(registration.InitiatingPrincipal,
                    registration.OperatorArtifactRevision, registration.ProvisioningAttemptId));
    }

    private static bool IsValidStatusChange(MemoriesTenantAggregateState state, TenantLifecycleStatusUpdatedEvent change)
    {
        if (!AdmissionAuthorityFreshness.IsValidTimestamp(change.UpdatedAt))
        {
            return false;
        }

        if (change.DeletionEvidence is { } evidence
            && (change.Status != TenantStatus.Deleting || !MemoriesTenantAggregate.IsDeletionEvidenceValid(state.TenantId, evidence)
                || (state.DeletionEvidence is not null && evidence != state.DeletionEvidence)))
        {
            return false;
        }

        if (state.ProvisioningAttemptId is null)
        {
            // Legacy registrations predate owner-bound transitions.
            return change is
                {
                    AllowProvisioningRetry: null, NewProvisioningAttemptId: null,
                    NewDeletionWorkflowInstanceId: null, DeletionSchedulingRollback: null,
                }
                && Enum.IsDefined(change.Status) && change.Status != state.Status;
        }

        if (change.NewProvisioningAttemptId is { } retry)
        {
            return change.Status == TenantStatus.Provisioning
                && MemoriesTenantAggregate.IsFailedProvisioning(state.Status) && state.AllowProvisioningRetry
                && retry != state.ProvisioningAttemptId && !string.IsNullOrWhiteSpace(retry)
                && change.AllowProvisioningRetry == false
                && change.NewDeletionWorkflowInstanceId is null && change.DeletionSchedulingRollback is null;
        }

        if (change.NewDeletionWorkflowInstanceId is { } deletion)
        {
            return change.Status == TenantStatus.Deleting && state.Status != TenantStatus.Provisioning
                && deletion != state.DeletionWorkflowInstanceId && !string.IsNullOrWhiteSpace(deletion)
                && change.AllowProvisioningRetry is null && change.DeletionSchedulingRollback is null;
        }

        if (change.DeletionSchedulingRollback is { } rollback)
        {
            return state.Status == TenantStatus.Deleting && state.DeletionWorkflowInstanceId is not null
                && change.AllowProvisioningRetry == (rollback && state.AllowProvisioningRetry)
                && (rollback
                    ? state.DeletionClaimSourceStatus != TenantStatus.Deleting && state.StatusBeforeDeletion == change.Status
                    : change.Status == TenantStatus.Failed);
        }

        return state.Status == TenantStatus.Provisioning
            && change.Status is TenantStatus.Active or TenantStatus.Failed or TenantStatus.CompensationFailed
            && change.AllowProvisioningRetry == MemoriesTenantAggregate.IsFailedProvisioning(change.Status);
    }
}
