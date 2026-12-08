// <copyright file="TenantIdentifierValidationFailure.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.V1.Identifiers;

/// <summary>Identifies why a candidate tenant identifier failed Identifier Grammar V1 validation.</summary>
public enum TenantIdentifierValidationFailure
{
    /// <summary>The candidate tenant identifier conforms to Identifier Grammar V1.</summary>
    None = 0,

    /// <summary>The candidate tenant identifier is null, empty, or consists exclusively of whitespace.</summary>
    NullOrEmpty = 1,

    /// <summary>The candidate tenant identifier matches an AD-23 reserved platform name.</summary>
    ReservedPlatformName = 2,

    /// <summary>The candidate tenant identifier begins with an AD-23 reserved platform prefix.</summary>
    ReservedPlatformPrefix = 3,

    /// <summary>The candidate tenant identifier does not have the required exact length of 20 ASCII characters.</summary>
    InvalidLength = 4,

    /// <summary>The candidate tenant identifier does not begin with an allowed lowercase ASCII Crockford letter.</summary>
    InvalidLeadingCharacter = 5,

    /// <summary>The candidate tenant identifier contains a character outside the allowed lowercase ASCII Crockford alphabet.</summary>
    InvalidCharacter = 6,
}
