// <copyright file="MemoryUnitStreamReadProofSource.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using System.Security.Cryptography;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.EventStore.Domain;

/// <summary>Binds native stream reads for accepted ingestion to the exact memory-unit and case domains.</summary>
/// <param name="workload">The enrolled Server workload.</param>
/// <param name="privateKey">The independently configured bound stream-read signing key.</param>
/// <param name="clock">The proof lifetime clock.</param>
internal sealed class MemoryUnitStreamReadProofSource(string workload, string privateKey, TimeProvider clock)
    : IEventStoreGatewayStreamReadProofSource
{
    /// <inheritdoc/>
    public ValueTask<string?> IssueAsync(StreamReadRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Domain is not (MemoriesDomain.MemoryUnits or MemoriesDomain.Cases))
        {
            return ValueTask.FromResult<string?>(null);
        }

        try
        {
            return ValueTask.FromResult<string?>(BoundStreamReadProof.Issue(request, workload, privateKey, clock.GetUtcNow()));
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or CryptographicException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<string?>(null);
        }
    }
}
