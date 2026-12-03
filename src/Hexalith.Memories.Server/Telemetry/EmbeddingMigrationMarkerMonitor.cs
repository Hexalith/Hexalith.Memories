// <copyright file="EmbeddingMigrationMarkerMonitor.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Telemetry;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Migration;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using StackExchange.Redis;

/// <summary>Reports unowned or unverifiable embedding migration markers independently of gauge collection.</summary>
/// <param name="registry">The enrolled tenant inventory.</param>
/// <param name="options">The tenant page size constraints.</param>
/// <param name="redis">The Memories Redis connection.</param>
/// <param name="logger">The migration telemetry logger.</param>
/// <param name="time">The clock used for scheduling, deadlines, and warning cooldowns.</param>
internal sealed partial class EmbeddingMigrationMarkerMonitor(
    TenantRegistryService registry,
    IOptions<TenantReadCacheOptions> options,
    [FromKeyedServices("redis")] IConnectionMultiplexer redis,
    ILogger<EmbeddingMigrationMarkerMonitor> logger,
    TimeProvider time) : BackgroundService
{
    private const int MaxTenantsPerPage = 16;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan InventoryDeadline = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ObservationTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan WarningCooldown = TimeSpan.FromMinutes(5);

    private readonly Dictionary<(string TenantId, EmbeddingMigrationLeaseObservation Status), long> _warnings = [];
    private int _offset;

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(Interval, time);
        try
        {
            do
            {
                await ObserveNextPageAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal host shutdown.
        }
    }

    private async Task ObserveNextPageAsync(CancellationToken stoppingToken)
    {
        int limit = Math.Min(MaxTenantsPerPage, options.Value.GetMaxTenantListLimit());
        int inspectedOffset = _offset;
        // Move past even a failed page. A successful last or empty page wraps to the start.
        _offset = inspectedOffset <= int.MaxValue - limit ? inspectedOffset + limit : 0;
        using CancellationTokenSource deadline = new(InventoryDeadline, time);
        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, stoppingToken);
        TenantListPage page;
        try
        {
            page = await registry.ListTenantsPageAsync(inspectedOffset, limit, linked.Token)
                .WaitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested && ex is not OutOfMemoryException and not StackOverflowException)
        {
            // Registry errors may include persisted values or details of the Dapr connection.
            LogEnrollmentUnavailable(logger, inspectedOffset);
            return;
        }

        if (!page.HasMore)
        {
            _offset = 0;
        }

        await ObserveAsync(page.Tenants).ConfigureAwait(false);
    }

    /// <summary>Observes active tenants from one bounded registry page.</summary>
    internal async Task ObserveAsync(IReadOnlyList<TenantInfo> tenants)
    {
        long now = time.GetTimestamp();
        foreach (var warning in _warnings.Where(entry => time.GetElapsedTime(entry.Value, now) >= WarningCooldown).ToArray())
        {
            _warnings.Remove(warning.Key);
        }

        // Start independent reads without a Redis key scan or a dependency on gauge work.
        var probes = new List<(string TenantId, Task<EmbeddingMigrationLeaseObservation> Result)>(tenants.Count);
        foreach (TenantInfo tenant in tenants)
        {
            if (tenant.Status == TenantStatus.Active && !string.IsNullOrWhiteSpace(tenant.Id))
            {
                probes.Add((tenant.Id, ObserveTenantAsync(tenant.Id)));
            }
        }

        foreach ((string tenantId, Task<EmbeddingMigrationLeaseObservation> result) in probes)
        {
            EmbeddingMigrationLeaseObservation status = await result.ConfigureAwait(false);
            if (status is not (EmbeddingMigrationLeaseObservation.Unowned or EmbeddingMigrationLeaseObservation.Unverified)
                || !_warnings.TryAdd((tenantId, status), time.GetTimestamp()))
            {
                continue;
            }

            if (status == EmbeddingMigrationLeaseObservation.Unowned)
            {
                LogUnowned(logger, tenantId);
            }
            else
            {
                LogUnverified(logger, tenantId);
            }
        }
    }

    private async Task<EmbeddingMigrationLeaseObservation> ObserveTenantAsync(string tenantId)
    {
        try
        {
            return await EmbeddingMigrationMarkerReader.ObserveLeaseAsync(redis, tenantId, ObservationTimeout).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            // Redis and parsing exceptions can include credentials or raw stored values.
            return EmbeddingMigrationLeaseObservation.Unverified;
        }
    }

    [LoggerMessage(
        EventId = 7610,
        EventName = "EmbeddingMigrationMarkerUnowned",
        Level = LogLevel.Warning,
        Message = "Active embedding migration marker has no current matching lease for tenant {TenantId}.")]
    private static partial void LogUnowned(ILogger logger, string tenantId);

    [LoggerMessage(
        EventId = 7611,
        EventName = "EmbeddingMigrationMarkerObservationFailed",
        Level = LogLevel.Warning,
        Message = "Embedding migration marker or lease could not be verified for tenant {TenantId}.")]
    private static partial void LogUnverified(ILogger logger, string tenantId);

    [LoggerMessage(
        EventId = 7612,
        EventName = "EmbeddingMigrationMarkerEnrollmentUnavailable",
        Level = LogLevel.Warning,
        Message = "Embedding migration marker telemetry could not enroll tenants at page offset {Offset}.")]
    private static partial void LogEnrollmentUnavailable(ILogger logger, int offset);
}
