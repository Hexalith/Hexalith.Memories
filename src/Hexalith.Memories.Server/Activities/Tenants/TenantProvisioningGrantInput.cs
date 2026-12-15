// <copyright file="TenantProvisioningGrantInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;

using Hexalith.Memories.EventStore.Domain.Aggregates;

/// <summary>Identifies the authorized owner of a tenant's provisioning grant operation.</summary>
/// <param name="TenantId">The tenant bound to the committed registration.</param>
/// <param name="WorkflowInstanceId">The exact provisioning attempt.</param>
/// <param name="InitiatingPrincipal">The operator recorded in the registration evidence.</param>
internal sealed record TenantProvisioningGrantInput(string TenantId, string WorkflowInstanceId, string InitiatingPrincipal)
{
    /// <summary>Gets the Server-sealed admission evidence, present only for the enrolled verification activity.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? VerificationProof { get; init; }

    /// <summary>Rejects a delivery from another workflow before accessing the registry.</summary>
    internal void RequireWorkflowOwner(WorkflowActivityContext context)
    {
        if (WorkflowInstanceId != context.InstanceId || !IsBoundToInstance(TenantId, context.InstanceId))
        {
            throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
        }
    }

    /// <summary>Checks the exact tenant segment of the provisioning workflow identifier.</summary>
    internal static bool IsBoundToInstance(string tenantId, string instanceId)
    {
        string prefix = $"provision-{tenantId}-";
        return MemoriesTenantAggregate.IsCanonicalProvisioningTenant(tenantId)
            && instanceId.StartsWith(prefix, StringComparison.Ordinal)
            && instanceId.Length > prefix.Length
            && instanceId.LastIndexOf('-') == prefix.Length - 1;
    }
}
