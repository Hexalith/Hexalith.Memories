// <copyright file="RedisEmbeddingMigrationStore.Recovery.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Migration;

using System.Globalization;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Ingestion;

using StackExchange.Redis;

public sealed partial class RedisEmbeddingMigrationStore
{
    private static readonly TimeSpan RecoveryOperationLease = TimeSpan.FromMinutes(15);

    /// <inheritdoc/>
    public Task RollbackMigrationAsync(string tenantId, TenantEmbeddingConfig targetConfig, EmbeddingMigrationLease lease, CancellationToken ct)
        => RecoverMigrationAsync(tenantId, targetConfig, lease, abort: false, ct);

    /// <inheritdoc/>
    public Task AbortMigrationAsync(string tenantId, TenantEmbeddingConfig targetConfig, EmbeddingMigrationLease lease, CancellationToken ct)
        => RecoverMigrationAsync(tenantId, targetConfig, lease, abort: true, ct);

    /// <summary>Checks and renews the lease and both marker snapshots before the tenant actor changes configuration.</summary>
    internal static async Task<TenantEmbeddingConfig> AuthorizeActorConfigurationChangeAsync(
        IDatabase db,
        string tenantId,
        EmbeddingMigrationConfigurationChange change,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(change);
        OwnedEmbeddingMigrationMarker marker = await ReadOwnedMarkerAsync(db, tenantId, change.Target, change.Lease, ct).ConfigureAwait(false);
        string status = RequireMarkerField(marker.Target, "status", tenantId);
        TenantEmbeddingConfig config;
        if (change.RecoveryAttempt is null && status == MigrationMarkerStatus.Cutover)
        {
            config = change.Target;
        }
        else if (status == MigrationMarkerStatus.Recovering
            && change.RecoveryAttempt is not null
            && marker.Target.GetValueOrDefault("recoveryAttempt") == change.RecoveryAttempt
            && marker.Active.GetValueOrDefault("recoveryAttempt") == change.RecoveryAttempt
            && marker.Target.GetValueOrDefault("recoveryRestore") == "1"
            && marker.Active.GetValueOrDefault("recoveryRestore") == "1")
        {
            config = ReadPreviousConfig(tenantId, marker.Target);
        }
        else
        {
            throw new InvalidOperationException("The retained embedding migration phase does not authorize the configuration change.");
        }

        ITransaction transaction = CreateRecoveryTransaction(db, marker, change.Lease);
        Task<bool> renewal = transaction.KeyExpireAsync(marker.LockKey, RecoveryOperationLease, ExpireWhen.Always);
        await ExecuteRecoveryTransactionAsync(transaction, ct).ConfigureAwait(false);
        if (!await renewal.ConfigureAwait(false))
        {
            throw new InvalidOperationException("Redis did not renew the embedding migration lease for the configuration change.");
        }

        return config;
    }

    private async Task RecoverMigrationAsync(
        string tenantId,
        TenantEmbeddingConfig targetConfig,
        EmbeddingMigrationLease lease,
        bool abort,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(targetConfig);
        ArgumentNullException.ThrowIfNull(lease);
        IDatabase db = redis.GetDatabase();
        EmbeddingMigrationMode mode = abort ? EmbeddingMigrationMode.Abort : EmbeddingMigrationMode.Rollback;
        if (await HasVerifiedRecoveryAsync(db, tenantId, targetConfig, lease, mode, ct).ConfigureAwait(false))
        {
            return;
        }

        OwnedEmbeddingMigrationMarker marker = await ReadOwnedMarkerAsync(db, tenantId, targetConfig, lease, ct).ConfigureAwait(false);
        if (marker.Target.GetValueOrDefault("cleanupVerified") == "1" || marker.Active.GetValueOrDefault("cleanupVerified") == "1")
        {
            throw new InvalidOperationException("The selected generation already completed embedding migration recovery.");
        }

        if (marker.Target["status"] == MigrationMarkerStatus.Recovering
            && (!RecoveryModeMatches(marker.Target, mode) || !RecoveryModeMatches(marker.Active, mode)))
        {
            throw new InvalidOperationException("Retry the original embedding migration recovery command.");
        }

        bool restore = CutoverBegan(marker.Target) || marker.Target.GetValueOrDefault("recoveryRestore") == "1"
            || await IsStagingActiveAsync(db, tenantId, lease.Version, ct).ConfigureAwait(false);
        if (restore)
        {
            // Validate both previous destinations and configuration before modifying aliases or marker phase.
            TenantEmbeddingConfig previous = ReadPreviousConfig(tenantId, marker.Target);
            EmbeddingProviderDefaults.Validate(previous);
            await VerifyLegacyPreviousTargetsAsync(db, tenantId, lease.Version, marker.Target, ct).ConfigureAwait(false);
            string previousRaw = RequireMarkerField(marker.Target, "previousRawTarget", tenantId);
            string previousNaturalLanguage = RequireMarkerField(marker.Target, "previousNaturalLanguageTarget", tenantId);
            await VerifyPreviousIndexesAsync(db, tenantId, lease.Version, previousRaw, previousNaturalLanguage, previous.Dimensions, ct).ConfigureAwait(false);
            await VerifyRecoveryAliasTargetsAsync(db, tenantId, lease.Version, previousRaw, previousNaturalLanguage, ct).ConfigureAwait(false);
        }

        string attempt = Guid.NewGuid().ToString("N");
        HashEntry[] pending =
        [
            new("status", MigrationMarkerStatus.Recovering),
            new("recoveryAttempt", attempt),
            new("recoveryMode", RecoveryModeValue(mode)),
            new("recoveryRestore", restore ? "1" : "0"),
        ];
        ITransaction enter = CreateRecoveryTransaction(db, marker, lease);
        Task<bool> renew = enter.KeyExpireAsync(marker.LockKey, RecoveryOperationLease, ExpireWhen.Always);
        await CommitMarkerAndLeaseAsync(enter, marker.TargetKey, marker.ActiveKey, pending, renew, ct).ConfigureAwait(false);
        marker = await ReadOwnedMarkerAsync(db, tenantId, targetConfig, lease, ct).ConfigureAwait(false);
        if (marker.Target.GetValueOrDefault("recoveryAttempt") != attempt || marker.Active.GetValueOrDefault("recoveryAttempt") != attempt)
        {
            throw new InvalidOperationException("The embedding migration recovery attempt was replaced.");
        }

        if (restore)
        {
            await RestorePreviousAliasesAsync(db, tenantId, marker, lease, ct).ConfigureAwait(false);
            await CreateMigrationConfigurationActor(tenantId)
                .ApplyEmbeddingMigrationConfigAsync(new(targetConfig, lease, attempt)).WaitAsync(ct).ConfigureAwait(false);
            await VerifyPreviousAliasesAsync(db, tenantId, marker.Target, ct).ConfigureAwait(false);
        }

        if (abort)
        {
            await DropOwnedStagingAsync(db, tenantId, marker, lease, ct).ConfigureAwait(false);
        }

        string status = abort ? MigrationMarkerStatus.Aborted : MigrationMarkerStatus.RolledBack;
        string completedAt = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        await CommitOwnedMarkerUpdateAsync(
            CreateRecoveryTransaction(db, marker, lease),
            marker.TargetKey,
            marker.ActiveKey,
            targetConfig,
            [new("status", status), new(abort ? "abortedAt" : "rolledBackAt", completedAt), new("cleanupVerified", "1")],
            ct,
            lockToRelease: marker.LockKey).ConfigureAwait(false);
    }

    private static async Task<bool> HasVerifiedRecoveryAsync(
        IDatabase db,
        string tenantId,
        TenantEmbeddingConfig targetConfig,
        EmbeddingMigrationLease lease,
        EmbeddingMigrationMode mode,
        CancellationToken ct)
    {
        Dictionary<string, string> target = await ReadHashAsync(db, GetMarkerKey(tenantId, targetConfig), ct).ConfigureAwait(false);
        if (target.GetValueOrDefault("cleanupVerified") != "1" || target.GetValueOrDefault("migrationVersion") != lease.Version)
        {
            return false;
        }

        Dictionary<string, string> active = await ReadHashAsync(db, EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenantId), ct).ConfigureAwait(false);
        if (active.GetValueOrDefault("migrationVersion") != lease.Version || !IsVerifiedRecovery(target, active, mode))
        {
            return false;
        }

        EnsureTargetMatches(tenantId, target, targetConfig);
        EnsureTargetMatches(tenantId, active, targetConfig);
        return MarkerTenantMatches(tenantId, target) && MarkerTenantMatches(tenantId, active);
    }

    private static void ValidateRecoveryResume(
        string tenantId,
        TenantEmbeddingConfig targetConfig,
        EmbeddingMigrationLease lease,
        IReadOnlyDictionary<string, string> target,
        IReadOnlyDictionary<string, string> active,
        EmbeddingMigrationMode mode)
    {
        if (!MarkerTenantMatches(tenantId, target))
        {
            throw new InvalidOperationException("The selected embedding migration marker belongs to another tenant.");
        }

        bool recovering = target.GetValueOrDefault("status") == MigrationMarkerStatus.Recovering;
        if (recovering && !RecoveryModeMatches(target, mode))
        {
            throw new InvalidOperationException("Retry the original embedding migration recovery command.");
        }

        if (active.Count == 0)
        {
            if (target.GetValueOrDefault("cleanupVerified") == "1")
            {
                throw new InvalidOperationException("The closed embedding migration cannot be verified without its active marker.");
            }

            return;
        }

        EnsureTargetMatches(tenantId, active, targetConfig);
        if (active.GetValueOrDefault("migrationVersion") != lease.Version || !MarkerTenantMatches(tenantId, active))
        {
            throw new InvalidOperationException("The selected generation is not the tenant's latest embedding migration.");
        }

        if ((target.GetValueOrDefault("cleanupVerified") == "1" || active.GetValueOrDefault("cleanupVerified") == "1")
            && !IsVerifiedRecovery(target, active, mode))
        {
            throw new InvalidOperationException("The selected generation already completed embedding migration recovery.");
        }

        if (recovering != (active.GetValueOrDefault("status") == MigrationMarkerStatus.Recovering)
            || (recovering && !RecoveryModeMatches(active, mode)))
        {
            throw new InvalidOperationException("The retained embedding migration phases do not authorize this recovery command.");
        }
    }

    private static string RecoveryModeValue(EmbeddingMigrationMode mode)
        => mode == EmbeddingMigrationMode.Abort ? "abort" : "rollback";

    private static bool RecoveryModeMatches(IReadOnlyDictionary<string, string> marker, EmbeddingMigrationMode mode)
        => marker.GetValueOrDefault("recoveryMode") == RecoveryModeValue(mode);

    private static bool IsVerifiedRecovery(
        IReadOnlyDictionary<string, string> target,
        IReadOnlyDictionary<string, string> active,
        EmbeddingMigrationMode mode)
    {
        string? status = target.GetValueOrDefault("status");
        return status == (mode == EmbeddingMigrationMode.Abort ? MigrationMarkerStatus.Aborted : MigrationMarkerStatus.RolledBack)
            && active.GetValueOrDefault("status") == status
            && target.GetValueOrDefault("cleanupVerified") == "1"
            && active.GetValueOrDefault("cleanupVerified") == "1";
    }

    private static async Task<OwnedEmbeddingMigrationMarker> ReadOwnedMarkerAsync(
        IDatabase db,
        string tenantId,
        TenantEmbeddingConfig targetConfig,
        EmbeddingMigrationLease lease,
        CancellationToken ct)
    {
        string targetKey = GetMarkerKey(tenantId, targetConfig);
        string activeKey = EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenantId);
        Dictionary<string, string> target = await ReadHashAsync(db, targetKey, ct).ConfigureAwait(false);
        Dictionary<string, string> active = await ReadHashAsync(db, activeKey, ct).ConfigureAwait(false);
        EnsureTargetMatches(tenantId, target, targetConfig);
        EnsureTargetMatches(tenantId, active, targetConfig);
        string status = RequireMarkerField(target, "status", tenantId);
        if (target.GetValueOrDefault("ownerId") != lease.OwnerId
            || active.GetValueOrDefault("ownerId") != lease.OwnerId
            || target.GetValueOrDefault("migrationVersion") != lease.Version
            || active.GetValueOrDefault("migrationVersion") != lease.Version
            || active.GetValueOrDefault("status") != status
            || !MarkerTenantMatches(tenantId, target)
            || !MarkerTenantMatches(tenantId, active))
        {
            throw new InvalidOperationException("The retained embedding migration markers do not identify the owned tenant, phase, and generation.");
        }

        return new(targetKey, activeKey, GetLockKey(tenantId), target, active);
    }

    private static bool MarkerTenantMatches(string tenantId, IReadOnlyDictionary<string, string> marker)
        => !marker.TryGetValue("tenantId", out string? actual) || actual == tenantId;

    private static bool CutoverBegan(IReadOnlyDictionary<string, string> marker)
        => string.Equals(marker.GetValueOrDefault("status"), MigrationMarkerStatus.Cutover, StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrWhiteSpace(marker.GetValueOrDefault("cutoverAt"));

    private static ITransaction CreateRecoveryTransaction(IDatabase db, OwnedEmbeddingMigrationMarker marker, EmbeddingMigrationLease lease)
    {
        ITransaction transaction = db.CreateTransaction();
        _ = transaction.AddCondition(Condition.StringEqual(marker.LockKey, lease.OwnerId));
        AddRetainedMarkerConditions(transaction, marker.TargetKey, marker.Target);
        AddRetainedMarkerConditions(transaction, marker.ActiveKey, marker.Active);
        return transaction;
    }

    private static void AddRetainedMarkerConditions(
        ITransaction transaction,
        RedisKey key,
        IReadOnlyDictionary<string, string> marker)
    {
        foreach ((string name, string value) in marker)
        {
            _ = transaction.AddCondition(Condition.HashEqual(key, name, value));
        }

        foreach (string field in new[] { "tenantId", "status", "cutoverAt", "recoveryAttempt", "recoveryMode", "recoveryRestore" })
        {
            if (!marker.ContainsKey(field))
            {
                _ = transaction.AddCondition(Condition.HashNotExists(key, field));
            }
        }
    }

    private static async Task RestorePreviousAliasesAsync(
        IDatabase db,
        string tenantId,
        OwnedEmbeddingMigrationMarker marker,
        EmbeddingMigrationLease lease,
        CancellationToken ct)
    {
        ITransaction transaction = CreateRecoveryTransaction(db, marker, lease);
        Task<RedisResult> raw = transaction.ExecuteAsync("FT.ALIASUPDATE", IndexSchemaDefinitions.GetSemanticActiveAliasName(tenantId), marker.Target["previousRawTarget"]);
        Task<RedisResult> naturalLanguage = transaction.ExecuteAsync("FT.ALIASUPDATE", IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenantId), marker.Target["previousNaturalLanguageTarget"]);
        await ExecuteRecoveryTransactionAsync(transaction, ct).ConfigureAwait(false);
        await Task.WhenAll(raw, naturalLanguage).ConfigureAwait(false);
    }

    private static async Task VerifyLegacyPreviousTargetsAsync(
        IDatabase db,
        string tenantId,
        string version,
        IReadOnlyDictionary<string, string> marker,
        CancellationToken ct)
    {
        if (marker.GetValueOrDefault("previousTargetsCaptured") == "1")
        {
            return;
        }

        // Older markers populated the canonical names at start even when an earlier staging
        // index was active. Refuse an ambiguous history instead of guessing its previous pair.
        RedisResult[]? indexes = (RedisResult[]?)await db.ExecuteAsync("FT._LIST").WaitAsync(ct).ConfigureAwait(false);
        if (indexes is null)
        {
            throw new InvalidOperationException("Redis did not return the retained indexes for legacy recovery verification.");
        }

        string rawPrefix = IndexSchemaDefinitions.GetSemanticStagingIndexName(tenantId, "_")[..^1];
        string naturalLanguagePrefix = IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(tenantId, "_")[..^1];
        if (indexes.Select(index => (string?)index).Any(name => name is not null
            && ((name.StartsWith(rawPrefix, StringComparison.Ordinal) && name != rawPrefix + version)
                || (name.StartsWith(naturalLanguagePrefix, StringComparison.Ordinal) && name != naturalLanguagePrefix + version))))
        {
            throw new InvalidOperationException("The legacy migration marker cannot identify the previous active generation unambiguously.");
        }
    }

    private static async Task VerifyPreviousIndexesAsync(
        IDatabase db,
        string tenantId,
        string version,
        string raw,
        string naturalLanguage,
        int previousDimensions,
        CancellationToken ct)
    {
        if (!IsPreviousIndex(raw, IndexSchemaDefinitions.GetSemanticIndexName(tenantId),
                IndexSchemaDefinitions.GetSemanticStagingIndexName(tenantId, "_")[..^1], version)
            || !IsPreviousIndex(naturalLanguage, IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenantId),
                IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(tenantId, "_")[..^1], version)
            || !await VerifyPhysicalIndexAsync(db, raw, previousDimensions, ct).ConfigureAwait(false)
            || !await VerifyPhysicalIndexAsync(db, naturalLanguage, previousDimensions, ct).ConfigureAwait(false))
        {
            throw new InvalidOperationException("The retained previous embedding index targets are unavailable for this tenant.");
        }
    }

    private static async Task<bool> VerifyPhysicalIndexAsync(IDatabase db, string name, int dimensions, CancellationToken ct)
    {
        RedisResult? info = await ReadIndexInfoAsync(db, name, ct).ConfigureAwait(false);
        return info is not null && ReadIndexName(info) == name
            && IndexSchemaDefinitions.TryGetVectorDimensions(info, "embedding", out int actual) && actual == dimensions;
    }

    private static bool IsPreviousIndex(string name, string canonicalName, string stagingPrefix, string currentVersion)
    {
        if (name == canonicalName)
        {
            return true;
        }

        if (!name.StartsWith(stagingPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        string priorVersion = name[stagingPrefix.Length..];
        return priorVersion.Length > 0 && priorVersion != currentVersion
            && priorVersion.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');
    }

    private static async Task VerifyRecoveryAliasTargetsAsync(
        IDatabase db,
        string tenantId,
        string version,
        string previousRaw,
        string previousNaturalLanguage,
        CancellationToken ct)
    {
        string? raw = await ReadIndexNameAsync(db, IndexSchemaDefinitions.GetSemanticActiveAliasName(tenantId), ct).ConfigureAwait(false);
        string? naturalLanguage = await ReadIndexNameAsync(db, IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenantId), ct).ConfigureAwait(false);
        if ((raw is not null && raw != previousRaw && raw != IndexSchemaDefinitions.GetSemanticStagingIndexName(tenantId, version))
            || (naturalLanguage is not null && naturalLanguage != previousNaturalLanguage
                && naturalLanguage != IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(tenantId, version)))
        {
            throw new InvalidOperationException("The active embedding aliases belong to another migration generation.");
        }
    }

    private static async Task VerifyPreviousAliasesAsync(IDatabase db, string tenantId, IReadOnlyDictionary<string, string> marker, CancellationToken ct)
    {
        string? raw = await ReadIndexNameAsync(db, IndexSchemaDefinitions.GetSemanticActiveAliasName(tenantId), ct).ConfigureAwait(false);
        string? naturalLanguage = await ReadIndexNameAsync(db, IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenantId), ct).ConfigureAwait(false);
        if (raw != marker["previousRawTarget"] || naturalLanguage != marker["previousNaturalLanguageTarget"])
        {
            throw new InvalidOperationException("The active embedding aliases do not point to the retained previous indexes.");
        }
    }

    private static async Task<bool> IsStagingActiveAsync(IDatabase db, string tenantId, string version, CancellationToken ct)
        => await ReadIndexNameAsync(db, IndexSchemaDefinitions.GetSemanticActiveAliasName(tenantId), ct).ConfigureAwait(false)
                == IndexSchemaDefinitions.GetSemanticStagingIndexName(tenantId, version)
            || await ReadIndexNameAsync(db, IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenantId), ct).ConfigureAwait(false)
                == IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(tenantId, version);

    private static async Task<string?> ReadIndexNameAsync(IDatabase db, string name, CancellationToken ct)
        => ReadIndexName(await ReadIndexInfoAsync(db, name, ct).ConfigureAwait(false));

    private static async Task<RedisResult?> ReadIndexInfoAsync(IDatabase db, string name, CancellationToken ct)
    {
        try
        {
            return await db.ExecuteAsync("FT.INFO", name).WaitAsync(ct).ConfigureAwait(false);
        }
        catch (RedisServerException exception) when (exception.Message.Contains("Unknown index", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
    }

    private static string? ReadIndexName(RedisResult? info)
    {
        RedisResult[]? fields = info is null ? null : (RedisResult[]?)info;
        for (int i = 0; fields is not null && i + 1 < fields.Length; i += 2)
        {
            if ((string?)fields[i] == "index_name")
            {
                return (string?)fields[i + 1];
            }
        }

        return null;
    }

    private async Task DropOwnedStagingAsync(
        IDatabase db,
        string tenantId,
        OwnedEmbeddingMigrationMarker marker,
        EmbeddingMigrationLease lease,
        CancellationToken ct)
    {
        ITransaction transaction = CreateRecoveryTransaction(db, marker, lease);
        Task<RedisResult> raw = transaction.ExecuteAsync("FT.DROPINDEX", IndexSchemaDefinitions.GetSemanticStagingIndexName(tenantId, lease.Version));
        Task<RedisResult> naturalLanguage = transaction.ExecuteAsync("FT.DROPINDEX", IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingIndexName(tenantId, lease.Version));
        await ExecuteRecoveryTransactionAsync(transaction, ct).ConfigureAwait(false);
        await Task.WhenAll(ObserveIndexDropAsync(raw), ObserveIndexDropAsync(naturalLanguage)).ConfigureAwait(false);

        await DeleteOwnedStagingKeysAsync(db, IndexSchemaDefinitions.GetSemanticStagingKeyPrefix(tenantId, lease.Version), marker, lease, ct).ConfigureAwait(false);
        await DeleteOwnedStagingKeysAsync(db, IndexSchemaDefinitions.GetNaturalLanguageSemanticStagingKeyPrefix(tenantId, lease.Version), marker, lease, ct).ConfigureAwait(false);
    }

    private async Task DeleteOwnedStagingKeysAsync(
        IDatabase db,
        string prefix,
        OwnedEmbeddingMigrationMarker marker,
        EmbeddingMigrationLease lease,
        CancellationToken ct)
    {
        List<RedisKey> keys = [];
        await foreach (RedisKey key in ScanKeysAsync(prefix, ct).ConfigureAwait(false))
        {
            if (!key.ToString().StartsWith(prefix, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Redis returned a key outside the embedding migration staging prefix.");
            }

            keys.Add(key);
        }

        foreach (RedisKey[] batch in keys.Chunk(ScanPageSize))
        {
            ITransaction transaction = CreateRecoveryTransaction(db, marker, lease);
            Task<long> delete = transaction.KeyDeleteAsync(batch);
            await ExecuteRecoveryTransactionAsync(transaction, ct).ConfigureAwait(false);
            _ = await delete.ConfigureAwait(false);
        }
    }

    private static async Task ObserveIndexDropAsync(Task<RedisResult> command)
    {
        try
        {
            _ = await command.ConfigureAwait(false);
        }
        catch (RedisServerException exception) when (exception.Message.Contains("Unknown index", StringComparison.OrdinalIgnoreCase))
        {
            // Redis has already removed this staging index on a previous cleanup attempt.
        }
    }

    private static async Task ExecuteRecoveryTransactionAsync(ITransaction transaction, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!await transaction.ExecuteAsync().WaitAsync(ct).ConfigureAwait(false))
        {
            throw new InvalidOperationException("The run no longer owns the embedding migration lock or the retained marker changed.");
        }
    }
}
