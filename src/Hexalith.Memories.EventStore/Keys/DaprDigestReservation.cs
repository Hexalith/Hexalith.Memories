// <copyright file="DaprDigestReservation.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Keys;

using Dapr.Client;

using Microsoft.Extensions.Options;

/// <summary>Permanent first-writer proof for a digest across all cases of one tenant.</summary>
internal sealed class DaprDigestReservation
{
    private readonly DaprClient _client;
    private readonly string _store;

    /// <summary>Uses the shared EventStore coordination state component.</summary>
    internal DaprDigestReservation(DaprClient client, IOptions<EventStoreStateStoreOptions> options)
    {
        _client = client;
        _store = options.Value.StateStoreName;
    }

    /// <summary>Reserves an absent digest or verifies an exact existing owner. Never updates a row.</summary>
    internal async Task<KeyRefusal> ReserveAsync(string tenant, string digest, string owner, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        KeyFamily family = KeyFamilyRegistry.Default.Reservation;
        if (!family.Components[0].Accepts(tenant))
        {
            return KeyRefusal.InvalidTenant;
        }

        // The command already encoded the shared source position. Never hash or reserve it again.
        if (!Crockford.IsDigest(digest))
        {
            return KeyRefusal.InvalidSource;
        }

        string key = string.Join('u', family.Tag, family.Components[0].Encode(tenant), digest);
        if (key.Length > family.MaxBytes)
        {
            return KeyRefusal.DestinationOverflow;
        }

        try
        {
            (string? stored, string etag) = await ReadAsync(key, token).ConfigureAwait(false);
            if (stored is null && string.IsNullOrEmpty(etag))
            {
                try
                {
                    // A false result, a Redis FirstWrite exception and a lost acknowledgement
                    // are all resolved by the same persisted proof as a successful write.
                    _ = await _client.TrySaveStateAsync(
                        _store, key, owner, string.Empty,
                        new StateOptions { Concurrency = ConcurrencyMode.FirstWrite, Consistency = ConsistencyMode.Strong },
                        cancellationToken: token).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    token.ThrowIfCancellationRequested();
                }

                (stored, etag) = await ReadAsync(key, token).ConfigureAwait(false);
            }

            token.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(stored) || string.IsNullOrEmpty(etag))
            {
                return KeyRefusal.OwnershipUnconfirmed;
            }

            return string.Equals(stored, owner, StringComparison.Ordinal) ? KeyRefusal.None : KeyRefusal.DigestCollision;
        }
        catch (Exception)
        {
            // Provider diagnostics can contain the tenant, storage key and owner.
            token.ThrowIfCancellationRequested();
            return KeyRefusal.OwnershipUnconfirmed;
        }
    }

    private Task<(string? Value, string ETag)> ReadAsync(string key, CancellationToken token)
        => _client.GetStateAndETagAsync<string?>(_store, key, ConsistencyMode.Strong, cancellationToken: token);
}
