// <copyright file="WorkflowAuthority.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

/// <summary>Checks live authority outside the deterministic orchestrator and returns only its remaining lifetime.</summary>
internal sealed class WorkflowAuthority(
    IDataProtectionProvider protection, CommittedTenantAdmissionReader tenants, TrustedInternalAdmission workloads,
    IOperatorIdentityArtifactReader artifacts, TimeProvider clock,
    Func<string, CommittedTenantAdmissionState?>? developmentCommits = null,
    IOptions<RouteCatalogHostOptions>? catalog = null)
{
    /// <summary>Validates an exact workflow execution before replay or activity dispatch.</summary>
    internal async Task<TimeSpan> RequireAsync(string name, string instanceId, object? owner, CancellationToken token, bool renew = false)
    {
        WorkflowBinding binding = WorkflowBinding.Open(protection, name, instanceId, owner);
        string tenant = binding.TenantId;
        if (owner is AnnotationProjectionInput parent
            && WorkflowBinding.Open(protection, nameof(IngestionWorkflow), parent.AnnotationMemoryUnitId, tenant, parent.ChildAuthority) != binding)
        {
            throw WorkflowBinding.Denied();
        }

        if (string.IsNullOrWhiteSpace(instanceId) || !MemoriesTenantAggregate.IsCanonicalProvisioningTenant(tenant)
            || !AdmissionAuthorityFreshness.TryGetUtcNow(clock, out var start))
        {
            throw WorkflowBinding.Denied();
        }

        // A normal lookup may serve the same cached snapshot until its last millisecond.
        // On renewal fetch fresh evidence while the previous proof still covers the work.
        if (renew && (binding.AppId is not null || binding.Operator is not null))
        {
            artifacts.InvalidateCache();
        }

        // Development binds the host's route catalog after ApplicationStarted. Dapr can
        // resume work earlier. Wait only for that initial binding, never for a new grant.
        if (!renew && binding.Operator is null && developmentCommits is null
            && catalog?.Value is { DevelopmentFixture: true, Identity: null } routes)
        {
            long started = clock.GetTimestamp();
            while (routes.Identity is null)
            {
                if (clock.GetElapsedTime(started) >= TimeSpan.FromSeconds(5))
                {
                    throw WorkflowBinding.Denied();
                }

                await Task.Delay(TimeSpan.FromMilliseconds(50), clock, token).ConfigureAwait(false);
            }
        }

        DateTimeOffset now;
        TimeSpan remaining;
        if (binding.Operator is { } identity)
        {
            OperatorLifecycleOperation operation = owner switch
            {
                TenantProvisioningWorkflowInput { InitiationEvidence: { } e } p
                    when p.WorkflowInstanceId == instanceId && TenantProvisioningGrantInput.IsBoundToInstance(tenant, instanceId)
                        && e.IsBoundTo(tenant) && e.Identity == identity && e.InitiatingPrincipal == binding.Principal
                        && e.OperatorArtifactRevision == binding.Revision => OperatorLifecycleOperation.TenantProvisioning,
                TenantDeletionInput { InitiationEvidence: { } e } d
                    when d.WorkflowInstanceId == instanceId && TenantRegistryService.IsDeletionWorkflowForTenant(tenant, instanceId)
                        && MemoriesTenantAggregate.IsDeletionEvidenceValid(tenant, e)
                        && e.IdentityFingerprint == ProvisioningInitiationEvidence.FingerprintIdentity(identity)
                        && e.InitiatingPrincipal == binding.Principal && e.OperatorArtifactRevision == binding.Revision
                        => OperatorLifecycleOperation.TenantDeletion,
                TenantGrantWorkflowInput => OperatorLifecycleOperation.GrantAmendment,
                _ => throw WorkflowBinding.Denied(),
            };

            var result = await artifacts.GetCurrentAsync(token).ConfigureAwait(false);
            if (result.Value is not { } artifact || artifact.Revision < binding.Revision
                || !artifact.TryGetHumanOperator(identity, out var current) || current is null
                || current.Identity != identity || current.CanonicalPrincipal != binding.Principal
                || !current.AllowsLifecycleOperation(operation)
                || !AdmissionAuthorityFreshness.IsFresh(artifact, clock, out now, out remaining))
            {
                throw WorkflowBinding.Denied();
            }
        }
        else if (owner is TenantProvisioningWorkflowInput or TenantDeletionInput or TenantGrantWorkflowInput)
        {
            throw WorkflowBinding.Denied();
        }
        else if (binding.AppId is { } worker)
        {
            TrustedInternalPrincipal? admitted = await workloads.AuthorizeAsync(worker, tenant, null, null, token).ConfigureAwait(false);
            if (admitted?.CanonicalPrincipal != binding.Principal
                || !AdmissionAuthorityFreshness.IsFresh(admitted, clock, out now, out remaining))
            {
                throw WorkflowBinding.Denied();
            }
        }
        else
        {
            var state = developmentCommits is null
                ? await tenants.ReadAsync(tenant, token).ConfigureAwait(false)
                : developmentCommits(tenant);
            if (state?.Status != TenantStatus.Active || !AdmissionAuthorityFreshness.IsFresh(state, clock, out now, out remaining))
            {
                throw WorkflowBinding.Denied();
            }
        }

        token.ThrowIfCancellationRequested();
        return now >= start ? remaining : throw WorkflowBinding.Denied();
    }
}
