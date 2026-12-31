// <copyright file="ScheduleAnnotationIngestionActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Cases;

using Hexalith.Memories.Server.Activities;

using System.Text;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Workflows;

/// <summary>Schedules the ingestion workflow for an annotation memory unit.</summary>
internal sealed class ScheduleAnnotationIngestionActivity(
    IDaprWorkflowClient workflowClient,
    IWorkflowPayloadStore payloadStore,
    IngestionWorkflowConfigurationCapture workflowConfigurationCapture,
    WorkflowTraceContextCapture workflowTraceContextCapture,
    SourceInventoryStore? inventory = null)
    : WorkflowTraceLinkedActivity<AnnotationProjectionInput, string>
{
    /// <inheritdoc/>
    protected override async Task<string> RunActivityAsync(WorkflowActivityContext context, AnnotationProjectionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var ingestionInput = new IngestionInput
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
            TraceContext = input.TraceContext ?? workflowTraceContextCapture.Capture(),
        };

        if (inventory is not null)
        {
            WorkflowState? existing = await workflowClient.GetWorkflowStateAsync(input.AnnotationMemoryUnitId, true, ActivityAuthority.Token)
                .ConfigureAwait(false);
            if (existing?.Exists == true)
            {
                WorkflowPayloadReference? sourceReference = IngestionPayloadClaimCheck.GetSourceReference(input.AnnotationMemoryUnitId, ingestionInput);
                if (!MatchesAcceptedAnnotation(existing, input.AnnotationMemoryUnitId, ingestionInput, sourceReference))
                {
                    throw new InvalidOperationException("source-inventory-existing-workflow-identity");
                }

                await inventory.AcknowledgeAnnotationScheduleAsync(input.AnnotationMemoryUnitId, ingestionInput, sourceReference, ActivityAuthority.Token)
                    .ConfigureAwait(false);
                return input.AnnotationMemoryUnitId;
            }
        }

        if (ingestionInput.WorkflowConfiguration is null)
        {
            ingestionInput = workflowConfigurationCapture.Apply(ingestionInput);
        }

        if (inventory is not null)
        {
            await inventory.AdmitAsync(input.AnnotationMemoryUnitId, ingestionInput, ActivityAuthority.Token, ownershipGeneration: input.OwnershipGeneration).ConfigureAwait(false);
            ingestionInput = ingestionInput with { SourceInventoryTracked = true };
        }
        try
        {
            ingestionInput = await IngestionPayloadClaimCheck
                .PrepareAsync(payloadStore, input.AnnotationMemoryUnitId, ingestionInput, ActivityAuthority.Token)
                .ConfigureAwait(false);

        }
        catch
        {
            if (inventory is not null)
            {
                await inventory.SetSchedulingAsync(ingestionInput.TenantId, ingestionInput.SourceUri, input.AnnotationMemoryUnitId,
                    "Unscheduled", ActivityAuthority.Token).ConfigureAwait(false);
            }
            throw;
        }
        if (inventory is not null)
        {
            await inventory.SetSchedulingAsync(ingestionInput.TenantId, ingestionInput.SourceUri, input.AnnotationMemoryUnitId,
                "Scheduling", ActivityAuthority.Token).ConfigureAwait(false);
        }
        ActivityAuthority.Checkpoint();
        string accepted = await workflowClient.ScheduleNewWorkflowAsync(
            nameof(IngestionWorkflow),
            instanceId: input.AnnotationMemoryUnitId,
            input: ingestionInput).ConfigureAwait(false);
        if (inventory is not null)
        {
            if (accepted != input.AnnotationMemoryUnitId)
            {
                throw new InvalidOperationException("source-inventory-scheduler-identity-mismatch");
            }

            await inventory.AcknowledgeAnnotationScheduleAsync(input.AnnotationMemoryUnitId, ingestionInput, ingestionInput.PayloadReference, ActivityAuthority.Token)
                .ConfigureAwait(false);
        }

        return input.AnnotationMemoryUnitId;
    }

    private static bool MatchesAcceptedAnnotation(
        WorkflowState existing,
        string workflow,
        IngestionInput expected,
        WorkflowPayloadReference? sourceReference)
    {
        if (existing.WorkflowName != nameof(IngestionWorkflow)
            || existing.ReadInputAs<IngestionInput>() is not { SourceInventoryTracked: true, SourceType: SourceType.Annotation } stored)
        {
            return false;
        }

        return stored.TenantId == expected.TenantId
            && stored.CaseId == expected.CaseId
            && stored.SourceUri == expected.SourceUri
            && stored.CausationId == expected.CausationId
            && stored.ContentType == expected.ContentType
            && stored.IngestedBy == expected.IngestedBy
            && stored.IdempotencyToken is null
            && stored.FailedRetry is null
            && !stored.RefreshExistingSource
            && stored.Metadata is { } metadata
            && metadata.Count == expected.Metadata.Count
            && expected.Metadata.All(pair => metadata.TryGetValue(pair.Key, out MetadataField? value) && value == pair.Value)
            && IngestionPayloadClaimCheck.GetSourceReference(workflow, stored) == sourceReference;
    }
}
