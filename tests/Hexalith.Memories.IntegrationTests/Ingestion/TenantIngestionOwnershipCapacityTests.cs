// <copyright file="TenantIngestionOwnershipCapacityTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.DerivedStores;
using Hexalith.Memories.Server.Identifiers;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Microsoft.Extensions.Options;
using NSubstitute;

using Microsoft.AspNetCore.DataProtection;

using Shouldly;

using StackExchange.Redis;

/// <summary>Measures the actual retained ownership boundary for distinct file sources.</summary>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class TenantIngestionOwnershipCapacityTests(RedisStackFixture redis)
{
    /// <summary>Refused issuance leaves no owned names, source or generation metadata behind.</summary>
    [Theory]
    [InlineData("producer")]
    [InlineData("correction")]
    [InlineData("tombstone")]
    [InlineData("candidate")]
    [InlineData("race")]
    public async Task RejectedSourcesDoNotReserveCapacity(string mode)
    {
        var token = TestContext.Current.CancellationToken;
        string tenant = $"reject-{Guid.NewGuid():N}", control = $"control-{Guid.NewGuid():N}";
        string unit = CaseAndMemoryUnitIdIssuer.Issue(), caseId = CaseAndMemoryUnitIdIssuer.Issue();
        string key = TenantIngestionOwnership.Key(tenant);
        var settings = Options.Create(new IngestionSettings
        {
            OwnershipGeneration = Guid.NewGuid().ToString("N"),
            OwnershipWriterExclusionEvidenceId = "independent-test-writers",
        });
        var db = redis.Connection.GetDatabase();
        var codec = new QueryCursorCodec(new EphemeralDataProtectionProvider(), "refusals");
        var store = new SourceInventoryStore(redis.Connection, codec, settings);
        var admission = CreateInput(tenant, 0) with { CaseId = caseId };
        await store.AdmitAsync(unit, admission with { TenantId = control }, token);
        if (mode == "producer") { await store.AdmitAsync(unit, admission, token); }
        if (mode == "correction") { await db.StringSetAsync(RedisDerivedStoreService.BuildUnitFenceKey(tenant, unit), "running"); }
        if (mode == "tombstone") { await db.StringSetAsync(SourcePublicationVisibility.Tombstone(tenant, unit), "1"); }
        if (mode == "candidate") { await db.HashSetAsync(IndexSchemaDefinitions.BuildLegacyNaturalLanguageSemanticKey(tenant, unit), "id", unit); }

        var expected = (await ReadOwnedKeysAsync(db, key, token)).ToHashSet();
        var writer = store;
        if (mode == "race")
        {
            bool injected = false;
            var raced = RetryDatabaseInterception.Create(db, (script, _) => !injected && script.Contains("unit-ownership-producer-conflict", StringComparison.Ordinal),
                async () =>
                {
                    injected = true;
                    await store.AdmitAsync(unit, admission, token);
                    expected = (await ReadOwnedKeysAsync(db, key, token)).ToHashSet();
                });
            var connection = Substitute.For<IConnectionMultiplexer>();
            connection.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(raced);
            writer = new SourceInventoryStore(connection, codec, settings);
        }

        for (int n = 1; n <= 3; n++)
        {
            var rejected = CreateInput(tenant, n) with { CaseId = CaseAndMemoryUnitIdIssuer.Issue() };
            var error = await Should.ThrowAsync<RedisServerException>(() => writer.AdmitAsync(unit, rejected, token,
                ownershipGeneration: mode == "candidate" ? settings.Value.OwnershipGeneration : null));
            error.Message.ShouldContain(mode is "candidate" or "tombstone"
                ? "source-publication-existing-candidate" : "unit-ownership-producer-conflict");
            (await db.KeyExistsAsync(SourceInventoryStore.BuildKey(tenant, rejected.SourceUri))).ShouldBeFalse();
            expected.SetEquals(await ReadOwnedKeysAsync(db, key, token)).ShouldBeTrue();
            (await db.KeyExistsAsync(UnitOwnershipAuthority.GenerationKey(settings.Value.OwnershipGeneration!))).ShouldBeFalse();
            (await db.KeyExistsAsync(UnitOwnershipAuthority.Key(tenant, unit))).ShouldBeFalse();
            (await db.KeyExistsAsync(SourcePublicationVisibility.KeyProvenance(tenant, unit))).ShouldBeFalse();
            (await db.KeyExistsAsync(UnitOwnershipAuthority.ProducerScopeKey(tenant, unit))).ShouldBe(mode is "producer" or "race");
        }

        await TenantIngestionOwnership.PurgeAsync(redis.Connection, tenant, null, token);
        (await db.KeyExistsAsync(key)).ShouldBeFalse();
        (await db.KeyExistsAsync(SourceInventoryStore.BuildKey(control, admission.SourceUri))).ShouldBeTrue();
        (await db.SetLengthAsync(TenantIngestionOwnership.Key(control))).ShouldBe(8);
    }

    [Theory]
    [InlineData(false, 8192, 65536, 16384)]
    [InlineData(true, 7281, 65529, 21843)]
    public async Task CapacityRefusalAndPurge_PreserveMatchingOtherTenant(
        bool completeSource, int admittedSources, int ownedMembers, int physicalKeys)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        budget.CancelAfter(TimeSpan.FromMinutes(3));
        CancellationToken token = budget.Token;
        IConnectionMultiplexer connection = redis.Connection;
        IDatabase db = connection.GetDatabase();
        var inventory = new SourceInventoryStore(
            connection, new QueryCursorCodec(new EphemeralDataProtectionProvider(), nameof(TenantIngestionOwnershipCapacityTests)));
        string tenant = $"ownership-capacity-{Guid.NewGuid():N}";
        string controlTenant = $"ownership-control-{Guid.NewGuid():N}";
        IngestionInput control = CreateInput(controlTenant, 0);
        string controlUnit = UnitId(0);
        await inventory.AdmitAsync(controlUnit, control, token);
        await inventory.CompleteAsync(controlTenant, control.SourceUri, controlUnit, control.CaseId, controlUnit, token);

        RedisKey controlRegistry = TenantIngestionOwnership.Key(controlTenant);
        RedisKey controlSourceKey = SourceInventoryStore.BuildKey(controlTenant, control.SourceUri);
        RedisValue controlRecord = await db.StringGetAsync(controlSourceKey).WaitAsync(token);
        RedisKey[] controlKeys = await ReadOwnedKeysAsync(db, controlRegistry, token);
        RedisKey controlScope = UnitOwnershipAuthority.ProducerScopeKey(controlTenant, controlUnit);
        controlKeys.ShouldContain(controlScope);
        RedisValue expectedScope = UnitOwnershipAuthority.ProducerScope(controlTenant, controlUnit, control.CaseId, string.Empty);
        (await db.StringGetAsync(controlScope)).ShouldBe(expectedScope);
        controlRecord.HasValue.ShouldBeTrue();
        controlKeys.Length.ShouldBe(9);
        (await CountPhysicalKeysAsync(db, controlKeys, token)).ShouldBe(3L);

        for (int sequence = 0; sequence < admittedSources; sequence++)
        {
            IngestionInput input = CreateInput(tenant, sequence);
            string unit = UnitId(sequence);
            await inventory.AdmitAsync(unit, input, token);
            if (completeSource)
            {
                await inventory.CompleteAsync(tenant, input.SourceUri, unit, input.CaseId, unit, token);
            }
        }

        RedisKey registry = TenantIngestionOwnership.Key(tenant);
        RedisKey[] owned = await ReadOwnedKeysAsync(db, registry, token);
        owned.Length.ShouldBe(ownedMembers);
        string files = TenantIngestionOwnership.FileCandidates(tenant);
        (await db.SortedSetLengthAsync(files)).ShouldBe(admittedSources);
        var names = owned.ToHashSet();
        foreach (int[] batch in Enumerable.Range(0, admittedSources).Chunk(256))
        {
            RedisKey[] scopes = batch.Select(n => (RedisKey)UnitOwnershipAuthority.ProducerScopeKey(tenant, UnitId(n))).ToArray();
            scopes.All(names.Contains).ShouldBeTrue();
            (await db.StringGetAsync(scopes).WaitAsync(token)).ShouldBe(batch.Select(n =>
                (RedisValue)UnitOwnershipAuthority.ProducerScope(tenant, UnitId(n), control.CaseId, string.Empty)));
        }
        (await CountPhysicalKeysAsync(db, owned, token)).ShouldBe(physicalKeys);

        IngestionInput overflow = CreateInput(tenant, admittedSources);
        string overflowUnit = UnitId(admittedSources);
        InvalidOperationException refusal = await Should.ThrowAsync<InvalidOperationException>(
            () => inventory.AdmitAsync(overflowUnit, overflow, token));
        refusal.Message.ShouldEndWith("tenant-ingestion-ownership-capacity");
        (await db.KeyExistsAsync(SourceInventoryStore.BuildKey(tenant, overflow.SourceUri)).WaitAsync(token)).ShouldBeFalse();
        (await db.KeyExistsAsync(UnitOwnershipAuthority.ProducerScopeKey(tenant, overflowUnit))).ShouldBeFalse();
        owned.ToHashSet().SetEquals(await ReadOwnedKeysAsync(db, registry, token)).ShouldBeTrue();
        (await db.SortedSetLengthAsync(files)).ShouldBe(admittedSources);
        (await CountPhysicalKeysAsync(db, owned, token)).ShouldBe(physicalKeys);

        await TenantIngestionOwnership.PurgeAsync(connection, tenant, payloads: null, token);
        (await CountPhysicalKeysAsync(db, owned, token)).ShouldBe(0L);
        (await db.KeyExistsAsync(registry).WaitAsync(token)).ShouldBeFalse();
        (await db.KeyExistsAsync(files)).ShouldBeFalse();
        (await db.SortedSetLengthAsync(TenantIngestionOwnership.FileCandidates(controlTenant))).ShouldBe(1);
        (await db.StringGetAsync(TenantIngestionOwnership.Fence(tenant)).WaitAsync(token)).ShouldBe((RedisValue)"1");
        InvalidOperationException fenced = await Should.ThrowAsync<InvalidOperationException>(
            () => inventory.AdmitAsync(overflowUnit, overflow, token));
        fenced.Message.ShouldEndWith("tenant-ingestion-erased");

        controlKeys.ToHashSet().SetEquals(await ReadOwnedKeysAsync(db, controlRegistry, token)).ShouldBeTrue();
        (await CountPhysicalKeysAsync(db, controlKeys, token)).ShouldBe(3L);
        (await db.StringGetAsync(controlScope)).ShouldBe(expectedScope);
        (await db.StringGetAsync(controlSourceKey).WaitAsync(token)).ShouldBe(controlRecord);
        (await db.KeyExistsAsync(TenantIngestionOwnership.Fence(controlTenant)).WaitAsync(token)).ShouldBeFalse();
        await TenantIngestionOwnership.PurgeAsync(connection, controlTenant, payloads: null, token);
    }

    private static IngestionInput CreateInput(string tenant, int sequence) => new()
    {
        TenantId = tenant,
        CaseId = "capacity-case",
        SourceUri = $"urn:synthetic:dw735-{sequence}",
        SourceType = SourceType.File,
        ContentType = "text/plain",
        ContentBytes = [1, 2, 3],
        IngestedBy = "synthetic",
    };

    private static string UnitId(int sequence) => $"dw735-{sequence}";

    private static async Task<RedisKey[]> ReadOwnedKeysAsync(IDatabase db, RedisKey registry, CancellationToken token)
    {
        RedisValue[] members = await db.SetMembersAsync(registry).WaitAsync(token);
        return members.Select(member => (RedisKey)member.ToString()).ToArray();
    }

    private static async Task<long> CountPhysicalKeysAsync(IDatabase db, RedisKey[] keys, CancellationToken token)
    {
        long count = 0;
        foreach (RedisKey[] batch in keys.Chunk(256))
        {
            count += await db.KeyExistsAsync(batch).WaitAsync(token);
        }

        return count;
    }
}
