// <copyright file="AuthorizedWorkflow.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;

using Dapr.Workflow;

/// <summary>Guards the worker's entry to each turn, including timer, event and final completion turns.</summary>
internal sealed class AuthorizedWorkflow<T>(IServiceProvider services) : IWorkflow where T : class, IWorkflow
{
    /// <summary>Gets the deterministic implementation activated for this turn.</summary>
    internal T Implementation { get; } = ActivatorUtilities.CreateInstance<T>(services);

    /// <inheritdoc/>
    public Type InputType => Implementation.InputType;

    /// <inheritdoc/>
    public Type OutputType => Implementation.OutputType;

    /// <inheritdoc/>
    public Task<object?> RunAsync(WorkflowContext context, object? input)
    {
        // Dapr starts consuming history as soon as RunAsync returns a task. Finish the
        // worker preflight synchronously before handing the context to deterministic code.
        // Awaiting external I/O in the orchestrator would race the replay event pump.
        if (input is not Workflows.TenantGrantWorkflowInput
            && string.IsNullOrWhiteSpace(WorkflowBinding.Identify(typeof(T).Name, input).Proof))
        {
            throw WorkflowBinding.Denied();
        }

        var gate = services.GetRequiredService<WorkflowAuthority>();
        using var deadline = new CancellationTokenSource(AdmissionAuthorityFreshness.RequiredMaxAge);
        gate.RequireAsync(typeof(T).Name, context.InstanceId, input, deadline.Token)
            .WaitAsync(deadline.Token).GetAwaiter().GetResult();
        return Implementation.RunAsync(context, input);
    }
}
