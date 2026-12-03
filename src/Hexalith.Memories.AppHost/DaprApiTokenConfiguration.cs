// <copyright file="DaprApiTokenConfiguration.cs" company="ITANEO">
// Copyright (c) ITANEO (https://www.itaneo.com). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Memories.AppHost;

/// <summary>Resolves and scopes the opt-in Dapr API token pair for the local AppHost.</summary>
internal static class DaprApiTokenConfiguration
{
    /// <summary>The environment variable that selects the token mode.</summary>
    internal const string ModeVariable = "DAPR_API_TOKEN_MODE";

    /// <summary>The mode value that requires Dapr API tokens.</summary>
    internal const string EnabledMode = "enabled";

    /// <summary>The explicit mode value that keeps Dapr API tokens disabled.</summary>
    internal const string DisabledMode = "disabled";

    /// <summary>The environment variable that daprd and app-to-sidecar clients consume.</summary>
    internal const string DaprTokenVariable = "DAPR_API_TOKEN";

    /// <summary>The environment variable that daprd and sidecar-to-app clients consume.</summary>
    internal const string AppTokenVariable = "APP_API_TOKEN";

    /// <summary>The in-process test host's configuration key for token mode.</summary>
    internal const string ScopedModeKey = "Memories:AppHost:DaprAuth:Mode";

    /// <summary>The in-process test host's configuration key for the sidecar token.</summary>
    internal const string ScopedDaprTokenKey = "Memories:AppHost:DaprAuth:SidecarToken";

    /// <summary>The in-process test host's configuration key for the application token.</summary>
    internal const string ScopedAppTokenKey = "Memories:AppHost:DaprAuth:ApplicationToken";

    /// <summary>Captures the legacy standalone inputs, removing both credentials from the AppHost process.</summary>
    /// <param name="readEnvironment">Reads an environment variable by name.</param>
    /// <param name="writeEnvironment">Writes or removes an environment variable by name.</param>
    /// <param name="environmentVariableNames">Snapshot of the present variable names, including configuration aliases.</param>
    /// <returns>The pair to forward only to Dapr applications and sidecars.</returns>
    /// <remarks>Call only in the dedicated AppHost process, before building or starting child processes.</remarks>
    internal static (string? DaprApiToken, string? AppApiToken) CaptureStandaloneEnvironment(
        Func<string, string?> readEnvironment,
        Action<string, string?> writeEnvironment,
        IEnumerable<string> environmentVariableNames)
    {
        ArgumentNullException.ThrowIfNull(readEnvironment);
        ArgumentNullException.ThrowIfNull(writeEnvironment);
        ArgumentNullException.ThrowIfNull(environmentVariableNames);

        // DCP takes a snapshot of the AppHost environment before resource-level callbacks run.
        // An unset mode must also scrub the unused legacy values before DCP can inherit them.
        try
        {
            return Resolve(readEnvironment);
        }
        finally
        {
            foreach (string name in environmentVariableNames.Where(IsCredentialEnvironmentVariable)
                .Concat([DaprTokenVariable, AppTokenVariable]).Distinct(StringComparer.Ordinal))
            {
                writeEnvironment(name, null);
            }
        }
    }

    /// <summary>Resolves non-ambient credentials for an AppHost running inside a test process.</summary>
    /// <param name="readConfiguration">Reads from the fixture's AppHost configuration.</param>
    /// <param name="environmentVariableNames">Snapshot of the parent process's present environment variable names.</param>
    /// <returns>The explicitly scoped pair, or null values when disabled.</returns>
    internal static (string? DaprApiToken, string? AppApiToken) ResolveInProcess(
        Func<string, string?> readConfiguration,
        IEnumerable<string> environmentVariableNames)
    {
        ArgumentNullException.ThrowIfNull(readConfiguration);
        ArgumentNullException.ThrowIfNull(environmentVariableNames);

        if (environmentVariableNames.Any(IsCredentialEnvironmentVariable))
        {
            throw new InvalidOperationException(
                $"Unset {DaprTokenVariable} and {AppTokenVariable}, including internal AppHost token aliases, before running the in-process Memories AppHost. "
                + $"For token-enabled integration tests, set only {ModeVariable}={EnabledMode}; the fixture supplies the credentials.");
        }

        return Resolve(name => readConfiguration(name switch
        {
            ModeVariable => ScopedModeKey,
            DaprTokenVariable => ScopedDaprTokenKey,
            AppTokenVariable => ScopedAppTokenKey,
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        }));
    }

    private static bool IsCredentialEnvironmentVariable(string name)
    {
        string configurationKey = name.Replace("__", ":", StringComparison.Ordinal);
        return string.Equals(name, DaprTokenVariable, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, AppTokenVariable, StringComparison.OrdinalIgnoreCase)
            || string.Equals(configurationKey, ScopedDaprTokenKey, StringComparison.OrdinalIgnoreCase)
            || string.Equals(configurationKey, ScopedAppTokenKey, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Resolves the sidecar and application tokens.</summary>
    /// <param name="readEnvironment">Reads an environment variable by name.</param>
    /// <returns>Both tokens when the mode is enabled; otherwise two null values.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the mode is not recognized, or when the enabled mode lacks a token.</exception>
    /// <remarks>
    /// An unset, blank or <c>disabled</c> mode keeps local development and the integration fixture token-free.
    /// Any other value stops the AppHost, because treating a typo as disabled would silently start the sidecars
    /// without token authentication. The rejected value is not echoed in case it holds a misplaced secret.
    /// </remarks>
    internal static (string? DaprApiToken, string? AppApiToken) Resolve(Func<string, string?> readEnvironment)
    {
        ArgumentNullException.ThrowIfNull(readEnvironment);
        string? mode = readEnvironment(ModeVariable);
        if (string.IsNullOrWhiteSpace(mode) || string.Equals(mode, DisabledMode, StringComparison.OrdinalIgnoreCase))
        {
            return (null, null);
        }

        if (!string.Equals(mode, EnabledMode, StringComparison.OrdinalIgnoreCase))
        {
            string trimmed = mode.Trim();
            string whitespaceHint = string.Equals(trimmed, EnabledMode, StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, DisabledMode, StringComparison.OrdinalIgnoreCase)
                ? " The value has leading or trailing whitespace; remove it."
                : string.Empty;
            throw new InvalidOperationException(
                $"{ModeVariable} has an unrecognized value.{whitespaceHint} Set it to '{EnabledMode}' to require Dapr API tokens, " +
                $"or to '{DisabledMode}' or leave it unset for local development.");
        }

        string? daprToken = readEnvironment(DaprTokenVariable);
        string? appToken = readEnvironment(AppTokenVariable);
        if (string.IsNullOrWhiteSpace(daprToken) || string.IsNullOrWhiteSpace(appToken))
        {
            throw new InvalidOperationException(
                "DAPR_API_TOKEN_MODE=enabled requires both DAPR_API_TOKEN and APP_API_TOKEN environment variables to be set.");
        }

        return (daprToken, appToken);
    }
}
