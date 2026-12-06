// <copyright file="IngestDedupReservation.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Globalization;

using Hexalith.Memories.Server.Activities.Ingestion;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>Outcome of a REST-ingress preflight dedup reservation attempt (Story 18.4).</summary>
internal enum IngestReservationOutcome
{
    /// <summary>The caller atomically reserved the dedup identity and owns the scheduled workflow.</summary>
    Reserved,

    /// <summary>A concurrent (or recent) same-identity ingest already reserved the key; the existing
    /// workflow instance id is returned so the loser observes the winner's memory unit.</summary>
    DuplicateInFlight,

    /// <summary>Redis is unavailable; the caller should proceed (fail-open, ADR 9.1-B) — the workflow-level
    /// permanent dedup key and <see cref="CheckIdempotencyActivity"/> remain authoritative.</summary>
    FailOpen,
}

/// <summary>Result of a REST-ingress preflight reservation attempt.</summary>
/// <param name="Outcome">The reservation outcome.</param>
/// <param name="ExistingInstanceId">On <see cref="IngestReservationOutcome.DuplicateInFlight"/>, the winning
/// ingest's workflow instance id; otherwise the caller's own instance id (Reserved) or <see langword="null"/>.</param>
internal readonly record struct IngestReservationResult(IngestReservationOutcome Outcome, string? ExistingInstanceId)
{
    /// <summary>Gets the fresh per-attempt opaque acquisition token when reserved via two-phase preflight.</summary>
    public string? AcquisitionToken { get; init; }

    /// <summary>Gets the accepted EventStore operation identifier associated with the reservation, when present.</summary>
    public string? OperationId { get; init; }

    /// <summary>Gets the exact pending lease value written to Redis, used for atomic CAS promotion or release.</summary>
    public string? PendingLeaseValue { get; init; }

    /// <summary>Gets a value indicating whether an observed <see cref="IngestReservationOutcome.DuplicateInFlight"/> winner has confirmed scheduling.</summary>
    public bool IsScheduled { get; init; }
}

/// <summary>
/// Closes the REST <c>/api/v1/ingest</c> and <c>/api/v1/ingest/url</c> race by atomically reserving the
/// operation-scoped dedup identity via Redis <c>SET … NX</c> with a fresh per-attempt opaque acquisition token
/// and two-phase <c>pending</c> → CAS <c>scheduled</c> promotion. Fails OPEN on Redis outage (ADR 9.1-B).
/// </summary>
internal sealed partial class IngestDedupReservation
{
    private const string ReservationKeyPrefix = "ingest-reserve:";
    private const string PendingState = "pending";
    private const string ScheduledState = "scheduled";
    private const string ReleaseIfOwnedScript = "if redis.call('GET', KEYS[1]) == ARGV[1] then return redis.call('DEL', KEYS[1]) else return 0 end";
    private const string PromoteIfOwnedScript = "if redis.call('GET', KEYS[1]) == ARGV[1] then redis.call('SET', KEYS[1], ARGV[2], 'PX', ARGV[3]); return 1 else return 0 end";

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<IngestDedupReservation> _logger;

    /// <summary>Initializes a new instance of the <see cref="IngestDedupReservation"/> class.</summary>
    /// <param name="redis">The keyed Redis connection multiplexer.</param>
    /// <param name="logger">Structured logger for fail-open and release diagnostics.</param>
    public IngestDedupReservation(
        [FromKeyedServices("redis")] IConnectionMultiplexer redis,
        ILogger<IngestDedupReservation> logger)
    {
        ArgumentNullException.ThrowIfNull(redis);
        ArgumentNullException.ThrowIfNull(logger);
        _redis = redis;
        _logger = logger;
    }

    /// <summary>Atomically reserves the dedup identity (token-keyed when a token is supplied, else
    /// sourceUri-keyed) for the supplied workflow instance id.</summary>
    public Task<IngestReservationResult> TryReserveAsync(
        string tenantId,
        string caseId,
        string sourceUri,
        string? idempotencyToken,
        string instanceId,
        TimeSpan ttl,
        CancellationToken cancellationToken)
        => TryReserveLegacyAsync(
            BuildReservationKey(tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, idempotencyToken),
            instanceId,
            ttl,
            cancellationToken);

    /// <summary>Releases the reservation only while it still belongs to the caller's workflow instance.</summary>
    public Task ReleaseAsync(
        string tenantId,
        string caseId,
        string sourceUri,
        string? idempotencyToken,
        string instanceId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        string reservationKey = BuildReservationKey(tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, idempotencyToken);
        return ReleaseValueAsync(reservationKey, instanceId, cancellationToken);
    }

    /// <summary>
    /// Reads an existing preflight entry and returns the confirmed winner ONLY when its lease is already
    /// <c>scheduled</c> (or a legacy plain-id entry). Returns <see langword="null"/> for missing, <c>pending</c>,
    /// or Redis-unavailable states.
    /// </summary>
    public async Task<(string MemoryUnitId, string? OperationId)?> TryGetScheduledWinnerAsync(
        string tenantId,
        string caseId,
        string sourceUri,
        string operationScope,
        string? idempotencyToken,
        CancellationToken cancellationToken)
    {
        string reservationKey = BuildReservationKey(tenantId, caseId, sourceUri, operationScope, idempotencyToken);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            IDatabase db = _redis.GetDatabase();
            RedisValue existing = await db.StringGetAsync(reservationKey)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
            if (!existing.HasValue)
            {
                return null;
            }

            if (TryParseLease(existing.ToString(), out string memoryUnitId, out string? operationId, out bool isScheduled)
                && isScheduled)
            {
                return (memoryUnitId, operationId);
            }

            return null;
        }
        catch (RedisException ex)
        {
            LogFailOpen(_logger, reservationKey, ex.GetType().Name);
            return null;
        }
        catch (TimeoutException ex)
        {
            LogFailOpen(_logger, reservationKey, ex.GetType().Name);
            return null;
        }
    }

    /// <summary>
    /// Atomically reserves a two-phase <c>pending</c> preflight lease using a fresh per-attempt opaque
    /// acquisition token: <c>{acqToken}|pending|{memoryUnitId}|{operationId}</c>.
    /// </summary>
    public async Task<IngestReservationResult> TryReservePendingAsync(
        string tenantId,
        string caseId,
        string sourceUri,
        string operationScope,
        string? idempotencyToken,
        string memoryUnitId,
        string operationId,
        TimeSpan ttl,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        string reservationKey = BuildReservationKey(tenantId, caseId, sourceUri, operationScope, idempotencyToken);
        cancellationToken.ThrowIfCancellationRequested();

        string acquisitionToken = "acq-" + Guid.NewGuid().ToString("N");
        string pendingLeaseValue = FormatLeaseValue(acquisitionToken, PendingState, memoryUnitId, operationId);

        try
        {
            IDatabase db = _redis.GetDatabase();
            Task<bool> setTask = db.StringSetAsync(reservationKey, pendingLeaseValue, ttl, when: When.NotExists);
            bool acquired;
            try
            {
                acquired = await setTask.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _ = ObserveLateSetAndCleanupAsync(db, setTask, reservationKey, pendingLeaseValue);
                throw;
            }

            if (acquired)
            {
                return new IngestReservationResult(IngestReservationOutcome.Reserved, memoryUnitId)
                {
                    AcquisitionToken = acquisitionToken,
                    OperationId = operationId,
                    PendingLeaseValue = pendingLeaseValue,
                    IsScheduled = false,
                };
            }

            cancellationToken.ThrowIfCancellationRequested();
            RedisValue existing = await db.StringGetAsync(reservationKey)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
            if (existing.HasValue
                && TryParseLease(existing.ToString(), out string existingUnitId, out string? existingOperationId, out bool isScheduled))
            {
                return new IngestReservationResult(IngestReservationOutcome.DuplicateInFlight, existingUnitId)
                {
                    OperationId = existingOperationId,
                    IsScheduled = isScheduled,
                };
            }

            return new IngestReservationResult(IngestReservationOutcome.FailOpen, null);
        }
        catch (RedisException ex)
        {
            LogFailOpen(_logger, reservationKey, ex.GetType().Name);
            return new IngestReservationResult(IngestReservationOutcome.FailOpen, null);
        }
        catch (TimeoutException ex)
        {
            LogFailOpen(_logger, reservationKey, ex.GetType().Name);
            return new IngestReservationResult(IngestReservationOutcome.FailOpen, null);
        }
    }

    /// <summary>
    /// Atomically promotes an owned <c>pending</c> lease to <c>scheduled</c> via Lua CAS after workflow
    /// scheduling succeeds.
    /// </summary>
    public async Task<bool> PromoteToScheduledAsync(
        string tenantId,
        string caseId,
        string sourceUri,
        string operationScope,
        string? idempotencyToken,
        string pendingLeaseValue,
        string memoryUnitId,
        string operationId,
        string acquisitionToken,
        TimeSpan ttl,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pendingLeaseValue);
        ArgumentException.ThrowIfNullOrWhiteSpace(memoryUnitId);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(acquisitionToken);
        string reservationKey = BuildReservationKey(tenantId, caseId, sourceUri, operationScope, idempotencyToken);
        string scheduledLeaseValue = FormatLeaseValue(acquisitionToken, ScheduledState, memoryUnitId, operationId);
        long ttlMilliseconds = Math.Max(1000L, (long)ttl.TotalMilliseconds);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            IDatabase db = _redis.GetDatabase();
            RedisResult result = await db.ScriptEvaluateAsync(
                    PromoteIfOwnedScript,
                    [(RedisKey)reservationKey],
                    [(RedisValue)pendingLeaseValue, (RedisValue)scheduledLeaseValue, (RedisValue)ttlMilliseconds.ToString(CultureInfo.InvariantCulture)])
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
            return (long)result == 1L;
        }
        catch (RedisException ex)
        {
            LogPromoteFailed(_logger, reservationKey, ex.GetType().Name);
            return false;
        }
        catch (TimeoutException ex)
        {
            LogPromoteFailed(_logger, reservationKey, ex.GetType().Name);
            return false;
        }
    }

    /// <summary>Atomically releases the reservation ONLY if its stored value equals <paramref name="expectedLeaseValue"/>.</summary>
    public Task ReleaseOwnedAsync(
        string tenantId,
        string caseId,
        string sourceUri,
        string operationScope,
        string? idempotencyToken,
        string expectedLeaseValue,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedLeaseValue);
        string reservationKey = BuildReservationKey(tenantId, caseId, sourceUri, operationScope, idempotencyToken);
        return ReleaseValueAsync(reservationKey, expectedLeaseValue, cancellationToken);
    }

    /// <summary>Builds the operation-scoped Redis preflight reservation key.</summary>
    /// <param name="tenantId">The authorized tenant identifier.</param>
    /// <param name="caseId">The owning case identifier.</param>
    /// <param name="sourceUri">The logical source URI or URL.</param>
    /// <param name="operationScope">The ingestion operation scope.</param>
    /// <param name="idempotencyToken">Optional caller-supplied idempotency token.</param>
    /// <returns>The namespaced Redis key under <c>ingest-reserve:</c>.</returns>
    internal static string BuildReservationKey(
        string tenantId,
        string caseId,
        string sourceUri,
        string operationScope,
        string? idempotencyToken)
        => ReservationKeyPrefix + DedupKeyBuilder.BuildIdentityKey(tenantId, caseId, sourceUri, operationScope, idempotencyToken);

    /// <summary>Formats a two-phase preflight lease value for atomic CAS storage in Redis.</summary>
    /// <param name="acquisitionToken">The fresh per-attempt opaque acquisition token.</param>
    /// <param name="state">The lease phase (<c>pending</c> or <c>scheduled</c>).</param>
    /// <param name="memoryUnitId">The accepted memory unit identifier.</param>
    /// <param name="operationId">The accepted EventStore operation identifier.</param>
    /// <returns>The pipe-delimited lease value.</returns>
    internal static string FormatLeaseValue(string acquisitionToken, string state, string memoryUnitId, string operationId)
        => $"{acquisitionToken}|{state}|{memoryUnitId}|{operationId}";

    /// <summary>Parses a stored two-phase or legacy plain-identifier preflight lease value.</summary>
    /// <param name="raw">The raw Redis value.</param>
    /// <param name="memoryUnitId">When valid, receives the stored memory unit identifier.</param>
    /// <param name="operationId">When valid and present, receives the stored EventStore operation identifier; <see langword="null"/> for legacy plain-id entries.</param>
    /// <param name="isScheduled"><see langword="true"/> for <c>scheduled</c> and legacy plain-id leases; <see langword="false"/> for <c>pending</c> leases.</param>
    /// <returns><see langword="true"/> when <paramref name="raw"/> represents a valid lease entry; otherwise <see langword="false"/>.</returns>
    internal static bool TryParseLease(
        string raw,
        out string memoryUnitId,
        out string? operationId,
        out bool isScheduled)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            memoryUnitId = string.Empty;
            operationId = null;
            isScheduled = false;
            return false;
        }

        string[] parts = raw.Split('|');
        if (parts.Length == 4
            && !string.IsNullOrWhiteSpace(parts[0])
            && !string.IsNullOrWhiteSpace(parts[2])
            && !string.IsNullOrWhiteSpace(parts[3])
            && parts[1] is PendingState or ScheduledState)
        {
            memoryUnitId = parts[2];
            operationId = parts[3];
            isScheduled = string.Equals(parts[1], ScheduledState, StringComparison.Ordinal);
            return true;
        }

        if (parts.Length == 1)
        {
            // Legacy plain-id reservation entry written prior to two-phase leases.
            memoryUnitId = raw;
            operationId = null;
            isScheduled = true;
            return true;
        }

        memoryUnitId = string.Empty;
        operationId = null;
        isScheduled = false;
        return false;
    }

    private async Task<IngestReservationResult> TryReserveLegacyAsync(
        string reservationKey,
        string instanceId,
        TimeSpan ttl,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            IDatabase db = _redis.GetDatabase();
            Task<bool> setTask = db.StringSetAsync(reservationKey, instanceId, ttl, when: When.NotExists);
            bool acquired;
            try
            {
                acquired = await setTask.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _ = ObserveLateSetAndCleanupAsync(db, setTask, reservationKey, instanceId);
                throw;
            }

            if (acquired)
            {
                return new IngestReservationResult(IngestReservationOutcome.Reserved, instanceId);
            }

            cancellationToken.ThrowIfCancellationRequested();
            RedisValue existing = await db.StringGetAsync(reservationKey)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
            if (existing.HasValue)
            {
                return TryParseLease(existing.ToString(), out string winnerUnitId, out string? winnerOpId, out bool isScheduled)
                    ? new IngestReservationResult(IngestReservationOutcome.DuplicateInFlight, winnerUnitId)
                    {
                        OperationId = winnerOpId,
                        IsScheduled = isScheduled,
                    }
                    : new IngestReservationResult(IngestReservationOutcome.DuplicateInFlight, existing.ToString())
                    {
                        IsScheduled = true,
                    };
            }

            return new IngestReservationResult(IngestReservationOutcome.FailOpen, null);
        }
        catch (RedisException ex)
        {
            LogFailOpen(_logger, reservationKey, ex.GetType().Name);
            return new IngestReservationResult(IngestReservationOutcome.FailOpen, null);
        }
        catch (TimeoutException ex)
        {
            LogFailOpen(_logger, reservationKey, ex.GetType().Name);
            return new IngestReservationResult(IngestReservationOutcome.FailOpen, null);
        }
    }

    private async Task ReleaseValueAsync(string reservationKey, string expectedValue, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            IDatabase db = _redis.GetDatabase();
            _ = await ReleaseIfOwnedAsync(db, reservationKey, expectedValue)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (RedisException ex)
        {
            LogReleaseFailed(_logger, reservationKey, ex.GetType().Name);
        }
        catch (TimeoutException ex)
        {
            LogReleaseFailed(_logger, reservationKey, ex.GetType().Name);
        }
    }

    private static Task<RedisResult> ReleaseIfOwnedAsync(IDatabase db, string reservationKey, string expectedValue)
        => db.ScriptEvaluateAsync(ReleaseIfOwnedScript, [(RedisKey)reservationKey], [(RedisValue)expectedValue]);

    private async Task ObserveLateSetAndCleanupAsync(
        IDatabase db,
        Task<bool> setTask,
        string reservationKey,
        string expectedValue)
    {
        try
        {
            if (!await setTask.ConfigureAwait(false))
            {
                return;
            }

            _ = await ReleaseIfOwnedAsync(db, reservationKey, expectedValue).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogLateSetCleanupFailed(_logger, reservationKey, ex.GetType().Name);
        }
    }

    [LoggerMessage(
        EventId = 9131,
        Level = LogLevel.Warning,
        Message = "REST ingest preflight reservation failed-open for key {ReservationKey} ({ExceptionType}); workflow-level dedup is authoritative.")]
    private static partial void LogFailOpen(ILogger logger, string reservationKey, string exceptionType);

    [LoggerMessage(
        EventId = 9132,
        Level = LogLevel.Warning,
        Message = "REST ingest preflight reservation release failed for key {ReservationKey} ({ExceptionType}); reservation will expire naturally.")]
    private static partial void LogReleaseFailed(ILogger logger, string reservationKey, string exceptionType);

    [LoggerMessage(
        EventId = 9133,
        Level = LogLevel.Warning,
        Message = "REST ingest canceled reservation cleanup failed for key {ReservationKey} ({ExceptionType}); reservation will expire naturally.")]
    private static partial void LogLateSetCleanupFailed(ILogger logger, string reservationKey, string exceptionType);

    [LoggerMessage(
        EventId = 9134,
        Level = LogLevel.Warning,
        Message = "REST ingest preflight lease promotion to scheduled failed for key {ReservationKey} ({ExceptionType}); scheduled workflow remains authoritative.")]
    private static partial void LogPromoteFailed(ILogger logger, string reservationKey, string exceptionType);
}
