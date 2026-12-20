// <copyright file="CaseActivitySummaryIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Cases;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Cases;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging.Abstractions;

using Shouldly;

using StackExchange.Redis;

/// <summary>Verifies the retained activity stream and its Redis summary agree after legacy backfill.</summary>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class CaseActivitySummaryIntegrationTests(RedisStackFixture redis)
{
    [Theory]
    [InlineData(CaseActivityEventType.MemoryUnitIngested, 1)]
    [InlineData(CaseActivityEventType.IngestionFailed, 2)]
    public async Task SummaryWriteDenialLeavesNoPartialAppend(CaseActivityEventType eventType, int expectedCount)
    {
        string tenant = $"case-summary-{Guid.NewGuid():N}";
        const string CaseId = "case";
        RedisKey stream = $"{tenant}:case:{CaseId}:activity";
        RedisKey summary = $"{stream}:summary";
        string otherTenant = $"{tenant}-outside";
        RedisKey otherStream = $"{otherTenant}:case:{CaseId}:activity";
        RedisKey otherSummary = $"{otherStream}:summary";
        IDatabase db = redis.Connection.GetDatabase();
        NameValueEntry[] oldFailure = [new("type", "ingestionFailed"), new("actor", "system"), new("description", "Old failure")];
        HashEntry[] oldSummary =
        [
            new("failedCount", "1"),
            new("failedCountReconciled", "1"),
            new("lastActivityUnixMilliseconds", "1712345678901"),
        ];
        _ = await db.StreamAddAsync(stream, oldFailure, messageId: "1712345678901-0");
        await db.HashSetAsync(summary, oldSummary);
        _ = await db.StreamAddAsync(otherStream, oldFailure, messageId: "1712345678901-0");
        await db.HashSetAsync(otherSummary, oldSummary);

        string user = $"case-summary-test-{Guid.NewGuid():N}";
        string password = Guid.NewGuid().ToString("N");
        var options = ConfigurationOptions.Parse(redis.ConnectionString);
        options.User = user;
        options.Password = password;
        await db.ExecuteAsync("ACL", "SETUSER", user, "on", ">" + password, $"~{tenant}:case:*", $"~{TenantIngestionOwnership.Fence(tenant)}", "+@all", "-hset");
        try
        {
            using ConnectionMultiplexer restricted = await ConnectionMultiplexer.ConnectAsync(options);
            var service = new CaseActivityService(restricted, NullLogger<CaseActivityService>.Instance);
            (await service.RecordEventAsync(tenant, CaseId, eventType, "system", "New event")).ShouldBeFalse();

            (await db.StreamLengthAsync(stream)).ShouldBe(1);
            ((int)await db.HashGetAsync(summary, "failedCount")).ShouldBe(1);
            ((long)await db.HashGetAsync(summary, "lastActivityUnixMilliseconds")).ShouldBe(1712345678901);

            await db.ExecuteAsync("ACL", "SETUSER", user, "+hset");
            (await service.RecordEventAsync(tenant, CaseId, eventType, "system", "New event")).ShouldBeTrue();
            (await db.StreamLengthAsync(stream)).ShouldBe(2);
            ((int)await db.HashGetAsync(summary, "failedCount")).ShouldBe(expectedCount);
            await AssertLatestTimestampAsync(db, stream, summary);

            (await service.RecordEventAsync(otherTenant, CaseId, eventType, "system", "Outside target")).ShouldBeFalse();
            (await db.StreamLengthAsync(otherStream)).ShouldBe(1);
            (await db.HashGetAllAsync(otherSummary)).ShouldBe(oldSummary, ignoreOrder: true);
        }
        finally
        {
            await db.ExecuteAsync("ACL", "DELUSER", user);
        }
    }

    [Theory]
    [InlineData(null, 10)]
    [InlineData("invalid-count", 10)]
    [InlineData(" 2 ", 10)]
    [InlineData("1", 10)]
    [InlineData("400", 408)]
    public async Task ConcurrentFailureWritesPreserveLegacyFailures(string? initialCount, int expectedCount)
    {
        string tenant = $"case-summary-{Guid.NewGuid():N}";
        const string CaseId = "legacy-case";
        RedisKey stream = $"{tenant}:case:{CaseId}:activity";
        RedisKey summary = $"{stream}:summary";
        IDatabase db = redis.Connection.GetDatabase();
        NameValueEntry[] oldFailure = [new("type", "ingestionFailed"), new("actor", "system"), new("description", "Old failure")];
        _ = await db.StreamAddAsync(stream, oldFailure);
        _ = await db.StreamAddAsync(stream, oldFailure);
        if (initialCount is not null)
        {
            _ = await db.HashSetAsync(summary, "failedCount", initialCount);
        }

        var service = new CaseActivityService(redis.Connection, NullLogger<CaseActivityService>.Instance);
        Task<bool>[] writes = Enumerable.Range(0, 8)
            .Select(index => service.RecordEventAsync(tenant, CaseId, CaseActivityEventType.IngestionFailed, "system", $"Failure {index}"))
            .ToArray();
        _ = await service.GetFailedCountAsync(tenant, CaseId);
        (await Task.WhenAll(writes)).ShouldAllBe(written => written);

        (await db.StreamLengthAsync(stream)).ShouldBe(10);
        ((int)await db.HashGetAsync(summary, "failedCount")).ShouldBe(expectedCount);
        (await db.HashGetAsync(summary, "failedCountReconciled")).ToString().ShouldBe("1");
        (await service.GetFailedCountAsync(tenant, CaseId)).ShouldBe(expectedCount);
        await AssertLatestTimestampAsync(db, stream, summary);
    }

    private static async Task AssertLatestTimestampAsync(IDatabase db, RedisKey stream, RedisKey summary)
    {
        StreamEntry latest = (await db.StreamRangeAsync(stream, count: 1, messageOrder: Order.Descending)).Single();
        (await db.HashGetAsync(summary, "lastActivityUnixMilliseconds")).ToString()
            .ShouldBe(latest.Id.ToString().Split('-')[0]);
    }
}
