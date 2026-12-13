// <copyright file="RoutedTenantProvisioningStartupService.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.EventStoreIntegration;

using Hexalith.Memories.EventStore;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>Reports refused startup provisioning for configured routing targets.</summary>
internal sealed partial class RoutedTenantProvisioningStartupService(
    IOptionsMonitor<TenantEventRoutingOptions> options,
    ILogger<RoutedTenantProvisioningStartupService> logger) : IHostedService
{
    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        TenantEventRoutingOptions routing = options.CurrentValue;
        if (routing.AutoProvisionRoutedTenants)
        {
            foreach (string _ in routing.SourceToTenantMap.Values.Distinct(StringComparer.Ordinal))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                LogStartupProvisioningRefused(logger);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(EventId = 9198, Level = LogLevel.Warning,
        Message = "Routed tenant provisioning at startup was refused. An authorized operator must request provisioning.")]
    private static partial void LogStartupProvisioningRefused(ILogger logger);
}
