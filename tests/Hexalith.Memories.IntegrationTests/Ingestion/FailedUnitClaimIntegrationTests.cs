// <copyright file="FailedUnitClaimIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using Shouldly;

using StackExchange.Redis;

[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class FailedUnitClaimIntegrationTests(RedisStackFixture fixture)
{
    /// <summary>Only the direct scheduler-proved successor advances the delivery marker.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(-1000, false)]
    [InlineData(0, true)]
    [InlineData(-1000, true)]
    public async Task WorkflowIdentityOrdersRetryFailuresWithoutClockAssumptions(int offset, bool legacy)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = $"lineage-{Guid.NewGuid():N}";
        const string caseId = "case", unit = "unit", source = "https://example.test/claim";
        var db = fixture.Connection.GetDatabase();
        var persist = new PersistFailedUnitActivity(fixture.Connection, NullLogger<PersistFailedUnitActivity>.Instance);
        Task<bool> PersistAsync(Server.Workflows.Contracts.FailedUnitInput delivery)
        {
            var context = Substitute.For<Dapr.Workflow.WorkflowActivityContext>();
            context.InstanceId.Returns(delivery.WorkflowInstanceId ?? unit);
            return persist.RunAsync(context, delivery);
        }
        var registry = new FailedUnitsRegistry(fixture.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        var failure = new Server.Workflows.Contracts.FailedUnitInput(tenant, caseId, unit, source, Contracts.V1.SourceType.Url,
            "test", null, "embedding", "failed", "original", 1, null, DateTimeOffset.UtcNow)
            { WorkflowInstanceId = legacy ? null : unit };
        (await PersistAsync(failure)).ShouldBeTrue();
        (await persist.RunAsync(Substitute.For<Dapr.Workflow.WorkflowActivityContext>(), failure with { WorkflowInstanceId = "wrong" })).ShouldBeFalse();
        var original = (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        (await registry.RemoveAsync(original, token)).ShouldBeTrue();
        var retry = failure with { WorkflowInstanceId = "attempt", PreviousWorkflowInstanceId = unit,
            FailedAt = failure.FailedAt.AddSeconds(offset), ErrorMessage = "new failure" };
        await Task.WhenAll(PersistAsync(retry), PersistAsync(failure), registry.RestoreAsync(original, token));
        var current = (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        current.ErrorMessage.ShouldBe("new failure");
        current.FailedAt.ShouldBe(retry.FailedAt);
        (await registry.RemoveAsync(current, token)).ShouldBeTrue();
        await registry.RestoreAsync(current, token);
        string pointer = DedupKeyBuilder.BuildKey(tenant, caseId, source);
        await db.StringSetAsync(pointer, unit);
        (await PersistAsync(retry)).ShouldBeTrue();
        (await PersistAsync(failure with { FailedAt = failure.FailedAt.AddDays(1) })).ShouldBeTrue();
        (await PersistAsync(retry with { WorkflowInstanceId = null })).ShouldBeFalse();
        (await PersistAsync(retry with { WorkflowInstanceId = "unrelated", ErrorMessage = "unrelated" })).ShouldBeTrue();
        (await registry.RemoveAsync(current, token)).ShouldBeFalse();
        (await registry.RemoveAsync(original, token)).ShouldBeFalse();
        (await db.StringGetAsync(pointer)).ToString().ShouldBe(unit);
        (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull().ErrorMessage.ShouldBe("new failure");
        (await PersistAsync(retry with { WorkflowInstanceId = "second", PreviousWorkflowInstanceId = "attempt",
            ErrorMessage = "second" })).ShouldBeTrue();
        (await PersistAsync(retry)).ShouldBeTrue();
        (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull().ErrorMessage.ShouldBe("second");
    }

    /// <summary>A replay cannot consume or resurrect a claim, including after a sub-millisecond replacement.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task RedeliveryCannotUndoRestorationOrReplaceANewerFailure(bool redeliverDuringClaim, bool legacy)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = $"claim-{Guid.NewGuid():N}", control = $"claim-{Guid.NewGuid():N}";
        const string caseId = "case", unit = "unit", source = "https://example.test/claim";
        var db = fixture.Connection.GetDatabase();
        var persist = new PersistFailedUnitActivity(fixture.Connection, NullLogger<PersistFailedUnitActivity>.Instance);
        var registry = new FailedUnitsRegistry(fixture.Connection, NullLogger<FailedUnitsRegistry>.Instance);
        var failure = new Server.Workflows.Contracts.FailedUnitInput(tenant, caseId, unit, source, Contracts.V1.SourceType.Url,
            "test", null, "embedding", "failed", "original", 1, null, DateTimeOffset.UnixEpoch.AddDays(1));
        (await persist.RunAsync(null!, failure)).ShouldBeTrue();
        (await persist.RunAsync(null!, failure with { TenantId = control })).ShouldBeTrue();
        string marker = PersistFailedUnitActivity.BuildDeliveryKey(tenant, unit);
        if (legacy)
        {
            (await db.KeyDeleteAsync(marker)).ShouldBeTrue();
            (await db.SetRemoveAsync(TenantIngestionOwnership.Key(tenant), marker)).ShouldBeTrue();
        }
        var original = (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        (await registry.RemoveAsync(original, token)).ShouldBeTrue();
        (await db.KeyExistsAsync(marker)).ShouldBeTrue();
        (await db.SetContainsAsync(TenantIngestionOwnership.Key(tenant), marker)).ShouldBeTrue();
        if (redeliverDuringClaim)
        {
            (await persist.RunAsync(null!, failure)).ShouldBeTrue();
            (await registry.GetAsync(tenant, unit, token)).ShouldBeNull();
        }
        await registry.RestoreAsync(original, token);
        string hash = PersistFailedUnitActivity.BuildHashKey(tenant, unit);
        string pointer = DedupKeyBuilder.BuildKey(tenant, caseId, source);
        RedisValue restoration = await db.HashGetAsync(hash, "restorationId");
        restoration.HasValue.ShouldBeTrue();
        await db.StringSetAsync(pointer, unit);
        (await persist.RunAsync(null!, failure)).ShouldBeTrue();
        (await db.HashGetAsync(hash, "restorationId")).ShouldBe(restoration);
        var restored = (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        (await registry.RemoveAsync(original, token)).ShouldBeFalse();
        (await registry.RemoveAsync(restored, token)).ShouldBeFalse();
        (await db.StringGetAsync(pointer)).ToString().ShouldBe(unit);

        var newer = failure with { FailedAt = failure.FailedAt.AddTicks(1), ErrorMessage = "newer" };
        await Task.WhenAll(persist.RunAsync(null!, newer), persist.RunAsync(null!, failure));
        (await db.HashExistsAsync(hash, "restorationId")).ShouldBeFalse();
        (await persist.RunAsync(null!, failure)).ShouldBeTrue();
        (await registry.RemoveAsync(original, token)).ShouldBeFalse();
        (await registry.RemoveAsync(restored, token)).ShouldBeFalse();
        (await db.StringGetAsync(pointer)).ToString().ShouldBe(unit);
        var current = (await registry.GetAsync(tenant, unit, token)).ShouldNotBeNull();
        current.ErrorMessage.ShouldBe("newer");
        current.FailedAt.ShouldBe(newer.FailedAt);
        (await registry.ListAsync(tenant, caseId, 10, 0, token)).Units.ShouldHaveSingleItem();
        (await registry.RemoveAsync(current, token)).ShouldBeTrue();
        (await db.KeyExistsAsync(pointer)).ShouldBeFalse();
        await registry.RestoreAsync(original, token);
        (await registry.GetAsync(tenant, unit, token)).ShouldBeNull();
        (await registry.GetAsync(control, unit, token)).ShouldNotBeNull().ErrorMessage.ShouldBe("original");
    }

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
