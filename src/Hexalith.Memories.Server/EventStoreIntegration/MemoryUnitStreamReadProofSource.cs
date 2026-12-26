// <copyright file="MemoryUnitStreamReadProofSource.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using System.Security.Cryptography;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.Memories.EventStore.Domain;
using Hexalith.Memories.Server.Hosting;

using Microsoft.Extensions.Logging.Abstractions;

/// <summary>Binds native stream reads for accepted ingestion to the exact memory-unit and case domains.</summary>
/// <param name="workload">The enrolled Server workload.</param>
/// <param name="privateKey">The independently configured bound stream-read signing key.</param>
/// <param name="clock">The proof lifetime clock.</param>
/// <param name="logger">Optional diagnostic logger that records secret-safe failure warnings.</param>
internal sealed partial class MemoryUnitStreamReadProofSource(
    string workload,
    string privateKey,
    TimeProvider clock,
    ILogger<MemoryUnitStreamReadProofSource>? logger = null)
    : IEventStoreGatewayStreamReadProofSource
{
    private readonly ILogger _logger = logger ?? NullLogger<MemoryUnitStreamReadProofSource>.Instance;
    private readonly bool _hasKey = !string.IsNullOrWhiteSpace(privateKey);
    private readonly bool _hasValidKey = !string.IsNullOrWhiteSpace(privateKey)
        && BoundProofKeyValidator.TryValidatePrivateKey(
            privateKey,
            BoundProofKeyValidator.StreamReadPrivateKeyConfigKey,
            out _,
            out _);

    /// <inheritdoc/>
    public ValueTask<string?> IssueAsync(StreamReadRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Domain is not (MemoriesDomain.MemoryUnits or MemoriesDomain.Cases))
        {
            LogDisallowedDomain(_logger, request.Domain);
            return ValueTask.FromResult<string?>(null);
        }

        if (!_hasKey)
        {
            LogMissingPrivateKey(_logger, request.Domain, "missing-key");
            return ValueTask.FromResult<string?>(null);
        }

        if (!_hasValidKey)
        {
            LogProofIssuanceFailed(_logger, request.Domain, "invalid-private-key");
            return ValueTask.FromResult<string?>(null);
        }

        try
        {
            return ValueTask.FromResult<string?>(BoundStreamReadProof.Issue(request, workload, privateKey, clock.GetUtcNow()));
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or CryptographicException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LogProofIssuanceFailed(_logger, request.Domain, exception.GetType().Name);
            return ValueTask.FromResult<string?>(null);
        }
    }

    [LoggerMessage(
        EventId = 34302,
        Level = LogLevel.Warning,
        Message = "Bound stream-read proof issuance refused for disallowed domain {Domain}; only memories-memory-units and memories-cases are permitted.")]
    private static partial void LogDisallowedDomain(ILogger logger, string domain);

    [LoggerMessage(
        EventId = 34303,
        Level = LogLevel.Warning,
        Message = "Bound stream-read proof issuance failed closed for domain {Domain} because Authentication:BoundStreamRead:PrivateKey is not configured (reason: {Reason}).")]
    private static partial void LogMissingPrivateKey(ILogger logger, string domain, string reason);

    [LoggerMessage(
        EventId = 34304,
        Level = LogLevel.Warning,
        Message = "Bound stream-read proof issuance failed closed for domain {Domain} using Authentication:BoundStreamRead:PrivateKey (reason: {Reason}).")]
    private static partial void LogProofIssuanceFailed(ILogger logger, string domain, string reason);
}
