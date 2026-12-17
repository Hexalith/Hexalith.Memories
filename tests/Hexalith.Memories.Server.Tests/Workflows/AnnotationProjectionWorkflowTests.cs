// <copyright file="AnnotationProjectionWorkflowTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Workflows;

using System.Text;
using System.Text.Json;

using Dapr.Common.Serialization;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Workflows;

using NSubstitute;

using Shouldly;

/// <summary>
/// Story 21.2 AC1: annotation projection fan-out must project the graph stub/edge, run the
/// ingestion workflow as an observed child workflow, and record activity in order, compensating the graph stub when a later
/// boundary fails so no orphaned FalkorDB stub survives a failed annotation request.
/// </summary>
public class AnnotationProjectionWorkflowTests
{
    private static readonly WorkflowTraceContext TraceContext = new()
    {
        TraceParent = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
        TraceState = "vendor=annotation",
    };

    private static readonly AnnotationProjectionInput Input = new(
        "tenant-1",
        "case-001",
        "ann-001",
        "mu-001",
        "annotation:mu-001:ann-001",
        "Correction text",
        "correction",
        "annotator@test.local",
        new Dictionary<string, MetadataField>
        {
            ["_system.annotation_target"] = new MetadataField("mu-001", MetadataOrigin.Human, 1.0f),
        },
        new IngestionWorkflowConfiguration
        {
            NaturalLanguage = new NaturalLanguageWorkflowOptions { PersistInMetadata = true },
        },
        TraceContext);

    [Theory]
    [InlineData(null)]
    [InlineData("0123456789abcdef0123456789abcdef")]
    public void DaprSerialization_PreservesLegacyShapeAndRoundTripsGeneration(string? generation)
    {
        var serializer = new JsonDaprSerializer();
        AnnotationProjectionInput parent = Input with { TrackSourceInventory = true, OwnershipGeneration = generation };
        string parentJson = serializer.Serialize(parent);
        using JsonDocument parentDocument = JsonDocument.Parse(parentJson);
        parentDocument.RootElement.TryGetProperty("ownershipGeneration", out JsonElement parentGeneration).ShouldBe(generation is not null);
        AnnotationProjectionInput restored = serializer.Deserialize<AnnotationProjectionInput>(parentJson).ShouldNotBeNull();
        restored.OwnershipGeneration.ShouldBe(generation);
        restored.TrackSourceInventory.ShouldBeTrue();
        restored.AnnotationMemoryUnitId.ShouldBe(Input.AnnotationMemoryUnitId);

        IngestionInput child = new()
        {
            TenantId = parent.TenantId,
            CaseId = parent.CaseId,
            SourceUri = parent.SourceUri,
            SourceType = SourceType.Annotation,
            ContentBytes = Encoding.UTF8.GetBytes(parent.Content),
            ContentType = "text/plain",
            IngestedBy = parent.IngestedBy,
        };
        var admission = new SourceInventoryAdmissionInput(restored.AnnotationMemoryUnitId, child, restored.OwnershipGeneration);
        string admissionJson = serializer.Serialize(admission);
        using JsonDocument admissionDocument = JsonDocument.Parse(admissionJson);
        JsonElement admissionObject = admissionDocument.RootElement;
        admissionObject.TryGetProperty("ownershipGeneration", out JsonElement admissionGeneration).ShouldBe(generation is not null);
        admissionObject.GetProperty("input").TryGetProperty("ownershipGeneration", out _).ShouldBeFalse();
        SourceInventoryAdmissionInput restoredAdmission = serializer.Deserialize<SourceInventoryAdmissionInput>(admissionJson).ShouldNotBeNull();
        restoredAdmission.OwnershipGeneration.ShouldBe(generation);
        restoredAdmission.WorkflowInstanceId.ShouldBe(Input.AnnotationMemoryUnitId);

        if (generation is not null)
        {
            parentGeneration.GetString().ShouldBe(generation);
            admissionGeneration.GetString().ShouldBe(generation);
        }
    }

    [Fact]
    public async Task RunAsync_HappyPath_ShouldProjectGraphRunIngestionAndRecordActivityInOrder()
    {
        WorkflowContext context = CreateContext();
        SetupHappyPath(context);
        AnnotationProjectionWorkflow workflow = new();
        AnnotationProjectionInput input = Input with
        {
            AnnotationMemoryUnitId = "01KPWY6F9QVEA2H6TT8Z1VJX6P",
            TrackSourceInventory = true,
            OwnershipGeneration = "0123456789abcdef0123456789abcdef",
        };
        context.CallActivityAsync<IngestionInput>(nameof(AdmitSourceInventoryActivity),
                Arg.Any<SourceInventoryAdmissionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(call => call.Arg<SourceInventoryAdmissionInput>().Input with { SourceInventoryTracked = true });

        string result = await workflow.RunAsync(context, input);

        result.ShouldBe(input.AnnotationMemoryUnitId);
        Received.InOrder(() =>
        {
            context.CallActivityAsync<IngestionInput>(
                nameof(AdmitSourceInventoryActivity),
                Arg.Is<SourceInventoryAdmissionInput>(admission => admission.WorkflowInstanceId == input.AnnotationMemoryUnitId
                    && admission.OwnershipGeneration == input.OwnershipGeneration),
                Arg.Any<WorkflowTaskOptions>());
            context.CallActivityAsync<bool>(nameof(ProjectAnnotationGraphActivity), input, Arg.Any<WorkflowTaskOptions>());
            context.CallChildWorkflowAsync<IngestionResult>(
                nameof(IngestionWorkflow),
                Arg.Is<IngestionInput>(i =>
                    i!.TenantId == input.TenantId
                    && i.CaseId == input.CaseId
                    && i.SourceUri == input.SourceUri
                    && i.SourceType == SourceType.Annotation
                    && i.CausationId == input.TargetMemoryUnitId
                    && ReferenceEquals(i.WorkflowConfiguration, input.WorkflowConfiguration)
                    && i.ContentBytes != null
                    && i.ContentBytes.SequenceEqual(Encoding.UTF8.GetBytes(input.Content))
                    && i.PayloadReference == null
                    && i.TraceContext == TraceContext
                    && i.SourceInventoryTracked),
                Arg.Is<ChildWorkflowTaskOptions>(o => o!.InstanceId == input.AnnotationMemoryUnitId));
            context.CallActivityAsync<bool>(
                nameof(RecordCaseActivityActivity),
                Arg.Is<CaseActivityInput>(i =>
                    i!.TenantId == input.TenantId
                    && i.CaseId == input.CaseId
                    && i.EventType == CaseActivityEventType.AnnotationCreated
                    && i.MemoryUnitId == input.AnnotationMemoryUnitId
                    && i.TraceContext == TraceContext),
                Arg.Any<WorkflowTaskOptions>());
        });
        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_GraphProjectionFails_ShouldRethrowWithoutCompensation()
    {
        WorkflowContext context = CreateContext();
        context.CallActivityAsync<bool>(nameof(ProjectAnnotationGraphActivity), Arg.Any<AnnotationProjectionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<bool>(WorkflowTestHelpers.CreateTaskFailedException()));
        AnnotationProjectionWorkflow workflow = new();

        _ = await Should.ThrowAsync<WorkflowTaskFailedException>(() => workflow.RunAsync(context, Input));

        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
        await context.DidNotReceive().CallChildWorkflowAsync<IngestionResult>(
            nameof(IngestionWorkflow), Arg.Any<IngestionInput>(), Arg.Any<ChildWorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_IngestionChildWorkflowFails_ShouldCompensateGraphStubAndRethrow()
    {
        WorkflowContext context = CreateContext();
        context.CallActivityAsync<bool>(nameof(ProjectAnnotationGraphActivity), Arg.Any<AnnotationProjectionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallChildWorkflowAsync<IngestionResult>(
                nameof(IngestionWorkflow),
                Arg.Any<IngestionInput>(),
                Arg.Any<ChildWorkflowTaskOptions>())
            .Returns(Task.FromException<IngestionResult>(WorkflowTestHelpers.CreateTaskFailedException()));
        context.CallActivityAsync<bool>(nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        AnnotationProjectionWorkflow workflow = new();

        _ = await Should.ThrowAsync<WorkflowTaskFailedException>(() => workflow.RunAsync(context, Input));

        await context.Received(1).CallActivityAsync<bool>(
            nameof(CleanupGraphActivity),
            Arg.Is<CleanupInput>(i =>
                i!.MemoryUnitId == Input.AnnotationMemoryUnitId
                && i.TenantId == Input.TenantId
                && i.TraceContext == TraceContext),
            Arg.Any<WorkflowTaskOptions>());
        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(RecordCaseActivityActivity), Arg.Any<CaseActivityInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_ActivityRecordFails_ShouldCompensateGraphStubAndRethrow()
    {
        WorkflowContext context = CreateContext();
        context.CallActivityAsync<bool>(nameof(ProjectAnnotationGraphActivity), Arg.Any<AnnotationProjectionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallChildWorkflowAsync<IngestionResult>(
                nameof(IngestionWorkflow),
                Arg.Any<IngestionInput>(),
                Arg.Any<ChildWorkflowTaskOptions>())
            .Returns(CreateIngestionResult());
        context.CallActivityAsync<bool>(nameof(RecordCaseActivityActivity), Arg.Any<CaseActivityInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<bool>(WorkflowTestHelpers.CreateTaskFailedException()));
        context.CallActivityAsync<bool>(nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        AnnotationProjectionWorkflow workflow = new();

        _ = await Should.ThrowAsync<WorkflowTaskFailedException>(() => workflow.RunAsync(context, Input));

        await context.Received(1).CallActivityAsync<bool>(
            nameof(CleanupGraphActivity),
            Arg.Is<CleanupInput>(i => i!.MemoryUnitId == Input.AnnotationMemoryUnitId && i.TenantId == Input.TenantId),
            Arg.Any<WorkflowTaskOptions>());
    }

    private static WorkflowContext CreateContext()
    {
        WorkflowContext context = Substitute.For<WorkflowContext>();
        context.InstanceId.Returns("annotation-project-ann-001");
        return context;
    }

    private static void SetupHappyPath(WorkflowContext context)
    {
        context.CallActivityAsync<bool>(nameof(ProjectAnnotationGraphActivity), Arg.Any<AnnotationProjectionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallChildWorkflowAsync<IngestionResult>(
                nameof(IngestionWorkflow),
                Arg.Any<IngestionInput>(),
                Arg.Any<ChildWorkflowTaskOptions>())
            .Returns(CreateIngestionResult());
        context.CallActivityAsync<bool>(nameof(RecordCaseActivityActivity), Arg.Any<CaseActivityInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
    }

    private static IngestionResult CreateIngestionResult()
        => new(
            Input.AnnotationMemoryUnitId,
            MemoryUnitStatus.Indexed,
            DateTimeOffset.Parse("2026-07-04T10:00:00+00:00"),
            WasDuplicate: false,
            ConsistencyNote: null);
}
