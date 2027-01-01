// <copyright file="TenantRegistryService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Tenants;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

using Dapr.Client;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStore.Domain.Results;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Caching;
using Hexalith.Memories.Server.EventStoreIntegration;
using Hexalith.Memories.Server.Serialization;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>Manages the tenant registry using DAPR state store.</summary>
public sealed partial class TenantRegistryService
{
    private const string StoreName = "statestore";
    private const string IndexKey = "tenant-registry-index";
    private const int MaxTenantRegistrationRetries = 3;
    private const int MaxDeletionStartRetries = 3;
    private const int MaxStatusUpdateRetries = 3;
    private static readonly byte[] EmptyTransactionValue = [];

    private readonly DaprClient _daprClient;
    private readonly IMemoriesCommandStore _commandStore;
    private readonly ConcurrentDictionary<string, (TenantRegistryEntry? Entry, DateTimeOffset ExpiresAt)> _statusCache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, long> _statusGenerations = new(StringComparer.Ordinal);
    private readonly ILogger<TenantRegistryService> _logger;
    private readonly IOptions<TenantReadCacheOptions> _cacheOptions;
    private readonly TenantSummaryCache? _summaryCache;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="TenantRegistryService"/> class.</summary>
    /// <param name="daprClient">The DAPR client for state management.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="commandStore">The EventStore command boundary for authoritative tenant lifecycle events.</param>
    public TenantRegistryService(
        DaprClient daprClient,
        ILogger<TenantRegistryService> logger,
        IMemoriesCommandStore? commandStore = null,
        IOptions<TenantReadCacheOptions>? cacheOptions = null,
        TimeProvider? timeProvider = null,
        TenantSummaryCache? summaryCache = null)
    {
        _daprClient = daprClient;
        _commandStore = commandStore ?? new InMemoryMemoriesCommandStore();
        _logger = logger;
        _cacheOptions = cacheOptions ?? Options.Create(new TenantReadCacheOptions());
        _timeProvider = timeProvider ?? TimeProvider.System;
        _summaryCache = summaryCache;
    }

    /// <summary>Projects the exact provisioning attempt committed by EventStore into the tenant registry.</summary>
    internal async Task<TenantRegistryEntry> RegisterOrGetTenantEntryAsync(
        string tenantId,
        string displayName,
        string workflowInstanceId,
        string initiatingPrincipal,
        string initiatingIdentityFingerprint,
        long operatorArtifactRevision,
        string? expectedPreviousProvisioningAttemptId,
        CancellationToken ct,
        IReadOnlyList<string>? grantAppIds = null)
    {
        if (!ProvisioningInitiationEvidence.IsValidOperator(initiatingPrincipal, operatorArtifactRevision)
            || !MemoriesTenantAggregate.IsIdentityFingerprint(initiatingIdentityFingerprint)
            || !MemoriesTenantAggregate.IsCanonicalProvisioningTenant(tenantId)
            || string.IsNullOrWhiteSpace(workflowInstanceId))
        {
            throw new InvalidOperationException("OPERATOR_FORBIDDEN");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        string stateKey = GetTenantStateKey(tenantId);
        for (int attempt = 0; attempt < MaxTenantRegistrationRetries; attempt++)
        {
            (TenantRegistryEntry? existing, string entryEtag) = await GetStoredEntryAndETagAsync(stateKey, ct).ConfigureAwait(false);
            if (existing is not null)
            {
                RequireProvisioningInitializationOwner(existing, tenantId, initiatingPrincipal, initiatingIdentityFingerprint, operatorArtifactRevision,
                    workflowInstanceId, expectedPreviousProvisioningAttemptId, grantAppIds);
            }
            else if (expectedPreviousProvisioningAttemptId is not null)
            {
                throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            TenantProvisioningReceipt? receipt = await _commandStore.CommitTenantLifecycleAsync(
                tenantId,
                new RegisterTenantCommand(tenantId, displayName, now)
                {
                    InitiatingPrincipal = initiatingPrincipal,
                    InitiatingIdentityFingerprint = initiatingIdentityFingerprint,
                    OperatorArtifactRevision = operatorArtifactRevision,
                    ProvisioningAttemptId = workflowInstanceId,
                    ExpectedPreviousProvisioningAttemptId = expectedPreviousProvisioningAttemptId,
                    GrantAppIds = grantAppIds,
                },
                initiatingPrincipal,
                ct).ConfigureAwait(false);
            if (!MatchesProvisioningReceipt(receipt, tenantId, initiatingPrincipal, initiatingIdentityFingerprint,
                    operatorArtifactRevision, workflowInstanceId, TenantStatus.Provisioning, allowProvisioningRetry: false)
                || !TenantProvisioningGrant.Matches(grantAppIds, receipt.GrantAppIds)
                || receipt.DeletionEvidence != existing?.DeletionEvidence
                || receipt.DeletionWorkflowInstanceId != existing?.DeletionWorkflowInstanceId)
            {
                throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
            }

            (List<string>? existingIndex, string indexEtag) = await _daprClient
                .GetStateAndETagAsync<List<string>?>(StoreName, IndexKey, cancellationToken: ct)
                .ConfigureAwait(false);
            List<string> index = NormalizeIndex(existingIndex);
            bool alreadyProjected = existing?.Tenant.Status == TenantStatus.Provisioning;
            bool indexed = index.Contains(tenantId, StringComparer.Ordinal);
            if (alreadyProjected && indexed)
            {
                return existing!;
            }

            // Index repair for the current attempt also carries forward any active mutation or seal.
            TenantRegistryEntry entry = alreadyProjected ? existing! : new(
                existing is not null
                    ? existing.Tenant with { Status = TenantStatus.Provisioning }
                    : new TenantInfo(tenantId, receipt.DisplayName, TenantStatus.Provisioning, receipt.RegisteredAt),
                workflowInstanceId,
                now,
                initiatingPrincipal,
                operatorArtifactRevision)
            {
                ProvisioningAttemptId = workflowInstanceId,
                InitiatingIdentityFingerprint = initiatingIdentityFingerprint,
                DeletionEvidence = receipt.DeletionEvidence,
                DeletionWorkflowInstanceId = receipt.DeletionWorkflowInstanceId,
                AllowProvisioningRetry = false,
                GrantAppIds = receipt.GrantAppIds,
            };
            if (!indexed)
            {
                index.Add(tenantId);
            }

            try
            {
                await _daprClient.ExecuteStateTransactionAsync(
                    StoreName,
                    [
                        CreateUpsertRequest(stateKey, PersistenceModelMapper.ToStored(entry), entryEtag, createOnly: existing is null),
                        CreateUpsertRequest(IndexKey, index, indexEtag, createOnly: existingIndex is null),
                    ],
                    metadata: null!,
                    cancellationToken: ct).ConfigureAwait(false);
            }
            catch (Dapr.DaprException)
            {
                continue;
            }

            LogTenantRegistered(_logger, tenantId, entry.Tenant.DisplayName);
            SetStatusCache(tenantId, entry);
            _summaryCache?.Invalidate(tenantId);
            return entry;
        }

        throw new TenantProvisioningProjectionException("The committed provisioning attempt could not be projected into the tenant registry.");
    }

    /// <summary>Gets the full tenant registry entry by its identifier.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The registry entry, or null if not found.</returns>
    public async Task<TenantRegistryEntry?> GetTenantEntryAsync(string tenantId, CancellationToken ct)
    {
        string stateKey = GetTenantStateKey(tenantId);
        TenantRegistryEntry? entry = await GetStoredEntryAsync(stateKey, ct).ConfigureAwait(false);

        if (entry is null)
        {
            LogTenantNotFound(_logger, tenantId);
        }

        return entry;
    }

    /// <summary>Reads the provisioning owner directly from the strongly consistent registry.</summary>
    internal Task<TenantRegistryEntry?> GetTenantEntryForProvisioningAsync(string tenantId, CancellationToken ct)
        => GetStoredEntryAsync(GetTenantStateKey(tenantId), ct, ConsistencyMode.Strong);

    /// <summary>Gets a tenant by its identifier.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The tenant info, or null if not found.</returns>
    public async Task<TenantInfo?> GetTenantAsync(string tenantId, CancellationToken ct)
    {
        TenantRegistryEntry? entry = await GetTenantEntryAsync(tenantId, ct).ConfigureAwait(false);
        return entry?.Tenant;
    }

    /// <summary>Gets a tenant using the short-lived status-read cache used by hot-path guards.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The tenant info, or null if not found.</returns>
    public async Task<TenantInfo?> GetTenantForStatusGuardAsync(string tenantId, CancellationToken ct)
    {
        TenantRegistryEntry? entry = await GetTenantEntryForStatusGuardAsync(tenantId, ct).ConfigureAwait(false);
        return entry?.Tenant;
    }

    /// <summary>Updates the status of an existing tenant.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="status">The new status.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="workflowInstanceId">The workflow requesting the transition.</param>
    /// <param name="actorId">The initiating operator principal for provisioning.</param>
    /// <param name="isDeletionSchedulingRollback">Whether this restores the status before a failed deletion schedule.</param>
    public async Task UpdateTenantStatusAsync(
        string tenantId,
        TenantStatus status,
        CancellationToken ct,
        string? workflowInstanceId = null,
        string? actorId = null,
        bool isDeletionSchedulingRollback = false)
    {
        string stateKey = GetTenantStateKey(tenantId);
        bool legacyCommandAccepted = false;
        for (int attempt = 0; attempt < MaxStatusUpdateRetries; attempt++)
        {
            (TenantRegistryEntry? entry, string etag) = await GetStoredEntryAndETagAsync(
                stateKey, ct, actorId is null ? null : ConsistencyMode.Strong).ConfigureAwait(false);

            if (entry is null)
            {
                LogTenantNotFound(_logger, tenantId);
                throw new InvalidOperationException($"Tenant '{tenantId}' not found in registry.");
            }

            ThrowIfDeletingClaimWouldBeClobbered(tenantId, status, workflowInstanceId, entry);
            DateTimeOffset now = DateTimeOffset.UtcNow;
            string commandActor = actorId ?? workflowInstanceId ?? "system";
            UpdateTenantLifecycleStatusCommand command = new(tenantId, status, now);
            bool? allowProvisioningRetry = entry.AllowProvisioningRetry;
            string? deletionOwner = entry.DeletionWorkflowInstanceId;
            if (entry.ProvisioningAttemptId is not null)
            {
                bool replaysDeletionTerminal = entry.Tenant.Status == status && deletionOwner == workflowInstanceId;
                if (actorId is null && (status == TenantStatus.Deleting || entry.Tenant.Status == TenantStatus.Deleting || replaysDeletionTerminal))
                {
                    if (entry.Tenant.Status == TenantStatus.Provisioning || status == TenantStatus.Provisioning
                        || string.IsNullOrWhiteSpace(workflowInstanceId)
                        || (entry.Tenant.Status == TenantStatus.Deleting && deletionOwner != workflowInstanceId))
                    {
                        throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
                    }

                    command = command with
                    {
                        DeletionEvidence = entry.DeletionEvidence,
                        ExpectedDeletionSourceStatus = status == TenantStatus.Deleting ? entry.Tenant.Status : TenantStatus.Deleting,
                        DeletionWorkflowInstanceId = workflowInstanceId,
                        ExpectedDeletionWorkflowInstanceId = deletionOwner,
                        IsDeletionSchedulingRollback = isDeletionSchedulingRollback,
                    };
                    deletionOwner = workflowInstanceId;
                    if (status == TenantStatus.Failed && !isDeletionSchedulingRollback)
                    {
                        allowProvisioningRetry = false;
                    }
                }
                else
                {
                    RequireProvisioningStatusOwner(entry, tenantId, status, workflowInstanceId, actorId);
                    RequireProvisioningGrantForStatus(entry, status);
                    if (entry.Tenant.Status == TenantStatus.Provisioning && entry.ProvisioningTerminalSeal is null)
                    {
                        TenantRegistryEntry pendingEntry = entry with { ProvisioningTerminalSeal = status };
                        if (!await TryWriteProvisioningRowAsync(stateKey, pendingEntry, etag, ct).ConfigureAwait(false))
                        {
                            continue;
                        }

                        // The intent closes admission, while an admitted invocation can still release its token.
                        (entry, etag) = await GetStoredEntryAndETagAsync(stateKey, ct, ConsistencyMode.Strong).ConfigureAwait(false);
                        if (entry is null)
                        {
                            throw new TenantProvisioningProjectionException("The pending provisioning row could not be read.");
                        }

                        RequireProvisioningStatusOwner(entry, tenantId, status, workflowInstanceId, actorId);
                        RequireProvisioningGrantForStatus(entry, status);
                        if (entry.Tenant.Status == TenantStatus.Provisioning && entry.ProvisioningTerminalSeal != status)
                        {
                            throw new TenantProvisioningProjectionException("The provisioning terminal seal could not be confirmed.");
                        }
                    }

                    RequireResolvedProvisioningMutation(entry);
                    command = command with { InitiatingPrincipal = actorId };
                    allowProvisioningRetry = MemoriesTenantAggregate.IsFailedProvisioning(status);
                }

                TenantProvisioningReceipt? receipt = await CommitBoundStatusAsync(
                    entry, command, commandActor, allowProvisioningRetry, ct).ConfigureAwait(false);
                if (receipt is null || receipt.DeletionWorkflowInstanceId != deletionOwner)
                {
                    throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
                }
            }
            else if (actorId is not null || entry.InitiatingPrincipal is not null
                || status == TenantStatus.Provisioning || entry.Tenant.Status == TenantStatus.Provisioning)
            {
                throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
            }
            else if (!legacyCommandAccepted)
            {
                await _commandStore.AcceptAsync(tenantId, command, commandActor, ct).ConfigureAwait(false);
                legacyCommandAccepted = true;
            }

            if (entry.Tenant.Status == status && entry.ProvisioningAttemptId is not null)
            {
                return;
            }

            TenantRegistryEntry updatedEntry = entry with
            {
                Tenant = entry.Tenant with { Status = status },
                LastUpdated = now,
                WorkflowInstanceId = ResolveWorkflowInstanceId(status, workflowInstanceId, entry.WorkflowInstanceId),
                AllowProvisioningRetry = allowProvisioningRetry,
                DeletionWorkflowInstanceId = deletionOwner,
                ProvisioningCompensationStarted = null,
                ProvisioningTerminalSeal = null,
            };
            bool saved = entry.ProvisioningTerminalSeal is not null
                ? await TryWriteProvisioningRowAsync(stateKey, updatedEntry, etag, ct).ConfigureAwait(false)
                : await _daprClient.TrySaveStateAsync(
                    StoreName, stateKey, PersistenceModelMapper.ToStored(updatedEntry), etag, cancellationToken: ct)
                    .ConfigureAwait(false);

            if (saved)
            {
                LogTenantStatusUpdated(_logger, tenantId, status);
                SetStatusCache(tenantId, updatedEntry);
                _summaryCache?.Invalidate(tenantId);
                return;
            }
        }

        string message = $"Failed to update tenant '{tenantId}' status to {status} after {MaxStatusUpdateRetries} attempts due to concurrent registry updates.";
        if (actorId is not null)
        {
            throw new TenantProvisioningProjectionException(message);
        }

        throw new InvalidOperationException(message);
    }

    /// <summary>Claims deletion and identifies the caller responsible for scheduling the committed workflow.</summary>
    internal async Task<(TenantRegistryEntry? Entry, TenantStatus? ProjectedFromStatus)> ClaimTenantDeletionAsync(
        TenantLifecycleAuthority authority,
        string workflowInstanceId,
        bool allowRetryFromDeleting,
        string? expectedWorkflowInstanceId,
        CancellationToken ct)
    {
        string tenantId = authority.TenantId;
        if (!IsDeletionWorkflowForTenant(tenantId, workflowInstanceId))
        {
            throw new ArgumentException("Workflow tenant mismatch.", nameof(workflowInstanceId));
        }

        string stateKey = GetTenantStateKey(tenantId);
        string legacyCallerToken = Guid.NewGuid().ToString("N");
        bool legacyCommandAccepted = false;
        bool legacyAcceptAttempted = false;
        bool legacyReservedByThisCall = false;
        bool legacyReservationAttempted = false;
        bool legacyOwnershipAttempted = false;
        for (int attempt = 0; attempt < MaxDeletionStartRetries; attempt++)
        {
            (TenantRegistryEntry? existing, string etag) = await GetStoredEntryAndETagAsync(stateKey, ct).ConfigureAwait(false);

            if (existing is null)
            {
                LogTenantNotFound(_logger, tenantId);
                return (null, null);
            }

            if (!authority.IsFresh())
            {
                if (legacyReservedByThisCall
                    && !legacyAcceptAttempted
                    && existing.ProvisioningAttemptId is null
                    && existing.Tenant.Status != TenantStatus.Deleting
                    && existing.WorkflowInstanceId is null
                    && existing.DeletionEvidence == authority.DeletionEvidence
                    && string.Equals(existing.LegacyDeletionReservationOwner, legacyCallerToken, StringComparison.Ordinal)
                    && string.Equals(existing.LegacyDeletionSubmissionOwner, legacyCallerToken, StringComparison.Ordinal)
                    && !string.IsNullOrEmpty(etag))
                {
                    _ = await TryWriteProvisioningRowAsync(
                        stateKey,
                        existing with
                        {
                            DeletionEvidence = null,
                            LegacyDeletionReservationOwner = null,
                            LegacyDeletionSubmissionOwner = null,
                        },
                        etag,
                        ct).ConfigureAwait(false);
                }

                return (existing, null);
            }

            if (!authority.CanClaim(existing))
            {
                return (existing, null);
            }

            if (existing.Tenant.Status == TenantStatus.Provisioning)
            {
                return (existing, null);
            }

            if (existing.Tenant.Status == TenantStatus.Deleting && !allowRetryFromDeleting)
            {
                return (existing, null);
            }

            if (existing.Tenant.Status == TenantStatus.Deleting
                && allowRetryFromDeleting
                && !string.Equals(existing.WorkflowInstanceId, expectedWorkflowInstanceId, StringComparison.Ordinal))
            {
                return (existing, null);
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            string committedOwner = workflowInstanceId;
            TenantDeletionEvidence evidence = existing.DeletionEvidence ?? authority.DeletionEvidence;
            UpdateTenantLifecycleStatusCommand command = new(tenantId, TenantStatus.Deleting, now)
            {
                DeletionEvidence = evidence,
            };
            if (existing.ProvisioningAttemptId is not null)
            {
                command = command with
                {
                    ExpectedDeletionSourceStatus = existing.Tenant.Status,
                    DeletionWorkflowInstanceId = workflowInstanceId,
                    ExpectedDeletionWorkflowInstanceId = existing.DeletionWorkflowInstanceId,
                };
                TenantProvisioningReceipt? receipt = await CommitBoundStatusAsync(
                    existing, command, workflowInstanceId, existing.AllowProvisioningRetry, ct).ConfigureAwait(false);
                if (receipt?.DeletionWorkflowInstanceId is not { } actualOwner
                    || receipt.DeletionEvidence is not { } committed
                    || !MemoriesTenantAggregate.IsDeletionEvidenceValid(tenantId, committed)
                    || !MemoriesTenantAggregate.SameDeletionOperator(evidence, committed)
                    || (existing.DeletionEvidence is not null && existing.DeletionEvidence != committed)
                    || !IsDeletionWorkflowForTenant(tenantId, actualOwner)
                    || actualOwner == existing.DeletionWorkflowInstanceId)
                {
                    // The local snapshot can predate an authoritative lifecycle transition.
                    await Task.Delay(TimeSpan.FromMilliseconds(50), ct).ConfigureAwait(false);
                    continue;
                }

                committedOwner = actualOwner;
                evidence = committed;
            }
            else if (existing.DeletionEvidence is null)
            {
                // Older streams have no claim receipt. Reserve the operator and exclusive submission
                // ownership with the row ETag before submitting a command so concurrent callers cannot
                // bind different identities or clear a reservation taken by another submitter.
                bool reserved = await TryWriteProvisioningRowAsync(
                    stateKey,
                    existing with
                    {
                        DeletionEvidence = evidence,
                        LegacyDeletionReservationOwner = legacyCallerToken,
                        LegacyDeletionSubmissionOwner = legacyCallerToken,
                    },
                    etag,
                    ct).ConfigureAwait(false);
                legacyReservedByThisCall = reserved;
                if (!legacyReservationAttempted)
                {
                    // Do not consume a CAS retry slot on the initial reservation step.
                    legacyReservationAttempted = true;
                    attempt--;
                }

                // Re-read the winning reservation and its new ETag even if another caller won.
                continue;
            }
            else if (!legacyCommandAccepted
                && existing.Tenant.Status != TenantStatus.Deleting
                && !string.Equals(existing.LegacyDeletionSubmissionOwner, legacyCallerToken, StringComparison.Ordinal))
            {
                // Another caller created or previously claimed this reservation. Persist exclusive
                // submission ownership and revoke the creator's cleanup proof before submitting.
                legacyReservedByThisCall = false;
                _ = await TryWriteProvisioningRowAsync(
                    stateKey,
                    existing with
                    {
                        LegacyDeletionReservationOwner = null,
                        LegacyDeletionSubmissionOwner = legacyCallerToken,
                    },
                    etag,
                    ct).ConfigureAwait(false);
                if (!legacyOwnershipAttempted)
                {
                    legacyOwnershipAttempted = true;
                    attempt--;
                }

                continue;
            }
            else if (!legacyCommandAccepted)
            {
                legacyAcceptAttempted = true;
                await _commandStore.AcceptAsync(tenantId, command, workflowInstanceId, ct).ConfigureAwait(false);
                legacyCommandAccepted = true;
            }

            if (!authority.IsFresh())
            {
                return (existing, null);
            }

            TenantRegistryEntry updated = existing with
            {
                LastUpdated = now,
                Tenant = existing.Tenant with { Status = TenantStatus.Deleting },
                WorkflowInstanceId = committedOwner,
                DeletionEvidence = evidence,
                DeletionWorkflowInstanceId = existing.ProvisioningAttemptId is null
                    ? existing.DeletionWorkflowInstanceId
                    : committedOwner,
                LegacyDeletionReservationOwner = null,
                LegacyDeletionSubmissionOwner = null,
            };

            bool saved = await _daprClient
                .TrySaveStateAsync(StoreName, stateKey, PersistenceModelMapper.ToStored(updated), etag, cancellationToken: ct)
                .ConfigureAwait(false);

            if (saved)
            {
                LogTenantStatusUpdated(_logger, tenantId, TenantStatus.Deleting);
                SetStatusCache(tenantId, updated);
                _summaryCache?.Invalidate(tenantId);
                return (updated, existing.Tenant.Status);
            }
        }

        TenantRegistryEntry? current = await GetStoredEntryAsync(stateKey, ct).ConfigureAwait(false);
        SetStatusCache(tenantId, current);
        _summaryCache?.Invalidate(tenantId);
        return (current, null);
    }

    /// <summary>Lists candidate IDs without reading any tenant row. The index grants no authority.</summary>
    internal async Task<IReadOnlyList<string>> ListCandidateIdsAsync(CancellationToken ct)
        => NormalizeIndex(await _daprClient.GetStateAsync<List<string>?>(StoreName, IndexKey, cancellationToken: ct).ConfigureAwait(false));

    /// <summary>Lists all registered tenants.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A list of all registered tenants.</returns>
    public async Task<IReadOnlyList<TenantInfo>> ListTenantsAsync(CancellationToken ct)
    {
        // Internal callers legitimately need every tenant; this uses a dedicated unbounded path rather
        // than an int.MaxValue sentinel so the public HTTP path can never bypass the page-size clamp
        // (Story 24.2 review P1).
        TenantListPage page = await ListTenantsPageCoreAsync(0, limit: null, unbounded: true, ct).ConfigureAwait(false);
        return page.Tenants;
    }

    /// <summary>Lists a bounded page of registered tenants.</summary>
    /// <param name="offset">Requested offset.</param>
    /// <param name="limit">Requested limit.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The bounded tenant-list page.</returns>
    public Task<TenantListPage> ListTenantsPageAsync(int offset, int? limit, CancellationToken ct)
        => ListTenantsPageCoreAsync(offset, limit, unbounded: false, ct);

    private async Task<TenantListPage> ListTenantsPageCoreAsync(int offset, int? limit, bool unbounded, CancellationToken ct)
    {
        List<string>? index = await _daprClient.GetStateAsync<List<string>?>(StoreName, IndexKey, cancellationToken: ct).ConfigureAwait(false);
        List<string> normalizedIndex = NormalizeIndex(index);
        int totalCount = normalizedIndex.Count;
        int clampedOffset = Math.Max(offset, 0);

        // The public path always clamps to the safe maximum; only the internal unbounded path returns all.
        int clampedLimit = unbounded
            ? totalCount
            : Math.Clamp(limit.GetValueOrDefault(_cacheOptions.Value.GetDefaultTenantListLimit()), 1, _cacheOptions.Value.GetMaxTenantListLimit());

        if (totalCount == 0 || clampedOffset >= totalCount)
        {
            return new TenantListPage([], totalCount, clampedOffset, clampedLimit, HasMore: false);
        }

        IEnumerable<string> pageIds = normalizedIndex
            .Skip(clampedOffset)
            .Take(clampedLimit);

        List<TenantInfo> tenants = [];
        foreach (string tenantId in pageIds)
        {
            ct.ThrowIfCancellationRequested();
            TenantRegistryEntry? entry = await GetTenantEntryAsync(tenantId, ct).ConfigureAwait(false);
            if (entry is not null)
            {
                tenants.Add(entry.Tenant);
            }
        }

        // Overflow-free: clampedOffset < totalCount here (guarded above), so the subtraction is positive.
        bool hasMore = totalCount - clampedOffset > clampedLimit;
        return new TenantListPage(tenants, totalCount, clampedOffset, clampedLimit, hasMore);
    }

    /// <summary>
    /// Updates the display name of an existing tenant (Story 5.5 AC3 / FR42).
    /// Uses the ETag CAS retry pattern (mirrors <see cref="RegisterOrGetTenantEntryAsync"/>) and
    /// emits an <see cref="LogLevel.Information"/> operational-log event with the pinned field
    /// names (<c>tenantId</c>, <c>field</c>, <c>oldValue</c>, <c>newValue</c>, <c>actor</c>,
    /// <c>occurredAt</c>, <c>durationMs</c>) so migration to a Phase 2 audit store is a one-for-one
    /// remap (Amendment J).
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="actor">Attribution for the caller (MVP: <c>"operator@{remoteIp}"</c> per Amendment R; Phase 1.5 replaces with authenticated principal).</param>
    /// <param name="displayName">The new display name (already validated at the endpoint boundary).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The updated tenant info.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the tenant does not exist, or ETag CAS fails after the retry budget.</exception>
    public async Task<TenantInfo> UpdateTenantDisplayNameAsync(
        string tenantId,
        string actor,
        string displayName,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        string stateKey = GetTenantStateKey(tenantId);
        long startTimestamp = Stopwatch.GetTimestamp();
        DateTimeOffset occurredAt = DateTimeOffset.UtcNow;

        for (int attempt = 0; attempt < MaxTenantRegistrationRetries; attempt++)
        {
            (TenantRegistryEntry? existing, string etag) = await GetStoredEntryAndETagAsync(stateKey, ct).ConfigureAwait(false);

            if (existing is null)
            {
                LogTenantNotFound(_logger, tenantId);
                throw new InvalidOperationException($"Tenant '{tenantId}' not found in registry.");
            }

            if (existing.Tenant.Status != TenantStatus.Active)
            {
                SetStatusCache(tenantId, existing);
                _summaryCache?.Invalidate(tenantId);
                throw new InvalidOperationException($"Tenant '{tenantId}' is not active.");
            }

            string oldValue = existing.Tenant.DisplayName;
            if (string.Equals(oldValue, displayName, StringComparison.Ordinal))
            {
                // No-op at value level, but still emit a log entry (observability over silence).
                LogTenantFieldUpdated(
                    _logger,
                    tenantId,
                    "displayName",
                    oldValue,
                    displayName,
                    actor,
                    occurredAt,
                    (long)Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds);
                SetStatusCache(tenantId, existing);
                return existing.Tenant;
            }

            TenantRegistryEntry updated = existing with
            {
                Tenant = existing.Tenant with { DisplayName = displayName },
                LastUpdated = occurredAt,
            };
            bool saved = await _daprClient
                .TrySaveStateAsync(StoreName, stateKey, PersistenceModelMapper.ToStored(updated), etag, cancellationToken: ct)
                .ConfigureAwait(false);

            if (saved)
            {
                LogTenantFieldUpdated(
                    _logger,
                    tenantId,
                    "displayName",
                    oldValue,
                    displayName,
                    actor,
                    occurredAt,
                    (long)Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds);
                SetStatusCache(tenantId, updated);
                _summaryCache?.Invalidate(tenantId);
                return updated.Tenant;
            }
        }

        throw new InvalidOperationException(
            $"Failed to update tenant '{tenantId}' display name after {MaxTenantRegistrationRetries} attempts due to concurrent updates.");
    }

    /// <summary>Checks whether a tenant exists in the registry.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True if the tenant exists.</returns>
    public async Task<bool> TenantExistsAsync(string tenantId, CancellationToken ct)
    {
        TenantRegistryEntry? entry = await GetStoredEntryAsync(GetTenantStateKey(tenantId), ct).ConfigureAwait(false);
        return entry is not null;
    }

    /// <summary>Returns whether a strongly read registry entry matches an exact deletion claim.</summary>
    internal static bool MatchesDeletionClaim(TenantRegistryEntry? entry, string instanceId, TenantDeletionInput input)
        => entry is not null && entry.Tenant.Id == input.TenantId && entry.Tenant.Status == TenantStatus.Deleting
            && entry.WorkflowInstanceId == instanceId && entry.DeletionEvidence == input.InitiationEvidence
            && (entry.ProvisioningAttemptId is null || entry.DeletionWorkflowInstanceId == instanceId);

    /// <summary>Checks an exact deletion claim against a strongly read registry entry.</summary>
    internal static TenantInfo RequireDeletionClaim(TenantRegistryEntry? entry, string instanceId, TenantDeletionInput input)
        => MatchesDeletionClaim(entry, instanceId, input)
            ? entry!.Tenant
            : throw new InvalidOperationException("Deletion authority mismatch.");

    /// <summary>Removes a tenant from the registry and index.</summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    public Task RemoveTenantAsync(string tenantId, CancellationToken ct)
        => RemoveTenantAsync(tenantId, ct, null);

    /// <summary>Rechecks the claim on each ETag retry. A completed removal can be acknowledged again.</summary>
    internal async Task RemoveTenantAsync(string tenantId, CancellationToken ct, TenantDeletionInput? deletion)
    {
        string stateKey = GetTenantStateKey(tenantId);
        for (int attempt = 0; attempt < MaxTenantRegistrationRetries; attempt++)
        {
            (TenantRegistryEntry? existing, string entryEtag) = await GetStoredEntryAndETagAsync(
                stateKey, ct, deletion is null ? null : ConsistencyMode.Strong).ConfigureAwait(false);
            if (deletion is not null && existing is not null)
            {
                RequireDeletionClaim(existing, deletion.WorkflowInstanceId!, deletion);
            }

            if (existing is { Tenant.Status: TenantStatus.Provisioning, ProvisioningAttemptId: not null })
            {
                throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
            }

            (List<string>? existingIndex, string indexEtag) = await _daprClient
                .GetStateAndETagAsync<List<string>?>(StoreName, IndexKey, cancellationToken: ct)
                .ConfigureAwait(false);

            List<string> index = NormalizeIndex(existingIndex);
            bool removedFromIndex = index.Remove(tenantId);
            if (existing is null && !removedFromIndex)
            {
                SetStatusCache(tenantId, null);
                _summaryCache?.Invalidate(tenantId);
                return;
            }

            List<StateTransactionRequest> operations = [];
            if (existing is not null)
            {
                operations.Add(CreateDeleteRequest(stateKey, entryEtag));
            }

            operations.Add(CreateUpsertRequest(IndexKey, index, indexEtag));

            try
            {
                await _daprClient.ExecuteStateTransactionAsync(
                        StoreName,
                        operations,
                        metadata: null!,
                        cancellationToken: ct)
                    .ConfigureAwait(false);
                SetStatusCache(tenantId, null);
                _summaryCache?.Invalidate(tenantId);
                return;
            }
            catch (Dapr.DaprException)
            {
                continue;
            }
        }

        TenantRegistryEntry? current = await GetStoredEntryAsync(stateKey, ct).ConfigureAwait(false);
        List<string>? currentIndex = await _daprClient
            .GetStateAsync<List<string>?>(StoreName, IndexKey, cancellationToken: ct)
            .ConfigureAwait(false);

        if (current is null && currentIndex?.Contains(tenantId, StringComparer.Ordinal) != true)
        {
            SetStatusCache(tenantId, null);
            _summaryCache?.Invalidate(tenantId);
            return;
        }

        throw new InvalidOperationException(
            $"Failed to remove tenant '{tenantId}' from registry after {MaxTenantRegistrationRetries} attempts due to concurrent registry transaction conflicts.");
    }

    private static string GetTenantStateKey(string tenantId)
        => $"tenant-registry-{tenantId}";

    private async Task<TenantRegistryEntry?> GetStoredEntryAsync(
        string stateKey, CancellationToken cancellationToken, ConsistencyMode? consistencyMode = null)
    {
        StoredTenantRegistryEntry? stored = await _daprClient
            .GetStateAsync<StoredTenantRegistryEntry?>(StoreName, stateKey, consistencyMode, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return stored is null ? null : PersistenceModelMapper.ToContract(stored);
    }

    private async Task<(TenantRegistryEntry? Entry, string Etag)> GetStoredEntryAndETagAsync(
        string stateKey,
        CancellationToken cancellationToken,
        ConsistencyMode? consistencyMode = null)
    {
        (StoredTenantRegistryEntry? stored, string etag) = await _daprClient
            .GetStateAndETagAsync<StoredTenantRegistryEntry?>(StoreName, stateKey, consistencyMode, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return (stored is null ? null : PersistenceModelMapper.ToContract(stored), etag);
    }

    private static List<string> NormalizeIndex(List<string>? index)
        => index is null ? [] : [.. index.Distinct(StringComparer.Ordinal)];

    private async Task<TenantRegistryEntry?> GetTenantEntryForStatusGuardAsync(string tenantId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (_statusCache.TryGetValue(tenantId, out (TenantRegistryEntry? Entry, DateTimeOffset ExpiresAt) entry) &&
            entry.ExpiresAt > now)
        {
            return entry.Entry;
        }

        // Capture the invalidation generation before the store read so a mutation (register, status
        // change, deletion, display-name update, removal) that runs while we fetch cannot be clobbered
        // by this read-through populate — which would re-hide a just-created tenant or serve a stale
        // status past the write (Story 24.2 review P2 / AC1).
        long generation = GetStatusGeneration(tenantId);
        TenantRegistryEntry? fresh = await GetTenantEntryAsync(tenantId, ct).ConfigureAwait(false);
        StoreStatusCacheIfCurrent(tenantId, fresh, generation);
        return fresh;
    }

    /// <summary>Authoritative status-cache write from a mutation path.</summary>
    private void SetStatusCache(string tenantId, TenantRegistryEntry? entry)
    {
        // Bump the generation so a concurrent in-flight read cannot re-cache a stale value on top of
        // this fresh, just-written one.
        _statusGenerations.AddOrUpdate(tenantId, 1L, static (_, current) => current + 1L);
        StoreStatusEntry(tenantId, entry);
    }

    /// <summary>Read-through populate that yields to any mutation that raced with the store read.</summary>
    private void StoreStatusCacheIfCurrent(string tenantId, TenantRegistryEntry? entry, long expectedGeneration)
    {
        if (GetStatusGeneration(tenantId) != expectedGeneration)
        {
            return;
        }

        StoreStatusEntry(tenantId, entry);
    }

    private void StoreStatusEntry(string tenantId, TenantRegistryEntry? entry)
    {
        TimeSpan ttl = entry is null
            ? _cacheOptions.Value.GetMissingTenantStatusTtl()
            : _cacheOptions.Value.GetTenantStatusTtl();
        DateTimeOffset now = _timeProvider.GetUtcNow();
        BoundedCache.PruneIfNeeded(_statusCache, _cacheOptions.Value.GetMaxCacheEntries(), now, static e => e.ExpiresAt);
        _statusCache[tenantId] = (entry, now + ttl);
    }

    private long GetStatusGeneration(string tenantId)
        => _statusGenerations.TryGetValue(tenantId, out long generation) ? generation : 0L;

    private static StateTransactionRequest CreateUpsertRequest<T>(string key, T value, string etag, bool createOnly = false)
        => new(
            key,
            JsonSerializer.SerializeToUtf8Bytes(value, MemoriesPersistenceJsonContext.Options),
            StateOperationType.Upsert,
            etag,
            metadata: null!,
            options: createOnly || !string.IsNullOrEmpty(etag) ? new StateOptions { Concurrency = ConcurrencyMode.FirstWrite } : null!);

    private static StateTransactionRequest CreateDeleteRequest(string key, string etag)
        => new(
            key,
            EmptyTransactionValue,
            StateOperationType.Delete,
            etag,
            metadata: null!,
            options: new StateOptions { Concurrency = ConcurrencyMode.FirstWrite });

    private static string? ResolveWorkflowInstanceId(
        TenantStatus status,
        string? requestedWorkflowInstanceId,
        string? currentWorkflowInstanceId)
        => status switch
        {
            TenantStatus.Provisioning or TenantStatus.Deleting => requestedWorkflowInstanceId ?? currentWorkflowInstanceId,
            _ => null,
        };

    private static void RequireProvisioningInitializationOwner(
        TenantRegistryEntry entry,
        string tenantId,
        string principal,
        string identityFingerprint,
        long revision,
        string attemptId,
        string? expectedPredecessor,
        IReadOnlyList<string>? grantAppIds)
    {
        if (entry.Tenant.Id != tenantId)
        {
            throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
        }

        bool replaysCurrent = OwnsProvisioningAttempt(entry, tenantId, attemptId);
        bool isRetryable = MemoriesTenantAggregate.IsFailedProvisioning(entry.Tenant.Status)
            && entry.AllowProvisioningRetry == true;
        if (!replaysCurrent && !isRetryable)
        {
            throw new InvalidOperationException("TENANT_ALREADY_EXISTS");
        }

        if (entry.InitiatingPrincipal != principal
            || entry.InitiatingIdentityFingerprint != identityFingerprint
            || entry.OperatorArtifactRevision != revision
            || !TenantProvisioningGrant.Matches(entry.GrantAppIds, grantAppIds)
            || string.IsNullOrWhiteSpace(entry.ProvisioningAttemptId))
        {
            throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
        }

        bool replacesFailure = isRetryable
            && entry.ProvisioningAttemptId == expectedPredecessor
            && entry.ProvisioningAttemptId != attemptId
            && entry.ProvisioningMutationToken is null
            && entry.ProvisioningTerminalSeal is null
            && entry.MaterializedGrantAppIds is null;
        if (!replaysCurrent && !replacesFailure)
        {
            throw new InvalidOperationException("TENANT_ALREADY_EXISTS");
        }
    }

    private static void RequireProvisioningStatusOwner(
        TenantRegistryEntry entry, string tenantId, TenantStatus status, string? workflowInstanceId, string? actorId)
    {
        if (entry.Tenant.Id != tenantId
            || string.IsNullOrWhiteSpace(actorId)
            || entry.InitiatingPrincipal != actorId
            || entry.ProvisioningAttemptId != workflowInstanceId
            || (status != TenantStatus.Active && !MemoriesTenantAggregate.IsFailedProvisioning(status))
            || (entry.Tenant.Status == TenantStatus.Provisioning
                ? entry.WorkflowInstanceId != workflowInstanceId
                    || (entry.ProvisioningTerminalSeal is { } seal && seal != status)
                : entry.Tenant.Status != status))
        {
            throw new InvalidOperationException("PROVISIONING_IDENTITY_MISMATCH");
        }
    }

    private async Task<TenantProvisioningReceipt?> CommitBoundStatusAsync(
        TenantRegistryEntry entry, UpdateTenantLifecycleStatusCommand command, string actorId,
        bool? allowProvisioningRetry, CancellationToken ct)
    {
        TenantProvisioningReceipt? receipt = await _commandStore.CommitTenantLifecycleAsync(
            command.TenantId,
            command with
            {
                InitiatingIdentityFingerprint = entry.InitiatingIdentityFingerprint,
                OperatorArtifactRevision = entry.OperatorArtifactRevision,
                ProvisioningAttemptId = entry.ProvisioningAttemptId,
                GrantAppIds = entry.GrantAppIds,
            },
            actorId,
            ct).ConfigureAwait(false);
        return MatchesProvisioningReceipt(
            receipt, command.TenantId, entry.InitiatingPrincipal, entry.InitiatingIdentityFingerprint,
            entry.OperatorArtifactRevision, entry.ProvisioningAttemptId, command.Status, allowProvisioningRetry)
            && TenantProvisioningGrant.Matches(entry.GrantAppIds, receipt.GrantAppIds)
            ? receipt
            : null;
    }

    private static bool MatchesProvisioningReceipt(
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] TenantProvisioningReceipt? receipt,
        string tenantId,
        string? principal,
        string? identityFingerprint,
        long? revision,
        string? attemptId,
        TenantStatus status,
        bool? allowProvisioningRetry)
        => receipt?.Matches(tenantId, principal, revision, attemptId, status) == true
            && receipt.InitiatingIdentityFingerprint == identityFingerprint
            && receipt.AllowProvisioningRetry == allowProvisioningRetry.GetValueOrDefault();

    /// <summary>Checks the exact tenant segment and single attempt suffix.</summary>
    internal static bool IsDeletionWorkflowForTenant(string tenantId, string workflowInstanceId)
    {
        string prefix = $"delete-{tenantId}-";
        return workflowInstanceId.StartsWith(prefix, StringComparison.Ordinal)
            && workflowInstanceId.Length > prefix.Length
            && workflowInstanceId.LastIndexOf('-') == prefix.Length - 1;
    }

    private static void ThrowIfDeletingClaimWouldBeClobbered(
        string tenantId,
        TenantStatus requestedStatus,
        string? requestedWorkflowInstanceId,
        TenantRegistryEntry current)
    {
        if (current.Tenant.Status != TenantStatus.Deleting || requestedStatus == TenantStatus.Deleting)
        {
            return;
        }

        if (string.Equals(current.WorkflowInstanceId, requestedWorkflowInstanceId, StringComparison.Ordinal))
        {
            return;
        }

        throw new InvalidOperationException(
            $"Tenant '{tenantId}' is owned by deletion workflow '{current.WorkflowInstanceId}' and cannot be overwritten by workflow '{requestedWorkflowInstanceId ?? "system"}'.");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Tenant '{TenantId}' registered with display name '{DisplayName}'")]
    private static partial void LogTenantRegistered(ILogger logger, string tenantId, string displayName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Tenant '{TenantId}' status updated to {Status}")]
    private static partial void LogTenantStatusUpdated(ILogger logger, string tenantId, TenantStatus status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Tenant '{TenantId}' not found in registry")]
    private static partial void LogTenantNotFound(ILogger logger, string tenantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Tenant '{TenantId}' already exists in registry")]
    private static partial void LogTenantAlreadyExists(ILogger logger, string tenantId);

    // Story 5.5 AC3 / FR42: operational log for tenant field updates. Field names are pinned
    // to the anticipated Phase 2 audit event contract so migration is a one-to-one remap.
    [LoggerMessage(EventId = 5501, Level = LogLevel.Information,
        Message = "Tenant operational log: {TenantId} field={Field} oldValue={OldValue} newValue={NewValue} actor={Actor} occurredAt={OccurredAt:o} durationMs={DurationMs}")]
    private static partial void LogTenantFieldUpdated(
        ILogger logger,
        string tenantId,
        string field,
        string oldValue,
        string newValue,
        string actor,
        DateTimeOffset occurredAt,
        long durationMs);
}
