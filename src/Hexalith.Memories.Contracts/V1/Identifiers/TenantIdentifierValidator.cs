// <copyright file="TenantIdentifierValidator.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.V1.Identifiers;

using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;

/// <summary>Validates tenant identifiers against AD-23 Identifier Grammar V1 without case folding, trimming, truncation, or Unicode normalization.</summary>
public static class TenantIdentifierValidator
{
    private static readonly string[] _reservedPlatformNameValues =
    [
        "memories-platform",
        "memories-tenants",
        "memories-cases",
        "memories-memory-units",
    ];

    private static readonly string[] _reservedPlatformPrefixValues =
    [
        "memories-",
        "system-",
        "operator-",
        "dapr-",
        "kube-",
    ];

    private static readonly ReadOnlyCollection<string> _reservedPlatformNames = Array.AsReadOnly(_reservedPlatformNameValues);

    private static readonly ReadOnlyCollection<string> _reservedPlatformPrefixes = Array.AsReadOnly(_reservedPlatformPrefixValues);

    /// <summary>Gets the exact required character length of a V1 tenant identifier.</summary>
    public const int RequiredLength = 20;

    /// <summary>Gets the normative AD-23 Identifier Grammar V1 pattern for tenant identifiers.</summary>
    public const string Pattern = "[abcdefghjkmnpqrstvwxyz][0123456789abcdefghjkmnpqrstvwxyz]{19}";

    /// <summary>Gets the AD-23 reserved platform names rejected at issuance and admission.</summary>
    public static IReadOnlyList<string> ReservedPlatformNames => _reservedPlatformNames;

    /// <summary>Gets the AD-23 reserved platform prefixes rejected at issuance and admission.</summary>
    public static IReadOnlyList<string> ReservedPlatformPrefixes => _reservedPlatformPrefixes;

    /// <summary>Determines whether <paramref name="tenantId"/> conforms to AD-23 Identifier Grammar V1.</summary>
    /// <param name="tenantId">The candidate tenant identifier to validate.</param>
    /// <returns><see langword="true"/> when <paramref name="tenantId"/> conforms strictly to Identifier Grammar V1; otherwise <see langword="false"/>.</returns>
    public static bool IsValid([NotNullWhen(true)] string? tenantId)
        => TryValidate(tenantId, out _, out _);

    /// <summary>Validates <paramref name="tenantId"/> against AD-23 Identifier Grammar V1 and reports the failure reason without folding or reflecting raw caller input.</summary>
    /// <param name="tenantId">The candidate tenant identifier to validate.</param>
    /// <param name="failure">Receives <see cref="TenantIdentifierValidationFailure.None"/> when valid; otherwise the specific failure category.</param>
    /// <param name="errorMessage">Receives <see langword="null"/> when valid; otherwise a non-reflecting description of the violated rule.</param>
    /// <returns><see langword="true"/> when <paramref name="tenantId"/> conforms strictly to Identifier Grammar V1; otherwise <see langword="false"/>.</returns>
    public static bool TryValidate(
        [NotNullWhen(true)] string? tenantId,
        out TenantIdentifierValidationFailure failure,
        [NotNullWhen(false)] out string? errorMessage)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            failure = TenantIdentifierValidationFailure.NullOrEmpty;
            errorMessage = "Tenant identifier is required and must not be empty or whitespace.";
            return false;
        }

        foreach (string reservedName in _reservedPlatformNameValues)
        {
            if (string.Equals(tenantId, reservedName, StringComparison.Ordinal))
            {
                failure = TenantIdentifierValidationFailure.ReservedPlatformName;
                errorMessage = "Tenant identifier matches an AD-23 reserved platform name.";
                return false;
            }
        }

        foreach (string reservedPrefix in _reservedPlatformPrefixValues)
        {
            if (tenantId.StartsWith(reservedPrefix, StringComparison.Ordinal))
            {
                failure = TenantIdentifierValidationFailure.ReservedPlatformPrefix;
                errorMessage = "Tenant identifier begins with an AD-23 reserved platform prefix.";
                return false;
            }
        }

        ReadOnlySpan<char> span = tenantId.AsSpan();
        if (span.Length != RequiredLength)
        {
            failure = TenantIdentifierValidationFailure.InvalidLength;
            errorMessage = "Tenant identifier must be exactly 20 ASCII lowercase Crockford characters.";
            return false;
        }

        if (!IsLeadingCrockfordLetter(span[0]))
        {
            failure = TenantIdentifierValidationFailure.InvalidLeadingCharacter;
            errorMessage = "Tenant identifier must begin with an allowed lowercase ASCII Crockford letter (a-z excluding i, l, o, u).";
            return false;
        }

        for (int index = 1; index < span.Length; index++)
        {
            if (!IsCrockfordCharacter(span[index]))
            {
                failure = TenantIdentifierValidationFailure.InvalidCharacter;
                errorMessage = "Tenant identifier must contain only lowercase ASCII Crockford characters (0-9 and a-z excluding i, l, o, u).";
                return false;
            }
        }

        failure = TenantIdentifierValidationFailure.None;
        errorMessage = null;
        return true;
    }

    /// <summary>Validates <paramref name="tenantId"/> against AD-23 Identifier Grammar V1 and returns the exact original string unchanged when valid.</summary>
    /// <param name="tenantId">The candidate tenant identifier to validate.</param>
    /// <returns>The exact unchanged <paramref name="tenantId"/> reference when valid.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="tenantId"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="tenantId"/> does not conform to Identifier Grammar V1.</exception>
    public static string Validate(string tenantId)
    {
        ArgumentNullException.ThrowIfNull(tenantId);

        if (!TryValidate(tenantId, out _, out string? errorMessage))
        {
            throw new ArgumentException(errorMessage, nameof(tenantId));
        }

        return tenantId;
    }

    private static bool IsLeadingCrockfordLetter(char value)
        => value is (>= 'a' and <= 'z') and not ('i' or 'l' or 'o' or 'u');

    private static bool IsCrockfordCharacter(char value)
        => value is (>= '0' and <= '9') or ((>= 'a' and <= 'z') and not ('i' or 'l' or 'o' or 'u'));
}
