// <copyright file="TenantIngestionOwnershipCapacityTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Ingestion;

using Microsoft.AspNetCore.DataProtection;

using Shouldly;

using StackExchange.Redis;

/// <summary>Measures the actual retained ownership boundary for distinct file sources.</summary>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class TenantIngestionOwnershipCapacityTests(RedisStackFixture redis)
{
    [Theory]
    [InlineData(false, 8192, 65536, 8192)]
    [InlineData(true, 7281, 65529, 14562)]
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
        controlRecord.HasValue.ShouldBeTrue();
        controlKeys.Length.ShouldBe(9);
        (await CountPhysicalKeysAsync(db, controlKeys, token)).ShouldBe(2L);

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
        (await CountPhysicalKeysAsync(db, owned, token)).ShouldBe(physicalKeys);

        IngestionInput overflow = CreateInput(tenant, admittedSources);
        string overflowUnit = UnitId(admittedSources);
        InvalidOperationException refusal = await Should.ThrowAsync<InvalidOperationException>(
            () => inventory.AdmitAsync(overflowUnit, overflow, token));
        refusal.Message.ShouldEndWith("tenant-ingestion-ownership-capacity");
        (await db.KeyExistsAsync(SourceInventoryStore.BuildKey(tenant, overflow.SourceUri)).WaitAsync(token)).ShouldBeFalse();
        owned.ToHashSet().SetEquals(await ReadOwnedKeysAsync(db, registry, token)).ShouldBeTrue();
        (await CountPhysicalKeysAsync(db, owned, token)).ShouldBe(physicalKeys);

        await TenantIngestionOwnership.PurgeAsync(connection, tenant, payloads: null, token);
        (await CountPhysicalKeysAsync(db, owned, token)).ShouldBe(0L);
        (await db.KeyExistsAsync(registry).WaitAsync(token)).ShouldBeFalse();
        (await db.StringGetAsync(TenantIngestionOwnership.Fence(tenant)).WaitAsync(token)).ShouldBe((RedisValue)"1");
        InvalidOperationException fenced = await Should.ThrowAsync<InvalidOperationException>(
            () => inventory.AdmitAsync(overflowUnit, overflow, token));
        fenced.Message.ShouldEndWith("tenant-ingestion-erased");

        controlKeys.ToHashSet().SetEquals(await ReadOwnedKeysAsync(db, controlRegistry, token)).ShouldBeTrue();
        (await CountPhysicalKeysAsync(db, controlKeys, token)).ShouldBe(2L);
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
