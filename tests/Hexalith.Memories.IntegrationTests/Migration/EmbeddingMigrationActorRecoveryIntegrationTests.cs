// <copyright file="EmbeddingMigrationActorRecoveryIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Migration;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.Server.Migration;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

/// <summary>Verifies the operator recovery path through the real Dapr tenant configuration actor.</summary>
[Collection("AspireIngestionPipeline")]
[Trait("Category", "Integration")]
public sealed class EmbeddingMigrationActorRecoveryIntegrationTests(AspireIngestionPipelineFixture fixture)
{
    [Theory]
    [InlineData(EmbeddingMigrationMode.Abort, false, false)]
    [InlineData(EmbeddingMigrationMode.Rollback, false, false)]
    [InlineData(EmbeddingMigrationMode.Abort, true, true)]
    [InlineData(EmbeddingMigrationMode.Rollback, true, false)]
    public async Task OperatorRecovery_RestoresExactActorConfiguration(EmbeddingMigrationMode mode, bool priorStaging, bool cutoverSecond)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = $"tenant-migration-actor-{Guid.NewGuid():N}";
        const string firstOwner = "migration-first";
        string owner = firstOwner;
        TenantEmbeddingConfig previous = EmbeddingProviderDefaults.Google() with { RateLimitPerMinute = 204 };
        TenantEmbeddingConfig target = EmbeddingProviderDefaults.Ollama();
        await fixture.ProvisionActiveTenantAsync(tenant, vectorDimensions: previous.Dimensions, cancellationToken: ct);
        IDatabase db = fixture.RedisConnection.GetDatabase();
        string lockKey = $"{tenant}:embedding-migration:lock";
        ITenantConfigurationActor actor = fixture.CreateTenantConfigurationActorProxy(tenant);
        IEmbeddingMigrationConfigurationActor migrationActor = fixture.CreateEmbeddingMigrationConfigurationActorProxy(tenant);
        await actor.SetEmbeddingConfigAsync(previous, forceReindex: false);
        IActorProxyFactory proxyFactory = Substitute.For<IActorProxyFactory>();
        proxyFactory.CreateActorProxy<ITenantConfigurationActor>(Arg.Any<ActorId>(), Arg.Any<string>()).Returns(actor);
        proxyFactory.CreateActorProxy<IEmbeddingMigrationConfigurationActor>(Arg.Any<ActorId>(), Arg.Any<string>()).Returns(migrationActor);
        RedisEmbeddingMigrationStore store = new(fixture.RedisConnection, null!, proxyFactory);
        EmbeddingMigrationLease lease = await store.StartMigrationMarkerAsync(
            tenant, previous, target, owner, TimeSpan.FromMinutes(5), resume: false, recoverStaleLock: false, ct);
        await store.PrepareStagingSemanticIndexesAsync(tenant, target, lease.Version, ct);
        await store.CutoverStagingSemanticIndexesAsync(tenant, previous, target, lease, ct);
        (await actor.GetEmbeddingConfigAsync()).ShouldBe(target);

        if (priorStaging)
        {
            await store.CompleteMigrationMarkerAsync(tenant, target, lease, ct);
            (previous, target) = (target, previous);
            owner = "migration-next";
            lease = await store.StartMigrationMarkerAsync(
                tenant, previous, target, owner, TimeSpan.FromMinutes(5), resume: false, recoverStaleLock: false, ct);
            await store.PrepareStagingSemanticIndexesAsync(tenant, target, lease, ct);
            await Should.ThrowAsync<InvalidOperationException>(() => store.ResumeMigrationRecoveryAsync(
                tenant, previous, previous, owner, TimeSpan.FromMinutes(5), recoverStaleLock: false, EmbeddingMigrationMode.Rollback, ct));
            if (cutoverSecond)
            {
                await store.CutoverStagingSemanticIndexesAsync(tenant, previous, target, lease, ct);
                await Should.ThrowAsync<InvalidOperationException>(() => store.StartMigrationMarkerAsync(
                    tenant, target, previous, owner, TimeSpan.FromMinutes(5), resume: true, recoverStaleLock: false, ct));
            }
        }

        TenantEmbeddingConfig before = priorStaging && !cutoverSecond ? previous : target;
        (await actor.GetEmbeddingConfigAsync()).ShouldBe(before);
        if (!priorStaging || cutoverSecond)
        {
            RedisKey active = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenant);
            HashEntry[] retained = await db.HashGetAllAsync(active);
            await db.KeyDeleteAsync(lockKey);
            await Should.ThrowAsync<InvalidOperationException>(() => store.StartMigrationMarkerAsync(
                tenant, before, previous, "replacement-live", TimeSpan.FromMinutes(5), resume: false, recoverStaleLock: false, ct));
            (await db.HashGetAllAsync(active)).OrderBy(entry => entry.Name.ToString()).ShouldBe(retained.OrderBy(entry => entry.Name.ToString()));
            (await db.KeyExistsAsync(lockKey)).ShouldBeFalse();
            await db.StringSetAsync(lockKey, owner, TimeSpan.FromMinutes(5));
        }

        await Should.ThrowAsync<Exception>(() => migrationActor.ApplyEmbeddingMigrationConfigAsync(
            new(target, lease with { OwnerId = "stale-owner" })));
        (await actor.GetEmbeddingConfigAsync()).ShouldBe(before);

        var service = new EmbeddingVectorMigrationService(store, Substitute.For<IEmbeddingMigrationVectorGenerator>());
        EmbeddingMigrationOptions options = new()
        {
            Mode = mode,
            TenantId = tenant,
            OwnerId = owner,
            Yes = true,
            TargetProvider = target.Provider,
            TargetModel = target.Model,
            TargetDimensions = target.Dimensions,
        };
        if (cutoverSecond)
        {
            string selected = $"{tenant}:embedding-migration:{target.Provider}:{target.Model}";
            (await db.HashDeleteAsync(selected, "previousTargetsCaptured")).ShouldBeTrue();
            EmbeddingMigrationResult ambiguous = await service.RunAsync(options, ct);
            ambiguous.ExitCode.ShouldBe(EmbeddingMigrationExitCodes.DomainError);
            ambiguous.Message.ShouldContain("previous active generation unambiguously");
            (await actor.GetEmbeddingConfigAsync()).ShouldBe(target);
            await db.HashSetAsync(selected, "previousTargetsCaptured", "1");
        }

        EmbeddingMigrationResult result = await service.RunAsync(options, ct);

        result.ExitCode.ShouldBe(EmbeddingMigrationExitCodes.Success, result.Message);
        (await actor.GetEmbeddingConfigAsync()).ShouldBe(previous);
        (await store.GetActiveMigrationMarkerAsync(tenant, ct)).ShouldBeNull();
        (await db.KeyExistsAsync(lockKey)).ShouldBeFalse();
        TenantEmbeddingConfig edited = previous with { RateLimitPerMinute = previous.RateLimitPerMinute + 1 };
        await actor.SetEmbeddingConfigAsync(edited, forceReindex: false);
        options.OwnerId = "repeat-recovery";
        EmbeddingMigrationResult repeated = await service.RunAsync(options, ct);
        repeated.ExitCode.ShouldBe(EmbeddingMigrationExitCodes.Success, repeated.Message);
        (await actor.GetEmbeddingConfigAsync()).ShouldBe(edited);
        options.Mode = mode == EmbeddingMigrationMode.Abort ? EmbeddingMigrationMode.Rollback : EmbeddingMigrationMode.Abort;
        EmbeddingMigrationResult opposite = await service.RunAsync(options, ct);
        opposite.ExitCode.ShouldBe(EmbeddingMigrationExitCodes.DomainError);
        (await actor.GetEmbeddingConfigAsync()).ShouldBe(edited);
        (await db.KeyExistsAsync(lockKey)).ShouldBeFalse();
        foreach (string alias in new[]
        {
            IndexSchemaDefinitions.GetSemanticActiveAliasName(tenant),
            IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenant),
        })
        {
            RedisResult info = await db.ExecuteAsync("FT.INFO", alias);
            IndexSchemaDefinitions.TryGetVectorDimensions(info, "embedding", out int dimensions).ShouldBeTrue();
            dimensions.ShouldBe(previous.Dimensions);
        }

        if (priorStaging)
        {
            RedisResult previousGeneration = await db.ExecuteAsync("FT.INFO", IndexSchemaDefinitions.GetSemanticStagingIndexName(tenant, firstOwner));
            IndexSchemaDefinitions.TryGetVectorDimensions(previousGeneration, "embedding", out int dimensions).ShouldBeTrue();
            dimensions.ShouldBe(previous.Dimensions);
        }
    }
}
