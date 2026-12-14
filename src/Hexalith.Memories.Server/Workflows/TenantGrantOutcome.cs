// <copyright file="TenantGrantOutcome.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Workflows;

/// <summary>Separates an explicit aggregate refusal from an unverified outcome.</summary>
internal enum TenantGrantOutcome
{
    /// <summary>No definitive result is available.</summary>
    Unconfirmed,

    /// <summary>The aggregate refused the decision.</summary>
    Refused,

    /// <summary>The committed grant was verified by strong read.</summary>
    Verified,
}
