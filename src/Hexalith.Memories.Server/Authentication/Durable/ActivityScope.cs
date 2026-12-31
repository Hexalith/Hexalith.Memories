// <copyright file="ActivityScope.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Activities.Restore;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Workflows.Contracts;
using Hexalith.Memories.Server.Workflows;

/// <summary>Matches every activity to its owner's scope, including scalar, batch and nested inputs.</summary>
internal static class ActivityScope
{
    /// <summary>Checks the dispatched type and tenant before calling a business activity.</summary>
    internal static void Require(Type activity, object? input, object owner, string instanceId, string name)
    {
        bool matches = owner switch
        {
            TenantGrantWorkflowInput grant => activity == typeof(AmendTenantGrantActivity)
                && input is TenantGrantWorkflowInput amendment && amendment.IsBoundTo(instanceId)
                && amendment.AdmissionProof == grant.AdmissionProof,
            TenantDeletionInput deletion => activity.Namespace == typeof(GetTenantRegistryActivity).Namespace
                && MatchesDeletion(activity, input, deletion),
            TenantProvisioningWorkflowInput provisioning => activity.Namespace == typeof(VerifyTenantActivity).Namespace
                && MatchesProvisioning(input, provisioning),
            _ => activity.Namespace != typeof(AmendTenantGrantActivity).Namespace
                && MatchesOrdinary(activity, input, owner, instanceId, WorkflowBinding.Identify(name, owner).Tenant),
        };
        if (!matches)
        {
            throw WorkflowBinding.Denied();
        }
    }

    private static bool MatchesDeletion(Type activity, object? input, TenantDeletionInput owner) => input switch
    {
        TenantDeletionInput deletion => deletion == owner,
        BatchedGraphDeletionInput batch => batch.TenantId == owner.TenantId,
        TenantStatusUpdateInput status => status.TenantId == owner.TenantId && status.WorkflowInstanceId == owner.WorkflowInstanceId
            && status.Status == TenantStatus.Failed && status.ActorId is null,
        string tenant => activity == typeof(RemoveTenantRegistryActivity) && tenant == owner.TenantId,
        _ => false,
    };

    private static bool MatchesProvisioning(object? input, TenantProvisioningWorkflowInput owner)
    {
        if (owner.InitiationEvidence is not { } evidence)
        {
            return false;
        }

        return input switch
        {
            TenantProvisioningWorkflowInput start => start.TenantId == owner.TenantId && start.InitiationEvidence == evidence
                && start.WorkflowInstanceId == owner.WorkflowInstanceId,
            InitializeTenantRegistryInput start => start.TenantId == owner.TenantId && start.BoundTenantId == owner.TenantId
                && start.WorkflowInstanceId == owner.WorkflowInstanceId && start.InitiatingPrincipal == evidence.InitiatingPrincipal
                && start.InitiatingIdentityFingerprint == evidence.IdentityFingerprint,
            TenantProvisioningInput resource => resource.TenantId == owner.TenantId,
            TenantProvisioningGrantInput grant => grant.TenantId == owner.TenantId && grant.WorkflowInstanceId == owner.WorkflowInstanceId
                && grant.InitiatingPrincipal == evidence.InitiatingPrincipal,
            ReconcileTenantProvisioningMutationInput reconcile => reconcile.TenantId == owner.TenantId
                && reconcile.WorkflowInstanceId == owner.WorkflowInstanceId && reconcile.InitiatingPrincipal == evidence.InitiatingPrincipal,
            TenantStatusUpdateInput status => status.TenantId == owner.TenantId && status.WorkflowInstanceId == owner.WorkflowInstanceId
                && status.ActorId == evidence.InitiatingPrincipal,
            _ => false,
        };
    }

    private static bool MatchesOrdinary(Type activity, object? input, object owner, string instanceId, string tenant) => input switch
    {
        string key when activity == typeof(DeleteRestoreStagingActivity) => owner is RestoreWorkflowInput restore && key == restore.StagingKey,
        string key => activity == typeof(PauseSourceInventoryProducerActivity) && owner is IngestionInput && key == instanceId,
        RestoreDataPlaneInput data => owner is RestoreWorkflowInput restore && data.StagingKey == restore.StagingKey && data.TenantId == tenant,
        RestoreReindexBatchInput page => owner is RestoreWorkflowInput restore && page.StagingKey == restore.StagingKey && page.TenantId == tenant,
        SourceInventoryAdmissionInput admission => admission.Input.TenantId == tenant,
        RefreshPublicationInput refresh => refresh.Input.TenantId == tenant,
        WorkAdmissionInput[] batch => batch.Length > 0 && batch.All(item => item.TenantId == tenant),
        DedupKeyInput key => (key.TenantId is null || key.TenantId == tenant)
            && key.DedupKey.StartsWith($"dedup:{tenant}:", StringComparison.Ordinal),
        AnnotationProjectionInput annotation => owner is AnnotationProjectionInput parent && annotation.TenantId == tenant
            && annotation.AnnotationMemoryUnitId == parent.AnnotationMemoryUnitId && annotation.ChildAuthority == parent.ChildAuthority,
        _ => input?.GetType().GetProperty("TenantId")?.GetValue(input) is string id && id == tenant,
    };
}
