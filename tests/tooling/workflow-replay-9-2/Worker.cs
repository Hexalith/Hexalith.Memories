// <copyright file="Worker.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

using System.Security.Cryptography;
using System.Text.Json;

using Dapr.DurableTask.Protobuf;
using Dapr.Workflow;

using Google.Protobuf;

using Grpc.Net.ClientFactory;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Workflows;

string mode = args[0];
Uri endpoint = new(args[1]);
HostApplicationBuilder builder = Host.CreateApplicationBuilder();
builder.Services.AddDaprWorkflow(options =>
{
    options.RegisterWorkflow<IngestionWorkflow>();
    options.RegisterActivity<CounterTransitionInput, bool>("UpdateCaseIngestionCounterActivity", (_, _) => Task.FromResult(true));
    options.RegisterActivity<IdempotencyInput, IdempotencyResult>("CheckIdempotencyActivity", (_, _) => Task.FromResult(new IdempotencyResult(false, null)));
    options.RegisterActivity<IngestionInput, ValidateResult>("ValidateContentActivity", (_, _) => Task.FromResult(new ValidateResult(true, null)));
    options.RegisterActivity<ExtractionInput, ExtractionResult>("ExtractContentActivity", (_, _) => Task.FromResult(new ExtractionResult("synthetic event", "replay-fixture-hash", DateTimeOffset.UnixEpoch)));
    options.RegisterActivity<EmbeddingInput, EmbeddingResult>("GenerateEmbeddingActivity", EmbedAsync);
    options.RegisterActivity<IndexInput, IndexResult>("IndexSyntacticActivity", (context, input) => IndexAsync(context, input, "syntactic"));
    options.RegisterActivity<IndexInput, IndexResult>("IndexSemanticActivity", (context, input) => IndexAsync(context, input, "semantic"));
    options.RegisterActivity<IndexInput, IndexResult>("IndexGraphActivity", (context, input) => IndexAsync(context, input, "graph"));
    options.RegisterActivity<ConsistencyInput, ConsistencyResult>("VerifyConsistencyActivity", (_, _) => Task.FromResult(new ConsistencyResult(true, true, true)));
    options.RegisterActivity<DedupKeyInput, bool>("SaveDedupKeyActivity", (_, _) => Task.FromResult(true));
    options.RegisterActivity<CaseActivityInput, bool>("RecordCaseActivityActivity", (_, _) => Task.FromResult(true));
#if STORY_9_2
    options.RegisterActivity<NaturalLanguageDescriptionInput, NaturalLanguageDescriptionResult>(
        "GenerateNaturalLanguageDescriptionActivity", (context, _) =>
        {
            Console.WriteLine($"NL description {context.InstanceId}");
            return Task.FromResult(new NaturalLanguageDescriptionResult("synthetic summary", null, ConfidenceSource.Constant, "fixture", "fixture"));
        });
    options.RegisterActivity<NaturalLanguageIndexInput, IndexResult>(
        "IndexNaturalLanguageSemanticActivity", (context, input) =>
        {
            Console.WriteLine($"NL index {context.InstanceId}");
            return Task.FromResult(new IndexResult("semantic-nl", input.MemoryUnitId, input.TenantId));
        });
#endif
});
builder.Services.ConfigureAll<GrpcClientFactoryOptions>(options => options.Address = endpoint);
using IHost host = builder.Build();
using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(15));
DaprWorkflowClient client = host.Services.GetRequiredService<DaprWorkflowClient>();
if (mode is "serve" or "hold" or "hold-embedding")
{
    await host.RunAsync();
    return;
}

string instance = args[2];
if (mode == "start")
{
    bool isFile = args.Length == 4 && args[3] == "file";
    await client.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), instance, new IngestionInput
    {
        TenantId = "workflow-replay-fixture",
        CaseId = "fixture-case",
        SourceUri = isFile ? "file:///synthetic.json" : "fixture://synthetic-event",
        ContentType = "application/json",
        ContentBytes = "{\"event\":\"synthetic\"}"u8.ToArray(),
        SourceType = isFile ? SourceType.File : SourceType.Event,
        IngestedBy = "workflow-replay-fixture",
    }, null, deadline.Token);
    return;
}

WorkflowState? state = await client.GetWorkflowStateAsync(instance, true, deadline.Token);
var historyClient = host.Services.GetRequiredService<TaskHubSidecarService.TaskHubSidecarServiceClient>();
GetInstanceHistoryResponse history = await historyClient.GetInstanceHistoryAsync(
    new GetInstanceHistoryRequest { InstanceId = instance }, cancellationToken: deadline.Token);
IngestionResult? result = state?.RuntimeStatus == WorkflowRuntimeStatus.Completed ? state.ReadOutputAs<IngestionResult>() : null;
Console.WriteLine("REPLAY_STATE " + JsonSerializer.Serialize(new
{
    Status = state?.RuntimeStatus.ToString(),
    state?.FailureDetails,
    Output = result is null ? null : new
    {
        result.MemoryUnitId,
        Status = result.Status.ToString(),
        result.WasDuplicate,
#if STORY_9_2
        NaturalLanguageStatus = result.NaturalLanguageEmbeddingStatus.ToString(),
#endif
    },
    History = history.Events.Select(item => new
    {
        item.EventId,
        Kind = item.EventTypeCase.ToString(),
        Activity = item.TaskScheduled?.Name,
        EmbeddingInputJson = item.TaskScheduled?.Name == "GenerateEmbeddingActivity"
            ? item.TaskScheduled.Input
            : null,
        ActivityCompletionId = item.TaskCompleted?.TaskScheduledId,
        ProtobufSha256 = Convert.ToHexString(SHA256.HashData(item.ToByteArray())),
    }),
}));

async Task<IndexResult> IndexAsync(WorkflowActivityContext context, IndexInput input, string backend)
{
    Console.WriteLine($"INDEX {backend} {context.InstanceId}");
    if (mode == "hold")
    {
        await Task.Delay(Timeout.InfiniteTimeSpan);
    }

    return new IndexResult(backend, input.MemoryUnitId, input.TenantId);
}

async Task<EmbeddingResult> EmbedAsync(WorkflowActivityContext context, EmbeddingInput input)
{
    if (mode == "hold-embedding")
    {
        Console.WriteLine($"HOLD EMBEDDING {context.InstanceId}");
        await Task.Delay(Timeout.InfiniteTimeSpan);
    }

#if STORY_9_2
    if (context.InstanceId == "story-9-2-legacy-embedding")
    {
        if (input.TenantId != "workflow-replay-fixture" || input.ContentText != "synthetic event"
            || input.ContentKind != EmbeddingContentKind.Payload)
        {
            throw new InvalidOperationException("The legacy embedding activity input was not retained.");
        }

        Console.WriteLine($"LEGACY EMBEDDING {context.InstanceId} {input.ContentKind}");
    }
#endif

    return new EmbeddingResult([0.75f], "fixture", 1);
}
