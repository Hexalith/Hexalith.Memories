namespace Hexalith.Memories.IntegrationTests.Ingestion;

using System.Security.Claims;
using System.Text.Json;
using Dapr.Client;
using Dapr.Workflow;
using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Client.Rest;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Activities.Tenants;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Endpoints;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.TestHelpers.Factories;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using StackExchange.Redis;

/// <summary>Actual tenant teardown and admission controls with Redis and a persisted Dapr claim-check store.</summary>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class TenantIngestionLifecycleIntegrationTests(RedisStackFixture redis, DaprStateSidecarFixture state, FalkorDbFixture graph)
    : IClassFixture<DaprStateSidecarFixture>, IClassFixture<FalkorDbFixture>
{
    /// <summary>Tenant erasure finds orphaned guard and sibling keys even after the ownership set is lost.</summary>
    [Fact]
    public async Task TenantCleanupFindsUnregisteredProjectionKeysAndPreservesTheOtherTenant()
    {
        IDatabase db = redis.Connection.GetDatabase();
        string tenant = "purge-" + Guid.NewGuid().ToString("N");
        string other = tenant + "-peer";
        string[] suffixes =
        [
            ":failed-unit:unit",
            ":failed-unit-delivery:unit",
            ":failed-unit-claim:unit",
            ":case:case:failed-units-closed",
            ":memories:projection-revision:rvv1:unit",
            ":memories:projection-revision:rvv1:unit:documents",
            ":memories:projection-keys:unit",
            ":memories:projection:pair:revision",
            ":memories:projection:pair:0",
        ];
        foreach (string suffix in suffixes)
        {
            await db.StringSetAsync(tenant + suffix, "target");
            await db.StringSetAsync(other + suffix, "survivor");
        }

        await db.StringSetAsync(RetryWorkflowHistory.Coverage(tenant), RetryWorkflowHistory.ReconciledCoverage);
        await db.SortedSetAddAsync(TenantIngestionOwnership.FileCandidates(tenant), "candidate", 0);
        await db.SetAddAsync(TenantIngestionOwnership.SourceFences(tenant), "fence");
        await db.SortedSetAddAsync(TenantIngestionOwnership.FileCandidates(other), "candidate", 0);
        await db.SetAddAsync(TenantIngestionOwnership.SourceFences(other), "fence");
        (await db.KeyExistsAsync(TenantIngestionOwnership.Key(tenant))).ShouldBeFalse();
        (await Cleanup(redis.Connection, null).RunAsync(null!, new(tenant))).ShouldBeTrue();
        (await db.KeyExistsAsync(TenantIngestionOwnership.FileCandidates(tenant))).ShouldBeFalse();
        (await db.KeyExistsAsync(TenantIngestionOwnership.SourceFences(tenant))).ShouldBeFalse();
        (await db.SortedSetLengthAsync(TenantIngestionOwnership.FileCandidates(other))).ShouldBe(1);
        (await db.SetContainsAsync(TenantIngestionOwnership.SourceFences(other), "fence")).ShouldBeTrue();
        foreach (string suffix in suffixes)
        {
            (await db.KeyExistsAsync(tenant + suffix)).ShouldBeFalse(suffix);
            (await db.StringGetAsync(other + suffix)).ToString().ShouldBe("survivor");
        }
    }

    [Fact]
    public async Task ActualTenantCleanupRemovesHashedOwnershipAndPayloadsAcrossRestartWhileOtherTenantSurvives()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = "tenant-cleanup-" + Guid.NewGuid().ToString("N"), other = "tenant-survivor-" + Guid.NewGuid().ToString("N");
        var inventory = Inventory(redis.Connection);
        var payloads = Payloads(state.DaprClient, redis.Connection);
        IngestionInput input = Input(tenant);
        await inventory.AdmitAsync("workflow", input, token);
        await inventory.CompleteAsync(tenant, input.SourceUri, "workflow", input.CaseId, "unit", token);
        var publication = new RefreshPublicationStore(redis.Connection, inventory, graph.Connection);
        await publication.PrepareAsync(input with { RefreshExistingSource = true, IdempotencyToken = "refresh", SourceRevisionNumber = 1 }, token);
        WorkflowPayloadReference payload = await payloads.SaveAsync(tenant, "unit", WorkflowPayloadKind.SourceBytes, new byte[] { 8, 9 }, cancellationToken: token);
        WorkflowPayloadReference survivor = await payloads.SaveAsync(other, "unit", WorkflowPayloadKind.SourceBytes, new byte[] { 4, 5 }, cancellationToken: token);
        await inventory.AdmitAsync("other", Input(other), token);
        IDatabase db = redis.Connection.GetDatabase();
        // This disposable fixture schedules no NL workflow; its history coverage is known by construction.
        await db.StringSetAsync(RetryWorkflowHistory.Coverage(tenant), RetryWorkflowHistory.ReconciledCoverage);
        RedisValue[] owned = await db.SetMembersAsync(TenantIngestionOwnership.Key(tenant));
        owned.ShouldContain(value => value.ToString() == SourceInventoryStore.BuildKey(tenant, input.SourceUri));
        owned.ShouldContain(value => value.ToString().StartsWith("source-inventory-output:", StringComparison.Ordinal));
        owned.ShouldContain(value => value.ToString().StartsWith("refresh-token-binding:", StringComparison.Ordinal));
        (await payloads.ReadAsync(payload, tenant, "unit", WorkflowPayloadKind.SourceBytes, token)).ShouldBe([8, 9]);
        (await Cleanup(redis.Connection, payloads).RunAsync(null!, new(tenant))).ShouldBeTrue();
        using IConnectionMultiplexer restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        foreach (RedisValue key in owned) { (await restarted.GetDatabase().KeyExistsAsync((RedisKey)key.ToString())).ShouldBeFalse(); }
        (await restarted.GetDatabase().KeyExistsAsync(TenantIngestionOwnership.Key(tenant))).ShouldBeFalse();
        (await restarted.GetDatabase().KeyExistsAsync(TenantIngestionOwnership.Fence(tenant))).ShouldBeTrue();
        var recreated = Payloads(state.DaprClient, restarted);
        (await Should.ThrowAsync<WorkflowPayloadException>(() => recreated.ReadAsync(payload, tenant, "unit", WorkflowPayloadKind.SourceBytes, token)))
            .ErrorCode.ShouldBe("PAYLOAD_NOT_FOUND");
        await Should.ThrowAsync<InvalidOperationException>(() => recreated.SaveAsync(tenant, "late", WorkflowPayloadKind.SourceBytes, new byte[] { 1 }, cancellationToken: token));
        await Should.ThrowAsync<InvalidOperationException>(() => Inventory(restarted).AdmitAsync("late", input, token));
        (await recreated.ReadAsync(survivor, other, "unit", WorkflowPayloadKind.SourceBytes, token)).ShouldBe([4, 5]);
        (await Inventory(restarted).ReadAsync(other, Input(other).SourceUri, null, 100, token)).Entries.ShouldHaveSingleItem();
        (await Cleanup(restarted, recreated).RunAsync(null!, new(tenant))).ShouldBeTrue();
    }

    [Fact]
    public async Task PendingActualPayloadSaveBlocksTenantSuccessAcrossSerializedRestartAndThenConverges()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = "tenant-paused-" + Guid.NewGuid().ToString("N");
        await redis.Connection.GetDatabase().StringSetAsync(RetryWorkflowHistory.Coverage(tenant), RetryWorkflowHistory.ReconciledCoverage);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var paused = Substitute.For<DaprClient>();
        paused.SaveStateAsync("statestore", Arg.Any<string>(), Arg.Any<WorkflowPayloadStoreEntry>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(), cancellationToken: Arg.Any<CancellationToken>()).Returns(async call =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(token);
            await state.DaprClient.SaveStateAsync("statestore", call.ArgAt<string>(1), call.Arg<WorkflowPayloadStoreEntry>(),
                metadata: call.Arg<IReadOnlyDictionary<string, string>>(), cancellationToken: token);
        });
        paused.GetStateAsync<WorkflowPayloadStoreEntry?>("statestore", Arg.Any<string>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call => state.DaprClient.GetStateAsync<WorkflowPayloadStoreEntry?>("statestore", call.ArgAt<string>(1), cancellationToken: token));
        paused.DeleteStateAsync("statestore", Arg.Any<string>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call => state.DaprClient.DeleteStateAsync("statestore", call.ArgAt<string>(1), cancellationToken: token));
        var payloads = Payloads(paused, redis.Connection);
        Task<WorkflowPayloadReference> writer = payloads.SaveAsync(tenant, "same-unit", WorkflowPayloadKind.SourceBytes, new byte[] { 1, 2 }, cancellationToken: token);
        await entered.Task.WaitAsync(token);
        await Should.ThrowAsync<InvalidOperationException>(() => Cleanup(redis.Connection, payloads).RunAsync(null!, new(tenant)));
        using IConnectionMultiplexer restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        var recreated = Payloads(state.DaprClient, restarted);
        await Should.ThrowAsync<InvalidOperationException>(() => Cleanup(restarted, recreated).RunAsync(null!, new(tenant)));
        (await restarted.GetDatabase().HashLengthAsync(WorkflowPayloadLedger.PendingKey(tenant, "same-unit"))).ShouldBe(1);
        release.SetResult();
        await Should.ThrowAsync<InvalidOperationException>(() => writer);
        (await Cleanup(restarted, recreated).RunAsync(null!, new(tenant))).ShouldBeTrue();
        (await restarted.GetDatabase().KeyExistsAsync(WorkflowPayloadLedger.PendingKey(tenant, "same-unit"))).ShouldBeFalse();
        await Should.ThrowAsync<InvalidOperationException>(() => recreated.SaveAsync(tenant, "same-unit", WorkflowPayloadKind.SourceBytes, new byte[] { 1, 2 }, cancellationToken: token));
    }

    [Fact]
    public async Task FencedTenantCannotMaterializeGraphWhileAnotherTenantWithTheSameUnitCan()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = "graph-fenced-" + Guid.NewGuid().ToString("N");
        string otherTenant = "graph-active-" + Guid.NewGuid().ToString("N");
        const string unit = "shared-unit-id";
        const string caseId = "shared-case-id";
        var input = IndexInputFactory.Create(tenantId: tenant, memoryUnitId: unit, caseId: caseId,
            sourceUri: "urn:synthetic:graph-write", content: "fenced tenant content");
        var activity = new IndexGraphActivity(graph.Connection, new GraphQueryBuilder(),
            NullLogger<IndexGraphActivity>.Instance, payloadStore: null, redis: redis.Connection);

        await TenantIngestionOwnership.PurgeAsync(redis.Connection, tenant, payloads: null, token);
        var error = await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(null!, input));
        error.Message.ShouldEndWith("tenant-ingestion-erased");
        (await graph.Connection.GetDatabase().KeyExistsAsync(tenant)).ShouldBeFalse();

        const string controlContent = "active tenant content";
        (await activity.RunAsync(null!, input with { TenantId = otherTenant, Content = controlContent }))
            .ShouldBe(new IndexResult("graph", unit, otherTenant));
        var graphStore = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        (await graphStore.SelectGraph(otherTenant).QueryAsync(
            "MATCH (c:Case {id:$caseId})-[:CONTAINS]->(m:MemoryUnit {id:$unit}) RETURN m.content",
            new Dictionary<string, object> { ["caseId"] = caseId, ["unit"] = unit }))
            .ShouldHaveSingleItem().Values[0]!.ToString().ShouldBe(controlContent);
        (await graph.Connection.GetDatabase().KeyExistsAsync(tenant)).ShouldBeFalse();
        IDatabase ownership = redis.Connection.GetDatabase();
        (await ownership.KeyExistsAsync(TenantIngestionOwnership.Operations(tenant))).ShouldBeFalse();
        (await ownership.SetLengthAsync(TenantIngestionOwnership.Operations(otherTenant))).ShouldBe(0);
        (await ownership.KeyExistsAsync(TenantIngestionOwnership.Fence(tenant))).ShouldBeTrue();
    }

    [Fact]
    public async Task OverlappingActualSameUnitGraphWritesRetainIndependentAuthorityUntilEachAcknowledgement()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = "tenant-overlap-" + Guid.NewGuid().ToString("N");
        await redis.Connection.GetDatabase().StringSetAsync(RetryWorkflowHistory.Coverage(tenant), RetryWorkflowHistory.ReconciledCoverage);
        var input = Hexalith.Memories.TestHelpers.Factories.IndexInputFactory.Create(tenantId: tenant, memoryUnitId: "same-unit", caseId: "case",
            sourceUri: "urn:synthetic:overlap", content: "synthetic overlapping producer") with { CausationId = null, CorrelationId = null };
        var firstRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bothEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int started = 0;
        // Command construction happens before admission. Pause after Redis has
        // granted each operation so cleanup observes two independent writers.
        IDatabase db = redis.Connection.GetDatabase();
        IDatabase paused = RetryDatabaseInterception.Create(db,
            (script, _) => script.Contains("tenant-ingestion-operation-capacity", StringComparison.Ordinal),
            () => Task.CompletedTask,
            after: async () =>
            {
                int order = Interlocked.Increment(ref started);
                if (order == 2) { bothEntered.TrySetResult(); }
                await (order == 1 ? firstRelease : secondRelease).Task.WaitAsync(token);
            });
        var ownership = Substitute.For<IConnectionMultiplexer>();
        ownership.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(paused);
        var activity = new IndexGraphActivity(graph.Connection, new GraphQueryBuilder(),
            NullLogger<IndexGraphActivity>.Instance, payloadStore: null, redis: ownership);
        Task first = activity.RunAsync(null!, input);
        Task second = activity.RunAsync(null!, input);
        try
        {
            await bothEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            (await db.SetLengthAsync(TenantIngestionOwnership.Operations(tenant))).ShouldBe(2);
            firstRelease.SetResult();
            await (await Task.WhenAny(first, second)).WaitAsync(token);
            await Should.ThrowAsync<InvalidOperationException>(() => Cleanup(redis.Connection, null).RunAsync(null!, new(tenant)));
            using IConnectionMultiplexer restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
            (await restarted.GetDatabase().SetLengthAsync(TenantIngestionOwnership.Operations(tenant))).ShouldBe(1);
            secondRelease.TrySetResult(); await Task.WhenAll(first, second);
            (await Cleanup(restarted, null).RunAsync(null!, new(tenant))).ShouldBeTrue();
            (await graph.Connection.GetDatabase().KeyExistsAsync(tenant)).ShouldBeTrue();
            await new DeleteFalkorDbGraphFinalizerActivity(graph.Connection, NullLogger<DeleteFalkorDbGraphFinalizerActivity>.Instance).RunAsync(null!, new(tenant));
            (await graph.Connection.GetDatabase().KeyExistsAsync(tenant)).ShouldBeFalse();
            await Should.ThrowAsync<InvalidOperationException>(() => activity.RunAsync(null!, input));
            (await graph.Connection.GetDatabase().KeyExistsAsync(tenant)).ShouldBeFalse();
        }
        finally { firstRelease.TrySetResult(); secondRelease.TrySetResult(); await Task.WhenAll(first, second); }
    }

    [Theory]
    [InlineData("timeout", "REFERENCES")]
    [InlineData("lost-reply", "REFERENCES")]
    [InlineData("mandatory constraint violation: edge with relationship-type ANNOTATES missing property required", "REFERENCES")]
    [InlineData("mandatory constraint violation: edge with relationship-type REFERENCES missing property ", "REFERENCES")]
    [InlineData("ERR unexpected graph write failure", "REFERENCES")]
    [InlineData("mandatory constraint violation: edge with relationship-type REFERENCES missing property required", null)]
    public async Task UnconfirmedGraphWriteKeepsOwnershipAndBlocksErasure(string failure, string? restoreRelationship)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = $"tenant-restore-unconfirmed-{Guid.NewGuid():N}";
        IDatabase db = redis.Connection.GetDatabase();
        Exception error = failure switch
        {
            "timeout" => new TimeoutException("Timed out waiting for the graph reply."),
            "lost-reply" => new RedisConnectionException(ConnectionFailureType.SocketFailure, "The graph reply was lost."),
            _ => new RedisServerException(failure),
        };

        Exception? observed = await Record.ExceptionAsync(() => TenantIngestionOwnership.GraphWriteAsync(
            db, tenant, () => Task.FromException(error), token, restoreRelationship));
        observed.ShouldBeSameAs(error);
        RedisValue ownedOperation = (await db.SetMembersAsync(TenantIngestionOwnership.Operations(tenant))).ShouldHaveSingleItem();
        await AssertUnresolvedWriteBlocksErasureAsync(db, tenant, ownedOperation, token);
    }

    [Fact]
    public async Task CallerCancellationRetainsOwnershipAfterTheDispatchedWriteCompletesLate()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = $"tenant-restore-canceled-{Guid.NewGuid():N}";
        IDatabase db = redis.Connection.GetDatabase();
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(token);
        var dispatched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reply = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task write = TenantIngestionOwnership.GraphWriteAsync(
            db, tenant, () =>
            {
                dispatched.SetResult();
                return reply.Task;
            }, caller.Token, restoreRelationship: "REFERENCES");

        await dispatched.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
        RedisValue ownedOperation = (await db.SetMembersAsync(TenantIngestionOwnership.Operations(tenant))).ShouldHaveSingleItem();
        caller.Cancel();
        OperationCanceledException canceled = await Should.ThrowAsync<OperationCanceledException>(
            () => write.WaitAsync(TimeSpan.FromSeconds(5), token));
        canceled.CancellationToken.ShouldBe(caller.Token);
        (await db.SetMembersAsync(TenantIngestionOwnership.Operations(tenant))).ShouldBe([ownedOperation]);
        reply.SetResult();
        await reply.Task;
        await AssertUnresolvedWriteBlocksErasureAsync(db, tenant, ownedOperation, token);
    }

    [Fact]
    public async Task CancellationWithAnAcknowledgedGraphWriteSettlesOnlyThatOperation()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = $"tenant-ack-{Guid.NewGuid():N}";
        string peer = tenant + "-peer";
        IDatabase db = redis.Connection.GetDatabase();
        string pending = await TenantIngestionOwnership.BeginOperationAsync(db, tenant, token);
        string other = await TenantIngestionOwnership.BeginOperationAsync(db, peer, token);
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(token);
        var dispatched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reply = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task write = TenantIngestionOwnership.GraphWriteAsync(db, tenant, () =>
        {
            dispatched.SetResult();
            return reply.Task;
        }, caller.Token);

        await dispatched.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
        (await db.SetLengthAsync(TenantIngestionOwnership.Operations(tenant))).ShouldBe(2);
        caller.Cancel();
        reply.SetResult();
        await Should.ThrowAsync<OperationCanceledException>(() => write);
        await AssertUnresolvedWriteBlocksErasureAsync(db, tenant, pending, token);
        (await db.SetMembersAsync(TenantIngestionOwnership.Operations(peer))).ShouldBe([(RedisValue)other]);
        (await db.KeyExistsAsync(TenantIngestionOwnership.Fence(peer))).ShouldBeFalse();
    }

    [Fact]
    public async Task RestoreRollbackSettlementFailurePreservesBothErrorsAndUnresolvedOwnership()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = $"tenant-restore-settlement-failure-{Guid.NewGuid():N}";
        IDatabase db = redis.Connection.GetDatabase();
        IDatabase settlementUnavailable = Substitute.For<IDatabase>();
        settlementUnavailable.ScriptEvaluateAsync(
                Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(call => db.ScriptEvaluateAsync(
                call.Arg<string>(), call.Arg<RedisKey[]>(), call.Arg<RedisValue[]>(), call.Arg<CommandFlags>()));
        var settlementError = new RedisConnectionException(ConnectionFailureType.SocketFailure, "Ownership settlement unavailable.");
        settlementUnavailable.SetRemoveAsync(TenantIngestionOwnership.Operations(tenant), Arg.Any<RedisValue>())
            .Returns(Task.FromException<bool>(settlementError));
        var rejection = new RedisServerException("mandatory constraint violation: edge with relationship-type REFERENCES missing property required");

        AggregateException observed = await Should.ThrowAsync<AggregateException>(() => TenantIngestionOwnership.GraphWriteAsync(
            settlementUnavailable, tenant, () => Task.FromException(rejection), token, restoreRelationship: "REFERENCES"));
        observed.InnerExceptions.ShouldBe([rejection, settlementError]);
        RedisValue ownedOperation = (await db.SetMembersAsync(TenantIngestionOwnership.Operations(tenant))).ShouldHaveSingleItem();
        await AssertUnresolvedWriteBlocksErasureAsync(db, tenant, ownedOperation, token);
    }

    [Theory]
    [InlineData("tenant")]
    [InlineData("case")]
    [InlineData("source")]
    [InlineData("workflow")]
    [InlineData("predecessor")]
    [InlineData("case-control")]
    [InlineData("source-control")]
    [InlineData("workflow-control")]
    [InlineData("predecessor-control")]
    public async Task InvalidAdmissionIdentityFailsBeforeAnyDurablePreparation(string invalid)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = "invalid-" + Guid.NewGuid().ToString("N"), workflow = "workflow";
        var input = Input(tenant) with { RefreshExistingSource = true, IdempotencyToken = "retry", SourceRevisionNumber = 1 };
        input = invalid switch
        {
            "tenant" => input with { TenantId = new string('t', 129) },
            "case" => input with { CaseId = new string('c', 513) },
            "source" => input with { SourceUri = new string('s', 4097) },
            "predecessor" => input with { ExpectedMemoryUnitId = new string('p', 513) },
            "case-control" => input with { CaseId = "case\ninvalid" },
            "source-control" => input with { SourceUri = "urn:source\ninvalid" },
            "predecessor-control" => input with { ExpectedMemoryUnitId = "unit\ninvalid" },
            _ => input,
        };
        if (invalid.StartsWith("workflow", StringComparison.Ordinal)) { workflow = invalid == "workflow" ? new string('w', 513) : "workflow\ninvalid"; }
        var inventory = Inventory(redis.Connection);
        await Should.ThrowAsync<ArgumentException>(() => inventory.AdmitAsync(workflow, input, token));
        IngestionIdentityGuard.Input(Input(tenant));
        if (!invalid.StartsWith("workflow", StringComparison.Ordinal))
        {
            await Should.ThrowAsync<ArgumentException>(() => new RefreshPublicationStore(redis.Connection, inventory, graph.Connection).PrepareAsync(input, token));
        }
        (await redis.Connection.GetDatabase().KeyExistsAsync(TenantIngestionOwnership.Key(input.TenantId))).ShouldBeFalse();
        (await redis.Connection.GetDatabase().KeyExistsAsync(TenantIngestionOwnership.Operations(input.TenantId))).ShouldBeFalse();
    }

    [Fact]
    public async Task AcceptedIdentityBoundariesRemainReadableThroughActualPublicSdk()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = "boundary-" + Guid.NewGuid().ToString("N"); tenant = tenant.PadRight(128, 't');
        string workflow = new('w', 512), unit = new('u', 512), caseId = new('c', 512), source = "urn:" + new string('s', 4092);
        var inventory = Inventory(redis.Connection);
        IngestionInput input = Input(tenant) with { CaseId = caseId, SourceUri = source, ExpectedMemoryUnitId = unit };
        await inventory.AdmitAsync(workflow, input, token);
        await inventory.RecordCandidateAsync(tenant, source, workflow, unit, token);
        await inventory.CompleteAsync(tenant, source, workflow, caseId, unit, token);
        WebApplicationBuilder builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(inventory);
        builder.Services.AddSingleton(Substitute.For<IIngestionWorkflowStateReader>());
        builder.Services.AddSingleton(new SourceInventoryFailureReconciler(redis.Connection, graph.Connection, new GraphQueryBuilder(), Payloads(state.DaprClient, redis.Connection), inventory, workflowClient: NSubstitute.Substitute.For<Dapr.Workflow.IDaprWorkflowClient>()));
        await using WebApplication app = builder.Build();
        app.Use((context, next) => { context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ServerTenantClaimsTransformation.TenantClaimType, tenant)], "boundary-test")); return next(context); });
        app.MapSourceInventoryEndpoints(); await app.StartAsync(token);
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var sdk = new MemoriesClient(http, Options.Create(new MemoriesClientOptions()), NullLogger<MemoriesClient>.Instance);
        SourceInventoryEntry entry = (await sdk.GetSourceInventoryAsync(tenant, source, ct: token)).Entries.ShouldHaveSingleItem();
        entry.CaseId.ShouldBe(caseId); entry.WorkflowInstanceId.ShouldBe(workflow); entry.MemoryUnitId.ShouldBe(unit); entry.CandidateMemoryUnitId.ShouldBe(unit);
    }

    private async Task AssertUnresolvedWriteBlocksErasureAsync(IDatabase db, string tenant, RedisValue ownedOperation, CancellationToken token)
    {
        InvalidOperationException unresolved = await Should.ThrowAsync<InvalidOperationException>(
            () => TenantIngestionOwnership.PurgeAsync(redis.Connection, tenant, payloads: null, token));
        unresolved.Message.ShouldBe("tenant-ingestion-write-completion-unresolved");
        (await db.KeyExistsAsync(TenantIngestionOwnership.Fence(tenant))).ShouldBeTrue();

        bool dispatched = false;
        InvalidOperationException erased = await Should.ThrowAsync<InvalidOperationException>(
            () => TenantIngestionOwnership.GraphWriteAsync(
                db, tenant, () =>
                {
                    dispatched = true;
                    return Task.CompletedTask;
                }, token, restoreRelationship: "REFERENCES"));
        erased.Message.ShouldEndWith("tenant-ingestion-erased");
        dispatched.ShouldBeFalse();
        (await db.SetMembersAsync(TenantIngestionOwnership.Operations(tenant))).ShouldBe([ownedOperation]);
    }

    private static IngestionInput Input(string tenant) => new() { TenantId = tenant, CaseId = "case", SourceUri = "urn:synthetic:tenant-purge",
        SourceType = SourceType.File, ContentType = "text/plain", ContentBytes = [1, 2, 3], IngestedBy = "synthetic" };
    private static SourceInventoryStore Inventory(IConnectionMultiplexer connection)
        => new(connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "TenantLifecycleTests"));
    private static DaprWorkflowPayloadStore Payloads(DaprClient dapr, IConnectionMultiplexer connection)
        => new(dapr, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, connection);
    private static DeleteTenantDataKeysActivity Cleanup(IConnectionMultiplexer connection, IWorkflowPayloadStore? payloads)
        => new(connection, Substitute.For<IAggregateCaseMappingStore>(), Substitute.For<IObservedEventTypeStore>(),
            Substitute.For<IHostApplicationLifetime>(), NullLogger<DeleteTenantDataKeysActivity>.Instance, payloads, Substitute.For<IDaprWorkflowClient>(), Options.Create(new NaturalLanguageDescriptionOptions()));
}
