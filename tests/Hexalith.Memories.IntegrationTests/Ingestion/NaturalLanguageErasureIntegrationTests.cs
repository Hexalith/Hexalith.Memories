#pragma warning disable DAPR_CONVERSATION
namespace Hexalith.Memories.IntegrationTests.Ingestion;

using Dapr.Workflow;
using Dapr.AI.Conversation;
using Dapr.Actors;
using Dapr.Actors.Client;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Migration;
using Hexalith.Memories.Server.NaturalLanguage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using StackExchange.Redis;
using NRedisStack.RedisStackCommands;

/// <summary>Physical Redis adapter controls for fenced legacy migration, retry queues and bounded exact-unit discovery.</summary>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class NaturalLanguageErasureIntegrationTests(RedisStackFixture redis, FalkorDbFixture graph) : IClassFixture<FalkorDbFixture>
{
    [Theory]
    [InlineData("complete", false)]
    [InlineData("complete", true)]
    [InlineData("requeue", false)]
    [InlineData("requeue", true)]
    [InlineData("dead", false)]
    [InlineData("dead", true)]
    public async Task LegacyRetryMutationRequiresTheObservedHashToRemainAbsent(string operation, bool enqueueConcurrently)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = $"legacy-retry-hash-race-{Guid.NewGuid():N}";
        const string Unit = "unit";
        var record = Record(tenant, Unit);
        string original = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record);
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string livePayloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);
        IDatabase db = redis.Connection.GetDatabase();
        _ = await db.SortedSetAddAsync(live, original, record.QueuedAtTicks);
        var concurrent = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        bool reachedMutation = false;
        IDatabase intercepted = RetryDatabaseInterception.Create(db,
            (script, values) => script.Contains("nl-retry-atomic-move-v3", StringComparison.Ordinal) && values[2] == operation,
            async () =>
            {
                reachedMutation = true;
                (await db.HashGetAsync(livePayloads, Unit)).HasValue.ShouldBeFalse();
                if (enqueueConcurrently)
                {
                    await concurrent.EnqueueAsync(record, token);
                }
            });
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var registry = new FailedNaturalLanguageEmbeddingRegistry(connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);

        if (operation == "complete")
        {
            await registry.CompleteAsync(record, token);
        }
        else
        {
            bool deadLettered = await registry.IncrementAttemptsAsync(record, operation == "dead" ? 1 : 5, token);
            deadLettered.ShouldBe(operation == "dead" && !enqueueConcurrently);
        }

        reachedMutation.ShouldBeTrue();
        bool queued = enqueueConcurrently || operation == "requeue";
        bool deadLetteredSuccessfully = !enqueueConcurrently && operation == "dead";
        // EnqueueAsync atomically replaces a same-unit legacy JSON member instead of leaving a split duplicate.
        (await db.SortedSetScoreAsync(live, original)).HasValue.ShouldBeFalse();
        (await db.SortedSetScoreAsync(live, Unit)).ShouldBe(queued ? record.QueuedAtTicks : null);
        (await db.SortedSetScoreAsync(dead, Unit)).ShouldBe(deadLetteredSuccessfully ? record.QueuedAtTicks : null);
        (await db.SetContainsAsync(FailedNaturalLanguageEmbeddingRegistry.TenantBacklogKey, tenant)).ShouldBe(queued);
        (await db.KeyExistsAsync(FailedNaturalLanguageEmbeddingRegistry.LineageKey(tenant, Unit)))
            .ShouldBe(!enqueueConcurrently && operation == "complete");
        if (enqueueConcurrently)
        {
            (await db.HashGetAsync(livePayloads, Unit)).ToString().ShouldBe(original);
            (await db.HashGetAsync(deadPayloads, Unit)).HasValue.ShouldBeFalse();
        }
        else
        {
            var incremented = record with { Attempts = 1 };
            RedisValue livePayload = await db.HashGetAsync(livePayloads, Unit);
            RedisValue deadPayload = await db.HashGetAsync(deadPayloads, Unit);
            FailedNaturalLanguageEmbeddingRegistry.TryDeserialize(livePayload.ToString())
                .ShouldBe(operation == "requeue" ? incremented : null);
            FailedNaturalLanguageEmbeddingRegistry.TryDeserialize(deadPayload.ToString())
                .ShouldBe(operation == "dead" ? incremented : null);
        }
    }

    [Fact]
    public async Task LargeAccumulatedDeadQueueTrimUsesBoundedLuaExpansionAndPreservesNewestPayloads()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "large-trim-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        const int count = 20_000;
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant),
            Enumerable.Range(0, count).Select(i => new SortedSetEntry("old-" + i, i)).ToArray());
        await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant),
            Enumerable.Range(0, count).Select(i => new HashEntry("old-" + i, "old-payload-" + i)).ToArray());
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { DeadRetryQueueMaxEntries = 2 }));
        var record = Record(tenant, "newest") with { QueuedAtTicks = count + 1 };
        await registry.EnqueueAsync(record, token);
        (await registry.IncrementAttemptsAsync(record, 1, token)).ShouldBeTrue();
        (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant))).Select(value => value.ToString())
            .ShouldBe(new[] { "old-19999", "newest" });
        (await db.HashLengthAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant))).ShouldBe(2);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), "old-19999")).ToString().ShouldBe("old-payload-19999");
        FailedNaturalLanguageEmbeddingRegistry.TryDeserialize((await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), "newest")).ToString())
            .ShouldBe(record with { Attempts = 1 });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ExactRetryAdmissionRejectsRecordReplacementDuringDescriptionOrEmbedding(bool duringEmbedding, bool classifyRetry)
    {
        string tenant = "retry-replaced-" + Guid.NewGuid().ToString("N");
        var token = TestContext.Current.CancellationToken;
        IDatabase db = redis.Connection.GetDatabase();
        const string unit = "victim";
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit), [new("tenantId", tenant), new("id", unit), new("caseId", "case"), new("memoryUnitId", unit), new("content", "canonical")]);
        string output = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit);
        await db.HashSetAsync(output, Fields(unit, "prior-canonical-description"));
        byte[] before = (byte[])(await db.ExecuteAsync("DUMP", output))!;
        var config = EmbeddingProviderDefaults.Google();
        db.FT().Create(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenant),
            IndexSchemaDefinitions.CreateNaturalLanguageSemanticParams(tenant), IndexSchemaDefinitions.CreateNaturalLanguageSemanticSchema(config.Dimensions));
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var record = Record(tenant, unit) with { EmbeddingDimensions = config.Dimensions, EmbeddingModel = config.Model };
        var replacement = record with { TruncatedRawJsonPayload = "newer-raw-payload", QueuedAtTicks = 2 };
        await registry.EnqueueAsync(record, token);
        var conversation = Substitute.For<DaprConversationClient>(null!, new HttpClient(), null!);
        conversation.ConverseAsync(Arg.Any<IReadOnlyList<ConversationInput>>(), Arg.Any<ConversationOptions>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            if (!duringEmbedding) await registry.EnqueueAsync(replacement, token);
            return new ConversationResponse([new ConversationResponseResult([new ConversationResultChoice(null, 0, new ResultMessage("A stale action occurred."))])], string.Empty);
        });
        var environment = Substitute.For<IHostEnvironment>(); environment.EnvironmentName.Returns("Development");
        var embedding = Substitute.For<EmbeddingClient>(Substitute.For<IHttpClientFactory>(), Substitute.For<Dapr.Client.DaprClient>(), new ConfigurationBuilder().Build(), environment);
        embedding.PrimeApiKeyAsync(Arg.Any<string>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        embedding.GenerateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            if (duringEmbedding) await registry.EnqueueAsync(replacement, token);
            return new float[config.Dimensions];
        });
        var actors = Substitute.For<IActorProxyFactory>(); var limiter = Substitute.For<IEmbeddingRateLimiterActor>();
        limiter.TryConsumeWithCeilingAsync(Arg.Any<int>()).Returns(true);
        limiter.TryConsumeRetryWithCeilingAsync(Arg.Any<int>()).Returns(true);
        actors.CreateActorProxy<IEmbeddingRateLimiterActor>(Arg.Any<ActorId>(), Arg.Any<string>()).Returns(limiter);
        var provider = Substitute.For<ITenantEmbeddingConfigProvider>(); provider.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(config);
        var options = new NaturalLanguageDescriptionOptions { RetryBackpressureEnabled = classifyRetry };
        var monitor = Substitute.For<IOptionsMonitor<NaturalLanguageDescriptionOptions>>();
        monitor.CurrentValue.Returns(options);
        using var services = new ServiceCollection().AddLogging().AddKeyedSingleton<IConnectionMultiplexer>("redis", redis.Connection)
            .AddSingleton(conversation).AddSingleton(Options.Create(options)).AddSingleton(monitor).AddSingleton(embedding)
            .AddSingleton(actors).AddSingleton(provider).AddSingleton(Substitute.For<IJitterSource>()).BuildServiceProvider();
        var result = await new RetryNaturalLanguageEmbeddingActivity(redis.Connection, services).RunAsync(Substitute.For<WorkflowActivityContext>(),
            new(tenant, unit, string.Empty, record.EventType, null, "case", config.Provider, config.Model, config.Dimensions));
        result.Indexed.ShouldBeFalse(); result.Reason.ShouldBe("retry-payload-retired");
        ((byte[])(await db.ExecuteAsync("DUMP", output))!).ShouldBe(before);
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, unit)).ShouldBe(replacement);
        if (!duringEmbedding) _ = embedding.DidNotReceiveWithAnyArgs().GenerateAsync(default!, default!, default!, default);
        _ = limiter.Received(duringEmbedding && classifyRetry ? 1 : 0).TryConsumeRetryWithCeilingAsync(config.RateLimitPerMinute);
        _ = limiter.Received(duringEmbedding && !classifyRetry ? 1 : 0).TryConsumeWithCeilingAsync(config.RateLimitPerMinute);
        _ = limiter.DidNotReceive().TryConsumeLiveWithCeilingAsync(Arg.Any<int>());
    }

    [Fact]
    public void OwnedContainerConnectionStringUsesExplicitLoopbackIpAcceptedByWorkflowFixture()
    {
        string connection = RedisStackFixture.OwnedLoopbackConnectionString(16388);
        var endpoint = ConfigurationOptions.Parse(connection).EndPoints.Single().ShouldBeOfType<System.Net.IPEndPoint>();
        endpoint.Address.ShouldBe(System.Net.IPAddress.Loopback);
        endpoint.Port.ShouldBe(16388);
    }

    [Fact]
    public async Task RefusedUnknownLegacyDiscoveryNeverMutatesForeignRawHashOrInventory()
    {
        string tenant = "foreign-discovery-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        db.FT().Create(IndexSchemaDefinitions.GetSemanticIndexName(tenant),
            IndexSchemaDefinitions.CreateSemanticParams(tenant), IndexSchemaDefinitions.CreateSemanticSchema(1));
        string key = IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "victim");
        key.ShouldBe(IndexSchemaDefinitions.BuildSemanticKey(tenant, "nl:victim"));
        await db.HashSetAsync(key, [.. Fields("nl:victim", "foreign-private-content"), new("tenantId", tenant)]);
        byte[] before = (byte[])(await db.ExecuteAsync("DUMP", key))!;
        var error = await Should.ThrowAsync<InvalidOperationException>(() => SemanticKeyDiscovery.RegisterLegacyKeysAsync(db, tenant, "victim", TestContext.Current.CancellationToken));
        error.Message.ShouldBe("source-publication-legacy-owner-reconciliation-required");
        ((byte[])(await db.ExecuteAsync("DUMP", key))!).ShouldBe(before);
        (await db.HashGetAsync(key, "publicationVisible")).HasValue.ShouldBeFalse();
        (await db.SetContainsAsync(SourcePublicationVisibility.Keys(tenant, "victim"), key)).ShouldBeFalse();
        (await db.StringGetAsync(SourcePublicationVisibility.KeyProvenance(tenant, "victim"))).HasValue.ShouldBeFalse();
    }

    [Fact]
    public async Task OverflowMovesValidNoncanonicalJsonUsingItsActualObservedBytes()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "formatted-retry-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        var victim = Record(tenant, "victim") with { QueuedAtTicks = 1 };
        var survivor = Record(tenant, "survivor") with { QueuedAtTicks = 2 };
        await registry.EnqueueAsync(victim, token);
        string raw = System.Text.Json.JsonSerializer.Serialize(victim, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { WriteIndented = true });
        raw.ShouldNotBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(victim));
        FailedNaturalLanguageEmbeddingRegistry.TryDeserialize(raw).ShouldBe(victim);
        await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "victim", raw);
        await registry.EnqueueAsync(survivor, token);
        (await db.SortedSetLengthAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant))).ShouldBe(1);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "victim")).HasValue.ShouldBeFalse();
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), "victim")).ToString().ShouldBe(raw);
        (await registry.DequeueBatchAsync(tenant, 1, token)).ShouldHaveSingleItem().ShouldBe(survivor);
    }

    [Theory]
    [InlineData("enqueue")]
    [InlineData("requeue")]
    [InlineData("dead")]
    [InlineData("overflow")]
    public async Task WrongTypeDestinationCannotDeleteOrOverwriteAdmittedLivePayload(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "queue-wrongtype-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1 }));
        var original = Record(tenant, "victim");
        await registry.EnqueueAsync(original, token);
        RedisValue bytes = await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "victim");
        await db.StringSetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), "malformed-destination");
        await Should.ThrowAsync<RedisServerException>(async () =>
        {
            if (mode is "enqueue" or "overflow") await registry.EnqueueAsync(Record(tenant, mode == "overflow" ? "next" : "victim"), token);
            else await registry.IncrementAttemptsAsync(original, mode == "dead" ? 1 : 10, token);
        });
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "victim")).ShouldBe(bytes);
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), "victim")).ShouldNotBeNull();
        (await db.StringGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant))).ToString().ShouldBe("malformed-destination");
    }

    /// <summary>
    /// Verifies mixed Distinct Legacy Alias Preserves Modern Progress And Remains For Reconciliation.
    /// </summary>
    [Fact]
    public async Task MixedDistinctLegacyAliasPreservesModernProgressAndRemainsForReconciliation()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "mixed-alias-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var modern = Record(tenant, "victim") with { QueuedAtTicks = 20, TruncatedRawJsonPayload = "modern-content" };
        await registry.EnqueueAsync(modern, token);
        string alias = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(modern with { QueuedAtTicks = 1, TruncatedRawJsonPayload = "old-content" });
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), alias, 1);
        (await registry.DequeueBatchAsync(tenant, 1, token)).ShouldHaveSingleItem().ShouldBe(modern);
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), alias)).ShouldBe(1);
        (await registry.DequeueBatchAsync(tenant, 1, token)).ShouldHaveSingleItem().ShouldBe(modern);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "victim")).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(modern));
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), alias, 1);
        await Task.WhenAll(registry.DequeueBatchAsync(tenant, 1, token), FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(db, tenant, "victim", token));
        (await registry.DequeueBatchAsync(tenant, 1, token)).ShouldBeEmpty();
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "victim")).HasValue.ShouldBeFalse();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task UnitAndCaseDeletionPreserveForeignRawSemanticHashAtOverlappingLegacyName(bool caseDeletion, bool reverse)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "namespace-survivor-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        string erased = reverse ? "nl:victim" : "victim";
        string survivor = reverse ? "victim" : "nl:victim";
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, erased);
        string key = IndexSchemaDefinitions.BuildSemanticKey(tenant, "nl:victim");
        key.ShouldBe(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "victim"));
        await db.HashSetAsync(key, Fields(survivor, "unrelated-private-content"));
        HashEntry[] before = await db.HashGetAllAsync(key);
        if (caseDeletion) await new DeleteCaseProjectionActivity(redis.Connection, graph.Connection, new GraphQueryBuilder(), workflowClient: Substitute.For<IDaprWorkflowClient>())
            .RunAsync(null!, new(tenant, "case", [erased]));
        else await new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, new GraphQueryBuilder(), workflowClient: Substitute.For<IDaprWorkflowClient>())
            .RunAsync(null!, new(tenant, "case", erased, []));
        (await db.HashGetAllAsync(key)).OrderBy(field => field.Name.ToString()).ShouldBe(before.OrderBy(field => field.Name.ToString()));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("foreign-unit")]
    [InlineData("foreign-tenant")]
    [InlineData("foreign-case")]
    [InlineData("removed-after-read")]
    [InlineData("source-changed-after-read")]
    [InlineData("missing-source")]
    [InlineData("empty-source")]
    public async Task NamespaceMigrationRefusesUnprovenLiveOwnershipAtomicallyAcrossRestart(string defect)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "namespace-orphan-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        string syntactic = IndexSchemaDefinitions.BuildSyntacticKey(tenant, "victim");
        string legacy = IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "victim");
        string canonical = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "victim");
        await db.HashSetAsync(legacy, Fields("victim", "retained-orphan"));
        if (defect != "missing") await db.HashSetAsync(syntactic, MigrationOwner(tenant, "victim"));
        if (defect == "foreign-unit") await db.HashSetAsync(syntactic, "id", "foreign");
        if (defect == "foreign-tenant") await db.HashSetAsync(syntactic, "tenantId", "foreign");
        if (defect == "foreign-case") await db.HashSetAsync(syntactic, "caseId", "foreign");
        if (defect == "missing-source") await db.HashDeleteAsync(syntactic, "sourceUri");
        if (defect == "empty-source") await db.HashSetAsync(syntactic, "sourceUri", string.Empty);
        string survivor = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "survivor");
        await db.HashSetAsync(survivor, Fields("survivor", "unrelated-live-content"));
        var retained = await db.HashGetAllAsync(legacy);
        var survivorBytes = await db.HashGetAllAsync(survivor);
        IDatabase migrationDb = db;
        if (defect.EndsWith("after-read", StringComparison.Ordinal))
        {
            migrationDb = Substitute.For<IDatabase>();
            migrationDb.HashGetAsync((RedisKey)syntactic, (RedisValue)"sourceUri", Arg.Any<CommandFlags>()).Returns(async _ =>
            {
                var observed = await db.HashGetAsync(syntactic, "sourceUri");
                if (defect == "removed-after-read") await db.KeyDeleteAsync(syntactic);
                else
                {
                    await db.HashSetAsync(syntactic, "sourceUri", "urn:replacement");
                    await db.StringSetAsync(SourceInventoryStore.BuildKey(tenant, "urn:replacement"), """{"admissionClosed":true}""");
                }
                return observed;
            });
            migrationDb.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
                .Returns(call => db.ScriptEvaluateAsync(call.Arg<string>(), call.Arg<RedisKey[]>(), call.Arg<RedisValue[]>()));
        }
        (await Should.ThrowAsync<InvalidOperationException>(() => RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(migrationDb, tenant, "victim", token)))
            .Message.ShouldBe("nl-namespace-live-owner-reconciliation-required");
        (await db.HashGetAllAsync(legacy)).ShouldBe(retained, ignoreOrder: true);
        (await db.KeyExistsAsync(canonical)).ShouldBeFalse();
        (await db.HashGetAllAsync(survivor)).ShouldBe(survivorBytes, ignoreOrder: true);
        (await db.SetMembersAsync(TenantIngestionOwnership.Key(tenant))).ShouldBeEmpty();
        (await db.SetMembersAsync(SourcePublicationVisibility.Keys(tenant, "victim"))).ShouldBeEmpty();
        using var restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        if (defect == "source-changed-after-read")
        {
            // A fresh observation sees the replacement source. Its own closed admission,
            // rather than the stale source URI, must now prevent activation without enrollment.
            await RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(restarted.GetDatabase(), tenant, "victim", token);
            (await db.HashGetAsync(syntactic, "sourceUri")).ToString().ShouldBe("urn:replacement");
            (await db.StringGetAsync(SourceInventoryStore.BuildKey(tenant, "urn:replacement"))).ToString().ShouldBe("""{"admissionClosed":true}""");
        }
        else
        {
            (await Should.ThrowAsync<InvalidOperationException>(() => RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(restarted.GetDatabase(), tenant, "victim", token)))
                .Message.ShouldBe("nl-namespace-live-owner-reconciliation-required");
        }
        (await db.HashGetAllAsync(legacy)).ShouldBe(retained, ignoreOrder: true);
        (await db.KeyExistsAsync(canonical)).ShouldBeFalse();
        (await db.HashGetAllAsync(survivor)).ShouldBe(survivorBytes, ignoreOrder: true);
        (await db.SetMembersAsync(TenantIngestionOwnership.Key(tenant))).ShouldBeEmpty();
        (await db.SetMembersAsync(SourcePublicationVisibility.Keys(tenant, "victim"))).ShouldBeEmpty();
        // Only this fixture can reconcile its missing ownership or reopen its known source.
        if (defect == "source-changed-after-read")
            await db.StringSetAsync(SourceInventoryStore.BuildKey(tenant, "urn:replacement"), """{"admissionClosed":false}""");
        else await db.HashSetAsync(syntactic, MigrationOwner(tenant, "victim"));
        await RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(restarted.GetDatabase(), tenant, "victim", token);
        (await db.KeyExistsAsync(legacy)).ShouldBeFalse();
        (await db.HashGetAllAsync(canonical)).ShouldBe(retained, ignoreOrder: true);
        (await db.HashGetAllAsync(survivor)).ShouldBe(survivorBytes, ignoreOrder: true);
    }

    [Theory]
    [InlineData("legacy-unit")]
    [InlineData("legacy-tenant")]
    [InlineData("legacy-fields")]
    [InlineData("canonical-unit")]
    [InlineData("canonical-tenant")]
    [InlineData("canonical-case")]
    [InlineData("canonical-fields")]
    public async Task NamespaceMigrationNeverEnrollsForeignOrMalformedLegacyOrCanonicalKeys(string defect)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "namespace-unproven-hash-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        string source = IndexSchemaDefinitions.BuildSyntacticKey(tenant, "victim");
        string legacy = IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "victim");
        string canonical = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "victim");
        string survivor = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "survivor");
        await db.HashSetAsync(source, MigrationOwner(tenant, "victim"));
        await db.HashSetAsync(legacy, Fields("victim", "retained-legacy-content"));
        await db.HashSetAsync(canonical, Fields("victim", "retained-canonical-content"));
        await db.HashSetAsync(survivor, Fields("survivor", "unrelated-content"));
        bool legacyDefect = defect.StartsWith("legacy", StringComparison.Ordinal);
        string changed = legacyDefect ? legacy : canonical;
        if (defect.EndsWith("unit", StringComparison.Ordinal)) await db.HashSetAsync(changed, "memoryUnitId", "foreign-unit");
        if (defect.EndsWith("tenant", StringComparison.Ordinal)) await db.HashSetAsync(changed, "tenantId", "foreign-tenant");
        if (defect.EndsWith("case", StringComparison.Ordinal)) await db.HashSetAsync(changed, "caseId", "foreign-case");
        if (defect.EndsWith("fields", StringComparison.Ordinal)) await db.HashDeleteAsync(changed, "embedding");
        var before = new Dictionary<string, HashEntry[]>();
        foreach (string key in new[] { source, legacy, canonical, survivor }) before[key] = await db.HashGetAllAsync(key);
        string reason = legacyDefect ? "nl-namespace-legacy-owner-reconciliation-required" : "nl-namespace-canonical-owner-reconciliation-required";
        (await Should.ThrowAsync<InvalidOperationException>(() => RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(db, tenant, "victim", token)))
            .Message.ShouldBe(reason);
        using var restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        (await Should.ThrowAsync<InvalidOperationException>(() => RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(restarted.GetDatabase(), tenant, "victim", token)))
            .Message.ShouldBe(reason);
        foreach (var row in before) (await db.HashGetAllAsync(row.Key)).ShouldBe(row.Value, ignoreOrder: true);
        (await db.SetMembersAsync(TenantIngestionOwnership.Key(tenant))).ShouldBeEmpty();
        (await db.SetMembersAsync(SourcePublicationVisibility.Keys(tenant, "victim"))).ShouldBeEmpty();
    }

    private static HashEntry[] MigrationOwner(string tenant, string unit) =>
        [new("id", unit), new("tenantId", tenant), new("caseId", "case"), new("sourceUri", "urn:synthetic:" + unit)];

    [Fact]
    public async Task NamespaceMigrationInventoryCapacityRefusesExplicitlyAndPreservesLegacyBytes()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "namespace-capacity-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        string legacy = IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "victim");
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, "victim"), MigrationOwner(tenant, "victim"));
        await db.HashSetAsync(legacy, Fields("victim", "retained-content"));
        await db.SetAddAsync(SourcePublicationVisibility.Keys(tenant, "victim"), Enumerable.Range(0, 4096).Select(i => (RedisValue)("retained-" + i)).ToArray());
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(db, tenant, "victim", token));
        failure.Message.ShouldBe("nl-namespace-inventory-capacity-owner-reconciliation-required");
        (await db.HashGetAsync(legacy, "naturalLanguageDescription")).ToString().ShouldBe("retained-content");
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "victim"))).ShouldBeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MigrationRacesErasureAcrossRecreationWithoutRetainingEitherNamespace(bool caseDeletion)
    {
        string tenant = "nl-race-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var token = TestContext.Current.CancellationToken;
        for (int index = 0; index < 24; index++)
        {
            string unit = "unit-" + index;
            await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit), MigrationOwner(tenant, unit));
            await db.HashSetAsync(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, unit), Fields(unit, "private-content"));
            await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
            Task migration = RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(db, tenant, unit, token);
            Task<bool> deletion = caseDeletion
                ? new DeleteCaseProjectionActivity(redis.Connection, graph.Connection, new GraphQueryBuilder(), workflowClient: Substitute.For<IDaprWorkflowClient>())
                    .RunAsync(Substitute.For<WorkflowActivityContext>(), new(tenant, "case", [unit]))
                : new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, new GraphQueryBuilder(), workflowClient: Substitute.For<IDaprWorkflowClient>())
                    .RunAsync(Substitute.For<WorkflowActivityContext>(), new(tenant, "case", unit, []));
            await Task.WhenAll(migration, deletion);
            using var restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
            await RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(restarted.GetDatabase(), tenant, unit, token);
            (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, unit))).ShouldBeFalse();
            (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit))).ShouldBeFalse();
        }
        string survivor = IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "survivor");
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, "survivor"), MigrationOwner(tenant, "survivor"));
        await db.HashSetAsync(survivor, Fields("survivor", "unrelated"));
        await RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(db, tenant, "survivor", token);
        (await db.HashGetAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "survivor"), "naturalLanguageDescription")).ToString().ShouldBe("unrelated");
    }

    [Fact]
    public async Task MigrationPreservesNewerCanonicalContentAndHonorsActualSourceFence()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "nl-source-fence-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, "newer"), MigrationOwner(tenant, "newer"));
        await db.HashSetAsync(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "newer"), Fields("newer", "older-content"));
        await db.HashSetAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "newer"), Fields("newer", "newer-content"));
        await RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(db, tenant, "newer", token);
        (await db.HashGetAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "newer"), "naturalLanguageDescription")).ToString().ShouldBe("newer-content");
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "newer"))).ShouldBeFalse();
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, "fenced"), MigrationOwner(tenant, "fenced"));
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, "fenced"), "sourceUri", "urn:synthetic:closed");
        await db.StringSetAsync(SourceInventoryStore.BuildKey(tenant, "urn:synthetic:closed"), """{"admissionClosed":true}""");
        await db.HashSetAsync(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "fenced"), Fields("fenced", "closed-content"));
        await RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(db, tenant, "fenced", token);
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "fenced"))).ShouldBeFalse();
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "fenced"))).ShouldBeTrue();
    }

    [Fact]
    public async Task RetryAdmissionDeadLetterTrimmingAndLegacyPayloadsRemainAbsentAfterErasureAndRestart()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "nl-queue-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 20 }));
        var victim = Record(tenant, "victim");
        var survivor = Record(tenant, "survivor");
        await registry.EnqueueAsync(victim, token);
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(victim with
        {
            Attempts = 9
        }), 1);
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant), FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(victim with
        {
            Attempts = 10
        }), 1);
        static async Task EnqueueRacingAsync(FailedNaturalLanguageEmbeddingRegistry target, FailedNaturalLanguageEmbeddingRecord item, CancellationToken ct)
        {
            try
            {
                await target.EnqueueAsync(item, ct);
            }
            catch (InvalidOperationException error) when (error.Message == "nl-retry-live-capacity-protected")
            {
                // Single-slot admission refuses growth while the only occupant is tombstoned or protected mid-erasure.
            }
        }
        await Task.WhenAll(EnqueueRacingAsync(registry, survivor, token), registry.IncrementAttemptsAsync(victim, 1, token),
            FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(db, tenant, "victim", token));
        using var restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        var worker = new FailedNaturalLanguageEmbeddingRegistry(restarted, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        await worker.EnqueueAsync(victim, token);
        await worker.IncrementAttemptsAsync(victim, 1, token);
        await worker.EnqueueAsync(survivor, token);
        foreach (string payloads in new[] { FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant) })
        {
            (await db.HashGetAsync(payloads, "victim")).HasValue.ShouldBeFalse();
        }
        foreach (string queue in new[] { FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant) })
        {
            foreach (SortedSetEntry entry in await db.SortedSetRangeByRankWithScoresAsync(queue))
            {
                entry.Element.ToString().ShouldNotContain("victim");
            }
        }
        (await worker.DequeueBatchAsync(tenant, 100, token)).ShouldContain(record => record.MemoryUnitId == "survivor");
    }

    [Fact]
    public async Task ModernDiscoveryUsesExactOwnershipAndMissingLegacyIndexRequiresReconciliation()
    {
        string tenant = "nl-discovery-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var token = TestContext.Current.CancellationToken;
        for (int index = 0; index < 1000; index++)
        {
            await db.StringSetAsync(tenant + ":unrelated:" + index, "survivor");
        }
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, "modern");
        string chunk = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, "modern", 7);
        await db.SetAddAsync(SourcePublicationVisibility.Keys(tenant, "modern"), chunk);
        (await SemanticKeyDiscovery.FindAsync(db, tenant, "modern", token)).ShouldContain((RedisKey)chunk);
        var error = await Should.ThrowAsync<InvalidOperationException>(() => SemanticKeyDiscovery.FindAsync(db, tenant, "legacy", token));
        error.Message.ShouldBe("source-publication-legacy-owner-reconciliation-required");
        await db.SetAddAsync(SourcePublicationVisibility.Keys(tenant, "modern"), IndexSchemaDefinitions.BuildSemanticKey(tenant, "survivor"));
        (await Should.ThrowAsync<InvalidOperationException>(() => SemanticKeyDiscovery.FindAsync(db, tenant, "modern", token))).Message.ShouldBe("source-publication-legacy-key-scope");
        (await db.StringGetAsync(tenant + ":unrelated:999")).ToString().ShouldBe("survivor");
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() => SemanticKeyDiscovery.FindAsync(db, tenant, "legacy", canceled.Token));
    }

    [Fact]
    public async Task LegacyNativeDiscoveryCoversExactUnitChunksAndBothNamespacesWhileOtherUnitsSurvive()
    {
        string tenant = "legacy-native-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var token = TestContext.Current.CancellationToken;
        db.FT().Create(IndexSchemaDefinitions.GetSemanticIndexName(tenant),
            IndexSchemaDefinitions.CreateSemanticParams(tenant), IndexSchemaDefinitions.CreateSemanticSchema(1));
        string chunk = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, "victim", 7);
        string survivor = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, "unrelated", 7);
        foreach (string key in new[] { IndexSchemaDefinitions.BuildSemanticKey(tenant, "victim"), chunk,
            IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "victim") })
        {
            await db.HashSetAsync(key, Fields("victim", "private-content"));
        }
        await db.HashSetAsync(survivor, Fields("unrelated", "survivor"));
        (await Should.ThrowAsync<InvalidOperationException>(() => SemanticKeyDiscovery.FindAsync(db, tenant, "victim", token)))
            .Message.ShouldBe("source-publication-legacy-owner-reconciliation-required");
        (await db.KeyExistsAsync(SourcePublicationVisibility.KeyProvenance(tenant, "victim"))).ShouldBeFalse();
        // The fixture owner knows every historical key it created and explicitly reconciles that inventory.
        await db.SetAddAsync(SourcePublicationVisibility.Keys(tenant, "victim"), [(RedisValue)chunk,
            (RedisValue)IndexSchemaDefinitions.BuildSemanticKey(tenant, "victim"),
            (RedisValue)IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "victim")]);
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, "victim");
        var discovered = await SemanticKeyDiscovery.FindAsync(db, tenant, "victim", token);
        discovered.ShouldContain((RedisKey)chunk);
        discovered.ShouldNotContain((RedisKey)survivor);
        var activity = new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, new GraphQueryBuilder(), workflowClient: NSubstitute.Substitute.For<Dapr.Workflow.IDaprWorkflowClient>());
        await activity.RunAsync(Substitute.For<WorkflowActivityContext>(), new MemoryUnitDeletionProjectionInput(tenant, "case", "victim", []));
        foreach (RedisKey key in discovered)
        {
            (await db.KeyExistsAsync(key)).ShouldBeFalse();
        }
        (await db.HashGetAsync(survivor, "naturalLanguageDescription")).ToString().ShouldBe("survivor");
    }

    [Fact]
    public async Task LegacyDiscoveryRefusesPartialTimeoutPolicyWithoutSealingCompleteness()
    {
        string tenant = "legacy-partial-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var token = TestContext.Current.CancellationToken;
        db.FT().Create(IndexSchemaDefinitions.GetSemanticIndexName(tenant),
            IndexSchemaDefinitions.CreateSemanticParams(tenant), IndexSchemaDefinitions.CreateSemanticSchema(1));
        try
        {
            await db.ExecuteAsync("FT.CONFIG", "SET", "ON_TIMEOUT", "RETURN");
            (await Should.ThrowAsync<InvalidOperationException>(() => SemanticKeyDiscovery.FindAsync(db, tenant, "victim", token)))
                .Message.ShouldBe("source-publication-legacy-owner-reconciliation-required");
            (await db.KeyExistsAsync(SourcePublicationVisibility.KeyProvenance(tenant, "victim"))).ShouldBeFalse();
        }
        finally { await db.ExecuteAsync("FT.CONFIG", "SET", "ON_TIMEOUT", "FAIL"); }
    }

    [Fact]
    public async Task MissingOptionalLegacyTagRemainsUnqualifiedAndPreservesTheObligation()
    {
        string tenant = "legacy-missing-tag-" + Guid.NewGuid().ToString("N");
        var token = TestContext.Current.CancellationToken;
        IDatabase db = redis.Connection.GetDatabase();
        db.FT().Create(IndexSchemaDefinitions.GetSemanticIndexName(tenant),
            IndexSchemaDefinitions.CreateSemanticParams(tenant), IndexSchemaDefinitions.CreateSemanticSchema(1));
        string key = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, "victim", 9);
        await db.HashSetAsync(key, Fields("victim", "legacy-raw").Where(field => field.Name != "memoryUnitId").ToArray());
        (await Should.ThrowAsync<InvalidOperationException>(() => SemanticKeyDiscovery.FindAsync(db, tenant, "victim", token)))
            .Message.ShouldBe("source-publication-legacy-owner-reconciliation-required");
        (await db.KeyExistsAsync(SourcePublicationVisibility.KeyProvenance(tenant, "victim"))).ShouldBeFalse();
        (await db.HashGetAsync(key, "naturalLanguageDescription")).ToString().ShouldBe("legacy-raw");
    }

    [Fact]
    public async Task IncompleteCanonicalTargetBlocksMigrationAndRetainsValidLegacyContent()
    {
        string tenant = "nl-incomplete-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, "victim"), MigrationOwner(tenant, "victim"));
        await db.HashSetAsync(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "victim"), Fields("victim", "valid-legacy"));
        await db.HashSetAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "victim"), "memoryUnitId", "victim");
        (await Should.ThrowAsync<InvalidOperationException>(() => RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(db, tenant, "victim", TestContext.Current.CancellationToken)))
            .Message.ShouldBe("nl-namespace-canonical-owner-reconciliation-required");
        (await db.HashGetAsync(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "victim"), "naturalLanguageDescription"))
            .ToString().ShouldBe("valid-legacy");
    }

    [Fact]
    public async Task ValidOnlyOverflowEnforcesTheDeadPayloadCap()
    {
        string tenant = "nl-dead-cap-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 2 }));
        for (int index = 0; index < 10; index++)
            await registry.EnqueueAsync(Record(tenant, "unit-" + index) with { QueuedAtTicks = index + 1 }, TestContext.Current.CancellationToken);
        (await db.SortedSetLengthAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant))).ShouldBe(2);
        (await db.HashLengthAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant))).ShouldBe(2);
    }

    /// <summary>
    /// Verifies admitted Modern And Json Only Legacy Retries Persist Actual Natural Language Output.
    /// </summary>
    [Theory]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, false, false, false, false)]
    [InlineData(false, true, false, false, false)]
    [InlineData(false, false, true, false, false)]
    [InlineData(false, false, false, true, false)]
    [InlineData(false, false, false, false, true)]
    public async Task AdmittedModernAndJsonOnlyLegacyRetriesPersistActualNaturalLanguageOutput(bool legacy, bool removeDuringDescription, bool replaceAtReadiness, bool eraseAtReadiness, bool noncanonical)
    {
        string tenant = "nl-admitted-" + Guid.NewGuid().ToString("N");
        var token = TestContext.Current.CancellationToken;
        IDatabase db = redis.Connection.GetDatabase();
        const string unit = "victim";
        string syntactic = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        await db.HashSetAsync(syntactic, [new("tenantId", tenant), new("id", unit), new("memoryUnitId", unit), new("caseId", "case"), new("content", "canonical")]);
        string unrelated = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, "survivor");
        await db.HashSetAsync(unrelated, Fields("survivor", "unrelated-content"));
        var config = EmbeddingProviderDefaults.Google();
        db.FT().Create(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenant),
            IndexSchemaDefinitions.CreateNaturalLanguageSemanticParams(tenant), IndexSchemaDefinitions.CreateNaturalLanguageSemanticSchema(config.Dimensions));
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var record = Record(tenant, unit) with { EmbeddingDimensions = config.Dimensions, EmbeddingModel = config.Model };
        if (legacy) await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record), 1);
        else await registry.EnqueueAsync(record, token);
        if (noncanonical)
            await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit,
                FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record).Replace(",", ",\n  ", StringComparison.Ordinal));
        (await registry.DequeueBatchAsync(tenant, 10, token)).ShouldHaveSingleItem().ShouldBe(record);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit)).HasValue.ShouldBeTrue();
        var conversation = Substitute.For<DaprConversationClient>(null!, new HttpClient(), null!);
        var response = new ConversationResponse([new ConversationResponseResult([new ConversationResultChoice(null, 0, new ResultMessage("A retained business action occurred."))])], string.Empty);
        conversation.ConverseAsync(Arg.Any<IReadOnlyList<ConversationInput>>(), Arg.Any<ConversationOptions>(), Arg.Any<CancellationToken>()).Returns(async _ =>
            { if (removeDuringDescription) await db.KeyDeleteAsync(syntactic); return response; });
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns("Development");
        var embedding = Substitute.For<EmbeddingClient>(Substitute.For<IHttpClientFactory>(), Substitute.For<Dapr.Client.DaprClient>(), new ConfigurationBuilder().Build(), environment);
        embedding.PrimeApiKeyAsync(Arg.Any<string>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        float[] vector = new float[config.Dimensions]; vector[0] = 1;
        embedding.GenerateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>()).Returns(vector);
        var actors = Substitute.For<IActorProxyFactory>();
        var limiter = Substitute.For<IEmbeddingRateLimiterActor>();
        limiter.TryConsumeWithCeilingAsync(Arg.Any<int>()).Returns(true);
        actors.CreateActorProxy<IEmbeddingRateLimiterActor>(Arg.Any<ActorId>(), Arg.Any<string>()).Returns(limiter);
        var provider = Substitute.For<ITenantEmbeddingConfigProvider>();
        provider.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(config);
        var readiness = Substitute.For<ITenantIndexReadinessVerifier>();
        readiness.EnsureReadyAsync(Arg.Any<IDatabase>(), tenant, TenantIndexFamily.NaturalLanguageSemantic, config.Dimensions, Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                await new TenantIndexReadinessVerifier(NullLogger<TenantIndexReadinessVerifier>.Instance).EnsureReadyAsync(db, tenant, TenantIndexFamily.NaturalLanguageSemantic, config.Dimensions, token);
                if (replaceAtReadiness)
                {
                    await registry.EnqueueAsync(record with { TruncatedRawJsonPayload = "newer-payload", QueuedAtTicks = 2 }, token);
                    await db.HashSetAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit), "naturalLanguageDescription", "newer-output");
                }
                if (eraseAtReadiness) await FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(db, tenant, unit, token);
            });
        using var services = new ServiceCollection().AddLogging().AddKeyedSingleton<IConnectionMultiplexer>("redis", redis.Connection)
            .AddSingleton(readiness)
            .AddSingleton(conversation).AddSingleton(Options.Create(new NaturalLanguageDescriptionOptions()))
            .AddSingleton(embedding).AddSingleton(actors).AddSingleton(provider).AddSingleton(Substitute.For<IJitterSource>()).BuildServiceProvider();
        var activity = new RetryNaturalLanguageEmbeddingActivity(redis.Connection, services);
        var input = new NaturalLanguageEmbeddingRetryInput(tenant, unit, string.Empty, record.EventType, null, "case", config.Provider, config.Model, config.Dimensions);
        (await activity.RunAsync(Substitute.For<WorkflowActivityContext>(), input)).Indexed.ShouldBe(!removeDuringDescription && !replaceAtReadiness && !eraseAtReadiness);
        if (replaceAtReadiness || eraseAtReadiness)
        {
            if (replaceAtReadiness)
            {
                (await db.HashGetAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit), "naturalLanguageDescription")).ToString().ShouldBe("newer-output");
                (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit)).ToString().ShouldContain("newer-payload");
            }
            else (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit))).ShouldBeFalse();
            (await db.HashGetAsync(unrelated, "naturalLanguageDescription")).ToString().ShouldBe("unrelated-content");
            return;
        }
        if (removeDuringDescription)
        {
            _ = embedding.DidNotReceiveWithAnyArgs().GenerateAsync(default!, default!, default!, default);
            (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit))).ShouldBeFalse();
            (await db.HashGetAsync(unrelated, "naturalLanguageDescription")).ToString().ShouldBe("unrelated-content");
            return;
        }
        (await db.HashGetAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit), "naturalLanguageDescription"))
            .ToString().ShouldBe("A retained business action occurred.");
        ((byte[]?)(await db.HashGetAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit), "embedding")))!.Length.ShouldBe(config.Dimensions * sizeof(float));
        (await db.HashGetAsync(unrelated, "naturalLanguageDescription")).ToString().ShouldBe("unrelated-content");
        if (noncanonical)
        {
            await registry.CompleteAsync(record, token);
            (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit)).HasValue.ShouldBeFalse();
        }
        await db.KeyDeleteAsync(syntactic);
        (await activity.RunAsync(Substitute.For<WorkflowActivityContext>(), input)).Indexed.ShouldBeFalse();
    }

    /// <summary>
    /// Verifies observed Pruning Preserves Concurrent Live And Dead Replacement.
    /// </summary>
    [Theory]
    [InlineData(false, "payload")]
    [InlineData(false, "score")]
    [InlineData(false, "membership")]
    [InlineData(true, "payload")]
    [InlineData(true, "score")]
    [InlineData(true, "membership")]
    public async Task ObservedPruningPreservesConcurrentLiveAndDeadReplacement(bool dead, string changed)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "observed-prune-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        string queue = dead ? FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant) : FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = dead ? FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant) : FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        var record = Record(tenant, "victim");
        string observed = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record);
        await db.SortedSetAddAsync(queue, "victim", 1);
        await db.HashSetAsync(payloads, "victim", observed);
        if (changed == "payload") await db.HashSetAsync(payloads, "victim", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record with { TruncatedRawJsonPayload = "newer" }));
        if (changed == "score") await db.SortedSetAddAsync(queue, "victim", 2);
        if (changed == "membership") await db.SortedSetRemoveAsync(queue, "victim");
        RedisValue before = await db.HashGetAsync(payloads, "victim");
        (await FailedNaturalLanguageEmbeddingRegistry.RemoveObservedAsync(db, tenant, queue, payloads, "victim", observed, 1, token)).ShouldBeFalse();
        using var restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        (await restarted.GetDatabase().HashGetAsync(payloads, "victim")).ShouldBe(before);
        (await db.SortedSetScoreAsync(queue, "victim")).ShouldBe(changed == "membership" ? null : changed == "score" ? 2d : 1d);
    }

    /// <summary>
    /// Verifies misaddressed Modern Payloads Cannot Retry Or Overflow Another Unit.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MisaddressedModernPayloadsCannotRetryOrOverflowAnotherUnit(bool foreignTenant)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "misaddressed-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var payload = Record(foreignTenant ? tenant + "-foreign" : tenant, "other-unit");
        string bytes = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(payload);
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), "selected-unit", 1);
        await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "selected-unit", bytes);
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1 }));
        (await Should.ThrowAsync<InvalidOperationException>(() => registry.DequeueBatchAsync(tenant, 10, token))).Message.ShouldBe("nl-retry-payload-scope");
        (await Should.ThrowAsync<InvalidOperationException>(() => registry.EnqueueAsync(Record(tenant, "survivor") with { QueuedAtTicks = 2 }, token))).Message.ShouldBe("nl-retry-payload-scope");
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "selected-unit")).ToString().ShouldBe(bytes);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), "other-unit")).HasValue.ShouldBeFalse();
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), "selected-unit")).ShouldBe(1);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "survivor")).HasValue.ShouldBeFalse();
    }

    /// <summary>
    /// Verifies modern First Completion Retires Verified Aliases But Distinct Legacy Work Remains Blocked After Restart.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ModernFirstCompletionRetiresVerifiedAliasesButDistinctLegacyWorkRemainsBlockedAfterRestart(bool guarded)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "modern-first-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var record = Record(tenant, "0-victim");
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        await registry.EnqueueAsync(record, token);
        string alias = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record with { Attempts = 3 });
        string distinct = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record with { TruncatedRawJsonPayload = "distinct-payload" });
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), [new(alias, 1), new(distinct, 1)]);
        (await registry.DequeueBatchAsync(tenant, 1, token)).ShouldHaveSingleItem().ShouldBe(record);
        await registry.CompleteAsync(record, token);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), record.MemoryUnitId)).HasValue.ShouldBeFalse();
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), alias)).ShouldBeNull();
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), distinct)).ShouldBe(1);
        using var restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        var restored = new FailedNaturalLanguageEmbeddingRegistry(restarted, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        (await Should.ThrowAsync<RedisServerException>(() => restored.DequeueBatchAsync(tenant, 10, token))).Message.ShouldContain("nl-retry-legacy-lineage-reconciliation-required");
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), record.MemoryUnitId)).HasValue.ShouldBeFalse();
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), distinct)).ShouldBe(1);
        (await db.SetContainsAsync(RetryWorkflowHistory.Units(tenant), record.MemoryUnitId)).ShouldBeTrue();
        var peer = Record(tenant, "peer") with { QueuedAtTicks = 10 };
        await restored.EnqueueAsync(peer, token);
        await restored.EnqueueAsync(peer with { TenantId = tenant + "-control" }, token);
        foreach (var item in new[] { record, peer })
        {
            await db.HashSetAsync(Hexalith.Memories.Server.Infrastructure.IndexSchemaDefinitions.BuildSyntacticKey(tenant, item.MemoryUnitId),
                [new("tenantId", tenant), new("id", item.MemoryUnitId), new("caseId", item.CaseId)]);
        }
        (await restored.SelectHostedBatchAsync(tenant, 1, guarded, token)).ShouldHaveSingleItem().ShouldBe(peer);
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), distinct)).ShouldBe(1);
        (await restored.DequeueBatchAsync(tenant + "-control", 1, token)).ShouldHaveSingleItem().TenantId.ShouldBe(tenant + "-control");
    }

    /// <summary>
    /// Verifies same Unit Scheduler Lease Serializes Attempts And Stale Acknowledgement Cannot Clear New Authority.
    /// </summary>
    [Fact]
    public async Task SameUnitSchedulerLeaseSerializesAttemptsAndStaleAcknowledgementCannotClearNewAuthority()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "schedule-lease-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        string first = (await RetryWorkflowHistory.BeginAsync(db, tenant, "victim", token)).ShouldNotBeNull();
        (await RetryWorkflowHistory.BeginAsync(db, tenant, "victim", token)).ShouldBeNull();
        (await db.HashLengthAsync(RetryWorkflowHistory.Scheduling(tenant))).ShouldBe(1);
        using var restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        (await RetryWorkflowHistory.BeginAsync(restarted.GetDatabase(), tenant, "victim", token)).ShouldBeNull();
        await RetryWorkflowHistory.AcknowledgeAsync(db, tenant, "victim", "foreign-authority", token);
        (await db.HashGetAsync(RetryWorkflowHistory.Scheduling(tenant), first)).ToString().ShouldBe("victim");
        await RetryWorkflowHistory.AcknowledgeAsync(db, tenant, "victim", first, token);
        string second = (await RetryWorkflowHistory.BeginAsync(db, tenant, "victim", token)).ShouldNotBeNull();
        second.ShouldNotBe(first);
        await RetryWorkflowHistory.AcknowledgeAsync(db, tenant, "victim", first, token);
        (await db.HashGetAsync(RetryWorkflowHistory.Scheduling(tenant), second)).ToString().ShouldBe("victim");
        (await Should.ThrowAsync<InvalidOperationException>(() => FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(db, tenant, "victim", token)))
            .Message.ShouldBe("nl-retry-scheduling-unresolved");
        (await Should.ThrowAsync<InvalidOperationException>(() => RetryWorkflowHistory.PurgeTenantAsync(db, null, tenant, false, token)))
            .Message.ShouldBe("nl-retry-scheduling-unresolved");
        await RetryWorkflowHistory.AcknowledgeAsync(db, tenant, "victim", second, token);
        await FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(db, tenant, "victim", token);
        (await db.HashLengthAsync(RetryWorkflowHistory.Scheduling(tenant))).ShouldBe(0);
        (await db.KeyExistsAsync(RetryWorkflowHistory.Lease(tenant, "victim"))).ShouldBeFalse();
        (await RetryWorkflowHistory.BeginAsync(db, tenant, "victim", token)).ShouldBeNull();
    }

    /// <summary>
    /// Verifies actual Queue Maintenance Preserves ASelection Changed At Its Final Redis Command.
    /// </summary>
    [Theory]
    [InlineData("overflow", "payload")]
    [InlineData("overflow", "score")]
    [InlineData("overflow", "membership")]
    [InlineData("corrupt", "payload")]
    [InlineData("corrupt", "score")]
    [InlineData("corrupt", "membership")]
    [InlineData("dead", "payload")]
    [InlineData("dead", "score")]
    [InlineData("dead", "membership")]
    public async Task ActualQueueMaintenancePreservesASelectionChangedAtItsFinalRedisCommand(string operation, string changed)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "maintenance-race-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        bool dead = operation == "dead";
        string queue = dead ? FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant) : FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = dead ? FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant) : FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        var old = Record(tenant, "old");
        string bytes = operation == "corrupt" ? "malformed-json" : FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(old);
        await db.SortedSetAddAsync(queue, "old", 1);
        await db.HashSetAsync(payloads, "old", bytes);
        bool entered = false;
        RedisValue retained = RedisValue.Null;
        IDatabase intercepted = RetryDatabaseInterception.Create(db,
            (script, values) => !entered && script.Contains("nl-retry-atomic-move-v3", StringComparison.Ordinal)
                && values.Length > 30 && values[dead ? 30 : 20] == "old",
            async () =>
            {
                entered = true;
                if (changed == "payload") await db.HashSetAsync(payloads, "old", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(old with { TruncatedRawJsonPayload = "replacement" }));
                if (changed == "score") await db.SortedSetAddAsync(queue, "old", 999);
                if (changed == "membership") await db.SortedSetRemoveAsync(queue, "old");
                retained = await db.HashGetAsync(payloads, "old");
            });
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var registry = new FailedNaturalLanguageEmbeddingRegistry(connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        var fresh = Record(tenant, "fresh") with { QueuedAtTicks = 2 };
        if (dead) await registry.EnqueueAsync(fresh, token);
        Task AdmitAsync() => dead ? registry.IncrementAttemptsAsync(fresh, 1, token) : registry.EnqueueAsync(fresh, token);
        if (changed == "membership") { await AdmitAsync(); }
        else (await Should.ThrowAsync<InvalidOperationException>(AdmitAsync)).Message.ShouldBe(dead
            ? "nl-retry-dead-capacity-protected" : "nl-retry-live-capacity-protected");
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), "fresh")).ShouldBe(changed == "membership" ? dead ? null : 2d : dead ? 2d : null);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "fresh")).HasValue.ShouldBe(dead != (changed == "membership"));
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), "fresh")).HasValue.ShouldBe(dead && changed == "membership");
        entered.ShouldBeTrue();
        using var restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        (await restarted.GetDatabase().HashGetAsync(payloads, "old")).ShouldBe(retained);
        (await db.SortedSetScoreAsync(queue, "old")).ShouldBe(changed == "membership" ? null : changed == "score" ? 999d : 1d);
        if (!dead) (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), "old")).HasValue.ShouldBeFalse();
    }

    /// <summary>
    /// Verifies malformed Legacy Pruning Retains Only AContent Free Reconciliation Obligation.
    /// </summary>
    [Fact]
    public async Task MalformedLegacyPruningRetainsOnlyAContentFreeReconciliationObligation()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "malformed-legacy-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        string malformed = "{\"tenantId\":\"" + tenant + "\",\"truncatedRawJsonPayload\":\"synthetic-private-content\"}";
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), malformed, 1);
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        (await registry.DequeueBatchAsync(tenant, 10, token)).ShouldBeEmpty();
        (await db.SortedSetLengthAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant))).ShouldBe(0);
        (await db.SetMembersAsync(RetryWorkflowHistory.Units(tenant))).ShouldBeEmpty();
        (await db.StringGetAsync(RetryWorkflowHistory.Unresolved(tenant))).ToString().ShouldBe("1");
        await db.StringSetAsync(RetryWorkflowHistory.Coverage(tenant), RetryWorkflowHistory.ReconciledCoverage);
        (await Should.ThrowAsync<InvalidOperationException>(() => RetryWorkflowHistory.PurgeTenantAsync(db, null, tenant, false, token)))
            .Message.ShouldBe("nl-retry-history-owner-reconciliation-required");
    }

    /// <summary>
    /// Verifies atomic Selection Protects Refresh Before The Former Payload And Score Reads.
    /// </summary>
    [Theory]
    [InlineData("overflow")]
    [InlineData("corrupt")]
    [InlineData("dead")]
    public async Task AtomicSelectionProtectsRefreshBeforeTheFormerPayloadAndScoreReads(string operation)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "selection-race-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        bool dead = operation == "dead";
        string queue = dead ? FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant) : FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = dead ? FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant) : FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        var old = Record(tenant, "old");
        await db.SortedSetAddAsync(queue, "old", 1);
        await db.HashSetAsync(payloads, "old", operation == "corrupt" ? "invalid-json" : FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(old));
        string replacement = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(old with { TruncatedRawJsonPayload = "newer", QueuedAtTicks = 999 });
        bool refreshed = false;
        IDatabase intercepted = RetryDatabaseInterception.Create(db,
            (script, _) => !refreshed && script.Contains("nl-retry-observed-selection-v1", StringComparison.Ordinal),
            () => Task.CompletedTask,
            after: async () =>
            {
                refreshed = true;
                await db.HashSetAsync(payloads, "old", replacement);
                await db.SortedSetAddAsync(queue, "old", 999);
            });
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var registry = new FailedNaturalLanguageEmbeddingRegistry(connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        var fresh = Record(tenant, "fresh") with { QueuedAtTicks = 2 };
        if (dead) await registry.EnqueueAsync(fresh, token);
        Task AdmitAsync() => dead ? registry.IncrementAttemptsAsync(fresh, 1, token) : registry.EnqueueAsync(fresh, token);
        (await Should.ThrowAsync<InvalidOperationException>(AdmitAsync)).Message.ShouldBe(dead
            ? "nl-retry-dead-capacity-protected" : "nl-retry-live-capacity-protected");
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), "fresh")).ShouldBe(dead ? 2d : null);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "fresh")).HasValue.ShouldBe(dead);
        refreshed.ShouldBeTrue();
        (await db.HashGetAsync(payloads, "old")).ToString().ShouldBe(replacement);
        (await db.SortedSetScoreAsync(queue, "old")).ShouldBe(999);
        (await db.KeyExistsAsync(RetryWorkflowHistory.Unresolved(tenant))).ShouldBeFalse();
    }

    /// <summary>
    /// Verifies rejected Corrupt Prune Does Not Install An Unresolved History Marker.
    /// </summary>
    [Fact]
    public async Task RejectedCorruptPruneDoesNotInstallAnUnresolvedHistoryMarker()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "rejected-prune-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var record = Record(tenant, "victim");
        string replacement = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record);
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), "victim", 1);
        await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "victim", replacement);
        (await FailedNaturalLanguageEmbeddingRegistry.RemoveObservedAsync(db, tenant, FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant),
            FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "victim", "old-corrupt-json", 1, token)).ShouldBeFalse();
        (await db.KeyExistsAsync(RetryWorkflowHistory.Unresolved(tenant))).ShouldBeFalse();
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "victim")).ToString().ShouldBe(replacement);
    }

    /// <summary>
    /// Verifies unit Purge Capacity Is Atomic And Existing Units Remain Idempotent Without Losing Fences.
    /// </summary>
    [Fact]
    public async Task UnitPurgeCapacityIsAtomicAndExistingUnitsRemainIdempotentWithoutLosingFences()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "history-capacity-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        await db.SetAddAsync(RetryWorkflowHistory.Units(tenant), Enumerable.Range(0, TenantIngestionOwnership.Capacity - 1).Select(i => (RedisValue)("unit-" + i)).ToArray());
        await FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(db, tenant, "boundary", token);
        (await db.SetLengthAsync(RetryWorkflowHistory.Units(tenant))).ShouldBe(TenantIngestionOwnership.Capacity);
        await FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(db, tenant, "boundary", token);
        string bytes = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, "excess"));
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), "excess", 1);
        await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "excess", bytes);
        (await Should.ThrowAsync<RedisServerException>(() => FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(db, tenant, "excess", token)))
            .Message.ShouldContain("nl-retry-history-capacity");
        (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, "excess"))).ShouldBeTrue();
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "excess")).ToString().ShouldBe(bytes);
        (await db.SetLengthAsync(RetryWorkflowHistory.Units(tenant))).ShouldBe(TenantIngestionOwnership.Capacity);
        (await db.SetContainsAsync(RetryWorkflowHistory.Units(tenant), "excess")).ShouldBeFalse();
    }

    /// <summary>
    /// Verifies tenant Purge Validates Many Units With Only One Scan Of Each Queue And Hash.
    /// </summary>
    [Fact]
    public async Task TenantPurgeValidatesManyUnitsWithOnlyOneScanOfEachQueueAndHash()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "linear-tenant-purge-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        await db.StringSetAsync(RetryWorkflowHistory.Coverage(tenant), RetryWorkflowHistory.ReconciledCoverage);
        for (int i = 0; i < 128; i++)
        {
            string unit = "unit-" + i;
            await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), unit, i);
            await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, unit)));
        }
        int queueScans = 0, hashScans = 0;
        var intercepted = RetryDatabaseInterception.Create(db, (_, _) => false, () => Task.CompletedTask,
            observe: method => { if (method == nameof(IDatabase.SortedSetScanAsync)) queueScans++; if (method == nameof(IDatabase.HashScanAsync)) hashScans++; });
        await RetryWorkflowHistory.PurgeTenantAsync(intercepted, Substitute.For<IDaprWorkflowClient>(), tenant, false, token);
        queueScans.ShouldBe(2);
        hashScans.ShouldBe(2);
        (await db.SetLengthAsync(RetryWorkflowHistory.Units(tenant))).ShouldBe(128);
        (await db.KeyExistsAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant))).ShouldBeFalse();
        (await db.KeyExistsAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant))).ShouldBeFalse();
        (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, "unit-127"))).ShouldBeTrue();
    }

    /// <summary>
    /// Verifies completion Preserves Historical Aliases With Unknown Or Duplicate Admission Metadata.
    /// </summary>
    [Theory]
    [InlineData("unknown")]
    [InlineData("duplicate")]
    [InlineData("conflicting")]
    public async Task CompletionPreservesHistoricalAliasesWithUnknownOrDuplicateAdmissionMetadata(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "ambiguous-alias-" + Guid.NewGuid().ToString("N");
        IDatabase db = redis.Connection.GetDatabase();
        var record = Record(tenant, "0-victim");
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        await registry.EnqueueAsync(record, token);
        string alias = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record with { Attempts = 3 });
        alias = shape switch
        {
            "unknown" => alias[..^1] + ",\"futureAdmissionVersion\":\"unrecognized\"}",
            "duplicate" => alias[..^1] + ",\"memoryUnitId\":\"0-victim\"}",
            _ => "{\"memoryUnitId\":\"other-unit\"," + alias[1..],
        };
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), alias, 1);
        await registry.CompleteAsync(record, token);
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), alias)).ShouldBe(1);
        (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant))).ShouldContain((RedisValue)alias);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), record.MemoryUnitId)).HasValue.ShouldBeFalse();
        await Should.ThrowAsync<InvalidOperationException>(() => registry.DequeueBatchAsync(tenant, 10, token));
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), alias)).ShouldBe(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetryRecordQualificationAndDeletionPreserveExactRevision(bool revisioned)
    {
        string tenant = "a" + Guid.NewGuid().ToString("N")[..19];
        const string unit = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        const string caseId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var record = Record(tenant, unit) with { CaseId = caseId, Revision = revisioned ? new(2, 1, 1) : null };
        await registry.EnqueueAsync(record, token);
        (await registry.DequeueBatchAsync(tenant, 10, token)).Single().ShouldBe(record);
        string payload = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(record);
        FailedNaturalLanguageEmbeddingRegistry.HasQualifiedShape(payload).ShouldBeTrue();
        FailedNaturalLanguageEmbeddingRegistry.HasQualifiedShape(payload.Insert(1, "\"unknown\":1,")).ShouldBeFalse();
        if (record.Revision is { } revision)
        {
            FailedNaturalLanguageEmbeddingRegistry.HasQualifiedShape(payload.Insert(1, "\"revision\":{},")).ShouldBeFalse();
            FailedNaturalLanguageEmbeddingRegistry.HasQualifiedShape(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(
                record with { Revision = new(0, 1, 1) })).ShouldBeFalse();
            await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
                [new("tenantId", tenant), new("id", unit), new("caseId", caseId), new("projectionSourceVersion", "3"),
                    new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
            string key = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit);
            await Should.ThrowAsync<RetryPublicationRejectedException>(() =>
                SourcePublicationVisibility.WriteRevisionAsync(db, tenant, caseId, unit, revision,
                    Hexalith.Memories.EventStore.Keys.KeyFamily.NaturalLanguageVector,
                    [(key, [new HashEntry("embedding", "stale")])], false, expectedRetryPayload: payload));
            (await db.KeyExistsAsync(key)).ShouldBeFalse();
            await FailedNaturalLanguageEmbeddingRegistry.CompensateAsync(db, tenant, caseId, unit, new(1, 1, 1));
            // Selection retires the superseded revision. Inspect the stored record to isolate compensation.
            string payloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
            (await db.HashGetAsync(payloads, unit)).ToString().ShouldBe(payload);
            await FailedNaturalLanguageEmbeddingRegistry.CompensateAsync(db, tenant, caseId, unit, revision);
            (await db.HashGetAsync(payloads, unit)).HasValue.ShouldBeFalse();
        }
        else
        {
            await FailedNaturalLanguageEmbeddingRegistry.PurgeUnitAsync(db, tenant, unit, token);
        }

        (await registry.DequeueBatchAsync(tenant, 10, token)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnversionedRetryCannotCrossSyntacticFenceEvenAfterPayloadRead(bool guardOnly)
    {
        string tenant = "a" + Guid.NewGuid().ToString("N")[..19];
        const string unit = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        const string caseId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var record = Record(tenant, unit) with { CaseId = caseId };
        await registry.EnqueueAsync(record, token);
        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        await db.HashSetAsync(syntax, [new("tenantId", tenant), new("id", unit), new("caseId", caseId), new("sourceUri", "urn:source")]);
        var read = await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentPayloadAsync(db, tenant, unit);
        read.Record.ShouldBe(record);
        string guard = RedisProjectionFence.GuardKey(tenant, caseId, unit, null, Hexalith.Memories.EventStore.Keys.KeyFamily.Syntactic);
        if (guardOnly) { await db.HashSetAsync(guard, "sourceVersion", "2"); }
        else { await db.HashSetAsync(syntax, RedisProjectionFence.SourceVersionField, "2"); }
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, unit)).ShouldBeNull();
        string key = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit);
        await Should.ThrowAsync<RetryPublicationRejectedException>(() => SourcePublicationVisibility.WriteAsync(
            db, tenant, unit, key, [new("memoryUnitId", unit), new("caseId", caseId), new("tenantId", tenant), new("naturalLanguageDescription", "stale")],
            false, caseId: caseId, expectedRetryPayload: read.Payload,
            family: Hexalith.Memories.EventStore.Keys.KeyFamily.NaturalLanguageVector));
        (await db.KeyExistsAsync(key)).ShouldBeFalse();
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit)).ToString().ShouldBe(read.Payload);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("tenant")]
    [InlineData("case")]
    [InlineData("unit")]
    public async Task EnqueueOrdersExactVersionsAndRefusesForeignPayloads(string mismatch)
    {
        string tenant = "retry-versions-" + Guid.NewGuid().ToString("N");
        const string unit = "unit";
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        string payloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        var earlier = Record(tenant, unit) with { Revision = new(9007199254740992, 1, 1) };
        var later = earlier with { Revision = new(9007199254740993, 1, 1), QueuedAtTicks = 2, TruncatedRawJsonPayload = "newer" };
        await registry.EnqueueAsync(earlier, token);
        if (mismatch != "none")
        {
            var foreign = mismatch switch
            {
                "tenant" => earlier with { TenantId = tenant + "-other" },
                "case" => earlier with { CaseId = "other" },
                _ => earlier with { MemoryUnitId = "other" },
            };
            string original = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(foreign);
            await db.HashSetAsync(payloads, unit, original);
            (await Should.ThrowAsync<InvalidOperationException>(() => registry.EnqueueAsync(later, token))).Message.ShouldBe("nl-retry-payload-scope");
            (await db.HashGetAsync(payloads, unit)).ToString().ShouldBe(original);
            (await db.SortedSetScoreAsync(live, unit)).ShouldBe(1d);
            return;
        }

        await registry.EnqueueAsync(later, token);
        await registry.EnqueueAsync(earlier, token);
        await registry.EnqueueAsync(earlier with { Revision = null }, token);
        await registry.EnqueueAsync(later with { Attempts = 5, QueuedAtTicks = 3 }, token);
        foreach (var pair in new ProjectionRevision[] { new(4, 1, 2), new(4, 2, 1) })
        {
            (await Should.ThrowAsync<InvalidOperationException>(() => registry.EnqueueAsync(earlier with { Revision = pair }, token)))
                .Message.ShouldBe("nl-retry-non-initial-pair-unsupported");
        }

        (await db.HashGetAsync(payloads, unit)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(later));
        (await db.SortedSetScoreAsync(live, unit)).ShouldBe(2d);
    }

    [Theory]
    [InlineData("completed")]
    [InlineData("dead")]
    [InlineData("syntax")]
    [InlineData("guard")]
    [InlineData("concurrent")]
    public async Task EarlierRetryCannotReturnAfterAHigherRevisionLeavesTheLiveQueue(string evidence)
    {
        string tenant = "retry-high-water-" + Guid.NewGuid().ToString("N");
        const string unit = "unit";
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var stale = Record(tenant, unit) with { Revision = new(9007199254740992, 1, 1) };
        var current = stale with { Revision = new(9007199254740993, 1, 1), QueuedAtTicks = 2 };
        var next = stale with { Revision = new(9007199254740994, 1, 1), QueuedAtTicks = 3 };
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);
        if (evidence == "syntax")
        {
            await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
                [new("tenantId", tenant), new("id", unit), new("caseId", current.CaseId), new("projectionSourceVersion", "9007199254740993")]);
        }
        else if (evidence == "guard")
        {
            string guard = RedisProjectionFence.GuardKey(tenant, current.CaseId, unit, null, Hexalith.Memories.EventStore.Keys.KeyFamily.Syntactic);
            await db.HashSetAsync(guard, [new("tenantId", tenant), new("memoryUnitId", unit), new("caseId", current.CaseId),
                new("sourceVersion", "9007199254740993"), new("compensated", "1")]);
        }
        else
        {
            await registry.EnqueueAsync(current, token);
            await SetSyntaxAsync(current);
            if (evidence == "dead") { (await registry.IncrementAttemptsAsync(current, 1, token)).ShouldBeTrue(); }
            else { await registry.CompleteAsync(current, token); }
            await db.KeyDeleteAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit));
        }

        RedisValue prior = await db.HashGetAsync(dead, unit);
        await registry.EnqueueAsync(stale, token);
        (await db.HashGetAsync(payloads, unit)).HasValue.ShouldBeFalse();
        (await db.SortedSetScoreAsync(live, unit)).ShouldBeNull();
        (await db.HashGetAsync(dead, unit)).ShouldBe(prior);

        // A pre-upgrade stale row is still retired on selection, but a concurrent replacement survives.
        await db.HashSetAsync(payloads, unit, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(stale));
        await db.SortedSetAddAsync(live, unit, stale.QueuedAtTicks);
        var waiting = Record(tenant, "waiting") with { QueuedAtTicks = 2 };
        await registry.EnqueueAsync(waiting, token);
        bool replaced = false;
        IDatabase intercepted = RetryDatabaseInterception.Create(db,
            (script, _) => evidence == "concurrent" && !replaced && script.Contains("nl-retry-observed-prune-v1", StringComparison.Ordinal),
            async () => { replaced = true; await registry.EnqueueAsync(next, token); });
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var worker = new FailedNaturalLanguageEmbeddingRegistry(connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        (await worker.SelectGuardedBatchAsync(tenant, 1, token)).ShouldHaveSingleItem().ShouldBe(waiting);
        if (evidence == "concurrent")
        {
            replaced.ShouldBeTrue();
            (await db.HashGetAsync(payloads, unit)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(next));
        }
        else
        {
            (await db.HashGetAsync(payloads, unit)).HasValue.ShouldBeFalse();
            await registry.EnqueueAsync(next, token);
        }

        await SetSyntaxAsync(next);
        (await registry.IncrementAttemptsAsync(next, 1, token)).ShouldBeTrue();
        (await db.HashGetAsync(dead, unit)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(next with { Attempts = 1 }));

        Task SetSyntaxAsync(FailedNaturalLanguageEmbeddingRecord record)
            => db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
                [new("tenantId", tenant), new("id", unit), new("caseId", record.CaseId),
                    new("projectionSourceVersion", RedisProjectionFence.Version(record.Revision!)),
                    new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
    }

    [Theory]
    [InlineData("syntax")]
    [InlineData("guard")]
    [InlineData("replacement")]
    [InlineData("foreign")]
    public async Task BoundedSelectionRetiresOnlyProvenObsoleteObservations(string mode)
    {
        string tenant = "retry-head-" + Guid.NewGuid().ToString("N");
        const string unit = "unit";
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var stale = Record(tenant, unit);
        var valid = Record(tenant, "next") with { QueuedAtTicks = 2 };
        var replacement = stale with { Revision = new(4, 1, 1), QueuedAtTicks = 3 };
        await registry.EnqueueAsync(stale, token);
        await registry.EnqueueAsync(valid, token);
        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        if (mode == "guard")
        {
            string guard = RedisProjectionFence.GuardKey(tenant, stale.CaseId, unit, null, Hexalith.Memories.EventStore.Keys.KeyFamily.Syntactic);
            await db.HashSetAsync(guard, [new("tenantId", tenant), new("memoryUnitId", unit), new("caseId", stale.CaseId), new("sourceVersion", "4")]);
        }
        else
        {
            await db.HashSetAsync(syntax, [new("tenantId", mode == "foreign" ? "other" : tenant),
                new("id", unit), new("caseId", stale.CaseId), new("projectionSourceVersion", "4")]);
        }

        IDatabase intercepted = RetryDatabaseInterception.Create(db,
            (script, _) => mode == "replacement" && script.Contains("nl-retry-observed-prune-v1", StringComparison.Ordinal),
            () => registry.EnqueueAsync(replacement, token));
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var worker = new FailedNaturalLanguageEmbeddingRegistry(connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var selected = await worker.SelectGuardedBatchAsync(tenant, 1, token);
        if (mode is "syntax" or "guard")
        {
            selected.Single().ShouldBe(valid);
        }

        var saved = await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit);
        if (mode is "replacement" or "foreign")
        {
            saved.ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(mode == "replacement" ? replacement : stale));
        }
        else
        {
            saved.HasValue.ShouldBeFalse();
            (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), unit)).ShouldBeNull();
        }
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), valid.MemoryUnitId)).HasValue.ShouldBeTrue();
    }

    [Theory]
    [InlineData("compensated", false)]
    [InlineData("pair", false)]
    [InlineData("case", false)]
    [InlineData("malformed", false)]
    [InlineData("compensated", true)]
    [InlineData("pair", true)]
    [InlineData("case", true)]
    [InlineData("malformed", true)]
    public async Task HostedSelectionSkipsUnreadableWorkWithoutChangingEvidence(string mode, bool guarded)
    {
        string tenant = "a" + Guid.NewGuid().ToString("N")[..19];
        const string unit = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        const string caseId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        ProjectionRevision revision = new(9007199254740993, 1, 1);
        var head = Record(tenant, unit) with { CaseId = caseId, Revision = revision };
        var valid = Record(tenant, "next") with { QueuedAtTicks = 2 };
        await registry.EnqueueAsync(head, token);
        await registry.EnqueueAsync(valid, token);
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, valid.MemoryUnitId), [new("tenantId", tenant), new("id", valid.MemoryUnitId), new("caseId", valid.CaseId)]);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);
        string? evidence = mode switch
        {
            "pair" => FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head with { Revision = new(9007199254740994, 2, 1) }),
            "case" => FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head with { CaseId = "different" }),
            "malformed" => "{",
            _ => null,
        };
        if (evidence is null)
        {
            var syntax = Hexalith.Memories.EventStore.Keys.KeyFamily.Syntactic;
            await SourcePublicationVisibility.WriteRevisionAsync(db, tenant, caseId, unit, revision, syntax,
                [(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit), [new HashEntry("id", unit), new HashEntry("caseId", caseId), new HashEntry("tenantId", tenant)])], false);
            await RedisProjectionFence.CompensateAsync(db, tenant, caseId, unit, revision, syntax, SourcePublicationVisibility.Keys(tenant, unit));
            (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit))).ShouldBeFalse();
        }
        else
        {
            await db.HashSetAsync(dead, unit, evidence);
        }

        var selected = guarded ? await registry.SelectGuardedBatchAsync(tenant, 1, token) : await registry.DequeueBatchAsync(tenant, 1, token);
        selected.Single().ShouldBe(valid);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit)).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head));
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), unit)).ShouldBe(1d);
        ((string?)await db.HashGetAsync(dead, unit)).ShouldBe(evidence);
    }

    /// <summary>Only a stable exact observation may be removed. Other units can continue to change.</summary>
    [Theory]
    [InlineData(true, "modern")]
    [InlineData(true, "score")]
    [InlineData(true, "legacy")]
    [InlineData(true, "unrelated")]
    [InlineData(false, "modern")]
    [InlineData(false, "score")]
    [InlineData(false, "legacy")]
    [InlineData(false, "unrelated")]
    public async Task CaseScopedErasureRechecksRetryEvidenceAtFenceAndRemoval(bool atFence, string change)
    {
        string tenant = "retry-race-" + Guid.NewGuid().ToString("N");
        const string unit = "victim";
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string current = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, unit));
        string replacement = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, unit) with { CaseId = "other" });
        string other = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, "other"));
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        await db.SortedSetAddAsync(live, unit, 1);
        await db.HashSetAsync(payloads, unit, current);
        await db.SortedSetAddAsync(dead, other, 2);
        await db.SortedSetAddAsync(dead, current, 3);
        IDatabase intercepted = RetryDatabaseInterception.Create(db, (script, args) => atFence
            ? args.Length >= 18 && args[16] == "fence"
            : script.Contains("nl-retry-scoped-erasure", StringComparison.Ordinal), async () =>
        {
            switch (change)
            {
                case "modern": await db.HashSetAsync(payloads, unit, replacement); break;
                case "score": await db.SortedSetAddAsync(live, unit, 5); break;
                case "legacy": await db.SortedSetAddAsync(dead, replacement, 6); break;
                case "unrelated": await db.SortedSetAddAsync(dead, other, 7); break;
            }
        });
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var deletion = new DeleteMemoryUnitProjectionActivity(connection, graph.Connection, new GraphQueryBuilder(),
            workflowClient: Substitute.For<IDaprWorkflowClient>());
        Task<bool> DeleteAsync() => deletion.RunAsync(null!, new(tenant, "case", unit, []));
        if (change == "unrelated")
        {
            (await DeleteAsync()).ShouldBeTrue();
            (await db.HashGetAsync(payloads, unit)).HasValue.ShouldBeFalse();
            (await db.SortedSetScoreAsync(live, unit)).ShouldBeNull();
            (await db.SortedSetScoreAsync(dead, current)).ShouldBeNull();
            (await db.SortedSetScoreAsync(dead, other)).ShouldBe(7d);
        }
        else
        {
            (await Should.ThrowAsync<RedisServerException>(DeleteAsync)).Message.ShouldContain("nl-retry-payload-changed-during-erasure");
            (await db.HashGetAsync(payloads, unit)).ToString().ShouldBe(change == "modern" ? replacement : current);
            (await db.SortedSetScoreAsync(live, unit)).ShouldBe(change == "score" ? 5d : 1d);
            (await db.SortedSetScoreAsync(dead, current)).ShouldBe(3d);
            (await db.SortedSetScoreAsync(dead, replacement)).ShouldBe(change == "legacy" ? 6d : null);
            (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBe(!atFence);
        }
    }

    /// <summary>Foreign or ambiguous syntax cannot cost an attempt even when it changes during finalization.</summary>
    [Theory]
    [InlineData(false, "caseId", "foreign", "requeue")]
    [InlineData(true, "caseId", "foreign", "dead")]
    [InlineData(false, "tenantId", "foreign", "complete")]
    [InlineData(true, "id", "other", "complete")]
    [InlineData(false, "schemaGeneration", "2", "dead")]
    [InlineData(true, "embeddingConfigurationEpoch", "2", "requeue")]
    [InlineData(true, "caseId", null, "dead")]
    [InlineData(false, "projectionSourceVersion", "9007199254740992", "dead")]
    public async Task RevisionedRetryRequiresExactSyntaxUntilSettlement(bool guarded, string field, string? wrong, string settlement)
    {
        string tenant = "a" + Guid.NewGuid().ToString("N")[..19];
        const string unit = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        const string caseId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        ProjectionRevision revision = new(9007199254740993, 1, 1);
        var head = Record(tenant, unit) with { CaseId = caseId, Revision = revision };
        var next = Record(tenant, "next") with { QueuedAtTicks = 2 };
        await registry.EnqueueAsync(head, token);
        await registry.EnqueueAsync(next, token);
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, "next"), [new("tenantId", tenant), new("id", "next"), new("caseId", next.CaseId)]);
        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        await SourcePublicationVisibility.WriteRevisionAsync(db, tenant, caseId, unit, revision,
            Hexalith.Memories.EventStore.Keys.KeyFamily.Syntactic,
            [(syntax, [new HashEntry("id", unit), new HashEntry("caseId", caseId), new HashEntry("tenantId", tenant)])], false);
        RedisValue valid = await db.HashGetAsync(syntax, field);
        Task ChangeAsync() => wrong is null ? db.HashDeleteAsync(syntax, field) : db.HashSetAsync(syntax, field, wrong);
        await ChangeAsync();
        (await registry.SelectHostedBatchAsync(tenant, 1, guarded, token)).Single().ShouldBe(next);
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, unit)).ShouldBeNull();
        await db.HashSetAsync(syntax, field, valid);
        (await registry.SelectHostedBatchAsync(tenant, 1, guarded, token)).Single().ShouldBe(head);
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, unit)).ShouldBe(head);

        IDatabase intercepted = RetryDatabaseInterception.Create(db, (script, args) =>
            script.Contains("nl-retry-atomic-move-v3", StringComparison.Ordinal) && args[2] == settlement, ChangeAsync);
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var racing = new FailedNaturalLanguageEmbeddingRegistry(connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        if (settlement == "complete") { await racing.CompleteAsync(head, token); }
        else { (await racing.IncrementAttemptsAsync(head, settlement == "dead" ? 1 : 2, token)).ShouldBeFalse(); }
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit)).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head));
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), unit)).ShouldBe(1d);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), unit)).HasValue.ShouldBeFalse();
        (await db.KeyExistsAsync(FailedNaturalLanguageEmbeddingRegistry.LineageKey(tenant, unit))).ShouldBeFalse();

        await db.HashSetAsync(syntax, field, valid);
        (await registry.IncrementAttemptsAsync(head, 2, token)).ShouldBeFalse();
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, unit)).ShouldBe(head with { Attempts = 1 });
        await registry.CompleteAsync(head with { Attempts = 1 }, token);
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), unit)).ShouldBeNull();
    }

    /// <summary>Both worker modes can reach the next unit before the head's first syntax write.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task HostedSelectionRevisitsMissingSyntaxAfterPublication(bool guarded, bool revisioned)
    {
        string tenant = "a" + Guid.NewGuid().ToString("N")[..19];
        const string unit = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        const string caseId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var head = Record(tenant, unit) with { CaseId = caseId, Revision = revisioned ? new(2, 1, 1) : null };
        var next = Record(tenant, "next") with { QueuedAtTicks = 2 };
        await registry.EnqueueAsync(head, token);
        await registry.EnqueueAsync(next, token);
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, next.MemoryUnitId), [new("tenantId", tenant), new("id", next.MemoryUnitId), new("caseId", next.CaseId)]);

        (await registry.DequeueBatchAsync(tenant, 1, token)).Single().ShouldBe(head);
        (await registry.SelectHostedBatchAsync(tenant, 1, guarded, token)).Single().ShouldBe(next);
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, unit)).ShouldBeNull();
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit)).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head));
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), unit)).ShouldBe(1d);

        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        HashEntry[] fields = [new("id", unit), new("caseId", caseId), new("tenantId", tenant)];
        if (head.Revision is { } revision)
        {
            await SourcePublicationVisibility.WriteRevisionAsync(db, tenant, caseId, unit, revision,
                Hexalith.Memories.EventStore.Keys.KeyFamily.Syntactic, [(syntax, fields)], false);
        }
        else
        {
            await db.HashSetAsync(syntax, fields);
        }

        (await registry.SelectHostedBatchAsync(tenant, 1, guarded, token)).Single().ShouldBe(head);
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, unit)).ShouldBe(head);
    }

    [Fact]
    public async Task SingleRowSelectionProgressesAcrossRetainedDifferentCaseAndSiblingPair()
    {
        string tenant = "retry-retained-" + Guid.NewGuid().ToString("N");
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var differentCase = Record(tenant, "first");
        var sibling = Record(tenant, "second") with { QueuedAtTicks = 2, Revision = new(3, 2, 1) };
        var valid = Record(tenant, "third") with { QueuedAtTicks = 3 };
        string queue = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        await registry.EnqueueAsync(differentCase, token);
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, differentCase.MemoryUnitId),
            [new("tenantId", tenant), new("id", differentCase.MemoryUnitId), new("caseId", "another"), new("projectionSourceVersion", "4")]);
        await db.SortedSetAddAsync(queue, sibling.MemoryUnitId, 2);
        await db.HashSetAsync(payloads, sibling.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(sibling));
        await registry.EnqueueAsync(valid, token);

        (await registry.SelectGuardedBatchAsync(tenant, 1, token)).ShouldBeEmpty();
        (await registry.SelectGuardedBatchAsync(tenant, 1, token)).Single().ShouldBe(valid);
        foreach (var retained in new[] { differentCase, sibling })
        {
            (await db.HashGetAsync(payloads, retained.MemoryUnitId)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(retained));
            (await db.SortedSetScoreAsync(queue, retained.MemoryUnitId)).ShouldBe((double)retained.QueuedAtTicks);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostedSelectionSkipsChangedScoreAndRevisitsLargeTicks(bool guarded)
    {
        const long ticks = 639331245677891234L;
        var token = TestContext.Current.CancellationToken;
        string tenant = "retry-score-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var head = Record(tenant, "first") with { QueuedAtTicks = ticks, Revision = new(7, 1, 1) };
        var next = head with { MemoryUnitId = "second", QueuedAtTicks = ticks + 10000 };
        foreach (var record in new[] { head, next })
        {
            await registry.EnqueueAsync(record, token);
            await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, record.MemoryUnitId),
                [new("tenantId", tenant), new("id", record.MemoryUnitId), new("caseId", record.CaseId),
                    new("projectionSourceVersion", "7"), new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
        }

        string queue = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string bytes = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head);
        double changed = ticks - 5000;
        await db.SortedSetAddAsync(queue, head.MemoryUnitId, changed);
        (await registry.SelectHostedBatchAsync(tenant, 1, guarded, token)).Single().ShouldBe(next);
        await registry.CompleteAsync(next, token);
        (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, head.MemoryUnitId)).ShouldBeNull();
        await registry.CompleteAsync(head, token);
        (await registry.IncrementAttemptsAsync(head, 1, token)).ShouldBeFalse();
        (await db.HashGetAsync(payloads, head.MemoryUnitId)).ToString().ShouldBe(bytes);
        (await db.SortedSetScoreAsync(queue, head.MemoryUnitId)).ShouldBe(changed);
        await db.SortedSetAddAsync(queue, head.MemoryUnitId, ticks);
        (await registry.SelectHostedBatchAsync(tenant, 1, guarded, token)).Single().ShouldBe(head);
        await registry.CompleteAsync(head, token);
        (await db.SortedSetLengthAsync(queue)).ShouldBe(0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task OverflowSkipsProtectedHeadWhenAnEligibleVictimExists(int capacity)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "retry-cap-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = capacity }));
        var head = Record(tenant, "a") with { Revision = new(7, 1, 1) };
        var incoming = Record(tenant, "c") with { QueuedAtTicks = 3 };
        await registry.EnqueueAsync(head, token);
        if (capacity == 1)
        {
            await Should.ThrowAsync<InvalidOperationException>(() => registry.EnqueueAsync(incoming, token));
            (await db.SortedSetLengthAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant))).ShouldBe(0);
        }
        else
        {
            await registry.EnqueueAsync(Record(tenant, "b") with { QueuedAtTicks = 2 }, token);
            await registry.EnqueueAsync(incoming, token);
            (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant))).Single().ToString().ShouldBe("b");
            (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), "c")).ShouldBe(3d);
        }
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), "a")).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head));
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant), "a")).ShouldBe(1d);
        (await registry.GetBacklogCountAsync(tenant, token)).ShouldBe(capacity);
    }

    [Theory]
    [InlineData("case")]
    [InlineData("missing")]
    [InlineData("score")]
    [InlineData("replacement")]
    [InlineData("unsupported")]
    [InlineData("intervening")]
    [InlineData("dead")]
    public async Task BoundedOverflowPreservesUnprovedRevisionUntilRepair(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "retry-overflow-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        var options = Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 });
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance, options);
        var head = Record(tenant, "head") with { Revision = new(7, 1, 1), QueuedAtTicks = 639331245677891234L };
        var next = head with { MemoryUnitId = "next", QueuedAtTicks = head.QueuedAtTicks + 10000 };
        string queue = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);
        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, head.MemoryUnitId);
        Task PublishAsync(FailedNaturalLanguageEmbeddingRecord item) => db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, item.MemoryUnitId),
            [new("tenantId", tenant), new("id", item.MemoryUnitId), new("caseId", item.CaseId),
                new("projectionSourceVersion", "7"), new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
        await registry.EnqueueAsync(head, token);
        await PublishAsync(head);
        await PublishAsync(next);
        string bytes = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head);
        double score = head.QueuedAtTicks;
        if (mode == "dead")
        {
            (await registry.IncrementAttemptsAsync(head, 1, token)).ShouldBeTrue();
            await registry.EnqueueAsync(next, token);
            await db.HashSetAsync(syntax, "caseId", "foreign");
            await Should.ThrowAsync<InvalidOperationException>(() => registry.IncrementAttemptsAsync(next, 1, token));
            (await db.HashGetAsync(deadPayloads, head.MemoryUnitId)).ToString()
                .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head with { Attempts = 1 }));
            (await db.SortedSetLengthAsync(dead)).ShouldBe(1);
            (await db.SortedSetLengthAsync(queue)).ShouldBe(1);
            await PublishAsync(head);
            (await registry.IncrementAttemptsAsync(next, 1, token)).ShouldBeTrue();
            (await db.SortedSetRangeByRankAsync(dead)).Single().ToString().ShouldBe(next.MemoryUnitId);
            return;
        }

        if (mode == "score") { score -= 10000; await db.SortedSetAddAsync(queue, head.MemoryUnitId, score); }
        if (mode == "case") { await db.HashSetAsync(syntax, "caseId", "foreign"); }
        if (mode == "missing") { await db.KeyDeleteAsync(syntax); }
        if (mode == "unsupported")
        {
            bytes = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head with { Revision = new(7, 2, 1) });
            await db.HashSetAsync(payloads, head.MemoryUnitId, bytes);
        }
        var racing = registry;
        if (mode is "replacement" or "intervening")
        {
            var intercepted = RetryDatabaseInterception.Create(db, (script, args) =>
                script.Contains("nl-retry-atomic-move-v3", StringComparison.Ordinal) && args.Length > 30 && args[20] == "head", async () =>
                {
                    if (mode == "intervening") { await db.HashSetAsync(syntax, "caseId", "foreign"); return; }
                    bytes = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head with { Attempts = 1 });
                    await db.HashSetAsync(payloads, head.MemoryUnitId, bytes);
                });
            var connection = Substitute.For<IConnectionMultiplexer>();
            connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
            racing = new FailedNaturalLanguageEmbeddingRegistry(connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance, options);
        }
        await Should.ThrowAsync<InvalidOperationException>(() => racing.EnqueueAsync(next, token));
        (await db.SortedSetLengthAsync(queue)).ShouldBe(1);
        (await db.HashLengthAsync(payloads)).ShouldBe(1);
        (await db.SortedSetScoreAsync(queue, head.MemoryUnitId)).ShouldBe(score);
        (await db.HashGetAsync(payloads, head.MemoryUnitId)).ToString().ShouldBe(bytes);
        (await db.SortedSetLengthAsync(dead)).ShouldBe(0);
        await PublishAsync(head);
        await db.SortedSetAddAsync(queue, head.MemoryUnitId, head.QueuedAtTicks);
        if (mode == "unsupported") { await db.HashSetAsync(payloads, head.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(head)); }
        (await registry.SelectHostedBatchAsync(tenant, 1, true, token)).Single().MemoryUnitId.ShouldBe(head.MemoryUnitId);
        await registry.EnqueueAsync(next, token);
        (await db.SortedSetRangeByRankAsync(dead)).Single().ToString().ShouldBe(head.MemoryUnitId);
        (await db.SortedSetRangeByRankAsync(queue)).Single().ToString().ShouldBe(next.MemoryUnitId);
    }

    [Fact]
    public async Task QueueBoundsEnforcedAcrossLegacyUnversionedMixedAndProtectedQueues()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "retry-bounds-" + Guid.NewGuid().ToString("N");
        string control = "retry-bounds-ctl-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string livePayloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);

        // 1. Unversioned live head + protected revisioned dead head at cap (1, 1): repeated & concurrent enqueues must NEVER grow live or dead.
        var capOne = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        var controlReg = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        var protectedDead = Record(tenant, "dead-prot") with { Revision = new(7, 1, 1), QueuedAtTicks = 639331245677891000L };
        var liveHead = Record(tenant, "live-unv") with { QueuedAtTicks = 639331245677892000L };
        await capOne.EnqueueAsync(protectedDead, token);
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, protectedDead.MemoryUnitId),
            [new("tenantId", tenant), new("id", protectedDead.MemoryUnitId), new("caseId", protectedDead.CaseId),
                new("projectionSourceVersion", "7"), new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
        (await capOne.IncrementAttemptsAsync(protectedDead, 1, token)).ShouldBeTrue();
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, protectedDead.MemoryUnitId), "caseId", "foreign");
        await capOne.EnqueueAsync(liveHead, token);

        // Repeated unversioned and revisioned admissions must fail with dead-capacity-protected and leave both queues at size 1.
        for (int i = 0; i < 3; i++)
        {
            var incoming = Record(tenant, $"in-{i}") with { QueuedAtTicks = 639331245677893000L + i * 1000, Revision = i == 2 ? new(2, 1, 1) : null };
            (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(incoming, token)))
                .Message.ShouldBe("nl-retry-dead-capacity-protected");
            (await db.SortedSetLengthAsync(live)).ShouldBe(1);
            (await db.SortedSetLengthAsync(dead)).ShouldBe(1);
        }

        // Concurrent enqueues also remain strictly bounded at 1 and preserve liveHead and protectedDead.
        Task[] concurrent = Enumerable.Range(0, 6).Select(async i =>
        {
            var item = Record(tenant, $"conc-{i}") with { QueuedAtTicks = 639331245677900000L + i * 1000 };
            (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(item, token)))
                .Message.ShouldBe("nl-retry-dead-capacity-protected");
        }).ToArray();
        await Task.WhenAll(concurrent);
        (await db.SortedSetRangeByRankAsync(live)).Single().ToString().ShouldBe(liveHead.MemoryUnitId);
        (await db.SortedSetRangeByRankAsync(dead)).Single().ToString().ShouldBe(protectedDead.MemoryUnitId);

        // Wrong-tenant control with identical unit IDs admits cleanly without interference.
        await controlReg.EnqueueAsync(Record(control, "live-unv") with { QueuedAtTicks = 639331245677892000L }, token);
        await controlReg.EnqueueAsync(Record(control, "in-0") with { QueuedAtTicks = 639331245677893000L }, token);
        (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(control))).Single().ToString().ShouldBe("in-0");
        (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(control))).Single().ToString().ShouldBe("live-unv");

        // 2. Eligible alternative in dead queue (cap 1 live, cap 2 dead) evicts the eligible dead entry while keeping protectedDead.
        var capOneTwo = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 2 }));
        var eligibleDead = Record(tenant, "dead-elig") with { QueuedAtTicks = 639331245677891500L };
        await db.SortedSetAddAsync(dead, eligibleDead.MemoryUnitId, eligibleDead.QueuedAtTicks);
        await db.HashSetAsync(deadPayloads, eligibleDead.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(eligibleDead));
        var admitted = Record(tenant, "admitted") with { QueuedAtTicks = 639331245677910000L };
        await capOneTwo.EnqueueAsync(admitted, token);
        (await db.SortedSetRangeByRankAsync(live)).Single().ToString().ShouldBe(admitted.MemoryUnitId);
        (await db.SortedSetRangeByRankAsync(dead)).Select(v => v.ToString()).ShouldBe([protectedDead.MemoryUnitId, liveHead.MemoryUnitId], ignoreOrder: true);
        (await db.HashGetAsync(deadPayloads, eligibleDead.MemoryUnitId)).HasValue.ShouldBeFalse();

        // 3. Legacy live head + protected dead head at cap (1, 1) also refuses without exceeding cap.
        string legacyTenant = "retry-bounds-leg-" + Guid.NewGuid().ToString("N");
        var legacyReg = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        var legDead = Record(legacyTenant, "d1") with { Revision = new(5, 1, 1), QueuedAtTicks = 100 };
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(legacyTenant), legDead.MemoryUnitId, legDead.QueuedAtTicks);
        await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(legacyTenant), legDead.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(legDead));
        var legLive = Record(legacyTenant, "l1") with { QueuedAtTicks = 200 };
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(legacyTenant), FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(legLive), 200);
        (await Should.ThrowAsync<InvalidOperationException>(() => legacyReg.EnqueueAsync(Record(legacyTenant, "l2") with { QueuedAtTicks = 300 }, token)))
            .Message.ShouldBe("nl-retry-dead-capacity-protected");
        (await db.SortedSetLengthAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(legacyTenant))).ShouldBe(1);
        (await db.SortedSetLengthAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(legacyTenant))).ShouldBe(1);
    }

    [Theory]
    [InlineData("missing-membership")]
    [InlineData("changed-score")]
    [InlineData("wrong-case")]
    [InlineData("wrong-tenant")]
    [InlineData("sibling-pair")]
    [InlineData("race-during-enqueue")]
    [InlineData("valid-newer-dead")]
    public async Task DeadPayloadAloneNeverSupersedesOrPrunesLiveWork(string mode)
    {
        const long largeTicks = 639331245677891234L;
        var token = TestContext.Current.CancellationToken;
        string tenant = "retry-dead-proof-" + Guid.NewGuid().ToString("N");
        string control = "retry-dead-ctl-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string livePayloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);

        var older = Record(tenant, "u1") with { Revision = new(4, 1, 1), QueuedAtTicks = largeTicks };
        var newerDead = older with { Revision = new(5, 1, 1), QueuedAtTicks = largeTicks + 20000, Attempts = 3 };
        var following = Record(tenant, "u2") with { Revision = new(4, 1, 1), QueuedAtTicks = largeTicks + 40000 };

        // Control tenant has valid newer dead for u1; must stay completely isolated from tenant.
        var controlDead = newerDead with { TenantId = control };
        await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(control), "u1", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(controlDead));
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.DeadKey(control), "u1", controlDead.QueuedAtTicks);

        // Seed dead evidence according to mode.
        var seededDead = mode switch
        {
            "wrong-case" => newerDead with { CaseId = "other-case" },
            "wrong-tenant" => newerDead with { TenantId = control },
            "sibling-pair" => newerDead with { Revision = new(5, 2, 1) },
            _ => newerDead,
        };
        string deadBytes = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(seededDead);
        await db.HashSetAsync(deadPayloads, "u1", deadBytes);
        if (mode != "missing-membership")
        {
            double score = mode == "changed-score" ? seededDead.QueuedAtTicks - 10000 : seededDead.QueuedAtTicks;
            await db.SortedSetAddAsync(dead, "u1", score);
        }

        // 1. Test enqueue suppression/replacement.
        if (mode == "valid-newer-dead")
        {
            await registry.EnqueueAsync(older, token);
            (await db.SortedSetLengthAsync(live)).ShouldBe(0);
            (await db.HashGetAsync(livePayloads, "u1")).HasValue.ShouldBeFalse();
            // Even newer version 6 still admits cleanly.
            var newest = older with { Revision = new(6, 1, 1), QueuedAtTicks = largeTicks + 60000 };
            await registry.EnqueueAsync(newest, token);
            (await db.HashGetAsync(livePayloads, "u1")).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(newest));
            await db.KeyDeleteAsync([live, livePayloads]);
        }
        else if (mode == "race-during-enqueue")
        {
            bool raced = false;
            IDatabase intercepted = RetryDatabaseInterception.Create(db,
                (script, _) => !raced && script.Contains("nl-retry-atomic-move-v3", StringComparison.Ordinal),
                async () =>
                {
                    raced = true;
                    await db.SortedSetRemoveAsync(dead, "u1");
                });
            var conn = Substitute.For<IConnectionMultiplexer>();
            conn.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
            var racing = new FailedNaturalLanguageEmbeddingRegistry(conn, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
            (await Should.ThrowAsync<InvalidOperationException>(() => racing.EnqueueAsync(older, token)))
                .Message.ShouldBe("nl-retry-dead-score-conflict");
            raced.ShouldBeTrue();
            (await db.SortedSetLengthAsync(live)).ShouldBe(0);
        }
        else
        {
            string expectedError = mode switch
            {
                "missing-membership" or "changed-score" => "nl-retry-dead-score-conflict",
                "sibling-pair" => "nl-retry-non-initial-pair-unsupported",
                _ => "nl-retry-payload-scope",
            };
            (await Should.ThrowAsync<InvalidOperationException>(() => registry.EnqueueAsync(older, token)))
                .Message.ShouldBe(expectedError);
            (await db.SortedSetLengthAsync(live)).ShouldBe(0);
        }

        // 2. Test hosted selection pruning & non-starvation of valid following work at batch size 1.
        await db.SortedSetAddAsync(live, older.MemoryUnitId, older.QueuedAtTicks);
        await db.HashSetAsync(livePayloads, older.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(older));
        await registry.EnqueueAsync(following, token);
        foreach (var item in new[] { older, following })
        {
            await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, item.MemoryUnitId),
                [new("tenantId", tenant), new("id", item.MemoryUnitId), new("caseId", item.CaseId),
                    new("projectionSourceVersion", "4"), new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
        }

        if (mode == "race-during-enqueue")
        {
            // dead membership was removed by the race above -> u1 must NOT be pruned.
            (await registry.SelectHostedBatchAsync(tenant, 1, true, token)).Single().ShouldBe(following);
            (await db.HashGetAsync(livePayloads, "u1")).HasValue.ShouldBeTrue();
        }
        else if (mode == "valid-newer-dead")
        {
            // Valid newer dead prunes older u1 and returns following u2.
            (await registry.SelectHostedBatchAsync(tenant, 1, true, token)).Single().ShouldBe(following);
            (await db.HashGetAsync(livePayloads, "u1")).HasValue.ShouldBeFalse();
            (await db.SortedSetScoreAsync(live, "u1")).ShouldBeNull();
        }
        else
        {
            // Unproved dead evidence retains u1 untouched AND advances to valid following u2 in both modes.
            (await registry.SelectHostedBatchAsync(tenant, 1, true, token)).Single().ShouldBe(following);
            (await registry.SelectHostedBatchAsync(tenant, 1, false, token)).Single().ShouldBe(following);
            (await db.HashGetAsync(livePayloads, "u1")).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(older));
            (await db.SortedSetScoreAsync(live, "u1")).ShouldBe((double)older.QueuedAtTicks);
        }

        // Control tenant remains unaffected.
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(control), "u1")).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(controlDead));
    }

    [Theory]
    [InlineData("live")]
    [InlineData("dead")]
    public async Task RevisionCompensationRequiresExactRevisionOwnersBytesMembershipAndScore(string queueMode)
    {
        const long largeTicks = 639331245677891234L;
        string tenant = "a" + Guid.NewGuid().ToString("N")[..19];
        string otherTenant = "b" + Guid.NewGuid().ToString("N")[..19];
        string caseId = Hexalith.Memories.Server.Identifiers.CaseAndMemoryUnitIdIssuer.Issue();
        string otherCase = Hexalith.Memories.Server.Identifiers.CaseAndMemoryUnitIdIssuer.Issue();
        static string NewUnit() => Hexalith.Memories.Server.Identifiers.CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        bool isLive = queueMode == "live";
        string queue = isLive ? FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant) : FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string payloads = isLive ? FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant) : FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);
        var rev7 = new ProjectionRevision(7, 1, 1);
        var rev8 = new ProjectionRevision(8, 1, 1);
        var activity = new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, new GraphQueryBuilder());

        async Task SeedAsync(FailedNaturalLanguageEmbeddingRecord rec, double? score = null, bool addMember = true)
        {
            string q = isLive ? FailedNaturalLanguageEmbeddingRegistry.LiveKey(rec.TenantId) : FailedNaturalLanguageEmbeddingRegistry.DeadKey(rec.TenantId);
            string p = isLive ? FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(rec.TenantId) : FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(rec.TenantId);
            await db.HashSetAsync(p, rec.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(rec));
            if (addMember)
            {
                await db.SortedSetAddAsync(q, rec.MemoryUnitId, score ?? rec.QueuedAtTicks);
                if (isLive) { await db.SetAddAsync(FailedNaturalLanguageEmbeddingRegistry.TenantBacklogKey, rec.TenantId); }
            }
            else
            {
                await db.SortedSetRemoveAsync(q, rec.MemoryUnitId);
            }
        }

        // 1. Positive compensation when syntax was NEVER written.
        var noSyntax = Record(tenant, NewUnit()) with { CaseId = caseId, Revision = rev7, QueuedAtTicks = largeTicks };
        await SeedAsync(noSyntax);
        await activity.RunAsync(null!, new(tenant, caseId, noSyntax.MemoryUnitId, []) { Revision = rev7 });
        (await db.HashGetAsync(payloads, noSyntax.MemoryUnitId)).HasValue.ShouldBeFalse();
        (await db.SortedSetScoreAsync(queue, noSyntax.MemoryUnitId)).ShouldBeNull();
        if (isLive) { (await db.SetContainsAsync(FailedNaturalLanguageEmbeddingRegistry.TenantBacklogKey, tenant)).ShouldBeFalse(); }

        // 2. Positive compensation when syntax was ALREADY compensated (guard retained with compensated=1, hash deleted).
        var alreadyComp = Record(tenant, NewUnit()) with { CaseId = caseId, Revision = rev7, QueuedAtTicks = largeTicks + 1000 };
        string syntaxKey = IndexSchemaDefinitions.BuildSyntacticKey(tenant, alreadyComp.MemoryUnitId);
        await SourcePublicationVisibility.WriteRevisionAsync(db, tenant, caseId, alreadyComp.MemoryUnitId, rev7,
            Hexalith.Memories.EventStore.Keys.KeyFamily.Syntactic, [(syntaxKey, [new("id", alreadyComp.MemoryUnitId), new("caseId", caseId), new("tenantId", tenant)])], false);
        await RedisProjectionFence.CompensateAsync(db, tenant, caseId, alreadyComp.MemoryUnitId, rev7,
            Hexalith.Memories.EventStore.Keys.KeyFamily.Syntactic, SourcePublicationVisibility.Keys(tenant, caseId, alreadyComp.MemoryUnitId, rev7));
        (await db.KeyExistsAsync(syntaxKey)).ShouldBeFalse();
        await SeedAsync(alreadyComp);
        await activity.RunAsync(null!, new(tenant, caseId, alreadyComp.MemoryUnitId, []) { Revision = rev7 });
        (await db.HashGetAsync(payloads, alreadyComp.MemoryUnitId)).HasValue.ShouldBeFalse();
        (await db.SortedSetScoreAsync(queue, alreadyComp.MemoryUnitId)).ShouldBeNull();

        // 3. Missing membership, independently changed score, newer revision, unversioned, wrong case, and wrong tenant MUST all be retained.
        var missingMember = Record(tenant, NewUnit()) with { CaseId = caseId, Revision = rev7, QueuedAtTicks = largeTicks + 2000 };
        var changedScore = Record(tenant, NewUnit()) with { CaseId = caseId, Revision = rev7, QueuedAtTicks = largeTicks + 3000 };
        var newerRev = Record(tenant, NewUnit()) with { CaseId = caseId, Revision = rev8, QueuedAtTicks = largeTicks + 4000 };
        var unversioned = Record(tenant, NewUnit()) with { CaseId = caseId, Revision = null, QueuedAtTicks = largeTicks + 5000 };
        var wrongCase = Record(tenant, NewUnit()) with { CaseId = otherCase, Revision = rev7, QueuedAtTicks = largeTicks + 6000 };
        var wrongTenantRec = Record(otherTenant, NewUnit()) with { CaseId = caseId, Revision = rev7, QueuedAtTicks = largeTicks + 7000 };

        await SeedAsync(missingMember, addMember: false);
        await SeedAsync(changedScore, score: changedScore.QueuedAtTicks - 10000);
        await SeedAsync(newerRev);
        await SeedAsync(unversioned);
        await SeedAsync(wrongCase);
        await SeedAsync(wrongTenantRec);

        await activity.RunAsync(null!, new(tenant, caseId, missingMember.MemoryUnitId, []) { Revision = rev7 });
        await activity.RunAsync(null!, new(tenant, caseId, changedScore.MemoryUnitId, []) { Revision = rev7 });
        await activity.RunAsync(null!, new(tenant, caseId, newerRev.MemoryUnitId, []) { Revision = rev7 });
        await activity.RunAsync(null!, new(tenant, caseId, unversioned.MemoryUnitId, []) { Revision = rev7 });
        await activity.RunAsync(null!, new(tenant, caseId, wrongCase.MemoryUnitId, []) { Revision = rev7 });
        await activity.RunAsync(null!, new(tenant, caseId, wrongTenantRec.MemoryUnitId, []) { Revision = rev7 });

        (await db.HashGetAsync(payloads, missingMember.MemoryUnitId)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(missingMember));
        (await db.HashGetAsync(payloads, changedScore.MemoryUnitId)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(changedScore));
        (await db.SortedSetScoreAsync(queue, changedScore.MemoryUnitId)).ShouldBe((double)(changedScore.QueuedAtTicks - 10000));
        (await db.HashGetAsync(payloads, newerRev.MemoryUnitId)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(newerRev));
        (await db.HashGetAsync(payloads, unversioned.MemoryUnitId)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(unversioned));
        (await db.HashGetAsync(payloads, wrongCase.MemoryUnitId)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(wrongCase));
        (await db.HashGetAsync(isLive ? FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(otherTenant) : FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(otherTenant),
            wrongTenantRec.MemoryUnitId)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(wrongTenantRec));

        // 4. Direct concurrent replacement AND direct concurrent score change between read and final mutation retain the changed record.
        foreach (string race in new[] { "replace-bytes", "change-score" })
        {
            var racingRec = Record(tenant, NewUnit()) with { CaseId = caseId, Revision = rev7, QueuedAtTicks = largeTicks + 9000 };
            await SeedAsync(racingRec);
            string replacementBytes = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(racingRec with { Attempts = 2 });
            bool injected = false;
            IDatabase intercepted = RetryDatabaseInterception.Create(db,
                (script, args) => !injected && script.Contains("nl-retry-observed-prune-v1", StringComparison.Ordinal) && args[0] == racingRec.MemoryUnitId,
                async () =>
                {
                    injected = true;
                    if (race == "replace-bytes") { await db.HashSetAsync(payloads, racingRec.MemoryUnitId, replacementBytes); }
                    else { await db.SortedSetAddAsync(queue, racingRec.MemoryUnitId, racingRec.QueuedAtTicks + 5000); }
                });
            var conn = Substitute.For<IConnectionMultiplexer>();
            conn.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
            var racingActivity = new DeleteMemoryUnitProjectionActivity(conn, graph.Connection, new GraphQueryBuilder());
            await racingActivity.RunAsync(null!, new(tenant, caseId, racingRec.MemoryUnitId, []) { Revision = rev7 });
            injected.ShouldBeTrue();
            (await db.HashGetAsync(payloads, racingRec.MemoryUnitId)).ToString().ShouldBe(
                race == "replace-bytes" ? replacementBytes : FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(racingRec));
            (await db.SortedSetScoreAsync(queue, racingRec.MemoryUnitId)).ShouldBe(
                race == "replace-bytes" ? (double)racingRec.QueuedAtTicks : (double)(racingRec.QueuedAtTicks + 5000));
        }
    }

    [Fact]
    public async Task PreExistingQueueExcessBehindProtectedHeadTrimsEligibleHigherRankVictims()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "excess-trim-" + Guid.NewGuid().ToString("N");
        string control = "excess-ctl-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string livePayloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);

        // Seed control tenant with identical unit IDs to prove tenant isolation.
        var ctlReg = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 2, DeadRetryQueueMaxEntries = 2 }));
        await ctlReg.EnqueueAsync(Record(control, "live-elig") with { QueuedAtTicks = 100 }, token);

        // 1. Live queue pre-existing excess (cap 1 with 2 entries: rank 0 protected, rank 1 eligible):
        // AdmitWithRoomAsync trims rank 1 to dead without being permanently blocked by rank 0.
        var capOne = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 5 }));
        var liveProt = Record(tenant, "live-prot") with { Revision = new(5, 1, 1), QueuedAtTicks = 100 };
        var liveElig = Record(tenant, "live-elig") with { QueuedAtTicks = 200 };
        await db.SortedSetAddAsync(live, [new(liveProt.MemoryUnitId, liveProt.QueuedAtTicks), new(liveElig.MemoryUnitId, liveElig.QueuedAtTicks)]);
        await db.HashSetAsync(livePayloads, [
            new(liveProt.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(liveProt)),
            new(liveElig.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(liveElig)),
        ]);

        // Enqueuing a new entry trims liveElig down to cap 1, then refuses because only liveProt remains at cap 1.
        (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(Record(tenant, "live-new") with { QueuedAtTicks = 300 }, token)))
            .Message.ShouldBe("nl-retry-live-capacity-protected");
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe([liveProt.MemoryUnitId]);
        (await db.SortedSetScoreAsync(dead, liveElig.MemoryUnitId)).ShouldBe(200d);

        // With cap 2 and 3 pre-existing live entries (rank 0 protected, rank 1 & 2 eligible), excess trims AND admission succeeds!
        var capTwo = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 2, DeadRetryQueueMaxEntries = 5 }));
        var liveElig2 = Record(tenant, "live-elig-2") with { QueuedAtTicks = 210 };
        var liveElig3 = Record(tenant, "live-elig-3") with { QueuedAtTicks = 220 };
        await db.SortedSetAddAsync(live, [new(liveElig2.MemoryUnitId, liveElig2.QueuedAtTicks), new(liveElig3.MemoryUnitId, liveElig3.QueuedAtTicks)]);
        await db.HashSetAsync(livePayloads, [
            new(liveElig2.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(liveElig2)),
            new(liveElig3.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(liveElig3)),
        ]);
        await capTwo.EnqueueAsync(Record(tenant, "live-admitted") with { QueuedAtTicks = 350 }, token);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe([liveProt.MemoryUnitId, "live-admitted"]);

        // 2. Dead queue pre-existing excess (cap 1 with 2 entries: rank 0 protected, rank 1 eligible):
        await db.KeyDeleteAsync([live, livePayloads, dead, deadPayloads]);
        var deadCapOne = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 2, DeadRetryQueueMaxEntries = 1 }));
        var deadProt = Record(tenant, "dead-prot") with { Revision = new(6, 1, 1), QueuedAtTicks = 100 };
        var deadElig = Record(tenant, "dead-elig") with { QueuedAtTicks = 200 };
        await db.SortedSetAddAsync(dead, [new(deadProt.MemoryUnitId, deadProt.QueuedAtTicks), new(deadElig.MemoryUnitId, deadElig.QueuedAtTicks)]);
        await db.HashSetAsync(deadPayloads, [
            new(deadProt.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(deadProt)),
            new(deadElig.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(deadElig)),
        ]);
        var dying = Record(tenant, "dying") with { QueuedAtTicks = 300 };
        await deadCapOne.EnqueueAsync(dying, token);
        // Dead-lettering triggers TrimQueueAsync which scans past deadProt and evicts deadElig down to cap 1, then refuses because deadProt is protected.
        (await Should.ThrowAsync<InvalidOperationException>(() => deadCapOne.IncrementAttemptsAsync(dying, 1, token)))
            .Message.ShouldBe("nl-retry-dead-capacity-protected");
        (await db.SortedSetRangeByRankAsync(dead)).Select(v => v.ToString()).ShouldBe([deadProt.MemoryUnitId]);
        (await db.HashGetAsync(deadPayloads, deadElig.MemoryUnitId)).HasValue.ShouldBeFalse();

        // With dead cap 2 and 3 pre-existing dead entries (rank 0 protected, rank 1 & 2 eligible), excess trims AND dead-lettering succeeds!
        var deadCapTwo = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 2, DeadRetryQueueMaxEntries = 2 }));
        var deadElig2 = Record(tenant, "dead-elig-2") with { QueuedAtTicks = 210 };
        var deadElig3 = Record(tenant, "dead-elig-3") with { QueuedAtTicks = 220 };
        await db.SortedSetAddAsync(dead, [new(deadElig2.MemoryUnitId, deadElig2.QueuedAtTicks), new(deadElig3.MemoryUnitId, deadElig3.QueuedAtTicks)]);
        await db.HashSetAsync(deadPayloads, [
            new(deadElig2.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(deadElig2)),
            new(deadElig3.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(deadElig3)),
        ]);
        (await deadCapTwo.IncrementAttemptsAsync(dying, 1, token)).ShouldBeTrue();
        (await db.SortedSetRangeByRankAsync(dead)).Select(v => v.ToString()).ShouldBe([deadProt.MemoryUnitId, dying.MemoryUnitId]);

        // 3. Full-protected excess refusal controls (both rank 0 and rank 1 protected in live and dead):
        await db.KeyDeleteAsync([live, livePayloads, dead, deadPayloads]);
        var fullProt = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        var prot1 = Record(tenant, "prot-1") with { Revision = new(7, 1, 1), QueuedAtTicks = 100 };
        var prot2 = Record(tenant, "prot-2") with { Revision = new(7, 1, 1), QueuedAtTicks = 200 };
        await db.SortedSetAddAsync(live, [new(prot1.MemoryUnitId, prot1.QueuedAtTicks), new(prot2.MemoryUnitId, prot2.QueuedAtTicks)]);
        await db.HashSetAsync(livePayloads, [
            new(prot1.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(prot1)),
            new(prot2.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(prot2)),
        ]);
        (await Should.ThrowAsync<InvalidOperationException>(() => fullProt.EnqueueAsync(Record(tenant, "blocked") with { QueuedAtTicks = 300 }, token)))
            .Message.ShouldBe("nl-retry-live-capacity-protected");
        (await db.SortedSetLengthAsync(live)).ShouldBe(2);

        await db.KeyDeleteAsync([live, livePayloads]);
        await db.SortedSetAddAsync(dead, [new(prot1.MemoryUnitId, prot1.QueuedAtTicks), new(prot2.MemoryUnitId, prot2.QueuedAtTicks)]);
        await db.HashSetAsync(deadPayloads, [
            new(prot1.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(prot1)),
            new(prot2.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(prot2)),
        ]);
        var blockedDead = Record(tenant, "blocked-dead") with { QueuedAtTicks = 300 };
        await fullProt.EnqueueAsync(blockedDead, token);
        (await Should.ThrowAsync<InvalidOperationException>(() => fullProt.IncrementAttemptsAsync(blockedDead, 1, token)))
            .Message.ShouldBe("nl-retry-dead-capacity-protected");
        (await db.SortedSetLengthAsync(dead)).ShouldBe(2);

        // Wrong-tenant control remained intact throughout.
        (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(control))).Single().ToString().ShouldBe("live-elig");
    }

    [Theory]
    [InlineData("unqualified-shape")]
    [InlineData("wrong-tenant-scope")]
    [InlineData("wrong-unit-scope")]
    public async Task VictimSelectionSkipsUnqualifiedShapeAndScopeMismatchedHeadsWhileRefusingAllUnprovableQueues(string kind)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "skip-unprovable-" + Guid.NewGuid().ToString("N");
        string control = "skip-ctl-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string livePayloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);
        string expectedRefusal = kind == "unqualified-shape"
            ? "nl-retry-legacy-lineage-reconciliation-required"
            : "nl-retry-payload-scope";

        string BadPayload(string memberId) => kind switch
        {
            "unqualified-shape" => FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, memberId))[..^1] + ",\"extra\":\"unknown\"}",
            "wrong-tenant-scope" => FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(control, memberId)),
            _ => FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, "other-" + memberId)),
        };

        // Control tenant admits cleanly with identical IDs.
        var ctlReg = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        await ctlReg.EnqueueAsync(Record(control, "bad-head") with { QueuedAtTicks = 10 }, token);

        // 1. Enqueue at cap 2: rank 0 is unprovable, rank 1 is eligible -> skips rank 0 (keeps intact), overflows rank 1, admits incoming!
        var capTwo = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 2, DeadRetryQueueMaxEntries = 2 }));
        string badLiveBytes = BadPayload("bad-head");
        var eligLive = Record(tenant, "elig-1") with { QueuedAtTicks = 20 };
        await db.SortedSetAddAsync(live, [new("bad-head", 10), new(eligLive.MemoryUnitId, eligLive.QueuedAtTicks)]);
        await db.HashSetAsync(livePayloads, [new("bad-head", badLiveBytes), new(eligLive.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(eligLive))]);

        var incoming = Record(tenant, "incoming") with { QueuedAtTicks = 30 };
        await capTwo.EnqueueAsync(incoming, token);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["bad-head", "incoming"]);
        (await db.HashGetAsync(livePayloads, "bad-head")).ToString().ShouldBe(badLiveBytes);
        (await db.SortedSetScoreAsync(dead, eligLive.MemoryUnitId)).ShouldBe(20d);

        // 2. Attempt increment (dead-lettering) at dead cap 2: rank 0 dead is unprovable, rank 1 dead is eligLive -> skips rank 0, evicts eligLive, dead-letters incoming!
        string badDeadBytes = BadPayload("bad-dead");
        await db.SortedSetAddAsync(dead, "bad-dead", 5);
        await db.HashSetAsync(deadPayloads, "bad-dead", badDeadBytes);
        (await capTwo.IncrementAttemptsAsync(incoming, 1, token)).ShouldBeTrue();
        (await db.SortedSetRangeByRankAsync(dead)).Select(v => v.ToString()).ShouldBe(["bad-dead", "incoming"]);
        (await db.HashGetAsync(deadPayloads, "bad-dead")).ToString().ShouldBe(badDeadBytes);
        (await db.HashGetAsync(deadPayloads, eligLive.MemoryUnitId)).HasValue.ShouldBeFalse();

        // 3. Overflow trimming on pre-existing excess (cap 1 with 2 entries: rank 0 unprovable, rank 1 eligible) in BOTH live and dead:
        await db.KeyDeleteAsync([live, livePayloads, dead, deadPayloads]);
        var capOne = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        await db.SortedSetAddAsync(live, [new("bad-head", 10), new(eligLive.MemoryUnitId, 20)]);
        await db.HashSetAsync(livePayloads, [new("bad-head", badLiveBytes), new(eligLive.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(eligLive))]);
        (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(Record(tenant, "refused-live") with { QueuedAtTicks = 30 }, token)))
            .Message.ShouldBe(expectedRefusal);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["bad-head"]);
        (await db.HashGetAsync(livePayloads, "bad-head")).ToString().ShouldBe(badLiveBytes);
        (await db.SortedSetRangeByRankAsync(dead)).Select(v => v.ToString()).ShouldBe([eligLive.MemoryUnitId]);

        // Dead excess trim: add bad-dead at rank 0 behind cap 1, dead-lettering a new live unit trims eligLive then refuses with expectedRefusal.
        await db.KeyDeleteAsync([live, livePayloads]);
        await db.SortedSetAddAsync(dead, "bad-dead", 5);
        await db.HashSetAsync(deadPayloads, "bad-dead", badDeadBytes);
        var toDead = Record(tenant, "to-dead") with { QueuedAtTicks = 40 };
        await capOne.EnqueueAsync(toDead, token);
        (await Should.ThrowAsync<InvalidOperationException>(() => capOne.IncrementAttemptsAsync(toDead, 1, token)))
            .Message.ShouldBe(expectedRefusal);
        (await db.SortedSetRangeByRankAsync(dead)).Select(v => v.ToString()).ShouldBe(["bad-dead"]);
        (await db.HashGetAsync(deadPayloads, "bad-dead")).ToString().ShouldBe(badDeadBytes);
        (await db.HashGetAsync(deadPayloads, eligLive.MemoryUnitId)).HasValue.ShouldBeFalse();

        // Wrong-tenant control stayed completely isolated.
        (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(control))).Single().ToString().ShouldBe("bad-head");
    }

    [Fact]
    public async Task SingleSlotLiveReEnqueueReplacesOrHonorsOwnLegacyMemberWithoutEvictingProtectedPeers()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "single-legacy-" + Guid.NewGuid().ToString("N");
        string control = "single-ctl-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string livePayloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);
        var capOne = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));

        // Seed full protected dead queue at cap 1 to prove same-unit legacy replacement NEVER touches dead capacity.
        var protDead = Record(tenant, "dead-prot") with { Revision = new(9, 1, 1), QueuedAtTicks = 50 };
        await db.SortedSetAddAsync(dead, protDead.MemoryUnitId, protDead.QueuedAtTicks);
        await db.HashSetAsync(deadPayloads, protDead.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(protDead));

        // Seed wrong-tenant control with identical legacy unit ID to prove tenant isolation.
        var ctlLegacy = Record(control, "unit-1") with { QueuedAtTicks = 100 };
        string ctlLegacyJson = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(ctlLegacy);
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(control), ctlLegacyJson, ctlLegacy.QueuedAtTicks);

        // 1. Same unversioned work re-enqueued over own legacy member at cap 1 -> replaces in place without exceeding cap 1 or touching dead.
        var unv = Record(tenant, "unit-1") with { QueuedAtTicks = 100 };
        string unvLegacyJson = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(unv);
        await db.SortedSetAddAsync(live, unvLegacyJson, unv.QueuedAtTicks);
        await capOne.EnqueueAsync(unv, token);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["unit-1"]);
        (await db.HashGetAsync(livePayloads, "unit-1")).ToString().ShouldBe(unvLegacyJson);
        (await db.SortedSetRangeByRankAsync(dead)).Select(v => v.ToString()).ShouldBe([protDead.MemoryUnitId]);

        // 2. Newer revisioned work re-enqueued over own unversioned AND older revisioned legacy members at cap 1.
        await db.KeyDeleteAsync([live, livePayloads]);
        await db.SortedSetAddAsync(live, unvLegacyJson, unv.QueuedAtTicks);
        var rev2 = unv with { Revision = new(2, 1, 1), QueuedAtTicks = 200, TruncatedRawJsonPayload = "rev2" };
        await capOne.EnqueueAsync(rev2, token);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["unit-1"]);
        (await db.HashGetAsync(livePayloads, "unit-1")).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(rev2));

        await db.KeyDeleteAsync([live, livePayloads]);
        string rev2LegacyJson = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(rev2);
        await db.SortedSetAddAsync(live, rev2LegacyJson, rev2.QueuedAtTicks);
        var rev3 = rev2 with { Revision = new(3, 1, 1), QueuedAtTicks = 300, TruncatedRawJsonPayload = "rev3" };
        await capOne.EnqueueAsync(rev3, token);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["unit-1"]);
        (await db.HashGetAsync(livePayloads, "unit-1")).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(rev3));

        // 3. Equal or older revision (or unversioned) over own revisioned legacy member at cap 1 -> superseded no-op (does not throw or overwrite).
        await db.KeyDeleteAsync([live, livePayloads]);
        string rev3LegacyJson = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(rev3);
        await db.SortedSetAddAsync(live, rev3LegacyJson, rev3.QueuedAtTicks);
        await capOne.EnqueueAsync(rev3, token);
        await capOne.EnqueueAsync(rev2, token);
        await capOne.EnqueueAsync(unv, token);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe([rev3LegacyJson]);
        (await db.HashGetAsync(livePayloads, "unit-1")).HasValue.ShouldBeFalse();

        // 4. Score-corrupted revisioned legacy member and foreign-case legacy member refuse without mutating.
        await db.SortedSetAddAsync(live, rev3LegacyJson, rev3.QueuedAtTicks + 50);
        (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(rev3 with { Revision = new(4, 1, 1), QueuedAtTicks = 400 }, token)))
            .Message.ShouldBe("nl-retry-live-score-conflict");
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe([rev3LegacyJson]);

        await db.KeyDeleteAsync([live, livePayloads]);
        string foreignCaseLegacy = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(unv with { CaseId = "other-case" });
        await db.SortedSetAddAsync(live, foreignCaseLegacy, unv.QueuedAtTicks);
        (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(rev2, token)))
            .Message.ShouldBe("nl-retry-payload-scope");
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe([foreignCaseLegacy]);

        // 5. Protected-other-unit negative: unrelated protected unit at cap 1 still refuses admission.
        await db.KeyDeleteAsync([live, livePayloads]);
        var otherProt = Record(tenant, "other-prot") with { Revision = new(5, 1, 1), QueuedAtTicks = 150 };
        await db.SortedSetAddAsync(live, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(otherProt), otherProt.QueuedAtTicks);
        (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(rev2, token)))
            .Message.ShouldBe("nl-retry-live-capacity-protected");
        (await db.SortedSetLengthAsync(live)).ShouldBe(1);
        (await db.HashGetAsync(livePayloads, "unit-1")).HasValue.ShouldBeFalse();

        // 6. Wrong-tenant control legacy member remained untouched.
        (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(control))).Single().ToString().ShouldBe(ctlLegacyJson);
    }

    [Theory]
    [InlineData("nl-retry-payload-scope")]
    [InlineData("nl-retry-non-initial-pair-unsupported")]
    [InlineData("nl-retry-revision-invalid")]
    public async Task PreExistingLiveExcessTrimAdvancesPastUnprovableDeadCounterpart(string counterpartFault)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "excess-dead-cp-" + Guid.NewGuid().ToString("N");
        string control = "excess-dead-ctl-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string livePayloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);

        string BadDeadCounterpart(string unitId) => counterpartFault switch
        {
            "nl-retry-payload-scope" => FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, unitId) with { CaseId = "foreign-case" }),
            "nl-retry-non-initial-pair-unsupported" => FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, unitId) with { Revision = new(5, 2, 1), QueuedAtTicks = 50 }),
            _ => FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, unitId) with { Revision = new(1, 1, 1), QueuedAtTicks = 50 })
                .Replace("\"sourceVersion\":1", "\"sourceVersion\":0", StringComparison.Ordinal),
        };
        string expectedCounterpartError = counterpartFault == "nl-retry-revision-invalid"
            ? "nl-retry-payload-scope"
            : counterpartFault;

        // Control tenant with identical unit IDs admits cleanly.
        var ctlReg = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 2, DeadRetryQueueMaxEntries = 5 }));
        await ctlReg.EnqueueAsync(Record(control, "u0") with { QueuedAtTicks = 10 }, token);

        // 1. Cap 2 with 3 pre-existing live entries: u0 (rank 0) has unprovable dead counterpart; u1 (rank 1) & u2 (rank 2) are eligible.
        // Excess trim must skip u0, trim u1, then admit incoming by evicting u2.
        var capTwo = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 2, DeadRetryQueueMaxEntries = 5 }));
        var u0 = Record(tenant, "u0") with { QueuedAtTicks = 100 };
        var u1 = Record(tenant, "u1") with { QueuedAtTicks = 200 };
        var u2 = Record(tenant, "u2") with { QueuedAtTicks = 300 };
        string badDeadBytes = BadDeadCounterpart("u0");
        await db.SortedSetAddAsync(dead, "u0", 50);
        await db.HashSetAsync(deadPayloads, "u0", badDeadBytes);
        await db.SortedSetAddAsync(live, [new("u0", 100), new("u1", 200), new("u2", 300)]);
        await db.HashSetAsync(livePayloads, [
            new("u0", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u0)),
            new("u1", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u1)),
            new("u2", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u2)),
        ]);

        var incoming = Record(tenant, "incoming") with { QueuedAtTicks = 400 };
        await capTwo.EnqueueAsync(incoming, token);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["u0", "incoming"]);
        (await db.HashGetAsync(deadPayloads, "u0")).ToString().ShouldBe(badDeadBytes);
        (await db.SortedSetScoreAsync(dead, "u1")).ShouldBe(200d);
        (await db.SortedSetScoreAsync(dead, "u2")).ShouldBe(300d);

        // 2. Cap 1 with 2 pre-existing live entries [u0, u1]: trims u1 down to cap 1, then refuses with exact error leaving u0 intact.
        await db.KeyDeleteAsync([live, livePayloads, dead, deadPayloads]);
        var capOne = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 5 }));
        await db.SortedSetAddAsync(dead, "u0", 50);
        await db.HashSetAsync(deadPayloads, "u0", badDeadBytes);
        await db.SortedSetAddAsync(live, [new("u0", 100), new("u1", 200)]);
        await db.HashSetAsync(livePayloads, [
            new("u0", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u0)),
            new("u1", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u1)),
        ]);
        (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(Record(tenant, "blocked") with { QueuedAtTicks = 500 }, token)))
            .Message.ShouldBe(expectedCounterpartError);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["u0"]);
        (await db.SortedSetScoreAsync(dead, "u1")).ShouldBe(200d);
        (await db.HashGetAsync(deadPayloads, "u0")).ToString().ShouldBe(badDeadBytes);

        // 3. All-unprovable dead counterparts refusal control: both u0 and u1 have bad dead counterparts at cap 1 -> refuses cleanly, preserves both.
        await db.KeyDeleteAsync([live, livePayloads, dead, deadPayloads]);
        string badDeadU1 = BadDeadCounterpart("u1");
        await db.SortedSetAddAsync(dead, [new("u0", 50), new("u1", 60)]);
        await db.HashSetAsync(deadPayloads, [new("u0", badDeadBytes), new("u1", badDeadU1)]);
        await db.SortedSetAddAsync(live, [new("u0", 100), new("u1", 200)]);
        await db.HashSetAsync(livePayloads, [
            new("u0", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u0)),
            new("u1", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u1)),
        ]);
        (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(Record(tenant, "blocked-2") with { QueuedAtTicks = 500 }, token)))
            .Message.ShouldBe(expectedCounterpartError);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["u0", "u1"]);
        (await db.HashGetAsync(deadPayloads, "u0")).ToString().ShouldBe(badDeadBytes);
        (await db.HashGetAsync(deadPayloads, "u1")).ToString().ShouldBe(badDeadU1);

        // Control tenant untouched.
        (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(control))).Single().ToString().ShouldBe("u0");
    }

    [Theory]
    [InlineData("unqualified-dead")]
    [InlineData("wrong-scope-dead")]
    public async Task PreExistingLiveExcessTrimHandlesAllUnprovableDeadQueueWithoutPrematureAbort(string deadFault)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "excess-bad-dead-" + Guid.NewGuid().ToString("N");
        string control = "excess-bad-ctl-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string livePayloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);
        string expectedError = deadFault == "unqualified-dead"
            ? "nl-retry-legacy-lineage-reconciliation-required"
            : "nl-retry-payload-scope";
        string badDeadBytes = deadFault == "unqualified-dead"
            ? FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, "bad-dead"))[..^1] + ",\"extra\":\"x\"}"
            : FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(control, "bad-dead"));

        var ctlReg = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        await ctlReg.EnqueueAsync(Record(control, "u0") with { QueuedAtTicks = 10 }, token);

        // 1. Dead cap 1 is full with unprovable bad-dead. Live cap 1 has 2 pre-existing entries:
        // rank 0 u0 (needs dead slot -> fails on dead queue), rank 1 corrupt-null (removable directly without dead slot!).
        // TrimLiveQueueAsync must advance past u0 to remove rank 1, clearing excess!
        var capOne = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 1, DeadRetryQueueMaxEntries = 1 }));
        var u0 = Record(tenant, "u0") with { QueuedAtTicks = 100 };
        await db.SortedSetAddAsync(dead, "bad-dead", 50);
        await db.HashSetAsync(deadPayloads, "bad-dead", badDeadBytes);
        await db.SortedSetAddAsync(live, [new("u0", 100), new("corrupt-rank-1", 200)]);
        await db.HashSetAsync(livePayloads, [
            new("u0", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u0)),
            new("corrupt-rank-1", "not-json"),
        ]);

        // Enqueuing a new unit trims corrupt-rank-1 (unwedging live excess) and then refuses on dead queue when trying to move u0.
        (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(Record(tenant, "new-unit") with { QueuedAtTicks = 300 }, token)))
            .Message.ShouldBe(expectedError);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["u0"]);
        (await db.HashGetAsync(livePayloads, "corrupt-rank-1")).HasValue.ShouldBeFalse();
        (await db.HashGetAsync(deadPayloads, "bad-dead")).ToString().ShouldBe(badDeadBytes);

        // 2. All-unprovable dead queue refusal control: cap 1 live with 2 valid entries [u0, u1], neither in dead, dead cap 1 = [bad-dead].
        // Must refuse with exact dead-queue error and leave both live entries and bad-dead intact.
        await db.KeyDeleteAsync([live, livePayloads]);
        var u1 = Record(tenant, "u1") with { QueuedAtTicks = 200 };
        await db.SortedSetAddAsync(live, [new("u0", 100), new("u1", 200)]);
        await db.HashSetAsync(livePayloads, [
            new("u0", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u0)),
            new("u1", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u1)),
        ]);
        (await Should.ThrowAsync<InvalidOperationException>(() => capOne.EnqueueAsync(Record(tenant, "blocked") with { QueuedAtTicks = 300 }, token)))
            .Message.ShouldBe(expectedError);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["u0", "u1"]);
        (await db.HashGetAsync(deadPayloads, "bad-dead")).ToString().ShouldBe(badDeadBytes);

        // Control tenant untouched.
        (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(control))).Single().ToString().ShouldBe("u0");
    }

    [Fact]
    public async Task SameUnitLegacyLiveMembersEnforcedAcrossMultiSlotMultiPageDuplicateAndNonFullQueues()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "legacy-bypass-" + Guid.NewGuid().ToString("N");
        string control = "legacy-bypass-ctl-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string livePayloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);

        // Seed wrong-tenant control with identical unit ID "u1" to prove isolation.
        var ctlLegacy = Record(control, "u1") with { Revision = new(5, 1, 1), QueuedAtTicks = 100 };
        string ctlLegacyJson = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(ctlLegacy);
        await db.SortedSetAddAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(control), ctlLegacyJson, ctlLegacy.QueuedAtTicks);

        // 1. Multi-slot cap-2 full queue: unprovable/wrong-scope/non-initial-pair same-unit legacy member + eligible peer.
        // Must refuse the same-unit conflict WITHOUT evicting eligiblePeer or admitting incoming alongside the conflicting legacy member.
        var capTwo = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 2, DeadRetryQueueMaxEntries = 5 }));
        var peer = Record(tenant, "peer-elig") with { QueuedAtTicks = 200 };
        var incomingU1 = Record(tenant, "u1") with { Revision = new(6, 1, 1), QueuedAtTicks = 300 };
        (string BadJson, string ExpectedError)[] conflictCases =
        [
            (FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, "u1"))[..^1] + ",\"extra\":\"x\"}", "nl-retry-legacy-lineage-reconciliation-required"),
            (FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, "u1") with { CaseId = "other-case" }), "nl-retry-payload-scope"),
            (FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(control, "u1")), "nl-retry-payload-scope"),
            (FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, "u1") with { Revision = new(5, 2, 1), QueuedAtTicks = 100 }), "nl-retry-non-initial-pair-unsupported"),
        ];
        foreach (var (badJson, expectedError) in conflictCases)
        {
            await db.KeyDeleteAsync([live, livePayloads, dead]);
            await db.SortedSetAddAsync(live, [new(badJson, 100), new(peer.MemoryUnitId, peer.QueuedAtTicks)]);
            await db.HashSetAsync(livePayloads, peer.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(peer));

            (await Should.ThrowAsync<InvalidOperationException>(() => capTwo.EnqueueAsync(incomingU1, token)))
                .Message.ShouldBe(expectedError);
            (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe([badJson, peer.MemoryUnitId]);
            (await db.HashGetAsync(livePayloads, "u1")).HasValue.ShouldBeFalse();
            (await db.SortedSetLengthAsync(dead)).ShouldBe(0);
        }

        // 2. Multi-page (> 100 entries) AND duplicate same-unit legacy members (v5 at rank 0 before v10 at rank >= 100):
        await db.KeyDeleteAsync([live, livePayloads, dead]);
        var capLarge = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 120, DeadRetryQueueMaxEntries = 20 }));
        var u1V5 = Record(tenant, "u1") with { Revision = new(5, 1, 1), QueuedAtTicks = 10 };
        var u1V10 = Record(tenant, "u1") with { Revision = new(10, 1, 1), QueuedAtTicks = 2000 };
        string u1V5Json = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u1V5);
        string u1V10Json = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u1V10);
        List<SortedSetEntry> seededLive = [new(u1V5Json, u1V5.QueuedAtTicks), new(u1V10Json, u1V10.QueuedAtTicks)];
        List<HashEntry> seededPayloads = [];
        for (int i = 0; i < 118; i++)
        {
            var p = Record(tenant, $"peer-{i:D3}") with { QueuedAtTicks = 100 + i };
            seededLive.Add(new(p.MemoryUnitId, p.QueuedAtTicks));
            seededPayloads.Add(new(p.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(p)));
        }
        await db.SortedSetAddAsync(live, seededLive.ToArray());
        await db.HashSetAsync(livePayloads, seededPayloads.ToArray());
        (await db.SortedSetLengthAsync(live)).ShouldBe(120);

        // Enqueuing v7 (newer than rank-0 v5, older than rank-119 v10): must NOT evict any page-0 peer and must NOT admit v7 or delete v5/v10.
        await capLarge.EnqueueAsync(Record(tenant, "u1") with { Revision = new(7, 1, 1), QueuedAtTicks = 3000 }, token);
        (await db.SortedSetLengthAsync(dead)).ShouldBe(0);
        (await db.SortedSetLengthAsync(live)).ShouldBe(120);
        (await db.SortedSetScoreAsync(live, u1V5Json)).ShouldBe(10d);
        (await db.SortedSetScoreAsync(live, u1V10Json)).ShouldBe(2000d);
        (await db.HashGetAsync(livePayloads, "u1")).HasValue.ShouldBeFalse();

        // Enqueuing v12 (newer than BOTH v5 and v10): atomically removes BOTH legacy members and admits modern v12 without evicting any peer!
        var u1V12 = Record(tenant, "u1") with { Revision = new(12, 1, 1), QueuedAtTicks = 4000, TruncatedRawJsonPayload = "v12" };
        await capLarge.EnqueueAsync(u1V12, token);
        (await db.SortedSetLengthAsync(dead)).ShouldBe(0);
        (await db.SortedSetLengthAsync(live)).ShouldBe(119);
        (await db.SortedSetScoreAsync(live, u1V5Json)).ShouldBeNull();
        (await db.SortedSetScoreAsync(live, u1V10Json)).ShouldBeNull();
        (await db.HashGetAsync(livePayloads, "u1")).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u1V12));

        // Multi-page conflict at rank >= 100 ahead of 119 page-0 peers: refuses with nl-retry-payload-scope and evicts zero peers.
        await db.KeyDeleteAsync([live, livePayloads, dead]);
        string foreignRank119 = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, "u1") with { CaseId = "foreign-case", QueuedAtTicks = 5000 });
        await db.SortedSetAddAsync(live, [.. seededLive.Skip(2), new(foreignRank119, 5000), new("peer-extra", 50)]);
        await db.HashSetAsync(livePayloads, [.. seededPayloads, new("peer-extra", FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(Record(tenant, "peer-extra") with { QueuedAtTicks = 50 }))]);
        (await Should.ThrowAsync<InvalidOperationException>(() => capLarge.EnqueueAsync(u1V12, token)))
            .Message.ShouldBe("nl-retry-payload-scope");
        (await db.SortedSetLengthAsync(dead)).ShouldBe(0);
        (await db.HashGetAsync(livePayloads, "u1")).HasValue.ShouldBeFalse();

        // 3. Non-full live queue (liveCard < _liveMaxEntries) re-enqueue over existing legacy member:
        var capTen = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 10, DeadRetryQueueMaxEntries = 10 }));

        // 3a. Stale revision and unversioned over existing revisioned legacy member v5 -> suppressed no-op, no split modern + legacy duplicate.
        await db.KeyDeleteAsync([live, livePayloads, dead]);
        await db.SortedSetAddAsync(live, u1V5Json, u1V5.QueuedAtTicks);
        await capTen.EnqueueAsync(Record(tenant, "u1") with { Revision = new(3, 1, 1), QueuedAtTicks = 20 }, token);
        await capTen.EnqueueAsync(Record(tenant, "u1") with { QueuedAtTicks = 25 }, token);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe([u1V5Json]);
        (await db.HashGetAsync(livePayloads, "u1")).HasValue.ShouldBeFalse();

        // 3b. Foreign-case incoming over existing legacy member on non-full queue -> refuses without creating split entry.
        (await Should.ThrowAsync<InvalidOperationException>(() => capTen.EnqueueAsync(Record(tenant, "u1") with { CaseId = "other-case", Revision = new(6, 1, 1), QueuedAtTicks = 30 }, token)))
            .Message.ShouldBe("nl-retry-payload-scope");
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe([u1V5Json]);
        (await db.HashGetAsync(livePayloads, "u1")).HasValue.ShouldBeFalse();

        // 3c. Valid newer revision over existing legacy member on non-full queue -> atomically replaces legacy with modern (no duplicate).
        var u1V6 = Record(tenant, "u1") with { Revision = new(6, 1, 1), QueuedAtTicks = 40, TruncatedRawJsonPayload = "v6" };
        await capTen.EnqueueAsync(u1V6, token);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["u1"]);
        (await db.HashGetAsync(livePayloads, "u1")).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u1V6));

        // 3d. Valid same-case unversioned over existing unversioned legacy member on non-full queue -> atomically replaces legacy with modern.
        await db.KeyDeleteAsync([live, livePayloads]);
        var u1Unv = Record(tenant, "u1") with { QueuedAtTicks = 50 };
        string u1UnvJson = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u1Unv);
        await db.SortedSetAddAsync(live, u1UnvJson, u1Unv.QueuedAtTicks);
        var u1UnvNext = u1Unv with { QueuedAtTicks = 60, TruncatedRawJsonPayload = "unv-next" };
        await capTen.EnqueueAsync(u1UnvNext, token);
        (await db.SortedSetRangeByRankAsync(live)).Select(v => v.ToString()).ShouldBe(["u1"]);
        (await db.HashGetAsync(livePayloads, "u1")).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(u1UnvNext));

        // 4. Wrong-tenant control legacy member remained untouched.
        (await db.SortedSetRangeByRankAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(control))).Single().ToString().ShouldBe(ctlLegacyJson);
    }

    [Theory]
    [InlineData("duplicate-legacy")]
    [InlineData("modern-plus-legacy")]
    public async Task PeerEvictionAndOverflowNeverSplitPeerWithAdditionalLegacyMembers(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "peer-split-guard-" + Guid.NewGuid().ToString("N");
        var db = redis.Connection.GetDatabase();
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string livePayloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);

        var peer1 = Record(tenant, "peer-dup") with { QueuedAtTicks = 100, TruncatedRawJsonPayload = "p1" };
        var peer2 = Record(tenant, "peer-dup") with { QueuedAtTicks = 200, TruncatedRawJsonPayload = "p2" };
        string peer1Json = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(peer1);
        string peer2Json = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(peer2);

        async Task SeedPeerAsync()
        {
            await db.KeyDeleteAsync([live, livePayloads, dead, deadPayloads]);
            if (shape == "duplicate-legacy")
            {
                await db.SortedSetAddAsync(live, [new(peer1Json, 100), new(peer2Json, 200)]);
            }
            else
            {
                await db.SortedSetAddAsync(live, [new(peer1.MemoryUnitId, 100), new(peer2Json, 200)]);
                await db.HashSetAsync(livePayloads, peer1.MemoryUnitId, peer1Json);
            }
        }

        // 1. moveLive at cap 2 with ONLY peer-dup's two members: refuses eviction instead of splitting peer-dup across LiveKey and DeadKey.
        var capTwo = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 2, DeadRetryQueueMaxEntries = 5 }));
        await SeedPeerAsync();
        (await Should.ThrowAsync<InvalidOperationException>(() => capTwo.EnqueueAsync(Record(tenant, "incoming") with { QueuedAtTicks = 300 }, token)))
            .Message.ShouldBe("nl-retry-live-capacity-protected");
        (await db.SortedSetLengthAsync(live)).ShouldBe(2);
        (await db.SortedSetLengthAsync(dead)).ShouldBe(0);

        // 2. moveLive at cap 3 with eligible peer at rank 2: skips peer-dup, evicts eligible peer, leaves peer-dup unsplit in LiveKey.
        var capThree = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance,
            Options.Create(new NaturalLanguageDescriptionOptions { LiveRetryQueueMaxEntries = 3, DeadRetryQueueMaxEntries = 5 }));
        await SeedPeerAsync();
        var elig = Record(tenant, "peer-elig") with { QueuedAtTicks = 250 };
        await db.SortedSetAddAsync(live, elig.MemoryUnitId, elig.QueuedAtTicks);
        await db.HashSetAsync(livePayloads, elig.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(elig));
        var admitted = Record(tenant, "admitted") with { QueuedAtTicks = 400 };
        await capThree.EnqueueAsync(admitted, token);
        (await db.SortedSetRangeByRankAsync(dead)).Select(v => v.ToString()).ShouldBe([elig.MemoryUnitId]);
        (await db.SortedSetLengthAsync(live)).ShouldBe(3);
        (await db.SortedSetScoreAsync(live, peer2Json)).ShouldBe(200d);
        (await db.SortedSetScoreAsync(live, admitted.MemoryUnitId)).ShouldBe(400d);

        // 3. mode=='overflow' (pre-existing excess at cap 2 with 3 entries [peer-dup x2, peer-elig]):
        // refuses to overflow peer-dup, trims peer-elig instead, leaving peer-dup unsplit in LiveKey.
        await SeedPeerAsync();
        await db.SortedSetAddAsync(live, elig.MemoryUnitId, elig.QueuedAtTicks);
        await db.HashSetAsync(livePayloads, elig.MemoryUnitId, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(elig));
        (await Should.ThrowAsync<InvalidOperationException>(() => capTwo.EnqueueAsync(Record(tenant, "blocked-excess") with { QueuedAtTicks = 500 }, token)))
            .Message.ShouldBe("nl-retry-live-capacity-protected");
        (await db.SortedSetRangeByRankAsync(dead)).Select(v => v.ToString()).ShouldBe([elig.MemoryUnitId]);
        (await db.SortedSetLengthAsync(live)).ShouldBe(2);
        (await db.SortedSetScoreAsync(live, peer2Json)).ShouldBe(200d);
    }

    private static HashEntry[] Fields(string unit, string content) => [new("memoryUnitId", unit), new("caseId", "case"), new("embedding", new byte[] { 1, 0, 0, 0 }), new("naturalLanguageDescription", content)];
    /// <summary>Legacy dead rows fence enqueue and pre-upgrade live rows using exact source versions.</summary>
    [Theory]
    [InlineData("verified")]
    [InlineData("foreign")]
    [InlineData("replaced")]
    [InlineData("score")]
    [InlineData("sibling")]
    [InlineData("mixed")]
    public async Task LegacyDeadLettersAreRecheckedBeforeAdmissionAndSelection(string mode)
    {
        string tenant = "dead-json-" + Guid.NewGuid().ToString("N");
        string control = "dead-control-" + Guid.NewGuid().ToString("N");
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        const string unit = "unit";
        var stale = Record(tenant, unit) with { Revision = new(9007199254740992, 1, 1) };
        var current = stale with { Revision = new(9007199254740993, 1, 1), QueuedAtTicks = 150, Attempts = 5 };
        var newer = stale with { Revision = new(9007199254740994, 1, 1), QueuedAtTicks = 151 };
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string member = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(mode switch
        {
            "foreign" => current with { CaseId = "other" },
            "sibling" => current with { Revision = new(9007199254740993, 2, 1) },
            _ => current,
        });
        double score = mode == "score" ? 149 : current.QueuedAtTicks;
        await db.SortedSetAddAsync(dead, member, score);
        var older = current with { Revision = new(1, 1, 1), QueuedAtTicks = 1 };
        string earlier = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(older);
        await db.SortedSetAddAsync(dead, earlier, 1);
        await db.SortedSetAddAsync(dead, Enumerable.Range(1, 110).Select(n => new SortedSetEntry($"peer-{n}", n)).ToArray());
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var other = stale with { TenantId = control };
        await registry.EnqueueAsync(other, token);
        bool unprovable = mode is "foreign" or "score" or "sibling";
        if (unprovable)
        {
            await Should.ThrowAsync<InvalidOperationException>(() => registry.EnqueueAsync(newer, token));
        }
        else
        {
            await registry.EnqueueAsync(stale, token);
            await registry.EnqueueAsync(current with { Attempts = 0 }, token);
        }
        (await db.SortedSetLengthAsync(live)).ShouldBe(0);
        string json = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(stale);
        await db.HashSetAsync(payloads, unit, json);
        await db.SortedSetAddAsync(live, unit, stale.QueuedAtTicks);
        if (mode == "mixed")
        {
            // A newer JSON live alias must not lend its dead-letter proof to an
            // older modern row when promotion finds that the hash is occupied.
            await db.HashSetAsync(payloads, unit, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(stale with { Revision = null }));
            var alias = newer with { QueuedAtTicks = 0 };
            await db.SortedSetAddAsync(live, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(alias), alias.QueuedAtTicks);
            await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
                [new("tenantId", tenant), new("id", unit), new("caseId", stale.CaseId), new("projectionSourceVersion", "9007199254740994"),
                    new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
        }

        var connection = Substitute.For<IConnectionMultiplexer>();
        var intercepted = RetryDatabaseInterception.Create(db,
            (script, _) => mode == "replaced" && script.Contains("nl-retry-observed-prune-v1", StringComparison.Ordinal),
            async () => { await db.SortedSetRemoveAsync(dead, member); });
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var worker = new FailedNaturalLanguageEmbeddingRegistry(connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        (await worker.SelectGuardedBatchAsync(tenant, mode == "mixed" ? 1 : 10, token)).ShouldBeEmpty();
        if (mode == "mixed")
        {
            (await db.HashGetAsync(payloads, unit)).HasValue.ShouldBeFalse();
            (await db.SortedSetLengthAsync(live)).ShouldBe(1);
        }
        else if (mode == "verified")
        {
            (await db.HashGetAsync(payloads, unit)).HasValue.ShouldBeFalse();
            (await db.SortedSetLengthAsync(live)).ShouldBe(0);
            await registry.EnqueueAsync(newer, token);
            (await db.HashGetAsync(payloads, unit)).ToString().ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(newer));
            await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
                [new("tenantId", tenant), new("id", unit), new("caseId", newer.CaseId), new("projectionSourceVersion", "9007199254740994"),
                    new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
            (await worker.SelectGuardedBatchAsync(tenant, 10, token)).ShouldHaveSingleItem().ShouldBe(newer);
        }
        else
        {
            (await db.HashGetAsync(payloads, unit)).ToString().ShouldBe(json);
        }
        (await db.SortedSetScoreAsync(dead, earlier)).ShouldBe(1d);
        (await db.SortedSetScoreAsync(dead, member)).ShouldBe(mode == "replaced" ? null : score);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(control), unit)).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(other));
    }

    /// <summary>Only a newer, fully scoped legacy row can advance past completed and dead revisions.</summary>
    [Theory]
    [InlineData("newer")]
    [InlineData("adjacent")]
    [InlineData("case")]
    [InlineData("unscoped")]
    [InlineData("malformed")]
    [InlineData("replaced")]
    [InlineData("dead-replaced")]
    [InlineData("syntax-changed")]
    [InlineData("score-changed")]
    [InlineData("orphan-identity")]
    [InlineData("stale")]
    public async Task LegacyPromotionRechecksCompletionAndDeadLetters(string mode)
    {
        string tenant = "lineage-" + Guid.NewGuid().ToString("N"), unit = "unit";
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        long first = mode == "adjacent" ? 9007199254740991 : 9;
        var completed = Record(tenant, unit) with { Revision = new(first, 1, 1) };
        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string payloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string marker = FailedNaturalLanguageEmbeddingRegistry.LineageKey(tenant, unit);
        var registry = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        await db.HashSetAsync(syntax, [new("tenantId", tenant), new("id", unit), new("caseId", completed.CaseId),
            new("projectionSourceVersion", first), new("schemaGeneration", "1"), new("embeddingConfigurationEpoch", "1")]);
        await registry.EnqueueAsync(completed, token);
        await registry.CompleteAsync(completed, token);
        string proof = (await db.StringGetAsync(marker)).ToString();
        string scope = proof.Split(':')[0];
        var previous = completed with { Revision = new(first + 1, 1, 1) };
        var current = completed with { Revision = new(first + 2, 1, 1) };
        string candidate = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(current);
        string prior = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(previous);
        string later = $"{scope}:{first + 3}:{FailedNaturalLanguageEmbeddingRegistry.Lineage(current)}";
        await db.HashSetAsync(syntax, "projectionSourceVersion", first + 2);
        await db.SortedSetAddAsync(dead, prior, previous.QueuedAtTicks);
        await db.SortedSetAddAsync(live, candidate, current.QueuedAtTicks);
        if (mode == "case") { await db.StringSetAsync(marker, proof.Replace(scope, new string('a', 64), StringComparison.Ordinal)); }
        if (mode == "unscoped") { await db.StringSetAsync(marker, FailedNaturalLanguageEmbeddingRegistry.Lineage(completed)); }
        if (mode == "malformed") { await db.StringSetAsync(marker, proof[..^1]); }
        if (mode == "stale") { await db.StringSetAsync(marker, later); }
        if (mode == "orphan-identity") { await db.SortedSetAddAsync(live, unit, 100); }
        var peer = Record(tenant, "peer") with { QueuedAtTicks = 10 };
        await registry.EnqueueAsync(peer, token);
        var connection = Substitute.For<IConnectionMultiplexer>();
        var intercepted = RetryDatabaseInterception.Create(db, (_, args) => args.Length > 2 && args[2] == "promote", async () =>
        {
            if (mode == "replaced") { await db.StringSetAsync(marker, later); }
            if (mode == "syntax-changed") { await db.HashSetAsync(syntax, "caseId", "other"); }
            if (mode == "score-changed") { await db.SortedSetAddAsync(live, candidate, current.QueuedAtTicks + 1); }
            if (mode == "dead-replaced")
            {
                await db.SortedSetAddAsync(dead, unit, current.QueuedAtTicks);
                await db.HashSetAsync(FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant), unit, candidate);
            }
        });
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var worker = new FailedNaturalLanguageEmbeddingRegistry(connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var selected = (await worker.SelectGuardedBatchAsync(tenant, 1, token)).ShouldHaveSingleItem();
        if (mode is "newer" or "adjacent")
        {
            selected.ShouldBe(current);
            (await db.HashGetAsync(payloads, unit)).ToString().ShouldBe(candidate);
            (await db.SortedSetScoreAsync(live, candidate)).ShouldBeNull();
            (await db.SortedSetLengthAsync(live)).ShouldBe(2);
            (await db.StringGetAsync(marker)).ToString().ShouldBe(proof);
        }
        else
        {
            selected.ShouldBe(peer);
            (await db.HashGetAsync(payloads, unit)).HasValue.ShouldBeFalse();
            (await db.SortedSetScoreAsync(live, candidate)).HasValue.ShouldBe(mode != "stale");
        }
        (await db.SortedSetScoreAsync(dead, prior)).ShouldBe((double)previous.QueuedAtTicks);
    }

    private static FailedNaturalLanguageEmbeddingRecord Record(string tenant, string unit)
        => new(tenant, unit, "private-raw-" + unit, "TestEvent", null, "case", "test", "test", 1, 1, 0);
}
