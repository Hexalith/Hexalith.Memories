// <copyright file="AmendTenantGrantActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Server.Authentication.OperatorArtifact;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;

using Microsoft.AspNetCore.DataProtection;

/// <summary>Checks workflow ownership and operator authority on every invocation, including redelivery.</summary>
/// <param name="registry">The lifecycle commit and projection boundary.</param>
/// <param name="reader">The freshness-enforcing operator artifact reader.</param>
/// <param name="protection">Verifies authenticated grant admission across replicas and restarts.</param>
internal sealed class AmendTenantGrantActivity(
    TenantRegistryService registry, IOperatorIdentityArtifactReader reader, IDataProtectionProvider protection)
    : WorkflowActivity<TenantGrantWorkflowInput, TenantGrantOutcome>
{
    /// <inheritdoc/>
    public override async Task<TenantGrantOutcome> RunAsync(WorkflowActivityContext context, TenantGrantWorkflowInput input)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ActivityAuthority.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        return input?.IsAdmitted(protection, context.InstanceId) == true
            && await input.IsAuthorizedAsync(reader, deadline.Token).ConfigureAwait(false)
            ? await registry.AmendGrantAsync(input, reader, deadline.Token).ConfigureAwait(false)
            : TenantGrantOutcome.Unconfirmed;
    }
}
