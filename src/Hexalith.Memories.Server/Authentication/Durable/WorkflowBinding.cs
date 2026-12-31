// <copyright file="WorkflowBinding.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;

using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.DerivedStores;
using Hexalith.Memories.Server.Workflows.Contracts;
using Hexalith.Memories.Server.Workflows;

using Microsoft.AspNetCore.DataProtection;

/// <summary>Identifies one admitted tenant and subject. An app grant is the exact tenant and app ID pair.</summary>
/// <param name="TenantId">The canonical tenant.</param>
/// <param name="Principal">Authenticated subject or canonical workload or operator principal.</param>
/// <param name="AppId">The authenticated app ID for a granted workload.</param>
/// <param name="Operator">Exact issuer and subject for an operator start.</param>
/// <param name="Revision">The lifecycle artifact revision at initiation.</param>
internal sealed record WorkflowBinding(
    string TenantId, string Principal, string? AppId = null, OperatorPrincipalIdentity? Operator = null, long? Revision = null)
{
    /// <summary>Rejects absent, invalid or substituted evidence without exposing identity details.</summary>
    internal static UnauthorizedAccessException Denied() => new("Workflow authority unavailable.");

    /// <summary>Seals the authenticated identity for one operation and runtime instance.</summary>
    internal string Seal(IDataProtectionProvider provider, string name, string instanceId)
        => Protector(provider, name, instanceId).Protect(JsonSerializer.Serialize(this));

    /// <summary>Opens only a server-issued binding for this exact input type, tenant and instance.</summary>
    internal static WorkflowBinding Open(IDataProtectionProvider provider, string name, string instanceId, object? input)
    {
        if (input is TenantGrantWorkflowInput grant && name == nameof(TenantGrantAmendmentWorkflow)
            && grant.IsAdmitted(provider, instanceId))
        {
            return new(grant.Command.TenantId, grant.Command.InitiatingPrincipal,
                Operator: grant.Identity, Revision: grant.Command.OperatorArtifactRevision);
        }

        (string tenant, string? proof) = Identify(name, input);
        return Open(provider, name, instanceId, tenant, proof);
    }

    /// <summary>Checks an embedded child binding against its expected tenant and instance.</summary>
    internal static WorkflowBinding Open(IDataProtectionProvider protection, string name, string instanceId, string tenant, string? proof)
    {
        if (string.IsNullOrWhiteSpace(proof))
        {
            throw Denied();
        }

        try
        {
            string json = Protector(protection, name, instanceId).Unprotect(proof);
            WorkflowBinding? binding = JsonSerializer.Deserialize<WorkflowBinding>(json);
            return binding is not null && binding.TenantId == tenant && !string.IsNullOrWhiteSpace(binding.Principal)
                ? binding : throw Denied();
        }
        catch (CryptographicException)
        {
            throw Denied();
        }
    }

    /// <summary>Pairs each registered operation with its exact durable input.</summary>
    internal static (string Tenant, string? Proof) Identify(string name, object? input) => (name, input) switch
    {
        (nameof(IngestionWorkflow), IngestionInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(DerivedStoreCorrectionWorkflow), DerivedStoreCorrectionWorkflowInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(CaseCreationProjectionWorkflow), ProjectCaseCreatedInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(AnnotationProjectionWorkflow), AnnotationProjectionInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(MemoryUnitDeletionProjectionWorkflow), MemoryUnitDeletionProjectionInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(CaseDeletionProjectionWorkflow), CaseDeletionProjectionInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(NaturalLanguageEmbeddingRetryWorkflow), NaturalLanguageEmbeddingRetryInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(ConsistencyVerificationWorkflow), ConsistencyVerificationInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(ConsistencyRepairWorkflow), ConsistencyRepairInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(RestoreWorkflow), RestoreWorkflowInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(TenantProvisioningWorkflow), TenantProvisioningWorkflowInput x) => (x.TenantId, x.WorkflowAuthority),
        (nameof(TenantDeletionWorkflow), TenantDeletionInput x) => (x.TenantId, x.WorkflowAuthority),
        _ => throw Denied(),
    };

    /// <summary>Reads the owning workflow from Dapr using the same contracts as the worker.</summary>
    internal static object ReadOwner(WorkflowState state) => state.WorkflowName switch
    {
        nameof(IngestionWorkflow) => state.ReadInputAs<IngestionInput>()!,
        nameof(DerivedStoreCorrectionWorkflow) => state.ReadInputAs<DerivedStoreCorrectionWorkflowInput>()!,
        nameof(CaseCreationProjectionWorkflow) => state.ReadInputAs<ProjectCaseCreatedInput>()!,
        nameof(AnnotationProjectionWorkflow) => state.ReadInputAs<AnnotationProjectionInput>()!,
        nameof(MemoryUnitDeletionProjectionWorkflow) => state.ReadInputAs<MemoryUnitDeletionProjectionInput>()!,
        nameof(CaseDeletionProjectionWorkflow) => state.ReadInputAs<CaseDeletionProjectionInput>()!,
        nameof(NaturalLanguageEmbeddingRetryWorkflow) => state.ReadInputAs<NaturalLanguageEmbeddingRetryInput>()!,
        nameof(ConsistencyVerificationWorkflow) => state.ReadInputAs<ConsistencyVerificationInput>()!,
        nameof(ConsistencyRepairWorkflow) => state.ReadInputAs<ConsistencyRepairInput>()!,
        nameof(RestoreWorkflow) => state.ReadInputAs<RestoreWorkflowInput>()!,
        nameof(TenantProvisioningWorkflow) => state.ReadInputAs<TenantProvisioningWorkflowInput>()!,
        nameof(TenantDeletionWorkflow) => state.ReadInputAs<TenantDeletionInput>()!,
        nameof(TenantGrantAmendmentWorkflow) => state.ReadInputAs<TenantGrantWorkflowInput>()!,
        _ => throw Denied(),
    };

    private static IDataProtector Protector(IDataProtectionProvider provider, string name, string instanceId)
        => provider.CreateProtector("Hexalith.Memories.WorkflowAuthority.v1", name, instanceId);
}
