// <copyright file="EmbeddingMigrationMarkerMonitorIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Migration;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Migration;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Tenants;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>Proves the telemetry warning and Redis end state for embedding migration markers.</summary>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class EmbeddingMigrationMarkerMonitorIntegrationTests(RedisStackFixture redis)
{
    private const int UnownedEvent = 7610;
    private const int UnverifiedEvent = 7611;
    private const int EnrollmentUnavailableEvent = 7612;
    private const string MarkerOwner = "private-marker-owner";
    private const string ForeignOwner = "private-foreign-owner";
    private static readonly TimeSpan LeaseTtl = TimeSpan.FromMinutes(10);

    [Fact]
    public async Task ExpiryAndHandoffsWarnOnlyWithoutCurrentOwnerAndNeverChangeRedis()
    {
        TenantInfo tenant = MakeTenant();
        IDatabase db = redis.Connection.GetDatabase();
        RedisKey markerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenant.Id);
        RedisKey lockKey = RedisEmbeddingMigrationStore.GetLockKey(tenant.Id);
        HashEntry[] marker = Marker(tenant.Id);
        EmbeddingMigrationWarningCapture logger = new();
        FakeTimeProvider time = new();
        using EmbeddingMigrationMarkerMonitor monitor = CreateMonitor(logger, time);

        try
        {
            await db.HashSetAsync(markerKey, marker);
            await db.StringSetAsync(lockKey, MarkerOwner, LeaseTtl);
            await monitor.ObserveAsync([tenant]);
            logger.Warnings.ShouldBeEmpty();

            await db.KeyExpireAsync(lockKey, TimeSpan.FromMilliseconds(20));
            await WaitUntilAsync(async () => !await db.KeyExistsAsync(lockKey));
            await monitor.ObserveAsync([tenant]);
            await monitor.ObserveAsync([tenant]);
            AssertWarnings(logger, (UnownedEvent, tenant.Id));
            (await db.KeyExistsAsync(lockKey)).ShouldBeFalse();
            await AssertMarkerUnchangedAsync(db, markerKey, marker);

            // A Redis transaction changes both owner values to another owner during a real handoff.
            marker = Marker(tenant.Id, MigrationMarkerStatus.Resumed, owner: ForeignOwner);
            ITransaction handoff = db.CreateTransaction();
            Task updateMarker = handoff.HashSetAsync(markerKey, marker);
            Task<bool> updateLease = handoff.StringSetAsync(lockKey, ForeignOwner, LeaseTtl);
            (await handoff.ExecuteAsync()).ShouldBeTrue();
            await updateMarker;
            (await updateLease).ShouldBeTrue();
            time.Advance(TimeSpan.FromMinutes(5));
            await monitor.ObserveAsync([tenant]);
            AssertWarnings(logger, (UnownedEvent, tenant.Id));

            await db.StringSetAsync(lockKey, MarkerOwner, LeaseTtl);
            DateTime? originalExpiry = await db.KeyExpireTimeAsync(lockKey);
            originalExpiry.ShouldNotBeNull();
            await monitor.ObserveAsync([tenant]);
            AssertWarnings(logger, (UnownedEvent, tenant.Id), (UnownedEvent, tenant.Id));
            (await db.StringGetAsync(lockKey)).ToString().ShouldBe(MarkerOwner);
            (await db.KeyExpireTimeAsync(lockKey)).ShouldBe(originalExpiry);
            await AssertMarkerUnchangedAsync(db, markerKey, marker);

        }
        finally
        {
            await db.KeyDeleteAsync([markerKey, lockKey]);
        }
    }

    [Theory]
    [InlineData(null, false, false)]
    [InlineData(MigrationMarkerStatus.Completed, false, false)]
    [InlineData(MigrationMarkerStatus.Aborted, true, false)]
    [InlineData(MigrationMarkerStatus.RolledBack, true, false)]
    [InlineData(MigrationMarkerStatus.Aborted, false, true)]
    [InlineData(MigrationMarkerStatus.RolledBack, false, true)]
    public async Task UsesWriteGuardTerminalDisposition(string? status, bool cleanupVerified, bool warns)
    {
        TenantInfo tenant = MakeTenant();
        IDatabase db = redis.Connection.GetDatabase();
        RedisKey markerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenant.Id);
        RedisKey lockKey = RedisEmbeddingMigrationStore.GetLockKey(tenant.Id);
        HashEntry[] marker = status is null ? [] : Marker(tenant.Id, status, cleanupVerified);
        EmbeddingMigrationWarningCapture logger = new();
        using EmbeddingMigrationMarkerMonitor monitor = CreateMonitor(logger, new FakeTimeProvider());

        try
        {
            if (marker.Length != 0)
            {
                await db.HashSetAsync(markerKey, marker);
            }

            await monitor.ObserveAsync([tenant]);
            if (warns)
            {
                AssertWarnings(logger, (UnownedEvent, tenant.Id));
            }
            else
            {
                logger.Warnings.ShouldBeEmpty();
            }

            (await db.KeyExistsAsync(lockKey)).ShouldBeFalse();
            await AssertMarkerUnchangedAsync(db, markerKey, marker);
        }
        finally
        {
            await db.KeyDeleteAsync([markerKey, lockKey]);
        }
    }

    [Fact]
    public async Task HostedProbeUsesProductionRegistrationWithoutScrapesAndSkipsTimedOutPage()
    {
        TenantInfo stalled = MakeTenant();
        TenantInfo corrupt = MakeTenant();
        TenantInfo unowned = MakeTenant();
        TenantInfo inactive = MakeTenant() with { Status = TenantStatus.Deleting };
        TenantInfo unregistered = MakeTenant();
        const string invalidMarker = "private-corrupt-persisted-value";
        IDatabase db = redis.Connection.GetDatabase();
        RedisKey corruptMarkerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(corrupt.Id);
        RedisKey corruptLockKey = RedisEmbeddingMigrationStore.GetLockKey(corrupt.Id);
        RedisKey unownedMarkerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(unowned.Id);
        RedisKey unownedLockKey = RedisEmbeddingMigrationStore.GetLockKey(unowned.Id);
        RedisKey inactiveMarkerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(inactive.Id);
        RedisKey outsideMarkerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(unregistered.Id);
        HashEntry[] unownedMarker = Marker(unowned.Id);
        HashEntry[] inactiveMarker = Marker(inactive.Id);
        HashEntry[] outsideMarker = Marker(unregistered.Id);
        EmbeddingMigrationWarningCapture logger = new();
        FakeTimeProvider time = new();
        DaprClient dapr = Substitute.For<DaprClient>();
        List<string> index = [stalled.Id, .. Enumerable.Range(0, 15).Select(_ => MakeTenant().Id), corrupt.Id, unowned.Id, inactive.Id];
        dapr.GetStateAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(index);
        TaskCompletionSource pageEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<StoredTenantRegistryEntry?> stuckEntry = new(TaskCreationOptions.RunContinuationsAsynchronously);
        dapr.GetStateAsync<StoredTenantRegistryEntry?>("statestore", $"tenant-registry-{stalled.Id}", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                pageEntered.TrySetResult();
                return stuckEntry.Task;
            });
        foreach (TenantInfo tenant in new[] { corrupt, unowned, inactive })
        {
            StoredTenantRegistryEntry entry = new TenantRegistryEntry(tenant, null);
            dapr.GetStateAsync<StoredTenantRegistryEntry?>("statestore", $"tenant-registry-{tenant.Id}", cancellationToken: Arg.Any<CancellationToken>())
                .Returns(entry);
        }

        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration["Memories:Testing:UseInMemoryCommandStore"] = "true";
        builder.AddMemoriesServerServices();
        ServiceDescriptor registration = builder.Services.Single(s => s.ServiceType == typeof(IHostedService)
            && s.ImplementationType == typeof(EmbeddingMigrationMarkerMonitor));

        // Start the production-registered worker with only its dependencies and no meter reader.
        ServiceCollection collection = new();
        ((IServiceCollection)collection).Add(registration);
        await using ServiceProvider services = collection
            .AddSingleton(new TenantRegistryService(dapr, NullLogger<TenantRegistryService>.Instance))
            .AddSingleton(Options.Create(new TenantReadCacheOptions()))
            .AddSingleton<ILogger<EmbeddingMigrationMarkerMonitor>>(logger)
            .AddKeyedSingleton("redis", redis.Connection)
            .AddSingleton<TimeProvider>(time)
            .BuildServiceProvider();
        IHostedService worker = services.GetRequiredService<IHostedService>();
        CancellationToken ct = TestContext.Current.CancellationToken;

        try
        {
            await db.StringSetAsync(corruptMarkerKey, invalidMarker);
            await db.StringSetAsync(corruptLockKey, MarkerOwner, LeaseTtl);
            DateTime? corruptExpiry = await db.KeyExpireTimeAsync(corruptLockKey);
            await db.HashSetAsync(unownedMarkerKey, unownedMarker);
            await db.StringSetAsync(unownedLockKey, ForeignOwner, LeaseTtl);
            DateTime? unownedExpiry = await db.KeyExpireTimeAsync(unownedLockKey);
            await db.HashSetAsync(inactiveMarkerKey, inactiveMarker);
            await db.HashSetAsync(outsideMarkerKey, outsideMarker);

            await worker.StartAsync(ct);
            await pageEntered.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
            time.Advance(TimeSpan.FromMilliseconds(1999));
            logger.Warnings.ShouldBeEmpty();
            time.Advance(TimeSpan.FromMilliseconds(1));
            await WaitUntilAsync(() => Task.FromResult(logger.Warnings.Any(w => w.EventId.Id == EnrollmentUnavailableEvent)));
            var pageWarning = logger.Warnings.Single();
            pageWarning.Fields.Single(field => field.Key == "Offset").Value.ShouldBe(0);
            pageWarning.Exception.ShouldBeNull();

            time.Advance(TimeSpan.FromMilliseconds(27_999));
            _ = dapr.Received(1).GetStateAsync<List<string>?>("statestore", "tenant-registry-index", cancellationToken: Arg.Any<CancellationToken>());
            time.Advance(TimeSpan.FromMilliseconds(1));
            await WaitUntilAsync(() => Task.FromResult(logger.Warnings.Count == 3));
            AssertWarnings(logger, (UnverifiedEvent, corrupt.Id), (UnownedEvent, unowned.Id));

            (await db.StringGetAsync(corruptMarkerKey)).ToString().ShouldBe(invalidMarker);
            (await db.KeyTimeToLiveAsync(corruptMarkerKey)).ShouldBeNull();
            (await db.StringGetAsync(corruptLockKey)).ToString().ShouldBe(MarkerOwner);
            (await db.KeyExpireTimeAsync(corruptLockKey)).ShouldBe(corruptExpiry);
            await AssertMarkerUnchangedAsync(db, unownedMarkerKey, unownedMarker);
            (await db.StringGetAsync(unownedLockKey)).ToString().ShouldBe(ForeignOwner);
            (await db.KeyExpireTimeAsync(unownedLockKey)).ShouldBe(unownedExpiry);
            await AssertMarkerUnchangedAsync(db, inactiveMarkerKey, inactiveMarker);
            await AssertMarkerUnchangedAsync(db, outsideMarkerKey, outsideMarker);
        }
        finally
        {
            stuckEntry.TrySetResult(null);
            await worker.StopAsync(ct);
            await db.KeyDeleteAsync([corruptMarkerKey, corruptLockKey, unownedMarkerKey, unownedLockKey, inactiveMarkerKey, outsideMarkerKey]);
        }
    }

    [Theory]
    [InlineData("matching-persistent", UnverifiedEvent)]
    [InlineData("foreign-persistent", UnverifiedEvent)]
    [InlineData("unknown-status", UnverifiedEvent)]
    [InlineData("oversized-lease", UnverifiedEvent)]
    [InlineData("malformed-byte-owners", UnverifiedEvent)]
    [InlineData("distinct-unicode-owners", UnownedEvent)]
    public async Task WarningDispositionsKeepStateAndThrottleUntilExactBoundary(string scenario, int eventId)
    {
        TenantInfo tenant = MakeTenant();
        IDatabase db = redis.Connection.GetDatabase();
        RedisKey markerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenant.Id);
        RedisKey lockKey = RedisEmbeddingMigrationStore.GetLockKey(tenant.Id);
        HashEntry[] marker = Marker(tenant.Id, scenario == "unknown-status" ? "private-unknown-status" : MigrationMarkerStatus.Started);
        RedisValue lease = scenario switch
        {
            "foreign-persistent" => ForeignOwner,
            "oversized-lease" => new string('x', 4097),
            "malformed-byte-owners" => new byte[] { 0x81 },
            "distinct-unicode-owners" => "private-é",
            _ => MarkerOwner,
        };
        if (scenario == "malformed-byte-owners")
        {
            // Both decode to the same replacement character with non-strict UTF-8.
            marker[1] = new HashEntry("ownerId", new byte[] { 0x80 });
        }
        else if (scenario == "distinct-unicode-owners")
        {
            marker[1] = new HashEntry("ownerId", "private-é");
        }

        bool persistent = scenario.EndsWith("-persistent", StringComparison.Ordinal);
        EmbeddingMigrationWarningCapture logger = new();
        FakeTimeProvider time = new();
        using EmbeddingMigrationMarkerMonitor monitor = CreateMonitor(logger, time);

        try
        {
            await db.HashSetAsync(markerKey, marker);
            if (persistent)
            {
                await db.StringSetAsync(lockKey, lease);
            }
            else
            {
                await db.StringSetAsync(lockKey, lease, LeaseTtl);
            }
            DateTime? expiry = await db.KeyExpireTimeAsync(lockKey);
            await monitor.ObserveAsync([tenant]);
            AssertWarnings(logger, (eventId, tenant.Id));
            time.Advance(TimeSpan.FromMinutes(5) - TimeSpan.FromMilliseconds(1));
            await monitor.ObserveAsync([tenant]);
            AssertWarnings(logger, (eventId, tenant.Id));
            time.Advance(TimeSpan.FromMilliseconds(1));
            await monitor.ObserveAsync([tenant]);
            AssertWarnings(logger, (eventId, tenant.Id), (eventId, tenant.Id));
            (await db.StringGetAsync(lockKey)).ShouldBe(lease);
            (await db.KeyExpireTimeAsync(lockKey)).ShouldBe(expiry);
            await AssertMarkerUnchangedAsync(db, markerKey, marker);
        }
        finally
        {
            await db.KeyDeleteAsync([markerKey, lockKey]);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OversizedMarkerIsUnverifiedWithoutChangingIt(bool tooManyFields)
    {
        TenantInfo tenant = MakeTenant();
        IDatabase db = redis.Connection.GetDatabase();
        RedisKey markerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenant.Id);
        HashEntry[] extraFields = tooManyFields
            ? Enumerable.Range(0, 65).Select(i => new HashEntry($"extra-{i}", "private-field-data")).ToArray()
            : [new HashEntry("targetModel", new string('x', 4097))];
        HashEntry[] marker = [.. Marker(tenant.Id).Where(field => tooManyFields || field.Name != "targetModel"), .. extraFields];
        EmbeddingMigrationWarningCapture logger = new();
        using EmbeddingMigrationMarkerMonitor monitor = CreateMonitor(logger, new FakeTimeProvider());

        try
        {
            await db.HashSetAsync(markerKey, marker);
            await monitor.ObserveAsync([tenant]);
            AssertWarnings(logger, (UnverifiedEvent, tenant.Id));
            await AssertMarkerUnchangedAsync(db, markerKey, marker);
        }
        finally
        {
            await db.KeyDeleteAsync(markerKey);
        }
    }

    private EmbeddingMigrationMarkerMonitor CreateMonitor(EmbeddingMigrationWarningCapture logger, TimeProvider time)
        => new(new TenantRegistryService(Substitute.For<DaprClient>(), NullLogger<TenantRegistryService>.Instance),
            Options.Create(new TenantReadCacheOptions()), redis.Connection, logger, time);

    private static TenantInfo MakeTenant()
        => new($"marker-monitor-{Guid.NewGuid():N}", "Marker Monitor", TenantStatus.Active, DateTimeOffset.UtcNow);

    private static HashEntry[] Marker(string tenantId, string status = MigrationMarkerStatus.Started, bool cleanupVerified = false, string owner = MarkerOwner)
        =>
        [
            new("tenantId", tenantId),
            new("ownerId", owner),
            new("migrationVersion", "private-migration-version"),
            new("status", status),
            new("targetProvider", "private-provider"),
            new("targetModel", "private-model"),
            new("targetDimensions", 2560),
            new("cleanupVerified", cleanupVerified ? "1" : "0"),
        ];

    private static async Task AssertMarkerUnchangedAsync(IDatabase db, RedisKey markerKey, HashEntry[] expected)
    {
        (await db.HashGetAllAsync(markerKey)).OrderBy(e => e.Name.ToString(), StringComparer.Ordinal)
            .ShouldBe(expected.OrderBy(e => e.Name.ToString(), StringComparer.Ordinal));
        (await db.KeyTimeToLiveAsync(markerKey)).ShouldBeNull();
    }

    private static void AssertWarnings(EmbeddingMigrationWarningCapture logger, params (int Id, string TenantId)[] expected)
    {
        var warnings = logger.Warnings.Where(w => w.EventId.Id != EnrollmentUnavailableEvent).ToArray();
        warnings.Length.ShouldBe(expected.Length);
        for (int i = 0; i < warnings.Length; i++)
        {
            (EventId eventId, IReadOnlyList<KeyValuePair<string, object?>> fields, string message, Exception? exception) = warnings[i];
            eventId.Id.ShouldBe(expected[i].Id);
            eventId.Name.ShouldBe(eventId.Id == UnownedEvent ? "EmbeddingMigrationMarkerUnowned" : "EmbeddingMigrationMarkerObservationFailed");
            fields.Count.ShouldBe(2);
            fields[0].Key.ShouldBe("TenantId");
            fields[0].Value.ShouldBe(expected[i].TenantId);
            fields[1].Key.ShouldBe("{OriginalFormat}");
            message.ShouldContain(expected[i].TenantId);
            message.ShouldNotContain("private-");
            exception.ShouldBeNull();
        }
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!await condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
        }
    }
}
