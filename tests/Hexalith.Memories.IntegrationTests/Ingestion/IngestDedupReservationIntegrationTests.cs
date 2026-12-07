// <copyright file="IngestDedupReservationIntegrationTests.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.IntegrationTests.Ingestion;

using System.Text;

using Hexalith.EventStore.Client.Queries;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.IntegrationTests.Fixtures;
using Hexalith.Memories.Server.Activities.Ingestion;
using Hexalith.Memories.Server.Ingestion;
using Hexalith.Memories.TestHelpers.Factories;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;

using Shouldly;

using StackExchange.Redis;

/// <summary>
/// Story 18.4 (AC3) / MEM-4 / DW-18 -- the production-backed real-Redis authority for the REST-ingress
/// dedup reservation: a two-thread <c>SET ... NX</c> race against a live Redis Stack container plus the
/// <c>IngestDedupReservation.ReleaseAsync</c> deletion-scope proof. The substitute-based deterministic
/// coverage (including the fail-open path of ADR 9.1-B) stays in <c>IngestDedupReservationTests</c>.
/// </summary>
[Collection("RedisStack")]
[Trait("Category", "Integration")]
public sealed class IngestDedupReservationIntegrationTests
{
    /// <summary>Rounds of the two-contender race. A single round can be won by a non-atomic
    /// check-then-set implementation whenever the two calls happen not to overlap, so the race is
    /// repeated over fresh identities until a lost-update regression is forced to surface.</summary>
    private const int RaceRounds = 25;

    private static readonly TimeSpan ReservationTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RendezvousTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Deliberately unreachable bound used to prove the rendezvous fails fast instead of
    /// hanging; contrasted with <see cref="RendezvousTimeout"/>, the bound the real race runs under.</summary>
    private static readonly TimeSpan InjectedRendezvousTimeout = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan TtlObservationAllowance = TimeSpan.FromSeconds(30);

    private readonly RedisStackFixture _redis;

    public IngestDedupReservationIntegrationTests(RedisStackFixture redis) => _redis = redis;

    [Fact]
    public async Task TryReserveAsync_TwoConcurrentRealRedisCallers_ExactlyOneWinsAndLoserObservesWinnerId()
    {
        IDatabase database = _redis.Connection.GetDatabase();
        IngestDedupReservation reservation = new(
            _redis.Connection,
            NullLogger<IngestDedupReservation>.Instance);

        for (int round = 0; round < RaceRounds; round++)
        {
            string uniqueSuffix = Guid.NewGuid().ToString("N");
            string tenantId = $"tenant-{uniqueSuffix}";
            string caseId = $"case-{uniqueSuffix}";
            string sourceUri = $"file:///ingest-race-{uniqueSuffix}.pdf";
            string candidateA = $"workflow-a-{uniqueSuffix}";
            string candidateB = $"workflow-b-{uniqueSuffix}";
            string reservationKey = "ingest-reserve:" + DedupKeyBuilder.BuildIdentityKey(
                tenantId,
                caseId,
                sourceUri,
                idempotencyToken: null);

            try
            {
                using Barrier rendezvous = new(participantCount: 2);
                Task<IngestReservationResult> contenderA = Task.Run(
                    () => ReserveAfterRendezvousAsync(
                        rendezvous,
                        reservation,
                        tenantId,
                        caseId,
                        sourceUri,
                        candidateA,
                        RendezvousTimeout));
                Task<IngestReservationResult> contenderB = Task.Run(
                    () => ReserveAfterRendezvousAsync(
                        rendezvous,
                        reservation,
                        tenantId,
                        caseId,
                        sourceUri,
                        candidateB,
                        RendezvousTimeout));

                IngestReservationResult[] results = await Task.WhenAll(contenderA, contenderB);

                results
                    .Count(result => result.Outcome == IngestReservationOutcome.Reserved)
                    .ShouldBe(1, $"race round {round} must have exactly one winner");
                results
                    .Count(result => result.Outcome == IngestReservationOutcome.DuplicateInFlight)
                    .ShouldBe(1, $"race round {round} must have exactly one duplicate loser");
                results
                    .Count(result => result.Outcome == IngestReservationOutcome.FailOpen)
                    .ShouldBe(0, $"race round {round} must not fail open");

                IngestReservationResult winner = results.Single(
                    result => result.Outcome == IngestReservationOutcome.Reserved);
                IngestReservationResult loser = results.Single(
                    result => result.Outcome == IngestReservationOutcome.DuplicateInFlight);
                string expectedWinningInstanceId = results[0].Outcome == IngestReservationOutcome.Reserved
                    ? candidateA
                    : candidateB;
                string winningInstanceId = winner.ExistingInstanceId.ShouldNotBeNull();

                winningInstanceId.ShouldBe(expectedWinningInstanceId);
                loser.ExistingInstanceId.ShouldBe(winningInstanceId);

                RedisValue persistedWinner = await database.StringGetAsync(reservationKey);
                TimeSpan? persistedTtl = await database.KeyTimeToLiveAsync(reservationKey);

                persistedWinner.ToString().ShouldBe(winningInstanceId);
                TimeSpan liveTtl = persistedTtl.ShouldNotBeNull();
                liveTtl.ShouldBeGreaterThan(TimeSpan.Zero);
                liveTtl.ShouldBeGreaterThanOrEqualTo(ReservationTtl - TtlObservationAllowance);
                liveTtl.ShouldBeLessThanOrEqualTo(ReservationTtl);
            }
            finally
            {
                await reservation.ReleaseAsync(
                    tenantId,
                    caseId,
                    sourceUri,
                    idempotencyToken: null,
                    candidateA,
                    CancellationToken.None);
                await reservation.ReleaseAsync(
                    tenantId,
                    caseId,
                    sourceUri,
                    idempotencyToken: null,
                    candidateB,
                    CancellationToken.None);
            }

            (await database.KeyExistsAsync(reservationKey)).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task ReleaseAsync_AfterBoundedRendezvousTimeout_TimesOutAndDeletesOnlyTheReservationKey()
    {
        string uniqueSuffix = Guid.NewGuid().ToString("N");
        string tenantId = $"tenant-{uniqueSuffix}";
        string neighbourTenantId = $"neighbour-{uniqueSuffix}";
        string caseId = $"case-{uniqueSuffix}";
        string sourceUri = $"file:///ingest-rendezvous-{uniqueSuffix}.pdf";
        string reservationKey = "ingest-reserve:" + DedupKeyBuilder.BuildIdentityKey(
            tenantId,
            caseId,
            sourceUri,
            idempotencyToken: null);

        // A live reservation for a different tenant over the same case/source: production ReleaseAsync must
        // not reach across the tenant boundary. Negative cross-tenant evidence for the deletion blast radius.
        string neighbourKey = "ingest-reserve:" + DedupKeyBuilder.BuildIdentityKey(
            neighbourTenantId,
            caseId,
            sourceUri,
            idempotencyToken: null);
        string neighbourInstanceId = $"workflow-neighbour-{uniqueSuffix}";
        string ownerInstanceId = $"workflow-{uniqueSuffix}";
        string sentinelKey = $"{reservationKey}:sentinel";
        IDatabase database = _redis.Connection.GetDatabase();
        IngestDedupReservation reservation = new(
            _redis.Connection,
            NullLogger<IngestDedupReservation>.Instance);

        neighbourKey.ShouldNotBe(reservationKey);

        try
        {
            try
            {
                // The key under deletion is created by the production reserve path, not hand-written by the
                // test, so a divergence between reserve-side and release-side key construction fails here.
                IngestReservationResult held = await reservation.TryReserveAsync(
                    tenantId,
                    caseId,
                    sourceUri,
                    idempotencyToken: null,
                    ownerInstanceId,
                    ReservationTtl,
                    CancellationToken.None);
                held.Outcome.ShouldBe(IngestReservationOutcome.Reserved);

                IngestReservationResult neighbourHeld = await reservation.TryReserveAsync(
                    neighbourTenantId,
                    caseId,
                    sourceUri,
                    idempotencyToken: null,
                    neighbourInstanceId,
                    ReservationTtl,
                    CancellationToken.None);
                neighbourHeld.Outcome.ShouldBe(IngestReservationOutcome.Reserved);

                bool sentinelStored = await database.StringSetAsync(
                    sentinelKey,
                    "must-survive",
                    ReservationTtl);
                sentinelStored.ShouldBeTrue();

                using Barrier rendezvous = new(participantCount: 2);

                _ = await Should.ThrowAsync<TimeoutException>(() => ReserveAfterRendezvousAsync(
                    rendezvous,
                    reservation,
                    tenantId,
                    caseId,
                    sourceUri,
                    ownerInstanceId,
                    InjectedRendezvousTimeout));
            }
            finally
            {
                // The deletion under proof is the production release path, not a key computed by the test:
                // a prefix-scoped, tenant-crossing, or otherwise over-broad delete inside ReleaseAsync must
                // fail the sentinel or neighbour assertion below.
                await reservation.ReleaseAsync(
                    tenantId,
                    caseId,
                    sourceUri,
                    idempotencyToken: null,
                    ownerInstanceId,
                    CancellationToken.None);
            }

            (await database.KeyExistsAsync(reservationKey)).ShouldBeFalse();
            (await database.StringGetAsync(sentinelKey)).ToString().ShouldBe("must-survive");
            (await database.StringGetAsync(neighbourKey)).ToString().ShouldBe(neighbourInstanceId);
        }
        finally
        {
            _ = await database.KeyDeleteAsync(sentinelKey);
            await reservation.ReleaseAsync(
                neighbourTenantId,
                caseId,
                sourceUri,
                idempotencyToken: null,
                neighbourInstanceId,
                CancellationToken.None);
        }
    }

    [Fact]
    public async Task ReleaseAsync_AfterAReservationExpires_PreservesTheSuccessor()
    {
        string suffix = Guid.NewGuid().ToString("N");
        string tenantId = $"tenant-{suffix}";
        string caseId = $"case-{suffix}";
        string sourceUri = $"file:///ingest-successor-{suffix}.pdf";
        const string priorOwner = "prior-workflow";
        const string successor = "successor-workflow";
        string key = "ingest-reserve:" + DedupKeyBuilder.BuildIdentityKey(tenantId, caseId, sourceUri, idempotencyToken: null);
        IDatabase database = _redis.Connection.GetDatabase();
        var reservation = new IngestDedupReservation(_redis.Connection, NullLogger<IngestDedupReservation>.Instance);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        try
        {
            IngestReservationResult initial = await reservation.TryReserveAsync(
                tenantId, caseId, sourceUri, idempotencyToken: null, priorOwner, ReservationTtl, cancellationToken);
            initial.Outcome.ShouldBe(IngestReservationOutcome.Reserved);
            (await database.KeyExpireAsync(key, TimeSpan.Zero)).ShouldBeTrue();
            IngestReservationResult next = await reservation.TryReserveAsync(
                tenantId, caseId, sourceUri, idempotencyToken: null, successor, ReservationTtl, cancellationToken);
            next.Outcome.ShouldBe(IngestReservationOutcome.Reserved);

            await reservation.ReleaseAsync(tenantId, caseId, sourceUri, idempotencyToken: null, priorOwner, cancellationToken);

            (await database.StringGetAsync(key)).ShouldBe((RedisValue)successor);
            (await database.KeyTimeToLiveAsync(key)).ShouldNotBeNull().ShouldBeGreaterThan(TimeSpan.Zero);

            await reservation.ReleaseAsync(tenantId, caseId, sourceUri, idempotencyToken: null, successor, cancellationToken);
            (await database.KeyExistsAsync(key)).ShouldBeFalse();
        }
        finally
        {
            _ = await database.KeyDeleteAsync(key);
        }
    }

    [Fact]
    public async Task TwoPhaseLuaPreflightScripts_ReservePromoteAndOwnerCheckedRelease_EnforceAtomicOwnershipAndTtlOnRealRedis()
    {
        string suffix = Guid.NewGuid().ToString("N");
        string tenantId = $"tenant-{suffix}";
        string caseId = $"case-{suffix}";
        string sourceUri = $"file:///two-phase-{suffix}.txt";
        string token = $"tok-{suffix}";
        string fileKey = IngestDedupReservation.BuildReservationKey(tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, token);
        string urlKey = IngestDedupReservation.BuildReservationKey(tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestUrl, token);
        IDatabase database = _redis.Connection.GetDatabase();
        var reservation = new IngestDedupReservation(_redis.Connection, NullLogger<IngestDedupReservation>.Instance);
        CancellationToken ct = TestContext.Current.CancellationToken;

        try
        {
            // 1. Acquire pending lease with short TTL (<= 30s).
            IngestReservationResult first = await reservation.TryReservePendingAsync(
                tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, token,
                "mu-1", "ing-op-1", TimeSpan.FromSeconds(15), ct);
            first.Outcome.ShouldBe(IngestReservationOutcome.Reserved);
            first.AcquisitionToken.ShouldNotBeNullOrWhiteSpace();
            first.PendingLeaseValue.ShouldNotBeNullOrWhiteSpace();
            (await database.StringGetAsync(fileKey)).ToString().ShouldBe(first.PendingLeaseValue);
            (await database.KeyTimeToLiveAsync(fileKey)).ShouldNotBeNull().ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(15));

            // 2. While pending, scheduled winner is null and concurrent attempt sees DuplicateInFlight(IsScheduled: false).
            (await reservation.TryGetScheduledWinnerAsync(tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, token, ct))
                .ShouldBeNull();
            IngestReservationResult loser = await reservation.TryReservePendingAsync(
                tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, token,
                "mu-1", "ing-op-1", TimeSpan.FromSeconds(15), ct);
            loser.Outcome.ShouldBe(IngestReservationOutcome.DuplicateInFlight);
            loser.IsScheduled.ShouldBeFalse();
            loser.ExistingInstanceId.ShouldBe("mu-1");
            loser.OperationId.ShouldBe("ing-op-1");

            // 3. Wrong-owner promote and wrong-owner release do NOT mutate or delete the real Redis key.
            string wrongLease = IngestDedupReservation.FormatLeaseValue("acq-wrong", "pending", "mu-1", "ing-op-1");
            (await reservation.PromoteToScheduledAsync(
                tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, token,
                wrongLease, "mu-1", "ing-op-1", "acq-wrong", ReservationTtl, ct)).ShouldBeFalse();
            await reservation.ReleaseOwnedAsync(
                tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, token, wrongLease, ct);
            (await database.StringGetAsync(fileKey)).ToString().ShouldBe(first.PendingLeaseValue);

            // 4. Matching-owner Lua CAS promotes to scheduled with extended PX TTL.
            (await reservation.PromoteToScheduledAsync(
                tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, token,
                first.PendingLeaseValue!, "mu-1", "ing-op-1", first.AcquisitionToken!, ReservationTtl, ct)).ShouldBeTrue();
            (string MemoryUnitId, string? OperationId)? winner = await reservation.TryGetScheduledWinnerAsync(
                tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestFile, token, ct);
            winner.ShouldNotBeNull();
            winner.Value.MemoryUnitId.ShouldBe("mu-1");
            winner.Value.OperationId.ShouldBe("ing-op-1");
            (await database.KeyTimeToLiveAsync(fileKey)).ShouldNotBeNull().ShouldBeGreaterThan(TimeSpan.FromMinutes(4));

            // 5. Same token under ingest-url reserves independently and owner release removes ONLY urlKey.
            IngestReservationResult urlReserved = await reservation.TryReservePendingAsync(
                tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestUrl, token,
                "mu-url-1", "ing-op-url-1", TimeSpan.FromSeconds(15), ct);
            urlReserved.Outcome.ShouldBe(IngestReservationOutcome.Reserved);
            await reservation.ReleaseOwnedAsync(
                tenantId, caseId, sourceUri, IngestionAcceptanceIdentity.OperationIngestUrl, token, urlReserved.PendingLeaseValue!, ct);
            (await database.KeyExistsAsync(urlKey)).ShouldBeFalse();
            (await database.KeyExistsAsync(fileKey)).ShouldBeTrue();
        }
        finally
        {
            _ = await database.KeyDeleteAsync([fileKey, urlKey]);
        }
    }

    [Fact]
    public async Task SourceInventoryStore_UnscheduledRetryCompletedReconciliationAndEnsureCanReopen_WorkOnRealRedis()
    {
        string suffix = Guid.NewGuid().ToString("N");
        string tenantId = $"tenant-{suffix}";
        string caseId = $"case-{suffix}";
        string sourceUri = $"file:///inventory-live-{suffix}.txt";
        string reopenUri = $"file:///inventory-reopen-{suffix}.txt";
        var inventory = new SourceInventoryStore(
            _redis.Connection,
            new QueryCursorCodec(new EphemeralDataProtectionProvider(), "LiveInventoryRecoveryTests"));
        CancellationToken ct = TestContext.Current.CancellationToken;

        IngestionInput input = IngestionInputFactory.Create(
            tenantId: tenantId,
            caseId: caseId,
            sourceUri: sourceUri,
            contentBytes: Encoding.UTF8.GetBytes("live-redis-inventory")) with
        {
            IdempotencyToken = $"inv-tok-{suffix}",
        };
        string unitId = $"mu-{suffix}";

        // 1. Admit -> Unscheduled -> ("Unscheduled", "Scheduling") -> Scheduled -> Completed -> idempotent AlreadyCompleted.
        SourceInventoryAdmissionResult admitted = await inventory.AdmitWithOwnershipAsync(unitId, input, ct);
        admitted.OwnsAdmission.ShouldBeTrue();
        admitted.AlreadyCompleted.ShouldBeFalse();

        await inventory.SetUnscheduledIfPreparingAsync(unitId, input, ct);
        await inventory.SetSchedulingAsync(tenantId, sourceUri, unitId, "Scheduling", ct);
        await inventory.SetSchedulingAsync(tenantId, sourceUri, unitId, "Scheduled", ct);
        await inventory.CompleteAsync(tenantId, sourceUri, unitId, caseId, unitId, ct);

        SourceInventoryAdmissionResult completedRetry = await inventory.AdmitWithOwnershipAsync(unitId, input, ct);
        completedRetry.OwnsAdmission.ShouldBeFalse();
        completedRetry.AlreadyCompleted.ShouldBeTrue();

        // 2. Deleted unit refuses both AdmitWithOwnershipAsync and SetSchedulingAsync("Scheduling").
        await inventory.MarkDeletedAsync(tenantId, unitId, ct);
        (await Should.ThrowAsync<InvalidOperationException>(() => inventory.AdmitWithOwnershipAsync(unitId, input, ct)))
            .Message.ShouldBe("source-inventory-producer-identity-terminal");
        (await Should.ThrowAsync<InvalidOperationException>(() => inventory.SetSchedulingAsync(tenantId, sourceUri, unitId, "Scheduling", ct)))
            .Message.ShouldBe("source-inventory-scheduling-conflict");

        // 3. EnsureCanReopenAsync on real Redis verifies transient fence version and rejects wrong version / permanent fence.
        await inventory.FenceAsync(tenantId, reopenUri, permanent: false, ct);
        SourceInventoryPage fenced = await inventory.ReadAsync(tenantId, reopenUri, null, 10, ct);
        await inventory.ReconcileAsync(tenantId, reopenUri, fenced.Version, [], "ev-live-reopen", ct);
        SourceInventoryPage reconciled = await inventory.ReadAsync(tenantId, reopenUri, null, 10, ct);

        await Should.NotThrowAsync(() => inventory.EnsureCanReopenAsync(tenantId, reopenUri, reconciled.Version, ct));
        (await Should.ThrowAsync<InvalidOperationException>(() => inventory.EnsureCanReopenAsync(tenantId, reopenUri, "wrong-version", ct)))
            .Message.ShouldBe("source-inventory-reopen-rejected");
    }

    [Fact]
    public async Task RefreshPublicationStore_ValidateBeforeAcceptanceAsync_SupportsScopedAndLegacyKeysReadOnlyOnRealRedis()
    {
        string suffix = Guid.NewGuid().ToString("N");
        string tenantId = $"tenant-{suffix}";
        string caseId = $"case-{suffix}";
        string sourceUri = $"file:///refresh-live-{suffix}.txt";
        string token = $"refresh-tok-{suffix}";
        IDatabase database = _redis.Connection.GetDatabase();
        var inventory = new SourceInventoryStore(
            _redis.Connection,
            new QueryCursorCodec(new EphemeralDataProtectionProvider(), "LiveRefreshValidateTests"));
        var refreshStore = new RefreshPublicationStore(_redis.Connection, inventory, _redis.Connection);
        CancellationToken ct = TestContext.Current.CancellationToken;

        IngestionInput input = IngestionInputFactory.Create(
            tenantId: tenantId,
            caseId: caseId,
            sourceUri: sourceUri,
            contentBytes: Encoding.UTF8.GetBytes("refresh-live-v2")) with
        {
            RefreshExistingSource = true,
            SourceRevisionNumber = 2,
            IdempotencyToken = token,
            ExpectedMemoryUnitId = "mu-prev",
        };
        string sourceKey = DedupKeyBuilder.BuildKey(tenantId, caseId, sourceUri);
        string scopedTokenKey = DedupKeyBuilder.BuildTokenKey(tenantId, caseId, IngestionAcceptanceIdentity.OperationIngestRefresh, token);
        string legacyTokenKey = DedupKeyBuilder.BuildTokenKey(tenantId, caseId, token);
        string revKey = "refresh-version:" + sourceKey;
        string scopedBindKey = "refresh-token-binding:" + scopedTokenKey;
        string legacyBindKey = "refresh-token-binding:" + legacyTokenKey;
        string digest = SourceRefreshProtocol.CreateIdentityDigest(
            input.SourceUri, input.ContentType, input.SourceRevisionNumber, input.Metadata, input.ContentBytes!);

        try
        {
            // 1. Legacy pre-upgrade unscoped keys succeed read-only without writing new keys.
            _ = await database.StringSetAsync(sourceKey, "mu-v2");
            _ = await database.StringSetAsync(revKey, "2");
            _ = await database.StringSetAsync(legacyTokenKey, "mu-v2");
            _ = await database.StringSetAsync(legacyBindKey, digest);
            await Should.NotThrowAsync(() => refreshStore.ValidateBeforeAcceptanceAsync(input, ct));
            (await database.KeyExistsAsync(scopedBindKey)).ShouldBeFalse();

            // 2. Scoped OperationIngestRefresh keys succeed for matching digest and reject mismatched digest.
            _ = await database.KeyDeleteAsync([legacyTokenKey, legacyBindKey]);
            _ = await database.StringSetAsync(scopedTokenKey, "mu-v2");
            _ = await database.StringSetAsync(scopedBindKey, digest);
            await Should.NotThrowAsync(() => refreshStore.ValidateBeforeAcceptanceAsync(input, ct));

            _ = await database.StringSetAsync(sourceKey, "mu-prev");
            _ = await database.StringSetAsync(revKey, "1");
            _ = await database.StringSetAsync(scopedBindKey, "wrong-digest");
            (await Should.ThrowAsync<InvalidOperationException>(() => refreshStore.ValidateBeforeAcceptanceAsync(input, ct)))
                .Message.ShouldBe("source-refresh-identity-mismatch");

            // 3. Fenced source fails with source-inventory-admission-closed.
            await inventory.FenceAsync(tenantId, sourceUri, permanent: true, ct);
            (await Should.ThrowAsync<InvalidOperationException>(() => refreshStore.ValidateBeforeAcceptanceAsync(input, ct)))
                .Message.ShouldBe("source-inventory-admission-closed");
        }
        finally
        {
            _ = await database.KeyDeleteAsync([sourceKey, revKey, scopedTokenKey, scopedBindKey, legacyTokenKey, legacyBindKey]);
        }
    }

    private static async Task<IngestReservationResult> ReserveAfterRendezvousAsync(
        Barrier rendezvous,
        IngestDedupReservation reservation,
        string tenantId,
        string caseId,
        string sourceUri,
        string instanceId,
        TimeSpan rendezvousTimeout)
    {
        if (!rendezvous.SignalAndWait(rendezvousTimeout))
        {
            throw new TimeoutException("Both Redis reservation contenders did not reach the rendezvous in time.");
        }

        return await reservation.TryReserveAsync(
            tenantId,
            caseId,
            sourceUri,
            idempotencyToken: null,
            instanceId,
            ReservationTtl,
            CancellationToken.None).ConfigureAwait(false);
    }
}
