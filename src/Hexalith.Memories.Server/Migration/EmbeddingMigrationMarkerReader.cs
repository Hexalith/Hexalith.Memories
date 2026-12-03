// <copyright file="EmbeddingMigrationMarkerReader.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Migration;

using System.Globalization;
using System.Text;

using Hexalith.Memories.Contracts.V1;

using StackExchange.Redis;

/// <summary>Reads and enforces the durable tenant-scoped embedding migration marker.</summary>
public static class EmbeddingMigrationMarkerReader
{
    private const string ActiveMarkerSuffix = ":embedding-migration:active";

    // This observes only canonical fields written by the migration store. Check sizes before
    // fetching values, then compare the opaque owners byte-for-byte. The reader validates the
    // bounded values before returning only a disposition to the telemetry caller.
    private static readonly RedisValue[] ObservationFields =
        ["tenantId", "status", "cleanupVerified", "targetProvider", "targetModel", "targetDimensions", "migrationVersion", "ownerId"];
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private const string ObserveMarkerLease = """
        local count = redis.call('HLEN', KEYS[1])
        if count == 0 then return {{}, 0} end
        if count > 64 then return false end
        for _, name in ipairs(ARGV) do
            if redis.call('HSTRLEN', KEYS[1], name) > 4096 then return false end
        end
        local marker = redis.call('HMGET', KEYS[1], unpack(ARGV))
        local owner = table.remove(marker)
        if not owner or not string.find(owner, '%S') then return {marker, 0} end
        local ttl = redis.call('PTTL', KEYS[2])
        if ttl == -2 then return {marker, 2, owner, false} end
        if ttl <= 0 or redis.call('STRLEN', KEYS[2]) > 4096 then return {marker, 0} end
        local lease = redis.call('GET', KEYS[2])
        if not lease or not string.find(lease, '%S') then return {marker, 0} end
        return {marker, owner == lease and 1 or 2, owner, lease}
        """;

    /// <summary>Reads the active tenant migration marker, when one exists.</summary>
    /// <param name="redis">The Redis connection multiplexer.</param>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The active marker, or <see langword="null"/> when no active marker protects the tenant.</returns>
    public static async Task<EmbeddingMigrationMarker?> ReadActiveMarkerAsync(
        IConnectionMultiplexer redis,
        string tenantId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(redis);
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        IDatabase db = redis.GetDatabase();
        return await ReadActiveMarkerAsync(db, tenantId, ct).ConfigureAwait(false);
    }

    /// <summary>Reads the active tenant migration marker from a Redis database.</summary>
    /// <param name="db">The Redis database.</param>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The active marker, or <see langword="null"/> when no active marker protects the tenant.</returns>
    /// <exception cref="EmbeddingMigrationMarkerCorruptException">Thrown when an active-marker hash exists but is malformed; fails closed rather than silently disabling the guard.</exception>
    public static async Task<EmbeddingMigrationMarker?> ReadActiveMarkerAsync(
        IDatabase db,
        string tenantId,
        CancellationToken ct)
        => ParseMarker(tenantId, await ReadMarkerValuesAsync(db, tenantId, ct).ConfigureAwait(false));

    /// <summary>Reads the guard and exact row identity for verification at semantic write time.</summary>
    internal static async Task<EmbeddingMigrationWriteAuthority> ReadWriteAuthorityAsync(IDatabase db, string tenantId, CancellationToken ct)
    {
        Dictionary<string, string>? values = await ReadMarkerValuesAsync(db, tenantId, ct).ConfigureAwait(false);
        return new(ParseMarker(tenantId, values), values?.GetValueOrDefault("status"), values?.GetValueOrDefault("migrationVersion"), values is not null);
    }

    /// <summary>Observes the current tenant guard and owner lease atomically on the Redis primary.</summary>
    /// <remarks>Both keys must be on the same primary and slot. Only the disposition is returned to telemetry.</remarks>
    internal static async Task<EmbeddingMigrationLeaseObservation> ObserveLeaseAsync(
        IConnectionMultiplexer redis,
        string tenantId,
        TimeSpan timeout)
    {
        // Separate round trips could mix the marker from before a handoff with the lease from after it.
        RedisResult result = await redis.GetDatabase().ScriptEvaluateAsync(
            ObserveMarkerLease,
            [GetActiveMarkerKey(tenantId), RedisEmbeddingMigrationStore.GetLockKey(tenantId)],
            ObservationFields,
            CommandFlags.DemandMaster).WaitAsync(timeout).ConfigureAwait(false);
        if (result.IsNull)
        {
            return EmbeddingMigrationLeaseObservation.Unverified;
        }

        RedisResult[] observation = (RedisResult[])result!;
        RedisResult[] fields = (RedisResult[])observation[0]!;
        if (fields.Length == 0)
        {
            return EmbeddingMigrationLeaseObservation.NotActive;
        }

        Dictionary<string, string> values = new(fields.Length, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < fields.Length; i++)
        {
            if (!fields[i].IsNull)
            {
                values.Add(ObservationFields[i].ToString(), DecodeObservedField(fields[i]));
            }
        }

        if (values.TryGetValue("tenantId", out string? storedTenant)
            && !string.Equals(storedTenant, tenantId, StringComparison.Ordinal))
        {
            return EmbeddingMigrationLeaseObservation.Unverified;
        }

        EmbeddingMigrationMarker? marker = ParseMarker(tenantId, values);
        if (marker is null)
        {
            return EmbeddingMigrationLeaseObservation.NotActive;
        }

        if (marker.Status is not (MigrationMarkerStatus.Started or MigrationMarkerStatus.Resumed or MigrationMarkerStatus.Cutover
                or MigrationMarkerStatus.Recovering or MigrationMarkerStatus.Aborted or MigrationMarkerStatus.RolledBack)
            || string.IsNullOrWhiteSpace(values.GetValueOrDefault("migrationVersion"))
            || string.IsNullOrWhiteSpace(marker.TargetProvider)
            || string.IsNullOrWhiteSpace(marker.TargetModel)
            || marker.TargetDimensions <= 0)
        {
            return EmbeddingMigrationLeaseObservation.Unverified;
        }

        long leaseDisposition = (long)observation[1];
        if (leaseDisposition == 0
            || string.IsNullOrWhiteSpace(DecodeObservedField(observation[2]))
            || (!observation[3].IsNull && string.IsNullOrWhiteSpace(DecodeObservedField(observation[3]))))
        {
            return EmbeddingMigrationLeaseObservation.Unverified;
        }

        return leaseDisposition switch
        {
            1 => EmbeddingMigrationLeaseObservation.Owned,
            2 => EmbeddingMigrationLeaseObservation.Unowned,
            _ => EmbeddingMigrationLeaseObservation.Unverified,
        };
    }

    private static string DecodeObservedField(RedisResult field)
        => StrictUtf8.GetString((byte[])field!);

    private static async Task<Dictionary<string, string>?> ReadMarkerValuesAsync(IDatabase db, string tenantId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ct.ThrowIfCancellationRequested();

        // F9: DemandMaster avoids replica-lag fail-open between cutover write and replica catch-up.
        HashEntry[]? entries = await db.HashGetAllAsync(GetActiveMarkerKey(tenantId), CommandFlags.DemandMaster).WaitAsync(ct).ConfigureAwait(false);
        return entries is { Length: > 0 }
            ? entries.ToDictionary(e => e.Name.ToString(), e => e.Value.ToString(), StringComparer.OrdinalIgnoreCase)
            : null;
    }

    private static EmbeddingMigrationMarker? ParseMarker(string tenantId, Dictionary<string, string>? values)
    {
        if (values is null)
        {
            return null;
        }

        // F5: fail-closed — a present-but-malformed marker hash must not silently disable the guard.
        if (!values.TryGetValue("status", out string? status))
        {
            throw new EmbeddingMigrationMarkerCorruptException(tenantId, "missing status field");
        }

        if (string.Equals(status, MigrationMarkerStatus.Completed, StringComparison.OrdinalIgnoreCase)
            || (status is MigrationMarkerStatus.Aborted or MigrationMarkerStatus.RolledBack && values.GetValueOrDefault("cleanupVerified") == "1"))
        {
            return null;
        }

        if (!values.TryGetValue("targetProvider", out string? provider)
            || !values.TryGetValue("targetModel", out string? model)
            || !values.TryGetValue("targetDimensions", out string? dimensionsText)
            || !int.TryParse(dimensionsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int dimensions))
        {
            throw new EmbeddingMigrationMarkerCorruptException(tenantId, "missing or unparseable target fields");
        }

        // F14: if the stored tenantId is present and differs from the requested tenant, refuse to construct a marker
        // that would leak a foreign tenant id into exceptions, logs, and telemetry.
        if (values.TryGetValue("tenantId", out string? storedTenant)
            && !string.IsNullOrWhiteSpace(storedTenant)
            && !string.Equals(storedTenant, tenantId, StringComparison.OrdinalIgnoreCase))
        {
            throw new EmbeddingMigrationMarkerCorruptException(
                tenantId,
                $"stored tenantId '{storedTenant}' does not match the requested tenant");
        }

        return new EmbeddingMigrationMarker(tenantId, provider, model, dimensions, status);
    }

    /// <summary>Throws when the attempted write does not match an active tenant migration marker.</summary>
    /// <param name="marker">The active migration marker.</param>
    /// <param name="provider">The attempted provider or provider/model identifier.</param>
    /// <param name="model">The attempted model.</param>
    /// <param name="dimensions">The attempted vector dimensions.</param>
    public static void EnsureWriteMatchesMarker(
        EmbeddingMigrationMarker? marker,
        string provider,
        string model,
        int dimensions)
    {
        if (marker is null)
        {
            return;
        }

        if (marker.Status == MigrationMarkerStatus.Recovering)
        {
            throw new EmbeddingMigrationWriteBlockedException(marker.TenantId);
        }

        // F12: normalise both sides identically so case, colon-composite, or leading-colon variants do not silently
        // pass the guard while producing case-distinct downstream Redis state.
        string normalizedProvider = NormalizeProvider(provider);
        string normalizedTarget = NormalizeProvider(marker.TargetProvider);
        if (string.Equals(normalizedProvider, normalizedTarget, StringComparison.OrdinalIgnoreCase)
            && string.Equals(model, marker.TargetModel, StringComparison.OrdinalIgnoreCase)
            && dimensions == marker.TargetDimensions)
        {
            return;
        }

        throw new EmbeddingMigrationWriteBlockedException(
            marker.TenantId,
            normalizedTarget,
            marker.TargetModel,
            marker.TargetDimensions,
            normalizedProvider,
            model,
            dimensions);
    }

    /// <summary>Gets the tenant-scoped active marker key.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <returns>The Redis key used by runtime ingestion guards.</returns>
    public static string GetActiveMarkerKey(string tenantId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        return tenantId + ActiveMarkerSuffix;
    }

    private static string NormalizeProvider(string provider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);

        // F12: handle leading-colon explicitly — an input like ":foo" cannot be normalised to a non-empty provider head.
        int separator = provider.IndexOf(':', StringComparison.Ordinal);
        if (separator == 0)
        {
            throw new ArgumentException(
                "Provider must not start with a colon separator; expected a non-empty provider segment.",
                nameof(provider));
        }

        string head = separator > 0 ? provider[..separator] : provider;
        return head.Trim();
    }
}
