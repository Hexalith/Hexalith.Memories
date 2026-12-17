// <copyright file="CaseAndMemoryUnitIdIssuer.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Identifiers;

using System.Security.Cryptography;
using System.Text;

using BaUlid = ByteAether.Ulid.Ulid;

/// <summary>Issues canonical case and memory-unit identities for Server producers and workflows.</summary>
internal static class CaseAndMemoryUnitIdIssuer
{
    private static readonly BaUlid.GenerationOptions Options = new()
    {
        Monotonicity = BaUlid.GenerationOptions.MonotonicityOptions.MonotonicIncrement,
    };

    /// <summary>Issues a fresh time-ordered identifier.</summary>
    internal static string Issue() => BaUlid.New(Options).ToString();

    /// <summary>Issues a stable opaque identifier for a domain-separated, ordinal scoped identity.</summary>
    internal static string Derive(string scopedIdentity)
        => BaUlid.New(SHA256.HashData(Encoding.UTF8.GetBytes(scopedIdentity)).AsSpan(0, 16)).ToString();

    /// <summary>Issues an independent identifier from orchestration time and deterministic workflow entropy.</summary>
    internal static string IssueForWorkflow(DateTimeOffset orchestrationTime, Guid replayStableEntropy)
        => BaUlid.New(orchestrationTime, replayStableEntropy.ToByteArray()).ToString();
}
