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
using Hexalith.Memories.IntegrationTests.Ingestion;
using Hexalith.Memories.Server.NaturalLanguage;
using Microsoft.AspNetCore.DataProtection;
using Hexalith.Memories.EventStore.Keys;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Cases;
using Hexalith.Memories.Server.Activities.Indexing;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Activities.Restore;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Cases;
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
            var merger = new GraphNodeMerger(redis.Connection, graph.Connection, _graphQueries, NullLogger<GraphNodeMerger>.Instance);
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
