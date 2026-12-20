// <copyright file="FailedUnitsRegistryTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Ingestion;

using System.Linq;
using System.Text.Json;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

public class FailedUnitsRegistryTests
{
    [Fact]
    public async Task ListAsync_ClampsLimitToBetweenOneAndFiveHundred()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.SortedSetLengthAsync(Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<CommandFlags>()).Returns(0L);
        db.SortedSetRangeByRankAsync(Arg.Any<RedisKey>(), Arg.Any<long>(), Arg.Any<long>(), Arg.Any<Order>(), Arg.Any<CommandFlags>())
            .Returns(System.Array.Empty<RedisValue>());
        FailedUnitsRegistry registry = new(redis, NullLogger<FailedUnitsRegistry>.Instance);

        FailedUnitsPage page = await registry.ListAsync("t", "c", limit: 9999, offset: -100, default);

        page.Limit.ShouldBe(500);
        page.Offset.ShouldBe(0);
    }

    [Fact]
    public async Task ListAsync_RangeReadsDescendingByRank()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.SortedSetLengthAsync(Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<CommandFlags>()).Returns(2L);
        db.SortedSetRangeByRankAsync(Arg.Any<RedisKey>(), 0, 4, Order.Descending, Arg.Any<CommandFlags>())
            .Returns([(RedisValue)"mu-2", (RedisValue)"mu-1"]);
        db.HashGetAllAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(System.Array.Empty<HashEntry>());
        FailedUnitsRegistry registry = new(redis, NullLogger<FailedUnitsRegistry>.Instance);

        FailedUnitsPage page = await registry.ListAsync("t", "c", 5, 0, default);

        page.TotalCount.ShouldBe(2);
        page.Limit.ShouldBe(5);
        page.Offset.ShouldBe(0);
    }

    [Fact]
    public async Task GetSummaryAsync_NoHash_ReturnsNull()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.HashGetAllAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(System.Array.Empty<HashEntry>());
        FailedUnitsRegistry registry = new(redis, NullLogger<FailedUnitsRegistry>.Instance);

        (await registry.GetSummaryAsync("t", "missing", default)).ShouldBeNull();
    }

    [Fact]
    public async Task GetSummaryAsync_PopulatedHash_ReturnsParsedSummary()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        DateTimeOffset failedAt = new(2026, 4, 15, 12, 0, 0, TimeSpan.Zero);
        HashEntry[] entries =
        [
            new(PersistFailedUnitActivity.FieldTenantId, "tA"),
            new(PersistFailedUnitActivity.FieldCaseId, "cB"),
            new(PersistFailedUnitActivity.FieldSourceUri, "https://x"),
            new(PersistFailedUnitActivity.FieldSourceType, nameof(SourceType.Url)),
            new(PersistFailedUnitActivity.FieldIngestedBy, "user"),
            new(PersistFailedUnitActivity.FieldStage, "embedding"),
            new(PersistFailedUnitActivity.FieldErrorCode, "PROVIDER_500"),
            new(PersistFailedUnitActivity.FieldErrorMessage, "Provider returned 500"),
            new(PersistFailedUnitActivity.FieldRetryCount, "5"),
            new(PersistFailedUnitActivity.FieldFailedAt, failedAt.ToString("O")),
        ];
        db.HashGetAllAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(entries);
        FailedUnitsRegistry registry = new(redis, NullLogger<FailedUnitsRegistry>.Instance);

        FailedUnitSummary? summary = await registry.GetSummaryAsync("tA", "mu1", default);

        summary.ShouldNotBeNull();
        summary!.MemoryUnitId.ShouldBe("mu1");
        summary.CaseId.ShouldBe("cB");
        summary.Stage.ShouldBe("embedding");
        summary.ErrorCode.ShouldBe("PROVIDER_500");
        summary.ErrorMessage.ShouldBe("Provider returned 500");
        summary.RetryCount.ShouldBe(5);
        summary.FailedAt.ShouldBe(failedAt);
        summary.SourceType.ShouldBe(SourceType.Url);
    }

    [Fact]
    public async Task GetAsync_OldHashWithoutPayloadReference_ReturnsRecordWithNullReference()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.HashGetAllAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(
        [
            new(PersistFailedUnitActivity.FieldCaseId, "case-1"),
            new(PersistFailedUnitActivity.FieldSourceUri, "file:///old.txt"),
            new(PersistFailedUnitActivity.FieldSourceType, nameof(SourceType.File)),
            new(PersistFailedUnitActivity.FieldIngestedBy, "user"),
            new(PersistFailedUnitActivity.FieldContentType, "text/plain"),
            new(PersistFailedUnitActivity.FieldStage, "embedding"),
            new(PersistFailedUnitActivity.FieldErrorCode, "PROVIDER_500"),
            new(PersistFailedUnitActivity.FieldFailedAt, "2026-04-15T12:00:00+00:00"),
        ]);
        FailedUnitsRegistry registry = new(redis, NullLogger<FailedUnitsRegistry>.Instance);

        FailedUnitRecord? record = await registry.GetAsync("tenant-1", "mu-old", default);

        record.ShouldNotBeNull();
        record!.SourcePayloadReference.ShouldBeNull();
        record.Metadata.ShouldBeNull();
    }

    [Fact]
    public async Task GetAsync_NewHashWithPayloadReference_ReturnsInternalFields()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        WorkflowPayloadReference reference = CreateSourceReference("mu-new");
        Dictionary<string, MetadataField> metadata = new(StringComparer.Ordinal)
        {
            ["cloudevent.type"] = new("ClaimSubmitted", MetadataOrigin.Human, 1.0f),
        };
        db.HashGetAllAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(
        [
            new(PersistFailedUnitActivity.FieldCaseId, "case-1"),
            new(PersistFailedUnitActivity.FieldSourceUri, "event://claim/1"),
            new(PersistFailedUnitActivity.FieldSourceType, nameof(SourceType.Event)),
            new(PersistFailedUnitActivity.FieldIngestedBy, "events"),
            new(PersistFailedUnitActivity.FieldContentType, "application/json"),
            new(PersistFailedUnitActivity.FieldStage, "embedding"),
            new(PersistFailedUnitActivity.FieldErrorCode, "PROVIDER_500"),
            new(PersistFailedUnitActivity.FieldFailedAt, "2026-04-15T12:00:00+00:00"),
            new(PersistFailedUnitActivity.FieldSourcePayloadReferenceJson, JsonSerializer.Serialize(reference, MemoriesJsonContext.Options)),
            new(PersistFailedUnitActivity.FieldMetadataJson, JsonSerializer.Serialize(metadata, MemoriesJsonContext.Options)),
            new(PersistFailedUnitActivity.FieldCausationId, "cause-1"),
            new(PersistFailedUnitActivity.FieldCorrelationId, "corr-1"),
        ]);
        FailedUnitsRegistry registry = new(redis, NullLogger<FailedUnitsRegistry>.Instance);

        FailedUnitRecord? record = await registry.GetAsync("tenant-1", "mu-new", default);

        record.ShouldNotBeNull();
        record!.SourcePayloadReference.ShouldBe(reference);
        record.Metadata.ShouldNotBeNull();
        record.Metadata!["cloudevent.type"].Value.ShouldBe("ClaimSubmitted");
        record.CausationId.ShouldBe("cause-1");
        record.CorrelationId.ShouldBe("corr-1");
    }

    [Fact]
    public async Task RemoveAsync_LuaReturnsOne_ReturnsTrue()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.ScriptEvaluateAsync(
                Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create((RedisValue)1L));
        FailedUnitsRegistry registry = new(redis, NullLogger<FailedUnitsRegistry>.Instance);

        db.HashGetAllAsync(PersistFailedUnitActivity.BuildHashKey("t", "m"))
            .Returns([new HashEntry("tenantId", "t"), new HashEntry("caseId", "c"), new HashEntry("sourceUri", "https://x")]);
        var observed = (await registry.GetAsync("t", "m", default)).ShouldNotBeNull();
        bool removed = await registry.RemoveAsync(observed, default);

        removed.ShouldBeTrue();
        var call = db.ReceivedCalls().Single(x => x.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
        ((string)call.GetArguments()[0]!).ShouldContain("EXISTS");
        ((string)call.GetArguments()[0]!).ShouldContain("ZREM");
        RedisKey[] keys = (RedisKey[])call.GetArguments()[1]!;
        keys.Length.ShouldBe(8);
        keys[3].ToString().ShouldBe(PersistFailedUnitActivity.BuildDeliveryKey("t", "m"));
        keys[4].ToString().ShouldBe(TenantIngestionOwnership.Key("t"));
        keys[5].ToString().ShouldBe(TenantIngestionOwnership.Fence("t"));
        keys[6].ToString().ShouldBe(SourcePublicationVisibility.Tombstone("t", "m"));
        keys[7].ToString().ShouldBe(PersistFailedUnitActivity.BuildCaseFenceKey("t", "c"));
        keys[2].ToString().ShouldStartWith("dedup:t:c:");
    }

    [Fact]
    public async Task RemoveAsync_LuaReturnsZero_ReturnsFalse()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.ScriptEvaluateAsync(
                Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create((RedisValue)0L));
        FailedUnitsRegistry registry = new(redis, NullLogger<FailedUnitsRegistry>.Instance);

        db.HashGetAllAsync(PersistFailedUnitActivity.BuildHashKey("t", "m"))
            .Returns([new HashEntry("tenantId", "t"), new HashEntry("caseId", "c"), new HashEntry("sourceUri", "https://x")]);
        var observed = (await registry.GetAsync("t", "m", default)).ShouldNotBeNull();
        bool removed = await registry.RemoveAsync(observed, default);

        removed.ShouldBeFalse();
    }

    [Fact]
    public async Task RestoreAsync_WithPayloadReference_WritesOptionalFields()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.ScriptEvaluateAsync(
                Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create((RedisValue)1L));
        WorkflowPayloadReference reference = CreateSourceReference("mu-restore");
        FailedUnitRecord record = new(
            "tenant-1",
            "case-1",
            "mu-restore",
            "file:///doc.txt",
            SourceType.File,
            "user",
            "text/plain",
            "embedding",
            "PROVIDER_500",
            "failed",
            5,
            null,
            DateTimeOffset.Parse("2026-04-15T12:00:00+00:00"),
            reference,
            new Dictionary<string, MetadataField>(StringComparer.Ordinal)
            {
                ["source"] = new("upload", MetadataOrigin.Human, 1.0f),
            },
            "cause-1",
            "corr-1");
        FailedUnitsRegistry registry = new(redis, NullLogger<FailedUnitsRegistry>.Instance);

        await registry.RestoreAsync(record, default);

        var call = db.ReceivedCalls().Single(x => x.GetMethodInfo().Name == nameof(IDatabase.ScriptEvaluateAsync));
        RedisKey[] keys = (RedisKey[])call.GetArguments()[1]!;
        keys.ShouldBe(new RedisKey[] { PersistFailedUnitActivity.BuildHashKey(record.TenantId, record.MemoryUnitId),
            PersistFailedUnitActivity.BuildSortedSetKey(record.TenantId, record.CaseId),
            PersistFailedUnitActivity.BuildDeliveryKey(record.TenantId, record.MemoryUnitId),
            SourcePublicationVisibility.Tombstone(record.TenantId, record.MemoryUnitId),
            PersistFailedUnitActivity.BuildCaseFenceKey(record.TenantId, record.CaseId),
            TenantIngestionOwnership.Key(record.TenantId), TenantIngestionOwnership.Fence(record.TenantId) });
        ((string)call.GetArguments()[0]!).ShouldContain("tenant-ingestion-erased");
        RedisValue[] argv = (RedisValue[])call.GetArguments()[2]!;
        argv.ShouldContain(PersistFailedUnitActivity.FieldSourcePayloadReferenceJson);
        argv.ShouldContain(PersistFailedUnitActivity.FieldMetadataJson);
        argv.ShouldContain(PersistFailedUnitActivity.FieldCausationId);
        argv.ShouldContain(PersistFailedUnitActivity.FieldCorrelationId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestoreAsync_RefusesTombstoneOrTenantFence(bool tenantFence)
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        if (tenantFence)
        {
            db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
                .Returns(Task.FromException<RedisResult>(new RedisServerException(default, CommandFlags.None, "tenant-ingestion-erased")));
        }
        else
        {
            db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
                .Returns(RedisResult.Create((RedisValue)0L));
        }
        var record = new FailedUnitRecord("tenant-1", "case-1", "mu-1", "file:///doc", SourceType.File, "operator", "text/plain",
            "embedding", "failed", "failure", 1, null, DateTimeOffset.UtcNow);
        var registry = new FailedUnitsRegistry(redis, NullLogger<FailedUnitsRegistry>.Instance);
        var refused = await Should.ThrowAsync<InvalidOperationException>(() => registry.RestoreAsync(record, default));
        refused.Message.ShouldContain(tenantFence ? "tenant-ingestion-erased" : "failed-unit-restore-fenced");
    }

    private static (IDatabase Db, IConnectionMultiplexer Redis) CreateRedis()
    {
        IDatabase db = Substitute.For<IDatabase>();
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase().Returns(db);
        redis.GetDatabase(Arg.Any<int>(), Arg.Is<object?>(v => v == null)).Returns(db);
        return (db, redis);
    }

    private static WorkflowPayloadReference CreateSourceReference(string memoryUnitId)
        => new(
            $"{memoryUnitId}:sourcebytes:abc:source",
            "abc",
            3,
            WorkflowPayloadKind.SourceBytes,
            "tenant-1",
            memoryUnitId);
}
