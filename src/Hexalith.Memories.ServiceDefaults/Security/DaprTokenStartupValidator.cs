// <copyright file="DaprTokenStartupValidator.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.ServiceDefaults.Security;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Fails Production and Qualification startup when either required DAPR authentication token is absent
/// or when the test-host application-token override is configured.
/// </summary>
/// <param name="environment">The host environment.</param>
/// <param name="configuration">Host configuration checked for the application-token override.</param>
internal sealed class DaprTokenStartupValidator(IHostEnvironment environment, IConfiguration configuration) : IHostedService
{
    internal const string DaprApiTokenEnvironmentVariable = "DAPR_API_TOKEN";

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!DaprApplicationTokenMiddleware.RequiresDaprTokens(environment))
        {
            return Task.CompletedTask;
        }

        List<string> missing = [];
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(
            DaprApplicationTokenMiddleware.AppApiTokenEnvironmentVariable)))
        {
            missing.Add(DaprApplicationTokenMiddleware.AppApiTokenEnvironmentVariable);
        }

        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(DaprApiTokenEnvironmentVariable)))
        {
            missing.Add(DaprApiTokenEnvironmentVariable);
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"{environment.EnvironmentName} DAPR token authentication requires non-empty {string.Join(" and ", missing)} values.");
        }

        // Both configuration-key forms help operators find and remove the setting.
        // The value may be a token, so the error reports only the key.
        if (DaprApplicationTokenMiddleware.ReadApplicationTokenOverride(configuration) is not null)
        {
            const string Key = DaprApplicationTokenMiddleware.AppApiTokenOverrideConfigurationKey;
            throw new InvalidOperationException(
                $"{environment.EnvironmentName} hosts must not configure {Key} (environment variable "
                + $"{Key.Replace(":", "__", StringComparison.Ordinal)}). "
                + "It is a test-host seam; remove it so the DAPR application token is enforced from "
                + $"{DaprApplicationTokenMiddleware.AppApiTokenEnvironmentVariable}.");
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
