// <copyright file="CorpusStatisticsActor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Actors;

using System.Globalization;

using Dapr.Actors.Runtime;

using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Infrastructure;

using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>
/// DAPR Actor that caches per-tenant RediSearch corpus statistics (document count, average document length).
/// Actor ID = tenant ID. Statistics are refreshed from RediSearch FT.INFO on a 5-minute timer.
/// </summary>
internal sealed partial class CorpusStatisticsActor : Actor, ICorpusStatisticsActor
{
    private const string RefreshTimer = "RefreshCorpusStats";
    private readonly CommittedTenantAdmissionReader _tenants;
    private readonly TimeProvider _clock;
    private bool _refreshStopped;
    private const string StateName = "corpusStats";

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<CorpusStatisticsActor> _logger;

    /// <summary>Initializes a new instance of the <see cref="CorpusStatisticsActor"/> class.</summary>
    /// <param name="host">The actor host provided by the DAPR runtime.</param>
    /// <param name="redis">The Redis connection multiplexer (keyed "redis").</param>
    /// <param name="logger">The logger.</param>
    /// <param name="tenants">Reads the committed lifecycle on every tick.</param>
    /// <param name="clock">Clock for the bounded observation.</param>
    public CorpusStatisticsActor(
        ActorHost host,
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ILogger<CorpusStatisticsActor> logger,
        CommittedTenantAdmissionReader tenants,
        TimeProvider clock)
        : base(host)
    {
        _tenants = tenants;
        _clock = clock;
        _redis = redis;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<int> GetDocumentCountAsync()
    {
        CorpusStatistics stats = await GetCachedStatsAsync().ConfigureAwait(false);
        return stats.DocumentCount;
    }

    /// <inheritdoc/>
    public async Task<double> GetAverageDocumentLengthAsync()
    {
        CorpusStatistics stats = await GetCachedStatsAsync().ConfigureAwait(false);
        return stats.AverageDocumentLength;
    }

    /// <inheritdoc/>
    public async Task<CorpusStatistics> GetStatisticsAsync()
    {
        return await GetCachedStatsAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Parses a raw FT.INFO RedisResult into <see cref="CorpusStatistics"/>.
    /// FT.INFO returns a flat key-value array: [key1, val1, key2, val2, ...].
    /// Some values may be nested arrays (e.g., index_definition, attributes) — these are skipped.
    /// </summary>
    /// <param name="raw">The raw RedisResult from FT.INFO.</param>
    /// <param name="refreshedAt">The timestamp to record for the refresh.</param>
    /// <returns>Parsed corpus statistics, or zero-valued statistics if parsing fails.</returns>
    internal static CorpusStatistics ParseFtInfoResult(RedisResult raw, DateTimeOffset refreshedAt)
    {
        if (raw is null || raw.IsNull)
        {
            return new CorpusStatistics(0, 0.0, refreshedAt);
        }

        RedisResult[] items;
        try
        {
            items = (RedisResult[])raw!;
        }
        catch (InvalidCastException)
        {
            return new CorpusStatistics(0, 0.0, refreshedAt);
        }

        int docCount = 0;
        double docTableSizeMB = 0.0;

        for (int i = 0; i < items.Length - 1; i += 2)
        {
            // Skip non-string keys (nested arrays from certain FT.INFO fields)
            if (items[i].Resp2Type != ResultType.BulkString)
            {
                continue;
            }

            string key = (string)items[i]!;

            // Skip values that are nested arrays
            if (items[i + 1].Resp2Type != ResultType.BulkString && items[i + 1].Resp2Type != ResultType.Integer)
            {
                continue;
            }

            if (key == "num_docs")
            {
                if (TryReadDocumentCount(items[i + 1], out int parsedDocumentCount))
                {
                    docCount = parsedDocumentCount;
                }
            }
            else if (key == "doc_table_size_mb")
            {
                if (TryReadNonNegativeDouble(items[i + 1], out double parsedDocTableSizeMB))
                {
                    docTableSizeMB = parsedDocTableSizeMB;
                }
            }
        }

        double avgDocLen = docCount > 0 && docTableSizeMB > 0.0
            ? (docTableSizeMB * 1024 * 1024) / docCount
            : 0.0;

        return new CorpusStatistics(docCount, avgDocLen, refreshedAt);
    }

    /// <inheritdoc/>
    protected override async Task OnActivateAsync()
    {
        await RegisterTimerAsync(
            RefreshTimer,
            nameof(RefreshStatsCallbackAsync),
            null,
            dueTime: TimeSpan.Zero,
            period: TimeSpan.FromMinutes(5)).ConfigureAwait(false);
    }

    /// <summary>Timer callback that refreshes corpus statistics from RediSearch FT.INFO.</summary>
    /// <param name="state">Timer state (unused).</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    internal async Task RefreshStatsCallbackAsync(byte[] state)
    {
        string tenantId = Id.GetId();
        if (_refreshStopped)
        {
            await UnregisterTimerAsync(RefreshTimer).ConfigureAwait(false);
            return;
        }

        var tenant = await _tenants.ReadAsync(tenantId, CancellationToken.None).ConfigureAwait(false);
        if (tenant?.Status != TenantStatus.Active
            || !AdmissionAuthorityFreshness.IsFresh(tenant, _clock, out _, out var remaining)
            || !AdmissionAuthorityFreshness.TryCreateDeadline(remaining, _clock, out var deadline))
        {
            await StopRefreshAsync().ConfigureAwait(false);
            return;
        }

        using var lifetime = deadline;
        string indexName = IndexSchemaDefinitions.GetSyntacticIndexName(tenantId);
        CorpusStatistics stats;
        try
        {
            IDatabase db = _redis.GetDatabase();
            RedisResult raw = await db.ExecuteAsync("FT.INFO", indexName).WaitAsync(deadline.Token).ConfigureAwait(false);
            stats = ParseFtInfoResult(raw, _clock.GetUtcNow());
        }
        catch (RedisServerException ex) when (IsMissingIndexError(ex))
        {
            stats = new(0, 0.0, _clock.GetUtcNow());
            LogIndexNotFound(_logger, tenantId, indexName);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            await StopRefreshAsync().ConfigureAwait(false);
            return;
        }
        catch (Exception ex) when (ex is RedisConnectionException or TimeoutException)
        {
            LogRedisRefreshFailure(_logger, ex.GetType().Name, tenantId, ex.Message);
            return;
        }

        if (!AdmissionAuthorityFreshness.IsFresh(tenant, _clock, out _, out _))
        {
            await StopRefreshAsync().ConfigureAwait(false);
            return;
        }

        try
        {
            if (await PersistStatsIfChangedAsync(stats, deadline.Token).ConfigureAwait(false))
            {
                LogStatsRefreshed(_logger, tenantId, stats.DocumentCount, stats.AverageDocumentLength);
            }
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            await StopRefreshAsync().ConfigureAwait(false);
        }
    }

    private Task StopRefreshAsync()
    {
        // Even a queued tick or failed unregister must not resume work on this activation.
        _refreshStopped = true;
        return UnregisterTimerAsync(RefreshTimer);
    }

    private async Task<CorpusStatistics> GetCachedStatsAsync()
    {
        ConditionalValue<CorpusStatistics> result = await StateManager
            .TryGetStateAsync<CorpusStatistics>(StateName)
            .ConfigureAwait(false);

        if (result.HasValue)
        {
            return result.Value;
        }

        return new CorpusStatistics(0, 0.0, DateTimeOffset.UtcNow);
    }

    private static bool IsMissingIndexError(RedisServerException ex)
        => ex.Message.Contains("unknown index name", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("no such index", StringComparison.OrdinalIgnoreCase);

    private static bool TryReadDocumentCount(RedisResult result, out int docCount)
    {
        long parsedDocumentCount;

        if (result.Resp2Type == ResultType.Integer)
        {
            parsedDocumentCount = (long)result;
        }
        else if (result.Resp2Type == ResultType.BulkString &&
            long.TryParse((string)result!, NumberStyles.Integer, CultureInfo.InvariantCulture, out long bulkStringDocumentCount))
        {
            parsedDocumentCount = bulkStringDocumentCount;
        }
        else
        {
            docCount = 0;
            return false;
        }

        if (parsedDocumentCount is < 0 or > int.MaxValue)
        {
            docCount = 0;
            return false;
        }

        docCount = (int)parsedDocumentCount;
        return true;
    }

    private static bool TryReadNonNegativeDouble(RedisResult result, out double value)
    {
        if (result.Resp2Type == ResultType.Integer)
        {
            value = (long)result;
            return value >= 0.0;
        }

        if (result.Resp2Type == ResultType.BulkString &&
            double.TryParse((string)result!, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedValue) &&
            double.IsFinite(parsedValue) &&
            parsedValue >= 0.0)
        {
            value = parsedValue;
            return true;
        }

        value = 0.0;
        return false;
    }

    private async Task<bool> PersistStatsIfChangedAsync(CorpusStatistics stats, CancellationToken token)
    {
        ConditionalValue<CorpusStatistics> existing = await StateManager
            .TryGetStateAsync<CorpusStatistics>(StateName, token)
            .ConfigureAwait(false);

        if (existing.HasValue && HasSameCorpusValues(existing.Value, stats))
        {
            return false;
        }

        token.ThrowIfCancellationRequested();
        await StateManager.SetStateAsync(StateName, stats, token).ConfigureAwait(false);
        return true;
    }

    private static bool HasSameCorpusValues(CorpusStatistics left, CorpusStatistics right)
        => left.DocumentCount == right.DocumentCount
            && left.AverageDocumentLength.Equals(right.AverageDocumentLength);

    [LoggerMessage(Level = LogLevel.Information, Message = "Corpus stats refreshed for tenant {TenantId}: docCount={DocumentCount}, avgDocLen={AverageDocumentLength:F2}")]
    private static partial void LogStatsRefreshed(ILogger logger, string tenantId, int documentCount, double averageDocumentLength);

    [LoggerMessage(Level = LogLevel.Warning, Message = "RediSearch index {IndexName} not found for tenant {TenantId} — setting zero stats")]
    private static partial void LogIndexNotFound(ILogger logger, string tenantId, string indexName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Redis {FailureType} during corpus stats refresh for tenant {TenantId}: {ErrorMessage} — retaining cached state")]
    private static partial void LogRedisRefreshFailure(ILogger logger, string failureType, string tenantId, string errorMessage);
}
