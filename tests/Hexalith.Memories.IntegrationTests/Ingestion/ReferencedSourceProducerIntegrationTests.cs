namespace Hexalith.Memories.IntegrationTests.Ingestion;

using System.Reflection;
using System.Text.Json;
using System.Security.Claims;
using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Common.Serialization;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Cases;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Identifiers;
using Dapr.Workflow;
using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Endpoints;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Workflows;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using StackExchange.Redis;
using NRedisStack.RedisStackCommands;
using Hexalith.Memories.Server.Infrastructure;

/// <summary>Prior-owner claim checks become independently retained source bytes through actual payload, scheduler and failed-ingestion adapters.</summary>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class ReferencedSourceProducerIntegrationTests(RedisStackFixture redis, DaprStateSidecarFixture state, FalkorDbFixture graph)
    : IClassFixture<DaprStateSidecarFixture>, IClassFixture<FalkorDbFixture>
{
    /// <summary>A reference cannot authorize deletion of an unrelated producer's claim-checked input.</summary>
    [Theory]
    [InlineData("foreign")]
    [InlineData("unconfigured")]
    [InlineData("legacy")]
    [InlineData("provenance")]
    [InlineData("race")]
    [InlineData("same")]
    public async Task GraphReferenceCannotOverrideInFlightProducer(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "a" + Guid.NewGuid().ToString("N")[..19];
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string owner = CaseAndMemoryUnitIdIssuer.Issue();
        string graphCase = mode is "foreign" or "unconfigured" ? CaseAndMemoryUnitIdIssuer.Issue() : owner;
        var db = redis.Connection.GetDatabase();
        var payloads = new DaprWorkflowPayloadStore(state.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, redis.Connection);
        var settings = Options.Create(new IngestionSettings
        {
            OwnershipGeneration = Guid.NewGuid().ToString("N"),
            OwnershipWriterExclusionEvidenceId = "owned-disposable-writers-excluded",
        });
        var store = new SourceInventoryStore(redis.Connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "candidate"), settings);
        var input = new IngestionInput
        {
            TenantId = tenant, CaseId = owner, SourceUri = "file:///candidate", SourceType = SourceType.File,
            IngestedBy = "fixture", ContentType = "text/plain", ContentBytes = [1, 2, 3],
        };
        await store.AdmitAsync(unit, input, token, ownershipGeneration: mode == "unconfigured" ? null : settings.Value.OwnershipGeneration);
        var prepared = await IngestionPayloadClaimCheck.PrepareAsync(payloads, unit, input, token);
        await store.SetSchedulingAsync(tenant, input.SourceUri, unit, "Scheduling", token);
        await store.SetSchedulingAsync(tenant, input.SourceUri, unit, "Scheduled", token);
        await store.RecordCandidateAsync(tenant, input.SourceUri, unit, unit, token);
        var before = (await store.ReadAsync(tenant, input.SourceUri, null, 100, token)).Entries.Single();
        var queries = new GraphQueryBuilder();
        var activeGraph = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        var dependent = new IndexInput
        {
            TenantId = tenant, CaseId = graphCase, MemoryUnitId = CaseAndMemoryUnitIdIssuer.Issue(), Revision = new(7, 2, 1),
            Content = "dependent", ContentHash = "hash", SourceUri = "urn:fixture:dependent", SourceType = SourceType.File,
            IngestedBy = "system:test", IngestedAt = DateTimeOffset.UnixEpoch, EmbeddingVector = [1f, 0f, 0f],
            EmbeddingProvider = "openai", EmbeddingModel = "model", EmbeddingDimensions = 3, CausationId = unit,
        };
        var write = queries.BuildWriteProjection(dependent, "dependent", "{}", DateTimeOffset.UnixEpoch);
        await activeGraph.QueryAsync(write.Query, write.Parameters);
        var commands = Substitute.For<IMemoriesCommandStore>();
        var schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var service = new CaseService(redis.Connection, graph.Connection, queries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<IActorProxyFactory>(), NullLogger<CaseService>.Instance, commands, schedules);
        string scope = UnitOwnershipAuthority.ProducerScopeKey(tenant, unit);
        if (mode == "legacy") { await db.KeyDeleteAsync(scope); }
        if (mode == "provenance") { await db.StringSetAsync(SourcePublicationVisibility.KeyProvenance(tenant, unit), "unknown"); }
        bool admitted = mode is "same" or "race";
        (await service.DeleteMemoryUnitAsync(tenant, graphCase, unit, token)).ShouldBe(admitted);
        commands.ReceivedCalls().Count().ShouldBe(admitted ? 1 : 0);
        schedules.ReceivedCalls().Count().ShouldBe(admitted ? 1 : 0);

        IConnectionMultiplexer connection = redis.Connection;
        if (mode == "race")
        {
            var intercepted = RetryDatabaseInterception.Create(db, (_, args) => args.Length >= 18 && args[16] == "fence",
                () => db.StringSetAsync(scope, UnitOwnershipAuthority.ProducerScope(tenant, unit, "foreign", string.Empty)));
            connection = Substitute.For<IConnectionMultiplexer>();
            connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        }
        var deletion = new DeleteMemoryUnitProjectionActivity(connection, graph.Connection, queries, store,
            payloadStore: payloads, workflowClient: Substitute.For<IDaprWorkflowClient>());
        Task DeleteAsync() => deletion.RunAsync(null!, new(tenant, graphCase, unit, []));
        if (mode == "same")
        {
            await DeleteAsync();
            await DeleteAsync();
            (await db.StringGetAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ToString().ShouldBe("case:" + owner);
            (await Should.ThrowAsync<WorkflowPayloadException>(() => payloads.ReadAsync(prepared.PayloadReference!, tenant, unit,
                WorkflowPayloadKind.SourceBytes, token))).ErrorCode.ShouldBe("PAYLOAD_NOT_FOUND");
            return;
        }

        if (mode == "race") { await Should.ThrowAsync<RedisServerException>(DeleteAsync); }
        else { await Should.ThrowAsync<InvalidOperationException>(DeleteAsync); }
        (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
        (await activeGraph.QueryAsync("MATCH (m:MemoryUnitProjection {id:$id})-[:CAUSED_BY]->(n) RETURN n.id",
            new Dictionary<string, object> { ["id"] = unit })).Count.ShouldBe(1);
        (await store.ReadAsync(tenant, input.SourceUri, null, 100, token)).Entries.Single().ShouldBe(before);
        (await payloads.ReadAsync(prepared.PayloadReference!, tenant, unit, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        await SourcePublicationVisibility.WriteRevisionAsync(db, tenant, owner, unit, new(1, 1, 1),
            Hexalith.Memories.EventStore.Keys.KeyFamily.Syntactic,
            [(syntax, [new HashEntry("id", unit), new HashEntry("tenantId", tenant), new HashEntry("caseId", owner)])], true);
        (await db.HashGetAsync(syntax, "caseId")).ToString().ShouldBe(owner);
    }

    [Fact]
    public async Task QuotaRefusedRevisionedRetriesPreserveThePredecessorUntilOneHealthyDispatch()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = "retry-capacity-" + Guid.NewGuid().ToString("N");
        const string unit = "failed";
        var input = new IngestionInput
        {
            TenantId = tenant, CaseId = "case", SourceUri = "https://synthetic.invalid/quota", SourceType = SourceType.Url,
            ContentType = "text/plain", IngestedBy = "fixture", Revision = new(7, 1, 1),
        };
        var store = new SourceInventoryStore(redis.Connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "QuotaRetry"));
        await store.AdmitAsync(unit, input, token);
        await store.SetSchedulingAsync(tenant, input.SourceUri, unit, "Scheduling", token);
        await store.SetSchedulingAsync(tenant, input.SourceUri, unit, "Scheduled", token);
        await store.RecordCandidateAsync(tenant, input.SourceUri, unit, unit, token);
        var original = await store.ReadAsync(tenant, input.SourceUri, null, 100, token);
        var client = Substitute.For<IDaprWorkflowClient>();
        client.GetWorkflowStateAsync(unit, true, Arg.Any<CancellationToken>()).Returns(WorkflowStateFor(unit, input with { SourceInventoryTracked = true }));
        client.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), Arg.Any<string>(), Arg.Any<IngestionInput>(), null, Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<string>(1));
        var owner = Substitute.For<ITenantWorkQuotaActor>();
        var proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<ITenantWorkQuotaActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>()).Returns(owner);
        var payloads = Substitute.For<IWorkflowPayloadStore>();
        var scheduler = new DaprIngestionWorkflowScheduler(client, payloads,
            new IngestionWorkflowConfigurationCapture(Options.Create(new IngestionSettings()), Options.Create(new NaturalLanguageDescriptionOptions())),
            new WorkflowTraceContextCapture(), Substitute.For<IIngestionWorkflowInFlightRegistry>(), TimeProvider.System,
            NullLogger<DaprIngestionWorkflowScheduler>.Instance, store, admission: new WorkAdmission(proxies));
        var failed = new FailedUnitsRegistry(redis.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        await failed.RestoreAsync(new(tenant, input.CaseId, unit, input.SourceUri, input.SourceType, input.IngestedBy,
            input.ContentType, "extracting", "synthetic", "synthetic", 1, null, DateTimeOffset.UtcNow), token);
        var coordinator = new ReIngestionCoordinator(failed, payloads, scheduler, NullLogger<ReIngestionCoordinator>.Instance);
        for (int attempt = 0; attempt < 8; attempt++)
        {
            await Should.ThrowAsync<WorkAdmissionRefusedException>(() => coordinator.TryScheduleAsync(tenant, input.CaseId, unit, token));
        }

        var unchanged = await store.ReadAsync(tenant, input.SourceUri, null, 100, token);
        unchanged.Version.ShouldBe(original.Version);
        unchanged.Entries.Single().ShouldBe(original.Entries.Single());
        (await failed.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        await client.DidNotReceiveWithAnyArgs().ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
        owner.PrepareProducerClaimAsync(Arg.Any<string>()).Returns("claim");
        owner.ReserveProducerAsync(Arg.Any<string>(), "claim").Returns(call =>
            new WorkReservation(call.ArgAt<string>(0), "fence", WorkKind.Ingestion, call.ArgAt<string>(0), DateTimeOffset.UtcNow) { PendingClaim = "claim" });
        var result = await coordinator.TryScheduleAsync(tenant, input.CaseId, unit, token);
        result.Outcome.ShouldBe(ReIngestionAttemptOutcome.Scheduled);
        await owner.Received(1).ConfirmIngestionDispatchAsync(result.WorkflowInstanceId!, "fence");
        await client.Received(1).ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), result.WorkflowInstanceId!,
            Arg.Is<IngestionInput>(retry => retry.Revision == input.Revision), null, Arg.Any<CancellationToken>());
        var entries = (await store.ReadAsync(tenant, input.SourceUri, null, 100, token)).Entries;
        entries.Count.ShouldBe(2);
        entries[0].ShouldBe(original.Entries.Single());
        (await failed.GetAsync(tenant, unit, token)).ShouldBeNull();
    }

    /// <summary>A never-scheduled retry can settle after its original producer's exact output has been erased.</summary>
    /// <param name="duplicateWinner">Whether the producer also retained a different canonical unit.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnscheduledFailedRetrySettlesOnlyAfterItsIssuedPredecessorIsErased(bool duplicateWinner)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = "unscheduled-retry-" + Guid.NewGuid().ToString("N");
        string controlTenant = tenant + "-control";
        var settings = Options.Create(new IngestionSettings
        {
            OwnershipGeneration = Guid.NewGuid().ToString("N"),
            OwnershipWriterExclusionEvidenceId = "owned-disposable-writers-excluded",
        });
        string unit = UnitOwnershipAuthority.Qualify("original", settings.Value.OwnershipGeneration);
        const string winner = "canonical-winner";
        var input = new IngestionInput
        {
            TenantId = tenant,
            CaseId = "case",
            SourceUri = "https://synthetic.invalid/retry",
            SourceType = SourceType.Url,
            ContentType = "text/plain",
            IngestedBy = "owned-fixture",
        };
        var codec = new QueryCursorCodec(new EphemeralDataProtectionProvider(), "UnscheduledRetryTests");
        var store = new SourceInventoryStore(redis.Connection, codec, settings);
        await store.AdmitAsync(unit, input, token);
        await store.SetSchedulingAsync(tenant, input.SourceUri, unit, "Scheduling", token);
        await store.SetSchedulingAsync(tenant, input.SourceUri, unit, "Scheduled", token);
        await store.RecordCandidateAsync(tenant, input.SourceUri, unit, unit, token);
        if (duplicateWinner)
        {
            await store.CompleteAsync(tenant, input.SourceUri, unit, input.CaseId, winner, token);
        }

        IDatabase db = redis.Connection.GetDatabase();
        string output = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, unit, 7);
        string controlOutput = IndexSchemaDefinitions.BuildSemanticChunkKey(controlTenant, unit, 7);
        string winnerOutput = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, winner, 7);
        await SourcePublicationVisibility.WriteAsync(db, tenant, unit, output,
            [new("tenantId", tenant), new("memoryUnitId", unit), new("caseId", input.CaseId), new("content", "original")], true, input.CaseId, input.SourceUri);
        await db.HashSetAsync(controlOutput, [new("tenantId", controlTenant), new("memoryUnitId", unit), new("content", "control")]);
        HashEntry[] originalBytes = await db.HashGetAllAsync(output);
        HashEntry[] controlBytes = await db.HashGetAllAsync(controlOutput);
        var graphs = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var targetGraph = graphs.SelectGraph(tenant);
        var controlGraph = graphs.SelectGraph(controlTenant);
        var parameters = new Dictionary<string, object> { ["id"] = unit };
        const string create = "CREATE (:MemoryUnit {id:$id,caseId:'case'})";
        const string lookup = "MATCH (m:MemoryUnit {id:$id}) RETURN m.id";
        await targetGraph.QueryAsync(create, parameters);
        await controlGraph.QueryAsync(create, parameters);
        var winnerParameters = new Dictionary<string, object> { ["id"] = winner };
        if (duplicateWinner)
        {
            await db.HashSetAsync(winnerOutput, [new("tenantId", tenant), new("memoryUnitId", winner), new("content", "winner")]);
            await targetGraph.QueryAsync(create, winnerParameters);
        }

        SourceInventoryEntry original = (await store.ReadAsync(tenant, input.SourceUri, null, 100, token)).Entries.ShouldHaveSingleItem();
        var client = Substitute.For<IDaprWorkflowClient>();
        client.GetWorkflowStateAsync(unit, true, Arg.Any<CancellationToken>())
            .Returns(WorkflowStateFor(unit, input with { SourceInventoryTracked = true }));
        var inFlight = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        inFlight.TrackAsync(Arg.Any<IngestionWorkflowInFlightEntry>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("synthetic track failure")));
        var payloads = Substitute.For<IWorkflowPayloadStore>();
        var scheduler = new DaprIngestionWorkflowScheduler(client, payloads,
            new IngestionWorkflowConfigurationCapture(settings, Options.Create(new NaturalLanguageDescriptionOptions())),
            new WorkflowTraceContextCapture(), inFlight, TimeProvider.System, NullLogger<DaprIngestionWorkflowScheduler>.Instance, store);
        var failed = new FailedUnitsRegistry(redis.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        await failed.RestoreAsync(new(tenant, input.CaseId, unit, input.SourceUri, input.SourceType, input.IngestedBy,
            input.ContentType, "extracting", "synthetic", "synthetic", 1, null, DateTimeOffset.UtcNow), token);
        var coordinator = new ReIngestionCoordinator(failed, payloads, scheduler, NullLogger<ReIngestionCoordinator>.Instance);
        (await Should.ThrowAsync<IOException>(() => coordinator.TryScheduleAsync(tenant, input.CaseId, unit, token))).Message
            .ShouldBe("synthetic track failure");
        await client.DidNotReceiveWithAnyArgs().ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
        (await failed.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        await store.FenceAsync(tenant, input.SourceUri, true, token);

        using IConnectionMultiplexer restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        var reopened = new SourceInventoryStore(restarted, codec, settings);
        var reconciler = new SourceInventoryFailureReconciler(restarted, graph.Connection, new GraphQueryBuilder(), payloads, reopened, client);
        SourceInventoryEntry retry = (await reopened.ReadAsync(tenant, input.SourceUri, null, 100, token)).Entries
            .Single(entry => entry.FailedRetryMemoryUnitId == unit);
        retry.SchedulingState.ShouldBe("Unscheduled");
        await Should.ThrowAsync<InvalidOperationException>(() => reconciler.ReconcileAsync(tenant, input.SourceUri, retry, token));
        (await db.HashGetAllAsync(output)).ShouldBe(originalBytes);
        (await targetGraph.QueryAsync(lookup, parameters)).Count.ShouldBe(1);
        (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();

        await reconciler.ReconcileAsync(tenant, input.SourceUri, original, token);
        await Should.ThrowAsync<InvalidOperationException>(() => reconciler.ReconcileAsync(tenant, input.SourceUri, retry with { CaseId = "other-case" }, token));
        string tombstone = SourcePublicationVisibility.Tombstone(tenant, unit);
        (await db.StringGetAsync(tombstone)).ToString().ShouldBe("case:" + input.CaseId);
        await AssertStaleErasureProofRejectedAsync(db, codec, settings, tenant, input.SourceUri, retry, tombstone, token);
        await db.StringSetAsync(tombstone, "case:unrelated");
        await Should.ThrowAsync<InvalidOperationException>(() => reopened.RecordUnscheduledRetryDeletionAsync(tenant, input.SourceUri, retry, token));
        await db.StringSetAsync(tombstone, duplicateWinner ? "1" : "case:" + input.CaseId);
        await reconciler.ReconcileAsync(tenant, input.SourceUri, retry, token);
        await reconciler.ReconcileAsync(tenant, input.SourceUri, retry, token);

        SourceInventoryPage after = await reopened.ReadAsync(tenant, input.SourceUri, null, 100, token);
        after.AdmissionClosed.ShouldBeTrue();
        after.Entries.Count.ShouldBe(2);
        after.Entries.ShouldContain(retry with { State = "Deleted", TerminalVerified = true, MemoryUnitId = unit });
        if (duplicateWinner)
        {
            after.Entries.ShouldContain(original with { CandidateArtifactsDeleted = true, TerminalVerified = true });
            (await db.HashGetAsync(winnerOutput, "content")).ToString().ShouldBe("winner");
            (await targetGraph.QueryAsync(lookup, winnerParameters)).Count.ShouldBe(1);
        }
        else
        {
            after.Entries.ShouldContain(original with { State = "Deleted", TerminalVerified = true, MemoryUnitId = unit });
        }

        (await failed.GetAsync(tenant, unit, token)).ShouldBeNull();
        (await db.KeyExistsAsync(output)).ShouldBeFalse();
        (await db.KeyExistsAsync(tombstone)).ShouldBeTrue();
        (await targetGraph.QueryAsync(lookup, parameters)).ShouldBeEmpty();
        (await db.HashGetAllAsync(controlOutput)).ShouldBe(controlBytes);
        (await controlGraph.QueryAsync(lookup, parameters)).Count.ShouldBe(1);
    }

    private static async Task AssertStaleErasureProofRejectedAsync(IDatabase db, IQueryCursorCodec codec, IOptions<IngestionSettings> settings,
        string tenant, string source, SourceInventoryEntry retry, string tombstone, CancellationToken token)
    {
        var connection = Substitute.For<IConnectionMultiplexer>();
        var database = Substitute.For<IDatabase>();
        connection.GetDatabase().Returns(database);
        database.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(call => db.StringGetAsync(call.ArgAt<RedisKey>(0), call.ArgAt<CommandFlags>(1)));
        database.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns(call => db.StringGetAsync(call.ArgAt<RedisKey[]>(0), call.ArgAt<CommandFlags>(1)));
        database.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(async call =>
            {
                // Invalidate the evidence after the client read, just before the actual Redis CAS.
                (await db.KeyDeleteAsync(tombstone)).ShouldBeTrue();
                return await db.ScriptEvaluateAsync(call.ArgAt<string>(0), call.ArgAt<RedisKey[]>(1), call.ArgAt<RedisValue[]>(2), call.ArgAt<CommandFlags>(3));
            });
        string inventoryKey = SourceInventoryStore.BuildKey(tenant, source);
        RedisValue original = await db.StringGetAsync(inventoryKey);
        var store = new SourceInventoryStore(connection, codec, settings);
        (await Should.ThrowAsync<InvalidOperationException>(() => store.RecordUnscheduledRetryDeletionAsync(tenant, source, retry, token))).Message
            .ShouldBe("source-inventory-unscheduled-output-reconciliation-required");
        (await db.KeyExistsAsync(tombstone)).ShouldBeFalse();
        (await db.StringGetAsync(inventoryKey)).ShouldBe(original);
    }

    /// <summary>A historical event alias proves one exact source, never all bytes under the alias.</summary>
    [Fact]
    public async Task HistoricalEventReconciliationRejectsForeignAndIncompleteAliasProof()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "a" + Guid.NewGuid().ToString("N")[..19];
        const string source = "urn:fixture:event", caseId = "case";
        string unit = CaseAndMemoryUnitIdIssuer.Issue(), alias = DedupKeyBuilder.BuildKey(tenant, caseId, source);
        var db = redis.Connection.GetDatabase();
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        var inventory = new SourceInventoryStore(redis.Connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "EventAlias"));
        var payloads = new DaprWorkflowPayloadStore(state.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, redis.Connection);
        var original = await payloads.SaveAsync(tenant, alias, WorkflowPayloadKind.SourceBytes, new byte[] { 1, 2 }, "source", token);
        var peer = await payloads.SaveAsync(tenant, alias, WorkflowPayloadKind.SourceBytes, new byte[] { 3, 4 }, "peer", token);
        await inventory.AdmitAsync(alias, new IngestionInput
        {
            TenantId = tenant, CaseId = caseId, SourceType = SourceType.Event, SourceUri = source,
            PayloadReference = original, ContentType = "text/plain", IngestedBy = "fixture",
        }, token);
        await inventory.SetSchedulingAsync(tenant, source, alias, "Scheduling", token);
        await inventory.RecordCandidateAsync(tenant, source, alias, unit, token);
        var entry = (await inventory.ReadAsync(tenant, source, null, 100, token)).Entries.ShouldHaveSingleItem();
        var reconciler = new SourceInventoryFailureReconciler(redis.Connection, graph.Connection, new GraphQueryBuilder(),
            payloads, inventory, Substitute.For<IDaprWorkflowClient>());
        foreach (var invalid in new[] { entry with { CandidateMemoryUnitId = null },
            entry with { WorkflowInstanceId = DedupKeyBuilder.BuildKey(tenant, caseId, "another") } })
        {
            (await Should.ThrowAsync<InvalidOperationException>(() => reconciler.ReconcileAsync(tenant, source, invalid, token)))
                .Message.ShouldBe("source-inventory-failed-payload-scope");
            (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
            (await payloads.ReadAsync(original, tenant, alias, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2]);
        }

        await reconciler.ReconcileAsync(tenant, source, entry, token);
        (await Should.ThrowAsync<WorkflowPayloadException>(() => payloads.ReadAsync(original, tenant, alias,
            WorkflowPayloadKind.SourceBytes, token))).ErrorCode.ShouldBe("PAYLOAD_NOT_FOUND");
        (await payloads.ReadAsync(peer, tenant, alias, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([3, 4]);
        (await db.SetLengthAsync(WorkflowPayloadLedger.Key(tenant, alias))).ShouldBe(1);
    }

    [Theory]
    [InlineData(false, "foreign")]
    [InlineData(true, "foreign")]
    [InlineData(true, "unknown")]
    [InlineData(true, "candidate")]
    public async Task FailedReingestionCopiesPriorSourceAndRequiresOwnershipToReconcileAcrossRestart(bool failBeforeScheduling, string storedOwner)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = "reference-copy-" + Guid.NewGuid().ToString("N");
        if (!failBeforeScheduling) await OwnedSemanticInventory.ReconcileAsync(redis.Connection.GetDatabase(), tenant, "retry-unit");
        const string source = "urn:synthetic:referenced";
        string sourceOwner = DedupKeyBuilder.BuildKey(tenant, "case", source);
        string foreignKey = IndexSchemaDefinitions.BuildSemanticKey(tenant, "nl:retry-unit");
        byte[]? foreignBefore = null;
        if (failBeforeScheduling)
        {
            foreignKey.ShouldBe(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, "retry-unit"));
            await redis.Connection.GetDatabase().HashSetAsync(foreignKey,
                [new("tenantId", tenant), new("memoryUnitId", storedOwner == "foreign" ? "nl:retry-unit" : storedOwner == "unknown" ? "" : "retry-unit"), new("content", "foreign-private-content")]);
            foreignBefore = (byte[])(await redis.Connection.GetDatabase().ExecuteAsync("DUMP", foreignKey))!;
        }
        redis.Connection.GetDatabase().FT().Create(IndexSchemaDefinitions.GetSemanticIndexName(tenant),
            IndexSchemaDefinitions.CreateSemanticParams(tenant), IndexSchemaDefinitions.CreateSemanticSchema(3));
        // Production provisioning waits for the tenant's newly created index before deletion can certify completeness.
        using (var ready = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            ready.CancelAfter(TimeSpan.FromSeconds(10));
            while (true)
            {
                RedisResult[] info = (RedisResult[])(await redis.Connection.GetDatabase().ExecuteAsync("FT.INFO", IndexSchemaDefinitions.GetSemanticIndexName(tenant)))!;
                int indexing = Array.FindIndex(info, value => value.ToString() == "indexing");
                if (indexing >= 0 && info[indexing + 1].ToString() == "0")
                {
                    break;
                }
                await Task.Delay(25, ready.Token);
            }
        }
        var payloads = new DaprWorkflowPayloadStore(state.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, redis.Connection);
        WorkflowPayloadReference original = await payloads.SaveAsync(tenant, sourceOwner, WorkflowPayloadKind.SourceBytes, new byte[] { 1, 2, 3 }, cancellationToken: token);
        // The historical workflow ID can hold unrelated data. Only the exact
        // source proven by the failed retry is owned by this deletion.
        WorkflowPayloadReference peer = await payloads.SaveAsync(tenant, sourceOwner, WorkflowPayloadKind.SourceBytes,
            new byte[] { 4, 5 }, idSuffix: "peer", cancellationToken: token);
        var codec = new QueryCursorCodec(new EphemeralDataProtectionProvider(), "ReferenceCopyTests");
        var inventory = new SourceInventoryStore(redis.Connection, codec);
        var registry = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        if (failBeforeScheduling) { registry.TrackAsync(Arg.Any<IngestionWorkflowInFlightEntry>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("tracking failed"))); }
        var client = Substitute.For<IDaprWorkflowClient>();
        IngestionInput? scheduled = null;
        string? retryWorkflow = null;
        var priorInput = new IngestionInput { TenantId = tenant, CaseId = "case", SourceUri = source, SourceType = SourceType.Event,
            ContentType = "text/plain", IngestedBy = "test", PayloadReference = original };
        client.GetWorkflowStateAsync(sourceOwner, true, Arg.Any<CancellationToken>()).Returns(WorkflowStateFor(sourceOwner, priorInput));
        client.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), Arg.Any<string>(), Arg.Any<IngestionInput>(), null, Arg.Any<CancellationToken>())
            .Returns(call => { scheduled = call.Arg<IngestionInput>(); retryWorkflow = call.ArgAt<string>(1); return retryWorkflow; });
        var scheduler = new DaprIngestionWorkflowScheduler(client, payloads,
            new IngestionWorkflowConfigurationCapture(Options.Create(new IngestionSettings()), Options.Create(new NaturalLanguageDescriptionOptions())),
            new WorkflowTraceContextCapture(), registry, TimeProvider.System, NullLogger<DaprIngestionWorkflowScheduler>.Instance, inventory);
        var failed = new FailedUnitsRegistry(redis.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        await new PersistFailedUnitActivity(redis.Connection, NullLogger<PersistFailedUnitActivity>.Instance).RunAsync(null!,
            new(tenant, "case", "retry-unit", "urn:synthetic:referenced", SourceType.Event, "test", "text/plain", "extracting", "failure", "synthetic", 1,
                DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, original));
        var coordinator = new ReIngestionCoordinator(failed, payloads, scheduler, NullLogger<ReIngestionCoordinator>.Instance);
        if (failBeforeScheduling) { await Should.ThrowAsync<InvalidOperationException>(() => coordinator.TryScheduleAsync(tenant, "case", "retry-unit", token)); }
        else
        {
            var result = await coordinator.TryScheduleAsync(tenant, "case", "retry-unit", token);
            result.MemoryUnitId.ShouldBe("retry-unit");
            result.WorkflowInstanceId.ShouldNotBe("retry-unit");
            result.WorkflowInstanceId.ShouldBe(retryWorkflow);
        }
        SourceInventoryEntry admitted = (await inventory.ReadAsync(tenant, "urn:synthetic:referenced", null, 100, token)).Entries.ShouldHaveSingleItem();
        admitted.SourcePayloadReference.ShouldNotBeNull().MemoryUnitId.ShouldBe("retry-unit");
        admitted.SourcePayloadReference.ShouldNotBe(original);
        (await payloads.ReadAsync(admitted.SourcePayloadReference!, tenant, "retry-unit", WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
        (await payloads.ReadAsync(original, tenant, sourceOwner, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
        if (!failBeforeScheduling)
        {
            scheduled.ShouldNotBeNull().ContentBytes.ShouldBeNull();
            scheduled.PayloadReference.ShouldBe(admitted.SourcePayloadReference);
            await new PersistFailedUnitActivity(redis.Connection, NullLogger<PersistFailedUnitActivity>.Instance).RunAsync(null!,
                new(tenant, "case", "retry-unit", "urn:synthetic:referenced", SourceType.Event, "test", "text/plain", "extracting", "failure", "synthetic", 1,
                    DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, scheduled.PayloadReference));
        }
        using IConnectionMultiplexer restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        var recreated = new SourceInventoryStore(restarted, codec);
        var recreatedPayloads = new DaprWorkflowPayloadStore(state.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, restarted);
        await recreated.FenceAsync(tenant, "urn:synthetic:referenced", true, token);
        var workflows = Substitute.For<IIngestionWorkflowStateReader>();
        if (scheduled is not null)
        {
            workflows.GetWorkflowStateAsync(retryWorkflow!, true, Arg.Any<CancellationToken>()).Returns(WorkflowStateFor(retryWorkflow!, scheduled));
        }
        WebApplicationBuilder builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(recreated); builder.Services.AddSingleton(workflows);
        builder.Services.AddSingleton(new SourceInventoryFailureReconciler(restarted, graph.Connection, new GraphQueryBuilder(), recreatedPayloads, recreated, workflowClient: NSubstitute.Substitute.For<Dapr.Workflow.IDaprWorkflowClient>()));
        await using WebApplication app = builder.Build();
        app.Use((context, next) => { context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ServerTenantClaimsTransformation.TenantClaimType, tenant)], "owned-test")); return next(context); });
        app.MapSourceInventoryEndpoints(); await app.StartAsync(token);
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using HttpResponseMessage response = await http.GetAsync("/api/v1/tenants/" + tenant + "/source-inventory?sourceUri=urn:synthetic:referenced", token);
        if (failBeforeScheduling)
        {
            // A historical retry cannot acquire new coverage authority. A proven foreign
            // legacy alias does not establish that the retry unit has no other artifacts.
            response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Conflict);
            (await recreated.ReadAsync(tenant, source, null, 100, token)).Entries.ShouldHaveSingleItem().TerminalVerified.ShouldBeFalse();
            ((byte[])(await restarted.GetDatabase().ExecuteAsync("DUMP", foreignKey))!).ShouldBe(foreignBefore);
            (await recreatedPayloads.ReadAsync(admitted.SourcePayloadReference!, tenant, "retry-unit", WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
            (await recreatedPayloads.ReadAsync(original, tenant, sourceOwner, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
            (await restarted.GetDatabase().KeyExistsAsync(PersistFailedUnitActivity.BuildHashKey(tenant, "retry-unit"))).ShouldBeTrue();
            (await restarted.GetDatabase().KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, "retry-unit"))).ShouldBeFalse();
            return;
        }
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync(token));
        SourceInventoryEntry terminal = (await recreated.ReadAsync(tenant, "urn:synthetic:referenced", null, 100, token)).Entries.ShouldHaveSingleItem();
        terminal.State.ShouldBe("Deleted"); terminal.TerminalVerified.ShouldBeTrue();
        (await Should.ThrowAsync<WorkflowPayloadException>(() => recreatedPayloads.ReadAsync(admitted.SourcePayloadReference!, tenant, "retry-unit", WorkflowPayloadKind.SourceBytes, token))).ErrorCode.ShouldBe("PAYLOAD_NOT_FOUND");
        (await Should.ThrowAsync<WorkflowPayloadException>(() => recreatedPayloads.ReadAsync(original, tenant, sourceOwner,
            WorkflowPayloadKind.SourceBytes, token))).ErrorCode.ShouldBe("PAYLOAD_NOT_FOUND");
        (await recreatedPayloads.ReadAsync(peer, tenant, sourceOwner, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([4, 5]);
        (await restarted.GetDatabase().SetLengthAsync(WorkflowPayloadLedger.Key(tenant, sourceOwner))).ShouldBe(1);
        (await restarted.GetDatabase().KeyExistsAsync(PersistFailedUnitActivity.BuildHashKey(tenant, "retry-unit"))).ShouldBeFalse();
    }
    [Theory]
    [InlineData("tracked")]
    [InlineData("running")]
    [InlineData("missing")]
    [InlineData("wrong-source")]
    [InlineData("wrong-name")]
    public async Task MissingInventoryNeverSubstitutesForExactLegacyFailedWorkflowProof(string fault)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string tenant = "legacy-refusal-" + Guid.NewGuid().ToString("N");
        var input = new IngestionInput { TenantId = tenant, CaseId = "case", SourceUri = "https://synthetic.invalid/source",
            SourceType = SourceType.Url, ContentType = "text/plain", IngestedBy = "test" };
        var record = new FailedUnitRecord(tenant, "case", "legacy-unit", input.SourceUri, SourceType.Url, "test", "text/plain",
            "fetching", "failed", "synthetic", 1, null, DateTimeOffset.UtcNow);
        var failed = new FailedUnitsRegistry(redis.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        await failed.RestoreAsync(record, token);
        var inventory = new SourceInventoryStore(redis.Connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "LegacyRefusal"));
        var client = Substitute.For<IDaprWorkflowClient>();
        if (fault != "missing")
        {
            var stored = input with { SourceInventoryTracked = fault == "tracked", SourceUri = fault == "wrong-source" ? "https://foreign.invalid" : input.SourceUri };
            client.GetWorkflowStateAsync("legacy-unit", true, Arg.Any<CancellationToken>())
                .Returns(WorkflowStateFor("legacy-unit", stored, fault == "running" ? WorkflowRuntimeStatus.Running : WorkflowRuntimeStatus.Failed,
                    fault == "wrong-name" ? "OtherWorkflow" : nameof(IngestionWorkflow)));
        }
        var payloads = new DaprWorkflowPayloadStore(state.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, redis.Connection);
        var scheduler = new DaprIngestionWorkflowScheduler(client, payloads,
            new IngestionWorkflowConfigurationCapture(Options.Create(new IngestionSettings()), Options.Create(new NaturalLanguageDescriptionOptions())),
            new WorkflowTraceContextCapture(), Substitute.For<IIngestionWorkflowInFlightRegistry>(), TimeProvider.System,
            NullLogger<DaprIngestionWorkflowScheduler>.Instance, inventory);
        var coordinator = new ReIngestionCoordinator(failed, payloads, scheduler, NullLogger<ReIngestionCoordinator>.Instance);
        (await coordinator.TryScheduleAsync(tenant, "case", "legacy-unit", token)).Outcome.ShouldBe(ReIngestionAttemptOutcome.Conflict);
        await client.DidNotReceiveWithAnyArgs().ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
        (await failed.GetAsync(tenant, "legacy-unit", token)).ShouldNotBeNull();
        var observed = await inventory.ReadAsync(tenant, input.SourceUri, null, 100, token);
        observed.Entries.ShouldBeEmpty();
        observed.CoverageComplete.ShouldBeFalse();
    }

    [Theory]
    [InlineData("valid")]
    [InlineData("wrong-source")]
    [InlineData("wrong-tenant")]
    [InlineData("wrong-case")]
    [InlineData("wrong-owner")]
    [InlineData("wrong-bytes")]
    [InlineData("tracked")]
    [InlineData("running")]
    [InlineData("wrong-handle")]
    [InlineData("no-retained-source")]
    public async Task RetainedHistoricalEventReferenceRequiresActualProducerInputAndExactFailedDedup(string fault)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "legacy-event-" + Guid.NewGuid().ToString("N");
        using JsonDocument envelope = JsonDocument.Parse("{\"id\":\"event-source\",\"source\":\"/owned\",\"type\":\"Claims.Submitted\",\"data\":{\"value\":1}}");
        var route = new Hexalith.Memories.EventStore.TenantEventRoute(tenant, "case", "Claims");
        var router = Substitute.For<Hexalith.Memories.EventStore.ITenantEventRouter>();
        router.ResolveAsync(Arg.Any<string>(), Arg.Any<Hexalith.Memories.EventStore.CloudEventEnvelope>(), Arg.Any<CancellationToken>())
            .Returns(Hexalith.Memories.EventStore.TenantEventRouteResolution.Accepted(route));
        IngestionInput? producerInput = null;
        string? producerWorkflow = null;
        var direct = Substitute.For<Hexalith.Memories.EventStore.IEventIngestionWorkflowScheduler>();
        direct.ScheduleAsync(Arg.Any<string>(), Arg.Any<IngestionInput>(), Arg.Any<CancellationToken>())
            .Returns(c => { producerWorkflow = c.ArgAt<string>(0); producerInput = c.Arg<IngestionInput>(); return producerWorkflow; });
        var options = Substitute.For<IOptionsMonitor<Hexalith.Memories.EventStore.TenantEventRoutingOptions>>();
        options.CurrentValue.Returns(new Hexalith.Memories.EventStore.TenantEventRoutingOptions { PreflightDedupEnabled = false });
        var admission = Substitute.For<Hexalith.Memories.EventStore.IPubSubDeliveryAdmission>();
        admission.AdmitAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new Hexalith.Memories.EventStore.PubSubDeliveryAdmissionResult(tenant, false, null));
        var producer = new Hexalith.Memories.EventStore.EventIngestionService(router, direct,
            Substitute.For<Hexalith.Memories.EventStore.IPreflightDedupStore>(), Substitute.For<Hexalith.Memories.EventStore.ISearchIndexMaintenance>(),
            Substitute.For<Hexalith.Memories.EventStore.IEventIngestionTelemetry>(), options,
            NullLogger<Hexalith.Memories.EventStore.EventIngestionService>.Instance, admission);
        (await producer.ProcessAsync(envelope.RootElement, token)).Outcome.ShouldBe(Hexalith.Memories.EventStore.EventIngestionOutcome.Accepted);
        producerInput.ShouldNotBeNull().SourceInventoryTracked.ShouldBeFalse();
        producerWorkflow.ShouldBe(DedupKeyBuilder.BuildKey(tenant, "case", producerInput.SourceUri));
        var payloads = new DaprWorkflowPayloadStore(state.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, redis.Connection);
        // Only historical/custom hosts supply this retained reference; default inline failures do not acquire one here.
        WorkflowPayloadReference source = await payloads.SaveAsync(tenant, producerWorkflow!, WorkflowPayloadKind.SourceBytes,
            producerInput.ContentBytes!, idSuffix: "source", cancellationToken: token);
        var record = new FailedUnitRecord(tenant, "case", "business-output", producerInput.SourceUri, SourceType.Event,
            producerInput.IngestedBy, producerInput.ContentType, "embedding", "failed", "synthetic", 1, null, DateTimeOffset.UtcNow, source);
        IngestionInput proof = fault switch
        {
            "wrong-source" => producerInput with { SourceUri = "foreign" },
            "wrong-tenant" => producerInput with { TenantId = "foreign" },
            "wrong-case" => producerInput with { CaseId = "foreign" },
            "wrong-owner" => producerInput with { PayloadReference = source with { MemoryUnitId = "foreign" } },
            "wrong-bytes" => producerInput with { ContentBytes = [9, 9, 9] },
            "tracked" => producerInput with { SourceInventoryTracked = true },
            _ => producerInput,
        };
        var client = Substitute.For<IDaprWorkflowClient>();
        client.GetWorkflowStateAsync(fault == "wrong-handle" ? "dedup:foreign" : producerWorkflow!, true, Arg.Any<CancellationToken>())
            .Returns(WorkflowStateFor(producerWorkflow!, proof, fault == "running" ? WorkflowRuntimeStatus.Running : WorkflowRuntimeStatus.Failed));
        IngestionInput? replacement = null;
        client.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), Arg.Any<string>(), Arg.Any<IngestionInput>(), null, Arg.Any<CancellationToken>())
            .Returns(c => { replacement = c.Arg<IngestionInput>(); return c.ArgAt<string>(1); });
        var inventory = new SourceInventoryStore(redis.Connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "LegacyEvent"));
        var failed = new FailedUnitsRegistry(redis.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        if (fault == "no-retained-source") record = record with { SourcePayloadReference = null };
        await failed.RestoreAsync(record, token);
        var scheduler = new DaprIngestionWorkflowScheduler(client, payloads,
            new IngestionWorkflowConfigurationCapture(Options.Create(new IngestionSettings()), Options.Create(new NaturalLanguageDescriptionOptions())),
            new WorkflowTraceContextCapture(), Substitute.For<IIngestionWorkflowInFlightRegistry>(), TimeProvider.System,
            NullLogger<DaprIngestionWorkflowScheduler>.Instance, inventory);
        var coordinator = new ReIngestionCoordinator(failed, payloads, scheduler, NullLogger<ReIngestionCoordinator>.Instance);
        var result = await coordinator.TryScheduleAsync(tenant, "case", "business-output", token);
        result.Outcome.ShouldBe(fault == "no-retained-source" ? ReIngestionAttemptOutcome.UnsupportedSourcePayload
            : fault == "valid" ? ReIngestionAttemptOutcome.Scheduled : ReIngestionAttemptOutcome.Conflict);
        if (fault == "no-retained-source")
            await client.DidNotReceiveWithAnyArgs().GetWorkflowStateAsync(default!, default, default);
        else
        {
            // Validate before pointer removal and re-prove the same predecessor after a successful claim.
            await client.Received(fault == "valid" ? 2 : 1).GetWorkflowStateAsync(producerWorkflow!, true, Arg.Any<CancellationToken>());
        }
        var observed = await inventory.ReadAsync(tenant, producerInput.SourceUri, null, 100, token);
        observed.CoverageComplete.ShouldBeFalse();
        if (fault == "valid")
        {
            result.WorkflowInstanceId.ShouldNotBe(producerWorkflow);
            result.WorkflowInstanceId.ShouldNotBe(record.MemoryUnitId);
            replacement.ShouldNotBeNull().FailedRetry.ShouldBe(new FailedIngestionRetry(producerWorkflow!, record.MemoryUnitId));
            replacement.PayloadReference!.MemoryUnitId.ShouldBe(record.MemoryUnitId);
            observed.Entries.ShouldHaveSingleItem().FailedRetryMemoryUnitId.ShouldBe(record.MemoryUnitId);
            (await failed.GetAsync(tenant, record.MemoryUnitId, token)).ShouldBeNull();
        }
        else
        {
            replacement.ShouldBeNull();
            observed.Entries.ShouldBeEmpty();
            (await failed.GetAsync(tenant, record.MemoryUnitId, token)).ShouldNotBeNull();
        }
        (await payloads.ReadAsync(source, tenant, producerWorkflow!, WorkflowPayloadKind.SourceBytes, token)).ShouldBe(producerInput.ContentBytes);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("tenant")]
    [InlineData("tombstone")]
    public async Task AcceptedRetryFailureSurvivesOriginalClaimRestorationAndKeepsLatestLineage(string fence)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = "restore-race-" + Guid.NewGuid().ToString("N");
        const string sourceUri = "event://historical-retained";
        const string unit = "business-output";
        string dedup = DedupKeyBuilder.BuildKey(tenant, "case", sourceUri);
        var payloads = new DaprWorkflowPayloadStore(state.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, redis.Connection);
        var reference = await payloads.SaveAsync(tenant, dedup, WorkflowPayloadKind.SourceBytes, new byte[] { 1, 2, 3 }, idSuffix: "source", cancellationToken: token);
        var historical = new IngestionInput { TenantId = tenant, CaseId = "case", SourceUri = sourceUri, SourceType = SourceType.Event,
            ContentType = "application/json", IngestedBy = "events", Revision = new(91, 3, 5), PayloadReference = reference };
        var original = new FailedUnitRecord(tenant, "case", unit, sourceUri, SourceType.Event, "events", "application/json",
            "extracting", "old-failure", "original", 1, null, DateTimeOffset.UtcNow.AddMinutes(-1), reference,
            new Dictionary<string, MetadataField> { ["generation"] = new("old", MetadataOrigin.Human, 1f) }, "old-cause", "old-correlation");
        var failed = new FailedUnitsRegistry(redis.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        await failed.RestoreAsync(original, token);
        var client = Substitute.For<IDaprWorkflowClient>();
        client.GetWorkflowStateAsync(dedup, true, Arg.Any<CancellationToken>()).Returns(WorkflowStateFor(dedup, historical));
        var primary = new IOException("accepted retry acknowledgement lost after its terminal failure was published");
        IngestionInput? acceptedInput = null;
        string? acceptedId = null;
        IngestionInput? nextInput = null;
        byte[]? publishedHash = null;
        DateTimeOffset latestAt = DateTimeOffset.UtcNow;
        client.ScheduleNewWorkflowAsync(nameof(IngestionWorkflow), Arg.Any<string>(), Arg.Any<IngestionInput>(), null, Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                IngestionInput captured = call.Arg<IngestionInput>();
                string attempt = call.ArgAt<string>(1);
                if (acceptedInput is null)
                {
                    acceptedInput = captured;
                    acceptedId = attempt;
                    // A historical/custom host retained the original dedup source; the accepted retry owns a stable-output copy.
                    captured.PayloadReference!.MemoryUnitId.ShouldBe(unit);
                    (await new PersistFailedUnitActivity(redis.Connection, NullLogger<PersistFailedUnitActivity>.Instance).RunAsync(null!,
                        new(tenant, "case", unit, sourceUri, SourceType.Event, "events", "application/json", "embedding", "new-failure", "replacement failed", 7,
                            latestAt, latestAt, captured.PayloadReference,
                            new Dictionary<string, MetadataField> { ["generation"] = new("new", MetadataOrigin.Human, 1f) }, "new-cause", "new-correlation"))).ShouldBeTrue();
                    publishedHash = (byte[])(await redis.Connection.GetDatabase().ExecuteAsync("DUMP", PersistFailedUnitActivity.BuildHashKey(tenant, unit)))!;
                    throw primary;
                }
                nextInput = captured;
                return attempt;
            });
        var inventory = new SourceInventoryStore(redis.Connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "RestoreRace"));
        var scheduler = new DaprIngestionWorkflowScheduler(client, payloads,
            new IngestionWorkflowConfigurationCapture(Options.Create(new IngestionSettings()), Options.Create(new NaturalLanguageDescriptionOptions())),
            new WorkflowTraceContextCapture(), Substitute.For<IIngestionWorkflowInFlightRegistry>(), TimeProvider.System,
            NullLogger<DaprIngestionWorkflowScheduler>.Instance, inventory);
        var coordinator = new ReIngestionCoordinator(failed, payloads, scheduler, NullLogger<ReIngestionCoordinator>.Instance);
        (await Should.ThrowAsync<IOException>(() => coordinator.TryScheduleAsync(tenant, "case", unit, token))).ShouldBe(primary);
        var retained = (await failed.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        retained.SourcePayloadReference.ShouldBe(acceptedInput!.PayloadReference);
        retained.Metadata!["generation"].Value.ShouldBe("new");
        retained.ErrorCode.ShouldBe("new-failure");
        retained.RetryCount.ShouldBe(7);
        retained.FailedAt.ShouldBe(latestAt);
        retained.CausationId.ShouldBe("new-cause");
        retained.CorrelationId.ShouldBe("new-correlation");
        ((byte[])(await redis.Connection.GetDatabase().ExecuteAsync("DUMP", PersistFailedUnitActivity.BuildHashKey(tenant, unit)))!).ShouldBe(publishedHash);
        (await redis.Connection.GetDatabase().SortedSetScoreAsync(PersistFailedUnitActivity.BuildSortedSetKey(tenant, "case"), unit)).ShouldBe((double)latestAt.ToUnixTimeMilliseconds());
        var before = (await inventory.ReadAsync(tenant, sourceUri, null, 100, token)).Entries.ShouldHaveSingleItem();
        before.SchedulingState.ShouldBe("Scheduling");
        if (fence != "none")
        {
            await redis.Connection.GetDatabase().StringSetAsync(fence == "tenant" ? TenantIngestionOwnership.Fence(tenant) : SourcePublicationVisibility.Tombstone(tenant, unit), "1");
            var refusal = await Should.ThrowAsync<InvalidOperationException>(() => failed.RestoreAsync(original, token));
            refusal.Message.ShouldContain(fence == "tenant" ? "tenant-ingestion-erased" : "failed-unit-restore-fenced");
            ((byte[])(await redis.Connection.GetDatabase().ExecuteAsync("DUMP", PersistFailedUnitActivity.BuildHashKey(tenant, unit)))!).ShouldBe(publishedHash);
            return;
        }
        client.GetWorkflowStateAsync(acceptedId!, true, Arg.Any<CancellationToken>()).Returns(WorkflowStateFor(acceptedId!, acceptedInput));
        var next = await coordinator.TryScheduleAsync(tenant, "case", unit, token);
        next.Outcome.ShouldBe(ReIngestionAttemptOutcome.Scheduled);
        foreach (IngestionInput attempt in new[] { acceptedInput!, nextInput! })
        {
            string json = System.Text.Json.JsonSerializer.Serialize(attempt, MemoriesJsonContext.Options);
            System.Text.Json.JsonSerializer.Deserialize<IngestionInput>(json, MemoriesJsonContext.Options)!.Revision.ShouldBe(historical.Revision);
        }
        nextInput!.FailedRetry.ShouldBe(new FailedIngestionRetry(acceptedId!, unit));
        nextInput.PayloadReference!.MemoryUnitId.ShouldBe(unit);
        nextInput.Metadata["generation"].Value.ShouldBe("new");
        nextInput.CausationId.ShouldBe("new-cause");
        var obligations = (await inventory.ReadAsync(tenant, sourceUri, null, 100, token)).Entries;
        obligations.Count.ShouldBe(2);
        obligations[0].ShouldBe(before);
        obligations[1].FailedRetryMemoryUnitId.ShouldBe(unit);
        (await payloads.ReadAsync(reference, tenant, dedup, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
    }

    private static WorkflowState WorkflowStateFor(string instanceId, IngestionInput input, WorkflowRuntimeStatus status = WorkflowRuntimeStatus.Failed, string workflowName = nameof(IngestionWorkflow))
    {
        var serializer = new JsonDaprSerializer(MemoriesJsonContext.Options);
        Type type = Type.GetType("Dapr.Workflow.Client.WorkflowMetadata, Dapr.Workflow", true)!;
        object metadata = Activator.CreateInstance(type, instanceId, workflowName, status, DateTime.UtcNow, DateTime.UtcNow, serializer)!;
        type.GetProperty("SerializedInput")!.SetValue(metadata, serializer.Serialize(input));
        return (WorkflowState)Activator.CreateInstance(typeof(WorkflowState), BindingFlags.Instance | BindingFlags.NonPublic, null, [metadata], null)!;
    }

}
