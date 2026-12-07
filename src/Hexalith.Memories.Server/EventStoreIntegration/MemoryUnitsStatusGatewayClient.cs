// <copyright file="MemoryUnitsStatusGatewayClient.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.Options;

/// <summary>
/// Single-domain <c>memories-memory-units</c> gateway status client that resolves a fresh
/// <see cref="HttpClient"/> from <see cref="IHttpClientFactory"/> per status query rather than capturing
/// a long-lived <see cref="HttpClient"/> inside a singleton.
/// </summary>
internal sealed class MemoryUnitsStatusGatewayClient : IEventStoreGatewayClient
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _httpClientName;
    private readonly IOptions<EventStoreGatewayClientOptions> _options;
    private readonly IEventStoreGatewayWorkloadAssertionSource? _workloadAssertions;

    /// <summary>Initializes a new instance of the <see cref="MemoryUnitsStatusGatewayClient"/> class.</summary>
    /// <param name="httpClientFactory">Factory used to create a fresh <see cref="HttpClient"/> per status request.</param>
    /// <param name="httpClientName">The named HTTP client configured with EventStore gateway routing.</param>
    /// <param name="options">EventStore gateway client options.</param>
    /// <param name="workloadAssertions">Optional single-domain workload assertion source.</param>
    public MemoryUnitsStatusGatewayClient(
        IHttpClientFactory httpClientFactory,
        string httpClientName,
        IOptions<EventStoreGatewayClientOptions> options,
        IEventStoreGatewayWorkloadAssertionSource? workloadAssertions = null)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentException.ThrowIfNullOrWhiteSpace(httpClientName);
        ArgumentNullException.ThrowIfNull(options);
        _httpClientFactory = httpClientFactory;
        _httpClientName = httpClientName;
        _options = options;
        _workloadAssertions = workloadAssertions;
    }

    /// <inheritdoc/>
    public async Task<CommandStatusQueryResponse?> GetWorkloadCommandStatusAsync(
        string tenant,
        string messageId,
        CancellationToken cancellationToken = default)
    {
        using HttpClient httpClient = _httpClientFactory.CreateClient(_httpClientName);
        var client = new EventStoreGatewayClient(httpClient, _options, _workloadAssertions);
        return _workloadAssertions is not null
            ? await client.GetWorkloadCommandStatusAsync(tenant, messageId, cancellationToken).ConfigureAwait(false)
            : await client.GetCommandStatusAsync(messageId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<CommandStatusQueryResponse?> GetCommandStatusAsync(
        string messageId,
        CancellationToken cancellationToken = default)
    {
        using HttpClient httpClient = _httpClientFactory.CreateClient(_httpClientName);
        var client = new EventStoreGatewayClient(httpClient, _options, _workloadAssertions);
        return await client.GetCommandStatusAsync(messageId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<SubmitCommandResponse> SubmitCommandAsync(
        SubmitCommandRequest request,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("MemoryUnitsStatusGatewayClient supports command status queries only.");

    /// <inheritdoc/>
    public Task<EventStoreQueryResult> SubmitQueryAsync(
        SubmitQueryRequest request,
        string? ifNoneMatch = null,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("MemoryUnitsStatusGatewayClient supports command status queries only.");

    /// <inheritdoc/>
    public Task<EventStoreQueryResult<T>> SubmitQueryAsync<T>(
        SubmitQueryRequest request,
        string? ifNoneMatch = null,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("MemoryUnitsStatusGatewayClient supports command status queries only.");

    /// <inheritdoc/>
    public Task<StreamReadPage> ReadStreamAsync(
        StreamReadRequest request,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("MemoryUnitsStatusGatewayClient supports command status queries only.");
}
