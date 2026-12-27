// <copyright file="TelemetryRetention.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Telemetry.Retention;

using ByteAether.Ulid;

using Hexalith.EventStore.Client.Projections;
using Hexalith.Memories.Server.Authentication;
using Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>Advances one previously accepted obligation. Never issues, restores or refreshes a locator.</summary>
internal sealed class TelemetryRetention(
    TrustedInternalTransport transport,
    IOperatorIdentityArtifactLookup operators,
    IReadModelStore store,
    TimeProvider clock,
    IRetentionPurgeStream? stream = null,
    IRetainedTelemetryPartition? partition = null)
{
    /// <summary>Revalidates the enrolled Operations worker and its independent invocation binding on every retry.</summary>
    internal async Task<TelemetryRetentionResult> AdvanceAsync(TelemetryHandoff expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (expected is null || !expected.IsValid() || stream is null || partition is null
            || store is not IReadModelConditionalEraser eraser || store is not IReadModelExpiringStore uses)
        {
            return TelemetryRetentionResult.Blocked;
        }

        try
        {
            string? worker = await transport.AuthenticateLocalWorkerAsync(cancellationToken).ConfigureAwait(false);
            if (worker is null)
            {
                return TelemetryRetentionResult.Blocked;
            }

            var authorization = await operators.AuthorizeWorkloadLifecycleOperationAsync(
                worker, OperatorLifecycleOperation.RetentionAccounting, cancellationToken).ConfigureAwait(false);
            DateTimeOffset now = clock.GetUtcNow();
            if (authorization.Value is not { } reader || reader.AppId != worker
                || !reader.AllowsLifecycleOperation(OperatorLifecycleOperation.RetentionAccounting)
                || reader.RevocationMaxAgeSeconds != OperatorIdentityArtifact.RequiredRevocationMaxAgeSeconds
                || reader.LoadedAtUtc > now || reader.FreshUntilUtc <= now)
            {
                return TelemetryRetentionResult.Blocked;
            }

            using var expiry = new CancellationTokenSource(reader.FreshUntilUtc - now, clock);
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(expiry.Token, cancellationToken);
            CancellationToken token = attempt.Token;
            TelemetryPurgeReceipt? current = await stream.ReadBoundAsync(reader, token).ConfigureAwait(false);
            if (current is null || current.Handoff != expected || !current.IsConsistent(clock.GetUtcNow()) || !IsFresh())
            {
                return TelemetryRetentionResult.Blocked;
            }

            if (current.Stage == TelemetryPurgeStage.Purged)
            {
                return TelemetryRetentionResult.Purged;
            }

            if (current.Stage == TelemetryPurgeStage.Accepted)
            {
                ReadModelEntry<TelemetryLocator>? entry = await OpenAsync(current).ConfigureAwait(false);
                if (entry?.Value is not { } locator)
                {
                    return TelemetryRetentionResult.Blocked;
                }

                var check = await partition.PurgeAndVerifyEmptyAsync(locator, reader.FreshUntilUtc, token).ConfigureAwait(false);
                if (!IsFresh() || check is not { } proof || proof.Owner != expected || proof.Remaining < 0)
                {
                    return TelemetryRetentionResult.Blocked;
                }

                if (proof.Remaining > 0)
                {
                    return TelemetryRetentionResult.Pending;
                }

                var empty = new TelemetryPurgeReceipt(expected, TelemetryPurgeStage.VerifiedEmpty,
                    proof.VerifiedAtUtc, TelemetryPurgeReceipt.BindVersion(expected, entry.ETag!));
                if (!empty.IsConsistent(clock.GetUtcNow()) || !await CommitAsync(current, empty).ConfigureAwait(false))
                {
                    return TelemetryRetentionResult.Blocked;
                }

                current = empty;
            }

            // Reopen under a separately accounted use, including on restart after a durable empty receipt.
            ReadModelEntry<TelemetryLocator>? target = await OpenAsync(current).ConfigureAwait(false);
            if (target is null
                || (target.Value is not null && TelemetryPurgeReceipt.BindVersion(expected, target.ETag!) != current.VersionProof)
                || !await partition.RetireAndVerifyAsync(current, target.Value, reader.FreshUntilUtc, token).ConfigureAwait(false)
                || !IsFresh())
            {
                return TelemetryRetentionResult.Blocked;
            }

            if (target.Value is not null && !await eraser.TryEraseAsync(
                    TelemetryLocator.Store, expected.HandoffId, target.ETag!, token).ConfigureAwait(false))
            {
                return TelemetryRetentionResult.Blocked;
            }

            (bool present, string etag) = await eraser.TryReadEtagAsync(
                TelemetryLocator.Store, expected.HandoffId, token).ConfigureAwait(false);
            if (present || etag != string.Empty || !IsFresh())
            {
                return TelemetryRetentionResult.Blocked;
            }

            var completed = current with { Stage = TelemetryPurgeStage.Purged };
            return await CommitAsync(current, completed).ConfigureAwait(false)
                ? TelemetryRetentionResult.Purged
                : TelemetryRetentionResult.Blocked;

            bool IsFresh()
            {
                token.ThrowIfCancellationRequested();
                DateTimeOffset currentTime = clock.GetUtcNow();
                return currentTime >= now && currentTime < reader.FreshUntilUtc;
            }

            async Task<ReadModelEntry<TelemetryLocator>?> OpenAsync(TelemetryPurgeReceipt receipt)
            {
                var use = new TelemetryLocatorUse(expected, reader.CanonicalPrincipal, reader.ArtifactRevision,
                    receipt.Stage, clock.GetUtcNow());
                if (!IsFresh() || !await uses.TrySaveWithTimeToLiveAsync(
                        TelemetryLocatorUse.Store, Ulid.New().ToString(), use, string.Empty, expected.Retention, token)
                        .ConfigureAwait(false) || !IsFresh())
                {
                    return null;
                }

                ReadModelEntry<TelemetryLocator> entry = await store.GetAsync<TelemetryLocator>(
                    TelemetryLocator.Store, expected.HandoffId, token).ConfigureAwait(false);
                if (!IsFresh() || (entry.Value is null
                    ? entry.ETag is not null
                    : string.IsNullOrWhiteSpace(entry.ETag) || !entry.Value.Allows(expected, reader.CanonicalPrincipal)))
                {
                    return null;
                }

                return entry;
            }

            async Task<bool> CommitAsync(TelemetryPurgeReceipt prior, TelemetryPurgeReceipt next)
            {
                await stream.AppendAsync(reader, prior, next, token).ConfigureAwait(false);
                return IsFresh() && await stream.ReadBoundAsync(reader, token).ConfigureAwait(false) == next && IsFresh();
            }
        }
        catch (Exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Provider failures can carry addresses. Only a bounded, retryable outcome may leave Operations.
            return TelemetryRetentionResult.Blocked;
        }
    }
}
