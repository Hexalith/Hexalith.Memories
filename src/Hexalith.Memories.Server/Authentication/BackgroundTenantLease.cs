// <copyright file="BackgroundTenantLease.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication;

using Hexalith.Memories.Server.Authentication.Durable;
using Hexalith.Memories.Server.Workflows;

using Microsoft.AspNetCore.DataProtection;

/// <summary>Bounds a worker operation by the earlier of grant and operator evidence expiry.</summary>
public sealed class BackgroundTenantLease : IDisposable
{
    private readonly TrustedInternalPrincipal _principal;
    private readonly TimeProvider _clock;
    private readonly IDataProtectionProvider _protection;
    private readonly CancellationTokenSource _deadline;
    private readonly CancellationTokenSource _linked;

    /// <summary>Binds the verified identity to this operation and its caller cancellation.</summary>
    internal BackgroundTenantLease(string worker, TrustedInternalPrincipal principal, TimeProvider clock,
        IDataProtectionProvider protection, CancellationTokenSource deadline, CancellationToken cancellationToken)
    {
        Binding = new(principal.TenantId, principal.CanonicalPrincipal, worker);
        _principal = principal;
        _clock = clock;
        _protection = protection;
        _deadline = deadline;
        _linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, cancellationToken);
    }

    /// <summary>Gets the exact initiating worker and tenant for comparison on subsequent units.</summary>
    internal WorkflowBinding Binding { get; }

    /// <summary>Gets the cancellation token after checking both clocks at dispatch.</summary>
    internal CancellationToken Token
    {
        get
        {
            if (!AdmissionAuthorityFreshness.IsFresh(_principal, _clock))
            {
                _deadline.Cancel();
            }

            _linked.Token.ThrowIfCancellationRequested();
            return _linked.Token;
        }
    }

    /// <summary>Seals the initiating grant for exactly one retry instance.</summary>
    internal string SealRetry(string instanceId)
    {
        _ = Token;
        return Binding.Seal(_protection, nameof(NaturalLanguageEmbeddingRetryWorkflow), instanceId);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _linked.Dispose();
        _deadline.Dispose();
    }
}
