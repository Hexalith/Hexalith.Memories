// <copyright file="ValidateTenantProvisioningGrantActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Workflows;

/// <summary>Revalidates the captured grant authority before the workflow may register a tenant.</summary>
/// <param name="reader">The freshness-enforced operator artifact reader.</param>
internal sealed class ValidateTenantProvisioningGrantActivity(IOperatorIdentityArtifactReader reader)
    : WorkflowActivity<TenantProvisioningWorkflowInput, bool>
{
    /// <inheritdoc />
    public override async Task<bool> RunAsync(WorkflowActivityContext context, TenantProvisioningWorkflowInput input)
    {
        if (input.GrantAppIds is not { } grantAppIds || !TenantProvisioningGrant.IsCanonical(grantAppIds)
            || input.InitiationEvidence is not { } evidence || !evidence.IsBoundTo(input.TenantId)
            || input.WorkflowInstanceId != context.InstanceId
            || !TenantProvisioningGrantInput.IsBoundToInstance(input.TenantId, context.InstanceId))
        {
            return false;
        }

        OperatorArtifactLookupResult<ValidatedOperatorIdentityArtifact> result =
            await reader.GetCurrentAsync(ActivityAuthority.Token).ConfigureAwait(false);
        return result.Value is { } artifact && artifact.Revision == evidence.OperatorArtifactRevision
            && artifact.TryGetHumanOperator(evidence.Identity, out HumanOperatorResolution? resolution)
            && resolution is not null && resolution.CanonicalPrincipal == evidence.InitiatingPrincipal
            && resolution.AllowsLifecycleOperation(evidence.Operation)
            && grantAppIds.All(artifact.WorkloadsByAppId.ContainsKey);
    }
}
