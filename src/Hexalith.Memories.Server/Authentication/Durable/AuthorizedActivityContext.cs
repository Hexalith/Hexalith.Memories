// <copyright file="AuthorizedActivityContext.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Authentication.Durable;

using Dapr.Workflow.Abstractions;
using Dapr.Workflow;

using Hexalith.Memories.Contracts.V1;

/// <summary>Preserves Dapr delivery identity while linking cancellation to the authority window.</summary>
internal sealed class AuthorizedActivityContext(WorkflowActivityContext inner, CancellationToken token, TenantDeletionInput? deletion) : WorkflowActivityContext
{
    /// <summary>Gets the authorized deletion claim for atomic registry removal.</summary>
    internal TenantDeletionInput? Deletion { get; } = deletion;

    /// <inheritdoc/>
    public override TaskIdentifier Identifier => inner.Identifier;

    /// <inheritdoc/>
    public override string TaskExecutionKey => inner.TaskExecutionKey;

    /// <inheritdoc/>
    public override string InstanceId => inner.InstanceId;

    /// <inheritdoc/>
    public override int ScheduledEventId => inner.ScheduledEventId;

    /// <inheritdoc/>
    public override CancellationToken CancellationToken => token;
}
