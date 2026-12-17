// <copyright file="CaseAndMemoryUnitIdentifierValidator.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.V1.Identifiers;

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

/// <summary>Validates newly issued case and memory-unit identifiers against Identifier Grammar V1.</summary>
public static partial class CaseAndMemoryUnitIdentifierValidator
{
    /// <summary>The normative AD-23 pattern for both identifier classes.</summary>
    public const string Pattern = "[0-7][0-9A-HJKMNP-TV-Z]{25}";

    /// <summary>Checks the exact identifier without changing its spelling.</summary>
    /// <param name="identifier">The candidate case or memory-unit identifier.</param>
    /// <returns>Whether the candidate is a canonical uppercase Crockford ULID.</returns>
    public static bool IsValid([NotNullWhen(true)] string? identifier)
        => identifier is not null && CanonicalUlid().IsMatch(identifier);

    [GeneratedRegex(@"\A" + Pattern + @"\z", RegexOptions.CultureInvariant)]
    private static partial Regex CanonicalUlid();
}
