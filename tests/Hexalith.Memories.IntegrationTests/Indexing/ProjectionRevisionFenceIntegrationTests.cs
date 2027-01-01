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

using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Contracts.V1.DerivedStores;
using Hexalith.Memories.IntegrationTests.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Microsoft.AspNetCore.DataProtection;
using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Activities.Restore;
using Hexalith.Memories.Server.Adapters.FalkorDb;
using Hexalith.Memories.Server.Adapters.Redis;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Cases;
using Hexalith.Memories.Server.Consistency;
using Hexalith.Memories.Server.DerivedStores;
using Hexalith.Memories.Server.Graph;
using Hexalith.Memories.Server.Identifiers;
using Hexalith.Memories.Server.Hosting;
using Microsoft.Extensions.Time.Testing;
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
public sealed class ProjectionRevisionFenceIntegrationTests(RedisStackFixture redis, DaprStateSidecarFixture sidecar, FalkorDbFixture graph)
    : IClassFixture<DaprStateSidecarFixture>, IClassFixture<FalkorDbFixture>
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
            // Reproduce a historical conflicting owner that current compatibility writes reject.
            await tenantGraph.QueryAsync("MATCH (c:Case {id:$case}), (m:MemoryUnit {id:$id}) CREATE (c)-[:CONTAINS]->(m)",
                new Dictionary<string, object> { ["case"] = obsoleteCase, ["id"] = unit });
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
            var merger = new GraphNodeMerger(
                new RedisConsistencyDocumentStoreAdapter(redis.Connection),
                new FalkorDbConsistencyGraphStoreAdapter(graph.Connection, _graphQueries, redis.Connection),
                NullLogger<GraphNodeMerger>.Instance);
            InvalidOperationException refused = await Should.ThrowAsync<InvalidOperationException>(
                () => merger.ReMergeFromSyntacticAsync(tenant, unit, TestContext.Current.CancellationToken));
            refused.Message.ShouldBe("repair-graph-projection-write-refused");
            await Should.ThrowAsync<RedisServerException>(() => RemoveAsync(null));
            (await database.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
            (await database.HashGetAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit), "caseId")).ToString().ShouldBe(repairCase);
            // Remove the deliberately conflicting fixture before continuing the successful erasure path.
            await database.KeyDeleteAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit));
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
        await db.StringSetAsync(SourcePublicationVisibility.Tombstone(tenant, unit), "case:" + caseId);
        await Should.ThrowAsync<RedisServerException>(() => RedisProjectionFence.DeleteAllPairsAsync(db, tenant, caseId, unit, []));
        (await db.HashGetAsync(foreign, "content")).ToString().ShouldBe("foreign");
        (await db.KeyExistsAsync(address)).ShouldBeTrue();
        (await db.KeyExistsAsync(guard)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("syntactic", "spv1", null)]
    [InlineData("vector", "nlvv1", "nl")]
    [InlineData("derived", "sav1", null)]
    public async Task SingleDocumentCompensationRequiresExactInventoryAndOwner(string adapter, string tag, string? axis)
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        var family = KeyFamilyRegistry.Default.Find(tag).ShouldNotBeNull();
        var revision = new ProjectionRevision(9, 1, 1);
        string guard = RedisProjectionFence.GuardKey(tenant, caseId, unit, revision, family);
        string address = RedisProjectionFence.DocumentRoot(tenant, caseId, unit, revision, family);
        string publication = SourcePublicationVisibility.Keys(tenant, unit);
        Task<bool> CompensateAsync() => RedisProjectionFence.CompensateAsync(db, tenant, caseId, unit, revision, family, publication);
        Provision(adapter, tenant);
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        await WriteAsync(adapter, Input(tenant, caseId, unit, revision, "original"), unit, 1, axis);
        List<string> sets = [guard + ":documents", RedisProjectionFence.UnitInventory(tenant, unit), TenantIngestionOwnership.Key(tenant)];
        if (adapter != "derived") { sets.Add(publication); }
        foreach (string set in sets)
        {
            (await db.SetRemoveAsync(set, address)).ShouldBeTrue();
            await Should.ThrowAsync<RedisServerException>(() => CompensateAsync());
            (await db.KeyExistsAsync(address)).ShouldBeTrue();
            (await db.HashGetAsync(guard, "compensated")).ToString().ShouldBe("0");
            await db.SetAddAsync(set, address);
        }

        await db.HashSetAsync(guard, "tenantId", NewTenant());
        await Should.ThrowAsync<RedisServerException>(() => CompensateAsync());
        await db.HashSetAsync(guard, "tenantId", tenant);
        (await CompensateAsync()).ShouldBeTrue();
        (await CompensateAsync()).ShouldBeFalse();
        (await db.KeyExistsAsync(address)).ShouldBeFalse();
        (await db.HashGetAsync(guard, "sourceVersion")).ToString().ShouldBe("9");
        await WriteAsync(adapter, Input(tenant, caseId, unit, new(8, 1, 1), "stale"), unit, 1, axis);
        (await db.KeyExistsAsync(address)).ShouldBeFalse();
        await WriteAsync(adapter, Input(tenant, caseId, unit, new(10, 1, 1), "newer"), unit, 1, axis);
        (await CompensateAsync()).ShouldBeFalse();
        (await db.KeyExistsAsync(address)).ShouldBeTrue();
        (await db.HashGetAsync(guard, "sourceVersion")).ToString().ShouldBe("10");
    }

    [Theory]
    [InlineData("syntactic", "spv1", null)]
    [InlineData("vector", "rvv1", "chunks")]
    [InlineData("vector", "nlvv1", "nl")]
    [InlineData("derived", "sav1", null)]
    public async Task TerminalErasureRequiresIndependentCompleteSiblingInventory(string adapter, string tag, string? axis)
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        var family = KeyFamilyRegistry.Default.Find(tag).ShouldNotBeNull();
        var revision = new ProjectionRevision(9, 2, 1);
        string guard = RedisProjectionFence.GuardKey(tenant, caseId, unit, revision, family);
        string sibling = RedisProjectionFence.DocumentRoot(tenant, caseId, unit, revision, family) + (axis == "chunks" ? ":1" : "");
        string initial = RedisProjectionFence.DocumentRoot(tenant, caseId, unit, new(9, 1, 1), family) + (axis == "chunks" ? ":1" : "");
        string inventory = RedisProjectionFence.UnitInventory(tenant, unit);
        string registry = TenantIngestionOwnership.Key(tenant);
        var delete = new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, _graphQueries, workflowClient: Substitute.For<IDaprWorkflowClient>());
        Task<bool> DeleteAsync() => delete.RunAsync(null!, new(tenant, caseId, unit, []));
        Provision(adapter, tenant);
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        await WriteAsync(adapter, Input(tenant, caseId, unit, new(9, 1, 1), "initial"), unit, 2, axis);
        await WriteAsync(adapter, Input(tenant, caseId, unit, revision, "sibling"), unit, 2, axis);
        RedisValue[] members = await db.SetMembersAsync(inventory);
        (await db.KeyDeleteAsync(inventory)).ShouldBeTrue();
        await Should.ThrowAsync<RedisServerException>(DeleteAsync);
        (await db.KeyExistsAsync(initial)).ShouldBeTrue();
        (await db.KeyExistsAsync(sibling)).ShouldBeTrue();
        await db.SetAddAsync(inventory, members);
        foreach (string set in new[] { guard + ":documents", inventory, registry })
        {
            (await db.SetRemoveAsync(set, sibling)).ShouldBeTrue();
            await Should.ThrowAsync<RedisServerException>(DeleteAsync);
            (await db.KeyExistsAsync(initial)).ShouldBeTrue();
            (await db.KeyExistsAsync(sibling)).ShouldBeTrue();
            (await db.HashGetAsync(guard, "sourceVersion")).ToString().ShouldBe("9");
            await db.SetAddAsync(set, sibling);
        }

        (await DeleteAsync()).ShouldBeTrue();
        (await DeleteAsync()).ShouldBeTrue();
        (await db.KeyExistsAsync(initial)).ShouldBeFalse();
        (await db.KeyExistsAsync(sibling)).ShouldBeFalse();
        (await db.KeyExistsAsync(guard)).ShouldBeFalse();
        (await db.KeyExistsAsync(inventory)).ShouldBeFalse();
        (await db.SetContainsAsync(registry, sibling)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("guard")]
    [InlineData("unit")]
    [InlineData("publication")]
    [InlineData("all")]
    public async Task MissingRawChunkMembershipRefusesReplacementWithoutMixingVersions(string missing)
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        var revision = new ProjectionRevision(9, 1, 1);
        string guard = RedisProjectionFence.GuardKey(tenant, caseId, unit, revision, KeyFamily.RawVector);
        string first = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, unit, 0);
        string last = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, unit, 1);
        Provision("vector", tenant);
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        await WriteAsync("vector", Input(tenant, caseId, unit, revision, "original"), unit, 2, "chunks");
        Task<bool> CompensateAsync() => RedisProjectionFence.CompensateAsync(
            db, tenant, caseId, unit, revision, KeyFamily.RawVector, SourcePublicationVisibility.Keys(tenant, unit));
        if (missing is "guard" or "all") { await db.SetRemoveAsync(guard + ":documents", last); }
        if (missing is "unit" or "all") { await db.SetRemoveAsync(RedisProjectionFence.UnitInventory(tenant, unit), last); }
        if (missing is "publication" or "all") { await db.SetRemoveAsync(SourcePublicationVisibility.Keys(tenant, unit), last); }
        await Should.ThrowAsync<RedisServerException>(() => CompensateAsync());
        (await db.HashGetAsync(guard, "compensated")).ToString().ShouldBe("0");
        await Should.ThrowAsync<InvalidOperationException>(() =>
            WriteAsync("vector", Input(tenant, caseId, unit, new(10, 1, 1), "replacement"), unit, 1, "chunks"));
        (await db.HashGetAsync(guard, "sourceVersion")).ToString().ShouldBe("9");
        foreach (string key in new[] { first, last })
        {
            (await db.HashGetAsync(key, "chunkText")).ToString().ShouldBe("original");
            (await db.HashGetAsync(key, RedisProjectionFence.SourceVersionField)).ToString().ShouldBe("9");
        }

        // Simulate a partially compensated older snapshot with a live orphan still in the unit inventory.
        await db.HashSetAsync(guard, "compensated", "1");
        await db.KeyDeleteAsync(guard + ":documents");
        await db.SetAddAsync(RedisProjectionFence.UnitInventory(tenant, unit), last);
        await Should.ThrowAsync<InvalidOperationException>(() =>
            WriteAsync("vector", Input(tenant, caseId, unit, new(10, 1, 1), "replacement"), unit, 1, "chunks"));
        (await db.HashGetAsync(last, "chunkText")).ToString().ShouldBe("original");

        await db.HashSetAsync(guard, "compensated", "0");
        await db.SetAddAsync(guard + ":documents", [first, last]);
        await db.SetAddAsync(SourcePublicationVisibility.Keys(tenant, unit), last);
        (await CompensateAsync()).ShouldBeTrue();
        (await CompensateAsync()).ShouldBeFalse();
        (await db.KeyExistsAsync(last)).ShouldBeFalse();
        await WriteAsync("vector", Input(tenant, caseId, unit, new(10, 1, 1), "replacement"), unit, 1, "chunks");
        (await db.HashGetAsync(first, "chunkText")).ToString().ShouldBe("replacement");
        (await db.KeyExistsAsync(last)).ShouldBeFalse();
    }

    /// <summary>Queued work supplies independent case ownership even when all other evidence is a graph stub.</summary>
    [Theory]
    [InlineData(false, false, false, "foreign")]
    [InlineData(false, false, true, "foreign")]
    [InlineData(false, true, false, "foreign")]
    [InlineData(false, true, true, "foreign")]
    [InlineData(true, false, false, "foreign")]
    [InlineData(true, false, true, "foreign")]
    [InlineData(true, true, false, "foreign")]
    [InlineData(true, true, true, "foreign")]
    [InlineData(false, false, true, "missing")]
    [InlineData(false, true, false, "unsupported")]
    [InlineData(true, true, false, "unproved")]
    [InlineData(true, false, true, "unsupported")]
    [InlineData(false, false, false, "valid")]
    [InlineData(false, true, true, "valid")]
    [InlineData(true, true, false, "valid")]
    [InlineData(true, false, true, "valid")]
    public async Task RetryEvidenceMustMatchGraphStubBeforeTerminalCleanup(bool unscheduled, bool legacy, bool dead, string mode)
    {
        string tenant = NewTenant();
        string control = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        string dependent = CaseAndMemoryUnitIdIssuer.Issue();
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        var parameters = new Dictionary<string, object> { ["unit"] = unit };
        await WriteAsync("graph", Input(tenant, caseId, dependent, new(3, 1, 1), "child") with { CausationId = unit }, dependent, 1);
        var registration = unscheduled ? await UnscheduledAsync(tenant, caseId, unit) : default;
        string queue = dead ? FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant) : FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = dead ? FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant) : FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        var retry = new FailedNaturalLanguageEmbeddingRecord(tenant, unit, "retained", "event", null,
            mode == "foreign" ? CaseAndMemoryUnitIdIssuer.Issue() : caseId, "provider", "model", 1, 1, 0)
        { Revision = mode == "unsupported" ? new(2, 1, 2) : null };
        string json = FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(retry);
        if (mode == "unproved") { json = json.Insert(1, "\"unknown\":1,"); }
        string member = legacy ? json : unit;
        await db.SortedSetAddAsync(queue, member, 19);
        if (!legacy && mode != "missing") { await db.HashSetAsync(payloads, unit, json); }

        var foreign = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var survivor = retry with { TenantId = control, Revision = null };
        await foreign.EnqueueAsync(survivor, token);
        var workflows = Substitute.For<IDaprWorkflowClient>();
        if (!unscheduled)
        {
            db.FT().Create(IndexSchemaDefinitions.GetSyntacticIndexName(tenant), IndexSchemaDefinitions.CreateSyntacticParams(tenant),
                IndexSchemaDefinitions.CreateSyntacticSchema());
            await db.HashSetAsync(tenant + ":case:" + caseId, "name", "test");
            var commands = Substitute.For<IMemoriesCommandStore>();
            var schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
            var service = new CaseService(redis.Connection, graph.Connection, _graphQueries,
                new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
                Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, commands, schedules);
            bool valid = mode == "valid";
            (await service.DeleteMemoryUnitAsync(tenant, caseId, unit, token)).ShouldBe(valid);
            (await service.DeleteCaseAsync(tenant, caseId, token)).ShouldBe(valid);
            commands.ReceivedCalls().Count().ShouldBe(valid ? 2 : 0);
            schedules.ReceivedCalls().Count().ShouldBe(valid ? 2 : 0);
        }
        Task DeleteAsync() => unscheduled
            ? new SourceInventoryFailureReconciler(redis.Connection, graph.Connection, _graphQueries, Substitute.For<IWorkflowPayloadStore>(),
                registration.Store!, workflows).ReconcileAsync(tenant, registration.Source!, registration.Entry!, token)
            : new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, _graphQueries, workflowClient: workflows)
                .RunAsync(null!, new(tenant, caseId, unit, []));
        const string edge = "MATCH (m:MemoryUnit {id:$unit})-[:CAUSED_BY]->(n) RETURN n.content AS content";
        if (mode == "valid")
        {
            await DeleteAsync();
            (await target.QueryAsync(edge, parameters)).ShouldBeEmpty();
            (await db.SortedSetScoreAsync(queue, member)).ShouldBeNull();
            (await db.HashGetAsync(payloads, unit)).HasValue.ShouldBeFalse();
            (await db.StringGetAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ToString().ShouldBe("case:" + caseId);
        }
        else
        {
            await Should.ThrowAsync<InvalidOperationException>(DeleteAsync);
            (await target.QueryAsync(edge, parameters)).Single().GetValue<string>("content").ShouldBe("child");
            (await target.QueryAsync("MATCH (t:MemoryUnitTombstone {id:$unit}) RETURN t.id", parameters)).ShouldBeEmpty();
            (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
            (await db.SortedSetScoreAsync(queue, member)).ShouldBe(19d);
            ((string?)await db.HashGetAsync(payloads, unit)).ShouldBe(legacy || mode == "missing" ? null : json);
            if (unscheduled)
            {
                (await registration.Store!.ReadAsync(tenant, registration.Source!, null, 100, token)).Entries.Single().ShouldBe(registration.Entry);
            }
        }
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(control), unit)).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(survivor));
        (await db.SortedSetScoreAsync(FailedNaturalLanguageEmbeddingRegistry.LiveKey(control), unit)).ShouldBe(1d);
    }

    /// <summary>Unscheduled reconciliation requires the exact source proof and the graph owner's case.</summary>
    [Theory]
    [InlineData("matching")]
    [InlineData("lost-reply")]
    [InlineData("sibling")]
    [InlineData("redis-fence")]
    [InlineData("graph-fence")]
    [InlineData("output")]
    [InlineData("changed-proof")]
    [InlineData("materialized")]
    [InlineData("historical")]
    [InlineData("projection-fence")]
    public async Task UnscheduledCleanupPreservesConflictingOwnersAndRetriesLostReplies(string mode)
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        string other = CaseAndMemoryUnitIdIssuer.Issue();
        var token = TestContext.Current.CancellationToken;
        var db = redis.Connection.GetDatabase();
        string dependent = CaseAndMemoryUnitIdIssuer.Issue();
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        var parameters = new Dictionary<string, object> { ["unit"] = unit, ["other"] = other };
        var (store, entry, source) = await UnscheduledAsync(tenant, caseId, unit);
        await WriteAsync("graph", Input(tenant, mode == "sibling" ? other : caseId, dependent, new(3, 2, 1), "child")
            with { CausationId = unit }, dependent, 1);
        string tombstone = SourcePublicationVisibility.Tombstone(tenant, unit);
        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        if (mode is "materialized" or "projection-fence")
        {
            var revision = new ProjectionRevision(4, 1, 1);
            await WriteAsync("graph", Input(tenant, caseId, unit, revision, "retained"), unit, 1);
            if (mode == "projection-fence")
            {
                var compensation = _graphQueries.BuildCompensateProjection(tenant, caseId, unit, revision);
                await target.QueryAsync(compensation.Query, compensation.Parameters);
            }
        }
        if (mode == "historical")
        {
            parameters["caseId"] = caseId;
            await target.QueryAsync("CREATE (:MemoryUnit {id:$unit,caseId:$caseId,isStub:true})", parameters);
        }
        if (mode == "redis-fence") { await db.StringSetAsync(tombstone, "case:" + other); }
        if (mode == "graph-fence") { await target.QueryAsync("CREATE (:MemoryUnitTombstone {id:$unit,caseId:$other})", parameters); }
        if (mode == "output") { await db.HashSetAsync(syntax, [new("caseId", caseId), new("content", "retained")]); }

        Task DeleteAsync() => new SourceInventoryFailureReconciler(redis.Connection, graph.Connection, _graphQueries,
            Substitute.For<IWorkflowPayloadStore>(), store, Substitute.For<IDaprWorkflowClient>())
            .ReconcileAsync(tenant, source, mode == "changed-proof" ? entry with { CaseId = other } : entry, token);
        const string edge = "MATCH (m:MemoryUnitProjection {id:$unit})-[:CAUSED_BY]->(n) RETURN n.content AS content";
        const string marker = "MATCH (t:MemoryUnitTombstone {id:$unit}) RETURN t.caseId AS owner";
        if (mode is "matching" or "lost-reply")
        {
            if (mode == "lost-reply")
            {
                // A failed receipt after the native erase leaves the closed entry available for another replica.
                var intercepted = RetryDatabaseInterception.Create(db, (script, _) => script.Contains(">= 1024", StringComparison.Ordinal),
                    () => Task.FromException(new TimeoutException()));
                var connection = Substitute.For<IConnectionMultiplexer>();
                connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
                var failing = new SourceInventoryStore(connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "lost"));
                await Should.ThrowAsync<TimeoutException>(() => new SourceInventoryFailureReconciler(redis.Connection, graph.Connection, _graphQueries,
                    Substitute.For<IWorkflowPayloadStore>(), failing, Substitute.For<IDaprWorkflowClient>()).ReconcileAsync(tenant, source, entry, token));
                (await target.QueryAsync(edge, parameters)).ShouldBeEmpty();
                (await store.ReadAsync(tenant, source, null, 100, token)).Entries.Single().ShouldBe(entry);
            }

            await DeleteAsync();
            await DeleteAsync(); // Lost inventory acknowledgement replays the original entry.
            (await target.QueryAsync(edge, parameters)).ShouldBeEmpty();
            (await target.QueryAsync(marker, parameters)).Single().GetValue<string>("owner").ShouldBe(caseId);
            (await db.StringGetAsync(tombstone)).ToString().ShouldBe("case:" + caseId);
            (await store.ReadAsync(tenant, source, null, 100, token)).Entries.Single().TerminalVerified.ShouldBeTrue();
        }
        else
        {
            if (mode is "redis-fence" or "output") { await Should.ThrowAsync<RedisServerException>(DeleteAsync); }
            else { await Should.ThrowAsync<InvalidOperationException>(DeleteAsync); }
            (await target.QueryAsync(edge, parameters)).Single().GetValue<string>("content").ShouldBe("child");
            if (mode == "materialized")
            {
                (await target.QueryAsync("MATCH (m:MemoryUnit {id:$unit}) RETURN m.content AS content", parameters))
                    .Single().GetValue<string>("content").ShouldBe("retained");
            }
            if (mode == "projection-fence")
            {
                (await target.QueryAsync("MATCH (m:MemoryUnitProjectionFence {id:$unit}) RETURN m.id", parameters)).Count.ShouldBe(1);
            }
            (await target.QueryAsync(marker, parameters)).SingleOrDefault()?.GetValue<string>("owner").ShouldBe(mode == "graph-fence" ? other : null);
            ((string?)await db.StringGetAsync(tombstone)).ShouldBe(mode == "redis-fence" ? "case:" + other : null);
            ((string?)await db.HashGetAsync(syntax, "content")).ShouldBe(mode == "output" ? "retained" : null);
            (await store.ReadAsync(tenant, source, null, 100, token)).Entries.Single().ShouldBe(entry);
        }
    }

    private async Task<(SourceInventoryStore Store, SourceInventoryEntry Entry, string Source)> UnscheduledAsync(string tenant, string caseId, string unit)
    {
        var token = TestContext.Current.CancellationToken;
        var settings = Options.Create(new IngestionSettings
        {
            OwnershipGeneration = Guid.NewGuid().ToString("N"),
            OwnershipWriterExclusionEvidenceId = "owned-disposable-writers-excluded",
        });
        var input = new IngestionInput
        {
            TenantId = tenant, CaseId = caseId, SourceUri = "https://synthetic.invalid/never-scheduled",
            ContentType = "text/plain", SourceType = SourceType.Url, IngestedBy = "fixture",
        };
        var store = new SourceInventoryStore(redis.Connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "unscheduled"), settings);
        await store.AdmitAsync(unit, input, token, ownershipGeneration: settings.Value.OwnershipGeneration);
        await store.SetSchedulingAsync(tenant, input.SourceUri, unit, "Unscheduled", token);
        await store.FenceAsync(tenant, input.SourceUri, true, token);
        return (store, (await store.ReadAsync(tenant, input.SourceUri, null, 100, token)).Entries.Single(), input.SourceUri);
    }

    /// <summary>Compatibility cleanup may retain a revision-owned relationship, but cannot confer stub provenance.</summary>
    [Theory]
    [InlineData("stub")]
    [InlineData("legacy")]
    [InlineData("materialized")]
    [InlineData("compensated")]
    public async Task CompatibilityCleanupRetainsOnlyPositiveStubEvidence(string mode)
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        string dependent = CaseAndMemoryUnitIdIssuer.Issue();
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        var parameters = new Dictionary<string, object> { ["id"] = unit, ["case"] = caseId };
        if (mode == "legacy")
        {
            await target.QueryAsync("CREATE (:MemoryUnit {id:$id,caseId:$case,isStub:true,stubCreatedAt:1})", parameters);
        }

        var revision = new ProjectionRevision(3, 1, 1);
        await WriteAsync("graph", Input(tenant, caseId, dependent, revision, "child") with { CausationId = unit }, dependent, 1);
        if (mode == "materialized")
        {
            var (merge, args) = _graphQueries.BuildMergeMemoryUnitNode(unit, caseId, "real", "hash", "urn:test", SourceType.File,
                "model", 3, "test", DateTimeOffset.UnixEpoch, "{}");
            await target.QueryAsync(merge, args);
        }
        else if (mode == "compensated")
        {
            await WriteAsync("graph", Input(tenant, caseId, unit, revision, "materialized"), unit, 1);
            var (compensate, args) = _graphQueries.BuildCompensateProjection(tenant, caseId, unit, revision);
            await target.QueryAsync(compensate, args);
        }

        var (cleanup, values) = _graphQueries.BuildDeleteMemoryUnitNode(unit);
        await target.QueryAsync(cleanup, values);
        const string edge = "MATCH (m:MemoryUnit {id:$id})-[r:CAUSED_BY]->(n) WHERE r.projectionKey IS NOT NULL RETURN n.content AS content";
        (await target.QueryAsync(edge, parameters)).Single().GetValue<string>("content").ShouldBe("child");
        var deletion = new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, _graphQueries, workflowClient: Substitute.For<IDaprWorkflowClient>());
        Task<bool> DeleteAsync() => deletion.RunAsync(null!, new(tenant, caseId, unit, []));
        if (mode == "stub")
        {
            (await DeleteAsync()).ShouldBeTrue();
            (await DeleteAsync()).ShouldBeTrue();
            (await target.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.id", parameters)).ShouldBeEmpty();
        }
        else
        {
            (await Should.ThrowAsync<InvalidOperationException>(DeleteAsync)).Message.ShouldBe("source-publication-legacy-owner-reconciliation-required");
            (await target.QueryAsync(edge, parameters)).Count.ShouldBe(1);
        }

        (await redis.Connection.GetDatabase().KeyExistsAsync(SourcePublicationVisibility.KeyProvenance(tenant, unit))).ShouldBeFalse();
    }

    [Theory]
    [InlineData("history")]
    [InlineData("legacy")]
    [InlineData("clean")]
    public async Task StubOnlyDeletionRequiresPositiveProjectionProofAndNoRedisHistory(string mode)
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        string dependent = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        var parameters = new Dictionary<string, object> { ["id"] = unit, ["case"] = caseId };
        if (mode == "legacy")
        {
            await target.QueryAsync("CREATE (:MemoryUnit {id:$id,caseId:$case,isStub:true})", parameters);
        }
        else
        {
            var input = Input(tenant, caseId, dependent, new(1, 1, 1), "dependent") with { CausationId = unit };
            await WriteAsync("graph", input, dependent, 1);
        }

        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        if (mode == "history")
        {
            await db.HashSetAsync(syntax, [new("id", unit), new("caseId", caseId), new("content", "unreconciled")]);
        }
        var activity = new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, _graphQueries, workflowClient: Substitute.For<IDaprWorkflowClient>());
        Task<bool> DeleteAsync() => activity.RunAsync(null!, new(tenant, caseId, unit, []));
        if (mode == "clean")
        {
            (await DeleteAsync()).ShouldBeTrue();
            (await DeleteAsync()).ShouldBeTrue();
            (await target.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.id", parameters)).ShouldBeEmpty();
            (await target.QueryAsync("MATCH (m:MemoryUnit) RETURN m.content AS content")).Single().GetValue<string>("content").ShouldBe("dependent");
        }
        else
        {
            (await Should.ThrowAsync<InvalidOperationException>(DeleteAsync)).Message.ShouldBe("source-publication-legacy-owner-reconciliation-required");
            (await target.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.id", parameters)).Count.ShouldBe(1);
            if (mode == "history") { (await db.HashGetAsync(syntax, "content")).ToString().ShouldBe("unreconciled"); }
        }

        (await db.KeyExistsAsync(SourcePublicationVisibility.KeyProvenance(tenant, unit))).ShouldBeFalse();
    }

    [Theory]
    [InlineData("syntax")]
    [InlineData("vector")]
    [InlineData("graph")]
    public async Task MissingLegacyCaseCannotAuthorizeTerminalDeletion(string backend)
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        var activity = new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, _graphQueries, workflowClient: Substitute.For<IDaprWorkflowClient>());
        Task<bool> DeleteAsync() => activity.RunAsync(null!, new(tenant, caseId, unit, []));
        if (backend == "graph")
        {
            await target.QueryAsync("CREATE (:MemoryUnit {id:$id})", new Dictionary<string, object> { ["id"] = unit });
            await Should.ThrowAsync<InvalidOperationException>(DeleteAsync);
            (await target.QueryAsync("MATCH (m:MemoryUnit) RETURN m.id")).Count.ShouldBe(1);
        }
        else
        {
            string key = backend == "syntax" ? IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit) : IndexSchemaDefinitions.BuildSemanticKey(tenant, unit);
            await db.HashSetAsync(key, [new("tenantId", tenant), new("memoryUnitId", unit), new("content", "legacy")]);
            await Should.ThrowAsync<RedisServerException>(DeleteAsync);
            (await db.HashGetAsync(key, "content")).ToString().ShouldBe("legacy");
        }
        (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
    }

    /// <summary>Recheck same-case graph state inside the native commands after a clean observation.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnscheduledGraphMutationRefusesInterveningMaterialization(bool beforeFence)
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        var initial = _graphQueries.BuildCheckUnitErasure(caseId, unit, !beforeFence, unscheduled: true);
        (await target.QueryAsync(initial.Query, initial.Parameters)).Count.ShouldBe(1);
        await target.QueryAsync("CREATE (:MemoryUnit {id:$id,caseId:$caseId,content:'retained'})", initial.Parameters);
        var command = beforeFence ? _graphQueries.BuildCheckUnitErasure(caseId, unit, true, unscheduled: true)
            : _graphQueries.BuildEraseUnitProjections(caseId, unit, unscheduled: true);
        (await target.QueryAsync(command.Query, command.Parameters)).ShouldBeEmpty();
        (await target.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.content AS content", command.Parameters))
            .Single().GetValue<string>("content").ShouldBe("retained");
        (await target.QueryAsync("MATCH (t:MemoryUnitTombstone {id:$id}) RETURN t.id", command.Parameters)).Count.ShouldBe(beforeFence ? 0 : 1);
    }

    [Fact]
    public async Task FinalErasureCommandsRejectAChangedCaseEvenWithBothFencesInstalled()
    {
        string tenant = NewTenant();
        string unit = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue();
        string other = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        var input = Input(tenant, caseId, unit, new(3, 1, 1), "original");
        Provision("syntactic", tenant);
        await WriteAsync("syntactic", input, unit, 1);
        await WriteAsync("graph", input, unit, 1);
        await RedisProjectionFence.VerifyInventoryAsync(db, tenant, caseId, unit, installFence: true);
        var (fence, parameters) = _graphQueries.BuildCheckUnitErasure(caseId, unit, true);
        (await target.QueryAsync(fence, parameters)).Count.ShouldBe(1);
        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        await db.HashSetAsync(syntax, "caseId", other);
        await target.QueryAsync("CREATE (:MemoryUnitProjection {id:$id,caseId:$case,content:'changed'})",
            new Dictionary<string, object> { ["id"] = unit, ["case"] = other });

        await Should.ThrowAsync<RedisServerException>(() => RedisProjectionFence.DeleteAllPairsAsync(db, tenant, caseId, unit, []));
        var (erase, args) = _graphQueries.BuildEraseUnitProjections(caseId, unit);
        (await target.QueryAsync(erase, args)).ShouldBeEmpty();
        (await db.HashGetAsync(syntax, "caseId")).ToString().ShouldBe(other);
        (await target.QueryAsync("MATCH (m {id:$id}) WHERE m.content IS NOT NULL RETURN m.content AS content", args))
            .Select(row => row.GetValue<string>("content")).ShouldBe(["changed", "original"], ignoreOrder: true);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    public async Task OnlyProvenReferencesYieldToTheCommittedGraphOwner(int schema, int epoch)
    {
        string tenant = NewTenant(), control = NewTenant();
        string owner = CaseAndMemoryUnitIdIssuer.Issue(), foreign = CaseAndMemoryUnitIdIssuer.Issue();
        string unit = CaseAndMemoryUnitIdIssuer.Issue(), dependent = CaseAndMemoryUnitIdIssuer.Issue();
        var revision = new ProjectionRevision(7, schema, epoch);
        var child = Input(tenant, foreign, dependent, revision, "child") with { CausationId = unit, CorrelationId = unit };
        var producer = Input(tenant, owner, unit, revision, "producer") with { CausationId = null };
        await WriteAsync("graph", child, dependent, 1);
        await WriteAsync("graph", child with { TenantId = control }, dependent, 1);
        var graphs = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var ids = new Dictionary<string, object> { ["unit"] = unit, ["dependent"] = dependent };
        const string edges = "MATCH (m {id:$unit})-[r]->(d {id:$dependent}) RETURN type(r) AS edge";
        async Task<string[]> EdgesAsync(string graphId) => (await graphs.SelectGraph(graphId).QueryAsync(edges, ids))
            .Select(row => row.GetValue<string>("edge")).Order(StringComparer.Ordinal).ToArray();
        (await EdgesAsync(tenant)).ShouldBe(["CAUSED_BY", "CORRELATED_WITH"]);
        await WriteAsync("graph", producer, unit, 1);
        await WriteAsync("graph", child with { Revision = revision with { SourceVersion = 8 } }, dependent, 1);
        (await EdgesAsync(tenant)).ShouldBeEmpty();
        (await EdgesAsync(control)).ShouldBe(["CAUSED_BY", "CORRELATED_WITH"]);
        await Should.ThrowAsync<InvalidOperationException>(() => WriteAsync("graph",
            producer with { CaseId = foreign, Revision = revision with { SourceVersion = 9 } }, unit, 1));
        (await graphs.SelectGraph(tenant).QueryAsync("MATCH (m {id:$unit}) WHERE m.content IS NOT NULL RETURN m.caseId AS owner", ids))
            .Single().GetValue<string>("owner").ShouldBe(owner);
        await graphs.SelectGraph(control).QueryAsync("MATCH (m {id:$unit}) SET m.projectionStub=false", ids);
        await Should.ThrowAsync<InvalidOperationException>(() => WriteAsync("graph", producer with { TenantId = control }, unit, 1));
        (await EdgesAsync(control)).ShouldBe(["CAUSED_BY", "CORRELATED_WITH"]);
    }

    [Theory]
    [InlineData("committed")]
    [InlineData("derived")]
    [InlineData("whole")]
    [InlineData("chunks")]
    [InlineData("nl")]
    public async Task ConflictingOwnerWithoutSyntaxRefusesEveryDeletionBeforeAcceptance(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), target = CaseAndMemoryUnitIdIssuer.Issue();
        string caseId = CaseAndMemoryUnitIdIssuer.Issue(), foreign = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        Provision("syntactic", tenant);
        Provision("vector", tenant);
        await db.HashSetAsync(tenant + ":case:" + caseId, "name", "test");
        await WriteAsync("graph", Input(tenant, caseId, target, new(1, 1, 1), "child") with { CausationId = unit }, target, 1);
        var g = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        await g.QueryAsync("MATCH (a:MemoryUnit {id:$unit}), (m:MemoryUnit {id:$target}) MERGE (a)-[:ANNOTATES]->(m)",
            new Dictionary<string, object> { ["unit"] = unit, ["target"] = target });
        var commands = Substitute.For<IMemoriesCommandStore>();
        var schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var reader = Substitute.For<IAcceptedProjectionRevisionReader>();
        reader.AllowsErasureAsync(tenant, caseId, Arg.Any<string>(), token).Returns(call => mode != "committed" || call.ArgAt<string>(2) != unit);
        var service = new CaseService(redis.Connection, graph.Connection, _graphQueries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, commands, schedules, revisionReader: reader);
        var legacy = Input(tenant, foreign, unit, new(1, 1, 1), "legacy") with { Revision = null };
        string key = mode switch
        {
            "derived" => RedisDerivedStoreService.BuildSourceArtifactKey(tenant, foreign, unit, null),
            "whole" => IndexSchemaDefinitions.BuildSemanticKey(tenant, unit),
            "chunks" => IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, unit, 0),
            _ => IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit),
        };
        if (mode != "committed")
        {
            await WriteAsync(mode == "derived" ? mode : "vector", legacy, unit, 1, mode);
        }
        async Task CheckAsync(bool accepted)
        {
            (await service.DeleteMemoryUnitAsync(tenant, caseId, unit, token)).ShouldBe(accepted);
            (await service.DeleteMemoryUnitAsync(tenant, caseId, target, token)).ShouldBe(accepted);
            (await service.DeleteCaseAsync(tenant, caseId, token)).ShouldBe(accepted);
            commands.ReceivedCalls().Count().ShouldBe(accepted ? 3 : 0);
            schedules.ReceivedCalls().Count().ShouldBe(accepted ? 3 : 0);
        }
        await CheckAsync(false);
        (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
        if (mode == "committed")
        {
            reader.AllowsErasureAsync(tenant, caseId, Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => call.ArgAt<string>(2) != unit);
            var deletion = new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, _graphQueries, revisionReader: reader);
            await Should.ThrowAsync<InvalidOperationException>(() => deletion.RunAsync(null!, new(tenant, caseId, target, [unit])));
            var purge = new DeleteCaseProjectionActivity(redis.Connection, graph.Connection, _graphQueries, revisionReader: reader);
            await Should.ThrowAsync<InvalidOperationException>(() => purge.RunAsync(null!, new(tenant, caseId, [target, unit])));
            (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
            (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, target))).ShouldBeFalse();
            (await db.KeyExistsAsync(tenant + ":case:" + caseId)).ShouldBeTrue();
            reader.AllowsErasureAsync(tenant, caseId, unit, token).Returns(true);
        }
        else if (mode == "derived")
        {
            string bytes = (await db.StringGetAsync(key)).ToString();
            bytes.ShouldContain(foreign);
            await db.StringSetAsync(key, bytes.Replace(foreign, caseId, StringComparison.Ordinal));
        }
        else
        {
            (await db.HashGetAsync(key, "caseId")).ToString().ShouldBe(foreign);
            await db.HashSetAsync(key, "caseId", caseId);
        }
        await CheckAsync(true);
    }

    /// <summary>An interrupted unversioned write must still finish its edges when the node is unchanged.</summary>
    [Fact]
    public async Task CompatibilityGraphRetryFinishesMissingEdgesWithoutChangingTheNode()
    {
        string tenant = NewTenant(), caseId = CaseAndMemoryUnitIdIssuer.Issue(), unit = CaseAndMemoryUnitIdIssuer.Issue();
        IndexInput input = Input(tenant, caseId, unit, new(1, 1, 1), "retry") with { Revision = null };
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        var parameters = new Dictionary<string, object> { ["unit"] = unit, ["case"] = caseId, ["cause"] = input.CausationId! };
        const string count = "MATCH (:Case {id:$case})-[:CONTAINS]->(m:MemoryUnit {id:$unit,content:'retry'})<-[:CAUSED_BY]-(:MemoryUnit {id:$cause}) RETURN count(m) AS n";

        await WriteAsync("graph", input, unit, 1);
        (await target.QueryAsync(count, parameters)).Single().GetValue<long>("n").ShouldBe(1);
        await target.QueryAsync("MATCH (:MemoryUnit {id:$unit})<-[r]-() DELETE r", parameters);
        (await target.QueryAsync(count, parameters)).Single().GetValue<long>("n").ShouldBe(0);
        await WriteAsync("graph", input, unit, 1);
        (await target.QueryAsync(count, parameters)).Single().GetValue<long>("n").ShouldBe(1);
    }

    [Theory]
    [InlineData(EdgeType.CausedBy, false)]
    [InlineData(EdgeType.CorrelatedWith, false)]
    [InlineData(EdgeType.References, false)]
    [InlineData(EdgeType.CausedBy, true)]
    [InlineData(EdgeType.CorrelatedWith, true)]
    [InlineData(EdgeType.References, true)]
    public async Task CompatibilityGraphEdgesVerifyBothEndpointsAcrossNormalAndRestorePaths(EdgeType edgeType, bool restore)
    {
        string tenant = NewTenant(), control = NewTenant();
        string caseA = CaseAndMemoryUnitIdIssuer.Issue(), caseB = CaseAndMemoryUnitIdIssuer.Issue();
        string source = CaseAndMemoryUnitIdIssuer.Issue();
        string foreignChild = CaseAndMemoryUnitIdIssuer.Issue();
        string sameCaseChild = CaseAndMemoryUnitIdIssuer.Issue();
        string revisionedChild = CaseAndMemoryUnitIdIssuer.Issue();
        string tombstonedSource = CaseAndMemoryUnitIdIssuer.Issue();
        string tombstonedTarget = CaseAndMemoryUnitIdIssuer.Issue();
        string siblingOnly = CaseAndMemoryUnitIdIssuer.Issue();
        string edgeLabel = GraphQueryBuilder.ToUpperSnakeCase(edgeType);
        var falkor = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var targetGraph = falkor.SelectGraph(tenant);
        var controlGraph = falkor.SelectGraph(control);

        // Revisioned source in caseA on both tenant and control.
        var sourceInput = Input(tenant, caseA, source, new(3, 1, 1), "revisioned-source") with { CausationId = null };
        await WriteAsync("graph", sourceInput, source, 1);
        await WriteAsync("graph", sourceInput with { TenantId = control }, source, 1);

        // Revisioned child in caseA holding a revision-owned edge from source.
        var revChildInput = Input(tenant, caseA, revisionedChild, new(4, 1, 1), "rev-child") with
        {
            CausationId = edgeType == EdgeType.CausedBy ? source : null,
            CorrelationId = edgeType == EdgeType.CorrelatedWith ? source : null,
        };
        await WriteAsync("graph", revChildInput, revisionedChild, 1);
        await WriteAsync("graph", revChildInput with { TenantId = control }, revisionedChild, 1);

        // Helper to count persisted edges of edgeLabel between two units.
        async Task<long> EdgeCountAsync(NFalkorDB.Graph g, string from, string to)
            => (await g.QueryAsync($"MATCH (:MemoryUnit {{id:$from}})-[r:{edgeLabel}]->(:MemoryUnit {{id:$to}}) RETURN count(r) AS cnt",
                new Dictionary<string, object> { ["from"] = from, ["to"] = to })).Single().GetValue<long>("cnt");

        // 1. Foreign-case compatibility write referencing revisioned source must NOT create a cross-case edge.
        var foreignInput = Input(tenant, caseB, foreignChild, new(1, 1, 1), "foreign-child") with
        {
            Revision = null,
            CausationId = edgeType == EdgeType.CausedBy ? source : null,
            CorrelationId = edgeType == EdgeType.CorrelatedWith ? source : null,
        };
        await WriteAsync("graph", foreignInput, foreignChild, 1);
        (await EdgeCountAsync(targetGraph, source, foreignChild)).ShouldBe(0);

        // Even when stub creation is skipped and native edge write runs directly (normal or restore), cross-case edge is refused.
        var directForeign = restore
            ? _graphQueries.BuildRestoreEdge(source, foreignChild, edgeType, 0.9f, EdgeOrigin.Inferred, DateTimeOffset.UnixEpoch, "reviewer", 0.5f)
            : _graphQueries.BuildMergeEdge(source, foreignChild, edgeType, 0.9f, EdgeOrigin.Explicit);
        var rejected = await targetGraph.QueryAsync(directForeign.Query, directForeign.Parameters);
        rejected.Statistics.PropertiesSet.ShouldBe(0);
        rejected.ShouldBeEmpty();
        (await EdgeCountAsync(targetGraph, source, foreignChild)).ShouldBe(0);

        // 2. Same-case compatibility child referencing revisioned source SUCCEEDS on both normal and restore paths.
        var sameInput = Input(tenant, caseA, sameCaseChild, new(1, 1, 1), "same-child") with
        {
            Revision = null,
            CausationId = !restore && edgeType == EdgeType.CausedBy ? source : null,
            CorrelationId = !restore && edgeType == EdgeType.CorrelatedWith ? source : null,
        };
        await WriteAsync("graph", sameInput, sameCaseChild, 1);
        if (restore)
        {
            var restoreEdge = _graphQueries.BuildRestoreEdge(source, sameCaseChild, edgeType, 0.85f, EdgeOrigin.Explicit, DateTimeOffset.UnixEpoch, null, null);
            (await targetGraph.QueryAsync(restoreEdge.Query, restoreEdge.Parameters)).Statistics.PropertiesSet.ShouldBeGreaterThan(0);
            (await targetGraph.QueryAsync(restoreEdge.Query, restoreEdge.Parameters)).Single().GetValue<long>("applied").ShouldBe(1);
        }
        else if (edgeType == EdgeType.References)
        {
            var mergeRef = _graphQueries.BuildMergeEdge(source, sameCaseChild, EdgeType.References, 0.85f, EdgeOrigin.Explicit);
            (await targetGraph.QueryAsync(mergeRef.Query, mergeRef.Parameters)).Statistics.PropertiesSet.ShouldBeGreaterThan(0);
        }

        (await EdgeCountAsync(targetGraph, source, sameCaseChild)).ShouldBe(1);

        // 3. Revision-owned relationship (or revisioned target for REFERENCES) cannot be overwritten or mutated by compatibility merge or restore edge.
        var hijackRevEdge = restore
            ? _graphQueries.BuildRestoreEdge(source, revisionedChild, edgeType, 0.1f, EdgeOrigin.Inferred, DateTimeOffset.UnixEpoch.AddDays(1), "forger", 0.2f)
            : _graphQueries.BuildMergeEdge(source, revisionedChild, edgeType, 0.1f, EdgeOrigin.Inferred);
        (await targetGraph.QueryAsync(hijackRevEdge.Query, hijackRevEdge.Parameters)).Statistics.PropertiesSet.ShouldBe(0);
        if (edgeType == EdgeType.References)
        {
            (await EdgeCountAsync(targetGraph, source, revisionedChild)).ShouldBe(0);
        }
        else
        {
            var preserved = (await targetGraph.QueryAsync(
                $"MATCH (:MemoryUnit {{id:$from}})-[r:{edgeLabel}]->(:MemoryUnit {{id:$to}}) RETURN r.origin AS origin, r.sourceVersion AS version, r.projectionKey IS NOT NULL AS owned",
                new Dictionary<string, object> { ["from"] = source, ["to"] = revisionedChild })).Single();
            preserved.GetValue<string>("origin").ShouldBe("explicit");
            preserved.GetValue<long>("version").ShouldBe(4);
            preserved.GetValue<bool>("owned").ShouldBeTrue();
        }

        // 4. Tombstone on either source or target blocks compatibility edge creation.
        await WriteAsync("graph", Input(tenant, caseA, tombstonedSource, new(1, 1, 1), "ts") with { Revision = null, CausationId = null }, tombstonedSource, 1);
        await WriteAsync("graph", Input(tenant, caseA, tombstonedTarget, new(1, 1, 1), "tt") with { Revision = null, CausationId = null }, tombstonedTarget, 1);
        await targetGraph.QueryAsync("CREATE (:MemoryUnitTombstone {id:$id, caseId:$case})",
            new Dictionary<string, object> { ["id"] = tombstonedSource, ["case"] = caseA });
        var fromTombstoned = restore
            ? _graphQueries.BuildRestoreEdge(tombstonedSource, sameCaseChild, edgeType, 0.5f, EdgeOrigin.Explicit, DateTimeOffset.UnixEpoch, null, null)
            : _graphQueries.BuildMergeEdge(tombstonedSource, sameCaseChild, edgeType, 0.5f, EdgeOrigin.Explicit);
        (await targetGraph.QueryAsync(fromTombstoned.Query, fromTombstoned.Parameters)).Statistics.PropertiesSet.ShouldBe(0);
        (await EdgeCountAsync(targetGraph, tombstonedSource, sameCaseChild)).ShouldBe(0);

        await targetGraph.QueryAsync("CREATE (:MemoryUnitTombstone {id:$id, caseId:$case})",
            new Dictionary<string, object> { ["id"] = tombstonedTarget, ["case"] = caseA });
        var toTombstoned = restore
            ? _graphQueries.BuildRestoreEdge(source, tombstonedTarget, edgeType, 0.5f, EdgeOrigin.Explicit, DateTimeOffset.UnixEpoch, null, null)
            : _graphQueries.BuildMergeEdge(source, tombstonedTarget, edgeType, 0.5f, EdgeOrigin.Explicit);
        (await targetGraph.QueryAsync(toTombstoned.Query, toTombstoned.Parameters)).Statistics.PropertiesSet.ShouldBe(0);
        (await EdgeCountAsync(targetGraph, source, tombstonedTarget)).ShouldBe(0);

        // 5. Foreign sibling-pair fence blocks compatibility stub and node writes in another case; linked unit cannot move case.
        await WriteAsync("graph", Input(tenant, caseA, siblingOnly, new(2, 2, 1), "sibling-only") with { CausationId = null }, siblingOnly, 1);
        var foreignStub = _graphQueries.BuildMergeStubNode(siblingOnly, DateTimeOffset.UtcNow, caseB);
        await targetGraph.QueryAsync(foreignStub.Query, foreignStub.Parameters);
        (await targetGraph.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["id"] = siblingOnly })).Single().GetValue<long>("cnt").ShouldBe(0);
        var foreignNode = _graphQueries.BuildMergeMemoryUnitNode(siblingOnly, caseB, "hijack", "h", "urn:x", SourceType.File,
            "openai", "model", Dimensions, "test", DateTimeOffset.UnixEpoch, "{}");
        (await targetGraph.QueryAsync(foreignNode.Query, foreignNode.Parameters)).Statistics.PropertiesSet.ShouldBe(0);
        var moveLinked = _graphQueries.BuildMoveUnversionedMemoryUnitCase(sameCaseChild, caseA, caseB);
        (await targetGraph.QueryAsync(moveLinked.Query, moveLinked.Parameters)).ShouldBeEmpty();
        (await targetGraph.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.caseId AS c",
            new Dictionary<string, object> { ["id"] = sameCaseChild })).Single().GetValue<string>("c").ShouldBe(caseA);
        var restoreCrossCase = _graphQueries.BuildRestoreMemoryUnitNode(sameCaseChild, caseB, "cross-case-restore", "h", "urn:x",
            SourceType.File, "openai", "model", Dimensions, "test", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "{}");
        var rejectedNode = await targetGraph.QueryAsync(restoreCrossCase.Query, restoreCrossCase.Parameters);
        rejectedNode.Statistics.PropertiesSet.ShouldBe(0);
        rejectedNode.Single().GetValue<long>("applied").ShouldBe(0);
        (await targetGraph.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.caseId AS owner",
            new Dictionary<string, object> { ["id"] = sameCaseChild })).Single().GetValue<string>("owner").ShouldBe(caseA);

        if (edgeType == EdgeType.References)
        {
            // A pre-existing cross-case REFERENCES edge on a proven stub is removed when the rightful owner projects it.
            string crossRefStub = CaseAndMemoryUnitIdIssuer.Issue();
            var seedStub = _graphQueries.BuildMergeStubNode(crossRefStub, DateTimeOffset.UnixEpoch, caseA);
            await targetGraph.QueryAsync(seedStub.Query, seedStub.Parameters);
            var linkRef = _graphQueries.BuildMergeEdge(sameCaseChild, crossRefStub, EdgeType.References, 0.8f, EdgeOrigin.Explicit);
            (await targetGraph.QueryAsync(linkRef.Query, linkRef.Parameters)).Statistics.PropertiesSet.ShouldBeGreaterThan(0);
            (await EdgeCountAsync(targetGraph, sameCaseChild, crossRefStub)).ShouldBe(1);
            await WriteAsync("graph", Input(tenant, caseB, crossRefStub, new(5, 1, 1), "rightful-owner") with { CausationId = null }, crossRefStub, 1);
            (await EdgeCountAsync(targetGraph, sameCaseChild, crossRefStub)).ShouldBe(0);
        }

        // 6. Control tenant graph with identical IDs remains intact and isolated.
        (await EdgeCountAsync(controlGraph, source, revisionedChild)).ShouldBe(edgeType == EdgeType.References ? 0 : 1);
        (await EdgeCountAsync(controlGraph, source, sameCaseChild)).ShouldBe(0);
        (await EdgeCountAsync(controlGraph, source, foreignChild)).ShouldBe(0);
    }

    [Fact]
    public async Task WriteProjectionGuardsCrossCaseFencesCrossPairStubsAndForeignUnversionedUnits()
    {
        string tenant = NewTenant(), control = NewTenant();
        string caseA = CaseAndMemoryUnitIdIssuer.Issue(), caseB = CaseAndMemoryUnitIdIssuer.Issue();
        var falkor = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var g = falkor.SelectGraph(tenant);
        var cg = falkor.SelectGraph(control);

        // 1. Compensated foreign fence (no node remains, only MemoryUnitProjectionFence in caseA):
        // foreign caseB child referencing it via causation and correlation must NOT create a conflicting stub.
        string compensatedUnit = CaseAndMemoryUnitIdIssuer.Issue();
        await WriteAsync("graph", Input(tenant, caseA, compensatedUnit, new(2, 1, 1), "compensated-a") with { CausationId = null }, compensatedUnit, 1);
        var compCmd = _graphQueries.BuildCompensateProjection(tenant, caseA, compensatedUnit, new(2, 1, 1));
        await g.QueryAsync(compCmd.Query, compCmd.Parameters);
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["id"] = compensatedUnit })).Single().GetValue<long>("cnt").ShouldBe(0);

        string foreignChildInit = CaseAndMemoryUnitIdIssuer.Issue();
        string foreignChildSib = CaseAndMemoryUnitIdIssuer.Issue();
        await WriteAsync("graph", Input(tenant, caseB, foreignChildInit, new(1, 1, 1), "b-init") with { CausationId = compensatedUnit, CorrelationId = compensatedUnit }, foreignChildInit, 1);
        await WriteAsync("graph", Input(tenant, caseB, foreignChildSib, new(1, 2, 1), "b-sib") with { CausationId = compensatedUnit, CorrelationId = compensatedUnit }, foreignChildSib, 1);
        (await g.QueryAsync("MATCH (m {id:$id}) WHERE m:MemoryUnit OR m:MemoryUnitProjection RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["id"] = compensatedUnit })).Single().GetValue<long>("cnt").ShouldBe(0);

        // Same-case child referencing compensatedUnit SUCCEEDS, and rightful caseA UnitErasure succeeds.
        string sameChildComp = CaseAndMemoryUnitIdIssuer.Issue();
        await WriteAsync("graph", Input(tenant, caseA, sameChildComp, new(1, 1, 1), "a-same") with { CausationId = compensatedUnit }, sameChildComp, 1);
        (await g.QueryAsync("MATCH (c:MemoryUnit {id:$u})-[r:CAUSED_BY]->(:MemoryUnit {id:$child}) RETURN c.caseId AS owner",
            new Dictionary<string, object> { ["u"] = compensatedUnit, ["child"] = sameChildComp })).Single().GetValue<string>("owner").ShouldBe(caseA);
        var eraseCheckComp = _graphQueries.BuildCheckUnitErasure(caseA, compensatedUnit, installFence: false);
        (await g.QueryAsync(eraseCheckComp.Query, eraseCheckComp.Parameters)).Count.ShouldBe(1);

        // 2. Cross-pair stub prevention: caseA owns sibling-pair (2,1) unit; caseB initial-pair child must NOT create a :MemoryUnit stub;
        // and caseA owns unversioned :MemoryUnit; caseB sibling-pair (2,1) child must NOT create a :MemoryUnitProjection stub.
        string siblingOwned = CaseAndMemoryUnitIdIssuer.Issue();
        string unversionedOwned = CaseAndMemoryUnitIdIssuer.Issue();
        await WriteAsync("graph", Input(tenant, caseA, siblingOwned, new(3, 2, 1), "sib-a") with { CausationId = null }, siblingOwned, 1);
        await WriteAsync("graph", Input(tenant, caseA, unversionedOwned, new(1, 1, 1), "unv-a") with { Revision = null, CausationId = null }, unversionedOwned, 1);

        string foreignCross1 = CaseAndMemoryUnitIdIssuer.Issue();
        string foreignCross2 = CaseAndMemoryUnitIdIssuer.Issue();
        await WriteAsync("graph", Input(tenant, caseB, foreignCross1, new(1, 1, 1), "b-cross-1") with { CausationId = siblingOwned, CorrelationId = siblingOwned }, foreignCross1, 1);
        await WriteAsync("graph", Input(tenant, caseB, foreignCross2, new(1, 2, 1), "b-cross-2") with { CausationId = unversionedOwned, CorrelationId = unversionedOwned }, foreignCross2, 1);
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["id"] = siblingOwned })).Single().GetValue<long>("cnt").ShouldBe(0);
        (await g.QueryAsync("MATCH (m:MemoryUnitProjection {id:$id}) RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["id"] = unversionedOwned })).Single().GetValue<long>("cnt").ShouldBe(0);
        (await g.QueryAsync(_graphQueries.BuildCheckUnitErasure(caseA, siblingOwned, false).Query,
            _graphQueries.BuildCheckUnitErasure(caseA, siblingOwned, false).Parameters)).Count.ShouldBe(1);
        (await g.QueryAsync(_graphQueries.BuildCheckUnitErasure(caseA, unversionedOwned, false).Query,
            _graphQueries.BuildCheckUnitErasure(caseA, unversionedOwned, false).Parameters)).Count.ShouldBe(1);

        // 3. Sibling-pair write rejects foreign-case unversioned :MemoryUnit, foreign CONTAINS owner, and unscoped :MemoryUnit.
        await Should.ThrowAsync<InvalidOperationException>(() =>
            WriteAsync("graph", Input(tenant, caseB, unversionedOwned, new(1, 2, 1), "hijack-sib") with { CausationId = null }, unversionedOwned, 1));
        (await g.QueryAsync("MATCH (m {id:$id}) WHERE m:MemoryUnitProjection OR m:MemoryUnitProjectionFence RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["id"] = unversionedOwned })).Single().GetValue<long>("cnt").ShouldBe(0);

        string foreignContainsUnit = CaseAndMemoryUnitIdIssuer.Issue();
        await g.QueryAsync("CREATE (:Case {id:$ca})-[:CONTAINS]->(:MemoryUnit {id:$u, caseId:$cb, content:'split'})",
            new Dictionary<string, object> { ["ca"] = caseA, ["cb"] = caseB, ["u"] = foreignContainsUnit });
        await Should.ThrowAsync<InvalidOperationException>(() =>
            WriteAsync("graph", Input(tenant, caseB, foreignContainsUnit, new(1, 2, 1), "hijack-contains") with { CausationId = null }, foreignContainsUnit, 1));

        string unscopedUnit = CaseAndMemoryUnitIdIssuer.Issue();
        await g.QueryAsync("CREATE (:MemoryUnit {id:$u, isStub:true})", new Dictionary<string, object> { ["u"] = unscopedUnit });
        await Should.ThrowAsync<InvalidOperationException>(() =>
            WriteAsync("graph", Input(tenant, caseB, unscopedUnit, new(1, 2, 1), "hijack-unscoped") with { CausationId = null }, unscopedUnit, 1));

        // 4. Valid same-case sibling-pair write over same-case unversioned :MemoryUnit SUCCEEDS, and wrong-tenant control stays isolated.
        await WriteAsync("graph", Input(tenant, caseA, unversionedOwned, new(1, 2, 1), "valid-sib-a") with { CausationId = null }, unversionedOwned, 1);
        (await g.QueryAsync("MATCH (m:MemoryUnitProjection {id:$id, schemaGeneration:2, embeddingConfigurationEpoch:1}) RETURN m.caseId AS c",
            new Dictionary<string, object> { ["id"] = unversionedOwned })).Single().GetValue<string>("c").ShouldBe(caseA);

        await WriteAsync("graph", Input(control, caseB, unversionedOwned, new(1, 2, 1), "control-b") with { CausationId = null }, unversionedOwned, 1);
        (await cg.QueryAsync("MATCH (m:MemoryUnitProjection {id:$id}) RETURN m.caseId AS c",
            new Dictionary<string, object> { ["id"] = unversionedOwned })).Single().GetValue<string>("c").ShouldBe(caseB);
    }

    [Fact]
    public async Task CompatibilityCleanupAndRepairPreserveCompensatedRevisionedStubsAndEdges()
    {
        string tenant = NewTenant(), control = NewTenant();
        string caseA = CaseAndMemoryUnitIdIssuer.Issue();
        string fencedUnit = CaseAndMemoryUnitIdIssuer.Issue();
        string peerUnit = CaseAndMemoryUnitIdIssuer.Issue();
        string unversionedUnit = CaseAndMemoryUnitIdIssuer.Issue();
        var falkor = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var g = falkor.SelectGraph(tenant);
        var cg = falkor.SelectGraph(control);

        // Seed revisioned unit in both tenant and control, link via a non-projectionKey REFERENCES edge, then compensate.
        var rev = new ProjectionRevision(4, 1, 1);
        await WriteAsync("graph", Input(tenant, caseA, fencedUnit, rev, "fenced-body") with { CausationId = null }, fencedUnit, 1);
        await WriteAsync("graph", Input(tenant, caseA, peerUnit, new(1, 1, 1), "peer-body") with { Revision = null, CausationId = null }, peerUnit, 1);
        var refEdge = _graphQueries.BuildMergeEdge(fencedUnit, peerUnit, EdgeType.References, 0.8f, EdgeOrigin.Explicit);
        (await g.QueryAsync(refEdge.Query, refEdge.Parameters)).Statistics.PropertiesSet.ShouldBeGreaterThan(0);

        await WriteAsync("graph", Input(control, caseA, fencedUnit, rev, "control-body") with { CausationId = null }, fencedUnit, 1);

        var compensate = _graphQueries.BuildCompensateProjection(tenant, caseA, fencedUnit, rev);
        await g.QueryAsync(compensate.Query, compensate.Parameters);
        // After compensation with a remaining non-projectionKey edge, sourceVersion is null while MemoryUnitProjectionFence remains.
        var stubBefore = (await g.QueryAsync(
            "MATCH (m:MemoryUnit {id:$id}) RETURN m.isStub AS s, m.sourceVersion IS NULL AS noVer, m.schemaGeneration AS gen",
            new Dictionary<string, object> { ["id"] = fencedUnit })).Single();
        stubBefore.GetValue<bool>("s").ShouldBeTrue();
        stubBefore.GetValue<bool>("noVer").ShouldBeTrue();
        stubBefore.GetValue<long>("gen").ShouldBe(1);

        // 1. Compatibility CleanupGraphActivity (Revision == null) MUST NOT delete the stub, rewrite its properties, or delete its non-projectionKey edge.
        var cleanupActivity = new CleanupGraphActivity(graph.Connection, _graphQueries, NullLogger<CleanupGraphActivity>.Instance);
        await cleanupActivity.RunAsync(null!, new CleanupInput(tenant, fencedUnit));
        var stubAfterCleanup = (await g.QueryAsync(
            "MATCH (m:MemoryUnit {id:$id})-[r:REFERENCES]->(:MemoryUnit {id:$peer}) RETURN m.schemaGeneration AS gen, count(r) AS edges",
            new Dictionary<string, object> { ["id"] = fencedUnit, ["peer"] = peerUnit })).Single();
        stubAfterCleanup.GetValue<long>("gen").ShouldBe(1);
        stubAfterCleanup.GetValue<long>("edges").ShouldBe(1);

        // 2. RepairUnitActivity (RemoveOrphanedGraph) MUST NOT delete or mutate the fenced stub and MUST report convergence failure.
        var inspection = Substitute.For<IConsistencyInspectionService>();
        inspection.InspectAsync(tenant, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                string id = call.ArgAt<string>(1);
                bool present = (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN count(m) AS c",
                    new Dictionary<string, object> { ["id"] = id })).Single().GetValue<long>("c") > 0;
                return new ConsistencyInspectionResult(tenant, id, false, false, present, null, null, null,
                    ConsistencyRepairRecommendation.RemoveOrphanedGraph, DateTimeOffset.UtcNow);
            });
        var repair = new RepairUnitActivity(inspection, Substitute.For<ISemanticIndexer>(), Substitute.For<IGraphNodeMerger>(),
            redis.Connection, graph.Connection, _graphQueries, NullLogger<RepairUnitActivity>.Instance);
        var repairResult = await repair.RunAsync(null!, new(tenant, fencedUnit, ConsistencyRepairRecommendation.RemoveOrphanedGraph));
        repairResult.Succeeded.ShouldBeFalse();
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id})-[r:REFERENCES]->(:MemoryUnit {id:$peer}) RETURN count(r) AS edges",
            new Dictionary<string, object> { ["id"] = fencedUnit, ["peer"] = peerUnit })).Single().GetValue<long>("edges").ShouldBe(1);

        // 3. Valid unversioned control: normal unversioned node IS cleaned up by CleanupGraphActivity and RepairUnitActivity.
        await WriteAsync("graph", Input(tenant, caseA, unversionedUnit, new(1, 1, 1), "unv") with { Revision = null, CausationId = null }, unversionedUnit, 1);
        var repairUnv = await repair.RunAsync(null!, new(tenant, unversionedUnit, ConsistencyRepairRecommendation.RemoveOrphanedGraph));
        repairUnv.Succeeded.ShouldBeTrue();
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["id"] = unversionedUnit })).Single().GetValue<long>("cnt").ShouldBe(0);

        // 4. Valid tombstoned control: legacy unscoped tombstone (caseId IS NULL) permits BuildDeleteMemoryUnitNode to remove the fenced stub and fence.
        await g.QueryAsync("CREATE (:MemoryUnitTombstone {id:$id})", new Dictionary<string, object> { ["id"] = fencedUnit });
        var deleteCmd = _graphQueries.BuildDeleteMemoryUnitNode(fencedUnit);
        await g.QueryAsync(deleteCmd.Query, deleteCmd.Parameters);
        (await g.QueryAsync("MATCH (m {id:$id}) WHERE m:MemoryUnit OR m:MemoryUnitProjectionFence RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["id"] = fencedUnit })).Single().GetValue<long>("cnt").ShouldBe(0);

        // 5. Wrong-tenant control remains untouched.
        (await cg.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.content AS c",
            new Dictionary<string, object> { ["id"] = fencedUnit })).Single().GetValue<string>("c").ShouldBe("control-body");
    }

    [Theory]
    [InlineData("unscoped-stub-with-syntax")]
    [InlineData("corrupt-fence-with-syntax")]
    [InlineData("corrupt-fence-with-same-case-projection")]
    public async Task CaseServiceRefusesUnitAndCaseDeletionForUnscopedGraphNodesAndCorruptFences(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant();
        string caseA = CaseAndMemoryUnitIdIssuer.Issue();
        string badUnit = CaseAndMemoryUnitIdIssuer.Issue();
        string cleanSyntaxUnit = CaseAndMemoryUnitIdIssuer.Issue();
        string cleanStubUnit = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        var falkor = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var g = falkor.SelectGraph(tenant);
        var cg = falkor.SelectGraph(control);
        Provision("syntactic", tenant);
        Provision("syntactic", control);
        await db.HashSetAsync(tenant + ":case:" + caseA, "name", "case-a");
        await db.HashSetAsync(control + ":case:" + caseA, "name", "case-a");

        // Seed valid Redis syntax for badUnit in tenant (and clean control in control tenant).
        await WriteAsync("syntactic", Input(tenant, caseA, badUnit, new(1, 1, 1), "valid-syntax") with { Revision = null }, badUnit, 1);
        await WriteAsync("syntactic", Input(control, caseA, badUnit, new(1, 1, 1), "control-syntax") with { Revision = null }, badUnit, 1);

        if (mode == "unscoped-stub-with-syntax")
        {
            await g.QueryAsync("CREATE (:MemoryUnit {id:$id, isStub:true})", new Dictionary<string, object> { ["id"] = badUnit });
        }
        else if (mode == "corrupt-fence-with-syntax")
        {
            await g.QueryAsync("CREATE (:MemoryUnitProjectionFence {id:$id, documentKey:'corrupt-key', initialPair:true, sourceVersion:1})",
                new Dictionary<string, object> { ["id"] = badUnit });
        }
        else
        {
            await WriteAsync("graph", Input(tenant, caseA, badUnit, new(1, 1, 1), "same-case-proj") with { CausationId = null }, badUnit, 1);
            await g.QueryAsync("CREATE (:MemoryUnitProjectionFence {id:$id, documentKey:'corrupt-key-2', initialPair:false, sourceVersion:2})",
                new Dictionary<string, object> { ["id"] = badUnit });
        }

        // Verify UnitErasure itself rejects this graph state.
        var erasureCheck = _graphQueries.BuildCheckUnitErasure(caseA, badUnit, installFence: false);
        (await g.QueryAsync(erasureCheck.Query, erasureCheck.Parameters)).ShouldBeEmpty();

        var commands = Substitute.For<IMemoriesCommandStore>();
        var schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var service = new CaseService(redis.Connection, graph.Connection, _graphQueries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, commands, schedules);

        // Both unit deletion and case deletion MUST refuse before EventStore acceptance or workflow scheduling.
        (await service.DeleteMemoryUnitAsync(tenant, caseA, badUnit, token)).ShouldBeFalse();
        (await service.DeleteCaseAsync(tenant, caseA, token)).ShouldBeFalse();
        commands.ReceivedCalls().ShouldBeEmpty();
        schedules.ReceivedCalls().ShouldBeEmpty();

        // Valid controls in the same tenant: graphless syntax unit and proven same-case stub unit delete cleanly.
        await WriteAsync("syntactic", Input(tenant, caseA, cleanSyntaxUnit, new(1, 1, 1), "clean-syntax") with { Revision = null }, cleanSyntaxUnit, 1);
        var cleanStub = _graphQueries.BuildMergeStubNode(cleanStubUnit, DateTimeOffset.UtcNow, caseA);
        await g.QueryAsync(cleanStub.Query, cleanStub.Parameters);
        (await service.DeleteMemoryUnitAsync(tenant, caseA, cleanSyntaxUnit, token)).ShouldBeTrue();
        (await service.DeleteMemoryUnitAsync(tenant, caseA, cleanStubUnit, token)).ShouldBeTrue();
        commands.ReceivedCalls().Count().ShouldBe(2);
        schedules.ReceivedCalls().Count().ShouldBe(2);

        // Wrong-tenant control with identical unit ID deletes cleanly without cross-tenant interference.
        var controlCommands = Substitute.For<IMemoriesCommandStore>();
        var controlSchedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var controlService = new CaseService(redis.Connection, graph.Connection, _graphQueries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, controlCommands, controlSchedules);
        (await controlService.DeleteMemoryUnitAsync(control, caseA, badUnit, token)).ShouldBeTrue();
        (await controlService.DeleteCaseAsync(control, caseA, token)).ShouldBeTrue();
        controlCommands.ReceivedCalls().Count().ShouldBe(2);
        controlSchedules.ReceivedCalls().Count().ShouldBe(2);
        (await cg.QueryAsync("MATCH (n) RETURN count(n) AS cnt")).Single().GetValue<long>("cnt").ShouldBe(0);
    }

    [Fact]
    public async Task WriteProjectionCleansForeignAnnotatesAndUnscopedNeighborsWhilePreservingSameCaseAnnotations()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant();
        string caseA = CaseAndMemoryUnitIdIssuer.Issue(), caseB = CaseAndMemoryUnitIdIssuer.Issue();
        string stubUnit = CaseAndMemoryUnitIdIssuer.Issue();
        string foreignAnn = CaseAndMemoryUnitIdIssuer.Issue();
        string unscopedStub = CaseAndMemoryUnitIdIssuer.Issue();
        string unscopedIn = CaseAndMemoryUnitIdIssuer.Issue();
        string unscopedOut = CaseAndMemoryUnitIdIssuer.Issue();
        string sameTarget = CaseAndMemoryUnitIdIssuer.Issue();
        string sameAnn = CaseAndMemoryUnitIdIssuer.Issue();
        var falkor = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var g = falkor.SelectGraph(tenant);
        var cg = falkor.SelectGraph(control);

        // 1. Seed a projectionStub in caseA with an incoming foreign-case ANNOTATES edge in both tenant and control.
        foreach (var targetGraph in new[] { g, cg })
        {
            var stubCmd = _graphQueries.BuildMergeStubNode(stubUnit, DateTimeOffset.UnixEpoch, caseA);
            await targetGraph.QueryAsync(stubCmd.Query, stubCmd.Parameters);
            await WriteAsync("graph", Input(targetGraph == g ? tenant : control, caseA, foreignAnn, new(1, 1, 1), "foreign-ann") with { Revision = null, CausationId = null }, foreignAnn, 1);
            var linkAnn = _graphQueries.BuildMergeEdge(foreignAnn, stubUnit, EdgeType.Annotates, 0.9f, EdgeOrigin.Explicit);
            (await targetGraph.QueryAsync(linkAnn.Query, linkAnn.Parameters)).Statistics.PropertiesSet.ShouldBeGreaterThan(0);
        }

        (await g.QueryAsync("MATCH (:MemoryUnit {id:$a})-[r:ANNOTATES]->(:MemoryUnit {id:$u}) RETURN count(r) AS cnt",
            new Dictionary<string, object> { ["a"] = foreignAnn, ["u"] = stubUnit })).Single().GetValue<long>("cnt").ShouldBe(1);

        // Rightful owner caseB resolves stubUnit via revisioned BuildWriteProjection:
        // foreign ANNOTATES edge must be removed while foreignAnn itself remains intact in caseA.
        await WriteAsync("graph", Input(tenant, caseB, stubUnit, new(1, 1, 1), "rightful-b") with { CausationId = null }, stubUnit, 1);
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$u}) RETURN m.caseId AS c, m.isStub AS s, m.projectionStub AS p",
            new Dictionary<string, object> { ["u"] = stubUnit })).Single().GetValue<string>("c").ShouldBe(caseB);
        (await g.QueryAsync("MATCH (:MemoryUnit {id:$a})-[r:ANNOTATES]->(:MemoryUnit {id:$u}) RETURN count(r) AS cnt",
            new Dictionary<string, object> { ["a"] = foreignAnn, ["u"] = stubUnit })).Single().GetValue<long>("cnt").ShouldBe(0);
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$a}) RETURN m.caseId AS c",
            new Dictionary<string, object> { ["a"] = foreignAnn })).Single().GetValue<string>("c").ShouldBe(caseA);

        // Subsequent CaseService.DeleteMemoryUnitAsync by rightful caseB succeeds with zero foreign annotation cascade.
        var commands = Substitute.For<IMemoriesCommandStore>();
        var schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var service = new CaseService(redis.Connection, graph.Connection, _graphQueries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, commands, schedules);
        (await service.DeleteMemoryUnitAsync(tenant, caseB, stubUnit, token)).ShouldBeTrue();
        commands.ReceivedCalls().Count().ShouldBe(1);
        schedules.ReceivedCalls().Count().ShouldBe(1);

        // 2. Unscoped (caseId IS NULL) incoming and outgoing neighbors (CAUSED_BY, CORRELATED_WITH, REFERENCES, ANNOTATES) are cleaned.
        var stubU = _graphQueries.BuildMergeStubNode(unscopedStub, DateTimeOffset.UnixEpoch, caseA);
        await g.QueryAsync(stubU.Query, stubU.Parameters);
        await g.QueryAsync("CREATE (:MemoryUnit {id:$inId, isStub:true}), (:MemoryUnit {id:$outId, isStub:true})",
            new Dictionary<string, object> { ["inId"] = unscopedIn, ["outId"] = unscopedOut });
        await g.QueryAsync("""
            MATCH (inNode:MemoryUnit {id:$inId}), (u:MemoryUnit {id:$u}), (outNode:MemoryUnit {id:$outId})
            CREATE (inNode)-[:CAUSED_BY]->(u), (inNode)-[:CORRELATED_WITH]->(u), (inNode)-[:REFERENCES]->(u), (inNode)-[:ANNOTATES]->(u),
                   (u)-[:CAUSED_BY]->(outNode), (u)-[:CORRELATED_WITH]->(outNode), (u)-[:REFERENCES]->(outNode)
            """, new Dictionary<string, object> { ["inId"] = unscopedIn, ["u"] = unscopedStub, ["outId"] = unscopedOut });
        await WriteAsync("graph", Input(tenant, caseB, unscopedStub, new(1, 1, 1), "resolved-clean") with { CausationId = null }, unscopedStub, 1);
        (await g.QueryAsync("MATCH (:MemoryUnit {id:$u})-[r]-(n:MemoryUnit) WHERE n.id IN [$inId,$outId] RETURN count(r) AS cnt",
            new Dictionary<string, object> { ["u"] = unscopedStub, ["inId"] = unscopedIn, ["outId"] = unscopedOut }))
            .Single().GetValue<long>("cnt").ShouldBe(0);

        // Outgoing ANNOTATES to an unscoped neighbor on an already-owned node is also cleaned on next revisioned write.
        await g.QueryAsync("MATCH (u:MemoryUnit {id:$u}), (outNode:MemoryUnit {id:$outId}) CREATE (u)-[:ANNOTATES]->(outNode)",
            new Dictionary<string, object> { ["u"] = unscopedStub, ["outId"] = unscopedOut });
        await WriteAsync("graph", Input(tenant, caseB, unscopedStub, new(2, 1, 1), "resolved-clean-v2") with { CausationId = null }, unscopedStub, 1);
        (await g.QueryAsync("MATCH (:MemoryUnit {id:$u})-[r:ANNOTATES]->(:MemoryUnit {id:$outId}) RETURN count(r) AS cnt",
            new Dictionary<string, object> { ["u"] = unscopedStub, ["outId"] = unscopedOut })).Single().GetValue<long>("cnt").ShouldBe(0);

        // 3. Legitimate same-case annotation survives revisioned projection writes on the target unit.
        await WriteAsync("graph", Input(tenant, caseB, sameTarget, new(1, 1, 1), "target-v1") with { CausationId = null }, sameTarget, 1);
        await WriteAsync("graph", Input(tenant, caseB, sameAnn, new(1, 1, 1), "same-ann") with { Revision = null, CausationId = null }, sameAnn, 1);
        var sameLink = _graphQueries.BuildMergeEdge(sameAnn, sameTarget, EdgeType.Annotates, 0.9f, EdgeOrigin.Explicit);
        (await g.QueryAsync(sameLink.Query, sameLink.Parameters)).Statistics.PropertiesSet.ShouldBeGreaterThan(0);
        await WriteAsync("graph", Input(tenant, caseB, sameTarget, new(2, 1, 1), "target-v2") with { CausationId = null }, sameTarget, 1);
        (await g.QueryAsync("MATCH (:MemoryUnit {id:$a})-[r:ANNOTATES]->(m:MemoryUnit {id:$t}) RETURN count(r) AS cnt, m.content AS content",
            new Dictionary<string, object> { ["a"] = sameAnn, ["t"] = sameTarget })).Single().GetValue<long>("cnt").ShouldBe(1);

        // 4. Wrong-tenant control graph remains completely unaffected.
        (await cg.QueryAsync("MATCH (:MemoryUnit {id:$a})-[r:ANNOTATES]->(m:MemoryUnit {id:$u}) RETURN count(r) AS cnt, m.caseId AS c",
            new Dictionary<string, object> { ["a"] = foreignAnn, ["u"] = stubUnit })).Single().GetValue<long>("cnt").ShouldBe(1);
    }

    [Fact]
    public async Task CompatibilityMutationsGuardAgainstUnfencedForeignAndUnscopedSiblingProjections()
    {
        string tenant = NewTenant(), control = NewTenant();
        string caseA = CaseAndMemoryUnitIdIssuer.Issue(), caseB = CaseAndMemoryUnitIdIssuer.Issue();
        string sibStubNode = CaseAndMemoryUnitIdIssuer.Issue();
        string sibStubForStub = CaseAndMemoryUnitIdIssuer.Issue();
        string sibStubEdge = CaseAndMemoryUnitIdIssuer.Issue();
        string sibStubMove = CaseAndMemoryUnitIdIssuer.Issue();
        string unscopedSib = CaseAndMemoryUnitIdIssuer.Issue();
        string sameEdgeSib = CaseAndMemoryUnitIdIssuer.Issue();
        string sameMoveSib = CaseAndMemoryUnitIdIssuer.Issue();
        string peerB = CaseAndMemoryUnitIdIssuer.Issue();
        string peerA = CaseAndMemoryUnitIdIssuer.Issue();
        var falkor = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var g = falkor.SelectGraph(tenant);
        var cg = falkor.SelectGraph(control);

        // Create real unfenced sibling-pair (2,1) causation/correlation stubs in caseA via WriteProjection.
        await WriteAsync("graph", Input(tenant, caseA, CaseAndMemoryUnitIdIssuer.Issue(), new(1, 2, 1), "sib-child-1") with
            { CausationId = sibStubNode, CorrelationId = sibStubForStub }, sibStubNode, 1);
        await WriteAsync("graph", Input(tenant, caseA, CaseAndMemoryUnitIdIssuer.Issue(), new(1, 2, 1), "sib-child-2") with
            { CausationId = sibStubEdge, CorrelationId = sibStubMove }, sibStubEdge, 1);
        await WriteAsync("graph", Input(tenant, caseA, CaseAndMemoryUnitIdIssuer.Issue(), new(1, 2, 1), "sib-child-3") with
            { CausationId = sameEdgeSib, CorrelationId = null }, sameEdgeSib, 1);
        await WriteAsync("graph", Input(tenant, caseB, CaseAndMemoryUnitIdIssuer.Issue(), new(1, 2, 1), "sib-child-b") with
            { CausationId = sameMoveSib, CorrelationId = null }, sameMoveSib, 1);
        // Unscoped MemoryUnitProjection without a fence.
        await g.QueryAsync("CREATE (:MemoryUnitProjection {id:$id, schemaGeneration:2, embeddingConfigurationEpoch:1, isStub:true})",
            new Dictionary<string, object> { ["id"] = unscopedSib });

        // Confirm none of the sibling stubs have a MemoryUnitProjectionFence.
        (await g.QueryAsync("MATCH (f:MemoryUnitProjectionFence) WHERE f.id IN [$a,$b,$c,$d,$e] RETURN count(f) AS cnt",
            new Dictionary<string, object> { ["a"] = sibStubNode, ["b"] = sibStubForStub, ["c"] = sibStubEdge, ["d"] = sibStubMove, ["e"] = unscopedSib }))
            .Single().GetValue<long>("cnt").ShouldBe(0);

        // 1. BuildMergeMemoryUnitNode / BuildRestoreMemoryUnitNode: refused for foreign caseB and unscoped sibling; allowed for same caseA.
        foreach (string blockedId in new[] { sibStubNode, unscopedSib })
        {
            var mergeForeign = _graphQueries.BuildMergeMemoryUnitNode(blockedId, caseB, "hijack", "h", "urn:x", SourceType.File,
                "openai", "model", Dimensions, "test", DateTimeOffset.UnixEpoch, "{}");
            (await g.QueryAsync(mergeForeign.Query, mergeForeign.Parameters)).Statistics.PropertiesSet.ShouldBe(0);
            var restoreForeign = _graphQueries.BuildRestoreMemoryUnitNode(blockedId, caseB, "hijack", "h", "urn:x", SourceType.File,
                "openai", "model", Dimensions, "test", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "{}");
            (await g.QueryAsync(restoreForeign.Query, restoreForeign.Parameters)).Statistics.PropertiesSet.ShouldBe(0);
            (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN count(m) AS cnt",
                new Dictionary<string, object> { ["id"] = blockedId })).Single().GetValue<long>("cnt").ShouldBe(0);
        }
        var mergeSame = _graphQueries.BuildMergeMemoryUnitNode(sibStubNode, caseA, "same-case-ok", "h", "urn:x", SourceType.File,
            "openai", "model", Dimensions, "test", DateTimeOffset.UnixEpoch, "{}");
        (await g.QueryAsync(mergeSame.Query, mergeSame.Parameters)).Statistics.PropertiesSet.ShouldBeGreaterThan(0);

        // 2. BuildMergeStubNode: refused for foreign caseB, unscoped sibling, and unscoped overload; allowed for same caseA.
        foreach (var cmd in new[]
        {
            _graphQueries.BuildMergeStubNode(sibStubForStub, DateTimeOffset.UnixEpoch, caseB),
            _graphQueries.BuildMergeStubNode(sibStubForStub, DateTimeOffset.UnixEpoch),
            _graphQueries.BuildMergeStubNode(unscopedSib, DateTimeOffset.UnixEpoch, caseB),
        })
        {
            await g.QueryAsync(cmd.Query, cmd.Parameters);
        }
        (await g.QueryAsync("MATCH (m:MemoryUnit) WHERE m.id IN [$a,$b] RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["a"] = sibStubForStub, ["b"] = unscopedSib })).Single().GetValue<long>("cnt").ShouldBe(0);
        var sameStubCmd = _graphQueries.BuildMergeStubNode(sibStubForStub, DateTimeOffset.UnixEpoch, caseA);
        await g.QueryAsync(sameStubCmd.Query, sameStubCmd.Parameters);
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.caseId AS c",
            new Dictionary<string, object> { ["id"] = sibStubForStub })).Single().GetValue<string>("c").ShouldBe(caseA);

        // 3. BuildMergeEdge / BuildRestoreEdge (all edge types): refused when either endpoint has a foreign/unscoped :MemoryUnitProjection; allowed for same-case.
        await g.QueryAsync("""
            MERGE (:Case {id:$cb})
            MERGE (:Case {id:$ca})
            CREATE (:MemoryUnit {id:$edgeU, caseId:$cb, content:'preexisting'}),
                   (:MemoryUnit {id:$unscU, caseId:$cb, content:'preexisting'}),
                   (:MemoryUnit {id:$peerB, caseId:$cb, content:'peer-b'}),
                   (:MemoryUnit {id:$sameU, caseId:$ca, content:'same-a'}),
                   (:MemoryUnit {id:$peerA, caseId:$ca, content:'peer-a'})
            """, new Dictionary<string, object> { ["ca"] = caseA, ["cb"] = caseB, ["edgeU"] = sibStubEdge, ["unscU"] = unscopedSib, ["peerB"] = peerB, ["sameU"] = sameEdgeSib, ["peerA"] = peerA });

        foreach (string conflictedUnit in new[] { sibStubEdge, unscopedSib })
        {
            foreach (bool restore in new[] { false, true })
            {
                var containsCmd = restore
                    ? _graphQueries.BuildRestoreEdge(caseB, conflictedUnit, EdgeType.Contains, 1.0f, EdgeOrigin.Explicit, DateTimeOffset.UnixEpoch, null, null)
                    : _graphQueries.BuildMergeEdge(caseB, conflictedUnit, EdgeType.Contains, 1.0f, EdgeOrigin.Explicit);
                (await g.QueryAsync(containsCmd.Query, containsCmd.Parameters)).Statistics.PropertiesSet.ShouldBe(0);

                foreach (EdgeType et in new[] { EdgeType.CausedBy, EdgeType.CorrelatedWith, EdgeType.References, EdgeType.Annotates })
                {
                    var inCmd = restore
                        ? _graphQueries.BuildRestoreEdge(peerB, conflictedUnit, et, 0.8f, EdgeOrigin.Explicit, DateTimeOffset.UnixEpoch, null, null)
                        : _graphQueries.BuildMergeEdge(peerB, conflictedUnit, et, 0.8f, EdgeOrigin.Explicit);
                    (await g.QueryAsync(inCmd.Query, inCmd.Parameters)).Statistics.PropertiesSet.ShouldBe(0);

                    var outCmd = restore
                        ? _graphQueries.BuildRestoreEdge(conflictedUnit, peerB, et, 0.8f, EdgeOrigin.Explicit, DateTimeOffset.UnixEpoch, null, null)
                        : _graphQueries.BuildMergeEdge(conflictedUnit, peerB, et, 0.8f, EdgeOrigin.Explicit);
                    (await g.QueryAsync(outCmd.Query, outCmd.Parameters)).Statistics.PropertiesSet.ShouldBe(0);
                }
            }
        }
        // Same-case control edges succeed on sameEdgeSib (whose unfenced :MemoryUnitProjection has caseId = caseA).
        var okContains = _graphQueries.BuildMergeEdge(caseA, sameEdgeSib, EdgeType.Contains, 1.0f, EdgeOrigin.Explicit);
        (await g.QueryAsync(okContains.Query, okContains.Parameters)).Statistics.PropertiesSet.ShouldBeGreaterThan(0);
        foreach (EdgeType et in new[] { EdgeType.CausedBy, EdgeType.CorrelatedWith, EdgeType.References, EdgeType.Annotates })
        {
            var okEdge = _graphQueries.BuildMergeEdge(peerA, sameEdgeSib, et, 0.8f, EdgeOrigin.Explicit);
            (await g.QueryAsync(okEdge.Query, okEdge.Parameters)).Statistics.PropertiesSet.ShouldBeGreaterThan(0);
        }

        // 4. BuildMoveUnversionedMemoryUnitCase: refused when unfenced :MemoryUnitProjection has non-target case (caseA) or null case; allowed when it matches target caseB.
        await g.QueryAsync("""
            MATCH (ca:Case {id:$ca})
            CREATE (m1:MemoryUnit {id:$moveConflict, caseId:$ca, content:'move-conflict'}),
                   (m2:MemoryUnit {id:$moveSame, caseId:$ca, content:'move-same'}),
                   (ca)-[:CONTAINS]->(m1), (ca)-[:CONTAINS]->(m2)
            """, new Dictionary<string, object> { ["ca"] = caseA, ["moveConflict"] = sibStubMove, ["moveSame"] = sameMoveSib });
        var refusedMove = _graphQueries.BuildMoveUnversionedMemoryUnitCase(sibStubMove, caseA, caseB);
        (await g.QueryAsync(refusedMove.Query, refusedMove.Parameters)).ShouldBeEmpty();
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.caseId AS c",
            new Dictionary<string, object> { ["id"] = sibStubMove })).Single().GetValue<string>("c").ShouldBe(caseA);

        var okMove = _graphQueries.BuildMoveUnversionedMemoryUnitCase(sameMoveSib, caseA, caseB);
        (await g.QueryAsync(okMove.Query, okMove.Parameters)).Count.ShouldBe(1);
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.caseId AS c",
            new Dictionary<string, object> { ["id"] = sameMoveSib })).Single().GetValue<string>("c").ShouldBe(caseB);

        // 5. Wrong-tenant control: control tenant has no sibling projection for sibStubNode, so caseB compatibility write succeeds cleanly.
        var ctlWrite = _graphQueries.BuildMergeMemoryUnitNode(sibStubNode, caseB, "control-b", "h", "urn:x", SourceType.File,
            "openai", "model", Dimensions, "test", DateTimeOffset.UnixEpoch, "{}");
        (await cg.QueryAsync(ctlWrite.Query, ctlWrite.Parameters)).Statistics.PropertiesSet.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task CaseServiceRefusesDeletionForForeignGraphTombstoneAndAllowsSameCaseTombstoneRetry()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant();
        string caseA = CaseAndMemoryUnitIdIssuer.Issue(), caseB = CaseAndMemoryUnitIdIssuer.Issue();
        string foreignTombUnit = CaseAndMemoryUnitIdIssuer.Issue();
        string foreignTombWithSameNode = CaseAndMemoryUnitIdIssuer.Issue();
        string sameTombOnly = CaseAndMemoryUnitIdIssuer.Issue();
        string caselessTombWithSyntax = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        var falkor = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var g = falkor.SelectGraph(tenant);
        var cg = falkor.SelectGraph(control);
        Provision("syntactic", tenant);
        Provision("syntactic", control);
        await db.HashSetAsync(tenant + ":case:" + caseA, "name", "case-a");
        await db.HashSetAsync(control + ":case:" + caseA, "name", "case-a");

        // 1. FalkorDB-only foreign MemoryUnitTombstone (no Redis tombstone!) alongside valid Redis syntax in caseA.
        await WriteAsync("syntactic", Input(tenant, caseA, foreignTombUnit, new(1, 1, 1), "syntax-a") with { Revision = null }, foreignTombUnit, 1);
        await WriteAsync("syntactic", Input(control, caseA, foreignTombUnit, new(1, 1, 1), "control-a") with { Revision = null }, foreignTombUnit, 1);
        await g.QueryAsync("CREATE (:MemoryUnitTombstone {id:$id, caseId:$cb})",
            new Dictionary<string, object> { ["id"] = foreignTombUnit, ["cb"] = caseB });
        (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, foreignTombUnit))).ShouldBeFalse();
        (await g.QueryAsync(_graphQueries.BuildCheckUnitErasure(caseA, foreignTombUnit, false).Query,
            _graphQueries.BuildCheckUnitErasure(caseA, foreignTombUnit, false).Parameters)).ShouldBeEmpty();

        var commands = Substitute.For<IMemoriesCommandStore>();
        var schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var service = new CaseService(redis.Connection, graph.Connection, _graphQueries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, commands, schedules);

        (await service.DeleteMemoryUnitAsync(tenant, caseA, foreignTombUnit, token)).ShouldBeFalse();
        (await service.DeleteCaseAsync(tenant, caseA, token)).ShouldBeFalse();
        commands.ReceivedCalls().ShouldBeEmpty();
        schedules.ReceivedCalls().ShouldBeEmpty();

        // 2. FalkorDB-only foreign tombstone alongside a same-case MemoryUnit node also refuses before EventStore acceptance.
        await WriteAsync("graph", Input(tenant, caseA, foreignTombWithSameNode, new(1, 1, 1), "node-a") with { CausationId = null }, foreignTombWithSameNode, 1);
        await g.QueryAsync("CREATE (:MemoryUnitTombstone {id:$id, caseId:$cb})",
            new Dictionary<string, object> { ["id"] = foreignTombWithSameNode, ["cb"] = caseB });
        (await service.DeleteMemoryUnitAsync(tenant, caseA, foreignTombWithSameNode, token)).ShouldBeFalse();
        commands.ReceivedCalls().ShouldBeEmpty();
        schedules.ReceivedCalls().ShouldBeEmpty();

        // 3. Valid same-case tombstone retry (no Redis syntax) and case-less legacy tombstone + Redis syntax both SUCCEED.
        await g.QueryAsync("CREATE (:MemoryUnitTombstone {id:$id, caseId:$ca})",
            new Dictionary<string, object> { ["id"] = sameTombOnly, ["ca"] = caseA });
        (await service.DeleteMemoryUnitAsync(tenant, caseA, sameTombOnly, token)).ShouldBeTrue();

        await WriteAsync("syntactic", Input(tenant, caseA, caselessTombWithSyntax, new(1, 1, 1), "caseless-syntax") with { Revision = null }, caselessTombWithSyntax, 1);
        await g.QueryAsync("CREATE (:MemoryUnitTombstone {id:$id})", new Dictionary<string, object> { ["id"] = caselessTombWithSyntax });
        (await service.DeleteMemoryUnitAsync(tenant, caseA, caselessTombWithSyntax, token)).ShouldBeTrue();
        commands.ReceivedCalls().Count().ShouldBe(2);
        schedules.ReceivedCalls().Count().ShouldBe(2);

        // Also verify DeleteCaseAsync succeeds when only same-case / case-less tombstoned units exist in a clean case.
        string cleanCase = CaseAndMemoryUnitIdIssuer.Issue();
        string retryUnit = CaseAndMemoryUnitIdIssuer.Issue();
        await db.HashSetAsync(tenant + ":case:" + cleanCase, "name", "clean-case");
        await WriteAsync("syntactic", Input(tenant, cleanCase, retryUnit, new(1, 1, 1), "retry-syntax") with { Revision = null }, retryUnit, 1);
        await g.QueryAsync("CREATE (:MemoryUnitTombstone {id:$id, caseId:$c})",
            new Dictionary<string, object> { ["id"] = retryUnit, ["c"] = cleanCase });
        (await service.DeleteCaseAsync(tenant, cleanCase, token)).ShouldBeTrue();
        commands.ReceivedCalls().Count().ShouldBe(3);
        schedules.ReceivedCalls().Count().ShouldBe(3);

        // 4. Wrong-tenant control with identical unit ID deletes cleanly.
        var ctlCommands = Substitute.For<IMemoriesCommandStore>();
        var ctlSchedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var ctlService = new CaseService(redis.Connection, graph.Connection, _graphQueries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, ctlCommands, ctlSchedules);
        (await ctlService.DeleteMemoryUnitAsync(control, caseA, foreignTombUnit, token)).ShouldBeTrue();
        (await ctlService.DeleteCaseAsync(control, caseA, token)).ShouldBeTrue();
        ctlCommands.ReceivedCalls().Count().ShouldBe(2);
        ctlSchedules.ReceivedCalls().Count().ShouldBe(2);
        (await cg.QueryAsync("MATCH (n) RETURN count(n) AS cnt")).Single().GetValue<long>("cnt").ShouldBe(0);
    }

    [Fact]
    public async Task CompatibilityStubsCarryExactCaseAndProvenanceAndReconcilePartiallyProjectedAnnotations()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant();
        string caseA = CaseAndMemoryUnitIdIssuer.Issue(), caseB = CaseAndMemoryUnitIdIssuer.Issue();
        string causeRef = CaseAndMemoryUnitIdIssuer.Issue(), corrRef = CaseAndMemoryUnitIdIssuer.Issue();
        string child = CaseAndMemoryUnitIdIssuer.Issue();
        string historicalStub = CaseAndMemoryUnitIdIssuer.Issue();
        string unprovenScoped = CaseAndMemoryUnitIdIssuer.Issue();
        string materialized = CaseAndMemoryUnitIdIssuer.Issue();
        string partialAnn = CaseAndMemoryUnitIdIssuer.Issue();
        string realAnn = CaseAndMemoryUnitIdIssuer.Issue();
        string realTarget = CaseAndMemoryUnitIdIssuer.Issue();
        var falkor = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var g = falkor.SelectGraph(tenant);
        var cg = falkor.SelectGraph(control);
        var db = redis.Connection.GetDatabase();

        // 1. Compatibility IndexGraphActivity creates scoped projectionStub nodes with exact case and positive provenance.
        await WriteAsync("graph", Input(tenant, caseA, child, new(1, 1, 1), "compat-child") with
        {
            Revision = null,
            CausationId = causeRef,
            CorrelationId = corrRef,
        }, child, 1);
        foreach (string stubId in new[] { causeRef, corrRef })
        {
            var row = (await g.QueryAsync(
                "MATCH (m:MemoryUnit {id:$id}) RETURN m.isStub AS s, m.projectionStub AS p, m.caseId AS c, m.stubCreatedAt AS t",
                new Dictionary<string, object> { ["id"] = stubId })).Single();
            row.GetValue<bool>("s").ShouldBeTrue();
            row.GetValue<bool>("p").ShouldBeTrue();
            row.GetValue<string>("c").ShouldBe(caseA);
            string originalTime = row.GetValue<string>("t");
            originalTime.ShouldNotBeNullOrWhiteSpace();

            // Re-running stub creation with a later timestamp preserves original stubCreatedAt.
            var replayStub = _graphQueries.BuildMergeStubNode(stubId, DateTimeOffset.UtcNow.AddHours(1), caseA);
            await g.QueryAsync(replayStub.Query, replayStub.Parameters);
            (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.stubCreatedAt AS t",
                new Dictionary<string, object> { ["id"] = stubId })).Single().GetValue<string>("t").ShouldBe(originalTime);
        }

        // Legitimate projection owner in caseB yields proven compatibility reference stubs and removes cross-case edges.
        await WriteAsync("graph", Input(tenant, caseB, causeRef, new(2, 1, 1), "real-owner-b") with { CausationId = null }, causeRef, 1);
        await WriteAsync("graph", Input(tenant, caseB, corrRef, new(2, 1, 1), "real-corr-b") with { CausationId = null }, corrRef, 1);
        (await g.QueryAsync("MATCH (:MemoryUnit {id:$id})-[r:CAUSED_BY|CORRELATED_WITH]->(:MemoryUnit {id:$child}) RETURN count(r) AS cnt",
            new Dictionary<string, object> { ["id"] = causeRef, ["child"] = child })).Single().GetValue<long>("cnt").ShouldBe(0);
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.caseId AS c, m.isStub AS s, m.projectionStub AS p",
            new Dictionary<string, object> { ["id"] = causeRef })).Single().GetValue<string>("c").ShouldBe(caseB);

        // 2. Historical, unproven, and materialized nodes are NEVER upgraded and keep their original timestamps.
        string t0 = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero).ToString("o");
        await g.QueryAsync("CREATE (:MemoryUnit {id:$id, isStub:true, stubCreatedAt:$t})",
            new Dictionary<string, object> { ["id"] = historicalStub, ["t"] = t0 });
        await g.QueryAsync("CREATE (:MemoryUnit {id:$id, caseId:$c, isStub:true, stubCreatedAt:$t})",
            new Dictionary<string, object> { ["id"] = unprovenScoped, ["c"] = caseA, ["t"] = t0 });
        await WriteAsync("graph", Input(tenant, caseA, materialized, new(1, 1, 1), "already-real") with { Revision = null, CausationId = null }, materialized, 1);
        foreach (string id in new[] { historicalStub, unprovenScoped, materialized })
        {
            var attempt = _graphQueries.BuildMergeStubNode(id, DateTimeOffset.UtcNow.AddDays(1), caseA, annotation: false);
            await g.QueryAsync(attempt.Query, attempt.Parameters);
            var annAttempt = _graphQueries.BuildMergeStubNode(id, DateTimeOffset.UtcNow.AddDays(1), caseA, annotation: true);
            await g.QueryAsync(annAttempt.Query, annAttempt.Parameters);
            await Should.ThrowAsync<InvalidOperationException>(() =>
                WriteAsync("graph", Input(tenant, caseB, id, new(3, 1, 1), "steal") with { CausationId = null }, id, 1));
        }

        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.stubCreatedAt AS t, coalesce(m.projectionStub,false) AS p, coalesce(m.annotationStub,false) AS a",
            new Dictionary<string, object> { ["id"] = historicalStub })).Single().GetValue<string>("t").ShouldBe(t0);
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.stubCreatedAt AS t, coalesce(m.projectionStub,false) AS p, coalesce(m.annotationStub,false) AS a",
            new Dictionary<string, object> { ["id"] = unprovenScoped })).Single().GetValue<bool>("p").ShouldBeFalse();
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.isStub AS s, m.content AS c",
            new Dictionary<string, object> { ["id"] = materialized })).Single().GetValue<bool>("s").ShouldBeFalse();

        // 3. Partially projected annotation (interrupted after stub creation, before edge creation) reconciles via never-scheduled flow.
        var (store, entry, source) = await UnscheduledAsync(tenant, caseA, partialAnn);
        var projectAnn = new ProjectAnnotationGraphActivity(graph.Connection, _graphQueries, redis.Connection);
        var partialInput = new AnnotationProjectionInput(tenant, caseA, partialAnn, "missing-target", source, "note", "note", "user",
            new Dictionary<string, MetadataField>(StringComparer.Ordinal));
        (await Should.ThrowAsync<InvalidOperationException>(() => projectAnn.RunAsync(null!, partialInput)))
            .Message.ShouldBe("annotation-graph-projection-refused");
        var stubRow = (await g.QueryAsync(
            "MATCH (m:MemoryUnit {id:$id}) RETURN m.isStub AS s, m.annotationStub AS a, m.caseId AS c, m.stubCreatedAt AS t",
            new Dictionary<string, object> { ["id"] = partialAnn })).Single();
        stubRow.GetValue<bool>("s").ShouldBeTrue();
        stubRow.GetValue<bool>("a").ShouldBeTrue();
        stubRow.GetValue<string>("c").ShouldBe(caseA);
        string annCreatedAt = stubRow.GetValue<string>("t");

        // Foreign projection cannot steal a pending annotation stub; retry preserves original stubCreatedAt.
        await Should.ThrowAsync<InvalidOperationException>(() =>
            WriteAsync("graph", Input(tenant, caseB, partialAnn, new(5, 1, 1), "steal-ann") with { CausationId = null }, partialAnn, 1));
        await Should.ThrowAsync<InvalidOperationException>(() => projectAnn.RunAsync(null!, partialInput));
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN m.stubCreatedAt AS t",
            new Dictionary<string, object> { ["id"] = partialAnn })).Single().GetValue<string>("t").ShouldBe(annCreatedAt);

        // Seed identical annotation stub in control tenant to verify tenant isolation.
        var controlStub = _graphQueries.BuildMergeStubNode(partialAnn, DateTimeOffset.UtcNow, caseA, annotation: true);
        await cg.QueryAsync(controlStub.Query, controlStub.Parameters);

        // Never-scheduled reconciler cleans up the partially projected annotation stub and replays idempotently.
        var reconciler = new SourceInventoryFailureReconciler(redis.Connection, graph.Connection, _graphQueries,
            Substitute.For<IWorkflowPayloadStore>(), store, Substitute.For<IDaprWorkflowClient>());
        await reconciler.ReconcileAsync(tenant, source, entry, token);
        await reconciler.ReconcileAsync(tenant, source, entry, token);
        (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["id"] = partialAnn })).Single().GetValue<long>("cnt").ShouldBe(0);
        (await db.StringGetAsync(SourcePublicationVisibility.Tombstone(tenant, partialAnn))).ToString().ShouldBe("case:" + caseA);
        (await store.ReadAsync(tenant, source, null, 100, token)).Entries.Single().TerminalVerified.ShouldBeTrue();
        (await cg.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN count(m) AS cnt",
            new Dictionary<string, object> { ["id"] = partialAnn })).Single().GetValue<long>("cnt").ShouldBe(1);

        // 4. Real annotation honors producer and terminal ownership: same-case succeeds, foreign target refused, materialized cannot be stolen.
        await WriteAsync("graph", Input(tenant, caseA, realTarget, new(1, 1, 1), "real-target") with { CausationId = null }, realTarget, 1);
        var foreignTargetAnn = new AnnotationProjectionInput(tenant, caseB, CaseAndMemoryUnitIdIssuer.Issue(), realTarget, "urn:ann:foreign", "note", "note", "user",
            new Dictionary<string, MetadataField>(StringComparer.Ordinal));
        (await Should.ThrowAsync<InvalidOperationException>(() => projectAnn.RunAsync(null!, foreignTargetAnn)))
            .Message.ShouldBe("annotation-graph-projection-refused");
        var validAnn = new AnnotationProjectionInput(tenant, caseA, realAnn, realTarget, "urn:ann:real", "note", "note", "user",
            new Dictionary<string, MetadataField>(StringComparer.Ordinal));
        (await projectAnn.RunAsync(null!, validAnn)).ShouldBeTrue();
        await WriteAsync("graph", Input(tenant, caseA, realAnn, new(1, 1, 1), "real-annotation") with { Revision = null, CausationId = realTarget }, realAnn, 1);
        (await g.QueryAsync("MATCH (:MemoryUnit {id:$a})-[r:ANNOTATES]->(:MemoryUnit {id:$t}) RETURN count(r) AS cnt",
            new Dictionary<string, object> { ["a"] = realAnn, ["t"] = realTarget })).Single().GetValue<long>("cnt").ShouldBe(1);
        await Should.ThrowAsync<InvalidOperationException>(() =>
            WriteAsync("graph", Input(tenant, caseB, realAnn, new(6, 1, 1), "steal-real-ann") with { CausationId = null }, realAnn, 1));
        var deleter = new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, _graphQueries, workflowClient: Substitute.For<IDaprWorkflowClient>());
        await Should.ThrowAsync<InvalidOperationException>(() => deleter.RunAsync(null!, new(tenant, caseB, realAnn, [])));
    }

    [Theory]
    [InlineData("chunks-and-set")]
    [InlineData("chunks-only")]
    [InlineData("raw-set-only")]
    [InlineData("foreign-chunk")]
    [InlineData("disjoint-legacy-nl-overlap")]
    [InlineData("disjoint-raw-overlap")]
    public async Task UnscheduledCleanupRefusesUntrackedChunksAndRawDocumentSetWhilePreservingDisjointOverlap(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant();
        string caseA = CaseAndMemoryUnitIdIssuer.Issue(), caseB = CaseAndMemoryUnitIdIssuer.Issue();
        string unit = mode == "disjoint-raw-overlap" ? "nl:" + CaseAndMemoryUnitIdIssuer.Issue() : CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        var falkor = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var g = falkor.SelectGraph(tenant);
        Provision("vector", tenant);

        string controlChunk = IndexSchemaDefinitions.BuildSemanticChunkKey(control, unit, 0);
        await db.HashSetAsync(controlChunk, [new("tenantId", control), new("memoryUnitId", unit), new("caseId", caseA), new("chunkText", "control")]);

        if (mode == "disjoint-raw-overlap")
        {
            string overlapKey = IndexSchemaDefinitions.BuildSemanticKey(tenant, unit);
            string overlapOwner = unit["nl:".Length..];
            await db.HashSetAsync(overlapKey, [new("tenantId", tenant), new("memoryUnitId", overlapOwner), new("caseId", caseB), new("content", "disjoint-owner")]);
            string invKey = SourceInventoryStore.BuildKey(tenant, "https://synthetic.invalid/disjoint-raw");
            await db.StringSetAsync(invKey, "snap");
            string auth = UnitOwnershipAuthority.Serialize(new UnitOwnershipRecord("historical-v2", tenant, unit, Guid.NewGuid().ToString("N"),
                UnitOwnershipAuthority.Producer(unit, "https://synthetic.invalid/disjoint-raw", caseA), "ev-1", "owned-disposable-writers-excluded"));
            await db.StringSetAsync(UnitOwnershipAuthority.Key(tenant, unit), auth);
            await RedisProjectionFence.VerifyInventoryAsync(db, tenant, caseA, unit, installFence: true,
                unscheduled: (invKey, "snap", auth));
            (await db.StringGetAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ToString().ShouldBe("case:" + caseA);
            (await db.HashGetAsync(overlapKey, "content")).ToString().ShouldBe("disjoint-owner");
            (await db.HashGetAsync(controlChunk, "chunkText")).ToString().ShouldBe("control");
            return;
        }

        var (store, entry, source) = await UnscheduledAsync(tenant, caseA, unit);
        var payloads = Substitute.For<IWorkflowPayloadStore>();
        string rawDocSet = RedisProjectionFence.GuardKey(tenant, string.Empty, unit, null, KeyFamily.RawVector) + ":documents";
        string chunk0 = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, unit, 0);
        string chunk1 = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, unit, 1);

        // Seed a graph stub in tenant.
        var stubCmd = _graphQueries.BuildMergeStubNode(unit, DateTimeOffset.UtcNow, caseA);
        await g.QueryAsync(stubCmd.Query, stubCmd.Parameters);

        if (mode is "chunks-and-set" or "chunks-only" or "raw-set-only" or "foreign-chunk")
        {
            string chunkCase = mode == "foreign-chunk" ? caseB : caseA;
            await WriteAsync("vector", Input(tenant, chunkCase, unit, new(1, 1, 1), "chunk-body") with
            {
                Revision = null,
                SourceInventoryTracked = false,
            }, unit, 2, "chunks");

            // Confirm no syntax, whole vector, or publication set exists.
            (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit))).ShouldBeFalse();
            (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildSemanticKey(tenant, unit))).ShouldBeFalse();
            (await db.KeyExistsAsync(SourcePublicationVisibility.Keys(tenant, unit))).ShouldBeFalse();

            if (mode == "chunks-only")
            {
                await db.KeyDeleteAsync(rawDocSet);
            }
            else if (mode == "raw-set-only")
            {
                await db.KeyDeleteAsync([chunk0, chunk1]);
            }

            var reconciler = new SourceInventoryFailureReconciler(redis.Connection, graph.Connection, _graphQueries,
                payloads, store, Substitute.For<IDaprWorkflowClient>());
            var error = await Should.ThrowAsync<RedisServerException>(() => reconciler.ReconcileAsync(tenant, source, entry, token));
            error.Message.ShouldContain(mode == "foreign-chunk"
                ? "projection-vector-owner-invalid"
                : "source-inventory-unscheduled-output-reconciliation-required");

            // Refusal leaves inventory, fences, graph, payload, Redis documents and control tenant completely intact.
            (await store.ReadAsync(tenant, source, null, 100, token)).Entries.Single().ShouldBe(entry);
            (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
            (await g.QueryAsync("MATCH (t:MemoryUnitTombstone {id:$id}) RETURN count(t) AS cnt",
                new Dictionary<string, object> { ["id"] = unit })).Single().GetValue<long>("cnt").ShouldBe(0);
            (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN count(m) AS cnt",
                new Dictionary<string, object> { ["id"] = unit })).Single().GetValue<long>("cnt").ShouldBe(1);
            await payloads.DidNotReceive().DeleteAsync(Arg.Any<WorkflowPayloadReference>(), Arg.Any<CancellationToken>());
            if (mode != "raw-set-only")
            {
                (await db.HashGetAsync(chunk0, "chunkText")).ToString().ShouldBe("chunk-body");
            }
            if (mode != "chunks-only")
            {
                (await db.KeyExistsAsync(rawDocSet)).ShouldBeTrue();
            }
        }
        else
        {
            string overlapKey = mode == "disjoint-legacy-nl-overlap"
                ? IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, unit)
                : IndexSchemaDefinitions.BuildSemanticKey(tenant, unit);
            string overlapOwner = mode == "disjoint-legacy-nl-overlap" ? "nl:" + unit : unit["nl:".Length..];
            await db.HashSetAsync(overlapKey, [new("tenantId", tenant), new("memoryUnitId", overlapOwner), new("caseId", caseB), new("content", "disjoint-owner")]);

            var reconciler = new SourceInventoryFailureReconciler(redis.Connection, graph.Connection, _graphQueries,
                payloads, store, Substitute.For<IDaprWorkflowClient>());
            await reconciler.ReconcileAsync(tenant, source, entry, token);
            await reconciler.ReconcileAsync(tenant, source, entry, token);

            (await store.ReadAsync(tenant, source, null, 100, token)).Entries.Single().TerminalVerified.ShouldBeTrue();
            (await db.StringGetAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ToString().ShouldBe("case:" + caseA);
            (await g.QueryAsync("MATCH (m:MemoryUnit {id:$id}) RETURN count(m) AS cnt",
                new Dictionary<string, object> { ["id"] = unit })).Single().GetValue<long>("cnt").ShouldBe(0);
            (await db.HashGetAsync(overlapKey, "content")).ToString().ShouldBe("disjoint-owner");
        }

        (await db.HashGetAsync(controlChunk, "chunkText")).ToString().ShouldBe("control");
    }

    /// <summary>Only a scoped graph endpoint can bypass an impossible aggregate address.</summary>
    [Theory]
    [InlineData("reference")]
    [InlineData("materialized")]
    [InlineData("partial")]
    [InlineData("alias")]
    [InlineData("unproven")]
    [InlineData("valid-id")]
    [InlineData("changed")]
    [InlineData("pending")]
    [InlineData("retained")]
    [InlineData("membership")]
    [InlineData("intervening")]
    public async Task CaseDeletionRechecksGraphOnlyReferenceAuthority(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        string reference = mode == "valid-id" ? "batch-2026" : "batch:2026";
        var db = redis.Connection.GetDatabase();
        Provision("syntactic", tenant);
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        await db.HashSetAsync(tenant + ":case:" + caseId, "name", "test");
        var input = Input(tenant, caseId, unit, new(5, 1, 1), "child") with { CausationId = null, CorrelationId = reference };
        await WriteAsync("graph", input, unit, 1);
        await WriteAsync("graph", input with { TenantId = control }, unit, 1);
        var graphs = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var target = graphs.SelectGraph(tenant);
        var args = new Dictionary<string, object> { ["id"] = reference };
        const string lookup = "MATCH (m:MemoryUnit {id:$id}) RETURN m.id";
        const string materialize = "MATCH (m:MemoryUnit {id:$id}) SET m.content='retained'";
        string alias = IndexSchemaDefinitions.BuildSemanticChunkKey(tenant, "batch", 2026);
        if (mode == "materialized") { await target.QueryAsync(materialize, args); }
        if (mode == "partial") { await target.QueryAsync("MATCH (m:MemoryUnit {id:$id}) SET m.contentHash='retained'", args); }
        if (mode == "unproven") { await target.QueryAsync("MATCH (m:MemoryUnit {id:$id}) SET m.projectionStub=false", args); }
        if (mode == "alias") { await db.HashSetAsync(alias, [new("memoryUnitId", "batch"), new("caseId", caseId)]); }
        var ledger = new WorkflowPayloadLedger(redis.Connection);
        var payload = new WorkflowPayloadReference("artifact", new string('a', 64), 1, WorkflowPayloadKind.SourceBytes, tenant, reference);
        await ledger.BeginAsync(payload with { TenantId = control }, token);
        if (mode is "pending" or "retained")
        {
            string writer = await ledger.BeginAsync(payload, token);
            await db.SetRemoveAsync(TenantIngestionOwnership.PayloadUnits(tenant), reference);
            if (mode == "pending") { await db.KeyDeleteAsync(WorkflowPayloadLedger.Key(tenant, reference)); }
            else { await ledger.CompleteWriteAsync(payload, writer, token); }
        }
        if (mode == "membership") { await db.SetAddAsync(TenantIngestionOwnership.PayloadUnits(tenant), reference); }

        var commands = Substitute.For<IMemoriesCommandStore>();
        var schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var reader = Substitute.For<IAcceptedProjectionRevisionReader>();
        reader.AllowsErasureAsync(tenant, caseId, unit, Arg.Any<CancellationToken>()).Returns(true);
        var service = new CaseService(redis.Connection, graph.Connection, _graphQueries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, commands, schedules, revisionReader: reader);
        bool accepted = mode is "reference" or "changed" or "intervening";
        (await service.DeleteCaseAsync(tenant, caseId, token)).ShouldBe(accepted);
        commands.ReceivedCalls().Count().ShouldBe(accepted ? 1 : 0);
        schedules.ReceivedCalls().Count().ShouldBe(accepted ? 1 : 0);
        if (mode == "changed") { await target.QueryAsync(materialize, args); }
        var intercepted = RetryDatabaseInterception.Create(db, (_, args) =>
            mode == "intervening" && args.Length > 16 && args[16] == "fence" && args[1] == reference,
            async () => { await ledger.BeginAsync(payload, token); });
        var connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var activity = new DeleteCaseProjectionActivity(connection, graph.Connection, _graphQueries,
            workflowClient: Substitute.For<IDaprWorkflowClient>(), revisionReader: reader);
        Task<bool> DeleteAsync() => activity.RunAsync(null!, new(tenant, caseId, [reference, unit]));
        if (mode == "reference")
        {
            (await DeleteAsync()).ShouldBeTrue();
            (await DeleteAsync()).ShouldBeTrue();
            (await target.QueryAsync(lookup, args)).ShouldBeEmpty();
            (await db.KeyExistsAsync(tenant + ":case:" + caseId)).ShouldBeFalse();
            await Should.ThrowAsync<InvalidOperationException>(() => ledger.BeginAsync(payload, token));
            (await db.KeyExistsAsync(WorkflowPayloadLedger.Key(tenant, reference))).ShouldBeFalse();
            await ledger.BeginAsync(payload with { MemoryUnitId = "batch" }, token);
        }
        else
        {
            if (mode is "pending" or "retained" or "membership" or "intervening")
            {
                await Should.ThrowAsync<RedisServerException>(DeleteAsync);
                (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, reference))).ShouldBeFalse();
                (await db.KeyExistsAsync(WorkflowPayloadLedger.PendingKey(tenant, reference))).ShouldBe(mode is "pending" or "intervening");
                (await db.KeyExistsAsync(WorkflowPayloadLedger.Key(tenant, reference))).ShouldBe(mode is "retained" or "intervening");
                (await db.SetContainsAsync(TenantIngestionOwnership.PayloadUnits(tenant), reference)).ShouldBe(mode is "membership" or "intervening");
            }
            else if (mode == "alias")
            {
                await Should.ThrowAsync<RedisServerException>(DeleteAsync);
                (await db.HashGetAsync(alias, "memoryUnitId")).ToString().ShouldBe("batch");
            }
            else
            {
                await Should.ThrowAsync<InvalidOperationException>(DeleteAsync);
            }
            (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
            (await target.QueryAsync(lookup, args)).Count.ShouldBe(1);
        }
        (await db.KeyExistsAsync(WorkflowPayloadLedger.PendingKey(control, reference))).ShouldBeTrue();
        (await graphs.SelectGraph(control).QueryAsync(lookup, args)).Count.ShouldBe(1);
        if (mode == "valid-id") { await reader.Received().AllowsErasureAsync(tenant, caseId, reference, token); }
        else { await reader.DidNotReceive().AllowsErasureAsync(tenant, caseId, reference, Arg.Any<CancellationToken>()); }
    }

    /// <summary>Current-pair writes remove conflicting owners without disturbing unrelated containment.</summary>
    [Theory]
    [InlineData("inferred")]
    [InlineData("explicit")]
    [InlineData("unscoped")]
    [InlineData("label")]
    [InlineData("duplicate")]
    public async Task RevisionWriteReconcilesTargetContainers(string mode)
    {
        string tenant = NewTenant(), control = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var graphs = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase());
        var args = new Dictionary<string, object>
        {
            ["id"] = unit, ["case"] = caseId, ["other"] = CaseAndMemoryUnitIdIssuer.Issue(), ["origin"] = mode,
        };
        foreach (string owner in new[] { tenant, control })
        {
            await graphs.SelectGraph(owner).QueryAsync("""
                CREATE (c:Case {id:$case})-[:CONTAINS {marker:'retained'}]->(m:MemoryUnit {id:$id,caseId:$case}),
                    (other:Case {id:$other})-[:CONTAINS {origin:$origin}]->(m)
                """, args);
            if (mode == "unscoped") { await graphs.SelectGraph(owner).QueryAsync("MATCH (c:Case {id:$other}) REMOVE c.id", args); }
            if (mode is "label" or "duplicate")
            {
                await graphs.SelectGraph(owner).QueryAsync("MATCH (c:Case {id:$other}) DETACH DELETE c", args);
                await graphs.SelectGraph(owner).QueryAsync(mode == "label"
                    ? "MATCH (m:MemoryUnit {id:$id}) CREATE (:CaseProjection {id:$case,schemaGeneration:2,embeddingConfigurationEpoch:1})-[:CONTAINS]->(m)"
                    : "MATCH (c:Case {id:$case}),(m:MemoryUnit {id:$id}) CREATE (c)-[:CONTAINS]->(m)", args);
            }
        }
        var input = Input(tenant, caseId, unit, new(5, 1, 1), "current") with { CausationId = null };
        await WriteAsync("graph", input, unit, 1);
        await AssertGraphEdgeCountsAsync(graphs.SelectGraph(tenant), unit, 1, 0, 0);
        await AssertGraphEdgeCountsAsync(graphs.SelectGraph(control), unit, 2, 0, 0);
        (await graphs.SelectGraph(tenant).QueryAsync("""
            MATCH (:Case {id:$case})-[r:CONTAINS]->(:MemoryUnit {id:$id,content:'current'}) RETURN r.marker AS marker
            """, args)).Single().GetValue<string>("marker").ShouldBe("retained");

        var sibling = input with { Revision = new(5, 2, 1), Content = "sibling" };
        await WriteAsync("graph", sibling, unit, 1);
        await graphs.SelectGraph(tenant).QueryAsync("""
            MATCH (m:MemoryUnitProjection {id:$id,schemaGeneration:2,embeddingConfigurationEpoch:1})
            CREATE (:CaseProjection {id:$case,schemaGeneration:3,embeddingConfigurationEpoch:1})-[:CONTAINS]->(m),
                   (:CaseProjection {id:$case,schemaGeneration:2,embeddingConfigurationEpoch:3})-[:CONTAINS]->(m),
                   (:CaseProjection {id:$case})-[:CONTAINS]->(m),
                   (:Case {id:$case})-[:UNRELATED]->(m)
            """, args);
        sibling = sibling with { Revision = new(6, 2, 1) };
        await WriteAsync("graph", sibling, unit, 1);
        await WriteAsync("graph", sibling, unit, 1);
        (await graphs.SelectGraph(tenant).QueryAsync("MATCH (:Case {id:$case})-[:UNRELATED]->(:MemoryUnitProjection {id:$id}) RETURN 1", args)).Count.ShouldBe(1);
        await WriteAsync("graph", input, unit, 1);
        await graphs.SelectGraph(tenant).QueryAsync("""
            MATCH (m:MemoryUnit {id:$id}) CREATE (c:Case {id:$other})-[:CONTAINS {origin:$origin}]->(m)
            """, args);
        if (mode == "unscoped") { await graphs.SelectGraph(tenant).QueryAsync("MATCH (c:Case {id:$other}) REMOVE c.id", args); }
        await Should.ThrowAsync<InvalidOperationException>(() => WriteAsync("graph", input, unit, 1));
        await WriteAsync("graph", input with { Revision = new(4, 1, 1), Content = "stale" }, unit, 1);
        await AssertGraphEdgeCountsAsync(graphs.SelectGraph(tenant), unit, 2, 0, 0);
        (await graphs.SelectGraph(tenant).QueryAsync("""
            MATCH (m:MemoryUnit {id:$id,content:'current'}), (s:MemoryUnitProjection {id:$id,content:'sibling'}) RETURN m.id
            """, args)).Count.ShouldBe(1);
    }

    /// <summary>Late failures and concurrent summary reads cannot recreate closed case history.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CaseClosureFencesAppendAndSummaryBackfill(bool backfill)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        string key = tenant + ":case:" + caseId + ":activity";
        var service = new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance);
        foreach (string owner in new[] { tenant, control })
        {
            await Task.WhenAll(Enumerable.Range(0, 3).Select(i =>
                service.RecordEventAsync(owner, caseId, CaseActivityEventType.IngestionFailed, "actor", "failed", i.ToString(CultureInfo.InvariantCulture), token)));
            (await service.GetFailedCountAsync(owner, caseId, token)).ShouldBe(3);
        }

        if (backfill) { (await db.KeyDeleteAsync(key + ":summary")).ShouldBeTrue(); }
        var delete = new DeleteCaseProjectionActivity(redis.Connection, graph.Connection, _graphQueries);
        await Task.WhenAll(service.GetFailedCountAsync(tenant, caseId, token), service.GetLastActivityTimestampAsync(tenant, caseId, token),
            delete.RunAsync(null!, new(tenant, caseId, [])),
            service.RecordEventAsync(tenant, caseId, CaseActivityEventType.IngestionFailed, "actor", "failed", "late", token));
        await service.RecordEventAsync(tenant, caseId, CaseActivityEventType.MemoryUnitIngested, "actor", "late", "late", token);
        (await service.GetFailedCountAsync(tenant, caseId, token)).ShouldBe(0);
        (await service.GetLastActivityTimestampAsync(tenant, caseId, token)).ShouldBeNull();
        (await db.KeyExistsAsync([key, key + ":summary"])).ShouldBe(0);
        (await service.GetFailedCountAsync(control, caseId, token)).ShouldBe(3);
    }

    /// <summary>A live replacement can win an erased source or token. Neither closure can promote a reservation.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task DedupExcludesTerminalWinners(bool tokenKey, bool reserved)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = "case:with:colon";
        string replacement = CaseAndMemoryUnitIdIssuer.Issue(), source = "https://example.test/one";
        var db = redis.Connection.GetDatabase();
        string? value = tokenKey ? "request" : null;
        string Key(string owner) => DedupKeyBuilder.BuildIdentityKey(owner, caseId, source, value);
        string key = Key(tenant);
        var save = new SaveDedupKeyActivity(redis.Connection);
        var read = new CheckIdempotencyActivity(redis.Connection);
        var lookup = new IdempotencyInput(source, tenant, caseId, value);
        if (reserved) { await db.StringSetAsync(key, Hexalith.Memories.EventStore.PreflightDedupReservation.ReservedValue); }
        var legacy = new DedupKeyInput(key, unit);
        (await save.RunAsync(null!, legacy)).IsSaved.ShouldBeTrue();
        (await db.KeyTimeToLiveAsync(key)).ShouldBeNull();
        (await read.RunAsync(null!, lookup)).ExistingMemoryUnitId.ShouldBe(unit);
        string tombstone = SourcePublicationVisibility.Tombstone(tenant, unit);
        await db.StringSetAsync(tombstone, "case:" + caseId);
        (await read.RunAsync(null!, lookup)).IsDuplicate.ShouldBeFalse();
        await Should.ThrowAsync<InvalidOperationException>(() => save.RunAsync(null!, legacy));
        var scoped = new DedupKeyInput(key, replacement) { TenantId = tenant, CaseId = caseId };
        (await save.RunAsync(null!, scoped)).IsSaved.ShouldBeTrue();
        (await save.RunAsync(null!, scoped with { MemoryUnitId = "loser" })).MemoryUnitId.ShouldBe(replacement);
        await Should.ThrowAsync<InvalidOperationException>(() => save.RunAsync(null!, legacy));
        (await db.StringGetAsync(key)).ToString().ShouldBe(replacement);
        await db.KeyDeleteAsync(key);
        if (reserved) { await db.StringSetAsync(key, Hexalith.Memories.EventStore.PreflightDedupReservation.ReservedValue); }
        RedisValue prior = await db.StringGetAsync(key);
        await Should.ThrowAsync<InvalidOperationException>(() => save.RunAsync(null!, legacy));
        await db.StringSetAsync(PersistFailedUnitActivity.BuildCaseFenceKey(tenant, caseId), "1");
        await Should.ThrowAsync<InvalidOperationException>(() => save.RunAsync(null!, scoped));
        await Should.ThrowAsync<InvalidOperationException>(() => save.RunAsync(null!, legacy with { MemoryUnitId = replacement }));
        (await db.StringGetAsync(key)).ShouldBe(prior);
        (await save.RunAsync(null!, legacy with { DedupKey = Key(control) })).IsSaved.ShouldBeTrue();
        (await read.RunAsync(null!, lookup with { TenantId = control })).ExistingMemoryUnitId.ShouldBe(unit);
    }

    /// <summary>Local validation never holds the graph open. Unacknowledged writes do.</summary>
    [Fact]
    public async Task GraphAuthorityRequiresValidatedCommandsAndAcknowledgedWrites()
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        var input = Input(tenant, caseId, unit, new(5, 1, 1), "contents") with { Revision = null };
        await Should.ThrowAsync<ArgumentException>(() => WriteAsync("graph", input with { IngestedBy = "" }, unit, 1));
        string operations = TenantIngestionOwnership.Operations(tenant);
        (await db.SetLengthAsync(operations)).ShouldBe(0);
        await WriteAsync("graph", input, unit, 1);
        await WriteAsync("graph", input, unit, 1);
        (await db.SetLengthAsync(operations)).ShouldBe(0);
        await Should.ThrowAsync<TimeoutException>(() => TenantIngestionOwnership.GraphWriteAsync(db, tenant,
            () => Task.FromException(new TimeoutException()), token, projection: input));
        RedisValue id = (await db.SetMembersAsync(operations)).ShouldHaveSingleItem();
        await Should.ThrowAsync<RedisServerException>(() => RedisProjectionFence.VerifyInventoryAsync(db, tenant, caseId, unit, installFence: true));
        var delete = new DeleteCaseProjectionActivity(redis.Connection, graph.Connection, _graphQueries);
        await Should.ThrowAsync<RedisServerException>(() => delete.RunAsync(null!, new(tenant, caseId, [])));
        await Should.ThrowAsync<InvalidOperationException>(() => TenantIngestionOwnership.PurgeAsync(redis.Connection, tenant, null, token));
        (await TenantIngestionOwnership.CompleteOperationAsync(db, tenant, id.ToString(), token)).ShouldBeTrue();
        await TenantIngestionOwnership.PurgeAsync(redis.Connection, tenant, null, token);
    }

    /// <summary>Read-only namespace evidence cannot become disposable ownership.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NamespaceMigrationAndPurgePreserveThePermanentFence(bool historical)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        foreach (string owner in new[] { tenant, control })
        {
            string legacy = IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(owner, unit);
            string syntax = IndexSchemaDefinitions.BuildSyntacticKey(owner, unit);
            await db.HashSetAsync(legacy, [new("memoryUnitId", unit), new("caseId", caseId), new("embedding", "bytes"), new("naturalLanguageDescription", "test")]);
            await db.HashSetAsync(syntax, [new("tenantId", owner), new("id", unit), new("caseId", caseId), new("sourceUri", "file:///test")]);
            await RedisNaturalLanguageNamespaceMigrator.MigrateOneAsync(db, owner, unit, token);
            (await db.KeyExistsAsync(legacy)).ShouldBeFalse();
            (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(owner, unit))).ShouldBeTrue();
            (await db.SetMembersAsync(TenantIngestionOwnership.Key(owner))).Select(x => x.ToString()).Order().ShouldBe(
                new[] { IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(owner, unit), SourcePublicationVisibility.Keys(owner, unit) }.Order());
        }
        if (historical) { await db.SetAddAsync(TenantIngestionOwnership.Key(tenant), TenantIngestionOwnership.Fence(tenant)); }
        await TenantIngestionOwnership.PurgeAsync(redis.Connection, tenant, null, token);
        (await db.KeyExistsAsync(TenantIngestionOwnership.Fence(tenant))).ShouldBeTrue();
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit))).ShouldBeFalse();
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(control, unit))).ShouldBeTrue();
        await Should.ThrowAsync<InvalidOperationException>(() => SourcePublicationVisibility.WriteAsync(db, tenant, unit,
            IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit), [new("caseId", caseId)], false));
    }

    /// <summary>Case deletion discovers an ordinary file before storage and through all projection steps.</summary>
    [Theory]
    [InlineData("closed")]
    [InlineData("accepted")]
    [InlineData("admitted")]
    [InlineData("pending")]
    [InlineData("ambiguous")]
    [InlineData("candidate")]
    [InlineData("syntax")]
    [InlineData("vectors")]
    [InlineData("artifact")]
    [InlineData("graph")]
    [InlineData("foreign")]
    [InlineData("issued")]
    public async Task OrdinaryFileCannotOutliveCaseClosure(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        Provision("syntactic", tenant);
        var settings = Options.Create(new IngestionSettings());
        if (mode == "issued")
        {
            settings.Value.OwnershipGeneration = Guid.NewGuid().ToString("N");
            settings.Value.OwnershipWriterExclusionEvidenceId = "isolated-test-writers";
        }
        else { await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit); }
        Provision("vector", tenant);
        var projection = Input(tenant, caseId, unit, new(5, 1, 1), "ordinary") with { CausationId = null, SourceInventoryTracked = true };
        var file = new IngestionInput
        {
            TenantId = tenant, CaseId = caseId, SourceUri = projection.SourceUri, SourceType = SourceType.File,
            IngestedBy = "actor", ContentType = "text/plain", ContentBytes = [1, 2, 3],
        };
        var reference = IngestionPayloadClaimCheck.GetSourceReference(unit, file).ShouldNotBeNull();
        await db.HashSetAsync(tenant + ":case:" + caseId, "name", "test");
        var commands = Substitute.For<IMemoriesCommandStore>();
        var schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var service = new CaseService(redis.Connection, graph.Connection, _graphQueries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, commands, schedules);
        var client = Substitute.For<IDaprWorkflowClient>();
        var payloads = new DaprWorkflowPayloadStore(sidecar.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, redis.Connection);
        var codec = new QueryCursorCodec(new EphemeralDataProtectionProvider(), "ordinary");
        var store = new SourceInventoryStore(redis.Connection, codec, settings);
        var delete = new DeleteCaseProjectionActivity(redis.Connection, graph.Connection, _graphQueries, store, payloadStore: payloads, workflowClient: client);
        async Task<CaseDeletionProjectionInput> AcceptAsync()
        {
            (await service.DeleteCaseAsync(tenant, caseId, token)).ShouldBeTrue();
            return schedules.ReceivedCalls().Last().GetArguments()[2].ShouldBeOfType<CaseDeletionProjectionInput>();
        }

        await store.AdmitAsync(unit, file with { TenantId = control }, token);
        var peer = await IngestionPayloadClaimCheck.PrepareAsync(payloads, unit, file with { TenantId = control }, token);
        var accepted = mode is "closed" or "accepted" ? await AcceptAsync() : null;
        if (mode == "closed") { (await delete.RunAsync(null!, accepted!)).ShouldBeTrue(); }
        CaseDeletionProjectionInput? race = null;
        if (mode is "admitted" or "pending")
        {
            var connection = Substitute.For<IConnectionMultiplexer>();
            connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(RetryDatabaseInterception.Create(db,
                (script, _) => race is null && script.Contains(mode == "pending" ? "HDEL',KEYS[2]" : "ZADD',candidates", StringComparison.Ordinal),
                async () =>
                {
                    if (mode == "pending")
                    {
                        race = await AcceptAsync();
                        (await Should.ThrowAsync<InvalidOperationException>(() => delete.RunAsync(null!, race)))
                            .Message.ShouldBe("workflow-payload-write-completion-unresolved");
                    }
                }, after: async () =>
                {
                    if (mode == "admitted")
                    {
                        race = await AcceptAsync();
                        (await delete.RunAsync(null!, race)).ShouldBeTrue();
                    }
                }));
            if (mode == "pending") { payloads = new DaprWorkflowPayloadStore(sidecar.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, connection); }
            else { store = new SourceInventoryStore(connection, codec); }
        }
        client.ScheduleNewWorkflowAsync(Arg.Any<string>(), unit, Arg.Any<IngestionInput>(), null, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.Arg<IngestionInput>().PayloadReference.ShouldBe(reference);
                return mode == "ambiguous" ? Task.FromException<string>(new TimeoutException()) : Task.FromResult(unit);
            });
        var scheduler = new DaprIngestionWorkflowScheduler(client, payloads,
            new IngestionWorkflowConfigurationCapture(Options.Create(new IngestionSettings()), Options.Create(new NaturalLanguageDescriptionOptions())),
            new WorkflowTraceContextCapture(), Substitute.For<IIngestionWorkflowInFlightRegistry>(), TimeProvider.System,
            NullLogger<DaprIngestionWorkflowScheduler>.Instance, store);
        async Task<string> StartAsync() => (await scheduler.ScheduleAcceptedAsync(unit, file, projection.Revision!, token, settings.Value.OwnershipGeneration)).InstanceId;
        if (mode == "closed") { await Should.ThrowAsync<RedisServerException>(StartAsync); }
        else if (mode is "admitted" or "pending")
        {
            await Should.ThrowAsync<InvalidOperationException>(StartAsync);
            race.ShouldNotBeNull().MemoryUnitIds.ShouldHaveSingleItem().ShouldBe(unit);
            (await delete.RunAsync(null!, race!)).ShouldBeTrue();
        }
        else
        {
            if (mode == "ambiguous") { await Should.ThrowAsync<TimeoutException>(StartAsync); }
            else { (await StartAsync()).ShouldBe(unit); }
            (await payloads.ReadAsync(reference, tenant, unit, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
            if (accepted is not null)
            {
                await Should.ThrowAsync<InvalidOperationException>(() => delete.RunAsync(null!, accepted));
                (await db.KeyExistsAsync(tenant + ":case:" + caseId)).ShouldBeTrue();
            }
            if (mode == "foreign")
            {
                string key = UnitOwnershipAuthority.ProducerScopeKey(tenant, unit);
                RedisValue original = await db.StringGetAsync(key);
                await db.StringSetAsync(key, UnitOwnershipAuthority.ProducerScope(tenant, unit, "foreign", string.Empty));
                (await service.DeleteCaseAsync(tenant, caseId, token)).ShouldBeFalse();
                (await payloads.ReadAsync(reference, tenant, unit, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
                await db.StringSetAsync(key, original);
            }
            if (mode == "issued")
            {
                string key = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
                await db.HashSetAsync(key, [new("tenantId", tenant), new("id", unit), new("caseId", caseId)]);
                (await service.DeleteCaseAsync(tenant, caseId, token)).ShouldBeFalse();
                (await db.KeyExistsAsync(SourcePublicationVisibility.KeyProvenance(tenant, unit))).ShouldBeFalse();
                (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
                await db.KeyDeleteAsync(key);
            }
            var scheduled = await AcceptAsync();
            scheduled.MemoryUnitIds.ShouldHaveSingleItem().ShouldBe(unit);
            if (mode is "candidate" or "syntax" or "vectors" or "artifact" or "graph")
            {
                await store.RecordCandidateAsync(tenant, file.SourceUri, unit, unit, token);
                if (mode == "syntax") { await WriteAsync("syntactic", projection, unit, 1); }
                if (mode == "vectors") { await WriteAsync("vector", projection, unit, 1); }
                if (mode == "artifact") { await WriteAsync("derived", projection, unit, 1); }
                if (mode == "graph")
                {
                    string pending = await TenantIngestionOwnership.BeginOperationAsync(db, tenant, token, projection);
                    await Should.ThrowAsync<RedisServerException>(() => delete.RunAsync(null!, scheduled));
                    await WriteAsync("graph", projection, unit, 1);
                    (await TenantIngestionOwnership.CompleteOperationAsync(db, tenant, pending, token)).ShouldBeTrue();
                }
            }
            (await delete.RunAsync(null!, scheduled)).ShouldBeTrue();
            (await delete.RunAsync(null!, scheduled)).ShouldBeTrue();
            await Should.ThrowAsync<RedisServerException>(() => store.RecordCandidateAsync(tenant, file.SourceUri, unit, unit, token));
            await Should.ThrowAsync<RedisServerException>(() => store.SetSchedulingAsync(tenant, file.SourceUri, unit, "Scheduled", token));
        }
        (await db.KeyExistsAsync(tenant + ":case:" + caseId)).ShouldBeFalse();
        (await db.KeyExistsAsync(TenantIngestionOwnership.FileCandidates(tenant))).ShouldBeFalse();
        (await db.SetLengthAsync(WorkflowPayloadLedger.Key(tenant, unit))).ShouldBe(0);
        (await Should.ThrowAsync<WorkflowPayloadException>(() => payloads.ReadAsync(reference, tenant, unit, WorkflowPayloadKind.SourceBytes, token)))
            .ErrorCode.ShouldBe("PAYLOAD_NOT_FOUND");
        (await payloads.ReadAsync(peer.PayloadReference!, control, unit, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
        (await db.SortedSetLengthAsync(TenantIngestionOwnership.FileCandidates(control))).ShouldBe(1);
        foreach (string adapter in new[] { "syntactic", "vector", "derived", "graph" })
        {
            foreach (var late in new[] { projection, projection with { Revision = null } })
            {
                if (adapter == "vector")
                {
                    foreach (string axis in new[] { "whole", "chunks", "nl" })
                    {
                        (await Should.ThrowAsync<InvalidOperationException>(() => WriteAsync(adapter, late, unit, 1, axis)))
                            .Message.ShouldBe("source-publication-write-fenced-or-full");
                    }
                }
                else if (adapter == "derived")
                {
                    (await Should.ThrowAsync<DerivedStoreStateException>(() => WriteAsync(adapter, late, unit, 1)))
                        .Code.ShouldBe("SOURCE_ERASED");
                }
                else
                {
                    (await Should.ThrowAsync<InvalidOperationException>(() => WriteAsync(adapter, late, unit, 1)))
                        .Message.ShouldBe(adapter == "graph" ? "graph-projection-write-refused" : "source-publication-write-fenced-or-full");
                }
            }
        }
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit))).ShouldBeFalse();
        (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildSemanticKey(tenant, unit))).ShouldBeFalse();
        (await db.KeyExistsAsync(RedisDerivedStoreService.BuildSourceArtifactKey(tenant, unit))).ShouldBeFalse();
    }

    /// <summary>Exercises the real retry claim, scheduler and projection gates around case deletion.</summary>
    [Theory]
    [InlineData("claimed")]
    [InlineData("preparing")]
    [InlineData("dispatched")]
    [InlineData("ambiguous")]
    [InlineData("candidate")]
    [InlineData("writing")]
    [InlineData("completed")]
    [InlineData("rejected")]
    public Task FailedUrlRetryAndCaseDeletionCannotCross(string mode) => ExerciseRetryAsync(mode, SourceType.Url);

    /// <summary>Proves the retained Dapr source is discoverable before any projection exists.</summary>
    [Theory]
    [InlineData("claimed")]
    [InlineData("accepted")]
    [InlineData("preparing")]
    [InlineData("dispatched")]
    [InlineData("ambiguous")]
    [InlineData("rejected")]
    [InlineData("candidate")]
    [InlineData("foreign")]
    [InlineData("event")]
    public Task FailedFileRetryRetainsSourceUntilPhysicalErasure(string mode)
        => ExerciseRetryAsync(mode, mode == "event" ? SourceType.Event : SourceType.File);

    /// <summary>Claims and restores cannot replace the original event source with the normalized copy.</summary>
    [Theory]
    [InlineData("successor")]
    [InlineData("reclaim")]
    [InlineData("restore")]
    [InlineData("pending")]
    [InlineData("forged")]
    public Task SuccessorFailurePreservesBothSources(string mode) => ExerciseRetryAsync(mode, SourceType.Event);

    /// <summary>Only a definitively undispatched attempt may disappear before restart.</summary>
    [Theory]
    [InlineData("cancel")]
    [InlineData("cancel-admission")]
    [InlineData("replacement")]
    [InlineData("lookup")]
    [InlineData("timeout")]
    [InlineData("lost-reply")]
    [InlineData("lost-inventory")]
    public Task RetryRecoveryRetainsOnlyPossibleHandoffs(string mode) => ExerciseRetryAsync(mode, SourceType.Url);

    /// <summary>Successful retry releases the public failure while retaining the original physical source.</summary>
    [Fact]
    public Task CompletedRetryPreservesFileErasureEvidence() => ExerciseRetryAsync("lost-reply", SourceType.File);

    private async Task ExerciseRetryAsync(string mode, SourceType type)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        Provision("syntactic", tenant);
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        var input = Input(tenant, caseId, unit, new(5, 1, 1), "current");
        await db.HashSetAsync(tenant + ":case:" + caseId, "name", "test");
        var payloads = new DaprWorkflowPayloadStore(sidecar.DaprClient, Options.Create(new WorkflowPayloadStoreOptions()), TimeProvider.System, redis.Connection);
        string owner = type == SourceType.Event ? DedupKeyBuilder.BuildKey(tenant, caseId, input.SourceUri) : unit;
        WorkflowPayloadReference? reference = type == SourceType.Url ? null
            : await payloads.SaveAsync(tenant, owner, WorkflowPayloadKind.SourceBytes, new byte[] { 1, 2, 3 }, idSuffix: "source", cancellationToken: token);
        var persist = new PersistFailedUnitActivity(redis.Connection, NullLogger<PersistFailedUnitActivity>.Instance);
        var failure = new FailedUnitInput(tenant, caseId, unit, input.SourceUri, type, "test", type == SourceType.Url ? null : "application/octet-stream",
            "indexing", "failed", null, 1, null, DateTimeOffset.UtcNow, reference);
        (await persist.RunAsync(null!, failure)).ShouldBeTrue();
        (await persist.RunAsync(null!, failure with { TenantId = control, SourcePayloadReference = null })).ShouldBeTrue();
        var registry = new FailedUnitsRegistry(redis.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        var commands = Substitute.For<IMemoriesCommandStore>();
        var schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var service = new CaseService(redis.Connection, graph.Connection, _graphQueries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, commands, schedules);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        bool recovering = mode is "cancel" or "cancel-admission" or "replacement" or "lookup" or "timeout" or "lost-reply" or "lost-inventory";
        var connection = redis.Connection;
        if (mode is "cancel" or "cancel-admission" or "lost-inventory")
        {
            string targetState = mode == "cancel-admission" ? "\"Preparing\"" : mode == "cancel" ? "\"Scheduling\"" : "\"Scheduled\"";
            var delayed = RetryDatabaseInterception.Create(db, (_, args) => !cancellation.IsCancellationRequested
                    && args.Length > 1 && args[1].ToString().Contains(targetState, StringComparison.Ordinal),
                () => Task.CompletedTask, after: () =>
                {
                    if (mode == "lost-inventory") { throw new IOException("lost inventory acknowledgement"); }
                    cancellation.Cancel();
                    return Task.CompletedTask;
                });
            connection = Substitute.For<IConnectionMultiplexer>();
            connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(delayed);
        }
        var store = new SourceInventoryStore(connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "retry"));
        var prior = new IngestionInput
        {
            TenantId = tenant, CaseId = caseId, SourceUri = input.SourceUri, SourceType = type, PayloadReference = reference,
            ContentType = "application/octet-stream", IngestedBy = "test",
        };
        var client = Substitute.For<IDaprWorkflowClient>();
        var delete = new DeleteCaseProjectionActivity(redis.Connection, graph.Connection, _graphQueries, workflowClient: client, payloadStore: payloads);
        async Task<CaseDeletionProjectionInput> AcceptDeletionAsync()
        {
            (await service.DeleteCaseAsync(tenant, caseId, token)).ShouldBeTrue();
            return schedules.ReceivedCalls().Last().GetArguments()[2].ShouldBeOfType<CaseDeletionProjectionInput>();
        }

        var accepted = mode == "accepted" ? await AcceptDeletionAsync() : null;
        int reads = 0;
        client.GetWorkflowStateAsync(owner, true, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            if (++reads == 2)
            {
                (await registry.GetAsync(tenant, unit, token)).ShouldBeNull();
                if (mode is "claimed" or "accepted" or "event")
                {
                    (await delete.RunAsync(null!, accepted ?? await AcceptDeletionAsync())).ShouldBeTrue();
                }
            }
            return SourceInventoryProducerIntegrationTests.State(prior, WorkflowRuntimeStatus.Failed, instanceId: owner);
        });
        string? attempt = null;
        IngestionInput? captured = null;
        client.ScheduleNewWorkflowAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IngestionInput>(), null, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                attempt = call.ArgAt<string>(1);
                captured = call.Arg<IngestionInput>();
                captured.FailedRetry!.MemoryUnitId.ShouldBe(unit);
                return mode switch
                {
                    "lost-reply" or "replacement" or "lookup" => Task.FromException<string>(new IOException("lost start acknowledgement")),
                    "ambiguous" or "timeout" => Task.FromException<string>(new TimeoutException()),
                    _ => Task.FromResult(attempt),
                };
            });
        var tracking = Substitute.For<IIngestionWorkflowInFlightRegistry>();
        tracking.TrackAsync(Arg.Any<IngestionWorkflowInFlightEntry>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            if (mode == "preparing") { (await delete.RunAsync(null!, await AcceptDeletionAsync())).ShouldBeTrue(); }
            if (mode == "rejected") { throw new InvalidOperationException("tracking-refused"); }
        });

        var durable = new RedisIngestionWorkflowInFlightRegistry(redis.Connection);
        if (recovering) { await durable.MarkInitializedAsync(token); }
        var scheduler = new DaprIngestionWorkflowScheduler(client, payloads,
            new IngestionWorkflowConfigurationCapture(Options.Create(new IngestionSettings()), Options.Create(new NaturalLanguageDescriptionOptions())),
            new WorkflowTraceContextCapture(), recovering ? durable : tracking, TimeProvider.System, NullLogger<DaprIngestionWorkflowScheduler>.Instance, store);
        var coordinator = new ReIngestionCoordinator(registry, payloads, scheduler, NullLogger<ReIngestionCoordinator>.Instance);
        Task<ReIngestionAttemptResult> RetryAsync() => coordinator.TryScheduleAsync(tenant, caseId, unit, token);
        if (recovering)
        {
            if (mode is "cancel" or "cancel-admission")
            {
                await Should.ThrowAsync<OperationCanceledException>(() => coordinator.TryScheduleAsync(tenant, caseId, unit, cancellation.Token));
                attempt.ShouldBeNull();
                var entry = (await store.ReadAsync(tenant, input.SourceUri, null, 100, token)).Entries.ShouldHaveSingleItem();
                entry.SchedulingState.ShouldBe("Unscheduled");
                (await durable.ListAsync(token)).ShouldNotContain(item => item.InstanceId == entry.WorkflowInstanceId);
                (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
                (await RetryAsync()).Outcome.ShouldBe(ReIngestionAttemptOutcome.Scheduled);
                attempt.ShouldNotBe(entry.WorkflowInstanceId);
                captured!.FailedRetry!.PreviousWorkflowInstanceId.ShouldBe(owner);
                (await store.SettleUndispatchedRetryAsync(entry.WorkflowInstanceId!, captured, token)).ShouldBeFalse();
            }
            else
            {
                if (mode == "timeout") { await Should.ThrowAsync<TimeoutException>(RetryAsync); }
                else { await Should.ThrowAsync<IOException>(RetryAsync); }
                (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
                (await RetryAsync()).Outcome.ShouldBe(ReIngestionAttemptOutcome.Conflict);
            }
            string id = attempt.ShouldNotBeNull();
            using var restarted = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
            var recovered = new RedisIngestionWorkflowInFlightRegistry(restarted);
            (await recovered.IsInitializedAsync(token)).ShouldBeTrue();
            (await recovered.ListAsync(token)).ShouldContain(item => item.InstanceId == id && item.TenantId == tenant);
            var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
            var gate = new WorkflowReplaySafetyHostedService(client, recovered, NullLogger<WorkflowReplaySafetyHostedService>.Instance, clock);
            (await gate.TryCountInFlightAsync(token)).Count.ShouldBe(1);
            clock.Advance(WorkflowReplaySafetyHostedService.TotalTimeout);
            (await gate.TryCountInFlightAsync(token)).Count.ShouldBe(0);
            (await recovered.ListAsync(token)).ShouldContain(item => item.InstanceId == id);
            client.GetWorkflowStateAsync(id, false, Arg.Any<CancellationToken>()).Returns(
                SourceInventoryProducerIntegrationTests.State(captured, WorkflowRuntimeStatus.Running, instanceId: id),
                SourceInventoryProducerIntegrationTests.State(captured, WorkflowRuntimeStatus.Completed, instanceId: id));
            (await gate.TryCountInFlightAsync(token)).Count.ShouldBe(1);
            (await gate.TryCountInFlightAsync(token)).Count.ShouldBe(0);
            (await recovered.ListAsync(token)).ShouldNotContain(item => item.InstanceId == id);
            if (mode is "lost-reply" or "lost-inventory" or "replacement" or "lookup")
            {
                var restored = (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
                var restartedStore = new SourceInventoryStore(restarted, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "retry"));
                var restartedScheduler = new DaprIngestionWorkflowScheduler(client, payloads,
                    new IngestionWorkflowConfigurationCapture(Options.Create(new IngestionSettings()), Options.Create(new NaturalLanguageDescriptionOptions())),
                    new WorkflowTraceContextCapture(), recovered, TimeProvider.System, NullLogger<DaprIngestionWorkflowScheduler>.Instance, restartedStore);
                var publicView = new FailedUnitsRegistry(restarted, NullLogger<FailedUnitsRegistry>.Instance, restartedScheduler);
                var afterRestart = new ReIngestionCoordinator(publicView, payloads, restartedScheduler, NullLogger<ReIngestionCoordinator>.Instance);
                var success = new IngestionResult(unit, MemoryUnitStatus.Indexed, DateTimeOffset.UtcNow, false, null);
                client.GetWorkflowStateAsync(id, true, Arg.Any<CancellationToken>()).Returns(
                    SourceInventoryProducerIntegrationTests.State(captured, WorkflowRuntimeStatus.Completed, success, id));
                (await publicView.GetSummaryAsync(tenant, unit, token)).ShouldNotBeNull();
                await restartedStore.RecordCandidateAsync(tenant, input.SourceUri, id, unit, token);
                await restartedStore.CompleteAsync(tenant, input.SourceUri, id, caseId, unit, token);
                string pointer = DedupKeyBuilder.BuildKey(tenant, caseId, input.SourceUri);
                await db.StringSetAsync(pointer, unit);
                client.GetWorkflowStateAsync(id, true, Arg.Any<CancellationToken>()).Returns(
                    SourceInventoryProducerIntegrationTests.State(captured! with { TenantId = control }, WorkflowRuntimeStatus.Completed, success, id),
                    SourceInventoryProducerIntegrationTests.State(captured, WorkflowRuntimeStatus.Completed, success with { Status = MemoryUnitStatus.Failed }, id),
                    SourceInventoryProducerIntegrationTests.State(captured, WorkflowRuntimeStatus.Completed, success, id));
                (await publicView.GetSummaryAsync(tenant, unit, token)).ShouldNotBeNull();
                (await publicView.ListAsync(tenant, caseId, 50, 0, token)).TotalCount.ShouldBe(1);
                if (mode == "replacement")
                {
                    (await persist.RunAsync(null!, failure with { FailedAt = failure.FailedAt.AddMinutes(1), ErrorCode = "replacement" })).ShouldBeTrue();
                    (await ((IFailedUnitsRegistry)publicView).TrySettleRestoredAsync(restored, restartedScheduler, token)).ShouldBeFalse();
                    (await publicView.GetAsync(tenant, unit, token)).ShouldNotBeNull().ErrorCode.ShouldBe("replacement");
                }
                else
                {
                    if (mode == "lost-reply")
                    {
                        (await afterRestart.TryScheduleAsync(tenant, caseId, unit, token)).Outcome.ShouldBe(ReIngestionAttemptOutcome.Conflict);
                    }
                    if (mode == "lookup") { (await publicView.GetSummaryAsync(tenant, unit, token)).ShouldBeNull(); }
                    (await publicView.ListAsync(tenant, caseId, 50, 0, token)).TotalCount.ShouldBe(0);
                    (await publicView.GetAsync(tenant, unit, token)).ShouldBeNull();
                    (await afterRestart.TryScheduleAsync(tenant, caseId, unit, token)).Outcome.ShouldBe(ReIngestionAttemptOutcome.NotFound);
                }
                (await publicView.GetAsync(control, unit, token)).ShouldNotBeNull();
                (await db.StringGetAsync(pointer)).ToString().ShouldBe(unit);
                if (reference is not null)
                {
                    (await db.KeyExistsAsync(FailedUnitsRegistry.ClaimKey(tenant, unit))).ShouldBeTrue();
                    (await payloads.ReadAsync(reference, tenant, unit, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
                }
                await client.ReceivedWithAnyArgs(1).ScheduleNewWorkflowAsync(default!, default!, default!, default, default);
            }
            return;
        }

        if (type == SourceType.Event && mode != "event")
        {
            var peer = await payloads.SaveAsync(tenant, owner, WorkflowPayloadKind.SourceBytes, new byte[] { 4, 5 }, idSuffix: "peer", cancellationToken: token);
            var other = await payloads.SaveAsync(control, owner, WorkflowPayloadKind.SourceBytes, new byte[] { 1, 2, 3 }, idSuffix: "source", cancellationToken: token);
            string predecessor = owner;
            for (int n = 0; n < (mode == "successor" ? 1 : 2); n++)
            {
                (await RetryAsync()).Outcome.ShouldBe(ReIngestionAttemptOutcome.Scheduled);
                captured!.PayloadReference!.MemoryUnitId.ShouldBe(unit);
                await store.RecordCandidateAsync(tenant, input.SourceUri, attempt!, unit, token);
                var context = Substitute.For<WorkflowActivityContext>();
                context.InstanceId.Returns(attempt!);
                var successor = failure with { WorkflowInstanceId = attempt, PreviousWorkflowInstanceId = predecessor,
                    SourcePayloadReference = captured.PayloadReference, FailedAt = failure.FailedAt.AddSeconds(n + 1), ErrorMessage = "successor" };
                (await persist.RunAsync(context, successor)).ShouldBeTrue();
                (await persist.RunAsync(null!, failure)).ShouldBeTrue();
                (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull().SourcePayloadReference.ShouldBe(captured.PayloadReference);
                client.GetWorkflowStateAsync(attempt!, true, Arg.Any<CancellationToken>())
                    .Returns(SourceInventoryProducerIntegrationTests.State(captured, WorkflowRuntimeStatus.Failed, instanceId: attempt!));
                predecessor = attempt!;
            }
            if (mode is "restore" or "reclaim")
            {
                var claim = (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
                (await registry.RemoveAsync(claim, token)).ShouldBeTrue();
                if (mode == "restore") { await registry.RestoreAsync(claim, token); }
            }
            string key = FailedUnitsRegistry.ClaimKey(tenant, unit);
            if (mode == "forged")
            {
                string retained = (await db.StringGetAsync(key)).ToString();
                await db.StringSetAsync(key, retained.Replace(tenant, control, StringComparison.Ordinal));
                (await service.DeleteCaseAsync(tenant, caseId, token)).ShouldBeFalse();
                (await payloads.ReadAsync(reference!, tenant, owner, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
                await db.StringSetAsync(key, retained);
            }
            var whole = await AcceptDeletionAsync();
            whole.MemoryUnitIds.ShouldHaveSingleItem().ShouldBe(unit);
            (await service.DeleteMemoryUnitAsync(tenant, caseId, unit, token)).ShouldBeTrue();
            var single = schedules.ReceivedCalls().Last().GetArguments()[2].ShouldBeOfType<MemoryUnitDeletionProjectionInput>();
            var erase = new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, _graphQueries, workflowClient: client, payloadStore: payloads);
            if (mode == "pending")
            {
                var ledger = new WorkflowPayloadLedger(redis.Connection);
                string pending = await ledger.BeginAsync(reference!, token);
                await Should.ThrowAsync<InvalidOperationException>(() => delete.RunAsync(null!, whole));
                (await db.KeyExistsAsync(key)).ShouldBeTrue();
                await ledger.CompleteWriteAsync(reference!, pending, token);
            }
            if (mode is "restore" or "reclaim") { (await erase.RunAsync(null!, single)).ShouldBeTrue(); }
            (await delete.RunAsync(null!, whole)).ShouldBeTrue();
            (await erase.RunAsync(null!, single)).ShouldBeTrue();
            (await db.KeyExistsAsync(key)).ShouldBeFalse();
            (await db.SetLengthAsync(WorkflowPayloadLedger.Key(tenant, owner))).ShouldBe(1);
            (await db.SetLengthAsync(WorkflowPayloadLedger.Key(tenant, unit))).ShouldBe(0);
            foreach (var source in new[] { reference!, captured!.PayloadReference! })
            {
                (await Should.ThrowAsync<WorkflowPayloadException>(() => payloads.ReadAsync(source, tenant, source.MemoryUnitId, WorkflowPayloadKind.SourceBytes, token)))
                    .ErrorCode.ShouldBe("PAYLOAD_NOT_FOUND");
            }
            (await payloads.ReadAsync(peer, tenant, owner, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([4, 5]);
            await Should.ThrowAsync<InvalidOperationException>(() => new WorkflowPayloadLedger(redis.Connection).BeginAsync(reference!, token));
            (await payloads.SaveAsync(tenant, owner, WorkflowPayloadKind.SourceBytes, new byte[] { 4, 5 },
                idSuffix: "peer", cancellationToken: token)).ShouldBe(peer);
            (await payloads.ReadAsync(other, control, owner, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
            return;
        }
        if (mode == "foreign")
        {
            string key = UnitOwnershipAuthority.ProducerScopeKey(tenant, unit);
            await db.StringSetAsync(key, UnitOwnershipAuthority.ProducerScope(tenant, unit, "foreign", string.Empty));
            (await RetryAsync()).Outcome.ShouldBe(ReIngestionAttemptOutcome.Conflict);
            (await service.DeleteCaseAsync(tenant, caseId, token)).ShouldBeFalse();
            (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
            (await payloads.ReadAsync(reference!, tenant, unit, WorkflowPayloadKind.SourceBytes, token)).ShouldBe([1, 2, 3]);
            await db.KeyDeleteAsync(key);
            (await delete.RunAsync(null!, await AcceptDeletionAsync())).ShouldBeTrue();
            (await db.SetLengthAsync(WorkflowPayloadLedger.Key(tenant, unit))).ShouldBe(0);
            return;
        }

        if (mode is "ambiguous" or "rejected")
        {
            if (mode == "ambiguous") { await Should.ThrowAsync<TimeoutException>(RetryAsync); }
            else { await Should.ThrowAsync<InvalidOperationException>(RetryAsync); }
            (await registry.GetSummaryAsync(tenant, unit, token)).ShouldNotBeNull();
        }
        else
        {
            (await RetryAsync()).Outcome.ShouldBe(mode is "claimed" or "preparing" or "accepted" or "event"
                ? ReIngestionAttemptOutcome.Conflict : ReIngestionAttemptOutcome.Scheduled);
        }

        reads.ShouldBe(2);
        (attempt is null).ShouldBe(mode is "claimed" or "preparing" or "accepted" or "event" or "rejected");
        var projection = input with { Revision = null, SourceType = SourceType.Url, CausationId = null };
        if (mode is not ("claimed" or "preparing" or "accepted" or "event"))
        {
            var scheduled = await AcceptDeletionAsync();
            if (mode is "candidate" or "writing" or "completed")
            {
                if (reference is null) { scheduled.MemoryUnitIds.ShouldBeEmpty(); }
                else { scheduled.MemoryUnitIds.ShouldHaveSingleItem().ShouldBe(unit); }
                await store.RecordCandidateAsync(tenant, input.SourceUri, attempt!, unit, token);
                await store.RecordCandidateAsync(tenant, input.SourceUri, attempt!, unit, token);
                if (reference is null)
                {
                    await Should.ThrowAsync<InvalidOperationException>(() => delete.RunAsync(null!, scheduled));
                    (await db.KeyExistsAsync(tenant + ":case:" + caseId)).ShouldBeTrue();
                    scheduled = await AcceptDeletionAsync();
                }
                scheduled.MemoryUnitIds.ShouldHaveSingleItem().ShouldBe(unit);
                if (mode == "candidate")
                {
                    string producer = UnitOwnershipAuthority.ProducerScopeKey(tenant, unit);
                    RedisValue scope = await db.StringGetAsync(producer);
                    (await db.KeyDeleteAsync(producer)).ShouldBeTrue();
                    (await Should.ThrowAsync<RedisServerException>(() => delete.RunAsync(null!, scheduled))).Message.ShouldContain("unit-ownership-producer-conflict");
                    (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
                    await db.StringSetAsync(producer, scope);
                }
                if (mode == "writing")
                {
                    string pending = await TenantIngestionOwnership.BeginOperationAsync(db, tenant, token, projection);
                    (await Should.ThrowAsync<RedisServerException>(() => delete.RunAsync(null!, scheduled))).Message.ShouldContain("projection-graph-write-unresolved");
                    (await TenantIngestionOwnership.CompleteOperationAsync(db, tenant, pending, token)).ShouldBeTrue();
                }
                if (mode != "candidate")
                {
                    await WriteAsync("graph", projection, unit, 1);
                    await store.CompleteAsync(tenant, input.SourceUri, attempt!, caseId, unit, token);
                }
            }

            (await delete.RunAsync(null!, scheduled)).ShouldBeTrue();
            (await delete.RunAsync(null!, scheduled)).ShouldBeTrue();
        }

        if (reference is not null)
        {
            (await Should.ThrowAsync<WorkflowPayloadException>(() => payloads.ReadAsync(reference, tenant, owner, WorkflowPayloadKind.SourceBytes, token)))
                .ErrorCode.ShouldBe("PAYLOAD_NOT_FOUND");
            (await db.SetLengthAsync(WorkflowPayloadLedger.Key(tenant, owner))).ShouldBe(0);
            (await db.KeyExistsAsync(FailedUnitsRegistry.ClaimKey(tenant, unit))).ShouldBeFalse();
        }

        (await db.KeyExistsAsync(PersistFailedUnitActivity.BuildCaseFenceKey(tenant, caseId))).ShouldBeTrue();
        (await db.KeyExistsAsync(tenant + ":case:" + caseId)).ShouldBeFalse();
        (await db.KeyExistsAsync(SourceInventoryStore.RetryCandidates(tenant, caseId))).ShouldBeFalse();
        if (attempt is not null)
        {
            await Should.ThrowAsync<FailedRetryEligibilityException>(() => store.RecordCandidateAsync(tenant, input.SourceUri, attempt, unit, token));
            var activity = new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance);
            await activity.RecordEventAsync(tenant, caseId, CaseActivityEventType.IngestionFailed, "actor", "failed", unit, token);
            (await db.KeyExistsAsync([tenant + ":case:" + caseId + ":activity", tenant + ":case:" + caseId + ":activity:summary"])).ShouldBe(0);
        }
        if (mode == "claimed")
        {
            await Should.ThrowAsync<FailedRetryEligibilityException>(() => store.AdmitFailedRetryAsync(
                CaseAndMemoryUnitIdIssuer.Issue(), prior with { FailedRetry = new(unit, unit) }, null, token));
        }
        await Should.ThrowAsync<InvalidOperationException>(() => WriteAsync("graph", projection, unit, 1));
        await Should.ThrowAsync<InvalidOperationException>(() => WriteAsync("graph", input, unit, 1));
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        (await target.QueryAsync("MATCH (:Case {id:$case})-[:CONTAINS]->(m:MemoryUnit {id:$id}) RETURN m.id",
            new Dictionary<string, object> { ["case"] = caseId, ["id"] = unit })).Count.ShouldBe(0);
        await WriteAsync("graph", projection with { TenantId = control }, unit, 1);
        await AssertGraphEdgeCountsAsync(new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(control), unit, 1, 0, 0);
        (await registry.GetSummaryAsync(control, unit, token)).ShouldNotBeNull();
    }

    /// <summary>A failure can precede all projections. Discovery alone cannot authorize erasure.</summary>
    [Theory]
    [InlineData("case")]
    [InlineData("unit")]
    [InlineData("duplicate")]
    [InlineData("orphan-index")]
    [InlineData("foreign")]
    [InlineData("replaced")]
    [InlineData("missing")]
    [InlineData("oversized")]
    [InlineData("late")]
    [InlineData("restore-before")]
    [InlineData("restore-after")]
    [InlineData("first-after")]
    public async Task DeletionDiscoversAndFencesPreIndexFailures(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        Provision("syntactic", tenant);
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        var input = Input(tenant, caseId, unit, new(5, 1, 1), "current");
        await db.HashSetAsync(tenant + ":case:" + caseId, "name", "test");
        if (mode == "duplicate") { await WriteAsync("syntactic", input, unit, 1); }
        var persist = new PersistFailedUnitActivity(redis.Connection, NullLogger<PersistFailedUnitActivity>.Instance);
        var failure = new FailedUnitInput(tenant, caseId, unit, input.SourceUri, SourceType.File, "test", null,
            "indexing", "failed", null, 1, null, DateTimeOffset.UtcNow);
        (await persist.RunAsync(null!, failure)).ShouldBeTrue();
        (await persist.RunAsync(null!, failure with { TenantId = control })).ShouldBeTrue();
        var registry = new FailedUnitsRegistry(redis.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        var original = (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        string hash = PersistFailedUnitActivity.BuildHashKey(tenant, unit);
        string index = PersistFailedUnitActivity.BuildSortedSetKey(tenant, caseId);
        if (mode == "foreign") { await db.HashSetAsync(hash, "tenantId", control); }
        if (mode == "orphan-index") { await db.KeyDeleteAsync(hash); }
        if (mode == "oversized")
        {
            await db.SortedSetAddAsync(index, Enumerable.Range(0, SourcePublicationVisibility.KeyCapacity)
                .Select(i => new SortedSetEntry($"extra-{i}", i)).ToArray());
        }
        var commands = Substitute.For<IMemoriesCommandStore>();
        var schedules = Substitute.For<ICaseProjectionWorkflowScheduler>();
        var service = new CaseService(redis.Connection, graph.Connection, _graphQueries,
            new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance), null!,
            Substitute.For<Dapr.Actors.Client.IActorProxyFactory>(), NullLogger<CaseService>.Instance, commands, schedules);
        bool individual = mode is "unit" or "missing";
        bool accepted = mode is not ("orphan-index" or "foreign" or "oversized");
        (individual ? await service.DeleteMemoryUnitAsync(tenant, caseId, unit, token)
            : await service.DeleteCaseAsync(tenant, caseId, token)).ShouldBe(accepted);
        commands.ReceivedCalls().Count().ShouldBe(accepted ? 1 : 0);
        schedules.ReceivedCalls().Count().ShouldBe(accepted ? 1 : 0);
        if (accepted)
        {
            var scheduled = schedules.ReceivedCalls().Single().GetArguments()[2];
            if (scheduled is CaseDeletionProjectionInput whole) { whole.MemoryUnitIds.ShouldHaveSingleItem().ShouldBe(unit); }
            var client = Substitute.For<IDaprWorkflowClient>();
            Task<bool> DeleteAsync() => scheduled is CaseDeletionProjectionInput all
                ? new DeleteCaseProjectionActivity(redis.Connection, graph.Connection, _graphQueries, workflowClient: client).RunAsync(null!, all)
                : new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, _graphQueries, workflowClient: client)
                    .RunAsync(null!, scheduled.ShouldBeOfType<MemoryUnitDeletionProjectionInput>());
            string late = CaseAndMemoryUnitIdIssuer.Issue();
            var delayed = failure with { MemoryUnitId = late };
            FailedUnitRecord? claim = null;
            if (mode is "restore-before" or "restore-after")
            {
                (await persist.RunAsync(null!, delayed)).ShouldBeTrue();
                claim = (await registry.GetAsync(tenant, late, token)).ShouldNotBeNull();
                (await registry.RemoveAsync(claim, token)).ShouldBeTrue();
            }
            if (mode is "late" or "restore-before")
            {
                if (claim is null) { (await persist.RunAsync(null!, delayed)).ShouldBeTrue(); }
                else { await registry.RestoreAsync(claim, token); }
                await Should.ThrowAsync<InvalidOperationException>(DeleteAsync);
                (await db.KeyExistsAsync(tenant + ":case:" + caseId)).ShouldBeTrue();
                (await registry.GetSummaryAsync(tenant, late, token)).ShouldNotBeNull();
                (await registry.ListAsync(tenant, caseId, 10, 0, token)).Units.ShouldHaveSingleItem().MemoryUnitId.ShouldBe(late);
            }
            else if (mode is "replaced" or "missing")
            {
                (await registry.RemoveAsync(original, token)).ShouldBeTrue();
                if (mode == "replaced") { await registry.RestoreAsync(original, token); }
                await Should.ThrowAsync<InvalidOperationException>(DeleteAsync);
                (await db.HashExistsAsync(hash, "restorationId")).ShouldBe(mode == "replaced");
                (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
            }
            else
            {
                (await DeleteAsync()).ShouldBeTrue();
                (await DeleteAsync()).ShouldBeTrue();
                (await registry.GetSummaryAsync(tenant, unit, token)).ShouldBeNull();
                (await registry.GetAsync(tenant, unit, token)).ShouldBeNull();
                var page = await registry.ListAsync(tenant, caseId, 10, 0, token);
                page.Units.ShouldBeEmpty();
                page.TotalCount.ShouldBe(0);
                (await db.KeyExistsAsync(tenant + ":case:" + caseId)).ShouldBe(individual);
                if (mode is "restore-after" or "first-after")
                {
                    if (claim is not null)
                    {
                        (await Should.ThrowAsync<InvalidOperationException>(() => registry.RestoreAsync(claim, token)))
                            .Message.ShouldBe("failed-unit-restore-fenced");
                    }
                    (await persist.RunAsync(null!, delayed)).ShouldBeFalse();
                    (await DeleteAsync()).ShouldBeTrue();
                    (await registry.GetSummaryAsync(tenant, late, token)).ShouldBeNull();
                    (await registry.GetAsync(tenant, late, token)).ShouldBeNull();
                    (await registry.ListAsync(tenant, caseId, 10, 0, token)).TotalCount.ShouldBe(0);
                    string fence = PersistFailedUnitActivity.BuildCaseFenceKey(tenant, caseId);
                    (await db.SetContainsAsync(TenantIngestionOwnership.Key(tenant), fence)).ShouldBeTrue();
                    await TenantIngestionOwnership.PurgeAsync(redis.Connection, tenant, null, token);
                    (await db.KeyExistsAsync(fence)).ShouldBeFalse();
                    (await persist.RunAsync(null!, delayed with { TenantId = control })).ShouldBeTrue();
                    (await registry.GetAsync(control, late, token)).ShouldNotBeNull();
                }
            }
        }
        else
        {
            (await db.SortedSetScoreAsync(index, unit)).ShouldNotBeNull();
            (await db.KeyExistsAsync(hash)).ShouldBe(mode != "orphan-index");
        }
        (await registry.GetSummaryAsync(control, unit, token)).ShouldNotBeNull();
        (await registry.ListAsync(control, caseId, 10, 0, token)).Units.Count
            .ShouldBe(mode is "restore-after" or "first-after" ? 2 : 1);
    }

    /// <summary>Failure hash and case index are governed by the same terminal fence as projections.</summary>
    [Theory]
    [InlineData("terminal")]
    [InlineData("case")]
    [InlineData("tenant")]
    [InlineData("orphan-index")]
    [InlineData("replaced")]
    [InlineData("compensation")]
    public async Task TerminalDeletionOwnsTheExactFailureClaim(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        Provision("syntactic", tenant);
        await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
        var input = Input(tenant, caseId, unit, new(5, 1, 1), "current");
        await WriteAsync("syntactic", input, unit, 1);
        var persist = new PersistFailedUnitActivity(redis.Connection, NullLogger<PersistFailedUnitActivity>.Instance);
        var failure = new FailedUnitInput(tenant, caseId, unit, input.SourceUri, SourceType.File, "test", null,
            "indexing", "failed", null, 1, null, DateTimeOffset.UtcNow);
        (await persist.RunAsync(null!, failure)).ShouldBeTrue();
        (await persist.RunAsync(null!, failure with { TenantId = control })).ShouldBeTrue();
        var registry = new FailedUnitsRegistry(redis.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        var original = (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        string hash = PersistFailedUnitActivity.BuildHashKey(tenant, unit);
        string index = PersistFailedUnitActivity.BuildSortedSetKey(tenant, caseId);
        if (mode == "case") { await db.HashSetAsync(hash, "caseId", "foreign"); }
        if (mode == "tenant") { await db.HashSetAsync(hash, "tenantId", control); }
        if (mode == "orphan-index") { await db.KeyDeleteAsync(hash); }
        var connection = Substitute.For<IConnectionMultiplexer>();
        var intercepted = RetryDatabaseInterception.Create(db, (_, args) => mode == "replaced" && args.Length > 16 && args[16] == "fence",
            async () =>
            {
                (await registry.RemoveAsync(original, token)).ShouldBeTrue();
                await registry.RestoreAsync(original, token);
            });
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(intercepted);
        var deletion = new DeleteMemoryUnitProjectionActivity(connection, graph.Connection, _graphQueries, workflowClient: Substitute.For<IDaprWorkflowClient>());
        Task<bool> DeleteAsync() => deletion.RunAsync(null!, new(tenant, caseId, unit, []) { Revision = mode == "compensation" ? input.Revision : null });
        if (mode == "terminal")
        {
            (await DeleteAsync()).ShouldBeTrue();
            (await DeleteAsync()).ShouldBeTrue();
            (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeTrue();
            (await persist.RunAsync(null!, failure)).ShouldBeFalse();
            await Should.ThrowAsync<InvalidOperationException>(() => registry.RestoreAsync(original, token));
            (await registry.GetAsync(tenant, unit, token)).ShouldBeNull();
            (await registry.GetSummaryAsync(tenant, unit, token)).ShouldBeNull();
            var page = await registry.ListAsync(tenant, caseId, 10, 0, token);
            page.Units.ShouldBeEmpty();
            page.TotalCount.ShouldBe(0);
        }
        else
        {
            if (mode == "compensation") { (await DeleteAsync()).ShouldBeTrue(); }
            else
            {
                var error = await Should.ThrowAsync<RedisServerException>(DeleteAsync);
                error.Message.ShouldContain(mode == "replaced" ? "failed-unit-changed" : "failed-unit-erasure-owner-invalid");
                await AssertStoredAsync("syntactic", input, unit);
            }
            if (mode == "replaced") { (await db.HashExistsAsync(hash, "restorationId")).ShouldBeTrue(); }
            (await db.KeyExistsAsync(hash)).ShouldBe(mode != "orphan-index");
            (await db.SortedSetScoreAsync(index, unit)).ShouldNotBeNull();
            (await db.KeyExistsAsync(SourcePublicationVisibility.Tombstone(tenant, unit))).ShouldBeFalse();
        }
        (await registry.GetSummaryAsync(control, unit, token)).ShouldNotBeNull();
        (await registry.ListAsync(control, caseId, 10, 0, token)).Units.ShouldHaveSingleItem();
    }

    /// <summary>Only the exact unversioned syntax owner can publish this retained payload.</summary>
    [Theory]
    [InlineData("match")]
    [InlineData("tenantId")]
    [InlineData("caseId")]
    [InlineData("id")]
    [InlineData("missing")]
    [InlineData("memoryUnitId")]
    [InlineData("malformed")]
    [InlineData("wrong-payload-case")]
    [InlineData("foreign-vector")]
    [InlineData("newer-vector")]
    public async Task UnversionedRetryRevalidatesOwnershipAfterReadingPayload(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), control = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        var db = redis.Connection.GetDatabase();
        Provision("syntactic", tenant);
        Provision("vector", tenant);
        var input = Input(tenant, caseId, unit, new(5, 1, 1), "contents") with { Revision = null };
        await WriteAsync("syntactic", input, unit, 1);
        var queue = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var old = new FailedNaturalLanguageEmbeddingRecord(tenant, unit, "retained", "event", null, caseId, "provider", "model", 1, 1, 0);
        await queue.EnqueueAsync(old, token);
        var read = await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentPayloadAsync(db, tenant, unit);
        read.Record.ShouldBe(old);
        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        string vector = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit);
        string other = IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(control, unit);
        await db.HashSetAsync(other, "caseId", "unrelated");
        if (mode == "missing") { await db.HashDeleteAsync(syntax, "id"); }
        if (mode == "malformed") { await db.StringSetAsync(syntax, "invalid"); }
        if (mode is "tenantId" or "id" or "memoryUnitId" or "caseId") { await db.HashSetAsync(syntax, mode, "foreign"); }
        if (mode is "foreign-vector" or "newer-vector")
        {
            await WriteAsync("vector", input with { Revision = mode == "newer-vector" ? new(7, 1, 1) : null }, unit, 1, "nl");
            if (mode == "foreign-vector") { await db.HashSetAsync(vector, "caseId", "foreign"); }
        }
        byte[]? before = (byte[]?)await db.ExecuteAsync("DUMP", vector);
        var activity = new IndexNaturalLanguageSemanticActivity(redis.Connection, NullLogger<IndexNaturalLanguageSemanticActivity>.Instance);
        Task PublishAsync() => activity.RunRetryAsync(new NaturalLanguageIndexInput
        {
            TenantId = tenant, CaseId = mode == "wrong-payload-case" ? "foreign" : caseId, MemoryUnitId = unit,
            EmbeddingVector = input.EmbeddingVector, EmbeddingProvider = input.EmbeddingProvider, EmbeddingModel = input.EmbeddingModel,
            EmbeddingDimensions = input.EmbeddingDimensions, NaturalLanguageDescription = "retry", ConfidenceSource = ConfidenceSource.Constant,
        }, read.Payload!);

        if (mode == "match")
        {
            await PublishAsync();
            await PublishAsync();
            (await db.HashGetAsync(vector, "caseId")).ToString().ShouldBe(caseId);
            (await db.HashGetAsync(vector, "naturalLanguageDescription")).ToString().ShouldBe("retry");
        }
        else
        {
            if (mode is not ("foreign-vector" or "newer-vector" or "wrong-payload-case"))
            {
                (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, unit)).ShouldBeNull();
                var peer = old with { MemoryUnitId = CaseAndMemoryUnitIdIssuer.Issue(), QueuedAtTicks = 2 };
                await WriteAsync("syntactic", input with { MemoryUnitId = peer.MemoryUnitId }, peer.MemoryUnitId, 1);
                await queue.EnqueueAsync(peer, token);
                (await queue.SelectHostedBatchAsync(tenant, 1, true, token)).ShouldHaveSingleItem().ShouldBe(peer);
            }
            await Should.ThrowAsync<RetryPublicationRejectedException>(PublishAsync);
            ((byte[]?)await db.ExecuteAsync("DUMP", vector)).ShouldBe(before);
        }
        (await db.HashGetAsync(other, "caseId")).ToString().ShouldBe("unrelated");
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant), unit)).ToString().ShouldBe(read.Payload);
    }

    /// <summary>Case correction must leave independent producers and all their stored output coherent.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, false, "dead")]
    [InlineData(false, false, false, "completed")]
    [InlineData(false, false, false, "incremented")]
    [InlineData(false, false, false, "legacy")]
    [InlineData(false, false, false, "replacement")]
    [InlineData(false, false, false, "score")]
    [InlineData(false, false, false, "foreign")]
    [InlineData(false, false, false, "versioned")]
    public async Task CrossCaseCorrectionRequiresAnUnboundCompatibilityUnit(bool bound, bool legacyRetry = false,
        bool historical = false, string mode = "live")
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = NewTenant(), unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        string next = CaseAndMemoryUnitIdIssuer.Issue(), control = NewTenant();
        var db = redis.Connection.GetDatabase();
        Provision("syntactic", tenant);
        Provision("vector", tenant);
        var input = Input(tenant, caseId, unit, new(5, 1, 1), "current") with { CausationId = null, Revision = null };
        var settings = Options.Create(new IngestionSettings
        {
            OwnershipGeneration = Guid.NewGuid().ToString("N"),
            OwnershipWriterExclusionEvidenceId = "owned-disposable-writers-excluded",
        });
        var store = new SourceInventoryStore(redis.Connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), "correction"), settings);
        var admission = new IngestionInput
        {
            TenantId = tenant, CaseId = caseId, SourceUri = input.SourceUri,
            ContentType = "text/plain", SourceType = SourceType.File, IngestedBy = "fixture",
        };
        string attempt = CaseAndMemoryUnitIdIssuer.Issue();
        var legacy = admission with { FailedRetry = new(unit, unit) };
        if (bound && !legacyRetry)
        {
            await store.AdmitAsync(unit, admission, token, ownershipGeneration: settings.Value.OwnershipGeneration);
            await store.RecordCandidateAsync(tenant, input.SourceUri, unit, unit, token);
        }
        else
        {
            await OwnedSemanticInventory.ReconcileAsync(db, tenant, unit);
            if (bound)
            {
                await store.AdmitFailedRetryAsync(attempt, legacy, null, token);
                if (historical)
                {
                    await store.SetSchedulingAsync(tenant, input.SourceUri, attempt, "Scheduling", token);
                    await store.RecordCandidateAsync(tenant, input.SourceUri, attempt, unit, token);
                    (await db.KeyDeleteAsync(UnitOwnershipAuthority.ProducerScopeKey(tenant, unit))).ShouldBeTrue();
                }
            }
        }
        string other = UnitOwnershipAuthority.ProducerScopeKey(control, unit);
        await db.StringSetAsync(other, UnitOwnershipAuthority.ProducerScope(control, unit, caseId, string.Empty));
        await db.HashSetAsync(tenant + ":case:" + caseId, "tenantId", tenant);
        await db.HashSetAsync(tenant + ":case:" + next, "tenantId", tenant);
        await WriteAsync("syntactic", input, unit, 1);
        await WriteAsync("graph", input, unit, 1);
        await WriteAsync("derived", input, unit, 1);
        var service = new RedisDerivedStoreService(redis.Connection, graph.Connection, TimeProvider.System);
        string syntax = IndexSchemaDefinitions.BuildSyntacticKey(tenant, unit);
        (await db.HashGetAsync(syntax, "id")).ToString().ShouldBe(unit);
        await db.HashSetAsync(syntax, "memoryUnitId", unit);
        await service.FinalizeBindingAsync(tenant, new("association-1", "intake-1", 1, caseId, 0,
            [new DerivedStoreBindingEntry(DerivedStoreRecordKind.Message, 0, unit)]), token);
        var queue = new FailedNaturalLanguageEmbeddingRegistry(redis.Connection, NullLogger<FailedNaturalLanguageEmbeddingRegistry>.Instance);
        var old = new FailedNaturalLanguageEmbeddingRecord(tenant, unit, "retained", "event", null, caseId, "provider", "model", 1, 1, 0);
        await queue.EnqueueAsync(old, token);
        var read = await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentPayloadAsync(db, tenant, unit);
        read.Record.ShouldBe(old);
        string live = FailedNaturalLanguageEmbeddingRegistry.LiveKey(tenant);
        string payloads = FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(tenant);
        string dead = FailedNaturalLanguageEmbeddingRegistry.DeadKey(tenant);
        string deadPayloads = FailedNaturalLanguageEmbeddingRegistry.DeadPayloadKey(tenant);
        var peer = old with { TenantId = control };
        await queue.EnqueueAsync(peer, token);
        if (mode == "dead") { (await queue.IncrementAttemptsAsync(old, 1, token)).ShouldBeTrue(); }
        if (mode == "legacy")
        {
            await db.SortedSetAddAsync(live, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(old with { QueuedAtTicks = 2 }), 2);
            await db.SortedSetAddAsync(dead, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(old with { QueuedAtTicks = 3 }), 3);
        }
        bool conflict = mode is "foreign" or "versioned";
        if (conflict)
        {
            await db.SortedSetAddAsync(dead, unit, 1);
            await db.HashSetAsync(deadPayloads, unit, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(
                mode == "foreign" ? old with { TenantId = control } : old with { Revision = new(7, 1, 1) }));
        }
        string pointer = DedupKeyBuilder.BuildKey(tenant, caseId, input.SourceUri);
        string destination = DedupKeyBuilder.BuildKey(tenant, next, input.SourceUri);
        await db.StringSetAsync(pointer, unit);
        var start = await service.StartCorrectionAsync(tenant, new("association-1", "intake-1", "correction-1", 1, next), token);
        int regenerations = 0;
        var result = await service.ApplyCorrectionAsync(tenant, start.Status.OperationId, async (_, _, _) =>
        {
            regenerations++;
            (await Should.ThrowAsync<InvalidOperationException>(() => queue.EnqueueAsync(
                old with { QueuedAtTicks = 5 }, token))).Message.ShouldBe("nl-retry-correction-in-progress");
            (await Should.ThrowAsync<InvalidOperationException>(() => queue.EnqueueAsync(
                old with { CaseId = next, QueuedAtTicks = 5 }, token))).Message.ShouldBe("nl-retry-payload-scope");
            if (mode == "completed") { await queue.CompleteAsync(old, token); }
            if (mode == "incremented") { (await queue.IncrementAttemptsAsync(old, 2, token)).ShouldBeFalse(); }
            if (mode == "score") { await db.SortedSetAddAsync(live, unit, 99); }
            if (mode == "replacement")
            {
                await db.HashSetAsync(payloads, unit, FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(old with { TruncatedRawJsonPayload = "replacement" }));
            }
            // Other producers can advance the same source while this unit is under correction.
            for (int n = 0; n < 6; n++)
            {
                await store.AdmitAsync(CaseAndMemoryUnitIdIssuer.Issue(), admission, token);
            }
            (await Should.ThrowAsync<RedisServerException>(() => store.AdmitAsync(unit, admission, token)))
                .Message.ShouldContain("unit-ownership-producer-conflict");
            await Should.ThrowAsync<FailedRetryEligibilityException>(() => store.AdmitFailedRetryAsync(attempt, legacy, null, token));
            await Should.ThrowAsync<FailedRetryEligibilityException>(() => store.AdmitFailedRetryAsync(attempt, legacy with { CaseId = next }, null, token));
            var updated = input with { CaseId = next };
            await WriteAsync("syntactic", updated, unit, 1);
            await WriteAsync("vector", updated, unit, 1, "chunks");
            await WriteAsync("graph", updated, unit, 1);
        }, token);
        (await db.HashGetAsync(FailedNaturalLanguageEmbeddingRegistry.LivePayloadKey(control), unit)).ToString()
            .ShouldBe(FailedNaturalLanguageEmbeddingRegistry.SerializeRecord(peer));
        if (mode is "replacement" or "score")
        {
            result.State.ShouldBe(DerivedStoreCorrectionState.Failed);
            regenerations.ShouldBe(1);
            (await db.StringGetAsync(pointer)).ToString().ShouldBe(unit);
            (await db.KeyExistsAsync(destination)).ShouldBeFalse();
            (await db.StringGetAsync(RedisDerivedStoreService.BuildSourceArtifactKey(tenant, unit))).ToString().ShouldContain(caseId);
            (await db.SortedSetScoreAsync(live, unit)).ShouldBe(mode == "score" ? 99d : 1d);
            (await db.HashGetAsync(payloads, unit)).ToString().ShouldContain(mode == "replacement" ? "replacement" : "retained");
            return;
        }
        bound |= conflict;
        result.State.ShouldBe(bound ? DerivedStoreCorrectionState.Failed : DerivedStoreCorrectionState.Succeeded, result.FailureReasonCode ?? "correction");
        if (bound) { result.FailureReasonCode.ShouldBe("correction_producer_conflict"); }
        regenerations.ShouldBe(bound ? 0 : 1);
        string expected = bound ? caseId : next;
        (await db.HashGetAsync(syntax, "caseId")).ToString().ShouldBe(expected);
        (await db.StringGetAsync(RedisDerivedStoreService.BuildSourceArtifactKey(tenant, unit))).ToString().ShouldContain(expected);
        (await db.StringGetAsync(bound ? pointer : destination)).ToString().ShouldBe(unit);
        (await db.KeyExistsAsync(bound ? destination : pointer)).ShouldBeFalse();
        var target = new NFalkorDB.FalkorDB(graph.Connection.GetDatabase()).SelectGraph(tenant);
        var owners = await target.QueryAsync("MATCH (c:Case)-[:CONTAINS]->(:MemoryUnit {id:$id}) RETURN c.id AS caseId",
            new Dictionary<string, object> { ["id"] = unit });
        owners.Single().GetValue<string>("caseId").ShouldBe(expected);
        if (!bound)
        {
            (await db.StringGetAsync(RedisDerivedStoreService.BuildUnitFenceKey(tenant, unit))).ToString()
                .ShouldBe(start.Status.SourceVersion.ToString(CultureInfo.InvariantCulture));
            (await FailedNaturalLanguageEmbeddingRegistry.ReadCurrentAsync(db, tenant, unit)).ShouldBeNull();
            (await FailedNaturalLanguageEmbeddingRegistry.ObserveErasureAsync(db, tenant, next, unit, token)).ShouldBeEmpty();
            (await db.KeyExistsAsync([live, payloads, dead, deadPayloads])).ShouldBe(0);
            await queue.EnqueueAsync(old, token);
            (await db.KeyExistsAsync([live, payloads, dead, deadPayloads])).ShouldBe(0);
            var activity = new IndexNaturalLanguageSemanticActivity(redis.Connection, NullLogger<IndexNaturalLanguageSemanticActivity>.Instance);
            await Should.ThrowAsync<RetryPublicationRejectedException>(() => activity.RunRetryAsync(new NaturalLanguageIndexInput
            {
                TenantId = tenant, CaseId = caseId, MemoryUnitId = unit, EmbeddingVector = input.EmbeddingVector,
                EmbeddingProvider = input.EmbeddingProvider, EmbeddingModel = input.EmbeddingModel, EmbeddingDimensions = input.EmbeddingDimensions,
                NaturalLanguageDescription = input.Content, ConfidenceSource = ConfidenceSource.Constant,
            }, read.Payload!));
            (await db.KeyExistsAsync(IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenant, unit))).ShouldBeFalse();
            (await Should.ThrowAsync<RedisServerException>(() => store.AdmitAsync(unit, admission, token)))
                .Message.ShouldContain("unit-ownership-producer-conflict");
            (await service.ApplyCorrectionAsync(tenant, start.Status.OperationId,
                (_, _, _) => throw new InvalidOperationException("already moved"), token)).State.ShouldBe(DerivedStoreCorrectionState.Succeeded);
            await Should.ThrowAsync<FailedRetryEligibilityException>(() => store.AdmitFailedRetryAsync(attempt, legacy, null, token));
            if (legacyRetry)
            {
                await store.AdmitFailedRetryAsync(attempt, legacy with { CaseId = next }, null, token);
            }
            else
            {
                await store.AdmitAsync(unit, admission with { CaseId = next }, token);
                await store.AdmitAsync(unit, admission with { CaseId = next }, token);
            }
        }
        if (legacyRetry)
        {
            await store.RecordCandidateAsync(tenant, input.SourceUri, attempt, unit, token);
            string key = SourceInventoryStore.BuildKey(tenant, input.SourceUri);
            RedisValue first = await db.StringGetAsync(key);
            await store.RecordCandidateAsync(tenant, input.SourceUri, attempt, unit, token);
            (await db.StringGetAsync(key)).ShouldBe(first);
            await WriteAsync("syntactic", input with { CaseId = expected }, unit, 1);
            (await db.HashGetAsync(syntax, "caseId")).ToString().ShouldBe(expected);
        }
        await UnitOwnershipAuthority.ObserveErasureAsync(db, tenant, expected, unit);
        if (!bound)
        {
            var delete = new DeleteMemoryUnitProjectionActivity(redis.Connection, graph.Connection, _graphQueries,
                workflowClient: Substitute.For<IDaprWorkflowClient>());
            (await delete.RunAsync(null!, new(tenant, next, unit, []))).ShouldBeTrue();
            (await db.KeyExistsAsync(syntax)).ShouldBeFalse();
            (await db.KeyExistsAsync([live, payloads, dead, deadPayloads])).ShouldBe(0);
        }
        (await db.StringGetAsync(other)).ToString().ShouldBe(UnitOwnershipAuthority.ProducerScope(control, unit, caseId, string.Empty));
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
        IDatabase db = redis.Connection.GetDatabase();
        var ft = db.FT();
        if (adapter == "syntactic")
        {
            string index = IndexSchemaDefinitions.GetSyntacticIndexName(tenant);
            ft.Create(index, IndexSchemaDefinitions.CreateSyntacticParams(tenant), IndexSchemaDefinitions.CreateSyntacticSchema());
            WaitForIndexReady(db, index);
        }
        else if (adapter == "vector")
        {
            string rawIndex = IndexSchemaDefinitions.GetSemanticIndexName(tenant);
            string nlIndex = IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenant);
            ft.Create(rawIndex, IndexSchemaDefinitions.CreateSemanticParams(tenant), IndexSchemaDefinitions.CreateSemanticSchema(Dimensions));
            ft.Create(nlIndex, IndexSchemaDefinitions.CreateNaturalLanguageSemanticParams(tenant), IndexSchemaDefinitions.CreateNaturalLanguageSemanticSchema(Dimensions));
            WaitForIndexReady(db, rawIndex);
            WaitForIndexReady(db, nlIndex);
        }
    }

    private static void WaitForIndexReady(IDatabase db, string index)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < deadline)
        {
            RedisResult[] info = (RedisResult[])db.Execute("FT.INFO", index)!;
            int indexing = Array.FindIndex(info, value => value.ToString() == "indexing");
            if (indexing >= 0 && indexing + 1 < info.Length && info[indexing + 1].ToString() == "0")
            {
                return;
            }

            Thread.Sleep(20);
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
