// <copyright file="ProvisionFalkorDbActivity.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Activities.Tenants;

using System.Diagnostics;

using Dapr.Workflow;
using Hexalith.Memories.Server.Authentication.Durable;

using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.Server.Tenants;

using Microsoft.Extensions.Logging;

using StackExchange.Redis;

/// <summary>DAPR Workflow activity that creates a FalkorDB graph for a tenant.</summary>
public sealed partial class ProvisionFalkorDbActivity : WorkflowActivity<TenantProvisioningInput, bool>
{
    private readonly IConnectionMultiplexer _falkorDb;
    private readonly TenantRegistryService _registry;
    private readonly ILogger<ProvisionFalkorDbActivity> _logger;

    /// <summary>Initializes a new instance of the <see cref="ProvisionFalkorDbActivity"/> class.</summary>
    /// <param name="falkorDb">The FalkorDB connection multiplexer.</param>
    /// <param name="registry">The tenant registry service.</param>
    /// <param name="logger">The logger instance.</param>
    public ProvisionFalkorDbActivity(
        [FromKeyedServices("falkordb")] IConnectionMultiplexer falkorDb,
        TenantRegistryService registry,
        ILogger<ProvisionFalkorDbActivity> logger)
    {
        _falkorDb = falkorDb;
        _registry = registry;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override Task<bool> RunAsync(WorkflowActivityContext context, TenantProvisioningInput input)
        => ProvisioningActivityOwnership.ExecuteMutationAsync(_registry, context, input, () => ProvisionAsync(input));

    private async Task ProvisionAsync(TenantProvisioningInput input)
    {
        long startTimestamp = Stopwatch.GetTimestamp();

        NFalkorDB.FalkorDB falkor = new(_falkorDb.GetDatabase());
        string graphId = input.TenantId;

        // Check for existing data and initialize under one graph write lock.
        // Creating and deleting the marker persists a new graph while leaving it empty.
        ActivityAuthority.Checkpoint();
        NFalkorDB.ResultSet result = await falkor.SelectGraph(graphId).QueryAsync("""
            OPTIONAL MATCH (existing)
            WITH existing LIMIT 1
            WITH existing WHERE existing IS NULL
            CREATE (n:_SystemInit {ts: timestamp()})
            WITH n DELETE n RETURN 1
            """).ConfigureAwait(false);
        if (!result.Any())
        {
            throw new DefinitiveProvisioningFailureException("The existing FalkorDB graph contains data.");
        }

        LogGraphCreated(_logger, graphId, input.TenantId);
        LogActivityAudit(
            _logger,
            input.TenantId,
            nameof(ProvisionFalkorDbActivity),
            "success",
            Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds,
            DateTimeOffset.UtcNow);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "FalkorDB graph '{GraphId}' created for tenant '{TenantId}'")]
    private static partial void LogGraphCreated(ILogger logger, string graphId, string tenantId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Tenant provisioning activity {ActivityName} completed for tenant '{TenantId}' with result {Result} in {DurationMs} ms at {Timestamp:O}")]
    private static partial void LogActivityAudit(
        ILogger logger,
        string tenantId,
        string activityName,
        string result,
        double durationMs,
        DateTimeOffset timestamp);
}
