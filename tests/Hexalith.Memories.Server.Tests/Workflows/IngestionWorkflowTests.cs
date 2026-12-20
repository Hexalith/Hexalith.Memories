// <copyright file="IngestionWorkflowTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Workflows;

using System.Text;

using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Contracts.V1.Identifiers;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Search;
using Hexalith.Memories.Server.Tests.Ingestion;
using Hexalith.Memories.Server.Tests.Telemetry.Infrastructure;
using Hexalith.Memories.Server.Workflows;
using Hexalith.Memories.TestHelpers.Factories;

using Microsoft.Extensions.Logging;

using NSubstitute;

using StackExchange.Redis;

using Shouldly;

[
Collection(Hexalith.Memories.Server.Tests.Ingestion.RetryPolicyBuilderStateCollection.Name)
]
public class IngestionWorkflowTests
{
    private static readonly DateTime TestTimestamp = new(2026, 3, 29, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid TestGuid = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public IngestionWorkflowTests()
        => RetryPolicyBuilder.ResetToDefaults();

    // --- AC1: Full pipeline orchestration ---

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SupersededRefreshRecordsThePhysicallyCompensatedOutputBeforeTerminalReturn(bool patched)
    {
        IngestionInput input = IngestionInputFactory.Create() with { RefreshExistingSource = true, SourceInventoryTracked = true };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.IsPatched("memories-explicit-publication-v1").Returns(patched);
        context.CallActivityAsync<bool>(nameof(PublishRefreshActivity), Arg.Any<RefreshPublicationInput>(), Arg.Any<WorkflowTaskOptions>()).Returns(false);
        IngestionResult result = await new IngestionWorkflow().RunAsync(context, input);
        result.ConsistencyNote.ShouldBe("source-refresh-superseded");
        SourcePublicationOutcome? expected = patched ? SourcePublicationOutcome.CompensatedLoser : null;
        Received.InOrder(() =>
        {
            context.CallActivityAsync<bool>(nameof(Hexalith.Memories.Server.Activities.Cases.DeleteMemoryUnitProjectionActivity),
                Arg.Any<Hexalith.Memories.Server.Activities.Cases.MemoryUnitDeletionProjectionInput>(), Arg.Any<WorkflowTaskOptions>());
            context.CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity),
                Arg.Is<SourceInventoryOutputInput>(output => output.MemoryUnitId == result.MemoryUnitId && output.Outcome == expected),
                Arg.Any<WorkflowTaskOptions>());
        });
    }

    [Theory]
    [InlineData("ordinary")]
    [InlineData("early")]
    [InlineData("post")]
    [InlineData("superseded")]
    public async Task ExplicitPublicationCarriesTheSelectedTokenAndOutcome(string branch)
    {
        bool superseded = branch == "superseded";
        IngestionInput input = IngestionInputFactory.Create() with
        {
            SourceInventoryTracked = true,
            IdempotencyToken = "explicit-token",
            RefreshExistingSource = superseded,
        };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.IsPatched("memories-explicit-publication-v1").Returns(true);
        context.IsPatched("memories-confirm-compatibility-publication-v1").Returns(true);
        context.IsPatched("memories-compatibility-duplicate-winner-v1").Returns(true);
        if (branch == "early" || superseded)
        {
            context.CallActivityAsync<IdempotencyResult>(nameof(CheckIdempotencyActivity), Arg.Any<IdempotencyInput>(), Arg.Any<WorkflowTaskOptions>())
                .Returns(new IdempotencyResult(true, "winner", superseded) { MatchedToken = !superseded });
        }
        else if (branch == "post")
        {
            context.CallActivityAsync<DedupKeySaveResult>(nameof(SaveDedupKeyActivity), Arg.Any<DedupKeyInput>(), Arg.Any<WorkflowTaskOptions>())
                .Returns(call => DedupKeySaveResult.Saved(call.Arg<DedupKeyInput>().MemoryUnitId), _ => DedupKeySaveResult.DuplicateExisting("winner"));
        }

        context.CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity), Arg.Any<SourceInventoryOutputInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(!superseded);
        var result = await new IngestionWorkflow().RunAsync(context, input);
        result.Status.ShouldBe(superseded ? MemoryUnitStatus.Failed : MemoryUnitStatus.Indexed);
        var expected = superseded ? SourcePublicationOutcome.SupersededRefresh
            : branch == "ordinary" ? SourcePublicationOutcome.Own : SourcePublicationOutcome.Duplicate;
        string? token = superseded ? null : DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, input.IdempotencyToken);
        await context.Received(1).CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity),
            Arg.Is<SourceInventoryOutputInput>(output => output.Outcome == expected && output.MemoryUnitId == result.MemoryUnitId
                && output.WinnerTokenKey == token && !output.RequirePublishedWinner), Arg.Any<WorkflowTaskOptions>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RevisionedWorkflowRequiresInventoryAcknowledgementBeforeIndexed(bool published)
    {
        IngestionInput input = IngestionInputFactory.Create() with { SourceInventoryTracked = true, Revision = new(9, 1, 1) };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity), Arg.Any<SourceInventoryOutputInput>(), Arg.Any<WorkflowTaskOptions>()).Returns(published);
        if (published)
        {
            (await new IngestionWorkflow().RunAsync(context, input)).Status.ShouldBe(MemoryUnitStatus.Indexed);
        }
        else
        {
            await Should.ThrowAsync<InvalidOperationException>(() => new IngestionWorkflow().RunAsync(context, input));
        }

        await context.Received().CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity),
            Arg.Is<SourceInventoryOutputInput>(output => output.Revision == input.Revision), Arg.Any<WorkflowTaskOptions>());
    }

    [Theory]
    [InlineData("early", "refused", true)]
    [InlineData("early", "exception", true)]
    [InlineData("early", "confirmed", true)]
    [InlineData("post", "refused", true)]
    [InlineData("post", "exception", true)]
    [InlineData("post", "confirmed", true)]
    [InlineData("ordinary", "refused", true)]
    [InlineData("ordinary", "exception", true)]
    [InlineData("ordinary", "confirmed", true)]
    [InlineData("early", "confirmed", false)]
    [InlineData("post", "confirmed", false)]
    [InlineData("ordinary", "confirmed", false)]
    [InlineData("early", "confirmed", true, false)]
    [InlineData("post", "confirmed", true, false)]
    [InlineData("early", "confirmed", false, false)]
    [InlineData("post", "confirmed", false, false)]
    [InlineData("early", "refused", true, false)]
    [InlineData("post", "refused", true, false)]
    [InlineData("ordinary", "refused", true, false)]
    [InlineData("ordinary", "confirmed", true, false)]
    [InlineData("ordinary", "confirmed", false, false)]
    public async Task TrackedPublicationPreservesRetrySourceAndDurableActivityOrder(string branch, string outcome, bool patched, bool revisioned = true)
    {
        WorkflowContext context = CreateMockContext();
        context.IsReplaying.Returns(true);
        context.IsPatched("memories-scoped-dedup-write-v1").Returns(patched);
        context.IsPatched("memories-confirm-compatibility-publication-v1").Returns(patched);
        context.IsPatched("memories-compatibility-duplicate-winner-v1").Returns(patched);
        context.IsPatched("memories-confirm-publication-before-success-v1").Returns(patched);
        context.IsPatched("memories-post-index-duplicate-confirmation-v1").Returns(true);
        context.IsPatched("memories-duplicate-published-winner-v1").Returns(true);
        const string unit = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        context.InstanceId.Returns(unit);
        var input = IngestionInputFactory.Create() with { SourceInventoryTracked = true, Revision = revisioned ? new(9, 1, 1) : null };
        var dapr = Substitute.For<Dapr.Client.DaprClient>();
        WorkflowPayloadStoreEntry? stored = null;
        dapr.SaveStateAsync("statestore", Arg.Any<string>(), Arg.Do<WorkflowPayloadStoreEntry>(entry => stored = entry),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(), cancellationToken: Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        dapr.GetStateAsync<WorkflowPayloadStoreEntry?>("statestore", Arg.Any<string>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => stored);
        dapr.DeleteStateAsync("statestore", Arg.Any<string>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => { stored = null; return Task.CompletedTask; });
        var payloads = new DaprWorkflowPayloadStore(dapr, Microsoft.Extensions.Options.Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System);
        byte[] source = "retry me"u8.ToArray();
        input = input with { ContentBytes = null, PayloadReference = await payloads.SaveAsync(input.TenantId, unit,
            WorkflowPayloadKind.SourceBytes, source, idSuffix: "source") };
        SetupHappyPathActivities(context, input);
        context.CallActivityAsync<bool>(nameof(CleanupWorkflowPayloadsActivity), Arg.Any<CleanupWorkflowPayloadsInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(call => new CleanupWorkflowPayloadsActivity(payloads).RunAsync(null!, call.Arg<CleanupWorkflowPayloadsInput>()));
        if (branch == "early")
        {
            context.CallActivityAsync<IdempotencyResult>(nameof(CheckIdempotencyActivity), Arg.Any<IdempotencyInput>(), Arg.Any<WorkflowTaskOptions>())
                .Returns(new IdempotencyResult(true, "winner"));
        }
        else if (branch == "post")
        {
            context.CallActivityAsync<DedupKeySaveResult>(nameof(SaveDedupKeyActivity), Arg.Any<DedupKeyInput>(), Arg.Any<WorkflowTaskOptions>())
                .Returns(DedupKeySaveResult.DuplicateExisting("winner"));
        }
        context.CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity), Arg.Any<SourceInventoryOutputInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ => outcome == "exception" ? Task.FromException<bool>(new InvalidOperationException("lost acknowledgement"))
                : Task.FromResult(outcome == "confirmed"));

        if (outcome == "confirmed")
        {
            (await new IngestionWorkflow().RunAsync(context, input)).Status.ShouldBe(MemoryUnitStatus.Indexed);
            stored.ShouldBeNull();
            var calls = context.ReceivedCalls().Where(call => call.GetMethodInfo().Name == "CallActivityAsync")
                .Select(call => (string)call.GetArguments()[0]!).ToList();
            int output = calls.IndexOf(nameof(RecordSourceInventoryOutputActivity));
            int success = calls.IndexOf(branch == "ordinary" ? nameof(RecordCaseActivityActivity) : nameof(CleanupWorkflowPayloadsActivity));
            output.ShouldBeGreaterThanOrEqualTo(0);
            success.ShouldBeGreaterThanOrEqualTo(0);
            (output < success).ShouldBe(patched);
        }
        else
        {
            await Should.ThrowAsync<InvalidOperationException>(() => new IngestionWorkflow().RunAsync(context, input));
            await context.Received(1).CallActivityAsync<bool>(nameof(PersistFailedUnitActivity),
                Arg.Is<FailedUnitInput>(failure => failure.SourcePayloadReference == input.PayloadReference && failure.MemoryUnitId == unit),
                Arg.Any<WorkflowTaskOptions>());
            (await payloads.ReadAsync(input.PayloadReference!, input.TenantId, unit, WorkflowPayloadKind.SourceBytes)).ShouldBe(source);
            await context.DidNotReceive().CallActivityAsync<bool>(nameof(RecordCaseActivityActivity),
                Arg.Is<CaseActivityInput>(item => item.EventType == CaseActivityEventType.MemoryUnitIngested));
        }

        if (branch != "ordinary" && !revisioned)
        {
            await context.Received(1).CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity),
                Arg.Is<SourceInventoryOutputInput>(output => output.MemoryUnitId == "winner" && output.RequirePublishedWinner == patched),
                Arg.Any<WorkflowTaskOptions>());
        }

        if (branch != "early")
        {
            await context.Received(1).CallActivityAsync<DedupKeySaveResult>(nameof(SaveDedupKeyActivity),
                Arg.Is<DedupKeyInput>(save => save.TenantId == (patched ? input.TenantId : null) && save.CaseId == (patched ? input.CaseId : null)),
                Arg.Any<WorkflowTaskOptions>());
        }

        string bucket = branch == "early" ? "queued" : "indexing";
        await context.Received(1).CallActivityAsync<bool>(nameof(UpdateCaseIngestionCounterActivity),
            Arg.Is<CounterTransitionInput>(item => item.PreviousStage == bucket && item.NextStage == "none"), Arg.Any<WorkflowTaskOptions>());
        foreach (string activity in new[] { nameof(CleanupSyntacticActivity), nameof(CleanupSemanticActivity), nameof(CleanupGraphActivity) })
        {
            await context.Received(branch == "post" ? 1 : 0).CallActivityAsync<bool>(activity, Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
        }
    }

    [Fact]
    public async Task RunAsync_HappyPath_ShouldCallAllActivitiesInOrder()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        List<string> callLog = [];
        SetupHappyPathActivities(context, input, callLog: callLog);
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.ShouldNotBeNull();
        result.Status.ShouldBe(MemoryUnitStatus.Indexed);
        result.MemoryUnitId.ShouldBe(TestGuid.ToString());
        result.WasDuplicate.ShouldBeFalse();
        result.ConsistencyNote.ShouldBeNull();
        callLog.ShouldBe(
        [
            nameof(CheckIdempotencyActivity),
            nameof(ValidateContentActivity),
            nameof(ExtractContentActivity),
            nameof(GenerateChunkEmbeddingsActivity),
            nameof(IndexSyntacticActivity),
            nameof(IndexSemanticChunksActivity),
            nameof(IndexGraphActivity),
            nameof(VerifyConsistencyActivity),
            nameof(SaveDedupKeyActivity),
            nameof(RecordCaseActivityActivity),
        ]);
    }

    [Fact]
    public async Task RunAsync_HappyPath_ShouldReturnIndexedStatusWithMemoryUnitId()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.Status.ShouldBe(MemoryUnitStatus.Indexed);
        result.MemoryUnitId.ShouldNotBeNullOrWhiteSpace();
        result.WasDuplicate.ShouldBeFalse();
        result.ConsistencyNote.ShouldBeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunAsync_WithClaimCheckedPayloads_ShouldScheduleSlimActivityPayloads(bool revisioned)
    {
        ProjectionRevision? revision = revisioned ? new(9_007_199_254_740_993L, 1, 1) : null;
        string memoryUnitId = TestGuid.ToString();
        WorkflowPayloadReference sourceReference = CreatePayloadReference(
            WorkflowPayloadKind.SourceBytes,
            memoryUnitId,
            "source",
            128);
        WorkflowPayloadReference extractedReference = CreatePayloadReference(
            WorkflowPayloadKind.ExtractedText,
            memoryUnitId,
            "extracted",
            24);
        WorkflowPayloadReference chunkTextReference = CreatePayloadReference(
            WorkflowPayloadKind.ChunkText,
            memoryUnitId,
            "chunk-text",
            12);
        WorkflowPayloadReference chunkVectorReference = CreatePayloadReference(
            WorkflowPayloadKind.ChunkVector,
            memoryUnitId,
            "chunk-vector",
            sizeof(float) * 3);
        IngestionInput input = IngestionInputFactory.Create() with
        {
            ContentBytes = null,
            PayloadReference = sourceReference,
            Revision = revision,
        };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.CallActivityAsync<ExtractionResult>(
                nameof(ExtractContentActivity), Arg.Any<ExtractionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ => Task.FromResult(new ExtractionResult(string.Empty, "abc123hash", new DateTimeOffset(TestTimestamp), extractedReference)));
        context.CallActivityAsync<ChunkEmbeddingBatchResult>(
                nameof(GenerateChunkEmbeddingsActivity), Arg.Any<EmbeddingInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ => Task.FromResult(new ChunkEmbeddingBatchResult
            {
                Chunks =
                [
                    new ChunkEmbeddingResult
                    {
                        Sequence = 0,
                        Text = string.Empty,
                        TextReference = chunkTextReference,
                        StartOffset = 0,
                        EndOffset = 12,
                        EstimatedTokens = 3,
                        Vector = [],
                        VectorReference = chunkVectorReference,
                    },
                ],
                Provider = "google:gemini-embedding-001",
                Model = "gemini-embedding-001",
                Dimensions = 3,
            }));
        context.CallActivityAsync<bool>(
                nameof(CleanupWorkflowPayloadsActivity),
                Arg.Any<CleanupWorkflowPayloadsInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        await context.Received().CallActivityAsync<ExtractionResult>(
            nameof(ExtractContentActivity),
            Arg.Is<ExtractionInput>(i =>
                i!.ContentBytes.Length == 0
                && i.PayloadReference == sourceReference
                && i.MemoryUnitId == memoryUnitId),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<ChunkEmbeddingBatchResult>(
            nameof(GenerateChunkEmbeddingsActivity),
            Arg.Is<EmbeddingInput>(i =>
                i!.ContentText == string.Empty
                && i.ContentReference == extractedReference),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<IndexResult>(
            nameof(IndexSyntacticActivity),
            Arg.Is<IndexInput>(i =>
                i!.Content == string.Empty
                && i.ContentReference == extractedReference
                && i.EmbeddingVector.Length == 0
                && i.EmbeddingVectorReference == chunkVectorReference
                && i.Revision == revision),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<IndexResult>(
            nameof(IndexSemanticChunksActivity),
            Arg.Is<SemanticChunkIndexInput>(i =>
                i!.Chunks[0].Text == string.Empty
                && i.Chunks[0].TextReference == chunkTextReference
                && i.Chunks[0].Vector.Length == 0
                && i.Chunks[0].VectorReference == chunkVectorReference
                && i.Revision == revision),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupWorkflowPayloadsActivity),
            Arg.Is<CleanupWorkflowPayloadsInput>(i =>
                i!.References.Contains(sourceReference)
                && i.References.Contains(extractedReference)
                && i.References.Contains(chunkTextReference)
                && i.References.Contains(chunkVectorReference)),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunAsync_EventStoreDedupInstanceId_PreservesIdentityAndClaimCheckOnReplay(bool canonicalPatchRecorded)
    {
        IngestionInput input = IngestionInputFactory.Create(tenantId: "a0123456789abcdefghj", caseId: "01ARZ3NDEKTSV4RRFFQ69G5FAV",
            sourceType: SourceType.Event, sourceUri: "event-1") with { Revision = canonicalPatchRecorded ? new(7, 1, 1) : null };
        string sourceOwner = DedupKeyBuilder.BuildKey(input.TenantId, input.CaseId, input.SourceUri);
        var dapr = NSubstitute.Substitute.For<Dapr.Client.DaprClient>();
        WorkflowPayloadStoreEntry? stored = null;
        dapr.SaveStateAsync("statestore", Arg.Any<string>(), Arg.Do<WorkflowPayloadStoreEntry>(entry => stored = entry),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(), cancellationToken: Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        dapr.GetStateAsync<WorkflowPayloadStoreEntry?>("statestore", Arg.Any<string>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => stored);
        var payloads = new DaprWorkflowPayloadStore(dapr, Microsoft.Extensions.Options.Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System);
        byte[] sourceBytes = "actual event source"u8.ToArray();
        input = input with { ContentBytes = null, PayloadReference = await payloads.SaveAsync(input.TenantId, sourceOwner,
            WorkflowPayloadKind.SourceBytes, sourceBytes, idSuffix: "source") };
        WorkflowContext Context(bool replaying)
        {
            WorkflowContext context = CreateMockContext();
            context.InstanceId.Returns(sourceOwner);
            context.IsReplaying.Returns(replaying);
            context.IsPatched("memories-canonical-independent-unit-id-v1").Returns(canonicalPatchRecorded);
            SetupHappyPathActivities(context, input);
            return context;
        }

        WorkflowContext context = Context(replaying: !canonicalPatchRecorded);
        IngestionResult result = await new IngestionWorkflow().RunAsync(context, input);
        WorkflowContext replay = Context(replaying: true);
        IngestionResult replayResult = await new IngestionWorkflow().RunAsync(replay, input);
        replayResult.MemoryUnitId.ShouldBe(result.MemoryUnitId);
        replayResult.MemoryUnitId.ShouldNotBe(sourceOwner);

        var promotion = context.ReceivedCalls().Where(call => call.GetMethodInfo().Name == "CallActivityAsync")
            .Select(call => call.GetArguments()).Single(arguments => arguments[0] as string == nameof(Hexalith.Memories.Server.DerivedStores.PromoteDerivedStoreSourceArtifactActivity))[1]
            as Hexalith.Memories.Server.DerivedStores.PromoteDerivedStoreSourceArtifactInput;
        promotion.ShouldNotBeNull();
        var database = NSubstitute.Substitute.For<StackExchange.Redis.IDatabase>();
        string? artifactJson = null;
        database.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<StackExchange.Redis.RedisKey[]>(),
            Arg.Do<StackExchange.Redis.RedisValue[]>(values => artifactJson = values[2].ToString()), Arg.Any<StackExchange.Redis.CommandFlags>())
            .Returns(StackExchange.Redis.RedisResult.Create((StackExchange.Redis.RedisValue)1L));
        var redis = NSubstitute.Substitute.For<StackExchange.Redis.IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(database);
        var artifactStore = new Hexalith.Memories.Server.DerivedStores.RedisDerivedStoreService(redis, redis, TimeProvider.System);
        await new Hexalith.Memories.Server.DerivedStores.PromoteDerivedStoreSourceArtifactActivity(payloads, artifactStore).RunAsync(null!, promotion);
        var artifact = System.Text.Json.JsonSerializer.Deserialize<Hexalith.Memories.Server.DerivedStores.DurableDerivedStoreSourceArtifact>(artifactJson!, MemoriesJsonContext.Options);
        artifact.ShouldNotBeNull();
        artifact.MemoryUnitId.ShouldBe(result.MemoryUnitId);
        artifact.SourceBytes.ShouldBe(sourceBytes);
        promotion.Revision.ShouldBe(input.Revision);
        artifact.Revision.ShouldBe(input.Revision);
        if (canonicalPatchRecorded)
        {
            artifact.ProjectionKey.ShouldBe($"sav1u{input.TenantId}u{input.CaseId}u{result.MemoryUnitId}u1u1");
        }
        CaseAndMemoryUnitIdentifierValidator.IsValid(result.MemoryUnitId).ShouldBe(canonicalPatchRecorded);
        if (!canonicalPatchRecorded)
        {
            result.MemoryUnitId.ShouldBe(TestGuid.ToString());
        }

        foreach (WorkflowContext run in new[] { context, replay })
        {
            await run.Received(1).CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity),
                Arg.Is<IndexInput>(index => index.MemoryUnitId == result.MemoryUnitId),
                Arg.Any<WorkflowTaskOptions>());
            await run.Received(1).CallActivityAsync<DedupKeySaveResult>(
                nameof(SaveDedupKeyActivity),
                Arg.Is<DedupKeyInput>(dedup => dedup.MemoryUnitId == result.MemoryUnitId),
                Arg.Any<WorkflowTaskOptions>());
        }
    }

    [Theory]
    [InlineData("01KPWY6F9QVEA2H6TT8Z1VJX6P")]
    [InlineData("owned-0123456789abcdef0123456789abcdef-dedup:legacy-instance")]
    public async Task RunAsync_EventWithStableInstanceId_ShouldReuseMemoryUnitId(string instanceId)
    {
        IngestionInput input = IngestionInputFactory.Create(sourceType: SourceType.Event, sourceUri: "event-1");
        WorkflowContext context = CreateMockContext();
        context.InstanceId.Returns(instanceId);
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.MemoryUnitId.ShouldBe(instanceId);
        await context.Received().CallActivityAsync<IndexResult>(
            nameof(IndexSyntacticActivity),
            Arg.Is<IndexInput>(index => index!.MemoryUnitId == instanceId),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<DedupKeySaveResult>(
            nameof(SaveDedupKeyActivity),
            Arg.Is<DedupKeyInput>(dedup => dedup!.MemoryUnitId == instanceId),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Theory]
    [InlineData("stable-output")]
    [InlineData("01KPWY6F9QVEA2H6TT8Z1VJX6P")]
    public async Task FailedRetryContextPreservesStableBusinessIdentityWithoutReusingTheWorkflowAttempt(string originalId)
    {
        IngestionInput input = IngestionInputFactory.Create(sourceType: SourceType.Event) with { FailedRetry = new("previous-workflow", originalId) };
        WorkflowContext context = CreateMockContext();
        context.InstanceId.Returns("retry-distinct-attempt");
        context.IsPatched("memories-canonical-independent-unit-id-v1").Returns(true);
        SetupHappyPathActivities(context, input);
        IngestionResult result = await new IngestionWorkflow().RunAsync(context, input);
        result.MemoryUnitId.ShouldBe(originalId);
        _ = context.DidNotReceive().NewGuid();
        await context.Received().CallActivityAsync<IndexResult>(nameof(IndexSyntacticActivity),
            Arg.Is<IndexInput>(index => index.MemoryUnitId == originalId), Arg.Any<WorkflowTaskOptions>());
    }

    // Story 18.6 — the core stability claim for the COMMON path. The two tests above only cover
    // SourceType.Event; docs/dev/memory-unit-id-stability.md §1 states that for ordinary file/url ingests
    // ResolveMemoryUnitId returns context.InstanceId, so the workflow instance id IS the MemoryUnitId. This
    // pins the file path every REST/file ingest actually takes — and that the id is reused verbatim (opaque,
    // not parsed/validated as a ULID), threading into both indexing and the permanent dedup write.
    [Fact]
    public async Task RunAsync_FileSource_WithStableInstanceId_ShouldReuseInstanceIdAsMemoryUnitId()
    {
        const string instanceId = "wf-file-instance-7";
        IngestionInput input = IngestionInputFactory.Create(sourceType: SourceType.File, sourceUri: "file:///doc.pdf");
        WorkflowContext context = CreateMockContext();
        context.InstanceId.Returns(instanceId);
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.MemoryUnitId.ShouldBe(instanceId);
        await context.Received().CallActivityAsync<IndexResult>(
            nameof(IndexSyntacticActivity),
            Arg.Is<IndexInput>(index => index!.MemoryUnitId == instanceId),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<DedupKeySaveResult>(
            nameof(SaveDedupKeyActivity),
            Arg.Is<DedupKeyInput>(dedup => dedup!.MemoryUnitId == instanceId),
            Arg.Any<WorkflowTaskOptions>());
    }

    // Story 18.6 — the `dedup:`-prefix regeneration is gated STRICTLY on SourceType.Event
    // (RequiresIndependentMemoryUnitId). The SAME dedup:-prefixed instance id that forces an independent id
    // for an Event source (RunAsync_EventStoreDedupInstanceId_ShouldGenerateIndependentMemoryUnitId) must be
    // REUSED verbatim for a file/url source. Broadening the regeneration to all source types would silently
    // change file/url ids and break the workflow-id == memory-id stability the Story 18.5 lookup relies on.
    [Fact]
    public async Task RunAsync_NonEventSourceWithDedupPrefixedInstanceId_ShouldReuseInstanceId()
    {
        const string dedupInstanceId = "dedup:tenant-1:case-1:abc123";
        IngestionInput input = IngestionInputFactory.Create(sourceType: SourceType.File, sourceUri: "file:///doc.pdf");
        WorkflowContext context = CreateMockContext();
        context.InstanceId.Returns(dedupInstanceId);
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.MemoryUnitId.ShouldBe(dedupInstanceId);
        result.MemoryUnitId.ShouldNotBe(TestGuid.ToString());
        await context.Received().CallActivityAsync<DedupKeySaveResult>(
            nameof(SaveDedupKeyActivity),
            Arg.Is<DedupKeyInput>(dedup => dedup!.MemoryUnitId == dedupInstanceId),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_FanOut_ShouldCallAllThreeIndexingActivities()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        List<string> callLog = [];
        SetupPreIndexActivities(context, input, callLog);

        TaskCompletionSource<IndexResult> syntacticTask = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<IndexResult> semanticTask = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<IndexResult> graphTask = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> allIndexTasksScheduled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int scheduledCount = 0;

        Task<IndexResult> RegisterIndexTask(string activityName, Task<IndexResult> task)
        {
            callLog.Add(activityName);
            if (Interlocked.Increment(ref scheduledCount) == 3)
            {
                allIndexTasksScheduled.TrySetResult(true);
            }

            return task;
        }

        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ => RegisterIndexTask(nameof(IndexSyntacticActivity), syntacticTask.Task));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ => RegisterIndexTask(nameof(IndexSemanticChunksActivity), semanticTask.Task));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ => RegisterIndexTask(nameof(IndexGraphActivity), graphTask.Task));
        context.CallActivityAsync<ConsistencyResult>(
                nameof(VerifyConsistencyActivity), Arg.Any<ConsistencyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog.Add(nameof(VerifyConsistencyActivity));
                return Task.FromResult(new ConsistencyResult(true, true, true));
            });
        string muId = TestGuid.ToString();
        context.CallActivityAsync<DedupKeySaveResult>(
                nameof(SaveDedupKeyActivity), Arg.Any<DedupKeyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog.Add(nameof(SaveDedupKeyActivity));
                return Task.FromResult(DedupKeySaveResult.Saved(muId));
            });

        IngestionWorkflow workflow = new();

        Task<IngestionResult> runTask = workflow.RunAsync(context, input);

        await allIndexTasksScheduled.Task.WaitAsync(TimeSpan.FromSeconds(1));

        callLog.ShouldContain(nameof(IndexSyntacticActivity));
        callLog.ShouldContain(nameof(IndexSemanticChunksActivity));
        callLog.ShouldContain(nameof(IndexGraphActivity));
        callLog.ShouldNotContain(nameof(VerifyConsistencyActivity));

        syntacticTask.SetResult(new IndexResult("syntactic", TestGuid.ToString(), input.TenantId));
        semanticTask.SetResult(new IndexResult("semantic", TestGuid.ToString(), input.TenantId));
        graphTask.SetResult(new IndexResult("graph", TestGuid.ToString(), input.TenantId));

        IngestionResult result = await runTask;

        await context.Received().CallActivityAsync<IndexResult>(
            nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<IndexResult>(
            nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<IndexResult>(
            nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>());
        result.Status.ShouldBe(MemoryUnitStatus.Indexed);
    }

    // --- AC2: Consistency verification ---

    [Fact]
    public async Task RunAsync_AllBackendsPresent_ShouldReturnNullConsistencyNote()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.ConsistencyNote.ShouldBeNull();
    }

    [Fact]
    public async Task RunAsync_MissingBackend_ShouldReturnConsistencyNote()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input,
            consistency: new ConsistencyResult(true, true, false));
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.Status.ShouldBe(MemoryUnitStatus.Indexed);
        result.ConsistencyNote.ShouldNotBeNull();
        result.ConsistencyNote.ShouldContain("graph");
    }

    // --- AC3: Saga compensation ---

    [Fact]
    public async Task RunAsync_SemanticFails_ShouldOnlyCleanupCompletedBackends()
    {
        IngestionInput input = IngestionInputFactory.Create() with { Revision = new(7, 1, 1) };
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        // Syntactic succeeds, semantic fails (faulted task), graph succeeds
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("Semantic indexing failed")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", TestGuid.ToString(), input.TenantId));

        // Compensation activities
        context.CallActivityAsync<bool>(nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);

        IngestionWorkflow workflow = new();

        await Should.ThrowAsync<InvalidOperationException>(
            () => workflow.RunAsync(context, input));

        // Syntactic and Graph were cleaned up, Semantic was NOT
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupSyntacticActivity),
            Arg.Is<CleanupInput>(cleanup => cleanup!.Revision == input.Revision && cleanup.CaseId == input.CaseId),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupGraphActivity),
            Arg.Is<CleanupInput>(cleanup => cleanup!.Revision == input.Revision && cleanup.CaseId == input.CaseId),
            Arg.Any<WorkflowTaskOptions>());
        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(CleanupSemanticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_AllIndexingFails_ShouldNotCallAnyCleanup()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        // All three fail (faulted tasks)
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("Syntactic failed")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("Semantic failed")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("Graph failed")));

        IngestionWorkflow workflow = new();

        await Should.ThrowAsync<InvalidOperationException>(
            () => workflow.RunAsync(context, input));

        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(CleanupSemanticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_CleanupFailure_ShouldStillAttemptRemainingCleanup()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("Semantic indexing failed")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", TestGuid.ToString(), input.TenantId));

        context.CallActivityAsync<bool>(
                nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<bool>(new InvalidOperationException("Cleanup failed")));
        context.CallActivityAsync<bool>(
                nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);

        IngestionWorkflow workflow = new();

        await Should.ThrowAsync<InvalidOperationException>(
            () => workflow.RunAsync(context, input));

        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_IndexingFailure_ShouldAttachFailureDetails()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("Semantic indexing failed")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", TestGuid.ToString(), input.TenantId));

        context.CallActivityAsync<bool>(
                nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);

        IngestionWorkflow workflow = new();

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => workflow.RunAsync(context, input));

        ex.Data[nameof(FailureDetails)].ShouldBeOfType<FailureDetails>();
        FailureDetails details = (FailureDetails)ex.Data[nameof(FailureDetails)]!;
        details.Stage.ShouldBe("indexing");
        details.ErrorCode.ShouldBe(nameof(InvalidOperationException));
        details.RetryCount.ShouldBe(5);
        ex.Data[nameof(MemoryUnitStatus)].ShouldBe(MemoryUnitStatus.Failed);
        ex.Data["MemoryUnitId"].ShouldBe(TestGuid.ToString());
    }

    [Fact]
    public async Task RunAsync_IndexingFailure_ShouldPopulateErrorMessageAndLastRetryAt()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("Provider returned 500 Internal Server Error")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<bool>(
                nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);

        IngestionWorkflow workflow = new();

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => workflow.RunAsync(context, input));

        FailureDetails details = (FailureDetails)ex.Data[nameof(FailureDetails)]!;
        details.ErrorMessage.ShouldBe("Provider returned 500 Internal Server Error");
        details.LastRetryAt.ShouldBe(new DateTimeOffset(TestTimestamp, TimeSpan.Zero));
    }

    [Fact]
    public async Task RunAsync_IndexingFailure_LongMessage_ShouldTruncateAt1024Chars()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        string longMessage = new('X', 2000);
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException(longMessage)));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<bool>(
                nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);

        IngestionWorkflow workflow = new();

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => workflow.RunAsync(context, input));

        FailureDetails details = (FailureDetails)ex.Data[nameof(FailureDetails)]!;
        details.ErrorMessage.ShouldNotBeNull();
        details.ErrorMessage!.Length.ShouldBe(1024);
    }

    [Fact]
    public async Task RunAsync_UrlFetchFailure_ShouldPreserveUrlFetchErrorCode()
    {
        IngestionInput input = IngestionInputFactory.Create(sourceType: SourceType.Url, sourceUri: "https://example.com/doc", contentBytes: null);
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);
        context.CallActivityAsync<UrlFetchResult>(
                nameof(FetchUrlActivity), Arg.Any<FetchUrlInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<UrlFetchResult>(new UrlFetchException("URL_TIMEOUT", "URL fetch timed out after 30s.")));

        IngestionWorkflow workflow = new();

        UrlFetchException ex = await Should.ThrowAsync<UrlFetchException>(
            () => workflow.RunAsync(context, input));

        FailureDetails details = (FailureDetails)ex.Data[nameof(FailureDetails)]!;
        details.Stage.ShouldBe("fetching");
        details.ErrorCode.ShouldBe("URL_TIMEOUT");
        details.RetryCount.ShouldBe(5);
    }

    [Theory]
    [InlineData("success")]
    [InlineData("duplicate")]
    [InlineData("failure")]
    public async Task SignedUrlIsAbsentFromWorkflowLogs(string outcome)
    {
        IngestionInput input = IngestionInputFactory.Create(sourceType: SourceType.Url, sourceUri: SignedUrlLogAssertions.Url)
            with { ContentBytes = null };
        WorkflowContext context = CreateMockContext();
        using CapturingAuditLoggerProvider logs = new();
        context.CreateReplaySafeLogger<IngestionWorkflow>().Returns(logs.CreateLogger(nameof(IngestionWorkflow)));
        SetupHappyPathActivities(context, input);
        context.CallActivityAsync<IdempotencyResult>(nameof(CheckIdempotencyActivity),
                Arg.Is<IdempotencyInput>(i => i.SourceUri == input.SourceUri && i.TenantId == input.TenantId && i.CaseId == input.CaseId),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(outcome == "duplicate" ? new IdempotencyResult(true, "existing-unit") : new IdempotencyResult(false, null));
        context.CallActivityAsync<UrlFetchResult>(nameof(FetchUrlActivity), Arg.Any<FetchUrlInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(outcome == "failure"
                ? Task.FromException<UrlFetchResult>(new UrlFetchException("URL_NETWORK_ERROR", "Failure fetching " + input.SourceUri))
                : Task.FromResult(new UrlFetchResult([1], "text/plain", 1, input.SourceUri, 200)));

        IngestionWorkflow workflow = new();
        if (outcome == "failure")
        {
            await Should.ThrowAsync<UrlFetchException>(() => workflow.RunAsync(context, input));
            logs.Captures.ShouldContain(log => log.Level == LogLevel.Error && log.Message.Contains("fetching"));
        }
        else
        {
            IngestionResult result = await workflow.RunAsync(context, input);
            result.Status.ShouldBe(MemoryUnitStatus.Indexed);
            result.WasDuplicate.ShouldBe(outcome == "duplicate");
            logs.Captures.ShouldContain(log => log.Message.Contains(result.MemoryUnitId));
        }

        logs.Captures.ShouldProtectSource();
    }

    // --- AC: Activity recording resilience ---

    [Fact]
    public async Task RunAsync_ActivityRecordingFailure_ShouldStillSucceed()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);

        // Override: activity recording throws
        context.CallActivityAsync<bool>(
                nameof(RecordCaseActivityActivity), Arg.Any<CaseActivityInput>())
            .Returns(Task.FromException<bool>(new RedisConnectionException(ConnectionFailureType.UnableToConnect, StackExchange.Redis.CommandFlags.None, "Connection refused")));

        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.Status.ShouldBe(MemoryUnitStatus.Indexed);
        result.WasDuplicate.ShouldBeFalse();
    }

    [Fact]
    public async Task RunAsync_IndexingFailsAndActivityRecordingFails_ShouldPropagateOriginalException()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        // Indexing fails
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("Semantic indexing failed")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", TestGuid.ToString(), input.TenantId));

        // Compensation
        context.CallActivityAsync<bool>(nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);

        // Activity recording also fails
        context.CallActivityAsync<bool>(
                nameof(RecordCaseActivityActivity), Arg.Any<CaseActivityInput>())
            .Returns(Task.FromException<bool>(new RedisConnectionException(ConnectionFailureType.UnableToConnect, StackExchange.Redis.CommandFlags.None, "Redis down")));

        IngestionWorkflow workflow = new();

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => workflow.RunAsync(context, input));

        // Original exception propagates, not the activity recording one
        ex.Message.ShouldBe("Semantic indexing failed");
    }

    // --- AC4: Provenance tracking ---

    [Fact]
    public async Task RunAsync_ShouldSetIngestedAtFromWorkflowContext()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.IngestedAt.UtcDateTime.ShouldBe(TestTimestamp);
    }

    // Story 5.5 AC6 / FR70 — unit-level fallback for the FR70 golden-path integration test
    // (per Task 6.1 integration-tests deferral pattern): asserts that the ingestion workflow
    // threads EmbeddingResult.Model through to IndexInput.EmbeddingModel so IndexSyntacticActivity
    // can persist it to Redis.
    [Fact]
    public async Task RunAsync_ShouldPropagateEmbeddingModelFromEmbeddingResultToIndexInput()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        await context.Received().CallActivityAsync<IndexResult>(
            nameof(IndexSyntacticActivity),
            Arg.Is<IndexInput>(i => i!.EmbeddingModel == "gemini-embedding-001"),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_WhenEmbeddingResultModelMissing_ShouldDeriveModelFromCompoundProvider()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.CallActivityAsync<ChunkEmbeddingBatchResult>(
                nameof(GenerateChunkEmbeddingsActivity), Arg.Any<EmbeddingInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ => Task.FromResult(new ChunkEmbeddingBatchResult
            {
                Chunks =
                [
                    new ChunkEmbeddingResult
                    {
                        Sequence = 0,
                        Text = "Extracted text content",
                        StartOffset = 0,
                        EndOffset = "Extracted text content".Length,
                        EstimatedTokens = 5,
                        Vector = [0.1f, 0.2f, 0.3f],
                    },
                ],
                Provider = "google:gemini-embedding-001",
                Model = string.Empty,
                Dimensions = 3,
            }));
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        await context.Received().CallActivityAsync<IndexResult>(
            nameof(IndexSyntacticActivity),
            Arg.Is<IndexInput>(i => i!.EmbeddingModel == "gemini-embedding-001"),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_AbsoluteDeadlineFromDaprWireTypeSchedulesTheExactTimer()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        DateTime deadline = TestTimestamp.AddHours(2).AddMilliseconds(125);
        context.CreateTimer(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        WorkflowTaskFailedException serializedFailure = new(
            "activity failed",
            new WorkflowTaskFailureDetails(typeof(EmbeddingRateLimitException).FullName!,
                EmbeddingRateLimitRetryAfter.FormatDeadline(new DateTimeOffset(deadline, TimeSpan.Zero)), string.Empty));
        context.CallActivityAsync<ChunkEmbeddingBatchResult>(nameof(GenerateChunkEmbeddingsActivity),
                Arg.Any<EmbeddingInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<ChunkEmbeddingBatchResult>(serializedFailure), Task.FromResult(CreateChunkEmbeddingResult()));

        IngestionResult result = await new IngestionWorkflow().RunAsync(context, input);

        result.Status.ShouldBe(MemoryUnitStatus.Indexed);
        await context.Received(1).CreateTimer(deadline, CancellationToken.None);
        await context.DidNotReceive().CreateTimer(Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RunAsync_RawEmbeddingProvider429_ShouldScheduleDurableTimerAndRetryActivity()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        WorkflowTaskFailedException rateLimitFailure = CreateProviderRateLimitFailure(90);
        ChunkEmbeddingBatchResult success = CreateChunkEmbeddingResult();
        context.CallActivityAsync<ChunkEmbeddingBatchResult>(
                nameof(GenerateChunkEmbeddingsActivity),
                Arg.Any<EmbeddingInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<ChunkEmbeddingBatchResult>(rateLimitFailure), Task.FromResult(success));
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.Status.ShouldBe(MemoryUnitStatus.Indexed);
        await context.Received(2).CallActivityAsync<ChunkEmbeddingBatchResult>(
            nameof(GenerateChunkEmbeddingsActivity),
            Arg.Any<EmbeddingInput>(),
            Arg.Is<WorkflowTaskOptions>(options => options!.RetryPolicy == null));
        await context.Received(1).CreateTimer(TimeSpan.FromSeconds(90), CancellationToken.None);
        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(PersistFailedUnitActivity),
            Arg.Any<FailedUnitInput>(),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunAsync_RawEmbeddingNonProviderRateLimitFailure_ShouldPersistFailedUnitWithoutDurableProviderTimer(bool patched)
    {
        IngestionSettings settings = new()
        {
            RetryPolicies = new(StringComparer.Ordinal)
            {
                [nameof(GenerateChunkEmbeddingsActivity)] = new ActivityRetryPolicy { MaxAttempts = 1 },
            },
        };
        IngestionInput input = IngestionInputFactory.Create() with
        {
            FailedRetry = new("prior", "original"),
            WorkflowConfiguration = IngestionWorkflowConfigurationCapture.Create(
                settings,
                new NaturalLanguageDescriptionOptions()),
        };
        WorkflowContext context = CreateMockContext();
        context.IsPatched("memories-failed-unit-lineage-v1").Returns(patched);
        SetupPreIndexActivities(context, input);
        WorkflowTaskFailedException localRateLimitFailure = new(
            "activity failed",
            new WorkflowTaskFailureDetails(
                typeof(EmbeddingRateLimitException).AssemblyQualifiedName!,
                "Embedding rate limit exceeded for tenant 'test-tenant'.",
                string.Empty));
        context.CallActivityAsync<ChunkEmbeddingBatchResult>(
                nameof(GenerateChunkEmbeddingsActivity),
                Arg.Any<EmbeddingInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<ChunkEmbeddingBatchResult>(localRateLimitFailure));
        context.CallActivityAsync<bool>(
                nameof(PersistFailedUnitActivity),
                Arg.Any<FailedUnitInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        IngestionWorkflow workflow = new();

        WorkflowTaskFailedException ex = await Should.ThrowAsync<WorkflowTaskFailedException>(
            () => workflow.RunAsync(context, input));

        ex.ShouldBeSameAs(localRateLimitFailure);
        await context.DidNotReceive().CreateTimer(Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        await context.Received().CallActivityAsync<bool>(
            nameof(PersistFailedUnitActivity),
            Arg.Is<FailedUnitInput>(f => f!.Stage == "embedding" && f.MemoryUnitId == "original"
                && f.WorkflowInstanceId == (patched ? context.InstanceId : null)
                && f.PreviousWorkflowInstanceId == (patched ? "prior" : null)),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_RawEmbeddingProvider429BeyondDurableLimit_ShouldFailThroughExistingFailedUnitPath()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);
        WorkflowTaskFailedException rateLimitFailure = CreateProviderRateLimitFailure(30);
        context.CallActivityAsync<ChunkEmbeddingBatchResult>(
                nameof(GenerateChunkEmbeddingsActivity),
                Arg.Any<EmbeddingInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(
                Task.FromException<ChunkEmbeddingBatchResult>(rateLimitFailure),
                Task.FromException<ChunkEmbeddingBatchResult>(rateLimitFailure),
                Task.FromException<ChunkEmbeddingBatchResult>(rateLimitFailure),
                Task.FromException<ChunkEmbeddingBatchResult>(rateLimitFailure),
                Task.FromException<ChunkEmbeddingBatchResult>(rateLimitFailure),
                Task.FromException<ChunkEmbeddingBatchResult>(rateLimitFailure));
        context.CallActivityAsync<bool>(
                nameof(PersistFailedUnitActivity),
                Arg.Any<FailedUnitInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        IngestionWorkflow workflow = new();

        WorkflowTaskFailedException ex = await Should.ThrowAsync<WorkflowTaskFailedException>(
            () => workflow.RunAsync(context, input));

        ex.ShouldBeSameAs(rateLimitFailure);
        await context.Received(5).CreateTimer(TimeSpan.FromSeconds(30), CancellationToken.None);
        await context.Received(6).CallActivityAsync<ChunkEmbeddingBatchResult>(
            nameof(GenerateChunkEmbeddingsActivity),
            Arg.Any<EmbeddingInput>(),
            Arg.Is<WorkflowTaskOptions>(options => options!.RetryPolicy == null));
        await context.Received().CallActivityAsync<bool>(
            nameof(PersistFailedUnitActivity),
            Arg.Is<FailedUnitInput>(f => f!.Stage == "embedding"),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_ShouldPropagateProvenanceToIndexActivities()
    {
        IngestionInput input = IngestionInputFactory.Create(ingestedBy: "reviewer@example.com");
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        await context.Received().CallActivityAsync<IndexResult>(
            nameof(IndexGraphActivity),
            Arg.Is<IndexInput>(i =>
                i!.IngestedBy == input.IngestedBy &&
                i.IngestedAt == new DateTimeOffset(TestTimestamp, TimeSpan.Zero)),
            Arg.Any<WorkflowTaskOptions>());
    }

    // --- AC6: Duplicate detection ---

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task EarlyRevisionedDuplicateRequiresPublishedWinner(bool confirmed, bool patched)
    {
        IngestionInput input = IngestionInputFactory.Create() with { SourceInventoryTracked = true, Revision = new(9, 1, 1) };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.IsPatched("memories-duplicate-published-winner-v1").Returns(patched);
        context.CallActivityAsync<IdempotencyResult>(nameof(CheckIdempotencyActivity), Arg.Any<IdempotencyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IdempotencyResult(true, "winner"));
        context.CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity), Arg.Any<SourceInventoryOutputInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(confirmed);
        if (confirmed)
        {
            (await new IngestionWorkflow().RunAsync(context, input)).WasDuplicate.ShouldBeTrue();
        }
        else
        {
            (await Should.ThrowAsync<InvalidOperationException>(() => new IngestionWorkflow().RunAsync(context, input)))
                .Message.ShouldBe("source-publication-ownership-lost");
        }

        await context.Received(1).CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity),
            Arg.Is<SourceInventoryOutputInput>(item => item.MemoryUnitId == "winner" && item.Revision == null && item.RequirePublishedWinner == patched),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_DuplicateSource_ShouldReturnEarlyWithExistingId()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();

        // CheckIdempotency returns duplicate
        context.CallActivityAsync<IdempotencyResult>(
                nameof(CheckIdempotencyActivity), Arg.Any<IdempotencyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IdempotencyResult(true, "mu-existing"));

        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.WasDuplicate.ShouldBeTrue();
        result.MemoryUnitId.ShouldBe("mu-existing");
        result.Status.ShouldBe(MemoryUnitStatus.Indexed);

        // Validate and Extract should NOT have been called
        await context.DidNotReceive().CallActivityAsync<ValidateResult>(
            nameof(ValidateContentActivity), Arg.Any<IngestionInput>());
        await context.DidNotReceive().CallActivityAsync<ExtractionResult>(
            nameof(ExtractContentActivity), Arg.Any<ExtractionInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_DuplicateClaimCheckedSource_ShouldCleanupInputPayloadReference()
    {
        string memoryUnitId = TestGuid.ToString();
        WorkflowPayloadReference sourceReference = CreatePayloadReference(
            WorkflowPayloadKind.SourceBytes,
            memoryUnitId,
            "source",
            128);
        IngestionInput input = IngestionInputFactory.Create() with
        {
            ContentBytes = null,
            PayloadReference = sourceReference,
        };
        WorkflowContext context = CreateMockContext();
        context.CallActivityAsync<IdempotencyResult>(
                nameof(CheckIdempotencyActivity), Arg.Any<IdempotencyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IdempotencyResult(true, "mu-existing"));
        context.CallActivityAsync<bool>(
                nameof(CleanupWorkflowPayloadsActivity),
                Arg.Any<CleanupWorkflowPayloadsInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.WasDuplicate.ShouldBeTrue();
        result.MemoryUnitId.ShouldBe("mu-existing");
        await context.Received(1).CallActivityAsync<bool>(
            nameof(CleanupWorkflowPayloadsActivity),
            Arg.Is<CleanupWorkflowPayloadsInput>(i =>
                i!.TenantId == input.TenantId
                && i.MemoryUnitId == memoryUnitId
                && i.References.Count == 1
                && i.References[0] == sourceReference),
            Arg.Any<WorkflowTaskOptions>());
        await context.DidNotReceive().CallActivityAsync<ValidateResult>(
            nameof(ValidateContentActivity), Arg.Any<IngestionInput>());
    }

    // Story 18.4 — explicit idempotency token threads into the dedup check and augments the permanent record.
    [Fact]
    public async Task RunAsync_WithIdempotencyToken_ShouldPassTokenIntoIdempotencyInput()
    {
        IngestionInput input = IngestionInputFactory.Create() with { IdempotencyToken = "idem-xyz" };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        await context.Received().CallActivityAsync<IdempotencyResult>(
            nameof(CheckIdempotencyActivity),
            Arg.Is<IdempotencyInput>(i => i!.IdempotencyToken == "idem-xyz"),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_TokenKeyedDuplicate_ShouldShortCircuitWithSameId()
    {
        IngestionInput input = IngestionInputFactory.Create() with { IdempotencyToken = "idem-xyz" };
        WorkflowContext context = CreateMockContext();

        context.CallActivityAsync<IdempotencyResult>(
                nameof(CheckIdempotencyActivity), Arg.Any<IdempotencyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IdempotencyResult(true, "mu-existing"));

        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        result.WasDuplicate.ShouldBeTrue();
        result.MemoryUnitId.ShouldBe("mu-existing");
        // No second unit: validation/extraction never ran.
        await context.DidNotReceive().CallActivityAsync<ValidateResult>(
            nameof(ValidateContentActivity), Arg.Any<IngestionInput>());
    }

    [Fact]
    public async Task RunAsync_SuccessfulIngestionWithToken_ShouldPersistBothSourceUriAndTokenDedupRecords()
    {
        IngestionInput input = IngestionInputFactory.Create() with { IdempotencyToken = "idem-xyz" };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        string sourceKey = DedupKeyBuilder.BuildKey(input.TenantId, input.CaseId, input.SourceUri);
        string tokenKey = DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, "idem-xyz");

        // Augment, not replace: the sourceUri permanent record (18.5/18.6) AND a token-keyed record, both
        // pointing at the SAME MemoryUnitId.
        await context.Received(1).CallActivityAsync<DedupKeySaveResult>(
            nameof(SaveDedupKeyActivity),
            Arg.Is<DedupKeyInput>(d => d!.DedupKey == sourceKey && d.MemoryUnitId == TestGuid.ToString()),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received(1).CallActivityAsync<DedupKeySaveResult>(
            nameof(SaveDedupKeyActivity),
            Arg.Is<DedupKeyInput>(d => d!.DedupKey == tokenKey && d.MemoryUnitId == TestGuid.ToString()),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_UrlIngestionWithToken_ShouldEncodeScopedTokenAndSaveUrlScopedDedupKey()
    {
        IngestionInput input = IngestionInputFactory.Create(
            sourceUri: "https://example.com/article",
            contentBytes: null,
            sourceType: SourceType.Url) with
        {
            IdempotencyToken = "url-tok-1",
        };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        byte[] fetchedHtml = Encoding.UTF8.GetBytes("fetched html");
        context.CallActivityAsync<UrlFetchResult>(
                nameof(FetchUrlActivity),
                Arg.Any<FetchUrlInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(new UrlFetchResult(
                fetchedHtml,
                "text/html",
                fetchedHtml.LongLength,
                "https://example.com/article",
                200));
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        string expectedEncoded = DedupKeyBuilder.EncodeScopedToken("ingest-url", "url-tok-1");
        string expectedUrlTokenKey = DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, "ingest-url", "url-tok-1");
        await context.Received(1).CallActivityAsync<IdempotencyResult>(
            nameof(CheckIdempotencyActivity),
            Arg.Is<IdempotencyInput>(i => i!.IdempotencyToken == expectedEncoded),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received(1).CallActivityAsync<DedupKeySaveResult>(
            nameof(SaveDedupKeyActivity),
            Arg.Is<DedupKeyInput>(d => d!.DedupKey == expectedUrlTokenKey && d.MemoryUnitId == TestGuid.ToString()),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_RefreshIngestionWithToken_ShouldPassRefreshFlagAndUnwrappedTokenToCheckIdempotency()
    {
        IngestionInput input = IngestionInputFactory.Create(sourceUri: "file:///refresh-doc.txt") with
        {
            IdempotencyToken = "refresh-tok-1",
            RefreshExistingSource = true,
            SourceRevisionNumber = 2,
            ExpectedMemoryUnitId = "mu-prior",
            RefreshIdentityDigest = "digest-v2",
        };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.CallActivityAsync<bool>(
                nameof(PublishRefreshActivity),
                Arg.Any<RefreshPublicationInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        string expectedEncoded = DedupKeyBuilder.EncodeScopedToken("ingest-refresh", "refresh-tok-1");
        expectedEncoded.ShouldBe("refresh-tok-1");
        await context.Received(1).CallActivityAsync<IdempotencyResult>(
            nameof(CheckIdempotencyActivity),
            Arg.Is<IdempotencyInput>(i => i!.IdempotencyToken == expectedEncoded && i.RefreshExistingSource),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_SuccessfulIngestionWithoutToken_ShouldPersistOnlySourceUriDedupRecord()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        // No token ⇒ exactly one SaveDedupKey call (sourceUri natural key) — behavior unchanged.
        await context.Received(1).CallActivityAsync<DedupKeySaveResult>(
            nameof(SaveDedupKeyActivity), Arg.Any<DedupKeyInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task PostIndexDuplicateRequiresConfirmedWinnerForNewRevisionedHistories(bool confirmed, bool patched)
    {
        IngestionInput input = IngestionInputFactory.Create() with { SourceInventoryTracked = true, Revision = new(9, 1, 1) };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.IsPatched("memories-post-index-duplicate-confirmation-v1").Returns(patched);
        context.IsPatched("memories-duplicate-published-winner-v1").Returns(patched);
        context.CallActivityAsync<DedupKeySaveResult>(nameof(SaveDedupKeyActivity), Arg.Any<DedupKeyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(DedupKeySaveResult.DuplicateExisting("mu-winner"));
        context.CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity), Arg.Any<SourceInventoryOutputInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(confirmed);
        if (!confirmed && patched)
        {
            (await Should.ThrowAsync<InvalidOperationException>(() => new IngestionWorkflow().RunAsync(context, input)))
                .Message.ShouldBe("source-publication-ownership-lost");
        }
        else
        {
            IngestionResult result = await new IngestionWorkflow().RunAsync(context, input);
            result.WasDuplicate.ShouldBeTrue();
            result.MemoryUnitId.ShouldBe("mu-winner");
            result.Status.ShouldBe(MemoryUnitStatus.Indexed);
        }

        await context.Received(1).CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity),
            Arg.Is<SourceInventoryOutputInput>(item => item.MemoryUnitId == "mu-winner" && item.Revision == null && item.RequirePublishedWinner == patched), Arg.Any<WorkflowTaskOptions>());
        await context.Received(1).CallActivityAsync<bool>(nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
        if (!confirmed && patched) { context.Received(1).SetCustomStatus("failed"); }
    }

    [Fact]
    public async Task RunAsync_SourceDedupLosesAfterIndexing_ShouldCompensateAndReturnDuplicate()
    {
        IngestionInput input = IngestionInputFactory.Create(sourceUri: "file:///same-source.pdf") with { SourceInventoryTracked = true };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.CallActivityAsync<DedupKeySaveResult>(
                nameof(SaveDedupKeyActivity),
                Arg.Any<DedupKeyInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(DedupKeySaveResult.DuplicateExisting("mu-winner"));
        context.CallActivityAsync<bool>(nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(CleanupSemanticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        await context.Received(1).CallActivityAsync<bool>(nameof(RecordSourceInventoryCandidateActivity),
            Arg.Is<SourceInventoryOutputInput>(item => item.MemoryUnitId == TestGuid.ToString() && item.SourceUri == input.SourceUri), Arg.Any<WorkflowTaskOptions>());
        await context.Received(1).CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity),
            Arg.Is<SourceInventoryOutputInput>(item => item.MemoryUnitId == "mu-winner" && item.SourceUri == input.SourceUri), Arg.Any<WorkflowTaskOptions>());
        result.WasDuplicate.ShouldBeTrue();
        result.MemoryUnitId.ShouldBe("mu-winner");
        result.Status.ShouldBe(MemoryUnitStatus.Indexed);
        result.NaturalLanguageEmbeddingStatus.ShouldBe(NaturalLanguageEmbeddingStatus.NotApplicable);
        context.Received().SetCustomStatus("duplicate");
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupSyntacticActivity), Arg.Is<CleanupInput>(i => i!.MemoryUnitId == TestGuid.ToString()), Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupSemanticActivity), Arg.Is<CleanupInput>(i => i!.MemoryUnitId == TestGuid.ToString()), Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupGraphActivity), Arg.Is<CleanupInput>(i => i!.MemoryUnitId == TestGuid.ToString()), Arg.Any<WorkflowTaskOptions>());
        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(PersistFailedUnitActivity), Arg.Any<FailedUnitInput>(), Arg.Any<WorkflowTaskOptions>());
        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(RecordCaseActivityActivity),
            Arg.Is<CaseActivityInput>(i => i!.EventType == CaseActivityEventType.MemoryUnitIngested));
    }

    [Fact]
    public async Task RunAsync_TokenDedupLosesAfterSourceSave_ShouldReleaseLoserSourceKeyAndReturnDuplicate()
    {
        IngestionInput input = IngestionInputFactory.Create(sourceUri: "file:///different-source.pdf") with
        {
            IdempotencyToken = "idem-shared",
            SourceInventoryTracked = true,
        };
        string sourceKey = DedupKeyBuilder.BuildKey(input.TenantId, input.CaseId, input.SourceUri);
        string tokenKey = DedupKeyBuilder.BuildTokenKey(input.TenantId, input.CaseId, "idem-shared");
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.CallActivityAsync<DedupKeySaveResult>(
                nameof(SaveDedupKeyActivity),
                Arg.Is<DedupKeyInput>(i => i!.DedupKey == sourceKey),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(DedupKeySaveResult.Saved(TestGuid.ToString()));
        context.CallActivityAsync<DedupKeySaveResult>(
                nameof(SaveDedupKeyActivity),
                Arg.Is<DedupKeyInput>(i => i!.DedupKey == tokenKey),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(DedupKeySaveResult.DuplicateExisting("mu-token-winner"));
        context.CallActivityAsync<bool>(nameof(ReleaseDedupKeyIfOwnedActivity), Arg.Any<DedupKeyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(CleanupSemanticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        IngestionWorkflow workflow = new();

        IngestionResult result = await workflow.RunAsync(context, input);

        await context.Received(1).CallActivityAsync<bool>(nameof(RecordSourceInventoryCandidateActivity),
            Arg.Is<SourceInventoryOutputInput>(item => item.MemoryUnitId == TestGuid.ToString() && item.SourceUri == input.SourceUri), Arg.Any<WorkflowTaskOptions>());
        await context.Received(1).CallActivityAsync<bool>(nameof(RecordSourceInventoryOutputActivity),
            Arg.Is<SourceInventoryOutputInput>(item => item.MemoryUnitId == "mu-token-winner" && item.SourceUri == input.SourceUri), Arg.Any<WorkflowTaskOptions>());
        result.WasDuplicate.ShouldBeTrue();
        result.MemoryUnitId.ShouldBe("mu-token-winner");
        await context.Received(1).CallActivityAsync<bool>(
            nameof(ReleaseDedupKeyIfOwnedActivity),
            Arg.Is<DedupKeyInput>(i => i!.DedupKey == sourceKey && i.MemoryUnitId == TestGuid.ToString()),
            Arg.Any<WorkflowTaskOptions>());
        await context.DidNotReceive().CallActivityAsync<bool>(
            nameof(PersistFailedUnitActivity), Arg.Any<FailedUnitInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_SuccessfulIngestion_ShouldCallSaveDedupKeyActivity()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        await context.Received().CallActivityAsync<DedupKeySaveResult>(
            nameof(SaveDedupKeyActivity), Arg.Any<DedupKeyInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    // Story 6.2: the workflow must propagate TenantId into ExtractionInput so the
    // PerTenantConcurrencyGate receives the correct key.
    [Fact]
    public async Task RunAsync_ShouldPassTenantIdIntoExtractionInput()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        await context.Received().CallActivityAsync<ExtractionResult>(
            nameof(ExtractContentActivity),
            Arg.Is<ExtractionInput>(ei => ei!.TenantId == input.TenantId),
            Arg.Any<WorkflowTaskOptions>());
    }

    // Story 6.2: the workflow must propagate TenantId into FetchUrlInput for URL-sourced ingestions.
    [Fact]
    public async Task RunAsync_UrlSource_ShouldPassTenantIdIntoFetchUrlInput()
    {
        IngestionInput input = IngestionInputFactory.Create(
            sourceType: SourceType.Url,
            sourceUri: "https://example.com/doc",
            contentBytes: null);
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        context.CallActivityAsync<UrlFetchResult>(
                nameof(FetchUrlActivity), Arg.Any<FetchUrlInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new UrlFetchResult([0x01], "text/plain", 1, "https://example.com/doc", 200));

        IngestionWorkflow workflow = new();
        await workflow.RunAsync(context, input);

        await context.Received().CallActivityAsync<UrlFetchResult>(
            nameof(FetchUrlActivity),
            Arg.Is<FetchUrlInput>(fi => fi!.TenantId == input.TenantId),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_SaveDedupKeyFailure_ShouldRollbackAllIndexedBackends()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);

        context.CallActivityAsync<DedupKeySaveResult>(
                nameof(SaveDedupKeyActivity), Arg.Any<DedupKeyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<DedupKeySaveResult>(new InvalidOperationException("Dedup save failed")));
        context.CallActivityAsync<bool>(
                nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupSemanticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);

        IngestionWorkflow workflow = new();

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => workflow.RunAsync(context, input));

        FailureDetails details = (FailureDetails)ex.Data[nameof(FailureDetails)]!;
        details.Stage.ShouldBe("dedup");

        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupSemanticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_VerifyConsistencyFailure_ShouldAttachVerificationStage()
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("semantic", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<ConsistencyResult>(
                nameof(VerifyConsistencyActivity), Arg.Any<ConsistencyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<ConsistencyResult>(new InvalidOperationException("Verification failed")));
        context.CallActivityAsync<bool>(
                nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupSemanticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);

        IngestionWorkflow workflow = new();

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => workflow.RunAsync(context, input));

        FailureDetails details = (FailureDetails)ex.Data[nameof(FailureDetails)]!;
        details.Stage.ShouldBe("verifying");
    }

    // --- Helpers ---

    private static WorkflowContext CreateMockContext()
    {
        WorkflowContext context = Substitute.For<WorkflowContext>();
        context.NewGuid().Returns(TestGuid);
        context.CurrentUtcDateTime.Returns(TestTimestamp);
        context.CreateTimer(Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        context.CreateReplaySafeLogger<IngestionWorkflow>()
            .Returns(Substitute.For<ILogger>());
        return context;
    }

    private static WorkflowTaskFailedException CreateProviderRateLimitFailure(int retryAfterSeconds)
        => new(
            "activity failed",
            new WorkflowTaskFailureDetails(
                typeof(EmbeddingRateLimitException).AssemblyQualifiedName!,
                EmbeddingRateLimitRetryAfter.AppendProviderMarker(
                    "Embedding provider rate limit exceeded for tenant 'test-tenant'.",
                    retryAfterSeconds),
                string.Empty));

    private static ChunkEmbeddingBatchResult CreateChunkEmbeddingResult()
        => new()
        {
            Chunks =
            [
                new ChunkEmbeddingResult
                {
                    Sequence = 0,
                    Text = "Extracted text content",
                    StartOffset = 0,
                    EndOffset = "Extracted text content".Length,
                    EstimatedTokens = 5,
                    Vector = [0.1f, 0.2f, 0.3f],
                },
            ],
            Provider = "google:text-embedding-004",
            Model = "gemini-embedding-001",
            Dimensions = 3,
        };

    private static WorkflowPayloadReference CreatePayloadReference(
        WorkflowPayloadKind kind,
        string memoryUnitId,
        string suffix,
        long byteLength)
        => new(
            $"{memoryUnitId}:{kind.ToString().ToLowerInvariant()}:hash:{suffix}",
            $"hash-{suffix}",
            byteLength,
            kind,
            "test-tenant",
            memoryUnitId);

    private static void SetupPreIndexActivities(WorkflowContext context, IngestionInput input, List<string>? callLog = null)
    {
        // CheckIdempotency — not a duplicate
        context.CallActivityAsync<IdempotencyResult>(
                nameof(CheckIdempotencyActivity), Arg.Any<IdempotencyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(CheckIdempotencyActivity));
                return Task.FromResult(new IdempotencyResult(false, null));
            });

        // Validate
        context.CallActivityAsync<ValidateResult>(
                nameof(ValidateContentActivity), Arg.Any<IngestionInput>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(ValidateContentActivity));
                return Task.FromResult(new ValidateResult(true, null));
            });

        // Extract
        context.CallActivityAsync<ExtractionResult>(
                nameof(ExtractContentActivity), Arg.Any<ExtractionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(ExtractContentActivity));
                return Task.FromResult(new ExtractionResult("Extracted text content", "abc123hash", new DateTimeOffset(TestTimestamp)));
            });

        // Embed raw payload chunks
        context.CallActivityAsync<ChunkEmbeddingBatchResult>(
                nameof(GenerateChunkEmbeddingsActivity), Arg.Any<EmbeddingInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(GenerateChunkEmbeddingsActivity));
                return Task.FromResult(CreateChunkEmbeddingResult());
            });

        // Record activity (best-effort, needed for both success and failure paths)
        context.CallActivityAsync<bool>(
                nameof(RecordCaseActivityActivity), Arg.Any<CaseActivityInput>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(RecordCaseActivityActivity));
                return Task.FromResult(true);
            });
    }

    private static void SetupHappyPathActivities(
        WorkflowContext context,
        IngestionInput input,
        ConsistencyResult? consistency = null,
        List<string>? callLog = null)
    {
        SetupPreIndexActivities(context, input, callLog);

        string muId = TestGuid.ToString();

        // Index activities
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(IndexSyntacticActivity));
                return Task.FromResult(new IndexResult("syntactic", muId, input.TenantId));
            });
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(IndexSemanticChunksActivity));
                return Task.FromResult(new IndexResult("semantic", muId, input.TenantId));
            });
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(IndexGraphActivity));
                return Task.FromResult(new IndexResult("graph", muId, input.TenantId));
            });

        // Story 9.2 Task 5: when SourceType = Event the workflow also calls the NL activities.
        // Stubbing unconditionally is safe — the workflow only invokes them for Event inputs so
        // File/Url tests never exercise these branches.
        context.CallActivityAsync<Hexalith.Memories.Server.Workflows.Contracts.NaturalLanguageDescriptionResult>(
                nameof(GenerateNaturalLanguageDescriptionActivity),
                Arg.Any<Hexalith.Memories.Server.Workflows.Contracts.NaturalLanguageDescriptionInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(GenerateNaturalLanguageDescriptionActivity));
                return Task.FromResult(new Hexalith.Memories.Server.Workflows.Contracts.NaturalLanguageDescriptionResult(
                    "A business action happened.",
                    EstimatedConfidence: null,
                    Hexalith.Memories.Contracts.V1.ConfidenceSource.Constant,
                    LlmProvider: "llm",
                    LlmModel: "gpt-4o-mini"));
            });
        context.CallActivityAsync<EmbeddingResult>(
                nameof(GenerateEmbeddingActivity),
                Arg.Is<EmbeddingInput>(i => i!.ContentKind == EmbeddingContentKind.NaturalLanguageDescription),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(GenerateEmbeddingActivity));
                return Task.FromResult(new EmbeddingResult([0.1f, 0.2f, 0.3f], "google:text-embedding-004", 3)
                {
                    Model = "gemini-embedding-001",
                });
            });
        context.CallActivityAsync<IndexResult>(
                nameof(IndexNaturalLanguageSemanticActivity),
                Arg.Any<Hexalith.Memories.Server.Workflows.Contracts.NaturalLanguageIndexInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(IndexNaturalLanguageSemanticActivity));
                return Task.FromResult(new IndexResult("semantic-nl", muId, input.TenantId));
            });
        context.CallActivityAsync<bool>(
                nameof(QueueNaturalLanguageEmbeddingRetryActivity),
                Arg.Any<Hexalith.Memories.Server.Workflows.Contracts.QueueNaturalLanguageEmbeddingRetryInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(_ => Task.FromResult(true));

        // Verify consistency
        context.CallActivityAsync<ConsistencyResult>(
                nameof(VerifyConsistencyActivity), Arg.Any<ConsistencyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(VerifyConsistencyActivity));
                return Task.FromResult(consistency ?? new ConsistencyResult(true, true, true));
            });

        // Save dedup key
        context.CallActivityAsync<DedupKeySaveResult>(
                nameof(SaveDedupKeyActivity), Arg.Any<DedupKeyInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(SaveDedupKeyActivity));
                return Task.FromResult(DedupKeySaveResult.Saved(muId));
            });

        // Record activity (best-effort, no retry options)
        context.CallActivityAsync<bool>(
                nameof(RecordCaseActivityActivity), Arg.Any<CaseActivityInput>())
            .Returns(_ =>
            {
                callLog?.Add(nameof(RecordCaseActivityActivity));
                return Task.FromResult(true);
            });
    }

    // ==================================================================================
    // Story 5.6 AC5 — Retry policy regression guard (NFR22).
    // These tests pin retry values so a future diff cannot silently weaken the policy.
    // ==================================================================================

    [Fact]
    public void IngestionWorkflow_CompensationRetryAttempts_ShouldBePinnedAtThree()
    {
        System.Reflection.FieldInfo? field = typeof(IngestionWorkflow).GetField(
            "_compensationRetryAttempts",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        field.ShouldNotBeNull();
        field!.GetRawConstantValue().ShouldBe(3);
    }

    [Fact]
    public void IngestionWorkflow_MainRetryPolicy_ShouldPinDefaultIntervalsAndCoefficient()
    {
        // Story 6.3: per-activity retry options come from RetryPolicyBuilder. The default policy
        // must still match the pre-6.3 baseline so NFR22 is not silently weakened.
        RetryPolicyBuilder.Initialize(new IngestionSettings());
        WorkflowTaskOptions options = RetryPolicyBuilder.For("AnyActivity");
        WorkflowRetryPolicy policy = options.RetryPolicy!;

        policy.MaxNumberOfAttempts.ShouldBe(5);
        policy.FirstRetryInterval.ShouldBe(TimeSpan.FromSeconds(2));
        policy.BackoffCoefficient.ShouldBe(1.5);
        policy.MaxRetryInterval.ShouldBe(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public async Task RunAsync_PerActivityOverride_ShouldUseOverrideForEmbeddingAndDefaultForExtraction()
    {
        IngestionSettings settings = new()
        {
            RetryPolicies = new(StringComparer.Ordinal)
            {
                [nameof(GenerateChunkEmbeddingsActivity)] = new ActivityRetryPolicy
                {
                    MaxAttempts = 3,
                    FirstRetryIntervalSeconds = 4,
                    BackoffCoefficient = 2.0,
                    MaxRetryIntervalSeconds = 60,
                },
            },
        };
        IngestionInput input = IngestionInputFactory.Create() with
        {
            WorkflowConfiguration = IngestionWorkflowConfigurationCapture.Create(
                settings,
                new NaturalLanguageDescriptionOptions()),
        };
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        await context.Received().CallActivityAsync<ExtractionResult>(
            nameof(ExtractContentActivity),
            Arg.Any<ExtractionInput>(),
            Arg.Is<WorkflowTaskOptions>(options =>
                options!.RetryPolicy != null
                && options.RetryPolicy.MaxNumberOfAttempts == 5
                && options.RetryPolicy.FirstRetryInterval == TimeSpan.FromSeconds(2)
                && options.RetryPolicy.BackoffCoefficient == 1.5
                && options.RetryPolicy.MaxRetryInterval == TimeSpan.FromMinutes(5)));
        await context.Received().CallActivityAsync<ChunkEmbeddingBatchResult>(
            nameof(GenerateChunkEmbeddingsActivity),
            Arg.Any<EmbeddingInput>(),
            Arg.Is<WorkflowTaskOptions>(options =>
                options!.RetryPolicy == null));
    }

    [Fact]
    public async Task RunAsync_CapturedRetryConfig_ShouldIgnoreLaterGlobalRetryChanges()
    {
        IngestionSettings capturedSettings = new()
        {
            RetryPolicies = new(StringComparer.Ordinal)
            {
                [nameof(ExtractContentActivity)] = new ActivityRetryPolicy
                {
                    MaxAttempts = 4,
                    FirstRetryIntervalSeconds = 7,
                    BackoffCoefficient = 1.25,
                    MaxRetryIntervalSeconds = 45,
                },
            },
        };
        IngestionInput input = IngestionInputFactory.Create() with
        {
            WorkflowConfiguration = IngestionWorkflowConfigurationCapture.Create(
                capturedSettings,
                new NaturalLanguageDescriptionOptions()),
        };
        RetryPolicyBuilder.Initialize(new IngestionSettings
        {
            RetryPolicies = new(StringComparer.Ordinal)
            {
                [nameof(ExtractContentActivity)] = new ActivityRetryPolicy
                {
                    MaxAttempts = 9,
                    FirstRetryIntervalSeconds = 99,
                    BackoffCoefficient = 3,
                    MaxRetryIntervalSeconds = 999,
                },
            },
        });
        WorkflowContext context = CreateMockContext();
        SetupHappyPathActivities(context, input);
        IngestionWorkflow workflow = new();

        await workflow.RunAsync(context, input);

        await context.Received().CallActivityAsync<ExtractionResult>(
            nameof(ExtractContentActivity),
            Arg.Any<ExtractionInput>(),
            Arg.Is<WorkflowTaskOptions>(options =>
                options!.RetryPolicy != null
                && options.RetryPolicy.MaxNumberOfAttempts == 4
                && options.RetryPolicy.FirstRetryInterval == TimeSpan.FromSeconds(7)
                && options.RetryPolicy.BackoffCoefficient == 1.25
                && options.RetryPolicy.MaxRetryInterval == TimeSpan.FromSeconds(45)));
    }

    [Theory]
    [InlineData(true, false, 0)]
    [InlineData(true, true, 1)]
    [InlineData(false, false, 5)]
    public async Task RunAsync_ExtractionValidationFailure_ShouldRecordRetriesForSelectedWorkflowPath(
        bool patchSelected,
        bool ocrFailureFirst,
        int retryCount)
    {
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);
        context.IsPatched("memories-extraction-retry-classification-v1").Returns(patchSelected);
        var validationFailure = new WorkflowTaskFailedException(
            "extraction failed",
            new WorkflowTaskFailureDetails("Kreuzberg.KreuzbergValidationException", "invalid source", null));
        WorkflowTaskFailedException firstFailure = ocrFailureFirst
            ? new WorkflowTaskFailedException(
                "extraction failed",
                new WorkflowTaskFailureDetails("Kreuzberg.KreuzbergOcrException", "OCR failed", null))
            : validationFailure;
        context.CallActivityAsync<ExtractionResult>(
                nameof(ExtractContentActivity), Arg.Any<ExtractionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(
                _ => Task.FromException<ExtractionResult>(firstFailure),
                _ => Task.FromException<ExtractionResult>(validationFailure));

        WorkflowTaskFailedException failure = await Should.ThrowAsync<WorkflowTaskFailedException>(
            () => new IngestionWorkflow().RunAsync(context, input));

        failure.ShouldBeSameAs(validationFailure);
        int timerCount = ocrFailureFirst ? 1 : 0;
        await context.Received(timerCount + 1).CallActivityAsync<ExtractionResult>(
            nameof(ExtractContentActivity),
            Arg.Any<ExtractionInput>(),
            Arg.Is<WorkflowTaskOptions>(options => patchSelected
                ? options!.RetryPolicy == null
                : options!.RetryPolicy != null && options.RetryPolicy.MaxNumberOfAttempts == 5));
        await context.Received(timerCount).CreateTimer(Arg.Any<TimeSpan>(), CancellationToken.None);
        if (ocrFailureFirst)
        {
            await context.Received(1).CreateTimer(TimeSpan.FromSeconds(2), CancellationToken.None);
        }

        await context.Received(1).CallActivityAsync<bool>(
            nameof(PersistFailedUnitActivity),
            Arg.Is<FailedUnitInput>(record => record!.Stage == "extracting"
                && record.ErrorCode == nameof(WorkflowTaskFailedException)
                && record.RetryCount == retryCount),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Theory]
    [InlineData("Kreuzberg.KreuzbergOcrException", 3, 5, 3)]
    [InlineData("OtherProvider.KreuzbergValidationException", 3, 5, 3)]
    [InlineData("Kreuzberg.KreuzbergOcrException", 400_000_000_000d, 400_000_000_000d, 0)]
    public async Task RunAsync_PatchedExtraction_ShouldUseCapturedBackoffForOtherFailures(
        string wireType,
        double firstIntervalSeconds,
        double capSeconds,
        int expectedRetryCount)
    {
        var settings = new IngestionSettings
        {
            RetryPolicies = new(StringComparer.Ordinal)
            {
                [nameof(ExtractContentActivity)] = new ActivityRetryPolicy
                {
                    MaxAttempts = 4,
                    FirstRetryIntervalSeconds = firstIntervalSeconds,
                    BackoffCoefficient = 2,
                    MaxRetryIntervalSeconds = capSeconds,
                },
            },
        };
        IngestionInput input = IngestionInputFactory.Create() with
        {
            WorkflowConfiguration = IngestionWorkflowConfigurationCapture.Create(settings, new NaturalLanguageDescriptionOptions()),
        };
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);
        context.IsPatched("memories-extraction-retry-classification-v1").Returns(true);
        var expectedFailure = new WorkflowTaskFailedException(
            "extraction failed",
            new WorkflowTaskFailureDetails(wireType, "provider failed", null));
        context.CallActivityAsync<ExtractionResult>(
                nameof(ExtractContentActivity), Arg.Any<ExtractionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(_ => Task.FromException<ExtractionResult>(expectedFailure));

        WorkflowTaskFailedException failure = await Should.ThrowAsync<WorkflowTaskFailedException>(
            () => new IngestionWorkflow().RunAsync(context, input));

        failure.ShouldBeSameAs(expectedFailure);
        await context.Received(1).CallActivityAsync<bool>(
            nameof(PersistFailedUnitActivity),
            Arg.Is<FailedUnitInput>(record => record!.Stage == "extracting"
                && record.ErrorCode == nameof(WorkflowTaskFailedException)
                && record.RetryCount == expectedRetryCount),
            Arg.Any<WorkflowTaskOptions>());
        TimeSpan remaining = DateTime.MaxValue - TestTimestamp;
        if (TimeSpan.FromSeconds(firstIntervalSeconds) >= remaining)
        {
            await context.Received(1).CallActivityAsync<ExtractionResult>(
                nameof(ExtractContentActivity), Arg.Any<ExtractionInput>(), Arg.Any<WorkflowTaskOptions>());
            await context.Received(1).CreateTimer(remaining, CancellationToken.None);
            await context.Received(1).CreateTimer(Arg.Any<TimeSpan>(), CancellationToken.None);
        }
        else
        {
            await context.Received(4).CallActivityAsync<ExtractionResult>(
                nameof(ExtractContentActivity),
                Arg.Any<ExtractionInput>(),
                Arg.Is<WorkflowTaskOptions>(options => options!.RetryPolicy == null));
            await context.Received(1).CreateTimer(TimeSpan.FromSeconds(firstIntervalSeconds), CancellationToken.None);
            await context.Received(2).CreateTimer(TimeSpan.FromSeconds(capSeconds), CancellationToken.None);
            await context.Received(3).CreateTimer(Arg.Any<TimeSpan>(), CancellationToken.None);
        }
    }

    [Fact]
    public void IngestionWorkflow_CompensationRetryPolicy_ShouldPinIntervalsAndCoefficient()
    {
        System.Reflection.MethodInfo? method = typeof(IngestionWorkflow).GetMethod(
            "CreateCompensationRetry",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        method.ShouldNotBeNull();
        WorkflowTaskOptions taskOptions = (WorkflowTaskOptions)method!.Invoke(null, null)!;
        WorkflowRetryPolicy policy = taskOptions.RetryPolicy!;

        policy.MaxNumberOfAttempts.ShouldBe(3);
        policy.FirstRetryInterval.ShouldBe(TimeSpan.FromSeconds(1));
        policy.BackoffCoefficient.ShouldBe(2.0);
        policy.MaxRetryInterval.ShouldBe(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void BuildIndexMetadata_ShouldPreserveOrdinalComparerAcrossWorkflowCopy()
    {
        IngestionInput input = IngestionInputFactory.Create(
            sourceUri: "https://example.test/articles/42",
            contentType: "text/html",
            sourceType: SourceType.Url,
            metadata: new Dictionary<string, MetadataField>(StringComparer.OrdinalIgnoreCase)
            {
                ["cloudevent.type"] = new("payment.accepted.v1", MetadataOrigin.Ai, 1.0f),
            });
        UrlFetchResult fetch = new(
            ContentBytes: [1, 2, 3],
            ContentType: "text/html",
            ContentLength: 3,
            FinalUrl: "https://example.test/articles/42?redirected=true",
            HttpStatusCode: 200);

        Dictionary<string, MetadataField> metadata = IngestionWorkflow.BuildIndexMetadata(
            input, fetch, fetch.FinalUrl, fetch.ContentLength);

        metadata.Comparer.ShouldBe(StringComparer.Ordinal);
        metadata.ShouldContainKey("cloudevent.type");
        metadata.ShouldContainKey("http.finalUrl");
        metadata.ContainsKey("CLOUDEVENT.TYPE").ShouldBeFalse();
        metadata.ContainsKey("HTTP.FINALURL").ShouldBeFalse();
    }

    [Fact]
    public async Task RunAsync_DimensionMismatchFailure_ShouldStillUseMainRetryPolicy()
    {
        // Story 6.3: RetryPolicyBuilder is a process-global snapshot; prior tests may have initialized
        // it with overrides. Reset to defaults so this test sees the pre-6.3 baseline per AC11.
        RetryPolicyBuilder.Initialize(new IngestionSettings());
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        context.CallActivityAsync<ChunkEmbeddingBatchResult>(
                nameof(GenerateChunkEmbeddingsActivity), Arg.Any<EmbeddingInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<ChunkEmbeddingBatchResult>(new SemanticSearchDimensionMismatchException(384, 768)));

        IngestionWorkflow workflow = new();

        SemanticSearchDimensionMismatchException ex = await Should.ThrowAsync<SemanticSearchDimensionMismatchException>(
            () => workflow.RunAsync(context, input));

        FailureDetails details = (FailureDetails)ex.Data[nameof(FailureDetails)]!;
        details.Stage.ShouldBe("embedding");
        details.RetryCount.ShouldBe(5);

        await context.Received(5).CallActivityAsync<ChunkEmbeddingBatchResult>(
            nameof(GenerateChunkEmbeddingsActivity),
            Arg.Any<EmbeddingInput>(),
            Arg.Is<WorkflowTaskOptions>(options =>
                options!.RetryPolicy == null));
        await context.Received(4).CreateTimer(Arg.Any<TimeSpan>(), CancellationToken.None);
    }

    // ==================================================================================
    // Story 6.3 Task 12 — Murat coverage: persistence invariants and per-transition ids.
    // ==================================================================================

    [Fact]
    public async Task RunAsync_IndexingFailure_PersistsFailedUnitAndRecordsStreamEvent()
    {
        // Invariant: both PersistFailedUnitActivity AND RecordCaseActivityActivity(IngestionFailed)
        // are invoked on the same failure path. Pins the contract that the failed-units registry and
        // the activity stream are updated together.
        RetryPolicyBuilder.Initialize(new IngestionSettings());
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("boom")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<bool>(
                nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(PersistFailedUnitActivity), Arg.Any<FailedUnitInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);

        IngestionWorkflow workflow = new();

        await Should.ThrowAsync<InvalidOperationException>(() => workflow.RunAsync(context, input));

        await context.Received().CallActivityAsync<bool>(
            nameof(RecordCaseActivityActivity),
            Arg.Is<CaseActivityInput>(c => c!.EventType == CaseActivityEventType.IngestionFailed));
        await context.Received().CallActivityAsync<bool>(
            nameof(PersistFailedUnitActivity),
            Arg.Is<FailedUnitInput>(f => f!.Stage == "indexing"),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_NonUrlFailure_PersistsSourcePayloadReferenceAndCleansOtherPayloads()
    {
        RetryPolicyBuilder.Initialize(new IngestionSettings());
        string memoryUnitId = TestGuid.ToString();
        WorkflowPayloadReference sourceReference = CreatePayloadReference(
            WorkflowPayloadKind.SourceBytes,
            memoryUnitId,
            "source",
            128);
        WorkflowPayloadReference extractedReference = CreatePayloadReference(
            WorkflowPayloadKind.ExtractedText,
            memoryUnitId,
            "extracted",
            24);
        WorkflowPayloadReference chunkTextReference = CreatePayloadReference(
            WorkflowPayloadKind.ChunkText,
            memoryUnitId,
            "chunk-text",
            12);
        WorkflowPayloadReference chunkVectorReference = CreatePayloadReference(
            WorkflowPayloadKind.ChunkVector,
            memoryUnitId,
            "chunk-vector",
            sizeof(float) * 3);
        IngestionInput input = IngestionInputFactory.Create(sourceUri: "file:///doc.txt") with
        {
            ContentBytes = null,
            PayloadReference = sourceReference,
            Metadata = new Dictionary<string, MetadataField>(StringComparer.Ordinal)
            {
                ["source"] = new("upload", MetadataOrigin.Human, 1.0f),
            },
            CausationId = "cause-1",
            CorrelationId = "corr-1",
        };
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);
        context.CallActivityAsync<ExtractionResult>(
                nameof(ExtractContentActivity), Arg.Any<ExtractionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new ExtractionResult(string.Empty, "abc123hash", new DateTimeOffset(TestTimestamp), extractedReference));
        context.CallActivityAsync<ChunkEmbeddingBatchResult>(
                nameof(GenerateChunkEmbeddingsActivity), Arg.Any<EmbeddingInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new ChunkEmbeddingBatchResult
            {
                Chunks =
                [
                    new ChunkEmbeddingResult
                    {
                        Sequence = 0,
                        Text = string.Empty,
                        TextReference = chunkTextReference,
                        StartOffset = 0,
                        EndOffset = 12,
                        EstimatedTokens = 3,
                        Vector = [],
                        VectorReference = chunkVectorReference,
                    },
                ],
                Provider = "google:gemini-embedding-001",
                Model = "gemini-embedding-001",
                Dimensions = 3,
            });
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", memoryUnitId, input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("boom")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", memoryUnitId, input.TenantId));
        context.CallActivityAsync<bool>(
                nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(PersistFailedUnitActivity), Arg.Any<FailedUnitInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupWorkflowPayloadsActivity), Arg.Any<CleanupWorkflowPayloadsInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(UpdateCaseIngestionCounterActivity), Arg.Any<CounterTransitionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        IngestionWorkflow workflow = new();

        await Should.ThrowAsync<InvalidOperationException>(() => workflow.RunAsync(context, input));

        await context.Received().CallActivityAsync<bool>(
            nameof(PersistFailedUnitActivity),
            Arg.Is<FailedUnitInput>(f =>
                f!.SourcePayloadReference == sourceReference
                && f.Metadata != null
                && f.Metadata["source"].Value == "upload"
                && f.CausationId == "cause-1"
                && f.CorrelationId == "corr-1"),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupWorkflowPayloadsActivity),
            Arg.Is<CleanupWorkflowPayloadsInput>(i =>
                !i!.References.Contains(sourceReference)
                && i.References.Contains(extractedReference)
                && i.References.Contains(chunkTextReference)
                && i.References.Contains(chunkVectorReference)),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_EventFailure_WithDedupScopedSourcePayload_PersistsReferenceAndCleansWorkflowScopedPayloads()
    {
        RetryPolicyBuilder.Initialize(new IngestionSettings());
        string memoryUnitId = TestGuid.ToString();
        const string sourceUri = "event-123";
        IngestionInput baseInput = IngestionInputFactory.Create(sourceType: SourceType.Event, sourceUri: sourceUri);
        string dedupInstanceId = DedupKeyBuilder.BuildKey(baseInput.TenantId, baseInput.CaseId, sourceUri);
        WorkflowPayloadReference sourceReference = CreatePayloadReference(
            WorkflowPayloadKind.SourceBytes,
            dedupInstanceId,
            "source",
            128);
        WorkflowPayloadReference extractedReference = CreatePayloadReference(
            WorkflowPayloadKind.ExtractedText,
            memoryUnitId,
            "extracted",
            24);
        WorkflowPayloadReference chunkTextReference = CreatePayloadReference(
            WorkflowPayloadKind.ChunkText,
            memoryUnitId,
            "chunk-text",
            12);
        WorkflowPayloadReference chunkVectorReference = CreatePayloadReference(
            WorkflowPayloadKind.ChunkVector,
            memoryUnitId,
            "chunk-vector",
            sizeof(float) * 3);
        IngestionInput input = baseInput with
        {
            ContentBytes = null,
            PayloadReference = sourceReference,
            Metadata = new Dictionary<string, MetadataField>(StringComparer.Ordinal)
            {
                ["cloudevent.type"] = new("ClaimSubmitted", MetadataOrigin.Human, 1.0f),
                ["event.aggregateType"] = new("Claim", MetadataOrigin.Human, 1.0f),
            },
        };
        WorkflowContext context = CreateMockContext();
        context.InstanceId.Returns(dedupInstanceId);
        SetupPreIndexActivities(context, input);
        context.CallActivityAsync<ExtractionResult>(
                nameof(ExtractContentActivity), Arg.Any<ExtractionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new ExtractionResult(string.Empty, "abc123hash", new DateTimeOffset(TestTimestamp), extractedReference));
        context.CallActivityAsync<ChunkEmbeddingBatchResult>(
                nameof(GenerateChunkEmbeddingsActivity), Arg.Any<EmbeddingInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new ChunkEmbeddingBatchResult
            {
                Chunks =
                [
                    new ChunkEmbeddingResult
                    {
                        Sequence = 0,
                        Text = string.Empty,
                        TextReference = chunkTextReference,
                        StartOffset = 0,
                        EndOffset = 12,
                        EstimatedTokens = 3,
                        Vector = [],
                        VectorReference = chunkVectorReference,
                    },
                ],
                Provider = "google:gemini-embedding-001",
                Model = "gemini-embedding-001",
                Dimensions = 3,
            });
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", memoryUnitId, input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("boom")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", memoryUnitId, input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexNaturalLanguageSemanticActivity), Arg.Any<NaturalLanguageIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("semantic-nl", memoryUnitId, input.TenantId));
        context.CallActivityAsync<bool>(
                nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupSemanticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(PersistFailedUnitActivity), Arg.Any<FailedUnitInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupWorkflowPayloadsActivity), Arg.Any<CleanupWorkflowPayloadsInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(UpdateCaseIngestionCounterActivity), Arg.Any<CounterTransitionInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        IngestionWorkflow workflow = new();

        _ = await Should.ThrowAsync<Exception>(() => workflow.RunAsync(context, input));

        await context.Received().CallActivityAsync<bool>(
            nameof(PersistFailedUnitActivity),
            Arg.Is<FailedUnitInput>(f =>
                f!.MemoryUnitId == memoryUnitId
                && f.SourceType == SourceType.Event
                && f.SourcePayloadReference == sourceReference
                && f.Metadata != null
                && f.Metadata["cloudevent.type"].Value == "ClaimSubmitted"),
            Arg.Any<WorkflowTaskOptions>());
        await context.Received().CallActivityAsync<bool>(
            nameof(CleanupWorkflowPayloadsActivity),
            Arg.Is<CleanupWorkflowPayloadsInput>(i =>
                i!.MemoryUnitId == memoryUnitId
                && !i.References.Contains(sourceReference)
                && i.References.Contains(extractedReference)
                && i.References.Contains(chunkTextReference)
                && i.References.Contains(chunkVectorReference)),
            Arg.Any<WorkflowTaskOptions>());
    }

    [Fact]
    public async Task RunAsync_OuterCatch_PersistFailedUnitFailure_DoesNotMaskOriginalException()
    {
        // When PersistFailedUnitActivity itself throws, the outer catch still re-throws the ORIGINAL
        // ingestion exception unchanged (the persistence failure is logged via event 6309 only).
        RetryPolicyBuilder.Initialize(new IngestionSettings());
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        SetupPreIndexActivities(context, input);

        context.CallActivityAsync<IndexResult>(
                nameof(IndexSyntacticActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("syntactic", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexSemanticChunksActivity), Arg.Any<SemanticChunkIndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<IndexResult>(new InvalidOperationException("original error")));
        context.CallActivityAsync<IndexResult>(
                nameof(IndexGraphActivity), Arg.Any<IndexInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(new IndexResult("graph", TestGuid.ToString(), input.TenantId));
        context.CallActivityAsync<bool>(
                nameof(CleanupSyntacticActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(CleanupGraphActivity), Arg.Any<CleanupInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(true);
        context.CallActivityAsync<bool>(
                nameof(PersistFailedUnitActivity), Arg.Any<FailedUnitInput>(), Arg.Any<WorkflowTaskOptions>())
            .Returns(Task.FromException<bool>(new InvalidOperationException("redis hiccup during persist")));

        IngestionWorkflow workflow = new();

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => workflow.RunAsync(context, input));
        ex.Message.ShouldBe("original error");
    }

    [Fact]
    public async Task RunAsync_EachStageTransition_EmitsUniqueCounterTransitionId()
    {
        // AC5 invariant: every UpdateCaseIngestionCounterActivity call carries a unique transitionId.
        RetryPolicyBuilder.Initialize(new IngestionSettings());
        IngestionInput input = IngestionInputFactory.Create();
        WorkflowContext context = CreateMockContext();
        System.Collections.Generic.List<CounterTransitionInput> capturedTransitions = [];
        SetupHappyPathActivities(context, input);
        context.CallActivityAsync<bool>(
                nameof(UpdateCaseIngestionCounterActivity),
                Arg.Any<CounterTransitionInput>(),
                Arg.Any<WorkflowTaskOptions>())
            .Returns(ci =>
            {
                capturedTransitions.Add(ci.Arg<CounterTransitionInput>()!);
                return Task.FromResult(true);
            });

        IngestionWorkflow workflow = new();
        await workflow.RunAsync(context, input);

        capturedTransitions.Count.ShouldBeGreaterThanOrEqualTo(4);
        capturedTransitions.Select(t => t.TransitionId).Distinct().Count()
            .ShouldBe(capturedTransitions.Count, "every transitionId must be unique per workflow instance");
    }
}
