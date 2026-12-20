// <copyright file="V1IngestionAcceptanceCoordinator.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Ingestion;

using System.Security.Cryptography;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Contracts.V1.Identifiers;
using Hexalith.Memories.EventStore;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.Server.Endpoints;
using Hexalith.Memories.Server.Telemetry;
using Hexalith.Memories.Server.Admission;
using Hexalith.Memories.Server.EventStoreIntegration;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Coordinates EventStore-first V1 ingestion acceptance, two-phase Redis preflight leasing,
/// workflow scheduling, and non-destructive scheduling-failure recovery for both
/// <c>POST /api/v1/ingest</c> and <c>POST /api/v1/ingest/url</c>.
/// </summary>
internal sealed partial class V1IngestionAcceptanceCoordinator
{
    /// <summary>Response header carrying the durably accepted memory unit id when scheduling is pending recovery.</summary>
    internal const string MemoryUnitIdHeader = "X-Memories-Memory-Unit-Id";

    /// <summary>Response header carrying the durably accepted EventStore operation id when scheduling is pending recovery.</summary>
    internal const string OperationIdHeader = "X-Memories-Operation-Id";

    private const int DefaultRetryAfterSeconds = 5;
    private static readonly TimeSpan MinLeaseTtl = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxPendingLeaseTtl = TimeSpan.FromSeconds(30);

    private readonly IMemoriesCommandStore _commandStore;
    private readonly IIngestionWorkflowScheduler _workflowScheduler;
    private readonly IAcceptedProjectionRevisionReader _revisionReader;
    private readonly IngestionWorkflowConfigurationCapture _ownershipConfiguration;
    private readonly IngestDedupReservation _ingestReservation;
    private readonly IOptionsMonitor<TenantEventRoutingOptions> _routingOptions;
    private readonly ILogger<V1IngestionAcceptanceCoordinator> _logger;
    private readonly WorkAdmission? _admission;

    /// <summary>Initializes a new instance of the <see cref="V1IngestionAcceptanceCoordinator"/> class.</summary>
    /// <param name="commandStore">The authoritative EventStore command store.</param>
    /// <param name="workflowScheduler">The durable ingestion workflow scheduler.</param>
    /// <param name="revisionReader">The reader of confirmed projection revisions and active pairs.</param>
    /// <param name="ownershipConfiguration">The ownership configuration for service-issued unit authority.</param>
    /// <param name="ingestReservation">The two-phase Redis preflight reservation store.</param>
    /// <param name="routingOptions">Live routing options controlling preflight dedup enablement and TTL.</param>
    /// <param name="logger">Structured logger for scheduling recovery diagnostics.</param>
    /// <param name="admission">The tenant and deployment admission service.</param>
    public V1IngestionAcceptanceCoordinator(
        IMemoriesCommandStore commandStore,
        IIngestionWorkflowScheduler workflowScheduler,
        IAcceptedProjectionRevisionReader revisionReader,
        IngestionWorkflowConfigurationCapture ownershipConfiguration,
        IngestDedupReservation ingestReservation,
        IOptionsMonitor<TenantEventRoutingOptions> routingOptions,
        ILogger<V1IngestionAcceptanceCoordinator> logger,
        WorkAdmission? admission = null)
    {
        ArgumentNullException.ThrowIfNull(commandStore);
        ArgumentNullException.ThrowIfNull(workflowScheduler);
        ArgumentNullException.ThrowIfNull(revisionReader);
        ArgumentNullException.ThrowIfNull(ownershipConfiguration);
        ArgumentNullException.ThrowIfNull(ingestReservation);
        ArgumentNullException.ThrowIfNull(routingOptions);
        ArgumentNullException.ThrowIfNull(logger);
        _commandStore = commandStore;
        _workflowScheduler = workflowScheduler;
        _revisionReader = revisionReader;
        _ownershipConfiguration = ownershipConfiguration;
        _ingestReservation = ingestReservation;
        _routingOptions = routingOptions;
        _logger = logger;
        _admission = admission;
    }

    /// <summary>
    /// Executes the EventStore-first acceptance protocol and schedules <see cref="Workflows.IngestionWorkflow"/>
    /// only after EventStore durably confirms acceptance.
    /// </summary>
    /// <param name="httpContext">The current authenticated HTTP context.</param>
    /// <param name="input">The validated ingestion input.</param>
    /// <param name="operationScope">The V1 operation scope (<c>ingest-file</c>, <c>ingest-refresh</c>, or <c>ingest-url</c>).</param>
    /// <param name="createAcceptedResult">Builds the <c>202 Accepted</c> response from <c>(instanceId, operationId)</c>.</param>
    /// <param name="onErrorCode">Optional callback recording error codes for endpoint telemetry.</param>
    /// <param name="tenantTag">Bounded tenant tag for dispatch metrics.</param>
    /// <param name="urlLogger">The URL endpoint logger, when applicable.</param>
    /// <param name="cancellationToken">Request cancellation token for pre-scheduling steps.</param>
    /// <returns>The HTTP result representing confirmed acceptance+scheduling, rejection, uncertainty, or pending recovery.</returns>
    public async Task<IResult> ExecuteAsync(
        HttpContext httpContext,
        IngestionInput input,
        string operationScope,
        Func<string, string, IResult> createAcceptedResult,
        Action<string>? onErrorCode,
        string tenantTag,
        ILogger? urlLogger,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationScope);
        ArgumentNullException.ThrowIfNull(createAcceptedResult);
        if (input.Revision is not null)
        {
            throw new ArgumentException("Projection revisions are assigned by the ingestion service.", nameof(input));
        }

        if (!TenantIdentifierValidator.IsValid(input.TenantId) || !CaseAndMemoryUnitIdentifierValidator.IsValid(input.CaseId))
        {
            onErrorCode?.Invoke("INVALID_INPUT");
            return Results.BadRequest(ErrorResults.InvalidInput("Invalid tenant or case identifier.",
                "Use the issued 20-character tenant ID and the canonical uppercase case ULID."));
        }

        if (IngestionAcceptanceIdentity.ResolveResumeActorId(httpContext.User) is not { } actorId)
        {
            onErrorCode?.Invoke("TENANT_FORBIDDEN");
            return ErrorResults.TenantForbiddenResult();
        }

        bool hasToken = !string.IsNullOrWhiteSpace(input.IdempotencyToken);
        string? normalizedToken = hasToken ? input.IdempotencyToken : null;
        (bool usePreflight, TimeSpan effectiveScheduledTtl, TimeSpan pendingLeaseTtl) = Preflight(input, operationScope, hasToken);

        bool alreadyScheduled = false;
        if (usePreflight)
        {
            (string MemoryUnitId, string? OperationId)? scheduledWinner = await _ingestReservation
                .TryGetScheduledWinnerAsync(
                    input.TenantId,
                    input.CaseId,
                    input.SourceUri,
                    operationScope,
                    normalizedToken,
                    cancellationToken)
                .ConfigureAwait(false);
            if (scheduledWinner is { } existing)
            {
                if (!hasToken)
                {
                    string winnerOperationId = !string.IsNullOrWhiteSpace(existing.OperationId)
                        ? existing.OperationId
                        : existing.MemoryUnitId;
                    return createAcceptedResult(existing.MemoryUnitId, winnerOperationId);
                }

                alreadyScheduled = true;
            }
        }

        (string memoryUnitId, string operationId, string? idempotencyKey) = IngestionAcceptanceIdentity.Derive(
            input.TenantId,
            input.CaseId,
            operationScope,
            normalizedToken);
        string? ownershipGeneration = _ownershipConfiguration.OwnershipGeneration;

        WorkReservation? work = null;
        if (_admission is not null && !alreadyScheduled)
        {
            try
            {
                work = await _admission.ReserveAsync(input.TenantId, memoryUnitId, WorkKind.Ingestion, memoryUnitId, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (WorkAdmissionHttp.IsUnavailable(ex))
            {
                onErrorCode?.Invoke(WorkAdmissionHttp.UnavailableCode);
                return WorkAdmissionHttp.Unavailable(httpContext);
            }

            if (work is null)
            {
                onErrorCode?.Invoke(WorkAdmissionHttp.BusyCode);
                return WorkAdmissionHttp.Busy(httpContext);
            }
        }

        await using WorkAdmissionLease pending = new(() => work is null
            ? Task.CompletedTask
            : ReleaseUndispatchedAsync(input.TenantId, work));

        AcceptMemoryUnitIngestionCommand command = CreateCommand(input, operationScope, memoryUnitId, normalizedToken);

        CommandAcceptanceResult acceptance = await _commandStore
            .AcceptIdempotentAsync(
                input.TenantId,
                command,
                actorId,
                operationId,
                idempotencyKey,
                cancellationToken)
            .ConfigureAwait(false);

        if (acceptance.Outcome == CommandAcceptanceOutcome.Rejected)
        {
            if (acceptance.IsConflict)
            {
                onErrorCode?.Invoke("INGESTION_IDEMPOTENCY_CONFLICT");
                return Results.Conflict(new ErrorResponse(
                    "INGESTION_IDEMPOTENCY_CONFLICT",
                    "The ingestion idempotency token conflicts with an existing accepted command.",
                    "Reuse the exact original request payload for this idempotency token or supply a new idempotency token."));
            }

            onErrorCode?.Invoke("INGESTION_COMMAND_REJECTED");
            return Results.UnprocessableEntity(new ErrorResponse(
                "INGESTION_COMMAND_REJECTED",
                "EventStore rejected the ingestion command.",
                "Review the ingestion request and aggregate state before retrying."));
        }

        if (acceptance.Outcome != CommandAcceptanceOutcome.Accepted)
        {
            onErrorCode?.Invoke("INGESTION_ACCEPTANCE_UNCERTAIN");
            httpContext.Response.Headers[MemoryUnitIdHeader] = memoryUnitId;
            httpContext.Response.Headers[OperationIdHeader] = operationId;
            ErrorResults.SetRetryAfter(httpContext, acceptance.RetryAfterSeconds ?? DefaultRetryAfterSeconds);
            return Results.Json(
                new ErrorResponse(
                    "INGESTION_ACCEPTANCE_UNCERTAIN",
                    "EventStore acceptance could not be confirmed before timeout or transient failure.",
                    "Retry with the same idempotency token after the Retry-After interval to reconcile the original operation."),
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        string confirmedOperationId = !string.IsNullOrWhiteSpace(acceptance.OperationId)
            ? acceptance.OperationId
            : operationId;

        // This read is after confirmed acceptance and before acquiring a scheduling lease.
        // On accepted retries of an already scheduled unit, no projection work is readmitted.
        ProjectionRevision? revision = null;
        if (!alreadyScheduled)
        {
            try
            {
                var proof = await _revisionReader.ReadAsync(command, confirmedOperationId, actorId, CancellationToken.None).ConfigureAwait(false);
                if (proof.Refused)
                {
                    onErrorCode?.Invoke("INGESTION_IDEMPOTENCY_CONFLICT");
                    return Results.Conflict(new ErrorResponse("INGESTION_IDEMPOTENCY_CONFLICT",
                        "The committed ingestion is ineligible for this principal, operation or case.",
                        "Verify the original principal, request and current case and unit before retrying."));
                }

                revision = proof.Revision;
            }
            catch (Exception ex)
            {
                LogSchedulingPendingRecovery(_logger, ex, input.TenantId, memoryUnitId, confirmedOperationId);
            }

            if (revision is not { IsValid: true })
            {
                return CreateSchedulingPendingRecoveryResult(httpContext, memoryUnitId, confirmedOperationId, onErrorCode);
            }
        }

        IngestReservationResult? heldReservation = null;
        if (usePreflight)
        {
            IngestReservationResult reservation = await _ingestReservation
                .TryReservePendingAsync(
                    input.TenantId,
                    input.CaseId,
                    input.SourceUri,
                    operationScope,
                    normalizedToken,
                    memoryUnitId,
                    confirmedOperationId,
                    pendingLeaseTtl,
                    CancellationToken.None)
                .ConfigureAwait(false);

            if (reservation.Outcome == IngestReservationOutcome.DuplicateInFlight)
            {
                if (hasToken
                    && reservation.IsScheduled
                    && string.Equals(reservation.ExistingInstanceId, memoryUnitId, StringComparison.Ordinal))
                {
                    string winnerOperationId = !string.IsNullOrWhiteSpace(reservation.OperationId)
                        ? reservation.OperationId
                        : confirmedOperationId;
                    return createAcceptedResult(memoryUnitId, winnerOperationId);
                }

                // For pending (unscheduled) leases or tokenless requests that already committed their own
                // memoryUnitId in EventStore, fall through to idempotent workflow scheduling rather than
                // returning premature 202, wedging in 503, or orphaning the committed EventStore unit.
            }

            if (reservation.Outcome == IngestReservationOutcome.Reserved)
            {
                heldReservation = reservation;
            }
        }

        if (revision is null)
        {
            // A lease observed before EventStore confirmation may expire while the command is in flight.
            // That path can acknowledge proven scheduling but cannot dispatch without a captured revision.
            await ReleaseHeldReservationAsync(heldReservation, input, operationScope, normalizedToken).ConfigureAwait(false);
            return CreateSchedulingPendingRecoveryResult(httpContext, memoryUnitId, confirmedOperationId, onErrorCode);
        }

        try
        {
            (string instanceId, bool dispatched) = await (work is not null
                ? _workflowScheduler.ScheduleAcceptedAdmittedAsync(memoryUnitId, input, revision, work, CancellationToken.None, ownershipGeneration)
                : _workflowScheduler.ScheduleAcceptedAsync(memoryUnitId, input, revision, CancellationToken.None, ownershipGeneration))
                .ConfigureAwait(false);

            work = null; // The workflow now owns capacity, even if acknowledgement fails.
            if (dispatched) { RecordDispatch(input, instanceId, tenantTag, urlLogger); }
            await PromoteHeldReservationAsync(heldReservation, input, operationScope, normalizedToken, instanceId,
                confirmedOperationId, effectiveScheduledTtl).ConfigureAwait(false);

            return createAcceptedResult(instanceId, confirmedOperationId);
        }
        catch (Exception ex)
        {
            if (DaprIngestionWorkflowScheduler.IsHandoffAmbiguous(ex))
            {
                work = null;
            }

            await ReleaseHeldReservationAsync(heldReservation, input, operationScope, normalizedToken).ConfigureAwait(false);
            if (ex is InvalidOperationException conflict)
            {
                if (IsSourceInventoryOrRefreshConflict(conflict))
                {
                    throw;
                }

                if (IsTerminalOrIdentityInventoryConflict(conflict))
                {
                    onErrorCode?.Invoke("INGESTION_IDEMPOTENCY_CONFLICT");
                    return Results.Conflict(new ErrorResponse(
                        "INGESTION_IDEMPOTENCY_CONFLICT",
                        "The accepted ingestion identity conflicts with a terminal or mismatched source inventory entry.",
                        "Supply a new idempotency token for a fresh ingestion or reconcile the source inventory state."));
                }
            }

            LogSchedulingPendingRecovery(_logger, ex, input.TenantId, memoryUnitId, confirmedOperationId);
            return CreateSchedulingPendingRecoveryResult(
                httpContext,
                memoryUnitId,
                confirmedOperationId,
                onErrorCode);
        }
    }

    /// <summary>Resumes scheduling for an already accepted ingestion without issuing any EventStore command.</summary>
    internal async Task<IResult> ResumeAsync(
        HttpContext httpContext,
        IngestionInput input,
        string operationScope,
        string memoryUnitId,
        string operationId,
        Func<string, string, IResult> createAcceptedResult,
        Action<string> onErrorCode,
        string tenantTag,
        ILogger? urlLogger,
        CancellationToken cancellationToken)
    {
        string? actorId = IngestionAcceptanceIdentity.ResolveResumeActorId(httpContext.User);
        if (actorId is null)
        {
            onErrorCode("TENANT_FORBIDDEN");
            return ErrorResults.TenantForbiddenResult();
        }

        string? normalizedToken = string.IsNullOrWhiteSpace(input.IdempotencyToken) ? null : input.IdempotencyToken;
        AcceptMemoryUnitIngestionCommand command = CreateCommand(input, operationScope, memoryUnitId, normalizedToken);
        ProjectionRevision? revision;
        bool refused;
        try
        {
            (revision, refused) = await _revisionReader
                .ReadAsync(command, operationId, actorId, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogSchedulingPendingRecovery(_logger, ex, input.TenantId, memoryUnitId, operationId);
            return CreateSchedulingPendingRecoveryResult(httpContext, memoryUnitId, operationId, onErrorCode, confirmed: false);
        }

        if (refused)
        {
            return RefuseResume(onErrorCode);
        }

        if (revision is not { IsValid: true })
        {
            return CreateSchedulingPendingRecoveryResult(httpContext, memoryUnitId, operationId, onErrorCode, confirmed: false);
        }

        // Reconstruct workflow input from the committed intent. Runtime fields are assigned by the scheduler.
        IngestionInput verifiedInput = new()
        {
            TenantId = command.TenantId,
            CaseId = command.CaseId,
            SourceUri = command.SourceUri,
            SourceType = command.SourceType,
            ContentType = command.ContentType,
            IngestedBy = command.IngestedBy,
            ContentBytes = input.ContentBytes,
            PayloadReference = input.PayloadReference,
            Metadata = input.Metadata,
            CausationId = command.CausationId,
            CorrelationId = command.CorrelationId,
            IdempotencyToken = command.IdempotencyToken,
            RefreshExistingSource = command.SourceRevisionNumber.HasValue,
            SourceRevisionNumber = command.SourceRevisionNumber.GetValueOrDefault(),
            ExpectedMemoryUnitId = command.ExpectedMemoryUnitId,
            ReopenSourceVersion = command.ReopenSourceVersion,
        };

        (bool usePreflight, TimeSpan scheduledTtl, TimeSpan pendingTtl) = Preflight(verifiedInput, operationScope, normalizedToken is not null);
        IngestReservationResult? heldReservation = null;
        try
        {
            if (usePreflight)
            {
                IngestReservationResult reservation = await _ingestReservation.TryReservePendingAsync(
                    input.TenantId, input.CaseId, input.SourceUri, operationScope, normalizedToken,
                    memoryUnitId, operationId, pendingTtl, CancellationToken.None).ConfigureAwait(false);
                // Only the owner can promote this pending source lease. A competing resume
                // must not win dispatch and leave ordinary file submissions without a winner.
                if (normalizedToken is null && reservation is { Outcome: IngestReservationOutcome.DuplicateInFlight, IsScheduled: false }
                    && reservation.ExistingInstanceId == memoryUnitId && reservation.OperationId == operationId)
                {
                    return CreateSchedulingPendingRecoveryResult(httpContext, memoryUnitId, operationId, onErrorCode);
                }

                if (reservation.Outcome == IngestReservationOutcome.Reserved)
                {
                    heldReservation = reservation;
                }
            }

            string? generation = _ownershipConfiguration.OwnershipGeneration;
            (string instanceId, bool dispatched) = await _workflowScheduler
                .ScheduleAcceptedAsync(memoryUnitId, verifiedInput, revision, CancellationToken.None, generation)
                .ConfigureAwait(false);
            if (dispatched) { RecordDispatch(input, instanceId, tenantTag, urlLogger); }
            await PromoteHeldReservationAsync(heldReservation, input, operationScope, normalizedToken, instanceId,
                operationId, scheduledTtl).ConfigureAwait(false);
            heldReservation = null;
            return createAcceptedResult(instanceId, operationId);
        }
        catch (InvalidOperationException ex) when (IsTerminalOrIdentityInventoryConflict(ex)
            || IsSourceInventoryOrRefreshConflict(ex) || ex.Message == "source-publication-existing-candidate")
        {
            return RefuseResume(onErrorCode);
        }
        catch (WorkflowPayloadException ex) when (ex.ErrorCode is "PAYLOAD_REFERENCE_MISMATCH"
            or "PAYLOAD_LENGTH_MISMATCH" or "PAYLOAD_HASH_MISMATCH" or "PAYLOAD_TENANT_MISMATCH"
            or "PAYLOAD_MEMORY_UNIT_MISMATCH" or "PAYLOAD_KIND_MISMATCH" or "PAYLOAD_LENGTH_INVALID")
        {
            return RefuseResume(onErrorCode);
        }
        catch (ArgumentException)
        {
            return RefuseResume(onErrorCode);
        }
        catch (Exception ex)
        {
            LogSchedulingPendingRecovery(_logger, ex, input.TenantId, memoryUnitId, operationId);
            return CreateSchedulingPendingRecoveryResult(httpContext, memoryUnitId, operationId, onErrorCode);
        }
        finally
        {
            await ReleaseHeldReservationAsync(heldReservation, input, operationScope, normalizedToken).ConfigureAwait(false);
        }
    }

    private static void RecordDispatch(IngestionInput input, string instanceId, string tenantTag, ILogger? urlLogger)
    {
        TelemetryMetricsRecorder.RecordIngestSuccess(tenantTag);
        if (urlLogger is not null)
        {
            IngestionEndpointLog.LogUrlIngestionScheduled(urlLogger, input.TenantId, input.CaseId, instanceId);
        }
    }

    private async Task ReleaseUndispatchedAsync(string tenant, WorkReservation work)
    {
        try
        {
            await _admission!.ReleaseUndispatchedAsync(tenant, work)
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // The actor persists Releasing before crossing the deployment boundary and
            // reconciles that intent on its next reserve. Preserve the recovery locators.
            LogPendingReleaseFailure(_logger, exception, tenant, work.WorkId);
        }
    }

    [LoggerMessage(9139, LogLevel.Warning, "Pending ingestion quota release needs reconciliation for {TenantId} and {WorkId}")]
    private static partial void LogPendingReleaseFailure(ILogger logger, Exception exception, string tenantId, string workId);

    private (bool Enabled, TimeSpan ScheduledTtl, TimeSpan PendingTtl) Preflight(
        IngestionInput input, string operationScope, bool hasToken)
    {
        TenantEventRoutingOptions routing = _routingOptions.CurrentValue;
        bool enabled = routing.PreflightDedupEnabled && !input.RefreshExistingSource
            && (hasToken || operationScope != IngestionAcceptanceIdentity.OperationIngestUrl);
        TimeSpan scheduledTtl = routing.PreflightDedupTtl < MinLeaseTtl ? MinLeaseTtl : routing.PreflightDedupTtl;
        TimeSpan pendingTtl = scheduledTtl < MaxPendingLeaseTtl ? scheduledTtl : MaxPendingLeaseTtl;
        return (enabled, scheduledTtl, pendingTtl);
    }

    private async Task PromoteHeldReservationAsync(IngestReservationResult? heldReservation, IngestionInput input,
        string operationScope, string? normalizedToken, string instanceId, string operationId, TimeSpan ttl)
    {
        if (heldReservation is not { PendingLeaseValue: { } pendingLease, AcquisitionToken: { } acquisitionToken })
        {
            return;
        }

        bool promoted = await _ingestReservation.PromoteToScheduledAsync(
            input.TenantId, input.CaseId, input.SourceUri, operationScope, normalizedToken, pendingLease, instanceId,
            operationId, acquisitionToken, ttl, CancellationToken.None).ConfigureAwait(false);
        if (!promoted)
        {
            await ReleaseHeldReservationAsync(heldReservation, input, operationScope, normalizedToken).ConfigureAwait(false);
        }
    }

    /// <summary>Returns a scoped refusal for an ineligible or mismatched resume.</summary>
    internal static IResult RefuseResume(Action<string> onErrorCode)
    {
        onErrorCode("INGESTION_RESUME_REFUSED");
        return Results.Conflict(new ErrorResponse(
            "INGESTION_RESUME_REFUSED",
            "The original ingestion could not be resumed for this principal, request, or case and unit state.",
            "Use the original acceptance IDs and exactly matching request within an active tenant and case."));
    }

    private static AcceptMemoryUnitIngestionCommand CreateCommand(
        IngestionInput input, string operationScope, string memoryUnitId, string? normalizedToken)
    {
        (string? payloadSha256, long payloadByteLength) = ResolvePayloadDigest(input);
        string? metadataSha256 = IngestionAcceptanceIdentity.ComputeMetadataSha256(input.Metadata);

        return new AcceptMemoryUnitIngestionCommand(
            input.TenantId,
            input.CaseId,
            memoryUnitId,
            operationScope,
            normalizedToken,
            input.SourceUri,
            input.SourceType,
            input.ContentType,
            input.IngestedBy,
            payloadSha256,
            payloadByteLength,
            input.CausationId,
            input.CorrelationId,
            metadataSha256,
            input.RefreshExistingSource ? input.SourceRevisionNumber : null,
            input.RefreshExistingSource ? input.ExpectedMemoryUnitId : null,
            input.RefreshExistingSource ? input.ReopenSourceVersion : null);
    }

    private async Task ReleaseHeldReservationAsync(
        IngestReservationResult? heldReservation,
        IngestionInput input,
        string operationScope,
        string? normalizedToken)
    {
        if (heldReservation is { PendingLeaseValue: { } pendingLease })
        {
            await _ingestReservation
                .ReleaseOwnedAsync(
                    input.TenantId,
                    input.CaseId,
                    input.SourceUri,
                    operationScope,
                    normalizedToken,
                    pendingLease,
                    CancellationToken.None)
                .ConfigureAwait(false);
        }
    }

    /// <summary>Returns a retryable result with the exact recovery locator.</summary>
    internal static IResult CreateSchedulingPendingRecoveryResult(
        HttpContext httpContext,
        string memoryUnitId,
        string operationId,
        Action<string>? onErrorCode,
        bool confirmed = true)
    {
        onErrorCode?.Invoke("INGESTION_SCHEDULING_PENDING_RECOVERY");
        ErrorResults.SetRetryAfter(httpContext, DefaultRetryAfterSeconds);
        if (!httpContext.Response.HasStarted)
        {
            httpContext.Response.Headers[MemoryUnitIdHeader] = memoryUnitId;
            httpContext.Response.Headers[OperationIdHeader] = operationId;
        }

        return Results.Json(
            new ErrorResponse(
                "INGESTION_SCHEDULING_PENDING_RECOVERY",
                confirmed
                    ? "EventStore durably accepted the ingestion command, but workflow scheduling is pending recovery."
                    : "The original acceptance or its projection revision could not be verified.",
                "After Retry-After, use the matching V1 resume route with both IDs and the original request. If the submission used an idempotency token, retrying that submission with the same token also reconciles scheduling."),
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static (string? Sha256, long ByteLength) ResolvePayloadDigest(IngestionInput input)
    {
        if (input.SourceType == SourceType.Url)
        {
            return (null, 0);
        }

        if (input.PayloadReference is { } reference)
        {
            return (reference.Sha256Hash.ToLowerInvariant(), reference.ByteLength);
        }

        if (input.ContentBytes is { Length: > 0 } bytes)
        {
            return (Convert.ToHexStringLower(SHA256.HashData(bytes)), bytes.LongLength);
        }

        return (null, 0);
    }

    private static bool IsSourceInventoryOrRefreshConflict(InvalidOperationException ex)
        => ex.Message is "source-inventory-admission-closed"
            or "source-refresh-revision-stale"
            or "source-refresh-identity-mismatch"
            or "source-inventory-reopen-rejected"
            or "source-refresh-predecessor-mismatch";

    private static bool IsTerminalOrIdentityInventoryConflict(InvalidOperationException ex)
        => ex.Message is "source-inventory-producer-identity-terminal"
            or "source-inventory-admission-mismatch"
            or "source-inventory-existing-workflow-identity";

    [LoggerMessage(
        EventId = 9135,
        Level = LogLevel.Warning,
        Message = "Ingestion recovery for tenant {TenantId}, unit {MemoryUnitId}, operation {OperationId} could not verify or schedule the workflow.")]
    private static partial void LogSchedulingPendingRecovery(
        ILogger logger,
        Exception exception,
        string tenantId,
        string memoryUnitId,
        string operationId);
}
