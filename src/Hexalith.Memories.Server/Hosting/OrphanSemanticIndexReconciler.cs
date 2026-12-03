// <copyright file="OrphanSemanticIndexReconciler.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Hosting;

using Hexalith.Memories.Server.Infrastructure;
using Hexalith.Memories.Server.Migration;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>Reconciles orphan natural-language semantic indexes at startup and periodically thereafter.</summary>
public sealed partial class OrphanSemanticIndexReconciler : BackgroundService
{
    /// <summary>The minimum time between completed sweep attempts.</summary>
    internal static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(15);

    // Redis runs the recheck and drop without interleaving provisioning or migration commands.
    // FT._LIST is only a discovery hint. Index definitions must not authorize deletion of data keys.
    private const string DropOrphanScript = """
        local function info(name)
            local result = redis.pcall('FT.INFO', name)
            if result.err then
                if string.lower(result.err) == 'unknown index name' then return nil end
                error(result.err)
            end
            return result
        end

        local function text(value)
            if type(value) == 'string' then return value end
            if type(value) == 'table' and type(value.ok) == 'string' then return value.ok end
            return nil
        end

        local function field(values, key)
            if type(values) ~= 'table' then return nil end
            for i = 1, #values - 1, 2 do
                if text(values[i]) == key then return values[i + 1] end
            end
            return nil
        end

        if redis.call('EXISTS', KEYS[1], KEYS[2]) ~= 0 then return 0 end
        if info(ARGV[2]) or info(ARGV[3]) or info(ARGV[4]) then return 0 end

        local candidate = info(ARGV[1])
        if text(field(candidate, 'index_name')) ~= ARGV[1] then return 0 end
        local definition = field(candidate, 'index_definition')
        local prefixes = field(definition, 'prefixes')
        if text(field(definition, 'key_type')) ~= 'HASH' or type(prefixes) ~= 'table'
            or #prefixes ~= 1 or text(prefixes[1]) ~= ARGV[5] then return 0 end

        redis.call('FT.DROPINDEX', ARGV[1])
        return 1
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<OrphanSemanticIndexReconciler> _logger;
    private readonly TimeProvider _clock;

    /// <summary>Initializes a reconciler using the default clock.</summary>
    /// <param name="redis">The Redis connection for vector indexes.</param>
    /// <param name="logger">The reconciler logger.</param>
    public OrphanSemanticIndexReconciler(
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ILogger<OrphanSemanticIndexReconciler> logger)
        : this(redis, logger, TimeProvider.System)
    {
    }

    /// <summary>Initializes a reconciler with an injectable clock.</summary>
    /// <param name="redis">The Redis connection for vector indexes.</param>
    /// <param name="logger">The reconciler logger.</param>
    /// <param name="clock">The sweep cadence clock.</param>
    public OrphanSemanticIndexReconciler(
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ILogger<OrphanSemanticIndexReconciler> logger,
        TimeProvider clock)
    {
        _redis = redis;
        _logger = logger;
        _clock = clock;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ReconcileAsync(stoppingToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is RedisException or IOException or TimeoutException)
                {
                    // Best effort: transient infrastructure failures do not disable later sweeps.
                    LogReconcilerFailed(_logger, ex);
                }

                await Task.Delay(SweepInterval, _clock, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Service shutdown — reconciler exits cleanly.
        }
    }

    /// <summary>Finds candidate index names and rechecks their ownership and raw sibling before removal.</summary>
    /// <param name="cancellationToken">The sweep cancellation token.</param>
    /// <returns>A task representing the sweep.</returns>
    internal async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDatabase db = _redis.GetDatabase();
        RedisResult listResult = await db.ExecuteAsync("FT._LIST").WaitAsync(cancellationToken).ConfigureAwait(false);
        string[] indexNames = ReadIndexNames(listResult);
        int candidateCount = 0;
        int droppedCount = 0;
        foreach (string nlIndex in indexNames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (GetCanonicalTenant(nlIndex) is not string tenantId)
            {
                continue;
            }

            candidateCount++;
            try
            {
                RedisResult result = await db.ScriptEvaluateAsync(
                    DropOrphanScript,
                    [EmbeddingMigrationMarkerReader.GetActiveMarkerKey(tenantId), RedisEmbeddingMigrationStore.GetLockKey(tenantId)],
                    [
                        nlIndex,
                        IndexSchemaDefinitions.GetSemanticIndexName(tenantId),
                        IndexSchemaDefinitions.GetSemanticActiveAliasName(tenantId),
                        IndexSchemaDefinitions.GetNaturalLanguageSemanticActiveAliasName(tenantId),
                        IndexSchemaDefinitions.GetNaturalLanguageSemanticKeyPrefix(tenantId),
                    ],
                    CommandFlags.DemandMaster).WaitAsync(cancellationToken).ConfigureAwait(false);
                if ((long)result == 1)
                {
                    droppedCount++;
                    LogOrphanDropped(_logger, nlIndex, tenantId);
                }
            }
            catch (RedisServerException ex)
            {
                // A failed check is not evidence that the index is orphaned. Other tenants can still be checked.
                LogCandidateRefused(_logger, ex, nlIndex);
            }
        }

        LogReconcilerStarted(_logger, candidateCount, droppedCount);
    }

    private static string? GetCanonicalTenant(string name)
    {
        string suffix = IndexSchemaDefinitions.NaturalLanguageSemanticIndexSuffix;
        if (name.Length <= suffix.Length || !name.EndsWith(suffix, StringComparison.Ordinal))
        {
            return null;
        }

        string tenantId = name[..^suffix.Length];
        if (tenantId.AsSpan().IndexOfAny('\r', '\n') >= 0)
        {
            return null;
        }

        try
        {
            return IndexSchemaDefinitions.GetNaturalLanguageSemanticIndexName(tenantId) == name ? tenantId : null;
        }
        catch (ArgumentException)
        {
            // Redis may also host foreign indexes that merely end in the same suffix.
            return null;
        }
    }

    private string[] ReadIndexNames(RedisResult raw)
    {
        try
        {
            RedisResult[]? items = (RedisResult[]?)raw;
            if (items is null || items.Length == 0)
            {
                return [];
            }

            string[] names = new string[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                names[i] = items[i].ToString() ?? string.Empty;
            }

            return names;
        }
        catch (InvalidCastException ex)
        {
            // Review P22: a future Redis Stack `FT._LIST` shape change would make the array cast
            // throw. Returning `[]` silently is indistinguishable from "no indexes" in the healthy
            // path; emit a Warning naming the observed type so operators see the drift.
            LogFtListShapeUnexpected(_logger, ex, raw.Resp2Type.ToString());
            return [];
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "OrphanSemanticIndexReconciler swept {NlIndexCount} NL indexes, dropped {DroppedCount} orphan(s).")]
    private static partial void LogReconcilerStarted(ILogger logger, int nlIndexCount, int droppedCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Dropped unbound orphan NL semantic index {IndexName} for tenant {TenantId}.")]
    private static partial void LogOrphanDropped(ILogger logger, string indexName, string tenantId);

    [LoggerMessage(Level = LogLevel.Error, Message = "OrphanSemanticIndexReconciler sweep failed. Retrying at the next interval.")]
    private static partial void LogReconcilerFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OrphanSemanticIndexReconciler could not safely check or drop {IndexName}.")]
    private static partial void LogCandidateRefused(ILogger logger, Exception exception, string indexName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OrphanSemanticIndexReconciler: FT._LIST returned unexpected shape (observed RedisResult type: {ObservedType}) — treating as empty.")]
    private static partial void LogFtListShapeUnexpected(ILogger logger, Exception exception, string observedType);
}
