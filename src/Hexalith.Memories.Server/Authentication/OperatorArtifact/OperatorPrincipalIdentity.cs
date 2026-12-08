// <copyright file="OperatorPrincipalIdentity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.OperatorArtifact;

/// <summary>
/// Represents an authenticated OIDC operator principal identity composed of an exact ordinal
/// <c>(Issuer, Subject)</c> pair with no tenant claim.
/// </summary>
/// <param name="Issuer">The normalized OIDC token issuer.</param>
/// <param name="Subject">The normalized OIDC token subject.</param>
public sealed record OperatorPrincipalIdentity(string Issuer, string Subject)
{
    /// <summary>Determines exact ordinal equality against another <see cref="OperatorPrincipalIdentity"/>.</summary>
    /// <param name="other">The other identity to compare.</param>
    /// <returns><see langword="true"/> when both issuer and subject match ordinally; otherwise <see langword="false"/>.</returns>
    public bool Equals(OperatorPrincipalIdentity? other)
        => other is not null
            && string.Equals(Issuer, other.Issuer, StringComparison.Ordinal)
            && string.Equals(Subject, other.Subject, StringComparison.Ordinal);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Issuer, StringComparer.Ordinal);
        hash.Add(Subject, StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    /// <summary>Formats the principal identity as a redacted, deterministic, delimiter-escaped key string.</summary>
    /// <returns>The formatted <c>{Issuer}|{Subject}</c> key with embedded <c>%</c> and <c>|</c> percent-escaped.</returns>
    public string ToDisplayKey() => $"{EscapeSegment(Issuer)}|{EscapeSegment(Subject)}";

    private static string EscapeSegment(string? segment)
        => string.IsNullOrEmpty(segment)
            ? string.Empty
            : segment
                .Replace("%", "%25", StringComparison.Ordinal)
                .Replace("|", "%7C", StringComparison.Ordinal);
}
