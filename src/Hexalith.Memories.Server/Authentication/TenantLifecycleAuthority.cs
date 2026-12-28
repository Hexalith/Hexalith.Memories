// <copyright file="TenantLifecycleAuthority.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;

/// <summary>Holds the operator decision for exactly one matched lifecycle request.</summary>
internal sealed class TenantLifecycleAuthority(
    string tenantId, HumanOperatorResolution principal, TimeProvider clock, DateTimeOffset admittedUtc)
{
    private DateTimeOffset _watermark = admittedUtc;

    /// <summary>Gets the tenant resolved from the matched route.</summary>
    internal string TenantId => tenantId;

    /// <summary>Checks that the captured resolution permits this operation.</summary>
    internal bool Allows(OperatorLifecycleOperation operation) => principal.AllowsLifecycleOperation(operation);

    /// <summary>Creates the durable binding without persisting bearer credentials or raw claims.</summary>
    internal TenantDeletionEvidence DeletionEvidence { get; } = new(
        tenantId, principal.CanonicalPrincipal, ProvisioningInitiationEvidence.FingerprintIdentity(principal.Identity),
        principal.ArtifactRevision);

    /// <summary>Requires a matching owner on every retry, including failed deletions.</summary>
    internal bool CanClaim(TenantRegistryEntry entry)
        => Allows(OperatorLifecycleOperation.TenantDeletion)
            && entry.Tenant.Id == TenantId
            && (entry.DeletionEvidence is { } original
                ? MemoriesTenantAggregate.IsDeletionEvidenceValid(TenantId, original)
                    && MemoriesTenantAggregate.SameDeletionOperator(original, DeletionEvidence)
                : entry.Tenant.Status != TenantStatus.Deleting && entry.DeletionWorkflowInstanceId is null)
            && (entry.Tenant.Status != TenantStatus.Deleting
                || (entry.WorkflowInstanceId is { } owner
                    && TenantRegistryService.IsDeletionWorkflowForTenant(TenantId, owner)
                    && (entry.ProvisioningAttemptId is null || entry.DeletionWorkflowInstanceId == owner)));

    /// <summary>Checks the clock again after each asynchronous admission step.</summary>
    internal bool IsFresh() => IsFresh(out _);

    /// <summary>Bounds synchronous verification by the remaining artifact lifetime.</summary>
    internal CancellationTokenSource? CreateVerificationDeadline()
        => Allows(OperatorLifecycleOperation.TenantVerification)
            && IsFresh(out TimeSpan remaining)
            && AdmissionAuthorityFreshness.TryCreateDeadline(remaining, clock, out var deadline)
                ? deadline
                : null;

    private bool IsFresh(out TimeSpan remaining)
    {
        if (!AdmissionAuthorityFreshness.IsFresh(principal, clock, out DateTimeOffset now, out remaining) || now < _watermark)
        {
            return false;
        }

        _watermark = now;
        return true;
    }
}
