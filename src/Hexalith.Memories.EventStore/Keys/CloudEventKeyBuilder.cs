// <copyright file="CloudEventKeyBuilder.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Keys;

using System.Text;

/// <summary>Composes a registered AD-4 identity only after validating all components and proving digest ownership.</summary>
internal sealed class CloudEventKeyBuilder
{
    private readonly DaprDigestReservation _reservation;
    private readonly KeyFamilyRegistry _registry;
    private readonly string? _testDigest;

    /// <summary>Creates a builder with the checked production families and SHA-256.</summary>
    internal CloudEventKeyBuilder(DaprDigestReservation reservation)
        : this(reservation, KeyFamilyRegistry.Default, null)
    {
    }

    private CloudEventKeyBuilder(DaprDigestReservation reservation, KeyFamilyRegistry registry, string? testDigest)
    {
        _reservation = reservation;
        _registry = registry;
        _testDigest = testDigest;
    }

    /// <summary>Returns a key only on success. Refusals never include any identity data.</summary>
    internal async Task<(string? Key, KeyRefusal Refusal)> BuildAsync(
        string? tenant, string? caseId, string? source, string? id, CancellationToken token, string tag = "cev1")
    {
        token.ThrowIfCancellationRequested();
        KeyFamily? family = _registry.Find(tag);
        if (family is null || family.Destination == KeyFamily.DigestReservation.Destination)
        {
            return (null, KeyRefusal.UnknownFamily);
        }

        var parts = family.Components;
        if (!parts[0].Accepts(tenant))
        {
            return (null, KeyRefusal.InvalidTenant);
        }

        if (!parts[1].Accepts(caseId))
        {
            return (null, KeyRefusal.InvalidCase);
        }

        if (!parts[2].Accepts(source))
        {
            return (null, KeyRefusal.InvalidSource);
        }

        if (!parts[3].Accepts(id))
        {
            return (null, KeyRefusal.InvalidId);
        }

        string owner = parts[2].Canonical(source);
        string digest = _testDigest ?? parts[2].Encode(owner);
        string key = string.Join('u', family.Tag, parts[0].Encode(tenant), parts[1].Encode(caseId), digest, parts[3].Encode(id));
        if (Encoding.UTF8.GetByteCount(key) > family.MaxBytes)
        {
            return (null, KeyRefusal.DestinationOverflow);
        }

        KeyRefusal refusal = await _reservation.ReserveAsync(tenant, digest, owner, token).ConfigureAwait(false);
        return (refusal == KeyRefusal.None ? key : null, refusal);
    }
}
