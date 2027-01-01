// <copyright file="AuthorizedActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;

using Dapr.Workflow.Abstractions;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Tenants;

/// <summary>Resolves each activity's authority from the runtime-owned workflow, including retries and direct activities.</summary>
internal sealed class AuthorizedActivity<T>(IServiceProvider services) : IWorkflowActivity where T : class, IWorkflowActivity
{
    /// <summary>Gets the actual activity activated by the worker.</summary>
    internal T Implementation { get; } = ActivatorUtilities.CreateInstance<T>(services);

    /// <inheritdoc/>
    public Type InputType => Implementation.InputType;

    /// <inheritdoc/>
    public Type OutputType => Implementation.OutputType;

    /// <inheritdoc/>
    public async Task<object?> RunAsync(WorkflowActivityContext context, object? input)
    {
        string id = context.InstanceId;
        if (string.IsNullOrWhiteSpace(id))
        {
            throw WorkflowBinding.Denied();
        }

        var client = services.GetRequiredService<IDaprWorkflowClient>();
        WorkflowState? state = await client.GetWorkflowStateAsync(id, true, context.CancellationToken).ConfigureAwait(false);
        // Dapr can deliver the first activity before the scheduling transition is visible.
        // Re-read once for the same execution. Pending alone never authorizes work.
        if (state is { RuntimeStatus: WorkflowRuntimeStatus.Pending } pending)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), context.CancellationToken).ConfigureAwait(false);
            state = await client.GetWorkflowStateAsync(id, true, context.CancellationToken).ConfigureAwait(false);
            // The initial placeholder has neither a name nor a creation time. If either
            // was already published, refuse any change of execution during the read.
            bool placeholder = string.IsNullOrEmpty(pending.WorkflowName) && pending.CreatedAt == default;
            if (state is null || (!placeholder && (state.CreatedAt != pending.CreatedAt || state.WorkflowName != pending.WorkflowName)))
            {
                throw WorkflowBinding.Denied();
            }
        }

        if (state is not { IsWorkflowRunning: true, WorkflowName: { } name })
        {
            throw WorkflowBinding.Denied();
        }

        object owner = WorkflowBinding.ReadOwner(state);
        ActivityScope.Require(typeof(T), input, owner, id, name);
        var gate = services.GetRequiredService<WorkflowAuthority>();
        var lease = new ActivityAuthority(services.GetRequiredService<TimeProvider>());
        return await lease.ExecuteAsync(
            ct => gate.RequireAsync(name, id, owner, ct),
            async ct =>
            {
                if (owner is TenantDeletionInput deletion && typeof(T) != typeof(GetTenantRegistryActivity)
                    && typeof(T) != typeof(RemoveTenantRegistryActivity))
                {
                    await GetTenantRegistryActivity.RequireClaimAsync(services.GetRequiredService<TenantRegistryService>(),
                        id, deletion, ct).ConfigureAwait(false);
                }

                ct.ThrowIfCancellationRequested();
                return await Implementation.RunAsync(new AuthorizedActivityContext(context, ct, owner as TenantDeletionInput), input).ConfigureAwait(false);
            }, context.CancellationToken,
            renew: ct => gate.RequireAsync(name, id, owner, ct, renew: true),
            nested: async (activity, payload) =>
            {
                if (activity != typeof(T))
                {
                    ActivityScope.Require(activity, payload, owner, id, name);
                    await gate.RequireAsync(name, id, owner, ActivityAuthority.Token).ConfigureAwait(false);
                }
            }).ConfigureAwait(false);
    }
}
