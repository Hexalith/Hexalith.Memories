#pragma warning disable CS8620 // NSubstitute nullability

// <copyright file="TelemetrySnapshotCacheTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Telemetry;

using System.Diagnostics.Metrics;
using System.Globalization;
using System.Net;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.NaturalLanguage;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Telemetry;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// Regression tests for <see cref="TelemetrySnapshotCache"/> ensuring racing or post-deletion
/// snapshot refreshes use read-only FalkorDB queries, report missing graphs without throwing,
/// and omit deleted-tenant graph measurements from observable gauge callbacks.
/// </summary>
[Collection(Infrastructure.TelemetryTestCollection.Name)]
public sealed class TelemetrySnapshotCacheTests
{
    [Fact]
    public async Task RefreshAsync_WhenDeletedTenantGraphIsMissing_ReportsMissingOmitsGraphMeasurementAndNeverInvokesWriteQuery()
    {
        const string deletedTenant = "deleted-tenant";
        const string activeTenant = "active-tenant";
        CancellationToken ct = TestContext.Current.CancellationToken;

        DaprClient daprClient = Substitute.For<DaprClient>();
        daprClient.GetStateAsync<List<string>?>(
                "statestore",
                "tenant-registry-index",
                Arg.Any<ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>?>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<List<string>?>([deletedTenant, activeTenant]));

        IDatabase redisDb = Substitute.For<IDatabase>();
        redisDb.ExecuteAsync(
                "FT.INFO",
                Arg.Is<object[]>(args => args != null && args.Length > 0 && args[0].ToString()!.StartsWith(deletedTenant + ":", StringComparison.Ordinal)))
            .ThrowsAsync(RedisExceptionFactory.CreateServerException("no such index"));
        ConfigureRediSearchInfo(redisDb, IndexSchemaDefinitions.GetSyntacticIndexName(activeTenant), docs: 5);
        ConfigureRediSearchInfo(redisDb, IndexSchemaDefinitions.GetSemanticIndexName(activeTenant), docs: 5);

        IDatabase falkorDb = Substitute.For<IDatabase>();
        falkorDb.ExecuteAsync(
                "graph.RO_QUERY",
                Arg.Is<ICollection<object>>(args => args != null && args.Cast<object>().First().ToString() == deletedTenant),
                Arg.Any<CommandFlags>())
            .ThrowsAsync(RedisExceptionFactory.CreateServerException("ERR Invalid graph operation on empty key"));
        falkorDb.ExecuteAsync(
                "graph.RO_QUERY",
                Arg.Is<ICollection<object>>(args => args != null && args.Cast<object>().First().ToString() == activeTenant),
                Arg.Any<CommandFlags>())
            .Returns(_ => Task.FromResult(CreateFalkorCountResult(12L)));

        IConnectionMultiplexer redis = CreateRedis(redisDb);
        IConnectionMultiplexer falkor = Substitute.For<IConnectionMultiplexer>();
        falkor.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(falkorDb);

        IFailedNaturalLanguageEmbeddingRegistry nlRegistry = Substitute.For<IFailedNaturalLanguageEmbeddingRegistry>();
        nlRegistry.GetBacklogCountAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(0L);
        nlRegistry.GetBacklogBytesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(0L);
        nlRegistry.ListTenantsWithBacklogAsync(Arg.Any<CancellationToken>()).Returns(EmptyAsyncEnumerable());

        EphemeralDataProtectionProvider keys = new();
        IBackgroundTenantAuthority authority = Substitute.For<IBackgroundTenantAuthority>();
        authority.AcquireAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string tenantId = call.ArgAt<string>(0);
                CancellationToken token = call.ArgAt<CancellationToken>(1);
                DateTimeOffset now = DateTimeOffset.UtcNow;
                return Task.FromResult<BackgroundTenantLease?>(new BackgroundTenantLease(
                    "test-worker",
                    new(tenantId, "system:worker", null, now.AddMinutes(1), now, now),
                    TimeProvider.System,
                    keys,
                    new CancellationTokenSource(TimeSpan.FromMinutes(1)),
                    token));
            });

        TenantRegistryService registry = new(daprClient, NullLogger<TenantRegistryService>.Instance);
        TenantMetricsService metrics = new(redis, falkor, NullLogger<TenantMetricsService>.Instance);
        PerTenantConcurrencyGate gate = new(Options.Create(new IngestionSettings()), NullLogger<PerTenantConcurrencyGate>.Instance);
        TelemetrySnapshotCache cache = new(
            registry,
            metrics,
            gate,
            nlRegistry,
            NullLogger<TelemetrySnapshotCache>.Instance,
            authority);

        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (DateTimeOffset.UtcNow < deadline)
        {
            _ = cache.GetIndexSizeMeasurements();
            if (cache.GetTenantSnapshot(activeTenant).IndexStatus.Graph == IndexHealth.Ready)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(25), ct);
        }

        TelemetrySnapshotCache.TenantSnapshot deletedSnapshot = cache.GetTenantSnapshot(deletedTenant);
        deletedSnapshot.IndexStatus.Graph.ShouldBe(IndexHealth.Missing);
        deletedSnapshot.IndexSizes.GraphNodeCount.ShouldBeNull();
        deletedSnapshot.IndexStatus.Syntactic.ShouldBe(IndexHealth.Missing);
        deletedSnapshot.IndexSizes.SyntacticKeyCount.ShouldBeNull();
        deletedSnapshot.IndexStatus.Semantic.ShouldBe(IndexHealth.Missing);
        deletedSnapshot.IndexSizes.SemanticKeyCount.ShouldBeNull();

        TelemetrySnapshotCache.TenantSnapshot activeSnapshot = cache.GetTenantSnapshot(activeTenant);
        activeSnapshot.IndexStatus.ShouldBe(new TenantIndexStatus(IndexHealth.Ready, IndexHealth.Ready, IndexHealth.Ready));
        activeSnapshot.IndexSizes.ShouldBe(new TenantIndexSizes(5L, 5L, 12L));

        // Verify observable gauge observation through MeterListener emits only active-tenant metrics.
        List<(long Value, KeyValuePair<string, object?>[] Tags)> observed = [];
        using Meter meter = new("Hexalith.Memories.Tests.SnapshotCache." + Guid.NewGuid().ToString("N"));
        _ = meter.CreateObservableGauge(MemoriesMeter.IndexSizeName, cache.GetIndexSizeMeasurements);
        using MeterListener listener = new()
        {
            InstrumentPublished = (instrument, l) =>
            {
                if (instrument.Meter == meter && instrument.Name == MemoriesMeter.IndexSizeName)
                {
                    l.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) => observed.Add((value, tags.ToArray())));
        listener.Start();
        listener.RecordObservableInstruments();

        observed.Where(m => HasTag(m.Tags, "tenant_id", deletedTenant)).ShouldBeEmpty();
        observed.ShouldContain(m => HasTag(m.Tags, "tenant_id", activeTenant) && HasTag(m.Tags, "axis", "graph") && m.Value == 12L);
        observed.ShouldContain(m => HasTag(m.Tags, "tenant_id", activeTenant) && HasTag(m.Tags, "axis", "syntactic") && m.Value == 5L);
        observed.ShouldContain(m => HasTag(m.Tags, "tenant_id", activeTenant) && HasTag(m.Tags, "axis", "semantic") && m.Value == 5L);

        await falkorDb.Received(1).ExecuteAsync(
            "graph.RO_QUERY",
            Arg.Is<ICollection<object>>(args => args != null && args.Cast<object>().First().ToString() == deletedTenant),
            Arg.Any<CommandFlags>());
        await falkorDb.DidNotReceive().ExecuteAsync("graph.QUERY", Arg.Any<ICollection<object>>(), Arg.Any<CommandFlags>());
    }

    private static bool HasTag(KeyValuePair<string, object?>[] tags, string key, string value)
        => tags.Any(tag => string.Equals(tag.Key, key, StringComparison.Ordinal)
            && string.Equals(tag.Value?.ToString(), value, StringComparison.Ordinal));

    private static void ConfigureRediSearchInfo(IDatabase db, string indexName, long docs)
    {
        RedisResult ok = RedisResult.Create(
        [
            RedisResult.Create(new RedisValue("num_docs")),
            RedisResult.Create(new RedisValue(docs.ToString(CultureInfo.InvariantCulture))),
        ]);
        db.ExecuteAsync("FT.INFO", Arg.Is<object[]>(a => a != null && a.Length > 0 && (string)a[0] == indexName))
            .Returns(Task.FromResult(ok));
    }

    private static IConnectionMultiplexer CreateRedis(IDatabase db)
    {
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        redis.GetEndPoints(Arg.Any<bool>()).Returns([new DnsEndPoint("localhost", 6379)]);
        IServer server = Substitute.For<IServer>();
        server.IsConnected.Returns(true);
        redis.GetServer(Arg.Any<EndPoint>(), Arg.Any<object>()).Returns(server);
        return redis;
    }

    private static RedisResult CreateFalkorCountResult(long count)
    {
        RedisResult header = RedisResult.Create(
        [
            RedisResult.Create([RedisResult.Create(1), RedisResult.Create(new RedisValue("count(n)"))]),
        ]);
        RedisResult rows = RedisResult.Create(
        [
            RedisResult.Create(
            [
                RedisResult.Create([RedisResult.Create(3), RedisResult.Create(count)]),
            ]),
        ]);
        RedisResult statistics = RedisResult.Create(
        [
            RedisResult.Create(new RedisValue("Query internal execution time: 0.1 milliseconds")),
        ]);
        return RedisResult.Create([header, rows, statistics]);
    }

    private static async IAsyncEnumerable<string> EmptyAsyncEnumerable()
    {
        await Task.CompletedTask;
        yield break;
    }
}
