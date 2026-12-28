// <copyright file="TrustedInternalPrincipal.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

/// <summary>The admitted workload and any independently validated delegated bearer subject.</summary>
/// <param name="TenantId">The exact authorized tenant.</param>
/// <param name="CanonicalPrincipal">The workload's canonical operator-artifact principal.</param>
/// <param name="DelegatedSubject">The validated bearer subject when supplied.</param>
/// <param name="FreshUntilUtc">The earliest UTC instant at which the combined admission proof expires.</param>
/// <param name="ArtifactLoadedAtUtc">The UTC fetch-start instant of the operator artifact backing this decision.</param>
/// <param name="TenantObservedAtUtc">The UTC observation-start instant of the committed tenant stream backing this decision.</param>
/// <param name="ArtifactLoadedTimestamp">Optional monotonic <see cref="TimeProvider.GetTimestamp"/> when the operator artifact fetch started.</param>
/// <param name="TenantObservedTimestamp">Optional monotonic <see cref="TimeProvider.GetTimestamp"/> when the committed tenant stream read started.</param>
/// <param name="ArtifactMonotonicWindow">Optional monotonic budget from artifact fetch start until artifact expiry.</param>
/// <param name="TenantMonotonicWindow">Optional monotonic budget from tenant read start until tenant observation expiry.</param>
internal sealed record TrustedInternalPrincipal(
    string TenantId,
    string CanonicalPrincipal,
    string? DelegatedSubject,
    DateTimeOffset FreshUntilUtc = default,
    DateTimeOffset ArtifactLoadedAtUtc = default,
    DateTimeOffset TenantObservedAtUtc = default,
    long? ArtifactLoadedTimestamp = null,
    long? TenantObservedTimestamp = null,
    TimeSpan? ArtifactMonotonicWindow = null,
    TimeSpan? TenantMonotonicWindow = null);
