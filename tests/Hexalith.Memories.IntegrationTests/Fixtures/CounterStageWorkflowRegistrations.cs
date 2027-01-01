// <copyright file="CounterStageWorkflowRegistrations.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Fixtures;

using Dapr.Workflow;
using Dapr.Workflow.Abstractions;
using Dapr.Workflow.Worker;

using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Authentication.Durable;

/// <summary>Copies the production workflow registrations apart from the two fixed test barriers.</summary>
internal sealed class CounterStageWorkflowRegistrations(WorkflowRuntimeOptions options) : IWorkflowsFactory
{
    /// <inheritdoc />
    public void RegisterActivity<TActivity>(string? name = null)
        where TActivity : class, IWorkflowActivity
    {
        if (typeof(TActivity) != typeof(AuthorizedActivity<PauseSourceInventoryProducerActivity>)
            && typeof(TActivity) != typeof(AuthorizedActivity<GenerateChunkEmbeddingsActivity>))
        {
            options.RegisterActivity<TActivity>(name);
        }
    }

    /// <inheritdoc />
    public void RegisterActivity<TInput, TOutput>(string name, Func<WorkflowActivityContext, TInput, Task<TOutput>> implementation)
        => options.RegisterActivity(name, implementation);

    /// <inheritdoc />
    public void RegisterWorkflow<TWorkflow>(string? name = null)
        where TWorkflow : class, IWorkflow
        => options.RegisterWorkflow<TWorkflow>(name);

    /// <inheritdoc />
    public void RegisterWorkflow<TInput, TOutput>(string name, Func<WorkflowContext, TInput, Task<TOutput>> implementation)
        => options.RegisterWorkflow(name, implementation);

    /// <inheritdoc />
    public bool TryCreateActivity(TaskIdentifier identifier, IServiceProvider serviceProvider, out IWorkflowActivity? activity, out Exception? activationException)
        => throw new NotSupportedException("This target copies registrations only.");

    /// <inheritdoc />
    public bool TryCreateWorkflow(TaskIdentifier identifier, IServiceProvider serviceProvider, out IWorkflow? workflow, out Exception? activationException)
        => throw new NotSupportedException("This target copies registrations only.");
}
