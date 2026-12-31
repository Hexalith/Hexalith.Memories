// <copyright file="OrphanSemanticIndexReconcilerIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Indexing;

using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Hosting;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Migration;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>Exercises the actual Redis Stack script against durable index definitions and documents.</summary>
/// <param name="fixture">The disposable, fixture-owned Redis Stack instance.</param>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class OrphanSemanticIndexReconcilerIntegrationTests(RedisStackFixture fixture)
{
    [Fact]
    public async Task DeniedOrphanRemainsWhileGrantedOrphanIsRemoved()
    {
        string granted = "allowed-" + Guid.NewGuid().ToString("N");
        string denied = "denied-" + Guid.NewGuid().ToString("N");
        IDatabase db = fixture.Connection.GetDatabase();
        foreach (string id in new[] { granted, denied })
        {
            await CreateIndexAsync(db, IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(id),
                IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(id));
        }

        string key = IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(denied) + "original";
        await db.HashSetAsync(key, "value", "unchanged");
        using var worker = new OrphanSemanticIndexReconciler(fixture.Connection, NullLogger<OrphanSemanticIndexReconciler>.Instance,
            new GrantedWorker(id => id == granted));
        await worker.ReconcileAsync(TestContext.Current.CancellationToken);

        var names = IndexNames(await db.ExecuteAsync("FT._LIST"));
        names.ShouldContain(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(denied));
        names.ShouldNotContain(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(granted));
        (await db.HashGetAsync(key, "value")).ToString().ShouldBe("unchanged");
    }

    [Fact]
    public async Task Sweep_RemovesOnlyTheOrphanIndexAndPreservesLiveAndForeignData()
    {
        string run = "dw214-" + Guid.NewGuid().ToString("N");
        string orphan = run + "-orphan";
        string healthy = run + "-healthy";
        string aliasOnly = run + "-alias";
        string naturalAliasOnly = run + "-nlalias";
        string protectedTenant = run + "-recovering";
        string migrating = run + "-locked";
        string corrupt = run + "-corrupt";
        string incomplete = run + "-incomplete";
        string terminal = run + "-terminal";
        string provisionedDuringDiscovery = run + "-race";
        string migratedDuringDiscovery = run + "-migration-race";
        string aliasReplacedTenant = run + "-replaced";
        string foreign = run + "-foreign";
        IDatabase db = fixture.Connection.GetDatabase();
        foreach (string tenant in new[] { orphan, healthy, aliasOnly, naturalAliasOnly, protectedTenant, migrating, corrupt,
            incomplete, terminal, provisionedDuringDiscovery, migratedDuringDiscovery, aliasReplacedTenant })
        {
            await CreateIndexAsync(db, IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenant),
                IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(tenant));
        }

        string foreignIndex = IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(foreign);
        string foreignPrefix = IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(healthy);
        await CreateIndexAsync(db, foreignIndex, foreignPrefix);
        await CreateIndexAsync(db, IndexSchemaDefinitions.GetSemanticIndexName(healthy),
            IndexSchemaDefinitions.GetSemanticKeyPrefix(healthy));
        string activeRawTarget = IndexSchemaDefinitions.GetSemanticStagingIndexName(aliasOnly, "retained");
        await CreateIndexAsync(db, activeRawTarget, IndexSchemaDefinitions.GetSemanticKeyPrefix(aliasOnly));
        string activeRawAlias = IndexSchemaDefinitions.GetSemanticActiveAliasName(aliasOnly);
        await db.ExecuteAsync("FT.ALIASADD", activeRawAlias, activeRawTarget);
        string activeNaturalAlias = IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(naturalAliasOnly);
        await db.ExecuteAsync("FT.ALIASADD", activeNaturalAlias,
            IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(naturalAliasOnly));

        string staging = IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(orphan, "retained");
        string stagingPrefix = IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(orphan) + "staging:retained:";
        await CreateIndexAsync(db, staging, stagingPrefix);
        string orphanKey = IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(orphan) + "original";
        string stagingKey = stagingPrefix + "protected";
        string controlKey = foreignPrefix + "control";
        await db.HashSetAsync(orphanKey, "value", "original bytes");
        await db.HashSetAsync(stagingKey, "value", "staging bytes");
        await db.HashSetAsync(controlKey, "value", "control bytes");
        string recoveryMarker = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(protectedTenant);
        string corruptMarker = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(corrupt);
        string incompleteMarker = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(incomplete);
        string terminalMarker = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(terminal);
        string raceMarker = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(migratedDuringDiscovery);
        string lease = RedisEmbeddingMigrationStore.GetLockKey(migrating);
        string raceLease = RedisEmbeddingMigrationStore.GetLockKey(migratedDuringDiscovery);
        await db.HashSetAsync(recoveryMarker, "status", MigrationMarkerStatus.Recovering);
        await db.StringSetAsync(corruptMarker, "wrong-type");
        await db.HashSetAsync(incompleteMarker, "migrationVersion", "missing-status");
        await db.HashSetAsync(terminalMarker,
            [new HashEntry("status", MigrationMarkerStatus.RolledBack), new HashEntry("cleanupVerified", "1")]);
        await db.StringSetAsync(lease, "owner");
        string aliasReplaced = IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(aliasReplacedTenant);
        string healthyNatural = IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(healthy);

        // Keep discovery stale across live raw provisioning, migration admission and a candidate
        // name reused as an alias of a control tenant index. Execute the guard on the primary.
        IDatabase staleDiscovery = Substitute.For<IDatabase>();
        staleDiscovery.ExecuteAsync("FT._LIST").Returns(async call =>
        {
            RedisResult snapshot = await db.ExecuteAsync("FT._LIST");
            IndexNames(snapshot).ShouldNotContain(IndexSchemaDefinitions.GetSemanticIndexName(provisionedDuringDiscovery));
            await CreateIndexAsync(db, IndexSchemaDefinitions.GetSemanticIndexName(provisionedDuringDiscovery),
                IndexSchemaDefinitions.GetSemanticKeyPrefix(provisionedDuringDiscovery));
            (await db.KeyExistsAsync(raceMarker)).ShouldBeFalse();
            (await db.KeyExistsAsync(raceLease)).ShouldBeFalse();
            ITransaction admission = db.CreateTransaction();
            Task<bool> markerWrite = admission.HashSetAsync(raceMarker, "status", MigrationMarkerStatus.Started);
            Task<bool> leaseWrite = admission.StringSetAsync(raceLease, "late-owner");
            (await admission.ExecuteAsync()).ShouldBeTrue();
            (await markerWrite).ShouldBeTrue();
            (await leaseWrite).ShouldBeTrue();
            _ = await db.ExecuteAsync("FT.DROPINDEX", aliasReplaced);
            _ = await db.ExecuteAsync("FT.ALIASADD", aliasReplaced, healthyNatural);
            return snapshot;
        });
        staleDiscovery.ScriptEvaluateAsync(Arg.Any<string>(), Arg.Any<RedisKey[]>(), Arg.Any<RedisValue[]>(), CommandFlags.DemandMaster)
            .Returns(call => db.ScriptEvaluateAsync(call.ArgAt<string>(0), call.ArgAt<RedisKey[]>(1),
                call.ArgAt<RedisValue[]>(2), call.ArgAt<CommandFlags>(3)));
        IConnectionMultiplexer connection = Substitute.For<IConnectionMultiplexer>();
        connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(staleDiscovery);
        using OrphanSemanticIndexReconciler first = new(connection, NullLogger<OrphanSemanticIndexReconciler>.Instance, new GrantedWorker());
        await first.ReconcileAsync(TestContext.Current.CancellationToken);

        string[] retained = IndexNames(await db.ExecuteAsync("FT._LIST"));
        retained.ShouldNotContain(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(orphan));
        foreach (string tenant in new[] { healthy, aliasOnly, naturalAliasOnly, protectedTenant, migrating, corrupt,
            incomplete, terminal, provisionedDuringDiscovery, migratedDuringDiscovery })
        {
            retained.ShouldContain(IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenant));
        }

        retained.ShouldContain(foreignIndex);
        retained.ShouldContain(staging);
        retained.ShouldContain(activeRawTarget);
        retained.ShouldContain(IndexSchemaDefinitions.GetSemanticIndexName(healthy));
        retained.ShouldContain(IndexSchemaDefinitions.GetSemanticIndexName(provisionedDuringDiscovery));
        retained.ShouldNotContain(IndexSchemaDefinitions.GetSemanticIndexName(naturalAliasOnly));
        _ = await db.ExecuteAsync("FT.INFO", activeRawAlias);
        _ = await db.ExecuteAsync("FT.INFO", activeNaturalAlias);
        RedisResult[] aliasedInfo = ((RedisResult[]?)await db.ExecuteAsync("FT.INFO", aliasReplaced))!;
        aliasedInfo[0].ToString().ShouldBe("index_name");
        aliasedInfo[1].ToString().ShouldBe(healthyNatural);
        (await db.HashGetAsync(orphanKey, "value")).ShouldBe((RedisValue)"original bytes");
        (await db.HashGetAsync(stagingKey, "value")).ShouldBe((RedisValue)"staging bytes");
        (await db.HashGetAsync(controlKey, "value")).ShouldBe((RedisValue)"control bytes");
        (await db.HashGetAsync(recoveryMarker, "status")).ShouldBe((RedisValue)MigrationMarkerStatus.Recovering);
        (await db.HashGetAsync(terminalMarker, "status")).ShouldBe((RedisValue)MigrationMarkerStatus.RolledBack);
        (await db.HashGetAsync(terminalMarker, "cleanupVerified")).ShouldBe((RedisValue)"1");
        (await db.HashGetAsync(incompleteMarker, "migrationVersion")).ShouldBe((RedisValue)"missing-status");
        (await db.StringGetAsync(corruptMarker)).ShouldBe((RedisValue)"wrong-type");
        (await db.StringGetAsync(lease)).ShouldBe((RedisValue)"owner");
        (await db.HashGetAsync(raceMarker, "status")).ShouldBe((RedisValue)MigrationMarkerStatus.Started);
        (await db.StringGetAsync(raceLease)).ShouldBe((RedisValue)"late-owner");

        using OrphanSemanticIndexReconciler second = new(fixture.Connection, NullLogger<OrphanSemanticIndexReconciler>.Instance, new GrantedWorker());
        await second.ReconcileAsync(TestContext.Current.CancellationToken);
        IndexNames(await db.ExecuteAsync("FT._LIST")).Order(StringComparer.Ordinal)
            .ShouldBe(retained.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Sweep_RefusesToDropWhenRedisRejectsFtInfo()
    {
        string tenant = "dw214-acl-" + Guid.NewGuid().ToString("N");
        string username = "dw214-test-" + Guid.NewGuid().ToString("N");
        string index = IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenant);
        const string fixturePassword = "fixture-only-index-check";
        IDatabase db = fixture.Connection.GetDatabase();
        string prefix = IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(tenant);
        await CreateIndexAsync(db, index, prefix);
        string key = prefix + "retained";
        await db.HashSetAsync(key, "value", "retained bytes");
        _ = await db.ExecuteAsync("ACL", "SETUSER", username, "on", ">" + fixturePassword, "allkeys", "+@all", "-ft.info");
        try
        {
            ConfigurationOptions options = ConfigurationOptions.Parse(fixture.ConnectionString);
            options.User = username;
            options.Password = fixturePassword;
            using ConnectionMultiplexer limited = await ConnectionMultiplexer.ConnectAsync(options);
            IDatabase limitedDb = limited.GetDatabase();
            RedisServerException rejected = await Should.ThrowAsync<RedisServerException>(() => limitedDb
                .ScriptEvaluateAsync("return redis.call('FT.INFO', ARGV[1])", values: [index]));
            rejected.Message.ShouldContain("ACL", Case.Insensitive);
            // Prove the fixture denies INFO, not DROPINDEX, so the drop guard is discriminating.
            string disposable = tenant + "-disposable";
            await CreateIndexAsync(db, disposable, prefix + "disposable:");
            _ = await limitedDb.ExecuteAsync("FT.DROPINDEX", disposable);

            using OrphanSemanticIndexReconciler reconciler = new(limited, NullLogger<OrphanSemanticIndexReconciler>.Instance, new GrantedWorker());
            await reconciler.ReconcileAsync(TestContext.Current.CancellationToken);

            IndexNames(await db.ExecuteAsync("FT._LIST")).ShouldContain(index);
            (await db.HashGetAsync(key, "value")).ShouldBe((RedisValue)"retained bytes");
        }
        finally
        {
            _ = await db.ExecuteAsync("ACL", "DELUSER", username);
        }
    }

    private static Task<RedisResult> CreateIndexAsync(IDatabase db, string name, string prefix)
        => db.ExecuteAsync("FT.CREATE", name, "ON", "HASH", "PREFIX", 1, prefix, "SCHEMA", "value", "TEXT");

    private static string[] IndexNames(RedisResult response)
        => ((RedisResult[]?)response ?? []).Select(value => value.ToString()).ToArray();
}
