// <copyright file="DaprApplicationTokenMiddleware.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.ServiceDefaults.Security;

using System.Security.Cryptography;
using System.Text;

using Hexalith.Memories.ServiceDefaults.Health;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

/// <summary>Validates the token DAPR attaches to every sidecar-to-application request.</summary>
/// <param name="next">The next middleware in the request pipeline.</param>
/// <param name="configuration">Host configuration that may carry the test-host token override.</param>
/// <param name="environment">The host environment. Production and Qualification use the process token.</param>
public sealed class DaprApplicationTokenMiddleware(
    RequestDelegate next,
    IConfiguration configuration,
    IHostEnvironment environment)
{
    /// <summary>The environment variable containing the sidecar-to-application token.</summary>
    public const string AppApiTokenEnvironmentVariable = "APP_API_TOKEN";

    /// <summary>
    /// Host configuration key that overrides <see cref="AppApiTokenEnvironmentVariable"/> in test hosts.
    /// An empty setting isolates those hosts from process-wide environment changes. Production and
    /// Qualification ignore this key and reject it at startup when Service Defaults are registered.
    /// </summary>
    public const string AppApiTokenOverrideConfigurationKey = "Hexalith:Dapr:ApplicationTokenOverride";

    /// <summary>The HTTP header used by DAPR for application-token authentication.</summary>
    public const string DaprApiTokenHeader = "dapr-api-token";

    private const string QualificationEnvironmentName = "Qualification";
    private static readonly object VerifiedApplicationToken = new();

    /// <summary>Reports positive app-token verification performed by this middleware on the current request.</summary>
    /// <param name="context">The current request context.</param>
    /// <returns>Whether a configured receiver app token matched the single supplied token.</returns>
    public static bool IsVerified(HttpContext context)
        => context.Items.ContainsKey(VerifiedApplicationToken);

    /// <summary>Reports whether the receiver can positively verify an application token.</summary>
    /// <param name="configuration">The host configuration.</param>
    /// <param name="environment">The host environment.</param>
    /// <returns>Whether a receiver token is configured.</returns>
    public static bool IsConfigured(IConfiguration configuration, IHostEnvironment environment)
        => !string.IsNullOrWhiteSpace(ResolveApplicationTokenOverride(configuration, environment)
            ?? Environment.GetEnvironmentVariable(AppApiTokenEnvironmentVariable));

    // The override is read once, so a configuration reload cannot change the
    // security boundary. APP_API_TOKEN stays a per-request read of process state, preserving the
    // existing behavior for hosts and tests that set it after the pipeline is built.
    private readonly string? _applicationTokenOverride = ResolveApplicationTokenOverride(configuration, environment);
    private readonly bool _requiresApplicationToken = environment.IsEnvironment(QualificationEnvironmentName);

    /// <summary>Validates the DAPR application token before invoking the next middleware.</summary>
    /// <param name="context">The current request context.</param>
    /// <returns>A task representing request processing.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (IsPodProbe(context.Request.Path))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        string? expectedToken = _applicationTokenOverride
            ?? Environment.GetEnvironmentVariable(AppApiTokenEnvironmentVariable);
        bool tokenConfigured = !string.IsNullOrWhiteSpace(expectedToken);
        var suppliedToken = context.Request.Headers[DaprApiTokenHeader];
        bool verified = tokenConfigured && suppliedToken.Count == 1
            && TokensMatch(expectedToken!, suppliedToken.ToString());
        bool tokenAccepted = verified || (!tokenConfigured && !_requiresApplicationToken);
        if (!tokenAccepted)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(
                new
                {
                    type = "https://hexalith.io/problems/dapr-application-token",
                    title = "Unauthorized",
                    status = StatusCodes.Status401Unauthorized,
                    detail = "The DAPR application token is missing or invalid.",
                },
                context.RequestAborted).ConfigureAwait(false);
            return;
        }

        if (verified)
        {
            context.Items[VerifiedApplicationToken] = true;
        }

        await next(context).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads <see cref="AppApiTokenOverrideConfigurationKey"/> with a direct key lookup. Only a non-null
    /// value counts as an override: an absent key, a null value, or a section that holds only child keys
    /// is no override. An empty string is an override.
    /// </summary>
    /// <param name="configuration">The configuration to read.</param>
    /// <returns>The configured override, or <see langword="null"/> when none is configured.</returns>
    internal static string? ReadApplicationTokenOverride(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration[AppApiTokenOverrideConfigurationKey];
    }

    /// <summary>Identifies environments with mandatory DAPR token authentication.</summary>
    /// <param name="environment">The host environment.</param>
    /// <returns>Whether both DAPR tokens must be configured.</returns>
    internal static bool RequiresDaprTokens(IHostEnvironment environment)
        => environment.IsProduction() || environment.IsEnvironment(QualificationEnvironmentName);

    private static bool IsPodProbe(PathString path)
        => path.StartsWithSegments(HealthEndpointPaths.Health)
        || path.StartsWithSegments(HealthEndpointPaths.Alive)
        || path.StartsWithSegments(HealthEndpointPaths.Ready);

    /// <summary>
    /// Reads the override only in environments that allow test-host token configuration.
    /// </summary>
    /// <param name="configuration">Host configuration.</param>
    /// <param name="environment">The host environment.</param>
    /// <returns>The permitted override when configured; otherwise <see langword="null"/>.</returns>
    private static string? ResolveApplicationTokenOverride(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        return RequiresDaprTokens(environment) ? null : ReadApplicationTokenOverride(configuration);
    }

    private static bool TokensMatch(string expectedToken, string suppliedToken)
    {
        byte[] expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expectedToken));
        byte[] suppliedHash = SHA256.HashData(Encoding.UTF8.GetBytes(suppliedToken));
        return CryptographicOperations.FixedTimeEquals(expectedHash, suppliedHash);
    }
}
