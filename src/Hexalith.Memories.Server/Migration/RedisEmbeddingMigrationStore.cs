// <copyright file="RedisEmbeddingMigrationStore.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Migration;

using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Actors;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Tenants;

using NRedisStack;

using StackExchange.Redis;

/// <summary>Redis, DAPR actor, and tenant registry implementation of <see cref="IEmbeddingMigrationStore"/>.</summary>
/// <param name="redis">The Redis connection multiplexer.</param>
/// <param name="tenantRegistry">The committed tenant registry surface.</param>
/// <param name="actorProxyFactory">The DAPR actor proxy factory.</param>
public sealed partial class RedisEmbeddingMigrationStore(
    IConnectionMultiplexer redis,
    TenantRegistryService tenantRegistry,
    IActorProxyFactory actorProxyFactory) : IEmbeddingMigrationStore
{
    private const int ScanPageSize = 1000;
    private static readonly TimeSpan FailureListRetention = TimeSpan.FromDays(30);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> ListTenantIdsAsync(CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tenantRegistry);
        IReadOnlyList<TenantInfo> tenants = await tenantRegistry.ListTenantsAsync(ct).ConfigureAwait(false);
        return tenants.Select(t => t.Id).Where(id => !string.IsNullOrWhiteSpace(id)).Order(StringComparer.Ordinal).ToList();
    }

    /// <inheritdoc/>
    public async Task<TenantEmbeddingConfig> GetEmbeddingConfigAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ITenantConfigurationActor actor = CreateTenantConfigActor(tenantId);
        return await actor.GetEmbeddingConfigAsync().WaitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task SetEmbeddingConfigAsync(string tenantId, TenantEmbeddingConfig config, bool forceReindex, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(config);
        ITenantConfigurationActor actor = CreateTenantConfigActor(tenantId);
        await actor.SetEmbeddingConfigAsync(config, forceReindex).WaitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<EmbeddingMigrationTenantCounts> GetCountsAsync(
        string tenantId,
        TenantEmbeddingConfig targetConfig,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(targetConfig);
        IDatabase db = redis.GetDatabase();
        string syntacticPrefix = IndexSchemaDefinitions.GetSyntacticKeyPrefix(tenantId);
        string rawPrefix = IndexSchemaDefinitions.GetSemanticKeyPrefix(tenantId);
        string nlPrefix = IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(tenantId);
        string legacyNlPrefix = IndexSchemaDefinitions.GetLegacyNaturalLanguageSemanticKeyPrefix(tenantId);

        long syntactic = 0;
        await foreach (RedisKey _ in ScanKeysAsync(syntacticPrefix, ct).ConfigureAwait(false))
        {
            ct.ThrowIfCancellationRequested();
            syntactic++;
        }

        long raw = 0;
        long rawStale = 0;
        await foreach (RedisKey key in ScanKeysAsync(rawPrefix, ct).ConfigureAwait(false))
        {
            ct.ThrowIfCancellationRequested();
            if (!IndexSchemaDefinitions.TryParseSemanticMemoryUnitId(tenantId, key, out _))
            {
                continue;
            }

            raw++;
            SemanticMigrationState? state = await ReadSemanticStateAsync(db, key, ct).ConfigureAwait(false);
            if (!IsTargetState(state, targetConfig))
            {
                rawStale++;
            }
        }

        Dictionary<string, RedisKey> nlKeysByUnitId = new(StringComparer.Ordinal);
        await foreach (RedisKey key in ScanKeysAsync(legacyNlPrefix, ct).ConfigureAwait(false))
        {
            ct.ThrowIfCancellationRequested();
            AddScannedKey(
                nlKeysByUnitId,
                key,
                scannedKey => IndexSchemaDefinitions.TryParseLegacyNaturalLanguageSemanticMemoryUnitId(tenantId, scannedKey, out string id) ? id : null);
        }

        await foreach (RedisKey key in ScanKeysAsync(nlPrefix, ct).ConfigureAwait(false))
        {
            ct.ThrowIfCancellationRequested();
            AddScannedKey(
                nlKeysByUnitId,
                key,
                scannedKey => IndexSchemaDefinitions.TryParseNaturalLanguageSemanticMemoryUnitId(tenantId, scannedKey, out string id) ? id : null);
        }

        long nl = nlKeysByUnitId.Count;
        long nlStale = 0;
        foreach (RedisKey key in nlKeysByUnitId.Values)
        {
            ct.ThrowIfCancellationRequested();
            SemanticMigrationState? state = await ReadSemanticStateAsync(db, key, ct).ConfigureAwait(false);
            if (!IsTargetState(state, targetConfig))
            {
                nlStale++;
            }
        }

        return new EmbeddingMigrationTenantCounts(syntactic, raw, nl, rawStale, nlStale);
    }

    private static void AddScannedKey(Dictionary<string, RedisKey> keysByUnitId, RedisKey key, Func<RedisKey, string?> parseMemoryUnitId)
    {
        string? memoryUnitId = parseMemoryUnitId(key);
        if (string.IsNullOrEmpty(memoryUnitId))
        {
            return;
        }

        keysByUnitId[memoryUnitId] = key;
    }

    /// <inheritdoc/>
    public Task<EmbeddingMigrationIndexInfo> GetIndexInfoAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ct.ThrowIfCancellationRequested();
        IDatabase db = redis.GetDatabase();
        int? rawDimensions = TryGetIndexDimensions(db, IndexSchemaDefinitions.GetSemanticActiveAliasName(tenantId))
            ?? TryGetIndexDimensions(db, IndexSchemaDefinitions.GetSemanticIndexName(tenantId));
        int? nlDimensions = TryGetIndexDimensions(db, IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenantId))
            ?? TryGetIndexDimensions(db, IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenantId));
        return Task.FromResult(new EmbeddingMigrationIndexInfo(rawDimensions, nlDimensions));
    }

    /// <inheritdoc/>
    public async Task PrepareStagingSemanticIndexesAsync(string tenantId, TenantEmbeddingConfig targetConfig, string version, CancellationToken ct)
    {
        EmbeddingMigrationLease lease = await ReadCurrentStagingLeaseAsync(redis.GetDatabase(), tenantId, ct).ConfigureAwait(false);
        if (lease.Version != version)
        {
            throw new InvalidOperationException("The selected staging version no longer owns the embedding migration.");
        }

        await PrepareStagingSemanticIndexesAsync(tenantId, targetConfig, lease, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task PrepareStagingSemanticIndexesAsync(string tenantId, TenantEmbeddingConfig targetConfig, EmbeddingMigrationLease lease, CancellationToken ct)
    {
        IDatabase db = redis.GetDatabase();
        OwnedEmbeddingMigrationMarker marker = await ReadStagingMarkerAsync(db, tenantId, targetConfig, lease, ct).ConfigureAwait(false);
        await RedisNaturalLanguageNamespaceMigrator
            .MigrateAsync(db, GetAnyServer(), tenantId, ct)
            .ConfigureAwait(false);

        ITransaction transaction = CreateRecoveryTransaction(db, marker, lease);
        var search = new SearchCommandsAsync(transaction);
        Task<bool> raw = search.CreateAsync(
            IndexSchemaDefinitions.GetSemanticStagingIndexName(tenantId, lease.Version),
            IndexSchemaDefinitions.CreateSemanticStagingParams(tenantId, lease.Version),
            IndexSchemaDefinitions.CreateSemanticSchema(targetConfig.Dimensions));
        Task<bool> naturalLanguage = search.CreateAsync(
            IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(tenantId, lease.Version),
            IndexSchemaDefinitions.CreateNaturalLanguageSemanticStagingParams(tenantId, lease.Version),
            IndexSchemaDefinitions.CreateNaturalLanguageSemanticSchema(targetConfig.Dimensions));
        await ExecuteRecoveryTransactionAsync(transaction, ct).ConfigureAwait(false);
        bool[] created = await Task.WhenAll(ObserveIndexCreateAsync(raw), ObserveIndexCreateAsync(naturalLanguage)).ConfigureAwait(false);
        if (!created[0] || !created[1])
        {
            VerifyStagingIndexes(db, tenantId, targetConfig, lease.Version);
        }
    }

    private static async Task<bool> ObserveIndexCreateAsync(Task<bool> command)
    {
        try
        {
            if (!await command.ConfigureAwait(false))
            {
                throw new InvalidOperationException("Redis did not confirm the embedding migration staging index.");
            }

            return true;
        }
        catch (RedisServerException exception) when (exception.Message.Contains("Index already exists", StringComparison.OrdinalIgnoreCase))
        {
            // A previous attempt can leave the destination. Its schema is verified after both commands.
            return false;
        }
    }

    /// <inheritdoc/>
    public Task<EmbeddingMigrationLease> StartMigrationMarkerAsync(
        string tenantId,
        TenantEmbeddingConfig currentConfig,
        TenantEmbeddingConfig targetConfig,
        string ownerId,
        TimeSpan lockTtl,
        bool resume,
        bool recoverStaleLock,
        CancellationToken ct)
        => StartMigrationMarkerCoreAsync(tenantId, currentConfig, targetConfig, ownerId, lockTtl, resume, recoverStaleLock, recovery: null, ct);

    /// <inheritdoc/>
    public Task<EmbeddingMigrationLease> ResumeMigrationRecoveryAsync(
        string tenantId,
        TenantEmbeddingConfig currentConfig,
        TenantEmbeddingConfig targetConfig,
        string ownerId,
        TimeSpan lockTtl,
        bool recoverStaleLock,
        EmbeddingMigrationMode mode,
        CancellationToken ct)
        => StartMigrationMarkerCoreAsync(tenantId, currentConfig, targetConfig, ownerId, lockTtl, resume: true, recoverStaleLock, recovery: mode, ct);

    private async Task<EmbeddingMigrationLease> StartMigrationMarkerCoreAsync(
        string tenantId,
        TenantEmbeddingConfig currentConfig,
        TenantEmbeddingConfig targetConfig,
        string ownerId,
        TimeSpan lockTtl,
        bool resume,
        bool recoverStaleLock,
        EmbeddingMigrationMode? recovery,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(currentConfig);
        ArgumentNullException.ThrowIfNull(targetConfig);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        ArgumentOutOfRangeException.ThrowIfLessThan(lockTtl, TimeSpan.FromMilliseconds(1));

        // F21: refuse to persist a marker with non-positive dimensions; durable storage of a zero/negative
        // dimensions value would block every subsequent semantic write for the tenant.
        if (targetConfig.Dimensions <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetConfig),
                targetConfig.Dimensions,
                "Target embedding dimensions must be positive.");
        }

        IDatabase db = redis.GetDatabase();
        string key = GetMarkerKey(tenantId, targetConfig);
        string activeMarkerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenantId);
        string lockKey = GetLockKey(tenantId);

        if (resume)
        {
            Dictionary<string, string> existing = await ReadHashAsync(db, key, ct).ConfigureAwait(false);
            if (existing.Count == 0)
            {
                throw new InvalidOperationException(
                    $"--resume specified but no prior migration marker exists for tenant '{tenantId}' targeting '{targetConfig.Provider}/{targetConfig.Model}'.");
            }

            EnsureTargetMatches(tenantId, existing, targetConfig);
            EmbeddingMigrationLease lease = new(ownerId, RequireMarkerField(existing, "migrationVersion", tenantId));
            Dictionary<string, string> activeMarker = await ReadHashAsync(db, activeMarkerKey, ct).ConfigureAwait(false);
            bool recovering = existing.GetValueOrDefault("status") == MigrationMarkerStatus.Recovering;
            if (recovering && recovery is null)
            {
                throw new InvalidOperationException("Finish recovery for the retained embedding migration generation before resuming migration.");
            }

            if (recovery is not null)
            {
                ValidateRecoveryResume(tenantId, targetConfig, lease, existing, activeMarker, recovery.Value);
                if (IsVerifiedRecovery(existing, activeMarker, recovery.Value))
                {
                    return lease;
                }
            }
            else if (activeMarker.GetValueOrDefault("status") == MigrationMarkerStatus.Recovering || existing.GetValueOrDefault("cleanupVerified") == "1"
                || (activeMarker.GetValueOrDefault("status") == MigrationMarkerStatus.Cutover
                    && activeMarker.GetValueOrDefault("migrationVersion") != lease.Version))
            {
                throw new InvalidOperationException("The retained embedding migration generation is recovering or already closed.");
            }

            RedisValue retainedOwner = await db.StringGetAsync(lockKey, CommandFlags.DemandMaster).WaitAsync(ct).ConfigureAwait(false);
            bool acquire = retainedOwner.IsNull;
            if (!acquire && retainedOwner != ownerId)
            {
                throw new InvalidOperationException(recoverStaleLock
                    ? "Embedding migration lock could not be acquired; another owner holds the tenant lock."
                    : "Embedding migration lock is already owned by another active run.");
            }

            ITransaction transaction = db.CreateTransaction();
            _ = transaction.AddCondition(acquire ? Condition.KeyNotExists(lockKey) : Condition.StringEqual(lockKey, ownerId));
            _ = transaction.AddCondition(Condition.HashLengthGreaterThan(activeMarkerKey, -1));
            AddRetainedMarkerConditions(transaction, key, existing);
            AddRetainedMarkerConditions(transaction, activeMarkerKey, activeMarker);
            Task<bool> takeLease = transaction.StringSetAsync(lockKey, ownerId, lockTtl, when: acquire ? When.NotExists : When.Always);
            string retainedPhase = recovering ? MigrationMarkerStatus.Recovering
                : CutoverBegan(existing) ? MigrationMarkerStatus.Cutover : MigrationMarkerStatus.Resumed;
            HashEntry[] resumeEntries = BuildResumeMarkerEntries(lease, lockTtl, retainedPhase);
            if (recovering)
            {
                resumeEntries =
                [
                    .. resumeEntries,
                    new("recoveryAttempt", RequireMarkerField(existing, "recoveryAttempt", tenantId)),
                    new("recoveryMode", RequireMarkerField(existing, "recoveryMode", tenantId)),
                    new("recoveryRestore", RequireMarkerField(existing, "recoveryRestore", tenantId)),
                ];
            }

            await CommitOwnedMarkerUpdateAsync(
                transaction,
                key,
                activeMarkerKey,
                targetConfig,
                resumeEntries,
                ct,
                leaseAcquisition: takeLease).ConfigureAwait(false);
            return lease;
        }

        RedisValue currentOwner = await db.StringGetAsync(lockKey, CommandFlags.DemandMaster).WaitAsync(ct).ConfigureAwait(false);
        bool newLock = currentOwner.IsNull;
        if (!newLock && currentOwner != ownerId)
        {
            throw new InvalidOperationException(recoverStaleLock
                ? "Embedding migration lock could not be acquired; another owner holds the tenant lock."
                : "Embedding migration lock is already owned by another active run.");
        }

        ITransaction start = db.CreateTransaction();
        _ = start.AddCondition(newLock ? Condition.KeyNotExists(lockKey) : Condition.StringEqual(lockKey, ownerId));
        // HLEN succeeds on a hash or absent key. WATCH prevents a destination type change before EXEC.
        _ = start.AddCondition(Condition.HashLengthGreaterThan(key, -1));
        _ = start.AddCondition(Condition.HashLengthGreaterThan(activeMarkerKey, -1));
        _ = start.AddCondition(Condition.HashNotEqual(activeMarkerKey, "status", MigrationMarkerStatus.Recovering));
        _ = start.AddCondition(Condition.HashNotEqual(key, "status", MigrationMarkerStatus.Recovering));
        _ = start.AddCondition(Condition.HashNotEqual(activeMarkerKey, "status", MigrationMarkerStatus.Cutover));
        _ = start.AddCondition(Condition.HashNotEqual(key, "status", MigrationMarkerStatus.Cutover));
        Task<bool> setLock = start.StringSetAsync(lockKey, ownerId, lockTtl, when: newLock ? When.NotExists : When.Always);
        string version = ownerId;
        HashEntry[] entries = BuildMarkerEntries(tenantId, currentConfig, targetConfig, ownerId, version, MigrationMarkerStatus.Started);

        // These hashes can contain earlier runs for the same target. Clear only fields that
        // carry a previous generation's recovery authority in the same start transaction.
        RedisValue[] phaseFields = ["cutoverAt", "previousTargetsCaptured", "recoveryAttempt", "recoveryMode", "recoveryRestore", "cleanupVerified"];
        Task<long> clearTargetPhase = start.HashDeleteAsync(key, phaseFields);
        Task<long> clearActivePhase = start.HashDeleteAsync(activeMarkerKey, phaseFields);
        await CommitMarkerAndLeaseAsync(start, key, activeMarkerKey, entries, setLock, ct).ConfigureAwait(false);
        await Task.WhenAll(clearTargetPhase, clearActivePhase).ConfigureAwait(false);
        return new EmbeddingMigrationLease(ownerId, version);
    }

    /// <inheritdoc/>
    public async Task<EmbeddingMigrationMarker?> GetActiveMigrationMarkerAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        IDatabase db = redis.GetDatabase();
        return await EmbeddingMigrationMarkerReader.ReadActiveMarkerAsync(db, tenantId, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task HeartbeatMigrationMarkerAsync(string tenantId, TenantEmbeddingConfig targetConfig, EmbeddingMigrationLease lease, TimeSpan lockTtl, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(targetConfig);
        ArgumentNullException.ThrowIfNull(lease);
        ArgumentOutOfRangeException.ThrowIfLessThan(lockTtl, TimeSpan.FromMilliseconds(1));
        IDatabase db = redis.GetDatabase();
        string key = GetMarkerKey(tenantId, targetConfig);
        string activeMarkerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenantId);
        string lockKey = GetLockKey(tenantId);
        Dictionary<string, string> marker = await ReadHashAsync(db, key, ct).ConfigureAwait(false);
        EnsureTargetMatches(tenantId, marker, targetConfig);
        Dictionary<string, string> activeMarker = await ReadHashAsync(db, activeMarkerKey, ct).ConfigureAwait(false);
        EnsureTargetMatches(tenantId, activeMarker, targetConfig);

        ITransaction transaction = CreateOwnedMarkerTransaction(db, key, lockKey, lease, marker);
        _ = transaction.AddCondition(Condition.HashEqual(key, "ownerId", lease.OwnerId));
        _ = transaction.AddCondition(Condition.HashEqual(activeMarkerKey, "ownerId", lease.OwnerId));
        _ = transaction.AddCondition(Condition.HashEqual(activeMarkerKey, "migrationVersion", lease.Version));
        _ = transaction.AddCondition(Condition.HashNotEqual(key, "status", MigrationMarkerStatus.Recovering));
        _ = transaction.AddCondition(Condition.HashNotEqual(activeMarkerKey, "status", MigrationMarkerStatus.Recovering));
        AddMarkerTargetConditions(transaction, activeMarkerKey, activeMarker);
        string heartbeat = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        HashEntry[] entries =
        [
            new("ownerId", lease.OwnerId),
            new("migrationVersion", lease.Version),
            new("lastHeartbeatAt", heartbeat),
            new("updatedAt", heartbeat),
            new("expiresAt", DateTimeOffset.UtcNow.Add(lockTtl).ToString("O", CultureInfo.InvariantCulture)),
        ];
        Task<bool> renewLock = transaction.KeyExpireAsync(lockKey, lockTtl, ExpireWhen.Always);
        await CommitMarkerAndLeaseAsync(transaction, key, activeMarkerKey, entries, renewLock, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task VerifyStagingSemanticIndexesAsync(string tenantId, TenantEmbeddingConfig targetConfig, string version, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(targetConfig);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        ct.ThrowIfCancellationRequested();
        VerifyStagingIndexes(redis.GetDatabase(), tenantId, targetConfig, version);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task CutoverStagingSemanticIndexesAsync(
        string tenantId,
        TenantEmbeddingConfig previousConfig,
        TenantEmbeddingConfig targetConfig,
        EmbeddingMigrationLease lease,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(previousConfig);
        ArgumentNullException.ThrowIfNull(targetConfig);
        ArgumentNullException.ThrowIfNull(lease);
        IDatabase db = redis.GetDatabase();
        OwnedEmbeddingMigrationMarker marker = await ReadOwnedMarkerAsync(db, tenantId, targetConfig, lease, ct).ConfigureAwait(false);
        if (marker.Target["status"] == MigrationMarkerStatus.Recovering)
        {
            throw new InvalidOperationException("Finish recovery for the retained embedding migration generation before cutover.");
        }

        VerifyStagingIndexes(db, tenantId, targetConfig, lease.Version);
        string rawAlias = IndexSchemaDefinitions.GetSemanticActiveAliasName(tenantId);
        string naturalLanguageAlias = IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenantId);
        string rawStaging = IndexSchemaDefinitions.GetSemanticStagingIndexName(tenantId, lease.Version);
        string naturalLanguageStaging = IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(tenantId, lease.Version);
        bool continuingCutover = CutoverBegan(marker.Target);
        if (continuingCutover)
        {
            await VerifyLegacyPreviousTargetsAsync(db, tenantId, lease.Version, marker.Target, ct).ConfigureAwait(false);
        }

        string previousRaw = continuingCutover ? RequireMarkerField(marker.Target, "previousRawTarget", tenantId)
            : await ReadIndexNameAsync(db, rawAlias, ct).ConfigureAwait(false) ?? IndexSchemaDefinitions.GetSemanticIndexName(tenantId);
        string previousNaturalLanguage = continuingCutover ? RequireMarkerField(marker.Target, "previousNaturalLanguageTarget", tenantId)
            : await ReadIndexNameAsync(db, naturalLanguageAlias, ct).ConfigureAwait(false) ?? IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenantId);
        await VerifyPreviousIndexesAsync(db, tenantId, lease.Version, previousRaw, previousNaturalLanguage,
            ReadPreviousConfig(tenantId, marker.Target).Dimensions, ct).ConfigureAwait(false);

        ITransaction transaction = CreateRecoveryTransaction(db, marker, lease);
        Task<RedisResult> raw = transaction.ExecuteAsync("FT.ALIASUPDATE", rawAlias, rawStaging);
        Task<RedisResult> naturalLanguage = transaction.ExecuteAsync("FT.ALIASUPDATE", naturalLanguageAlias, naturalLanguageStaging);
        HashEntry[] phase =
        [
            new("status", MigrationMarkerStatus.Cutover),
            new("cutoverAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)),
            new("previousRawTarget", previousRaw),
            new("previousNaturalLanguageTarget", previousNaturalLanguage),
            new("previousTargetsCaptured", "1"),
        ];
        // If a server command refuses during EXEC, keep the cutover phase so the operator can
        // converge any partial alias updates against the original previous targets.
        await CommitOwnedMarkerUpdateAsync(transaction, marker.TargetKey, marker.ActiveKey, targetConfig, phase, ct).ConfigureAwait(false);
        await Task.WhenAll(raw, naturalLanguage).ConfigureAwait(false);

        await CreateMigrationConfigurationActor(tenantId)
            .ApplyEmbeddingMigrationConfigAsync(new(targetConfig, lease)).WaitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task CompleteMigrationMarkerAsync(string tenantId, TenantEmbeddingConfig targetConfig, EmbeddingMigrationLease lease, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(targetConfig);
        ArgumentNullException.ThrowIfNull(lease);
        IDatabase db = redis.GetDatabase();
        string key = GetMarkerKey(tenantId, targetConfig);
        string activeMarkerKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenantId);
        string lockKey = GetLockKey(tenantId);
        Dictionary<string, string> marker = await ReadHashAsync(db, key, ct).ConfigureAwait(false);
        EnsureTargetMatches(tenantId, marker, targetConfig);

        ITransaction transaction = CreateOwnedMarkerTransaction(db, key, lockKey, lease, marker);
        _ = transaction.AddCondition(Condition.HashEqual(key, "ownerId", lease.OwnerId));
        _ = transaction.AddCondition(Condition.HashEqual(activeMarkerKey, "ownerId", lease.OwnerId));
        _ = transaction.AddCondition(Condition.HashEqual(activeMarkerKey, "migrationVersion", lease.Version));
        _ = transaction.AddCondition(Condition.HashNotEqual(key, "status", MigrationMarkerStatus.Recovering));
        _ = transaction.AddCondition(Condition.HashNotEqual(activeMarkerKey, "status", MigrationMarkerStatus.Recovering));
        await CommitOwnedMarkerUpdateAsync(
            transaction,
            key,
            activeMarkerKey,
            targetConfig,
            [
                new("status", MigrationMarkerStatus.Completed),
                new("ownerId", lease.OwnerId),
                new("migrationVersion", lease.Version),
                new("completedAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)),
            ],
            ct,
            lockToRelease: lockKey).ConfigureAwait(false);
    }

    private static async Task CommitMarkerAndLeaseAsync(
        ITransaction transaction,
        RedisKey perTargetKey,
        RedisKey activeMarkerKey,
        HashEntry[] entries,
        Task<bool> lockChange,
        CancellationToken ct)
    {
        Task perTargetWrite = transaction.HashSetAsync(perTargetKey, entries);
        Task activeMarkerWrite = transaction.HashSetAsync(activeMarkerKey, entries);
        ct.ThrowIfCancellationRequested();
        if (!await transaction.ExecuteAsync().WaitAsync(ct).ConfigureAwait(false))
        {
            throw new InvalidOperationException("The embedding migration lock or marker destinations changed. No marker update was committed.");
        }

        await Task.WhenAll(perTargetWrite, activeMarkerWrite, lockChange).ConfigureAwait(false);
        if (!await lockChange.ConfigureAwait(false))
        {
            throw new InvalidOperationException("Redis did not apply the embedding migration lease update.");
        }
    }

    private static ITransaction CreateOwnedMarkerTransaction(
        IDatabase db,
        RedisKey perTargetKey,
        RedisKey lockKey,
        EmbeddingMigrationLease lease,
        IReadOnlyDictionary<string, string> retainedMarker)
    {
        ITransaction transaction = db.CreateTransaction();
        _ = transaction.AddCondition(Condition.StringEqual(lockKey, lease.OwnerId));
        _ = transaction.AddCondition(Condition.HashEqual(perTargetKey, "migrationVersion", lease.Version));
        AddMarkerTargetConditions(transaction, perTargetKey, retainedMarker);
        return transaction;
    }

    private static void AddMarkerTargetConditions(
        ITransaction transaction,
        RedisKey markerKey,
        IReadOnlyDictionary<string, string> marker)
    {
        _ = transaction.AddCondition(Condition.HashEqual(markerKey, "targetProvider", marker["targetProvider"]));
        _ = transaction.AddCondition(Condition.HashEqual(markerKey, "targetModel", marker["targetModel"]));
        _ = transaction.AddCondition(Condition.HashEqual(markerKey, "targetDimensions", marker["targetDimensions"]));
    }

    private static async Task CommitOwnedMarkerUpdateAsync(
        ITransaction transaction,
        RedisKey perTargetKey,
        RedisKey activeMarkerKey,
        TenantEmbeddingConfig activeTarget,
        HashEntry[] entries,
        CancellationToken ct,
        RedisKey? lockToRelease = null,
        Task<bool>? leaseAcquisition = null)
    {
        // Refresh the active target while preserving the original per-target metadata.
        Task perTargetWrite = transaction.HashSetAsync(perTargetKey, entries);
        Task activeWrite = transaction.HashSetAsync(activeMarkerKey,
        [
            .. entries,
            new("targetProvider", activeTarget.Provider),
            new("targetModel", activeTarget.Model),
            new("targetDimensions", activeTarget.Dimensions),
        ]);
        Task<bool>? release = lockToRelease is RedisKey lockKey ? transaction.KeyDeleteAsync(lockKey) : null;
        ct.ThrowIfCancellationRequested();
        if (!await transaction.ExecuteAsync().WaitAsync(ct).ConfigureAwait(false))
        {
            throw new InvalidOperationException("The run no longer owns the embedding migration lock or the retained marker changed.");
        }

        await Task.WhenAll(perTargetWrite, activeWrite, release ?? Task.CompletedTask, leaseAcquisition ?? Task.CompletedTask).ConfigureAwait(false);
        if ((leaseAcquisition is not null && !await leaseAcquisition.ConfigureAwait(false))
            || (release is not null && !await release.ConfigureAwait(false)))
        {
            throw new InvalidOperationException("Redis did not apply the embedding migration lease change.");
        }
    }

    /// <inheritdoc/>
    public async Task RecordFailureAsync(EmbeddingMigrationUnitFailure failure, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(failure);
        IDatabase db = redis.GetDatabase();
        string listKey = $"{failure.TenantId}:embedding-migration:failures";
        string json = JsonSerializer.Serialize(failure, MigrationJsonOptions);
        await db.ListRightPushAsync(listKey, json).WaitAsync(ct).ConfigureAwait(false);
        await db.KeyExpireAsync(listKey, FailureListRetention).WaitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<SyntacticMigrationUnit> EnumerateSyntacticUnitsAsync(
        string tenantId,
        int pageSize,
        [EnumeratorCancellation] CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        IDatabase db = redis.GetDatabase();
        string prefix = IndexSchemaDefinitions.GetSyntacticKeyPrefix(tenantId);
        await foreach (RedisKey key in ScanKeysAsync(prefix, ct, pageSize).ConfigureAwait(false))
        {
            ct.ThrowIfCancellationRequested();
            if (!IndexSchemaDefinitions.TryParseSyntacticMemoryUnitId(tenantId, key, out string memoryUnitId))
            {
                continue;
            }

            RedisValue[] values = await db.HashGetAsync(
                    key,
                    ["content", "caseId", "cloudeventSubject"])
                .WaitAsync(ct)
                .ConfigureAwait(false);

            yield return new SyntacticMigrationUnit(
                memoryUnitId,
                NullableString(values[0]),
                NullableString(values[1]),
                NullableString(values[2]));
        }
    }

    /// <inheritdoc/>
    public async Task<SemanticMigrationState?> GetRawSemanticStateAsync(string tenantId, string memoryUnitId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        IDatabase db = redis.GetDatabase();
        RedisKey key = await GetSemanticChunkOrReadKeyAsync(db, tenantId, memoryUnitId, ct).ConfigureAwait(false);
        if (!await db.KeyExistsAsync(key).WaitAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        return await ReadSemanticStateAsync(db, key, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<NaturalLanguageMigrationUnit?> GetNaturalLanguageSemanticUnitAsync(
        string tenantId,
        string memoryUnitId,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        IDatabase db = redis.GetDatabase();
        RedisKey key = await GetNaturalLanguageSemanticReadKeyAsync(db, tenantId, memoryUnitId, ct).ConfigureAwait(false);
        if (!await db.KeyExistsAsync(key).WaitAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        RedisValue[] values = await db.HashGetAsync(
                key,
                [
                    "caseId",
                    "naturalLanguageDescription",
                    "descriptionOrigin",
                    "descriptionConfidence",
                    "descriptionConfidenceSource",
                    "embeddingProvider",
                    "embeddingModel",
                    "embeddingDimensions",
                ])
            .WaitAsync(ct)
            .ConfigureAwait(false);

        SemanticMigrationState state = new(NullableString(values[5]), NullableString(values[6]), TryParseInt(values[7]));
        return new NaturalLanguageMigrationUnit(
            memoryUnitId,
            NullableString(values[0]),
            NullableString(values[1]),
            NullableString(values[2]),
            NullableString(values[3]),
            NullableString(values[4]),
            state);
    }

    /// <inheritdoc/>
    public async Task WriteRawSemanticAsync(
        string tenantId,
        TenantEmbeddingConfig targetConfig,
        RawSemanticMigrationWrite write,
        CancellationToken ct)
    {
        EmbeddingMigrationLease lease = await ReadCurrentStagingLeaseAsync(redis.GetDatabase(), tenantId, ct).ConfigureAwait(false);
        await WriteRawSemanticAsync(tenantId, targetConfig, lease, write, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task WriteRawSemanticAsync(
        string tenantId,
        TenantEmbeddingConfig targetConfig,
        EmbeddingMigrationLease lease,
        RawSemanticMigrationWrite write,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(targetConfig);
        ArgumentNullException.ThrowIfNull(write);
        IDatabase db = redis.GetDatabase();
        byte[] vectorBytes = ConvertVectorToLittleEndianBytes(write.Embedding);
        List<HashEntry> entries =
        [
            new("embedding", vectorBytes),
            new("memoryUnitId", write.MemoryUnitId),
            new("caseId", write.CaseId),
            new("embeddingProvider", targetConfig.Provider),
            new("embeddingModel", targetConfig.Model),
            new("embeddingDimensions", targetConfig.Dimensions),
        ];
        if (!string.IsNullOrWhiteSpace(write.CloudEventSubject))
        {
            entries.Add(new HashEntry("cloudeventSubject", write.CloudEventSubject));
        }

        OwnedEmbeddingMigrationMarker marker = await ReadStagingMarkerAsync(db, tenantId, targetConfig, lease, ct).ConfigureAwait(false);
        RedisKey key = IndexSchemaDefinitions.BuildSemanticStagingKey(tenantId, lease.Version, write.MemoryUnitId);
        await ReplaceStagingHashAsync(db, marker, lease, key, [.. entries], ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task WriteNaturalLanguageSemanticAsync(
        string tenantId,
        TenantEmbeddingConfig targetConfig,
        NaturalLanguageSemanticMigrationWrite write,
        CancellationToken ct)
    {
        EmbeddingMigrationLease lease = await ReadCurrentStagingLeaseAsync(redis.GetDatabase(), tenantId, ct).ConfigureAwait(false);
        await WriteNaturalLanguageSemanticAsync(tenantId, targetConfig, lease, write, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task WriteNaturalLanguageSemanticAsync(
        string tenantId,
        TenantEmbeddingConfig targetConfig,
        EmbeddingMigrationLease lease,
        NaturalLanguageSemanticMigrationWrite write,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(targetConfig);
        ArgumentNullException.ThrowIfNull(write);
        IDatabase db = redis.GetDatabase();
        byte[] vectorBytes = ConvertVectorToLittleEndianBytes(write.Embedding);
        List<HashEntry> entries =
        [
            new("embedding", vectorBytes),
            new("memoryUnitId", write.MemoryUnitId),
            new("caseId", write.CaseId),
            new("naturalLanguageDescription", write.NaturalLanguageDescription),
            new("embeddingProvider", targetConfig.Provider),
            new("embeddingModel", targetConfig.Model),
            new("embeddingDimensions", targetConfig.Dimensions),
        ];
        if (!string.IsNullOrWhiteSpace(write.DescriptionOrigin))
        {
            entries.Add(new HashEntry("descriptionOrigin", write.DescriptionOrigin));
        }

        if (!string.IsNullOrWhiteSpace(write.DescriptionConfidence))
        {
            entries.Add(new HashEntry("descriptionConfidence", write.DescriptionConfidence));
        }

        if (!string.IsNullOrWhiteSpace(write.DescriptionConfidenceSource))
        {
            entries.Add(new HashEntry("descriptionConfidenceSource", write.DescriptionConfidenceSource));
        }

        OwnedEmbeddingMigrationMarker marker = await ReadStagingMarkerAsync(db, tenantId, targetConfig, lease, ct).ConfigureAwait(false);
        RedisKey key = IndexSchemaDefinitions.BuildNaturalLanguageSemanticStagingKey(tenantId, lease.Version, write.MemoryUnitId);
        await ReplaceStagingHashAsync(db, marker, lease, key, [.. entries], ct).ConfigureAwait(false);
    }

    private static async Task ReplaceStagingHashAsync(
        IDatabase db,
        OwnedEmbeddingMigrationMarker marker,
        EmbeddingMigrationLease lease,
        RedisKey key,
        HashEntry[] entries,
        CancellationToken ct)
    {
        ITransaction transaction = CreateRecoveryTransaction(db, marker, lease);
        Task<bool> delete = transaction.KeyDeleteAsync(key);
        Task replace = transaction.HashSetAsync(key, entries);
        await ExecuteRecoveryTransactionAsync(transaction, ct).ConfigureAwait(false);
        await Task.WhenAll(delete, replace).ConfigureAwait(false);
    }

    private static async Task<EmbeddingMigrationLease> ReadCurrentStagingLeaseAsync(IDatabase db, string tenantId, CancellationToken ct)
    {
        Dictionary<string, string> marker = await ReadHashAsync(db, EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenantId), ct).ConfigureAwait(false);
        return new(RequireMarkerField(marker, "ownerId", tenantId), RequireMarkerField(marker, "migrationVersion", tenantId));
    }

    private static async Task<OwnedEmbeddingMigrationMarker> ReadStagingMarkerAsync(
        IDatabase db,
        string tenantId,
        TenantEmbeddingConfig targetConfig,
        EmbeddingMigrationLease lease,
        CancellationToken ct)
    {
        OwnedEmbeddingMigrationMarker marker = await ReadOwnedMarkerAsync(db, tenantId, targetConfig, lease, ct).ConfigureAwait(false);
        if (marker.Target["status"] is not (MigrationMarkerStatus.Started or MigrationMarkerStatus.Resumed or MigrationMarkerStatus.Cutover))
        {
            throw new InvalidOperationException("The retained embedding migration phase does not permit staging changes.");
        }

        return marker;
    }

    /// <inheritdoc/>
    public Task<bool> HasRetainedPreviousVersionIndexesAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ct.ThrowIfCancellationRequested();
        IDatabase db = redis.GetDatabase();
        bool rawExists = IndexExists(db, IndexSchemaDefinitions.GetSemanticPreviousAliasName(tenantId, "current"));
        bool nlExists = IndexExists(db, IndexSchemaDefinitions.GetNaturalLanguageSemanticPreviousAliasName(tenantId, "current"));
        return Task.FromResult(rawExists && nlExists);
    }

    private static byte[] ConvertVectorToLittleEndianBytes(float[] vector)
    {
        if (vector.Length == 0)
        {
            return [];
        }

        byte[] bytes = new byte[vector.Length * sizeof(float)];
        for (int i = 0; i < vector.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * sizeof(float)), vector[i]);
        }

        return bytes;
    }

    private static HashEntry[] BuildMarkerEntries(
        string tenantId,
        TenantEmbeddingConfig currentConfig,
        TenantEmbeddingConfig targetConfig,
        string ownerId,
        string version,
        string status)
    {
        string now = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        return
        [
            new("tenantId", tenantId),
            new("targetProvider", targetConfig.Provider),
            new("targetModel", targetConfig.Model),
            new("targetDimensions", targetConfig.Dimensions),
            new("previousProvider", currentConfig.Provider),
            new("previousModel", currentConfig.Model),
            new("previousDimensions", currentConfig.Dimensions),
            new("previousRateLimitPerMinute", currentConfig.RateLimitPerMinute),
            new("previousApiSecretKeyName", currentConfig.ApiSecretKeyName),
            new("previousReindexRequired", currentConfig.ReindexRequired.ToString(CultureInfo.InvariantCulture)),
            new("previousBaseUrl", currentConfig.BaseUrl ?? string.Empty),
            new("previousAuthMode", currentConfig.AuthMode),
            new("previousOidcTokenEndpoint", currentConfig.OidcTokenEndpoint ?? string.Empty),
            new("previousOidcClientId", currentConfig.OidcClientId ?? string.Empty),
            new("previousOidcScope", currentConfig.OidcScope ?? string.Empty),
            new("ownerId", ownerId),
            new("migrationVersion", version),
            new("status", status),
            new("createdAt", now),
            new("updatedAt", now),
            new("lastHeartbeatAt", now),
            new("activeRawTarget", IndexSchemaDefinitions.GetSemanticActiveAliasName(tenantId)),
            new("activeNaturalLanguageTarget", IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenantId)),
            new("stagingRawTarget", IndexSchemaDefinitions.GetSemanticStagingIndexName(tenantId, version)),
            new("stagingNaturalLanguageTarget", IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(tenantId, version)),
            new("previousRawTarget", IndexSchemaDefinitions.GetSemanticIndexName(tenantId)),
            new("previousNaturalLanguageTarget", IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenantId)),
        ];
    }

    private static HashEntry[] BuildResumeMarkerEntries(EmbeddingMigrationLease lease, TimeSpan lockTtl, string status)
    {
        string now = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        return
        [
            new("ownerId", lease.OwnerId),
            new("migrationVersion", lease.Version),
            new("status", status),
            new("updatedAt", now),
            new("lastHeartbeatAt", now),
            new("expiresAt", DateTimeOffset.UtcNow.Add(lockTtl).ToString("O", CultureInfo.InvariantCulture)),
        ];
    }

    private static async Task<Dictionary<string, string>> ReadHashAsync(IDatabase db, RedisKey key, CancellationToken ct)
    {
        HashEntry[] entries = await db.HashGetAllAsync(key, CommandFlags.DemandMaster).WaitAsync(ct).ConfigureAwait(false);
        return entries.ToDictionary(e => e.Name.ToString(), e => e.Value.ToString(), StringComparer.OrdinalIgnoreCase);
    }

    private static string RequireMarkerField(IReadOnlyDictionary<string, string> marker, string fieldName, string tenantId)
    {
        if (!marker.TryGetValue(fieldName, out string? value) || string.IsNullOrWhiteSpace(value))
        {
            throw new EmbeddingMigrationMarkerCorruptException(tenantId, $"missing {fieldName} field");
        }

        return value;
    }

    private static void EnsureTargetMatches(string tenantId, IReadOnlyDictionary<string, string> marker, TenantEmbeddingConfig targetConfig)
    {
        string provider = RequireMarkerField(marker, "targetProvider", tenantId);
        string model = RequireMarkerField(marker, "targetModel", tenantId);
        string dimensionsText = RequireMarkerField(marker, "targetDimensions", tenantId);
        if (!int.TryParse(dimensionsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int dimensions)
            || dimensions <= 0
            || !string.Equals(provider, targetConfig.Provider, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(model, targetConfig.Model, StringComparison.OrdinalIgnoreCase)
            || dimensions != targetConfig.Dimensions)
        {
            throw new InvalidOperationException("Requested target does not match the retained embedding migration marker.");
        }
    }

    private static TenantEmbeddingConfig ReadPreviousConfig(string tenantId, IReadOnlyDictionary<string, string> marker)
    {
        string provider = RequireMarkerField(marker, "previousProvider", tenantId);
        string model = RequireMarkerField(marker, "previousModel", tenantId);
        string dimensionsText = RequireMarkerField(marker, "previousDimensions", tenantId);
        string rateLimitText = RequireMarkerField(marker, "previousRateLimitPerMinute", tenantId);
        string secretName = RequireMarkerField(marker, "previousApiSecretKeyName", tenantId);
        if (!int.TryParse(dimensionsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int dimensions))
        {
            throw new EmbeddingMigrationMarkerCorruptException(tenantId, "previousDimensions field is unparseable");
        }

        if (!int.TryParse(rateLimitText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rateLimit))
        {
            throw new EmbeddingMigrationMarkerCorruptException(tenantId, "previousRateLimitPerMinute field is unparseable");
        }

        bool reindexRequired = marker.TryGetValue("previousReindexRequired", out string? reindexText)
            && bool.TryParse(reindexText, out bool parsedReindex)
            && parsedReindex;
        string? baseUrl = OptionalMarkerField(marker, "previousBaseUrl");
        string authMode = OptionalMarkerField(marker, "previousAuthMode") ?? "api-key";
        return new TenantEmbeddingConfig(
            provider,
            model,
            dimensions,
            rateLimit,
            secretName,
            reindexRequired,
            baseUrl,
            authMode,
            OptionalMarkerField(marker, "previousOidcTokenEndpoint"),
            OptionalMarkerField(marker, "previousOidcClientId"),
            OptionalMarkerField(marker, "previousOidcScope"));
    }

    private static string? OptionalMarkerField(IReadOnlyDictionary<string, string> marker, string fieldName)
        => marker.TryGetValue(fieldName, out string? value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    private async Task<string> GetActiveMigrationVersionAsync(IDatabase db, string tenantId, CancellationToken ct)
    {
        Dictionary<string, string> marker = await ReadHashAsync(db, EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenantId), ct).ConfigureAwait(false);
        return RequireMarkerField(marker, "migrationVersion", tenantId);
    }

    private async Task<RedisKey> GetSemanticReadKeyAsync(IDatabase db, string tenantId, string memoryUnitId, CancellationToken ct)
    {
        EmbeddingMigrationMarker? marker = await EmbeddingMigrationMarkerReader.ReadActiveMarkerAsync(db, tenantId, ct).ConfigureAwait(false);
        if (marker is null)
        {
            return IndexSchemaDefinitions.BuildSemanticKey(tenantId, memoryUnitId);
        }

        string version = await GetActiveMigrationVersionAsync(db, tenantId, ct).ConfigureAwait(false);
        RedisKey staging = IndexSchemaDefinitions.BuildSemanticStagingKey(tenantId, version, memoryUnitId);
        return await db.KeyExistsAsync(staging).WaitAsync(ct).ConfigureAwait(false)
            ? staging
            : IndexSchemaDefinitions.BuildSemanticKey(tenantId, memoryUnitId);
    }

    private async Task<RedisKey> GetNaturalLanguageSemanticReadKeyAsync(IDatabase db, string tenantId, string memoryUnitId, CancellationToken ct)
    {
        EmbeddingMigrationMarker? marker = await EmbeddingMigrationMarkerReader.ReadActiveMarkerAsync(db, tenantId, ct).ConfigureAwait(false);
        if (marker is null)
        {
            return IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenantId, memoryUnitId);
        }

        string version = await GetActiveMigrationVersionAsync(db, tenantId, ct).ConfigureAwait(false);
        RedisKey staging = IndexSchemaDefinitions.BuildNaturalLanguageSemanticStagingKey(tenantId, version, memoryUnitId);
        return await db.KeyExistsAsync(staging).WaitAsync(ct).ConfigureAwait(false)
            ? staging
            : IndexSchemaDefinitions.BuildNaturalLanguageSemanticKey(tenantId, memoryUnitId);
    }

    private static void VerifyStagingIndexes(IDatabase db, string tenantId, TenantEmbeddingConfig targetConfig, string version)
    {
        RedisResult rawInfo = db.Execute("FT.INFO", IndexSchemaDefinitions.GetSemanticStagingIndexName(tenantId, version));
        RedisResult nlInfo = db.Execute("FT.INFO", IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(tenantId, version));
        IReadOnlyList<string> rawProblems = IndexSchemaDefinitions.DescribeVectorSchemaProblems(
            rawInfo,
            IndexSchemaDefinitions.GetSemanticStagingKeyPrefix(tenantId, version),
            IndexSchemaDefinitions.GetSemanticFieldIdentifiers(),
            targetConfig.Dimensions);
        IReadOnlyList<string> nlProblems = IndexSchemaDefinitions.DescribeVectorSchemaProblems(
            nlInfo,
            IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingKeyPrefix(tenantId, version),
            IndexSchemaDefinitions.GetNaturalLanguageSemanticFieldIdentifiers(),
            targetConfig.Dimensions);
        if (rawProblems.Count > 0 || nlProblems.Count > 0)
        {
            throw new InvalidOperationException(
                $"Staging semantic indexes failed verification: raw=[{string.Join("; ", rawProblems)}], nl=[{string.Join("; ", nlProblems)}].");
        }
    }

    private IEmbeddingMigrationConfigurationActor CreateMigrationConfigurationActor(string tenantId)
        => actorProxyFactory.CreateActorProxy<IEmbeddingMigrationConfigurationActor>(
            new ActorId(tenantId),
            nameof(TenantConfigurationActor));

    private ITenantConfigurationActor CreateTenantConfigActor(string tenantId)
        => actorProxyFactory.CreateActorProxy<ITenantConfigurationActor>(
            new ActorId(tenantId),
            nameof(TenantConfigurationActor));

    private async IAsyncEnumerable<RedisKey> ScanKeysAsync(
        string prefix,
        [EnumeratorCancellation] CancellationToken ct,
        int pageSize = ScanPageSize)
    {
        IServer server = GetAnyServer();
        await foreach (RedisKey key in server.KeysAsync(pattern: prefix + "*", pageSize: pageSize).WithCancellation(ct))
        {
            yield return key;
        }
    }

    private IServer GetAnyServer()
    {
        foreach (EndPoint endpoint in redis.GetEndPoints())
        {
            IServer server = redis.GetServer(endpoint);
            if (server.IsConnected)
            {
                return server;
            }
        }

        throw new InvalidOperationException("No connected Redis server is available for embedding vector migration.");
    }

    private static async Task<SemanticMigrationState?> ReadSemanticStateAsync(IDatabase db, RedisKey key, CancellationToken ct)
    {
        RedisValue[] values = await db.HashGetAsync(key, ["embeddingProvider", "embeddingModel", "embeddingDimensions"])
            .WaitAsync(ct)
            .ConfigureAwait(false);
        return new SemanticMigrationState(NullableString(values[0]), NullableString(values[1]), TryParseInt(values[2]));
    }

    private async Task<RedisKey> GetSemanticChunkOrReadKeyAsync(IDatabase db, string tenantId, string memoryUnitId, CancellationToken ct)
    {
        IServer server = GetAnyServer();
        await foreach (RedisKey key in server.KeysAsync(pattern: IndexSchemaDefinitions.BuildSemanticChunkKeyPattern(tenantId, memoryUnitId), pageSize: 100).WithCancellation(ct))
        {
            if (IndexSchemaDefinitions.TryParseSemanticChunkKey(tenantId, key, out string parsedId, out _)
                && string.Equals(parsedId, memoryUnitId, StringComparison.Ordinal))
            {
                return key;
            }
        }

        return await GetSemanticReadKeyAsync(db, tenantId, memoryUnitId, ct).ConfigureAwait(false);
    }

    private static bool IsTargetState(SemanticMigrationState? state, TenantEmbeddingConfig targetConfig)
        => state is not null
            && !string.IsNullOrEmpty(state.Provider)
            && !string.IsNullOrEmpty(state.Model)
            && state.Dimensions is not null
            && string.Equals(state.Provider, targetConfig.Provider, StringComparison.OrdinalIgnoreCase)
            && string.Equals(state.Model, targetConfig.Model, StringComparison.OrdinalIgnoreCase)
            && state.Dimensions == targetConfig.Dimensions;

    private static int? TryGetIndexDimensions(IDatabase db, string indexName)
    {
        try
        {
            RedisResult info = db.Execute("FT.INFO", indexName);
            return IndexSchemaDefinitions.TryGetVectorDimensions(info, "embedding", out int dimensions) ? dimensions : null;
        }
        catch (RedisServerException ex) when (ex.Message.Contains("Unknown index", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
    }

    private static bool IndexExists(IDatabase db, string indexName)
    {
        try
        {
            _ = db.Execute("FT.INFO", indexName);
            return true;
        }
        catch (RedisServerException ex) when (ex.Message.Contains("Unknown index", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
    }

    private static int? TryParseInt(RedisValue value)
    {
        if (value.IsNull || value.IsNullOrEmpty)
        {
            return null;
        }

        return int.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : null;
    }

    private static string? NullableString(RedisValue value)
        => value.IsNull ? null : value.ToString();

    private static string GetMarkerKey(string tenantId, TenantEmbeddingConfig targetConfig)
    {
        string sanitizedProvider = SanitizeMarkerSegment(targetConfig.Provider).ToLowerInvariant();
        string sanitizedModel = SanitizeMarkerSegment(targetConfig.Model).ToLowerInvariant();
        return $"{tenantId}:embedding-migration:{sanitizedProvider}:{sanitizedModel}";
    }

    /// <summary>Gets the tenant migration lock key shared by migration and index maintenance.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <returns>The Redis lock key.</returns>
    internal static string GetLockKey(string tenantId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        return $"{tenantId}:embedding-migration:lock";
    }

    private static string SanitizeMarkerSegment(string value)
        => string.IsNullOrEmpty(value) ? "_" : MarkerSanitizationRegex().Replace(value, "_");

    [GeneratedRegex("[^A-Za-z0-9._-]")]
    private static partial Regex MarkerSanitizationRegex();

    private static readonly JsonSerializerOptions MigrationJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never,
    };
}
