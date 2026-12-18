// <copyright file="ProjectionRevisionFenceIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Indexing;

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Activities.Restore;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.DerivedStores;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Identifiers;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Migration;
using Hexalith.Memories.Server.Workflows.Contracts;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;

using NRedisStack.RedisStackCommands;
using NRedisStack.Search;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>Runs the same revision and pair contract through every real projection adapter.</summary>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class ProjectionRevisionFenceIntegrationTests(RedisStackFixture redis, FalkorDbFixture graph)
    : IClassFixture<FalkorDbFixture>
{
    private const int Dimensions = 3;
    private static readonly GraphQueryBuilder _graphQueries = new();

    /// <summary>Asserts stored state after out-of-order writes, retries, compensation, and erasure.</summary>
    [Theory]
    [InlineData("syntactic")]
    [InlineData("vector")]
    [InlineData("graph")]
    [InlineData("derived")]
    public async Task RevisionOrderAndPairIsolationAreEnforcedByTheAdapter(string adapter)
    {
        string tenant = NewTenant();
        string otherTenant = NewTenant();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string wholeVectorUnit = CaseAndMemoryUnitIdIssuer.Issue();
        var old = new ProjectionRevision(9_007_199_254_740_992L, 1, 1);
        ProjectionRevision latest = old with { SourceVersion = old.SourceVersion + 1 };
        ProjectionRevision concurrentOld = latest with { SourceVersion = latest.SourceVersion + 1 };
        ProjectionRevision concurrentNew = concurrentOld with { SourceVersion = concurrentOld.SourceVersion + 1 };
        ProjectionRevision schema = concurrentNew with { SchemaGeneration = concurrentNew.SchemaGeneration + 1 };
        ProjectionRevision epoch = concurrentNew with { EmbeddingConfigurationEpoch = concurrentNew.EmbeddingConfigurationEpoch + 1 };
        var delete = new DeleteMemoryUnitProjectionActivity(
            redis.Connection, graph.Connection, _graphQueries, workflowClient: Substitute.For<IDaprWorkflowClient>());

        Provision(adapter, tenant);
        Provision(adapter, otherTenant);
        IDatabase database = redis.Connection.GetDatabase();
        await OwnedSemanticInventory.ReconcileAsync(database, tenant, unit);
        if (adapter == "vector")
        {
            await OwnedSemanticInventory.ReconcileAsync(database, tenant, wholeVectorUnit);
        }

        IndexInput older = Input(tenant, caseId, unit, old, "old revision");
        IndexInput winning = Input(tenant, caseId, unit, latest, "latest revision")
            with { IngestedAt = DateTimeOffset.UnixEpoch.AddHours(2) };
        DateTimeOffset ignoredActivityAt = winning.IngestedAt.AddHours(10);
        if (adapter == "graph")
        {
            string obsoleteCase = CaseAndMemoryUnitIdIssuer.Issue();
            NFalkorDB.Graph tenantGraph = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
            await WriteAsync(adapter, Input(tenant, caseId, unit, old, "legacy graph") with
                { Revision = null, CorrelationId = CaseAndMemoryUnitIdIssuer.Issue() }, wholeVectorUnit, chunkCount: 1);
            (string query, IDictionary<string, object> parameters) = _graphQueries.BuildMergeCaseNode(obsoleteCase);
            await tenantGraph.QueryAsync(query, parameters);
            (query, parameters) = _graphQueries.BuildMergeEdge(obsoleteCase, unit, EdgeType.Contains, EdgeTypeDefaults.Contains, EdgeOrigin.Explicit);
            await tenantGraph.QueryAsync(query, parameters);
            await AssertGraphEdgeCountsAsync(tenantGraph, unit, contains: 2, causedBy: 1, correlatedWith: 1);
        }

        await WriteAsync(adapter, older, wholeVectorUnit, chunkCount: 2);
        if (adapter == "graph")
        {
            await AssertGraphEdgeCountsAsync(new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant), unit,
                contains: 1, causedBy: 1, correlatedWith: 0);
        }
        string obsoleteChunk = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, caseId, unit, 1, old);
        if (adapter == "vector")
        {
            (await database.SetContainsAsync(SourcePublicationVisibility.Keys(tenant, caseId, unit, old), obsoleteChunk)).ShouldBeTrue();
        }

        await WriteAsync(adapter, winning, wholeVectorUnit, chunkCount: 1);
        await WriteAsync(adapter, older with { IngestedAt = ignoredActivityAt }, wholeVectorUnit, chunkCount: 2);
        await WriteAsync(adapter, Input(tenant, caseId, unit, latest, "changed retry") with { IngestedAt = ignoredActivityAt },
            wholeVectorUnit, chunkCount: 2);
        await AssertStoredAsync(adapter, winning, wholeVectorUnit);
        if (adapter == "vector")
        {
            (await database.SetContainsAsync(SourcePublicationVisibility.Keys(tenant, caseId, unit, latest), obsoleteChunk)).ShouldBeFalse();
        }

        IndexInput raceWinner = Input(tenant, caseId, unit, concurrentNew, "concurrent winner");
        await Task.WhenAll(
            WriteAsync(adapter, raceWinner, wholeVectorUnit, chunkCount: 1),
            WriteAsync(adapter, Input(tenant, caseId, unit, concurrentOld, "concurrent loser"), wholeVectorUnit, chunkCount: 2));
        IndexInput siblingSchema = Input(tenant, caseId, unit, schema, "separate schema generation") with { IngestedAt = ignoredActivityAt };
        IndexInput siblingEpoch = Input(tenant, caseId, unit, epoch, "separate embedding epoch") with { IngestedAt = ignoredActivityAt };
        if (adapter == "vector")
        {
            siblingEpoch = siblingEpoch with { EmbeddingVector = [.. siblingEpoch.EmbeddingVector, 12], EmbeddingDimensions = Dimensions + 1 };
        }
        IndexInput foreign = Input(otherTenant, caseId, unit, concurrentNew, "other tenant");
        await WriteAsync(adapter, siblingSchema, wholeVectorUnit, chunkCount: 1);
        await WriteAsync(adapter, siblingEpoch, wholeVectorUnit, chunkCount: 1);
        foreach (IndexInput sibling in new[] { siblingSchema, siblingEpoch })
        {
            await WriteAsync(adapter, sibling with
            {
                Content = "older sibling",
                Revision = sibling.Revision! with { SourceVersion = old.SourceVersion },
            }, wholeVectorUnit, chunkCount: 2);
            await AssertStoredAsync(adapter, sibling, wholeVectorUnit);
            await AssertStoredAsync(adapter, raceWinner, wholeVectorUnit);
        }

        await WriteAsync(adapter, foreign, wholeVectorUnit, chunkCount: 1);
        await WriteAsync(adapter, winning, wholeVectorUnit, chunkCount: 2);
        await WriteAsync(adapter, older with { Revision = null, IngestedAt = ignoredActivityAt }, wholeVectorUnit, chunkCount: 2);
        await CleanupAsync(latest);
        await AssertStoredAsync(adapter, raceWinner, wholeVectorUnit);
        await RemoveAsync(winning.Revision);

        await AssertStoredAsync(adapter, raceWinner, wholeVectorUnit);
        await AssertStoredAsync(adapter, siblingSchema, wholeVectorUnit);
        await AssertStoredAsync(adapter, siblingEpoch, wholeVectorUnit);
        await AssertStoredAsync(adapter, foreign, wholeVectorUnit);
        if (adapter == "graph")
        {
            string repairCase = CaseAndMemoryUnitIdIssuer.Issue();
            await database.HashSetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit),
                [.. SyntacticHashProjection.BuildEntries(unit, tenant, "legacy repair payload", raceWinner.SourceUri,
                    SourceType.File, raceWinner.Metadata, raceWinner.ContentHash, repairCase, raceWinner.EmbeddingProvider,
                    raceWinner.EmbeddingModel, raceWinner.EmbeddingDimensions, raceWinner.IngestedBy, raceWinner.IngestedAt, raceWinner.IngestedAt)]);
            var merger = new GraphNodeMerger(redis.Connection, graph.Connection, _graphQueries, NullLogger<GraphNodeMerger>.Instance);
            InvalidOperationException refused = await Should.ThrowAsync<InvalidOperationException>(
                () => merger.ReMergeFromSyntacticAsync(tenant, unit, TestContext.Current.CancellationToken));
            refused.Message.ShouldBe("repair-graph-projection-write-refused");
            await AssertStoredAsync(adapter, raceWinner, wholeVectorUnit);
        }
        if (adapter == "syntactic")
        {
            RedisValue lastActivityAt = await redis.Connection.GetDatabase().HashGetAsync(tenant + ":metadata", "lastActivityAt");
            ((long)lastActivityAt).ShouldBe(winning.IngestedAt.UtcDateTime.Ticks);
        }
        AssertOnlyInitialPairIsSearchable(adapter, raceWinner, wholeVectorUnit);
        AssertOnlyInitialPairIsSearchable(adapter, foreign, wholeVectorUnit);
        if (adapter == "vector")
        {
            string marker = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenant);
            await database.HashSetAsync(marker,
            [
                new HashEntry("status", MigrationMarkerStatus.Recovering),
                new HashEntry("targetProvider", raceWinner.EmbeddingProvider),
                new HashEntry("targetModel", raceWinner.EmbeddingModel),
                new HashEntry("targetDimensions", Dimensions),
            ]);
            IndexInput blocked = raceWinner with
            {
                Revision = concurrentNew with { SourceVersion = concurrentNew.SourceVersion + 1 },
                Content = "blocked while migration recovers",
            };
            foreach (string axis in new[] { "whole", "chunks", "nl" })
            {
                await Should.ThrowAsync<EmbeddingMigrationWriteBlockedException>(
                    () => WriteAsync(adapter, blocked, wholeVectorUnit, chunkCount: 2, axis));
                await AssertStoredAsync(adapter, raceWinner, wholeVectorUnit);
            }
            await database.KeyDeleteAsync(marker);
        }

        // Exact compensation removes its own document while retaining enough order evidence
        // to refuse an older retry. The same accepted revision can recover its missing output.
        IndexInput? dependent = null;
        if (adapter == "graph")
        {
            dependent = Input(tenant, caseId, CaseAndMemoryUnitIdIssuer.Issue(),
                concurrentNew with { SourceVersion = concurrentNew.SourceVersion + 1 }, "dependent revision")
                with { CausationId = unit };
            await WriteAsync(adapter, dependent, wholeVectorUnit, chunkCount: 1);

            string stubId = CaseAndMemoryUnitIdIssuer.Issue();
            IndexInput otherDependent = Input(tenant, caseId, CaseAndMemoryUnitIdIssuer.Issue(),
                concurrentNew, "dependent with unversioned cause stub") with { CausationId = stubId };
            await WriteAsync(adapter, otherDependent, wholeVectorUnit, chunkCount: 1);
            NFalkorDB.Graph tenantGraph = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
            IndexInput resolution = Input(tenant, caseId, stubId, old, "failed compatibility payload") with { Revision = null, CausationId = null };
            await WriteAsync(adapter, resolution with { CaseId = CaseAndMemoryUnitIdIssuer.Issue() }, wholeVectorUnit, 1);
            await AssertStubAsync(stubId);
            await WriteAsync(adapter, resolution, wholeVectorUnit, 1);
            await AssertGraphEdgeCountsAsync(tenantGraph, stubId, contains: 1, causedBy: 0, correlatedWith: 0);
            (string cleanup, IDictionary<string, object> cleanupParameters) = _graphQueries.BuildDeleteMemoryUnitNode(stubId);
            await tenantGraph.QueryAsync(cleanup, cleanupParameters);
            await AssertStubAsync(stubId);
            await AssertGraphEdgeCountsAsync(tenantGraph, otherDependent.MemoryUnitId, contains: 1, causedBy: 1, correlatedWith: 0);
        }

        await CleanupAsync(concurrentNew);
        if (adapter == "graph") { await AssertStubAsync(unit); }
        await AssertStoredAsync(adapter, raceWinner, wholeVectorUnit, absent: true);
        await RemoveAsync(concurrentNew);
        await AssertStoredAsync(adapter, raceWinner, wholeVectorUnit, absent: true);
        await AssertStoredAsync(adapter, siblingSchema, wholeVectorUnit);
        await AssertStoredAsync(adapter, siblingEpoch, wholeVectorUnit);
        await WriteAsync(adapter, winning, wholeVectorUnit, chunkCount: 2);
        await AssertStoredAsync(adapter, raceWinner, wholeVectorUnit, absent: true);
        await AssertStoredAsync(adapter, siblingSchema, wholeVectorUnit);
        await AssertStoredAsync(adapter, siblingEpoch, wholeVectorUnit);
        if (dependent is not null)
        {
            await AssertStoredAsync(adapter, dependent, wholeVectorUnit);
        }

        await WriteAsync(adapter, raceWinner, wholeVectorUnit, chunkCount: 1);
        await AssertStoredAsync(adapter, raceWinner, wholeVectorUnit);
        await AssertStoredAsync(adapter, siblingSchema, wholeVectorUnit);
        await AssertStoredAsync(adapter, siblingEpoch, wholeVectorUnit);

        await RemoveAsync(null);
        IndexInput delayed = siblingEpoch with { Revision = epoch with { SourceVersion = epoch.SourceVersion + 1 } };
        if (adapter == "graph")
        {
            (await Should.ThrowAsync<InvalidOperationException>(
                () => WriteAsync(adapter, delayed, wholeVectorUnit, chunkCount: 2))).Message.ShouldBe("graph-projection-write-refused");
        }
        else if (adapter == "derived")
        {
            (await Should.ThrowAsync<DerivedStoreStateException>(
                () => WriteAsync(adapter, delayed, wholeVectorUnit, chunkCount: 2))).Code.ShouldBe("SOURCE_ERASED");
        }
        else
        {
            foreach (string axis in adapter == "vector" ? new[] { "whole", "chunks", "nl" } : new[] { "syntactic" })
            {
                (await Should.ThrowAsync<InvalidOperationException>(
                    () => WriteAsync(adapter, delayed, wholeVectorUnit, chunkCount: 2, axis))).Message.ShouldBe("source-publication-write-fenced-or-full");
                await AssertStoredAsync(adapter, siblingEpoch, wholeVectorUnit, absent: true);
            }
        }

        await AssertStoredAsync(adapter, raceWinner, wholeVectorUnit, absent: true);
        await AssertStoredAsync(adapter, siblingSchema, wholeVectorUnit, absent: true);
        await AssertStoredAsync(adapter, siblingEpoch, wholeVectorUnit, absent: true);
        await AssertStoredAsync(adapter, foreign, wholeVectorUnit);

        if (adapter == "graph")
        {
            var databaseGraph = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
            foreach (string label in new[] { "MemoryUnit", "MemoryUnitProjection", "MemoryUnitProjectionFence" })
            {
                var erased = await databaseGraph.QueryAsync($"MATCH (m:{label} {{id:$id}}) RETURN m.id",
                    new Dictionary<string, object> { ["id"] = unit });
                erased.Count.ShouldBe(0);
            }
        }

        async Task AssertStubAsync(string id)
        {
            var databaseGraph = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
            var stub = await databaseGraph.QueryAsync(
                "MATCH (m:MemoryUnit {id:$id, isStub:true}) WHERE m.content IS NULL AND m.contentHash IS NULL AND m.sourceVersion IS NULL AND m.sourceUri IS NULL AND m.caseId=$case RETURN m.id",
                new Dictionary<string, object> { ["id"] = id, ["case"] = caseId });
            stub.Count.ShouldBe(1);
            await AssertGraphEdgeCountsAsync(databaseGraph, id, contains: 0, causedBy: 0, correlatedWith: 0);
        }

        async Task CleanupAsync(ProjectionRevision revision)
        {
            CleanupInput cleanup = new(unit, tenant) { CaseId = caseId, Revision = revision };
            if (adapter == "graph")
            {
                await new CleanupGraphActivity(graph.Connection, _graphQueries, NullLogger<CleanupGraphActivity>.Instance).RunAsync(null!, cleanup);
            }
            else if (adapter == "vector")
            {
                var activity = new CleanupSemanticActivity(redis.Connection, NullLogger<CleanupSemanticActivity>.Instance);
                await activity.RunAsync(null!, cleanup);
                await activity.RunAsync(null!, cleanup with { MemoryUnitId = wholeVectorUnit });
            }
            else
            {
                await new CleanupSyntacticActivity(redis.Connection, NullLogger<CleanupSyntacticActivity>.Instance).RunAsync(null!, cleanup);
            }
        }

        async Task RemoveAsync(ProjectionRevision? revision)
        {
            await delete.RunAsync(null!, new MemoryUnitDeletionProjectionInput(tenant, caseId, unit, []) { Revision = revision });
            if (adapter == "vector")
            {
                await delete.RunAsync(null!, new MemoryUnitDeletionProjectionInput(tenant, caseId, wholeVectorUnit, []) { Revision = revision });
            }
        }
    }

    [Fact]
    public async Task RestoreReindexAndRepairCannotReplaceOrRemoveFencedVectors()
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        string syntactic = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        string vector = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, unit, 0);
        await db.HashSetAsync(syntactic, [new("content", "legacy"), new("caseId", "case"), new("embeddingProvider", "google"),
            new("embeddingModel", "test"), new("embeddingDimensions", "3")]);
        await db.HashSetAsync(vector, [new("projectionSourceVersion", "7"), new("chunkText", "current")]);
        var config = Substitute.For<ITenantEmbeddingConfigProvider>();
        config.GetAsync(tenant, Arg.Any<CancellationToken>()).Returns(new TenantEmbeddingConfig("google", "test", 3, 60, "unused"));
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Development);
        var client = Substitute.For<EmbeddingClient>(Substitute.For<IHttpClientFactory>(), Substitute.For<Dapr.Client.DaprClient>(),
            new ConfigurationBuilder().Build(), environment);
        client.GenerateBatchAsync(Arg.Any<IReadOnlyList<string>>(), tenant, Arg.Any<TenantEmbeddingConfig>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new[] { 1f, 2f, 3f } });
        var reindex = new RestoreReindexUnitActivity(redis.Connection, client, config, Options.Create(new ContentChunkingOptions()),
            NullLogger<RestoreReindexUnitActivity>.Instance, Substitute.For<ITenantIndexReadinessVerifier>());
        (await Should.ThrowAsync<InvalidOperationException>(() => reindex.RunAsync(null!, new(tenant, unit))))
            .Message.ShouldBe("restore-vector-projection-revision-fenced");
        await db.KeyDeleteAsync(syntactic);
        var inspection = Substitute.For<IConsistencyInspectionService>();
        const ConsistencyRepairRecommendation recommendation = ConsistencyRepairRecommendation.RemoveOrphanedSemantic;
        inspection.InspectAsync(tenant, unit, Arg.Any<CancellationToken>())
            .Returns(new ConsistencyInspectionResult(tenant, unit, false, true, false, null, null, null, recommendation, DateTimeOffset.UtcNow));
        var repair = new RepairUnitActivity(inspection, Substitute.For<ISemanticIndexer>(), Substitute.For<IGraphNodeMerger>(),
            redis.Connection, graph.Connection, _graphQueries, NullLogger<RepairUnitActivity>.Instance);
        (await repair.RunAsync(null!, new(tenant, unit, recommendation))).Succeeded.ShouldBeFalse();
        (await db.HashGetAsync(vector, "chunkText")).ToString().ShouldBe("current");
        (await db.HashGetAsync(vector, RedisProjectionFence.SourceVersionField)).ToString().ShouldBe("7");
    }

    [Fact]
    public async Task RepeatedCuratedRemovalRetainsOnlySharedOwnership()
    {
        string tenant = NewTenant();
        var db = redis.Connection.GetDatabase();
        string registry = TenantIngestionOwnership.Key(tenant);
        string shared = tenant + ":metadata";
        await db.SetAddAsync(registry, shared);
        var adapter = new RedisSearchIndexMaintenanceAdapter(redis.Connection, NullLogger<RedisSearchIndexMaintenanceAdapter>.Instance,
            Substitute.For<ITenantIndexReadinessVerifier>());
        for (int count = 0; count < 10; count++)
        {
            string id = CaseAndMemoryUnitIdIssuer.Issue();
            await adapter.ApplyEntryChangedAsync(tenant, "urn:test:curated", new() { TenantId = tenant, AggregateId = id,
                Text = "curated", Attributes = new Dictionary<string, string>(StringComparer.Ordinal) }, "case", TestContext.Current.CancellationToken);
            (await db.SetLengthAsync(registry)).ShouldBe(2);
            await adapter.ApplyEntryRemovedAsync(tenant, new() { TenantId = tenant, AggregateId = id }, TestContext.Current.CancellationToken);
            (await db.SetMembersAsync(registry)).ShouldBe([(RedisValue)shared]);
        }
    }

    [Fact]
    public async Task UnversionedCaseMoveRequiresOneConsistentCurrentOwnerAndSupportsReplay()
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        var db = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        await db.QueryAsync("CREATE (:Case {id:'A'}), (:Case {id:'C'}), (:Case {id:'B'})-[:CONTAINS]->(:MemoryUnit {id:$id,caseId:'B'})",
            new Dictionary<string, object> { ["id"] = unit });
        foreach (string prior in new[] { "A", "B", "B" })
        {
            var move = _graphQueries.BuildMoveUnversionedMemoryUnitCase(unit, prior, "C");
            (await db.QueryAsync(move.Query, move.Parameters)).Count.ShouldBe(prior == "A" ? 0 : 1);
            var result = await db.QueryAsync("MATCH (c:Case)-[:CONTAINS]->(m:MemoryUnit {id:$id}) RETURN c.id AS owner, m.caseId AS current",
                new Dictionary<string, object> { ["id"] = unit });
            result.Single().GetValue<string>("owner").ShouldBe(prior == "A" ? "B" : "C");
            result.Single().GetValue<string>("current").ShouldBe(prior == "A" ? "B" : "C");
        }
    }

    [Theory]
    [InlineData("syntactic", "spv1", null)]
    [InlineData("vector", "rvv1", "chunks")]
    [InlineData("vector", "nlvv1", "nl")]
    [InlineData("derived", "sav1", null)]
    public async Task CorruptProjectionMetadataCannotAuthorizeReplacementOrDeletion(string adapter, string tag, string? axis)
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var revision = new ProjectionRevision(9, 1, 1);
        var family = KeyFamilyRegistry.Default.Find(tag).ShouldNotBeNull();
        var db = redis.Connection.GetDatabase();
        string inventory = RedisProjectionFence.UnitInventory(tenant, unit);
        string registry = TenantIngestionOwnership.Key(tenant);
        string guard = RedisProjectionFence.GuardKey(tenant, caseId, unit, revision, family);
        string address = RedisProjectionFence.DocumentRoot(tenant, caseId, unit, revision, family) + (axis == "chunks" ? ":0" : "");
        var winner = Input(tenant, caseId, unit, revision, "winner");
        Provision(adapter, tenant);
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        await WriteAsync(adapter, winner, unit, 1, axis);
        RedisValue[] prior = await db.SetMembersAsync(registry);
        HashEntry[] fields = await db.HashGetAllAsync(guard);
        async Task RefuseAsync(int version)
        {
            await Should.ThrowAsync<Exception>(() => WriteAsync(adapter,
                winner with { Content = "refused", Revision = revision with { SourceVersion = version } }, unit, 1, axis));
            (await db.SetMembersAsync(registry)).OrderBy(value => value).ShouldBe(prior.OrderBy(value => value));
            if (adapter == "derived")
            {
                (await db.StringGetAsync(address)).ToString().ShouldContain("\"sourceVersion\":9");
            }
            else
            {
                (await db.HashGetAsync(address, RedisProjectionFence.SourceVersionField)).ToString().ShouldBe("9");
            }
        }

        await db.KeyDeleteAsync(guard);
        await RefuseAsync(8);
        await db.HashSetAsync(guard, fields);
        await db.HashSetAsync(guard, "sourceVersion", "7");
        await RefuseAsync(8);
        await db.HashSetAsync(guard, fields);
        RedisValue[] keys = await db.SetMembersAsync(inventory);
        await db.StringSetAsync(inventory, "wrong type");
        await RefuseAsync(10);
        (await db.StringGetAsync(inventory)).ToString().ShouldBe("wrong type");
        await db.KeyDeleteAsync(inventory);
        await db.SetAddAsync(inventory, keys);

        string foreign = IndexSchemaDefinitions.BuildSyntacticKey(NewTenant(), unit);
        await db.HashSetAsync(foreign, "content", "foreign");
        await db.SetAddAsync(guard + ":documents", foreign);
        await RefuseAsync(10);
        await Should.ThrowAsync<RedisServerException>(() => RedisProjectionFence.CompensateAsync(
            db, tenant, caseId, unit, revision, family, SourcePublicationVisibility.Keys(tenant, unit)));
        await db.SetRemoveAsync(guard + ":documents", foreign);
        await db.SetAddAsync(inventory, foreign);
        await db.StringSetAsync(SourcePublicationVisibility.Tombstone(tenant, unit), "1");
        await Should.ThrowAsync<RedisServerException>(() => RedisProjectionFence.DeleteAllPairsAsync(db, tenant, unit));
        (await db.HashGetAsync(foreign, "content")).ToString().ShouldBe("foreign");
        (await db.KeyExistsAsync(address)).ShouldBeTrue();
        (await db.KeyExistsAsync(guard)).ShouldBeTrue();
    }

    private static string NewTenant() => "a" + Guid.NewGuid().ToString("N")[..19];

    private static async Task AssertGraphEdgeCountsAsync(NFalkorDB.Graph tenantGraph, string unit, long contains, long causedBy, long correlatedWith)
    {
        NFalkorDB.ResultSet edges = await tenantGraph.QueryAsync(
            "MATCH ()-[r]->(:MemoryUnit {id:$id}) RETURN type(r) AS type, count(r) AS count",
            new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = unit });
        Dictionary<string, long> counts = edges.ToDictionary(row => row.GetValue<string>("type"), row => row.GetValue<long>("count"), StringComparer.Ordinal);
        counts.GetValueOrDefault("CONTAINS").ShouldBe(contains);
        counts.GetValueOrDefault("CAUSED_BY").ShouldBe(causedBy);
        counts.GetValueOrDefault("CORRELATED_WITH").ShouldBe(correlatedWith);
    }

    private static IndexInput Input(string tenant, string caseId, string unit, ProjectionRevision revision, string payload) => new()
    {
        TenantId = tenant,
        CaseId = caseId,
        MemoryUnitId = unit,
        Revision = revision,
        Content = payload,
        ContentHash = payload,
        SourceUri = "https://example.test/source",
        SourceType = SourceType.File,
        IngestedBy = "system:test",
        IngestedAt = DateTimeOffset.UnixEpoch,
        EmbeddingProvider = "openai",
        EmbeddingModel = "text-embedding-3-small",
        EmbeddingDimensions = Dimensions,
        EmbeddingVector = [payload.Length, payload[0], payload[^1]],
        CausationId = CaseAndMemoryUnitIdIssuer.Issue(),
    };

    private void Provision(string adapter, string tenant)
    {
        var ft = redis.Connection.GetDatabase().FT();
        if (adapter == "syntactic")
        {
            ft.Create(IndexSchemaDefinitions.GetSyntacticIndexName(tenant),
                IndexSchemaDefinitions.CreateSyntacticParams(tenant), IndexSchemaDefinitions.CreateSyntacticSchema());
        }
        else if (adapter == "vector")
        {
            ft.Create(IndexSchemaDefinitions.GetSemanticIndexName(tenant),
                IndexSchemaDefinitions.CreateSemanticParams(tenant), IndexSchemaDefinitions.CreateSemanticSchema(Dimensions));
            ft.Create(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenant),
                IndexSchemaDefinitions.CreateNaturalLanguageSemanticParams(tenant), IndexSchemaDefinitions.CreateNaturalLanguageSemanticSchema(Dimensions));
        }
    }

    private void AssertOnlyInitialPairIsSearchable(string adapter, IndexInput input, string wholeVectorUnit)
    {
        var ft = redis.Connection.GetDatabase().FT();
        string tenant = input.TenantId;
        if (adapter == "syntactic")
        {
            ft.Search(IndexSchemaDefinitions.GetSyntacticIndexName(tenant), new Query("*"))
                .Documents.Select(document => document.Id).ShouldBe([IndexSchemaDefinitions.BuildSyntacticKey(tenant, input.MemoryUnitId)]);
        }
        else if (adapter == "vector")
        {
            ft.Search(IndexSchemaDefinitions.GetSemanticIndexName(tenant), new Query("*"))
                .Documents.Select(document => document.Id).ShouldBe(
                    [IndexSchemaDefinitions.BuildSemanticKey(tenant, wholeVectorUnit), IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, input.MemoryUnitId, 0)],
                    ignoreOrder: true);
            ft.Search(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenant), new Query("*"))
                .Documents.Select(document => document.Id).ShouldBe([IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, input.MemoryUnitId)]);
        }
    }

    private async Task WriteAsync(string adapter, IndexInput input, string wholeVectorUnit, int chunkCount, string? axis = null)
    {
        IConnectionMultiplexer connection = redis.Connection;
        switch (adapter)
        {
            case "syntactic":
                await new IndexSyntacticActivity(connection, NullLogger<IndexSyntacticActivity>.Instance).RunAsync(null!, input);
                break;
            case "vector":
                if (axis is null or "whole")
                {
                    await new IndexSemanticActivity(connection, NullLogger<IndexSemanticActivity>.Instance)
                        .RunAsync(null!, input with { MemoryUnitId = wholeVectorUnit });
                }
                if (axis is null or "chunks")
                {
                    await new IndexSemanticChunksActivity(connection, NullLogger<IndexSemanticChunksActivity>.Instance)
                        .RunAsync(null!, new SemanticChunkIndexInput
                        {
                            TenantId = input.TenantId,
                            CaseId = input.CaseId,
                            MemoryUnitId = input.MemoryUnitId,
                            Revision = input.Revision,
                            Chunks = Enumerable.Range(0, chunkCount).Select(sequence => new ChunkEmbeddingResult
                            {
                                Sequence = sequence,
                                Text = input.Content,
                                StartOffset = sequence * input.Content.Length,
                                EndOffset = (sequence + 1) * input.Content.Length,
                                EstimatedTokens = 2,
                                Vector = input.EmbeddingVector,
                            }).ToArray(),
                            EmbeddingProvider = input.EmbeddingProvider,
                            EmbeddingModel = input.EmbeddingModel,
                            EmbeddingDimensions = input.EmbeddingDimensions,
                        });
                }
                if (axis is null or "nl")
                {
                    await new IndexNaturalLanguageSemanticActivity(connection, NullLogger<IndexNaturalLanguageSemanticActivity>.Instance)
                        .RunAsync(null!, new NaturalLanguageIndexInput
                        {
                            TenantId = input.TenantId,
                            CaseId = input.CaseId,
                            MemoryUnitId = input.MemoryUnitId,
                            Revision = input.Revision,
                            EmbeddingVector = input.EmbeddingVector,
                            EmbeddingProvider = input.EmbeddingProvider,
                            EmbeddingModel = input.EmbeddingModel,
                            EmbeddingDimensions = input.EmbeddingDimensions,
                            NaturalLanguageDescription = input.Content,
                            ConfidenceSource = ConfidenceSource.Constant,
                        });
                }
                break;
            case "graph":
                await new IndexGraphActivity(graph.Connection, _graphQueries, NullLogger<IndexGraphActivity>.Instance, null, connection)
                    .RunAsync(null!, input);
                break;
            case "derived":
                await new RedisDerivedStoreService(connection, graph.Connection, TimeProvider.System).SaveSourceArtifactAsync(
                    new DurableDerivedStoreSourceArtifact(input.TenantId, input.MemoryUnitId, input.CaseId,
                        input.SourceUri, input.SourceType, "text/plain", Encoding.UTF8.GetBytes(input.Content),
                        input.EmbeddingProvider, input.EmbeddingModel, input.EmbeddingDimensions, input.Metadata,
                        input.IngestedBy, input.CausationId, null, "{}", input.IngestedAt) { Revision = input.Revision },
                    TestContext.Current.CancellationToken);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(adapter));
        }
    }

    private async Task AssertStoredAsync(string adapter, IndexInput input, string wholeVectorUnit, bool absent = false)
    {
        string tenant = input.TenantId;
        string caseId = input.CaseId;
        string unit = input.MemoryUnitId;
        ProjectionRevision revision = input.Revision.ShouldNotBeNull();
        IDatabase database = redis.Connection.GetDatabase();
        switch (adapter)
        {
            case "syntactic":
                await AssertHashAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, caseId, unit, revision),
                    KeyFamily.Syntactic, unit, "content", input.Content);
                break;
            case "vector":
                byte[] vector = MemoryMarshal.AsBytes(input.EmbeddingVector.AsSpan()).ToArray();
                await AssertHashAsync(IndexSchemaDefinitions.BuildSemanticKey(tenant, caseId, wholeVectorUnit, revision),
                    KeyFamily.RawVector, wholeVectorUnit, "embedding", vector);
                string chunk = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, caseId, unit, 0, revision);
                await AssertHashAsync(chunk, KeyFamily.RawVector, unit, "chunkText", input.Content, ":0");
                if (!absent)
                {
                    ((byte[]?)(await database.HashGetAsync(chunk, "embedding"))).ShouldBe(vector);
                }

                (await database.KeyExistsAsync(IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, caseId, unit, 1, revision))).ShouldBeFalse();
                await AssertHashAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, caseId, unit, revision),
                    KeyFamily.NaturalLanguageVector, unit, "naturalLanguageDescription", input.Content);
                if (!absent)
                {
                    string nlKey = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, caseId, unit, revision);
                    ((byte[]?)await database.HashGetAsync(nlKey, "embedding")).ShouldBe(vector);
                    ((int)await database.HashGetAsync(nlKey, "embeddingDimensions")).ShouldBe(input.EmbeddingDimensions);
                }
                break;
            case "graph":
                string label = revision.IsInitialPair ? "MemoryUnit" : "MemoryUnitProjection";
                NFalkorDB.ResultSet result = await new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant).QueryAsync(
                    $"MATCH (n:{label} {{id:$id, schemaGeneration:$schema, embeddingConfigurationEpoch:$epoch}}) WHERE n.sourceVersion IS NOT NULL OPTIONAL MATCH (cause)-[:CAUSED_BY]->(n) RETURN n.content AS payload, n.sourceVersion AS sourceVersion, n.projectionKey AS projectionKey, cause.id AS cause",
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = unit,
                        ["schema"] = revision.SchemaGeneration,
                        ["epoch"] = revision.EmbeddingConfigurationEpoch,
                    });
                result.Count.ShouldBe(absent ? 0 : 1, $"Observed {string.Join(", ", result.SelectMany(row => row.Values))}");
                if (!absent)
                {
                    NFalkorDB.Record row = result.Single();
                    row.GetValue<string>("payload").ShouldBe(input.Content);
                    row.GetValue<long>("sourceVersion").ShouldBe(revision.SourceVersion);
                    row.GetValue<string>("projectionKey").ShouldBe(Identity(KeyFamily.Graph, unit));
                    row.GetValue<string>("cause").ShouldBe(input.CausationId);
                }

                break;
            case "derived":
                RedisValue artifact = await database.StringGetAsync(RedisDerivedStoreService.BuildSourceArtifactKey(tenant, caseId, unit, revision));
                artifact.HasValue.ShouldBe(!absent);
                if (!absent)
                {
                    using JsonDocument document = JsonDocument.Parse(artifact.ToString());
                    document.RootElement.GetProperty("sourceBytes").GetBytesFromBase64().ShouldBe(Encoding.UTF8.GetBytes(input.Content));
                    document.RootElement.GetProperty("projectionKey").GetString().ShouldBe(Identity(KeyFamily.SourceArtifact, unit));
                    JsonElement storedRevision = document.RootElement.GetProperty("revision");
                    storedRevision.GetProperty("sourceVersion").GetInt64().ShouldBe(revision.SourceVersion);
                    storedRevision.GetProperty("schemaGeneration").GetInt32().ShouldBe(revision.SchemaGeneration);
                    storedRevision.GetProperty("embeddingConfigurationEpoch").GetInt32().ShouldBe(revision.EmbeddingConfigurationEpoch);
                }

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(adapter));
        }

        string Identity(KeyFamily family, string id) => ProjectionDocumentKey.Build(
            family.Tag, tenant, caseId, id, revision.SchemaGeneration, revision.EmbeddingConfigurationEpoch).ShouldNotBeNull();

        async Task AssertHashAsync(string key, KeyFamily family, string id, string field, RedisValue value, string suffix = "")
        {
            RedisValue[] row = await database.HashGetAsync(key, [field, "projectionSourceVersion", "projectionKey"]);
            if (absent)
            {
                (await database.KeyExistsAsync(key)).ShouldBeFalse();
                row.ShouldAllBe(part => part.IsNull);
                return;
            }

            row[0].ShouldBe(value);
            long.Parse(row[1].ToString(), CultureInfo.InvariantCulture).ShouldBe(revision.SourceVersion);
            row[2].ToString().ShouldBe(Identity(family, id) + suffix);
        }
    }
}
