// <copyright file="IngestionSchedulingLease.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Admission;

/// <summary>Owns the bounded start of one accepted ingestion in the tenant quota actor.</summary>
/// <param name="Owner">The opaque token that alone can release the lease.</param>
/// <param name="ExpiresAt">The actor clock's deadline for recovery by another owner.</param>
internal sealed record IngestionSchedulingLease(string Owner, DateTimeOffset ExpiresAt);
