// <copyright file="InitializeTenantRegistryActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Domain.Aggregates;
using Hexalith.Memories.Server.Tenants;
using Hexalith.Memories.Server.Workflows;

using Microsoft.Extensions.Logging;

/// <summary>DAPR Workflow activity that atomically checks tenant existence and registers if not found.
/// Handles DAPR Workflow replay safety by treating Provisioning status as an in-flight replay.</summary>
public sealed partial class InitializeTenantRegistryActivity : WorkflowActivity<InitializeTenantRegistryInput, TenantInfo>
{
    private readonly TenantRegistryService _registry;
    private readonly ILogger<InitializeTenantRegistryActivity> _logger;

    /// <summary>Initializes a new instance of the <see cref="InitializeTenantRegistryActivity"/> class.</summary>
    /// <param name="registry">The tenant registry service.</param>
    /// <param name="logger">The logger instance.</param>
    public InitializeTenantRegistryActivity(TenantRegistryService registry, ILogger<InitializeTenantRegistryActivity> logger)
    {
        _registry = registry;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override async Task<TenantInfo> RunAsync(WorkflowActivityContext context, InitializeTenantRegistryInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!ProvisioningInitiationEvidence.IsValidOperator(input.InitiatingPrincipal, input.OperatorArtifactRevision)
            || !MemoriesTenantAggregate.IsIdentityFingerprint(input.InitiatingIdentityFingerprint)
            || !MemoriesTenantAggregate.IsCanonicalProvisioningTenant(input.BoundTenantId)
            || input.BoundTenantId != input.TenantId
            || string.IsNullOrWhiteSpace(input.WorkflowInstanceId)
            || input.WorkflowInstanceId != context.InstanceId)
        {
            throw new InvalidOperationException("OPERATOR_FORBIDDEN");
        }

        TenantRegistryEntry entry = await _registry
            .RegisterOrGetTenantEntryAsync(
                input.TenantId,
                input.DisplayName,
                input.WorkflowInstanceId,
                input.InitiatingPrincipal!,
                input.InitiatingIdentityFingerprint!,
                input.OperatorArtifactRevision!.Value,
                input.ExpectedPreviousProvisioningAttemptId,
                ActivityAuthority.Token,
                input.GrantAppIds)
            .ConfigureAwait(false);
        LogTenantInitialized(_logger, input.TenantId);
        return entry.Tenant;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Tenant '{TenantId}' initialized in registry with Provisioning status")]
    private static partial void LogTenantInitialized(ILogger logger, string tenantId);
}
