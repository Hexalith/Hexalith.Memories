// <copyright file="BoundStreamReadKeyMissingWarning.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.Server.Hosting;

/// <summary>
/// Warns once at startup when production EventStore registration starts without a configured
/// <c>Authentication:BoundStreamRead:PrivateKey</c>, so authoritative stream reads will fail closed.
/// </summary>
/// <remarks>The warning names the configuration key and environment variable only and never logs secret material.</remarks>
/// <param name="configuration">The application configuration.</param>
/// <param name="logger">The logger that receives the warning.</param>
internal sealed partial class BoundStreamReadKeyMissingWarning(
    IConfiguration configuration,
    ILogger<BoundStreamReadKeyMissingWarning> logger) : IHostedService
{
    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(configuration[BoundProofKeyValidator.StreamReadPrivateKeyConfigKey]))
        {
            LogStreamReadKeyMissing(logger);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(
        EventId = 34301,
        Level = LogLevel.Warning,
        Message = "Authoritative EventStore stream reads will fail closed because Authentication:BoundStreamRead:PrivateKey (environment variable Authentication__BoundStreamRead__PrivateKey) is not configured.")]
    private static partial void LogStreamReadKeyMissing(ILogger logger);
}
