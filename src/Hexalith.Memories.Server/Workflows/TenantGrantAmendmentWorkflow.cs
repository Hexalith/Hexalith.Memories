// <copyright file="TenantGrantAmendmentWorkflow.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Workflows;

using Dapr.Workflow;

using Hexalith.Memories.Server.Activities.Tenants;

/// <summary>Runs a single idempotent grant decision with an independently bound activity.</summary>
internal sealed class TenantGrantAmendmentWorkflow : Workflow<TenantGrantWorkflowInput, TenantGrantOutcome>
{
    /// <inheritdoc/>
    public override Task<TenantGrantOutcome> RunAsync(WorkflowContext context, TenantGrantWorkflowInput input)
        => input?.IsBoundTo(context.InstanceId) == true
            ? context.CallActivityAsync<TenantGrantOutcome>(nameof(AmendTenantGrantActivity), input)
            : Task.FromResult(TenantGrantOutcome.Unconfirmed);
}
