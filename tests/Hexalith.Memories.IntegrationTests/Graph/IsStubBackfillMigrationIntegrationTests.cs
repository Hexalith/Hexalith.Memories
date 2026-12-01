// <copyright file="IsStubBackfillMigrationIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Graph;

using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Migrations;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NFalkorDB;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>Verifies the stub backfill and its completion marker on the pinned FalkorDB image.</summary>
[Collection("FalkorDB")]
[Trait("Category", "Integration")]
public sealed class IsStubBackfillMigrationIntegrationTests(FalkorDbFixture fixture)
{
    private const string LegacyUnit = "CREATE (:MemoryUnit {id: 'legacy', content: 'text'})";

    [Fact]
    public async Task RunAsync_BackfillsEligibleNodesAndLeavesOtherTenantUntouched()
    {
        string tenant = $"test-stub-backfill-{Guid.NewGuid():N}";
        string foreignTenant = $"test-stub-backfill-{Guid.NewGuid():N}";
        await QueryAsync(tenant, """
            CREATE (:MemoryUnit {id: 'legacy', content: 'text'}),
                   (:MemoryUnit {id: 'unflagged'}),
                   (:MemoryUnit {id: 'explicit-stub', content: 'text', isStub: true}),
                   (:MemoryUnit {id: 'indexed', content: 'text', isStub: false})
            """);
        await QueryAsync(foreignTenant, LegacyUnit);

        long backfilled = await Migration(fixture.Connection).RunAsync(tenant, TestContext.Current.CancellationToken);

        backfilled.ShouldBe(1);
        (await ReadStubFlagCountAsync(tenant, "m.id = 'legacy' AND m.isStub = false")).ShouldBe(1);
        (await ReadStubFlagCountAsync(tenant, "m.id = 'unflagged' AND m.isStub IS NULL")).ShouldBe(1);
        (await ReadStubFlagCountAsync(tenant, "m.id = 'explicit-stub' AND m.isStub = true")).ShouldBe(1);
        (await ReadStubFlagCountAsync(tenant, "m.id = 'indexed' AND m.isStub = false")).ShouldBe(1);
        (await ReadMarkersAsync(tenant)).ShouldHaveSingleItem();
        (await ReadStubFlagCountAsync(foreignTenant, "m.id = 'legacy' AND m.isStub IS NULL")).ShouldBe(1);
        (await ReadMarkersAsync(foreignTenant)).ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_ConcurrentCallsKeepOneMarkerAndSkipLaterLegacyNodes()
    {
        string tenant = $"test-stub-concurrent-{Guid.NewGuid():N}";
        const int nodeCount = 300_000;
        await QueryAsync(tenant, $"UNWIND range(1, {nodeCount}) AS i CREATE (:MemoryUnit {{id: i, content: 'text'}})");
        using ConnectionMultiplexer secondConnection = await ConnectionMultiplexer.ConnectAsync(fixture.ConnectionString);
        var logger = Substitute.For<ILogger<IsStubBackfillMigration>>();
        logger.IsEnabled(LogLevel.Information).Returns(true);
        CancellationToken token = TestContext.Current.CancellationToken;

        long[] results = await Task.WhenAll(
            new IsStubBackfillMigration(fixture.Connection, logger).RunAsync(tenant, token),
            new IsStubBackfillMigration(secondConnection, logger).RunAsync(tenant, token));

        results.Order().ShouldBe([0L, nodeCount]);
        string?[] logEvents = logger.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(call => ((EventId)call.GetArguments()[1]!).Name)
            .ToArray();
        logEvents.Length.ShouldBe(2);
        logEvents.ShouldContain("LogAlreadyRan");
        logEvents.ShouldContain("LogBackfillCompleted");
        (await ReadStubFlagCountAsync(tenant, "m.isStub = false")).ShouldBe(nodeCount);
        string[] markers = await ReadMarkersAsync(tenant);
        markers.ShouldHaveSingleItem().ShouldNotBeNullOrWhiteSpace();
        (await ReadUnlabeledNodeCountAsync(tenant)).ShouldBe(0);
        await QueryAsync(tenant, "CREATE (:MemoryUnit {id: 'late', content: 'text'})");

        (await Migration(fixture.Connection).RunAsync(tenant, token)).ShouldBe(0);

        (await ReadMarkersAsync(tenant)).ShouldBe(markers);
        (await ReadStubFlagCountAsync(tenant, "m.id = 'late' AND m.isStub IS NULL")).ShouldBe(1);
    }

    [Fact]
    public async Task RunAsync_BackfillWriteFailureRollsBackMarkerAndAllowsRetry()
    {
        string tenant = $"test-stub-backfill-failure-{Guid.NewGuid():N}";
        await QueryAsync(tenant, LegacyUnit);
        await QueryAsync(tenant, "CREATE (:MemoryUnit {id: 'indexed', content: 'text', isStub: false})");
        await QueryAsync(tenant, "CREATE INDEX FOR (m:MemoryUnit) ON (m.isStub)");
        IDatabase database = fixture.Connection.GetDatabase();
        CancellationToken token = TestContext.Current.CancellationToken;
        await WaitForOperationalAsync(tenant, "CALL db.indexes() YIELD status RETURN status", token);
        await database.ExecuteAsync("GRAPH.CONSTRAINT", "CREATE", tenant, "UNIQUE", "NODE", "MemoryUnit", "PROPERTIES", 1, "isStub");
        await WaitForOperationalAsync(tenant, "CALL db.constraints() YIELD status RETURN status", token);

        IsStubBackfillMigration migration = Migration(fixture.Connection);
        RedisServerException failure = await Should.ThrowAsync<RedisServerException>(() => migration.RunAsync(tenant, token));

        failure.Message.ShouldContain("unique constraint violation");
        (await ReadStubFlagCountAsync(tenant, "m.id = 'legacy' AND m.isStub IS NULL")).ShouldBe(1);
        (await ReadStubFlagCountAsync(tenant, "m.id = 'indexed' AND m.isStub = false")).ShouldBe(1);
        (await ReadMarkersAsync(tenant)).ShouldBeEmpty();
        (await ReadUnlabeledNodeCountAsync(tenant)).ShouldBe(0);

        await database.ExecuteAsync("GRAPH.CONSTRAINT", "DROP", tenant, "UNIQUE", "NODE", "MemoryUnit", "PROPERTIES", 1, "isStub");
        (await migration.RunAsync(tenant, token)).ShouldBe(1);

        (await ReadStubFlagCountAsync(tenant, "m.id = 'legacy' AND m.isStub = false")).ShouldBe(1);
        (await ReadMarkersAsync(tenant)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task RunAsync_EmptyGraphCreatesCompletionMarker()
    {
        string tenant = $"test-stub-empty-{Guid.NewGuid():N}";

        (await Migration(fixture.Connection).RunAsync(tenant, TestContext.Current.CancellationToken)).ShouldBe(0);

        (await ReadMarkersAsync(tenant)).ShouldHaveSingleItem().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task RunAsync_ExistingMarkerPreservesOriginalTimestampAndSkipsBackfill()
    {
        string tenant = $"test-stub-existing-marker-{Guid.NewGuid():N}";
        const string originalTimestamp = "2026-05-01T10:00:00.0000000+00:00";
        await QueryAsync(tenant, LegacyUnit);
        await new FalkorDB(fixture.Connection.GetDatabase()).SelectGraph(tenant).QueryAsync(
            "CREATE (:SchemaMigration {id: $id, ranAt: $ranAt})",
            new Dictionary<string, object> { ["id"] = IsStubBackfillMigration.MigrationId, ["ranAt"] = originalTimestamp });

        (await Migration(fixture.Connection).RunAsync(tenant, TestContext.Current.CancellationToken)).ShouldBe(0);

        (await ReadMarkersAsync(tenant)).ShouldBe([originalTimestamp]);
        (await ReadStubFlagCountAsync(tenant, "m.id = 'legacy' AND m.isStub IS NULL")).ShouldBe(1);
    }

    private static IsStubBackfillMigration Migration(IConnectionMultiplexer connection)
        => new(connection, NullLogger<IsStubBackfillMigration>.Instance);

    private Task<ResultSet> QueryAsync(string tenant, string query)
        => new FalkorDB(fixture.Connection.GetDatabase()).SelectGraph(tenant).QueryAsync(query);

    private async Task WaitForOperationalAsync(string tenant, string query, CancellationToken token)
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        while ((await QueryAsync(tenant, query)).Single().GetValue<string>("status") != "OPERATIONAL")
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token);
        }
    }

    private async Task<long> ReadStubFlagCountAsync(string tenant, string condition)
        => (await QueryAsync(tenant, $"MATCH (m:MemoryUnit) WHERE {condition} RETURN count(m) AS matches"))
            .Single()
            .GetValue<long>("matches");

    private async Task<string[]> ReadMarkersAsync(string tenant)
    {
        ResultSet result = await new FalkorDB(fixture.Connection.GetDatabase()).SelectGraph(tenant).QueryAsync(
            "MATCH (s:SchemaMigration {id: $id}) RETURN s.ranAt AS ranAt",
            new Dictionary<string, object> { ["id"] = IsStubBackfillMigration.MigrationId });
        return result.Select(record => record.GetValue<string>("ranAt")).ToArray();
    }

    private async Task<long> ReadUnlabeledNodeCountAsync(string tenant)
        => (await QueryAsync(tenant, "MATCH (n) WHERE size(labels(n)) = 0 RETURN count(n) AS matches"))
            .Single()
            .GetValue<long>("matches");
}
