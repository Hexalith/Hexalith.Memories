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
        (await db.SortedSetScoreAsync(live, original)).HasValue.ShouldBe(enqueueConcurrently);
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
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit), [new("memoryUnitId", unit), new("content", "canonical")]);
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
        await Task.WhenAll(registry.EnqueueAsync(survivor, token), registry.IncrementAttemptsAsync(victim, 1, token),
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
        await db.HashSetAsync(syntactic, [new("memoryUnitId", unit), new("caseId", "case"), new("content", "canonical")]);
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
    [Fact]
    public async Task ModernFirstCompletionRetiresVerifiedAliasesButDistinctLegacyWorkRemainsBlockedAfterRestart()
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
            db, tenant, unit, key, Fields(unit, "stale"), false, expectedRetryPayload: read.Payload,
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
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, valid.MemoryUnitId), "caseId", valid.CaseId);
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
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, "next"), "caseId", next.CaseId);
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
        await db.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, next.MemoryUnitId), "caseId", next.CaseId);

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

    private static HashEntry[] Fields(string unit, string content) => [new("memoryUnitId", unit), new("caseId", "case"), new("embedding", new byte[] { 1, 0, 0, 0 }), new("naturalLanguageDescription", content)];
    private static FailedNaturalLanguageEmbeddingRecord Record(string tenant, string unit)
        => new(tenant, unit, "private-raw-" + unit, "TestEvent", null, "case", "test", "test", 1, 1, 0);
}
