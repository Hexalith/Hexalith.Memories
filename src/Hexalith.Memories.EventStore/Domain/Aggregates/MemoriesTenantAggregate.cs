// <copyright file="MemoriesTenantAggregate.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Domain.Aggregates;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Events;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.EventStore.Domain.States;

/// <summary>Pure command handler for Memories tenant lifecycle semantics.</summary>
public static class MemoriesTenantAggregate
{
    /// <summary>Commits the first provisioning owner or replaces exactly the failed predecessor.</summary>
    public static MemoriesDomainResult Handle(RegisterTenantCommand command, MemoriesTenantAggregateState? state)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.TenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.DisplayName);
        if (!IsCanonicalProvisioningTenant(command.TenantId)
            || !IsIdentityFingerprint(command.InitiatingIdentityFingerprint)
            || !TenantProvisioningGrant.IsCanonical(command.GrantAppIds)
            || !HasProvisioningAuthority(command.InitiatingPrincipal, command.OperatorArtifactRevision, command.ProvisioningAttemptId))
        {
            return MemoriesDomainResult.NoOp();
        }

        string principal = command.InitiatingPrincipal!;
        long revision = command.OperatorArtifactRevision!.Value;
        string attempt = command.ProvisioningAttemptId!;
        if (state is null)
        {
            return command.ExpectedPreviousProvisioningAttemptId is null
                ? MemoriesDomainResult.Success([new TenantRegisteredEvent(command.TenantId, command.DisplayName, command.RegisteredAt)
                {
                    InitiatingPrincipal = principal,
                    InitiatingIdentityFingerprint = command.InitiatingIdentityFingerprint,
                    OperatorArtifactRevision = revision,
                    ProvisioningAttemptId = attempt,
                    GrantAppIds = command.GrantAppIds,
                    SchemaGeneration = ProjectionRevision.InitialSchemaGeneration,
                    EmbeddingConfigurationEpoch = ProjectionRevision.InitialEmbeddingConfigurationEpoch,
                }]) with
                {
                    ProvisioningReceipt = new(command.TenantId, principal, revision, attempt,
                        TenantStatus.Provisioning, command.DisplayName, command.RegisteredAt, AllowProvisioningRetry: false)
                    {
                        InitiatingIdentityFingerprint = command.InitiatingIdentityFingerprint,
                        GrantAppIds = command.GrantAppIds,
                    },
                }
                : MemoriesDomainResult.NoOp();
        }

        if (state.TenantId != command.TenantId
            || state.InitiatingPrincipal != principal
            || state.InitiatingIdentityFingerprint != command.InitiatingIdentityFingerprint
            || state.OperatorArtifactRevision != revision
            || state.GrantAppIdsFingerprint != TenantProvisioningGrant.Fingerprint(command.GrantAppIds)
            || string.IsNullOrWhiteSpace(state.ProvisioningAttemptId))
        {
            return MemoriesDomainResult.NoOp();
        }

        if (state.Status == TenantStatus.Provisioning && state.ProvisioningAttemptId == attempt)
        {
            return WithReceipt(MemoriesDomainResult.NoOp(), state, attempt, TenantStatus.Provisioning, command.GrantAppIds);
        }

        if (!IsFailedProvisioning(state.Status)
            || !state.AllowProvisioningRetry
            || state.ProvisioningAttemptId != command.ExpectedPreviousProvisioningAttemptId
            || state.ProvisioningAttemptId == attempt)
        {
            return MemoriesDomainResult.NoOp();
        }

        return WithReceipt(MemoriesDomainResult.Success([
            new TenantLifecycleStatusUpdatedEvent(command.TenantId, TenantStatus.Provisioning, command.RegisteredAt)
            {
                NewProvisioningAttemptId = attempt,
                AllowProvisioningRetry = false,
            },
        ]), state, attempt, TenantStatus.Provisioning, command.GrantAppIds, allowProvisioningRetry: false);
    }

    /// <summary>Serializes amendments against lifecycle status, revision and exact predecessor evidence.</summary>
    public static MemoriesDomainResult Handle(AmendTenantGrantCommand command, MemoriesTenantAggregateState? state)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (state?.Status != TenantStatus.Active || state.TenantId != command.TenantId || !command.IsValid())
        {
            return MemoriesDomainResult.NoOp();
        }

        if (state.LatestGrantAmendment is { } latest && latest.Confirms(command))
        {
            return MemoriesDomainResult.NoOp() with { GrantReceipt = latest };
        }

        if (!state.CanAmend(command))
        {
            return MemoriesDomainResult.NoOp();
        }

        var receipt = new TenantGrantAmendedEvent(command, state.GrantRevision + 1, command.ResultingAppIds());
        return MemoriesDomainResult.Success([receipt]) with { GrantReceipt = receipt };
    }

    /// <summary>Changes provisioning status only for the current attempt, with exact terminal replay.</summary>
    public static MemoriesDomainResult Handle(UpdateTenantLifecycleStatusCommand command, MemoriesTenantAggregateState? state)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.TenantId);
        if (state?.TenantId != command.TenantId)
        {
            return MemoriesDomainResult.NoOp();
        }

        if (command.Status == TenantStatus.Deleting)
        {
            if (command.DeletionEvidence is not { } evidence || !IsDeletionEvidenceValid(command.TenantId, evidence)
                || (state.DeletionEvidence is { } original && !SameDeletionOperator(original, evidence))
                || (state.DeletionEvidence is null && (state.DeletionWorkflowInstanceId is not null || state.Status == TenantStatus.Deleting)))
            {
                return MemoriesDomainResult.NoOp();
            }
        }
        else if (command.DeletionEvidence is not null && command.DeletionEvidence != state.DeletionEvidence)
        {
            return MemoriesDomainResult.NoOp();
        }

        if (state.ProvisioningAttemptId is null)
        {
            // Preserve legacy lifecycle updates for streams with historical registration evidence.
            return command.ProvisioningAttemptId is null
                && command.InitiatingPrincipal is null
                && command.ExpectedDeletionSourceStatus is null
                && command.Status != TenantStatus.Provisioning
                && state.Status != TenantStatus.Provisioning
                && state.Status != command.Status
                ? ChangeStatus(command with { DeletionEvidence = state.DeletionEvidence ?? command.DeletionEvidence })
                : MemoriesDomainResult.NoOp();
        }

        if (state.ProvisioningAttemptId != command.ProvisioningAttemptId
            || state.OperatorArtifactRevision != command.OperatorArtifactRevision
            || state.InitiatingIdentityFingerprint != command.InitiatingIdentityFingerprint
            || !TenantProvisioningGrant.IsCanonical(command.GrantAppIds)
            || state.GrantAppIdsFingerprint != TenantProvisioningGrant.Fingerprint(command.GrantAppIds))
        {
            return MemoriesDomainResult.NoOp();
        }

        if (command.ExpectedDeletionSourceStatus is { } deletionSourceStatus)
        {
            return HandleDeletionStatus(command, state, deletionSourceStatus);
        }

        bool allowProvisioningRetry = IsFailedProvisioning(command.Status);
        if (command.InitiatingPrincipal != state.InitiatingPrincipal
            || (command.Status != TenantStatus.Active && !allowProvisioningRetry)
            || (state.Status != TenantStatus.Provisioning && state.Status != command.Status)
            || (state.Status == command.Status && allowProvisioningRetry != state.AllowProvisioningRetry))
        {
            return MemoriesDomainResult.NoOp();
        }

        MemoriesDomainResult result = state.Status == command.Status
            ? MemoriesDomainResult.NoOp()
            : ChangeStatus(command, allowProvisioningRetry);
        return WithReceipt(result, state, state.ProvisioningAttemptId, command.Status, command.GrantAppIds, allowProvisioningRetry);
    }

    /// <summary>Checks the shape and independent tenant binding of the deletion decision.</summary>
    public static bool IsDeletionEvidenceValid(string tenantId, TenantDeletionEvidence evidence)
        => evidence.BoundTenantId == tenantId
            && IsIdentityFingerprint(evidence.IdentityFingerprint)
            && IsOperator(evidence.InitiatingPrincipal, evidence.OperatorArtifactRevision);

    /// <summary>Matches the exact human identity across authorized artifact revisions.</summary>
    public static bool SameDeletionOperator(TenantDeletionEvidence original, TenantDeletionEvidence candidate)
        => original.BoundTenantId == candidate.BoundTenantId
            && original.InitiatingPrincipal == candidate.InitiatingPrincipal
            && original.IdentityFingerprint == candidate.IdentityFingerprint;

    /// <summary>Checks that the tenant is canonical for EventStore and has its own provisioning registry key.</summary>
    public static bool IsCanonicalProvisioningTenant(string? tenantId)
        // The tenant row for "index" would share the key of the registry's tenant index.
        => tenantId != "index"
            && TenantCanonicalizer.TryCanonicalize(tenantId, out string canonical)
            && canonical == tenantId;

    /// <summary>Checks the encoding of an exact issuer/subject fingerprint.</summary>
    public static bool IsIdentityFingerprint(string? fingerprint)
        => fingerprint is { Length: 64 }
            && fingerprint.All(static character => character is >= '0' and <= '9' or >= 'A' and <= 'F');

    /// <summary>Determines whether a new provisioning decision supplies its required authority.</summary>
    public static bool HasProvisioningAuthority(string? principal, long? revision, string? attemptId)
        => IsOperator(principal, revision) && !string.IsNullOrWhiteSpace(attemptId);

    private static bool IsOperator(string? principal, long? revision)
        => revision is >= 1
            && principal is { Length: > 7 and <= 256 }
            && principal.StartsWith("system:", StringComparison.Ordinal)
            && !principal.Contains('*', StringComparison.Ordinal)
            && !principal.Any(static character => char.IsWhiteSpace(character) || char.IsControl(character));

    /// <summary>Determines whether a tenant can be considered for an authorized retry.</summary>
    public static bool IsFailedProvisioning(TenantStatus status)
        => status is TenantStatus.Failed or TenantStatus.CompensationFailed;

    private static MemoriesDomainResult HandleDeletionStatus(
        UpdateTenantLifecycleStatusCommand command, MemoriesTenantAggregateState state, TenantStatus sourceStatus)
    {
        if (command.InitiatingPrincipal is not null || command.DeletionWorkflowInstanceId is not { Length: > 0 } owner
            || string.IsNullOrWhiteSpace(owner))
        {
            return MemoriesDomainResult.NoOp();
        }

        if (command.Status == TenantStatus.Deleting)
        {
            if (sourceStatus == TenantStatus.Provisioning || command.IsDeletionSchedulingRollback)
            {
                return MemoriesDomainResult.NoOp();
            }

            return ClaimDeletion(command, state, sourceStatus, owner);
        }

        if (sourceStatus != TenantStatus.Deleting
            || state.DeletionWorkflowInstanceId != owner
            || command.ExpectedDeletionWorkflowInstanceId != owner)
        {
            return MemoriesDomainResult.NoOp();
        }

        bool rollback = command.IsDeletionSchedulingRollback;
        bool terminalStatusAllowed = rollback
            ? state.DeletionClaimSourceStatus != TenantStatus.Deleting && state.StatusBeforeDeletion == command.Status
            : command.Status == TenantStatus.Failed;
        if (!terminalStatusAllowed || command.Status == TenantStatus.Provisioning)
        {
            return MemoriesDomainResult.NoOp();
        }

        if (state.Status == command.Status && state.DeletionSchedulingRollback == rollback)
        {
            return WithReceipt(MemoriesDomainResult.NoOp(), state, state.ProvisioningAttemptId!, command.Status, command.GrantAppIds);
        }

        if (state.Status != TenantStatus.Deleting)
        {
            return MemoriesDomainResult.NoOp();
        }

        bool allowProvisioningRetry = rollback && state.AllowProvisioningRetry;
        return WithReceipt(
            MemoriesDomainResult.Success([
                new TenantLifecycleStatusUpdatedEvent(command.TenantId, command.Status, command.UpdatedAt)
                {
                    AllowProvisioningRetry = allowProvisioningRetry,
                    DeletionSchedulingRollback = rollback,
                },
            ]),
            state, state.ProvisioningAttemptId!, command.Status, command.GrantAppIds, allowProvisioningRetry);
    }

    private static MemoriesDomainResult ClaimDeletion(
        UpdateTenantLifecycleStatusCommand command, MemoriesTenantAggregateState state, TenantStatus sourceStatus, string owner)
    {
        if (state.Status == TenantStatus.Deleting && state.DeletionWorkflowInstanceId is { } committedOwner)
        {
            bool exactReplay = state.DeletionClaimSourceStatus == sourceStatus
                && state.PreviousDeletionWorkflowInstanceId == command.ExpectedDeletionWorkflowInstanceId;
            bool confirmsCurrentOwner = committedOwner == owner
                && sourceStatus == TenantStatus.Deleting
                && command.ExpectedDeletionWorkflowInstanceId == owner;
            if (exactReplay || confirmsCurrentOwner)
            {
                return WithReceipt(MemoriesDomainResult.NoOp(), state, state.ProvisioningAttemptId!, TenantStatus.Deleting, command.GrantAppIds);
            }
        }

        if (state.DeletionWorkflowInstanceId == owner
            || state.Status != sourceStatus
            || state.DeletionWorkflowInstanceId != command.ExpectedDeletionWorkflowInstanceId)
        {
            return MemoriesDomainResult.NoOp();
        }

        return WithReceipt(
            MemoriesDomainResult.Success([
                new TenantLifecycleStatusUpdatedEvent(command.TenantId, TenantStatus.Deleting, command.UpdatedAt)
                {
                    NewDeletionWorkflowInstanceId = owner,
                    DeletionEvidence = state.DeletionEvidence ?? command.DeletionEvidence,
                },
            ]),
            state, state.ProvisioningAttemptId!, TenantStatus.Deleting, command.GrantAppIds,
            deletionOwner: owner, deletionEvidence: state.DeletionEvidence ?? command.DeletionEvidence);
    }

    private static MemoriesDomainResult ChangeStatus(UpdateTenantLifecycleStatusCommand command, bool? allowProvisioningRetry = null)
        => MemoriesDomainResult.Success([
            new TenantLifecycleStatusUpdatedEvent(command.TenantId, command.Status, command.UpdatedAt)
            {
                AllowProvisioningRetry = allowProvisioningRetry,
                DeletionEvidence = command.Status == TenantStatus.Deleting ? command.DeletionEvidence : null,
            },
        ]);

    private static MemoriesDomainResult WithReceipt(
        MemoriesDomainResult result, MemoriesTenantAggregateState state, string attemptId,
        TenantStatus status, IReadOnlyList<string>? verifiedGrantAppIds,
        bool? allowProvisioningRetry = null, string? deletionOwner = null, TenantDeletionEvidence? deletionEvidence = null)
        => result with
        {
            ProvisioningReceipt = new(state.TenantId, state.InitiatingPrincipal!, state.OperatorArtifactRevision!.Value,
                attemptId, status, state.DisplayName, state.RegisteredAt,
                allowProvisioningRetry ?? state.AllowProvisioningRetry)
            {
                InitiatingIdentityFingerprint = state.InitiatingIdentityFingerprint,
                DeletionWorkflowInstanceId = deletionOwner ?? state.DeletionWorkflowInstanceId,
                DeletionEvidence = deletionEvidence ?? state.DeletionEvidence,
                GrantAppIds = verifiedGrantAppIds,
            },
        };
}
