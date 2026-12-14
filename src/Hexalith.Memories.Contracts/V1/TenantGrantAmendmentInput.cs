// <copyright file="TenantGrantAmendmentInput.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Contracts.V1;

using System.Text.Json.Serialization;

/// <summary>Changes one live tenant grant against a specific observed revision.</summary>
/// <param name="AmendmentId">The caller's stable, tenant-scoped retry identifier.</param>
/// <param name="ExpectedRevision">The prior revision, initially zero.</param>
/// <param name="Add">The enumerated app IDs to grant.</param>
/// <param name="Remove">The enumerated app IDs to revoke.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TenantGrantAmendmentInput(
    [property: JsonRequired] string AmendmentId,
    [property: JsonRequired] long ExpectedRevision,
    [property: JsonRequired] IReadOnlyList<string> Add,
    [property: JsonRequired] IReadOnlyList<string> Remove);
