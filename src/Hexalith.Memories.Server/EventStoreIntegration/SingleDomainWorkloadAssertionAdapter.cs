// <copyright file="SingleDomainWorkloadAssertionAdapter.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.EventStore.Client.Gateway;

/// <summary>
/// Pins domainless workload assertion requests (such as workload command-status lookups) to one exact domain
/// when delegating to a multi-domain <see cref="IEventStoreGatewayWorkloadAssertionSource"/>.
/// </summary>
internal sealed class SingleDomainWorkloadAssertionAdapter : IEventStoreGatewayWorkloadAssertionSource
{
    private readonly IEventStoreGatewayWorkloadAssertionSource _inner;
    private readonly string _domain;

    /// <summary>Initializes a new instance of the <see cref="SingleDomainWorkloadAssertionAdapter"/> class.</summary>
    /// <param name="inner">The underlying workload assertion source.</param>
    /// <param name="domain">The exact EventStore domain to bind when callers omit a domain.</param>
    public SingleDomainWorkloadAssertionAdapter(
        IEventStoreGatewayWorkloadAssertionSource inner,
        string domain)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        _inner = inner;
        _domain = domain;
    }

    /// <inheritdoc/>
    public ValueTask<string?> IssueAsync(string operation, string tenant, CancellationToken cancellationToken)
        => _inner.IssueAsync(operation, tenant, _domain, cancellationToken);

    /// <inheritdoc/>
    public ValueTask<string?> IssueAsync(string operation, string tenant, string domain, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        if (!string.Equals(domain, _domain, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"SingleDomainWorkloadAssertionAdapter is bound to domain '{_domain}' and cannot issue assertions for '{domain}'.");
        }

        return _inner.IssueAsync(operation, tenant, _domain, cancellationToken);
    }
}
