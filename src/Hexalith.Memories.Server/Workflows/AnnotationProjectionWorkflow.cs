// <copyright file="AnnotationProjectionWorkflow.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Workflows;

using System.Text;

using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;

/// <summary>Projects annotation intent into graph, ingestion workflow scheduling, and activity stream.</summary>
internal sealed class AnnotationProjectionWorkflow : Workflow<AnnotationProjectionInput, string>
{
    /// <inheritdoc/>
    public override async Task<string> RunAsync(WorkflowContext context, AnnotationProjectionInput input)
    {
        WorkflowTaskOptions retryOptions = CreateRetryOptions();
        WorkflowTaskOptions compensationOptions = CreateCompensationOptions();
        bool graphProjected = false;
        bool admitted = false;
        bool childAttempted = false;

        try
        {
            IngestionInput ingestionInput = CreateIngestionInput(input);
            if (input.TrackSourceInventory)
            {
                ingestionInput = await context.CallActivityAsync<IngestionInput>(nameof(AdmitSourceInventoryActivity),
                    new SourceInventoryAdmissionInput(input.AnnotationMemoryUnitId, ingestionInput, input.OwnershipGeneration), retryOptions);
                admitted = true;
            }
            await context.CallActivityAsync<bool>(nameof(ProjectAnnotationGraphActivity), input, retryOptions);
            graphProjected = true;

            if (admitted)
            {
                await context.CallActivityAsync<bool>(nameof(SetSourceInventorySchedulingActivity),
                    new SourceInventorySchedulingInput(input.TenantId, input.SourceUri, input.AnnotationMemoryUnitId, "Scheduling"), retryOptions);
            }
            childAttempted = true;
            await context.CallChildWorkflowAsync<IngestionResult>(
                nameof(IngestionWorkflow),
                ingestionInput,
                new ChildWorkflowTaskOptions(
                    input.AnnotationMemoryUnitId,
                    RetryPolicy: null,
                    TargetAppId: null,
                    HistoryPropagationScope.None));

            await context.CallActivityAsync<bool>(
                nameof(RecordCaseActivityActivity),
                new CaseActivityInput(
                    input.TenantId,
                    input.CaseId,
                    CaseActivityEventType.AnnotationCreated,
                    "system",
                    $"Annotation created on memory unit '{input.TargetMemoryUnitId}'",
                    input.AnnotationMemoryUnitId,
                    input.TraceContext),
                retryOptions);

            return input.AnnotationMemoryUnitId;
        }
        catch (WorkflowTaskFailedException)
        {
            if (admitted && !graphProjected && !childAttempted)
            {
                // This durable execution history proves no child call was attempted. Process loss
                // in Preparing or an ambiguous Scheduling transition supplies no such evidence.
                await context.CallActivityAsync<bool>(nameof(SetSourceInventorySchedulingActivity),
                    new SourceInventorySchedulingInput(input.TenantId, input.SourceUri, input.AnnotationMemoryUnitId, "Unscheduled"), compensationOptions);
            }
            if (graphProjected)
            {
                await context.CallActivityAsync<bool>(
                    nameof(CleanupGraphActivity),
                    new CleanupInput(input.AnnotationMemoryUnitId, input.TenantId, input.TraceContext),
                    compensationOptions);
            }

            throw;
        }
    }

    private static WorkflowTaskOptions CreateRetryOptions()
        => new(new WorkflowRetryPolicy(
            maxNumberOfAttempts: 5,
            firstRetryInterval: TimeSpan.FromSeconds(1),
            backoffCoefficient: 2.0,
            maxRetryInterval: TimeSpan.FromMinutes(1)));

    private static WorkflowTaskOptions CreateCompensationOptions()
        => new(new WorkflowRetryPolicy(
            maxNumberOfAttempts: 3,
            firstRetryInterval: TimeSpan.FromSeconds(1),
            maxRetryInterval: TimeSpan.FromSeconds(30)));

    private static IngestionInput CreateIngestionInput(AnnotationProjectionInput input)
        => new()
        {
            TenantId = input.TenantId,
            CaseId = input.CaseId,
            SourceUri = input.SourceUri,
            ContentBytes = Encoding.UTF8.GetBytes(input.Content),
            ContentType = "text/plain",
            SourceType = SourceType.Annotation,
            IngestedBy = input.IngestedBy,
            Metadata = input.Metadata.ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.Ordinal),
            CausationId = input.TargetMemoryUnitId,
            WorkflowConfiguration = input.WorkflowConfiguration,
            WorkflowAuthority = input.ChildAuthority,
            TraceContext = input.TraceContext,
        };

    private const string InstanceIdPrefix = "annotation-project-";

    /// <summary>Returns the parent instance identifier for the deterministic ingestion child.</summary>
    internal static string GetInstanceId(string ingestionInstanceId) => InstanceIdPrefix + ingestionInstanceId;

    /// <summary>Finds the ingestion child identifier from its tracked parent identifier.</summary>
    internal static string? GetIngestionInstanceId(string instanceId)
        => instanceId.StartsWith(InstanceIdPrefix, StringComparison.Ordinal) && instanceId.Length > InstanceIdPrefix.Length
            ? instanceId[InstanceIdPrefix.Length..]
            : null;
}
