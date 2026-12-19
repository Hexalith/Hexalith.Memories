// <copyright file="FailedUnitClaimIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging.Abstractions;

using Shouldly;

using StackExchange.Redis;

[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class FailedUnitClaimIntegrationTests(RedisStackFixture fixture)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ClaimPreservesReplacementFailureAndNewerPointer(bool sameUnit)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = $"tenant-claim-{Guid.NewGuid():N}";
        const string caseId = "case", unit = "unit", source = "https://example.test/unchanged";
        IDatabase db = fixture.Connection.GetDatabase();
        var registry = new FailedUnitsRegistry(fixture.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        var original = new FailedUnitRecord(tenant, caseId, unit, source, Contracts.V1.SourceType.Url,
            "test", "text/plain", "embedding", "failed", "original", 1, null, DateTimeOffset.UtcNow);
        await registry.RestoreAsync(original, token);
        var observed = (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        string hash = PersistFailedUnitActivity.BuildHashKey(tenant, unit);
        string index = PersistFailedUnitActivity.BuildSortedSetKey(tenant, caseId);
        string pointer = DedupKeyBuilder.BuildKey(tenant, caseId, source);
        string winner = sameUnit ? unit : "newer";
        await db.StringSetAsync(pointer, winner);
        if (sameUnit)
        {
            // Only a non-locator field changes between validation and claim.
            await db.HashSetAsync(hash, "errorMessage", "replacement");
            await db.SortedSetAddAsync(index, unit, 42);
        }

        (await registry.RemoveAsync(observed, token)).ShouldBe(!sameUnit);
        (await db.StringGetAsync(pointer)).ToString().ShouldBe(winner);
        (await db.KeyExistsAsync(hash)).ShouldBe(sameUnit);
        (await db.SortedSetScoreAsync(index, unit)).ShouldBe(sameUnit ? 42d : (double?)null);
        if (sameUnit)
        {
            await registry.RestoreAsync(observed, token);
            (await db.HashGetAsync(hash, "errorMessage")).ToString().ShouldBe("replacement");
            (await db.SortedSetScoreAsync(index, unit)).ShouldBe(42d);
        }
    }

    [Fact]
    public async Task ClaimWriteFailurePreservesTheFailedUnitAndOnlyOneRetryCanClaimAfterRepair()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        string tenantId = $"tenant-claim-{Guid.NewGuid():N}";
        const string CaseId = "case-claim";
        const string UnitId = "unit-claim";
        const string SourceUri = "file:///test.txt";
        RedisKey hash = PersistFailedUnitActivity.BuildHashKey(tenantId, UnitId);
        RedisKey failedIndex = PersistFailedUnitActivity.BuildSortedSetKey(tenantId, CaseId);
        RedisKey dedup = DedupKeyBuilder.BuildKey(tenantId, CaseId, SourceUri);
        IDatabase redis = fixture.Connection.GetDatabase();
        var registry = new FailedUnitsRegistry(fixture.Connection, NullLogger<FailedUnitsRegistry>.Instance);

        FailedUnitRecord observed;
        try
        {
            await redis.HashSetAsync(hash, [new("tenantId", tenantId), new("caseId", CaseId), new("sourceUri", SourceUri)]);
            observed = (await registry.GetAsync(tenantId, UnitId, cancellationToken)).ShouldNotBeNull();
            await redis.StringSetAsync(dedup, UnitId);
            await redis.StringSetAsync(failedIndex, "Test index key with an incompatible type");

            RedisServerException failure = await Should.ThrowAsync<RedisServerException>(ClaimAsync);
            failure.Message.ShouldContain("WRONGTYPE");
            (await redis.HashGetAsync(hash, "sourceUri")).ShouldBe((RedisValue)SourceUri);
            (await redis.StringGetAsync(dedup)).ShouldBe((RedisValue)UnitId);

            await redis.KeyDeleteAsync(failedIndex);
            await redis.SortedSetAddAsync(failedIndex, UnitId, 1);
            (await Task.WhenAll(ClaimAsync(), ClaimAsync())).Count(claimed => claimed).ShouldBe(1);
            (await redis.KeyExistsAsync(hash)).ShouldBeFalse();
            (await redis.KeyExistsAsync(dedup)).ShouldBeFalse();
            (await redis.SortedSetLengthAsync(failedIndex)).ShouldBe(0);
        }
        finally
        {
            await redis.KeyDeleteAsync([hash, failedIndex, dedup]);
        }

        Task<bool> ClaimAsync() => registry.RemoveAsync(observed, cancellationToken);
    }
}
