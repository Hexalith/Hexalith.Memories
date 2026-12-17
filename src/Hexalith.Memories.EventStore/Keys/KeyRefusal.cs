// <copyright file="KeyRefusal.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.EventStore.Keys;

/// <summary>Non-reflecting diagnostic codes with remedies in the EventStore README.</summary>
internal enum KeyRefusal
{
    /// <summary>The key is available.</summary>
    None,

    /// <summary>Unregistered family tag.</summary>
    UnknownFamily,

    /// <summary>Invalid issued tenant.</summary>
    InvalidTenant,

    /// <summary>Invalid issued case.</summary>
    InvalidCase,

    /// <summary>Source outside the canonical URI-reference grammar.</summary>
    InvalidSource,

    /// <summary>Event ID outside the visible ASCII contract.</summary>
    InvalidId,

    /// <summary>The complete rendering exceeds the destination budget.</summary>
    DestinationOverflow,

    /// <summary>Another canonical owner has reserved this digest for the tenant.</summary>
    DigestCollision,

    /// <summary>State could not prove an owner.</summary>
    OwnershipUnconfirmed,
}
