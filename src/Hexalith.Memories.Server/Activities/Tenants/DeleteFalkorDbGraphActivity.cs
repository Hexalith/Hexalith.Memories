// <copyright file="DeleteFalkorDbGraphActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>Compensation activity that deletes a FalkorDB graph for a tenant.</summary>
public sealed partial class DeleteFalkorDbGraphActivity : WorkflowActivity<TenantProvisioningInput, bool>
{
    private readonly IConnectionMultiplexer _falkorDb;
    private readonly TenantRegistryService _registry;
    private readonly ILogger<DeleteFalkorDbGraphActivity> _logger;

    /// <summary>Initializes a new instance of the <see cref="DeleteFalkorDbGraphActivity"/> class.</summary>
    /// <param name="falkorDb">The FalkorDB connection multiplexer.</param>
    /// <param name="registry">The tenant registry service.</param>
    /// <param name="logger">The logger instance.</param>
    public DeleteFalkorDbGraphActivity(
        [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
        TenantRegistryService registry,
        ILogger<DeleteFalkorDbGraphActivity> logger)
    {
        _falkorDb = falkorDb;
        _registry = registry;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override Task<bool> RunAsync(WorkflowActivityContext context, TenantProvisioningInput input)
        => ProvisioningActivityOwnership.ExecuteMutationAsync(_registry, context, input, () => DeleteAsync(input), isCompensation: true);

    private async Task DeleteAsync(TenantProvisioningInput input)
    {

        try
        {
            NFalkorDB.FalkorDB falkor = new(_falkorDb.GetDatabase());
            ActivityAuthority.Checkpoint();
            await falkor.SelectGraph(input.TenantId).QueryAsync("MATCH (n) DETACH DELETE n").ConfigureAwait(false);
            LogGraphDeleted(_logger, input.TenantId);
        }
        catch (RedisServerException ex) when (IsGraphNotFoundError(ex))
        {
            // Graph may not exist — swallow gracefully
            LogGraphNotFound(_logger, input.TenantId);
        }

    }

    [LoggerMessage(Level = LogLevel.Information, Message = "FalkorDB graph deleted for tenant '{TenantId}'")]
    private static partial void LogGraphDeleted(ILogger logger, string tenantId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "FalkorDB graph not found for tenant '{TenantId}' — nothing to delete")]
    private static partial void LogGraphNotFound(ILogger logger, string tenantId);

    private static bool IsGraphNotFoundError(RedisServerException ex)
        => ex.Message.Contains("Graph not found", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("ERR Invalid graph operation", StringComparison.OrdinalIgnoreCase);
}
