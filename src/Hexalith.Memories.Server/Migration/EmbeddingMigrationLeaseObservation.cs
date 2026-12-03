// <copyright file="EmbeddingMigrationLeaseObservation.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Migration;

/// <summary>Redacted disposition of an embedding migration guard and owner lease observation.</summary>
internal enum EmbeddingMigrationLeaseObservation
{
    /// <summary>The marker is absent or terminal according to the write guard.</summary>
    NotActive,

    /// <summary>An active marker has a matching, unexpired lease.</summary>
    Owned,

    /// <summary>An active marker has no current lease for its owner.</summary>
    Unowned,

    /// <summary>The state could not be verified and must not be interpreted as safe to clear.</summary>
    Unverified,
}
