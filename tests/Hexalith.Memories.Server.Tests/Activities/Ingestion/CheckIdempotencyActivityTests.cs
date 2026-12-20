// <copyright file="CheckIdempotencyActivityTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tests.Activities.Ingestion;

using Dapr.Workflow;

using Hexalith.Memories.EventStore;
using Hexalith.Memories.Server.Activities.Ingestion;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

using StackExchange.Redis;

public class CheckIdempotencyActivityTests
{
    [Fact]
    public async Task RunAsync_NewSource_ShouldReturnIsDuplicateFalse()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(RedisValue.Null);
        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        IdempotencyResult result = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1"));

        result.IsDuplicate.ShouldBeFalse();
        result.ExistingMemoryUnitId.ShouldBeNull();
    }

    [Fact]
    public async Task RunAsync_ExistingSource_ShouldReturnIsDuplicateTrue()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns((RedisValue)"mu-existing-id");
        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        IdempotencyResult result = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1"));

        result.IsDuplicate.ShouldBeTrue();
        result.ExistingMemoryUnitId.ShouldBe("mu-existing-id");
    }

    [Fact]
    public async Task RunAsync_TransientPreflightReservation_IsNotTreatedAsDuplicate()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns((RedisValue)PreflightDedupReservation.ReservedValue);
        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        IdempotencyResult result = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1"));

        result.IsDuplicate.ShouldBeFalse();
        result.ExistingMemoryUnitId.ShouldBeNull();
    }

    [Fact]
    public async Task RunAsync_DedupKeyFormat_ShouldUseTenantCaseSourceUriHash()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .Returns(RedisValue.Null);
        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        string sourceUri = "file:///doc.pdf";
        string expectedKey = DedupKeyBuilder.BuildKey("tenant-1", "case-1", sourceUri);

        await activity.RunAsync(
            context,
            new IdempotencyInput(sourceUri, "tenant-1", "case-1"));

        await db.Received(1).StringGetAsync(expectedKey, Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task RunAsync_RedisUnavailable_ShouldPropagateException()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
            .ThrowsAsync(new InvalidOperationException("Redis unavailable"));
        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        await Should.ThrowAsync<InvalidOperationException>(
            () => activity.RunAsync(
                context,
                new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1")));
    }

    // Story 18.4 — explicit idempotency token: precedence (token first) with sourceUri natural-key fallback.
    [Fact]
    public async Task RunAsync_WithToken_TokenRecordExists_ReturnsDuplicateFromTokenKey()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        string tokenKey = DedupKeyBuilder.BuildTokenKey("tenant-1", "case-1", "idem-xyz");
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == tokenKey), Arg.Any<CommandFlags>())
            .Returns((RedisValue)"mu-from-token");
        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        IdempotencyResult result = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1", "idem-xyz"));

        result.IsDuplicate.ShouldBeTrue();
        result.ExistingMemoryUnitId.ShouldBe("mu-from-token");
    }

    [Fact]
    public async Task RunAsync_WithToken_TokenRecordMissing_FallsBackToSourceUriKey()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        string sourceKey = DedupKeyBuilder.BuildKey("tenant-1", "case-1", "file:///doc.pdf");
        // Token key is unconfigured → RedisValue.Null (miss); sourceUri natural key holds the existing unit.
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == sourceKey), Arg.Any<CommandFlags>())
            .Returns((RedisValue)"mu-from-source");
        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        IdempotencyResult result = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1", "idem-xyz"));

        result.IsDuplicate.ShouldBeTrue();
        result.ExistingMemoryUnitId.ShouldBe("mu-from-source");
    }

    [Fact]
    public async Task RunAsync_WithToken_ChecksTokenKeyBeforeSourceUriKey()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(RedisValue.Null);
        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1", "idem-xyz"));

        string tokenKey = DedupKeyBuilder.BuildTokenKey("tenant-1", "case-1", "idem-xyz");
        string sourceKey = DedupKeyBuilder.BuildKey("tenant-1", "case-1", "file:///doc.pdf");
        await db.Received(1).StringGetAsync(tokenKey, Arg.Any<CommandFlags>());
        await db.Received(1).StringGetAsync(sourceKey, Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task RunAsync_NoToken_OnlyChecksSourceUriKey()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(RedisValue.Null);
        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1"));

        string sourceKey = DedupKeyBuilder.BuildKey("tenant-1", "case-1", "file:///doc.pdf");
        await db.Received(1).StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>());
        await db.Received(1).StringGetAsync(sourceKey, Arg.Any<CommandFlags>());
    }

    [Fact]
    public async Task RunAsync_MatchingTokenAcrossFileUrlAndRefresh_UsesOperationScopedTokenKeysWithoutCrossSuppression()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        string fileTokenKey = DedupKeyBuilder.BuildTokenKey("tenant-1", "case-1", "ingest-file", "shared-tok");
        string urlTokenKey = DedupKeyBuilder.BuildTokenKey("tenant-1", "case-1", "ingest-url", "shared-tok");
        string refreshTokenKey = DedupKeyBuilder.BuildTokenKey("tenant-1", "case-1", "ingest-refresh", "shared-tok");

        // Only the file operation has completed with "shared-tok".
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(RedisValue.Null);
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == fileTokenKey), Arg.Any<CommandFlags>())
            .Returns((RedisValue)"mu-file");
        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        IdempotencyResult fileResult = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1", "shared-tok"));
        IdempotencyResult urlResult = await activity.RunAsync(
            context,
            new IdempotencyInput(
                "https://example.com/doc",
                "tenant-1",
                "case-1",
                DedupKeyBuilder.EncodeScopedToken("ingest-url", "shared-tok")));
        IdempotencyResult refreshResult = await activity.RunAsync(
            context,
            new IdempotencyInput(
                "file:///doc.pdf",
                "tenant-1",
                "case-1",
                "shared-tok",
                RefreshExistingSource: true));

        fileResult.IsDuplicate.ShouldBeTrue();
        fileResult.ExistingMemoryUnitId.ShouldBe("mu-file");
        urlResult.IsDuplicate.ShouldBeFalse();
        refreshResult.IsDuplicate.ShouldBeFalse();
        await db.Received(1).StringGetAsync(urlTokenKey, Arg.Any<CommandFlags>());
        await db.Received(1).StringGetAsync(refreshTokenKey, Arg.Any<CommandFlags>());

        // Symmetric check: urlTokenKey hit matches only ingest-url; refreshTokenKey hit matches only ingest-refresh,
        // even when sharing the exact same sourceUri.
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == fileTokenKey), Arg.Any<CommandFlags>()).Returns(RedisValue.Null);
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == urlTokenKey), Arg.Any<CommandFlags>()).Returns((RedisValue)"mu-url");
        IdempotencyResult urlHit = await activity.RunAsync(
            context,
            new IdempotencyInput(
                "file:///doc.pdf",
                "tenant-1",
                "case-1",
                DedupKeyBuilder.EncodeScopedToken("ingest-url", "shared-tok")));
        IdempotencyResult fileMissWhenUrlSet = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1", "shared-tok"));
        urlHit.IsDuplicate.ShouldBeTrue();
        urlHit.ExistingMemoryUnitId.ShouldBe("mu-url");
        fileMissWhenUrlSet.IsDuplicate.ShouldBeFalse();

        db.StringGetAsync(Arg.Is<RedisKey>(k => k == urlTokenKey), Arg.Any<CommandFlags>()).Returns(RedisValue.Null);
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == refreshTokenKey), Arg.Any<CommandFlags>()).Returns((RedisValue)"mu-refresh");
        IdempotencyResult refreshHit = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1", "shared-tok", RefreshExistingSource: true));
        IdempotencyResult urlMissWhenRefreshSet = await activity.RunAsync(
            context,
            new IdempotencyInput(
                "file:///doc.pdf",
                "tenant-1",
                "case-1",
                DedupKeyBuilder.EncodeScopedToken("ingest-url", "shared-tok")));
        refreshHit.IsDuplicate.ShouldBeTrue();
        refreshHit.ExistingMemoryUnitId.ShouldBe("mu-refresh");
        urlMissWhenRefreshSet.IsDuplicate.ShouldBeFalse();
    }

    [Fact]
    public async Task RunAsync_RefreshExistingSource_DetectsLegacyRefreshTokenOnlyWhenRefreshBindingExists()
    {
        (IDatabase db, IConnectionMultiplexer redis) = CreateRedis();
        string refreshTokenKey = DedupKeyBuilder.BuildTokenKey("tenant-1", "case-1", "ingest-refresh", "legacy-tok");
        string legacyTokenKey = DedupKeyBuilder.BuildTokenKey("tenant-1", "case-1", "legacy-tok");
        string bindingKey = "refresh-token-binding:" + legacyTokenKey;
        string sourceKey = DedupKeyBuilder.BuildKey("tenant-1", "case-1", "file:///doc.pdf");
        string tombstoneKey = Hexalith.Memories.Server.Ingestion.SourcePublicationVisibility.Tombstone("tenant-1", "mu-legacy-refresh");

        // 1. Plain ingest-file token at legacyTokenKey WITHOUT refresh-token-binding must stay isolated from ingest-refresh.
        db.StringGetAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(RedisValue.Null);
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == legacyTokenKey), Arg.Any<CommandFlags>()).Returns((RedisValue)"mu-plain-file");
        db.KeyExistsAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>()).Returns(false);

        CheckIdempotencyActivity activity = new(redis);
        WorkflowActivityContext context = Substitute.For<WorkflowActivityContext>();

        IdempotencyResult isolatedResult = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1", "legacy-tok", RefreshExistingSource: true));
        isolatedResult.IsDuplicate.ShouldBeFalse();
        isolatedResult.ExistingMemoryUnitId.ShouldBeNull();
        await db.Received(1).StringGetAsync(refreshTokenKey, Arg.Any<CommandFlags>());
        await db.Received(1).KeyExistsAsync(bindingKey, Arg.Any<CommandFlags>());
        await db.DidNotReceive().StringGetAsync(legacyTokenKey, Arg.Any<CommandFlags>());

        // 2. Pre-upgrade legacy refresh retry WITH refresh-token-binding detects duplicate and honors IsSuperseded.
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == legacyTokenKey), Arg.Any<CommandFlags>()).Returns((RedisValue)"mu-legacy-refresh");
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == sourceKey), Arg.Any<CommandFlags>()).Returns((RedisValue)"mu-legacy-refresh");
        db.KeyExistsAsync(Arg.Is<RedisKey>(k => k == bindingKey), Arg.Any<CommandFlags>()).Returns(true);
        db.KeyExistsAsync(Arg.Is<RedisKey>(k => k == tombstoneKey), Arg.Any<CommandFlags>()).Returns(false);

        IdempotencyResult activeLegacyRefresh = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1", "legacy-tok", RefreshExistingSource: true));
        activeLegacyRefresh.IsDuplicate.ShouldBeTrue();
        activeLegacyRefresh.ExistingMemoryUnitId.ShouldBe("mu-legacy-refresh");
        activeLegacyRefresh.IsSuperseded.ShouldBeFalse();

        // 3. Superseded legacy refresh (current pointer moved on) flags IsSuperseded = true.
        db.StringGetAsync(Arg.Is<RedisKey>(k => k == sourceKey), Arg.Any<CommandFlags>()).Returns((RedisValue)"mu-newer-refresh");
        IdempotencyResult supersededLegacyRefresh = await activity.RunAsync(
            context,
            new IdempotencyInput("file:///doc.pdf", "tenant-1", "case-1", "legacy-tok", RefreshExistingSource: true));
        supersededLegacyRefresh.IsDuplicate.ShouldBeTrue();
        supersededLegacyRefresh.ExistingMemoryUnitId.ShouldBe("mu-legacy-refresh");
        supersededLegacyRefresh.IsSuperseded.ShouldBeTrue();
    }

    private static (IDatabase Db, IConnectionMultiplexer Redis) CreateRedis()
    {
        IDatabase db = Substitute.For<IDatabase>();
        db.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), Arg.Any<CommandFlags>())
            .Returns(RedisResult.Create((RedisValue)1));
        IConnectionMultiplexer redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(db);
        return (db, redis);
    }
}
